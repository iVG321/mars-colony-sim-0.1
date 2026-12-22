using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// Worn ground (ice outpost, 12-22): every pass of a wheel or a boot packs the regolith. A cell of rules.wear_cell_m gathers the tonnes that drove over
/// it and is graded once a sol, before dawn: wheel prints, a compacted track, a road. A better grade rolls easier (more ground per second and
/// per joule, rules.road_gain) and costs less in the planner, so the next leg takes the same line and the traffic makes its own road; ground
/// nobody drives fades back under the wind.
///
/// - Legs are planned on the grading, not on the running sum, so a leg is a pure function of saved state: the grade of each cell is saved
///   beside its sum, a load plans the same leg, and the few legs under way at the grading are planned again from where they are.
/// - A forecast's copy (Trouble.cs _sealed) keeps the roads as they are: it reads clocks days ahead, and a road a little better does not move them.
/// Cost: a dictionary step when a vehicle enters a cell, one per cell of a walk when it sets off; a pass over the worn cells once a sol.
/// </summary>
public sealed partial class Colony
{
    // ---- state (saved, copied by Clone): the worn cells, in the order they were first driven
    int[] _rdCell = Array.Empty<int>();       // cell index on the wear grid
    double[] _rdWear = Array.Empty<double>(); // tonnes driven over it, faded
    double[] _rdUsed = Array.Empty<double>(); // when it was last driven (s)
    byte[] _rdStage = Array.Empty<byte>();    // its grade
    int _rdN, _rdVersion;
    int[] _vRdCell = Array.Empty<int>();      // per vehicle: the cell it is on

    [NotSaved] Dictionary<int, int>? _rdIndex;
    [NotSaved] RoadsSnap? _roads;

    void CopyRoads(Colony o)
    {
        _rdCell = (int[])o._rdCell.Clone(); _rdWear = (double[])o._rdWear.Clone(); _rdUsed = (double[])o._rdUsed.Clone(); _rdStage = (byte[])o._rdStage.Clone();
        _rdN = o._rdN; _rdVersion = o._rdVersion; _vRdCell = (int[])o._vRdCell.Clone();
        _roads = o._roads;   // never changed once made: shared
    }

    /// <summary>The graded ground, or null while no cell has a grade (nothing driven yet: the planner works as on loose ground).</summary>
    RoadsSnap? Roads()
    {
        if (_rdVersion == 0) return null;
        if (_roads is { } r && r.Version == _rdVersion) return r;
        var w = M.World;
        double cell = VR.Need("wear_cell_m"), coarse = VR.Need("coarse_cell_m");
        int gw = (int)Math.Ceiling(w.WidthM / cell), gd = (int)Math.Ceiling(w.DepthM / cell);
        int cw = (int)Math.Ceiling(w.WidthM / coarse), cd = (int)Math.Ceiling(w.DepthM / coarse);
        var stage = new byte[gw * gd]; var top = new byte[cw * cd]; var len = new double[4];
        for (int k = 0; k < _rdN; k++)
        {
            byte s = _rdStage[k];
            if (s == 0) continue;
            int c = _rdCell[k];
            stage[c] = s;
            int q = (int)((c % gw + 0.5) * cell / coarse) + (int)((c / gw + 0.5) * cell / coarse) * cw;
            if (s > top[q]) top[q] = s;
            for (int g = 1; g <= s; g++) len[g] += cell;
        }
        return _roads = new RoadsSnap { Version = _rdVersion, X0 = w.X0, Y1 = w.Y1, CellM = cell, W = gw, D = gd, Stage = stage, CoarseM = coarse, CW = cw, CD = cd, Coarse = top, LengthM = len };
    }

    /// <summary>Vehicle v at (x, y): the cell it has just entered takes the pass (its mass and all it carries, tonnes).</summary>
    void Wear(int v, double x, double y)
    {
        if (_sealed) return;   // a forecast's copy
        var w = M.World;
        double cell = VR.Need("wear_cell_m");
        int gw = (int)Math.Ceiling(w.WidthM / cell);
        int i = (int)Math.Floor((x - w.X0) / cell), j = (int)Math.Floor((w.Y1 - y) / cell);
        if (i < 0 || j < 0 || i >= gw || j >= (int)Math.Ceiling(w.DepthM / cell)) return;
        int c = i + j * gw;
        if (_vRdCell.Length != VehicleCount) Array.Resize(ref _vRdCell, VehicleCount);
        if (_vRdCell[v] == c) return;
        _vRdCell[v] = c;
        Pack(c, CarFor(v).MassKg / 1000);
    }

    /// <summary>Tonnes over a cell.</summary>
    void Pack(int c, double tonnes)
    {
        if (_rdIndex == null) { _rdIndex = new Dictionary<int, int>(_rdN * 2); for (int k = 0; k < _rdN; k++) _rdIndex[_rdCell[k]] = k; }
        if (!_rdIndex.TryGetValue(c, out int at))
        {
            if (_rdN == _rdCell.Length)
            {
                int cap = Math.Max(1024, _rdN * 2);
                Array.Resize(ref _rdCell, cap); Array.Resize(ref _rdWear, cap); Array.Resize(ref _rdUsed, cap); Array.Resize(ref _rdStage, cap);
            }
            at = _rdN++;
            _rdCell[at] = c; _rdWear[at] = 0; _rdStage[at] = 0; _rdIndex[c] = at;
        }
        _rdWear[at] = Math.Min(_rdWear[at] + tonnes, VR.Need("wear_road_t") * VR.Need("wear_cap"));
        _rdUsed[at] = _time;
    }

    /// <summary>A walk outside, once when it sets off: every cell on it takes the pass (rules.wear_foot_t), and worn ground is quicker under the
    /// boots (rules.walk_road_gain). Returns the share of the plain walk's time it takes. Nothing per colonist and tick.</summary>
    double Trodden(double x0, double y0, double x1, double y1, ReadOnlySpan<double> via, double dist)
    {
        if (dist <= 0 || M.Data.VehicleRules == null) return 1;
        WalkedOver(x0, y0, x1, y1, via);
        var w = M.World; var r = Roads();
        double cell = VR.Need("wear_cell_m"), foot = VR.Need("wear_foot_t"), gain = VR.Need("walk_road_gain") / 3;
        int gw = (int)Math.Ceiling(w.WidthM / cell), gd = (int)Math.Ceiling(w.DepthM / cell), last = -1;
        double sum = 0, ax = x0, ay = y0;
        for (int k = 0; k <= via.Length / 2; k++)
        {
            var (bx, by) = k < via.Length / 2 ? (via[2 * k], via[2 * k + 1]) : (x1, y1);
            double len = Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
            int n = Math.Max(1, (int)Math.Ceiling(len / cell));
            for (int q = 0; q < n; q++)
            {
                double px = ax + (bx - ax) * (q + 0.5) / n, py = ay + (by - ay) * (q + 0.5) / n;
                int i = (int)Math.Floor((px - w.X0) / cell), j = (int)Math.Floor((w.Y1 - py) / cell), c = i + j * gw;
                bool on = i >= 0 && j >= 0 && i < gw && j < gd;
                sum += len / n / (1 + gain * (r != null && on ? r.Stage[c] : 0));
                if (!on || c == last || _sealed) continue;
                last = c;
                Pack(c, foot);
            }
            (ax, ay) = (bx, by);
        }
        return sum / dist;
    }

    /// <summary>Once a sol, at rules.wear_grade_h: what nobody drives fades, and every worn cell gets its grade for the sol to come.</summary>
    void GradeRoads(double tEnd)
    {
        if (_rdN == 0 || _sealed) return;
        double at = VR.Need("wear_grade_h"), was = LocalHourAt(tEnd - M.Dt), now = LocalHourAt(tEnd);
        if (!(was < at && now >= at)) return;
        double prints = VR.Need("wear_prints_t"), track = VR.Need("wear_track_t"), road = VR.Need("wear_road_t");
        double grace = VR.Need("wear_fade_grace_sols") * M.SolS, fade = VR.Need("wear_fade_per_sol");
        bool changed = false; int keep = 0;
        for (int k = 0; k < _rdN; k++)
        {
            double w = _rdWear[k];
            if (tEnd - _rdUsed[k] > grace) w *= fade;
            byte s = (byte)(w >= road ? 3 : w >= track ? 2 : w >= prints ? 1 : 0);
            changed |= s != _rdStage[k];
            if (w < prints * 0.05) continue;   // blown over: the cell is loose ground again
            _rdCell[keep] = _rdCell[k]; _rdWear[keep] = w; _rdUsed[keep] = _rdUsed[k]; _rdStage[keep] = s;
            keep++;
        }
        if (keep != _rdN) { _rdN = keep; _rdIndex = null; }
        if (!changed) return;
        _rdVersion++;
        ReplanLegs();
    }

    // ---- driverless vehicles keep to worn ground

    [NotSaved] Dictionary<(string Pad, string To), bool>? _ledTo;
    [NotSaved] (int Roads, int Layout) _ledKey = (-1, -1);

    /// <summary>Does ground of rules.track_stage or better lead from vehicle v's home pad to building b, with no gap over rules.track_gap_m? A
    /// flood over the worn coarse cells, kept until the grading or the layout changes.</summary>
    bool TrackLeads(int v, int b)
    {
        if (Roads() is not { } r) return false;
        if (_ledTo == null || _ledKey != (_rdVersion, _layoutVersion)) { _ledTo = new(); _ledKey = (_rdVersion, _layoutVersion); }
        var key = (_vHome[v], M.BId[b]);
        if (_ledTo.TryGetValue(key, out bool led)) return led;
        int need = (int)VR.Need("track_stage"), gap = Math.Max(1, (int)Math.Round(VR.Need("track_gap_m") / r.CoarseM));
        var (sx, sy) = HaulSpot(v, b);
        var (hx, hy) = (_vX[v], _vY[v]);
        if (Array.IndexOf(M.BId, _vHome[v]) is var h and >= 0 && M.BDock[h] >= 0)
        { var dk = RoutePlanner.DockOf(M.Data.Buildings[M.BKind[h]], M.BX[h], M.BY[h], M.BRot[h]); (hx, hy) = (dk.MouthX, dk.MouthY); }
        (int I, int J) At(double x, double y) => ((int)Math.Floor((x - r.X0) / r.CoarseM), (int)Math.Floor((r.Y1 - y) / r.CoarseM));
        var goal = At(sx, sy);
        var start = At(hx, hy);
        // near the base the wheels fan out over the yard and nothing wears deep: the track may begin this far from the pad
        int yard = Math.Max(gap, (int)Math.Round(VR.Need("track_yard_m") / r.CoarseM));
        var seen = new HashSet<int>(); var next = new Queue<(int I, int J)>();
        void Reach((int I, int J) c, int far)
        {
            for (int j = Math.Max(0, c.J - far); j <= Math.Min(r.CD - 1, c.J + far); j++)
                for (int i = Math.Max(0, c.I - far); i <= Math.Min(r.CW - 1, c.I + far); i++)
                    if (r.Coarse[i + j * r.CW] >= need && seen.Add(i + j * r.CW)) next.Enqueue((i, j));
        }
        Reach(start, yard);
        led = Math.Max(Math.Abs(goal.I - start.I), Math.Abs(goal.J - start.J)) <= gap;
        while (!led && next.TryDequeue(out var c))
        {
            if (Math.Max(Math.Abs(c.I - goal.I), Math.Abs(c.J - goal.J)) <= gap) { led = true; break; }
            Reach(c, gap);
        }
        return _ledTo[key] = led;
    }
}

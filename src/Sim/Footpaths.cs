using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// Where people walked (free pass, 12-22; Ivo on the old game's: "it gave the colony soul"). Round the base every walk outside leaves its line on
/// a fine grid (rules.foot_cell_m), and where they work the ground is trodden about them: prints after a few walks, a path after some tens, a
/// worn road after hundreds. It is a picture of what the crew did and changes no rule: how quick worn ground is under boots and wheels is the
/// coarse grading's (Roads.cs), which counts the same walks in tonnes. Saved, so a loaded colony keeps its paths.
/// Cost: a dictionary step per metre of a walk, once when it sets off; a pass over the walked cells an hour for the picture, a fade once a sol.
/// </summary>
public sealed partial class Colony
{
    int[] _ftCell = Array.Empty<int>();       // cell index on the foot grid, in the order they were first walked
    float[] _ftWalks = Array.Empty<float>();  // walks over it, faded
    float[] _ftUsed = Array.Empty<float>();   // the sol it was last walked
    int _ftN, _ftVersion;
    double _ftShownH = double.NegativeInfinity;

    [NotSaved] Dictionary<int, int>? _ftIndex;
    [NotSaved] FootSnap? _feet;

    void CopyFeet(Colony o)
    {
        // a copy is trimmed to what is used: a forecast makes one and never writes it
        _ftCell = o._ftCell.AsSpan(0, o._ftN).ToArray(); _ftWalks = o._ftWalks.AsSpan(0, o._ftN).ToArray(); _ftUsed = o._ftUsed.AsSpan(0, o._ftN).ToArray();
        _ftN = o._ftN; _ftVersion = o._ftVersion; _ftShownH = o._ftShownH;
        _feet = o._feet;   // never changed once made: shared
    }

    /// <summary>The foot grid: square cells round the middle of the base's flat ground.</summary>
    (double X0, double Y1, double Cell, int N) FootGrid()
    {
        var f = M.World.Flat;
        double cell = VR.Need("foot_cell_m"), half = VR.Need("foot_half_m");
        return ((f.X0 + f.X1) / 2 - half, (f.Y0 + f.Y1) / 2 + half, cell, (int)Math.Ceiling(2 * half / cell));
    }

    void Tread(int c, float walks)
    {
        if (_ftIndex == null) { _ftIndex = new Dictionary<int, int>(_ftN * 2); for (int k = 0; k < _ftN; k++) _ftIndex[_ftCell[k]] = k; }
        if (!_ftIndex.TryGetValue(c, out int at))
        {
            if (_ftN == _ftCell.Length)
            {
                int cap = Math.Max(1024, _ftN * 2);
                Array.Resize(ref _ftCell, cap); Array.Resize(ref _ftWalks, cap); Array.Resize(ref _ftUsed, cap);
            }
            at = _ftN++;
            _ftCell[at] = c; _ftWalks[at] = 0; _ftIndex[c] = at;
        }
        _ftWalks[at] = Math.Min(_ftWalks[at] + walks, (float)(VR.Need("foot_road_n") * VR.Need("wear_cap")));
        _ftUsed[at] = (float)(_time / M.SolS);
    }

    /// <summary>A walk outside, once when it sets off: its line, and the ground they tread about them where it ends.</summary>
    void WalkedOver(double x0, double y0, double x1, double y1, ReadOnlySpan<double> via)
    {
        if (_sealed) return;   // a forecast's copy
        var (gx, gy, cell, n) = FootGrid();
        int last = -1;
        double ax = x0, ay = y0;
        for (int k = 0; k <= via.Length / 2; k++)
        {
            var (bx, by) = k < via.Length / 2 ? (via[2 * k], via[2 * k + 1]) : (x1, y1);
            double len = Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
            int steps = Math.Max(1, (int)Math.Ceiling(len / cell * 1.5));
            for (int q = 0; q < steps; q++)
            {
                double px = ax + (bx - ax) * (q + 0.5) / steps, py = ay + (by - ay) * (q + 0.5) / steps;
                int i = (int)Math.Floor((px - gx) / cell), j = (int)Math.Floor((gy - py) / cell), c = i + j * n;
                if (i < 0 || j < 0 || i >= n || j >= n || c == last) continue;
                last = c;
                Tread(c, 1);
            }
            (ax, ay) = (bx, by);
        }
        double r = VR.Need("foot_work_m"), most = VR.Need("foot_work_n");
        int reach = (int)Math.Ceiling(r / cell), ci = (int)Math.Floor((x1 - gx) / cell), cj = (int)Math.Floor((gy - y1) / cell);
        for (int j = Math.Max(0, cj - reach); j <= Math.Min(n - 1, cj + reach); j++)
            for (int i = Math.Max(0, ci - reach); i <= Math.Min(n - 1, ci + reach); i++)
            {
                double dx = gx + (i + 0.5) * cell - x1, dy = gy - (j + 0.5) * cell - y1, d = Math.Sqrt(dx * dx + dy * dy);
                if (d < r) Tread(i + j * n, (float)(most * (1 - d / r)));
            }
    }

    /// <summary>Each tick, cheap unless the hour turned: the picture is due again, and once a sol, with the roads' grading, unused ground fades.</summary>
    void FadeFeet(double tEnd)
    {
        if (_ftN == 0 || _sealed) return;
        double h = tEnd / 3600;
        if (h - _ftShownH >= VR.Need("foot_show_h")) { _ftShownH = h; _ftVersion++; }
        double at = VR.Need("wear_grade_h"), was = LocalHourAt(tEnd - M.Dt), now = LocalHourAt(tEnd);
        if (!(was < at && now >= at)) return;
        double sol = tEnd / M.SolS, grace = VR.Need("foot_fade_grace_sols"); float fade = (float)VR.Need("foot_fade_per_sol");
        int keep = 0;
        for (int k = 0; k < _ftN; k++)
        {
            float w = sol - _ftUsed[k] > grace ? _ftWalks[k] * fade : _ftWalks[k];
            if (w < 0.3f) continue;   // blown over
            _ftCell[keep] = _ftCell[k]; _ftWalks[keep] = w; _ftUsed[keep] = _ftUsed[k];
            keep++;
        }
        if (keep != _ftN) { _ftN = keep; _ftIndex = null; }
    }

    /// <summary>The trodden ground as a picture: a byte a cell over the box anyone walked in, 85 a level (1 prints, 2 a path, 3 a road) and smooth between.</summary>
    FootSnap? Feet()
    {
        if (_ftVersion == 0 || M.Data.VehicleRules == null) return null;
        if (_feet is { } f && f.Version == _ftVersion) return f;
        var (gx, gy, cell, n) = FootGrid();
        int i0 = n, j0 = n, i1 = -1, j1 = -1;
        for (int k = 0; k < _ftN; k++)
        {
            int i = _ftCell[k] % n, j = _ftCell[k] / n;
            if (i < i0) i0 = i; if (i > i1) i1 = i; if (j < j0) j0 = j; if (j > j1) j1 = j;
        }
        if (i1 < 0) return null;
        i0 = Math.Max(0, i0 - 2); j0 = Math.Max(0, j0 - 2); i1 = Math.Min(n - 1, i1 + 2); j1 = Math.Min(n - 1, j1 + 2);
        int w = i1 - i0 + 1, d = j1 - j0 + 1;
        var level = new byte[w * d];
        double a = VR.Need("foot_prints_n"), b = VR.Need("foot_path_n"), c = VR.Need("foot_road_n");
        double ab = Math.Log(b / a), bc = Math.Log(c / b);
        for (int k = 0; k < _ftN; k++)
        {
            double x = _ftWalks[k];
            double l = x < a ? x / a : x < b ? 1 + Math.Log(x / a) / ab : Math.Min(3, 2 + Math.Log(x / b) / bc);
            level[_ftCell[k] % n - i0 + (_ftCell[k] / n - j0) * w] = (byte)(l * 85);
        }
        return _feet = new FootSnap(_ftVersion, gx + i0 * cell, gy - j0 * cell, cell, w, d, level);
    }
}

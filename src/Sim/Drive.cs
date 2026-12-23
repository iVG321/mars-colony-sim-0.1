using MarsColony.Data;
using MarsColony.Snapshot;
using MarsColony.World;

namespace MarsColony.Sim;


/// <summary>
/// The driving map (vehicles design 6, two-level driving). Derived, never saved, like the walking map: a new layout makes a new one.
///
/// Coarse level: the map in cells of rules.coarse_cell_m, a cell closed when more than coarse_block_share of its fine cells are blocked for
/// the vehicle (rocks, rims, pits, outcrops, ground steeper than its drive's max_slope_deg, a building that is not a pad). One distance field
/// per destination cell (Dijkstra, 8 ways), made the first time any vehicle heads there and kept (field_cache of them): every vehicle going
/// home to a pad shares that pad's field. A vehicle follows its field downhill to get the corridor round crater rims and boulder fields.
/// Fine level: the map's own 2 m cells, read only by a vehicle's look-ahead while its leg is planned (RoutePlanner).
/// No per-vehicle whole-map search (the old rover's cost hog). The terrain half of the coarse grid is kept across relayouts.
/// </summary>
public sealed class DriveMap
{
    public WorldMap World { get; }
    public Land Land { get; }
    public double MaxSlopeDeg { get; }
    public double Coarse { get; }
    public int CW { get; }
    public int CD { get; }
    readonly bool[] _coarseTerrain;      // coarse cells closed by the ground alone (kept across relayouts)
    readonly bool[] _coarse;             // and by buildings
    readonly double _blockShare;
    // buildings, grown by the widest vehicle's half width: the upright boxes round them, x0, x1, y0, y1
    readonly double[] _box;
    readonly ulong[] _bldg;              // fine cells (the map's 2 m grid) inside a grown building box, a bit each
    readonly int _fieldCache;
    readonly object _gate = new();
    readonly LinkedList<(int Cell, float[] Dist)> _fields = new();

    public DriveMap(Land land, VehicleRules rules, double maxSlopeDeg, IReadOnlyList<TurnedBox> buildings, double grow, DriveMap? before = null)
    {
        var world = land.Map;
        Land = land; World = world; MaxSlopeDeg = maxSlopeDeg;
        Coarse = rules.Need("coarse_cell_m");
        _blockShare = rules.Need("coarse_block_share");
        _fieldCache = Math.Max(1, (int)rules.Need("field_cache"));
        CW = (int)Math.Ceiling(world.WidthM / Coarse); CD = (int)Math.Ceiling(world.DepthM / Coarse);
        _box = new double[buildings.Count * 4];
        for (int k = 0; k < buildings.Count; k++)
        {
            var b = buildings[k];
            var g = b.Grow(grow);
            _box[4 * k] = b.X - g.Ex; _box[4 * k + 1] = b.X + g.Ex; _box[4 * k + 2] = b.Y - g.Ey; _box[4 * k + 3] = b.Y + g.Ey;
        }
        _bldg = new ulong[((long)world.W * world.D + 63) / 64];
        for (int k = 0; k < buildings.Count; k++)
        {
            var grown = buildings[k].Grow(grow);
            int fi0 = (int)Math.Floor((_box[4 * k] - world.X0) / world.CellM), fi1 = (int)Math.Floor((_box[4 * k + 1] - world.X0) / world.CellM);
            int fj0 = (int)Math.Floor((world.Y1 - _box[4 * k + 3]) / world.CellM), fj1 = (int)Math.Floor((world.Y1 - _box[4 * k + 2]) / world.CellM);
            for (int fj = Math.Max(0, fj0); fj <= Math.Min(world.D - 1, fj1); fj++)
                for (int fi = Math.Max(0, fi0); fi <= Math.Min(world.W - 1, fi1); fi++)
                {
                    // at an angle: only the cells the turned box itself reaches into
                    if (!grown.Square && !grown.GapTo(new TurnedBox(world.X0 + (fi + 0.5) * world.CellM, world.Y1 - (fj + 0.5) * world.CellM, world.CellM / 2, world.CellM / 2, 1, 0)).Overlap) continue;
                    long c = fi + (long)fj * world.W; _bldg[c >> 6] |= 1UL << (int)(c & 63);
                }
        }
        _coarseTerrain = before != null && before.World == world && before.MaxSlopeDeg == maxSlopeDeg && before.Coarse == Coarse && before._blockShare == _blockShare
            ? before._coarseTerrain : TerrainGrid();
        _coarse = (bool[])_coarseTerrain.Clone();
        // the coarse cells the colony has levelled ground on are looked at again: a charging pad out on rocky ground can be driven onto
        foreach (var p in land.Pads)
        {
            var (i0, j0) = CoarseIJ(p.X0, p.Y1);
            var (i1, j1) = CoarseIJ(p.X1, p.Y0);
            for (int j = Math.Max(0, j0); j <= Math.Min(CD - 1, j1); j++)
                for (int i = Math.Max(0, i0); i <= Math.Min(CW - 1, i1); i++)
                    if (_coarse[i + j * CW]) _coarse[i + j * CW] = CoarseShut(i, j, land);
        }
        for (int k = 0; k < buildings.Count; k++)
        {
            var grown = buildings[k].Grow(grow);
            double full = grown.Hx * grown.Hy / (grown.Ex * grown.Ey);   // how much of the upright box a turned one fills
            var (i0, j0) = CoarseIJ(_box[4 * k], _box[4 * k + 3]);
            var (i1, j1) = CoarseIJ(_box[4 * k + 1], _box[4 * k + 2]);
            for (int j = Math.Max(0, j0); j <= Math.Min(CD - 1, j1); j++)
                for (int i = Math.Max(0, i0); i <= Math.Min(CW - 1, i1); i++)
                {
                    // closed only if the building covers most of the cell (a gap between two buildings stays open for the fine level)
                    double cx0 = World.X0 + i * Coarse, cy1 = World.Y1 - j * Coarse;
                    double ox = Math.Max(0, Math.Min(cx0 + Coarse, _box[4 * k + 1]) - Math.Max(cx0, _box[4 * k]));
                    double oy = Math.Max(0, Math.Min(cy1, _box[4 * k + 3]) - Math.Max(cy1 - Coarse, _box[4 * k + 2]));
                    if (ox * oy * full > _blockShare * Coarse * Coarse) _coarse[i + j * CW] = true;
                }
        }
    }

    bool[] TerrainGrid()
    {
        var grid = new bool[CW * CD];
        Parallel.For(0, CD, j =>
        {
            for (int i = 0; i < CW; i++) grid[i + j * CW] = CoarseShut(i, j, null);
        });
        return grid;
    }

    /// <summary>Is too much of a coarse cell's ground blocked for the vehicle (levelled ground counts as clear, when land is given)?</summary>
    bool CoarseShut(int i, int j, Land? land)
    {
        var w = World;
        int per = Math.Max(1, (int)Math.Round(Coarse / w.CellM));
        byte slopeQ = (byte)Math.Clamp(Math.Round(MaxSlopeDeg * 4), 0, 255);
        int blocked = 0, n = 0;
        for (int fj = j * per; fj < Math.Min(w.D, (j + 1) * per); fj++)
            for (int fi = i * per; fi < Math.Min(w.W, (i + 1) * per); fi++)
            {
                int c = fi + fj * w.W;
                n++;
                if ((w.Kind[c] >= (byte)GroundKind.Boulder || w.Slope[c] > slopeQ) && (land == null || !land.Levelled(w.X0 + (fi + 0.5) * w.CellM, w.Y1 - (fj + 0.5) * w.CellM))) blocked++;
            }
        return n == 0 || blocked > _blockShare * n;
    }

    public (int I, int J) CoarseIJ(double x, double y) => ((int)Math.Floor((x - World.X0) / Coarse), (int)Math.Floor((World.Y1 - y) / Coarse));
    public int CoarseCell(double x, double y) { var (i, j) = CoarseIJ(x, y); return i < 0 || j < 0 || i >= CW || j >= CD ? -1 : i + j * CW; }
    public (double X, double Y) CoarseCentre(int c) => (World.X0 + (c % CW + 0.5) * Coarse, World.Y1 - (c / CW + 0.5) * Coarse);
    public bool CoarseOpen(int c) => c >= 0 && !_coarse[c];

    /// <summary>A fine point the vehicle cannot stand on: off the map, a rock, a rim, a pit, an outcrop, too steep, or in a building's box.</summary>
    public bool Blocked(double x, double y)
    {
        int c = World.CellAt(x, y);
        if (c < 0) return true;
        if ((World.Kind[c] >= (byte)GroundKind.Boulder || World.Slope[c] > MaxSlopeDeg * 4) && !Land.Levelled(x, y)) return true;
        return (_bldg[c >> 6] >> (c & 63) & 1) != 0;   // in a building's box (rastered on the same cells, a cell's worth coarser than the box)
    }

    /// <summary>A straight line on the coarse grid with every cell open.</summary>
    public bool CoarseClear(double x0, double y0, double x1, double y1)
    {
        double len = Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
        int n = Math.Max(1, (int)Math.Ceiling(len / (Coarse * 0.5)));
        for (int k = 0; k <= n; k++)
        {
            double f = k / (double)n;
            if (!CoarseOpen(CoarseCell(x0 + (x1 - x0) * f, y0 + (y1 - y0) * f))) return false;
        }
        return true;
    }

    /// <summary>The nearest open coarse cell to a point (a goal on a closed cell steers for the open ground beside it).</summary>
    public int NearestOpen(double x, double y)
    {
        var (i0, j0) = CoarseIJ(x, y);
        for (int r = 0; r < 40; r++)
        {
            int best = -1; double bd = double.MaxValue;
            for (int j = j0 - r; j <= j0 + r; j++)
                for (int i = i0 - r; i <= i0 + r; i++)
                {
                    if (Math.Max(Math.Abs(i - i0), Math.Abs(j - j0)) != r || i < 0 || j < 0 || i >= CW || j >= CD || _coarse[i + j * CW]) continue;
                    double d = (i - i0) * (i - i0) + (j - j0) * (j - j0);
                    if (d < bd) { bd = d; best = i + j * CW; }
                }
            if (best >= 0) return best;
        }
        return -1;
    }

    static readonly int[] DI = { 1, -1, 0, 0, 1, -1, 1, -1 };
    static readonly int[] DJ = { 0, 0, 1, -1, 1, 1, -1, -1 };

    /// <summary>The distance field to a coarse cell (metres along open cells; +inf where it cannot be reached), shared by every vehicle.</summary>
    public float[] Field(int goal)
    {
        // the lock only guards the cache: a field is worked out outside it, so a vehicle's leg planned on a worker thread never holds the
        // sim thread up (two threads after the same new field each make it; the first one in is kept)
        lock (_gate)
            for (var n = _fields.First; n != null; n = n.Next)
                if (n.Value.Cell == goal) { _fields.Remove(n); _fields.AddFirst(n); return n.Value.Dist; }
        {
            var dist = new float[CW * CD];
            Array.Fill(dist, float.PositiveInfinity);
            if (goal >= 0)
            {
                var pq = new PriorityQueue<int, float>();
                dist[goal] = 0; pq.Enqueue(goal, 0);
                float diag = (float)(Coarse * Math.Sqrt(2)), side = (float)Coarse;
                while (pq.TryDequeue(out int c, out float d))
                {
                    if (d > dist[c]) continue;
                    int ci = c % CW, cj = c / CW;
                    for (int k = 0; k < 8; k++)
                    {
                        int ni = ci + DI[k], nj = cj + DJ[k];
                        if (ni < 0 || nj < 0 || ni >= CW || nj >= CD) continue;
                        int nc = ni + nj * CW;
                        if (_coarse[nc]) continue;
                        if (k >= 4 && (_coarse[ci + DI[k] + cj * CW] || _coarse[ci + (cj + DJ[k]) * CW])) continue; // no corner cutting
                        float nd = d + (k < 4 ? side : diag);
                        if (nd < dist[nc]) { dist[nc] = nd; pq.Enqueue(nc, nd); }
                    }
                }
            }
            lock (_gate)
            {
                for (var n = _fields.First; n != null; n = n.Next)
                    if (n.Value.Cell == goal) return n.Value.Dist;
                _fields.AddFirst((goal, dist));
                while (_fields.Count > _fieldCache) _fields.RemoveLast();
            }
            return dist;
        }
    }

    /// <summary>A leg's own corridor round coarse cells it found it cannot weave through (closed, besides the shared grid's): an A* on the
    /// coarse grid, for that leg only (a vehicle stuck in a boulder field it took for open). Null if nothing reaches the goal.</summary>
    /// <param name="roads">Worn ground (Roads.cs): cells on it cost less by the car's gain, so the leg takes the track where one runs its way.</param>
    public List<(double X, double Y)>? CorridorAround(double x, double y, double gx, double gy, HashSet<int> closed, RoadsSnap? roads = null, RoutePlanner.Car? car = null)
    {
        // what a metre costs in a coarse cell, as a share of loose ground's (1 everywhere without roads)
        if (roads != null && (car == null || roads.CW != CW)) roads = null;
        float Cost(int c) => roads == null ? 1f : (float)car!.CostOn(roads.Coarse[c]);
        float least = roads == null ? 1f : (float)car!.CostOn(3);
        bool Shut(int c) => c < 0 || _coarse[c] || closed.Contains(c);
        int start = CoarseCell(x, y);
        int goal = CoarseCell(gx, gy);
        if (Shut(goal)) goal = NearestOpen(gx, gy);
        if (start < 0 || goal < 0) return null;
        var g = new Dictionary<int, float> { [start] = 0 };
        var from = new Dictionary<int, int>();
        var pq = new PriorityQueue<int, float>();
        int gi = goal % CW, gj = goal / CW;
        float H(int c) { int di = Math.Abs(c % CW - gi), dj = Math.Abs(c / CW - gj); return (float)(least * Coarse * (Math.Max(di, dj) + 0.4142 * Math.Min(di, dj))); }
        pq.Enqueue(start, H(start));
        float diag = (float)(Coarse * Math.Sqrt(2)), side = (float)Coarse;
        bool found = false;
        int guard = 0;
        while (pq.TryDequeue(out int c, out float fc) && guard++ < (roads == null ? 60000 : 150000))
        {
            if (c == goal) { found = true; break; }
            float gc = g[c];
            if (fc - H(c) > gc + 1e-3f) continue;
            int ci = c % CW, cj = c / CW;
            for (int k = 0; k < 8; k++)
            {
                int ni = ci + DI[k], nj = cj + DJ[k];
                if (ni < 0 || nj < 0 || ni >= CW || nj >= CD) continue;
                int nc = ni + nj * CW;
                if (Shut(nc) && nc != start) continue;
                if (k >= 4 && (Shut(ci + DI[k] + cj * CW) || Shut(ci + (cj + DJ[k]) * CW))) continue;
                float nd = gc + (k < 4 ? side : diag) * Cost(nc);
                if (g.TryGetValue(nc, out float old) && old <= nd) continue;
                g[nc] = nd; from[nc] = c; pq.Enqueue(nc, nd + H(nc));
            }
        }
        if (!found) return null;
        var cells = new List<int>();
        for (int c = goal; ; c = from[c]) { cells.Add(c); if (c == start) break; }
        cells.Reverse();
        bool Clear(double x0, double y0, double x1, double y1, double most)
        {
            double len = Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
            int n = Math.Max(1, (int)Math.Ceiling(len / (Coarse * 0.5)));
            double cost = 0;
            for (int k = 0; k <= n; k++)
            {
                double f = k / (double)n; int cc = CoarseCell(x0 + (x1 - x0) * f, y0 + (y1 - y0) * f);
                if (cc != start && Shut(cc)) return false;
                if (roads != null) cost += Cost(cc) * len / (n + 1);
            }
            return roads == null || cost <= most;
        }
        var pts = new List<(double X, double Y)>();
        var (ax, ay) = (x, y);
        int at = 0;
        while (at < cells.Count - 1)
        {
            int far = at + 1;
            // with roads a corner is cut only where the straight line costs no more than the way the search found (it would leave the track)
            for (int k = roads == null ? cells.Count - 1 : Math.Min(cells.Count - 1, at + 24); k > at + 1; k--)
            {
                var (kx, ky) = CoarseCentre(cells[k]);
                if (Clear(ax, ay, kx, ky, (g[cells[k]] - g[cells[at]]) * 1.02)) { far = k; break; }
            }
            var p = CoarseCentre(cells[far]);
            pts.Add(p); (ax, ay) = p; at = far;
        }
        if (pts.Count > 0) pts[^1] = (gx, gy); else pts.Add((gx, gy));
        return pts;
    }

    /// <summary>The corridor from (x, y) to the goal cell down its field, as corner points (line of sight kept), ending at the goal point.
    /// Null if the field does not reach (x, y).</summary>
    public List<(double X, double Y)>? Corridor(double x, double y, int goal, double gx, double gy)
    {
        var f = Field(goal);
        int c = CoarseCell(x, y);
        if (c < 0 || float.IsPositiveInfinity(f[c])) { c = NearestOpen(x, y); if (c < 0 || float.IsPositiveInfinity(f[c])) return null; }
        var cells = new List<int> { c };
        for (int guard = 0; c != goal && guard < CW * CD; guard++)
        {
            int ci = c % CW, cj = c / CW, best = -1; float bd = f[c];
            for (int k = 0; k < 8; k++)
            {
                int ni = ci + DI[k], nj = cj + DJ[k];
                if (ni < 0 || nj < 0 || ni >= CW || nj >= CD) continue;
                int nc = ni + nj * CW;
                if (f[nc] < bd) { bd = f[nc]; best = nc; }
            }
            if (best < 0) break;
            c = best; cells.Add(c);
        }
        // string-pull: keep a corner only where the straight line to the next kept point would cross a closed cell
        var pts = new List<(double X, double Y)>();
        var (ax, ay) = (x, y);
        int at = 0;
        while (at < cells.Count - 1)
        {
            int far = at + 1;
            for (int k = cells.Count - 1; k > at + 1; k--)
            {
                var (kx, ky) = CoarseCentre(cells[k]);
                if (CoarseClear(ax, ay, kx, ky)) { far = k; break; }
            }
            var p = CoarseCentre(cells[far]);
            pts.Add(p); (ax, ay) = p; at = far;
        }
        if (pts.Count > 0) pts[^1] = (gx, gy); else pts.Add((gx, gy));
        return pts;
    }
}

/// <summary>A pad's bay as a vehicle stands on it: the bay pose (nose in), and the mouth of its lane (where the straight run in starts).</summary>
public readonly record struct DockTarget(Pose Bay, double MouthX, double MouthY);

/// <summary>
/// Plans one leg of a vehicle, once, when the leg starts (never per tick): a pure function of the map, the vehicle's numbers, its pose and
/// the points, so a load plans the same leg again (vehicle routes are rebuilt, never saved). Two levels: the coarse field gives the
/// corridor; each step the vehicle looks look_ahead_m ahead on the fine cells along arc_count arcs, none tighter than its turn radius, and
/// takes the clear one nearest the corridor (AutoNav-style), so it snakes through boulder fields. All arcs blocked: a three-point turn
/// (back up reverse_m on the other lock). The pad: a Dubins path (arcs of the turn radius and straights) onto the lane's mouth, lined up,
/// then straight in. Never a pivot.
/// </summary>
public static class RoutePlanner
{
    /// <summary>The bay pose of a dock building at (x, y) turned rot (deg clockwise): the bay is the north bay_m of its footprint before the turn,
    /// the lane the rest; a vehicle stands in the bay facing north before the turn.</summary>
    public static DockTarget DockOf(BuildingDef pad, double x, double y, double rot)
    {
        double bay = pad.Special?.Need("bay_m") ?? 0;
        double half = pad.FootprintD / 2;
        var (bx, by) = Placement.Turn(0, half - bay / 2, rot);
        var (mx, my) = Placement.Turn(0, -half, rot);
        var (hx, hy) = Placement.Turn(0, 1, rot);
        return new DockTarget(new Pose(x + bx, y + by, Math.Atan2(hy, hx)), x + mx, y + my);
    }

    /// <summary>A vehicle's driving numbers, read once from its parts and the shared rules.</summary>
    public sealed class Car
    {
        public double Speed, ReverseSpeed, R, HalfW, LookAhead, MassKg, Crr, Eff, AuxW, G;
        public double Step, Pursuit, Arrive, ReverseM, MaxLeg, StuckM, ShuntAhead; public int Arcs, MaxReverses, Replans, ShuntStates;
        /// <summary>How much more ground a road gives per second and per joule (rules.road_gain; a third of it per stage), what a metre off the
        /// track counts as for a vehicle that keeps to tracks (1: it does not mind), and the stage that counts as one.</summary>
        public double RoadGain, OffTrack = 1; public int TrackStage;
        double Gain(int stage) => 1 + RoadGain * stage / 3;
        public double SpeedOn(int stage) => Speed * Gain(stage);
        /// <summary>The planner's price for a metre on ground of this stage, as a share of loose ground's.</summary>
        public double CostOn(int stage) => (stage < TrackStage ? OffTrack : 1) / Gain(stage);
        /// <param name="extraKg">Mass it pulls or carries past its drive's own: an empty trailer and the load aboard (cargo store part).</param>
        public Car(VehicleDef v, VehicleRules rules, double gravity, double extraKg = 0)
        {
            var d = v.Drive;
            double slow = rules.Need("gameplay_slowdown");
            Speed = d.Need("speed_m_s") / slow; ReverseSpeed = d.Need("reverse_speed_m_s") / slow;
            R = d.Need("turn_radius_m"); HalfW = d.Need("half_width_m"); LookAhead = d.Need("look_ahead_m");
            MassKg = d.Need("mass_kg") + extraKg; Crr = d.Need("rolling_resistance"); Eff = d.Need("drive_efficiency"); AuxW = d.Need("aux_kw") * 1000; G = gravity;
            Step = rules.Need("step_m"); Pursuit = rules.Need("pursuit_m"); Arrive = rules.Need("arrive_m"); ReverseM = rules.Need("reverse_m");
            MaxLeg = rules.Need("max_leg_m"); Arcs = Math.Max(3, (int)rules.Need("arc_count")) | 1; MaxReverses = (int)rules.Need("max_reverses");
            StuckM = rules.Need("stuck_m"); Replans = (int)rules.Need("stuck_replans");
            ShuntAhead = rules.Need("shunt_ahead_m"); ShuntStates = (int)rules.Need("shunt_states");
            RoadGain = rules.Need("road_gain"); TrackStage = (int)rules.Need("track_stage");
            if (v.KeepsToTracks) OffTrack = rules.Need("offtrack_cost");
        }
        /// <summary>Battery energy (J) for a step of ds metres climbing dh metres at speed v: rolling and climbing through the drive, aux for the time.</summary>
        public double StepJ(double ds, double dh, double v, int stage = 0) => (MassKg * G * (Crr / Gain(stage) * ds + Math.Max(0, dh))) / Eff + AuxW * ds / v;
        /// <summary>Energy per metre on the flat (J/m), for the range estimate.</summary>
        public double FlatJPerM => MassKg * G * Crr / Eff + AuxW / Speed;
    }

    sealed class Builder
    {
        public readonly List<double> X = new(), Y = new(), H = new(), T = new(), E = new();
        public double Len;
        readonly Car _c; readonly Land _w;
        public readonly RoadsSnap? Roads;
        public Builder(Car c, Land w, Pose p, RoadsSnap? roads) { _c = c; _w = w; Roads = roads; X.Add(p.X); Y.Add(p.Y); H.Add(p.H); T.Add(0); E.Add(0); }
        public Pose Last => new(X[^1], Y[^1], H[^1]);
        /// <summary>Forgets the route past point i (the circling before a shunt).</summary>
        public void CutTo(int i)
        {
            for (int k = X.Count - 1; k > i; k--) Len -= Dist(X[k], Y[k], X[k - 1], Y[k - 1]);
            int n = X.Count - i - 1;
            X.RemoveRange(i + 1, n); Y.RemoveRange(i + 1, n); H.RemoveRange(i + 1, n); T.RemoveRange(i + 1, n); E.RemoveRange(i + 1, n);
        }
        public void Add(double x, double y, double h, bool rev)
        {
            double ds = Math.Sqrt((x - X[^1]) * (x - X[^1]) + (y - Y[^1]) * (y - Y[^1]));
            double dh = _w.HeightAt(x, y) - _w.HeightAt(X[^1], Y[^1]);
            int stage = Roads?.StageAt(x, y) ?? 0;
            double v = rev ? _c.ReverseSpeed : _c.SpeedOn(stage);
            X.Add(x); Y.Add(y); H.Add(h);
            T.Add(T[^1] + ds / v); E.Add(E[^1] + _c.StepJ(ds, dh, v, stage)); Len += ds;
        }
    }

    /// <summary>Plans a leg: from start (backing out reverseFirst metres straight first: off a pad's bay), through the points in order, then
    /// onto the dock if one is given, else stopping at the last point.</summary>
    public static DrivePath Plan(DriveMap map, Car car, Pose start, double reverseFirst, IReadOnlyList<(double X, double Y)> points, DockTarget? dock, RoadsSnap? roads = null)
    {
        var b = new Builder(car, map.Land, start, roads);
        // off the bay: straight back down the lane (the pad and its lane are clear by data: nothing may be built on them)
        if (reverseFirst > 0)
        {
            int n = (int)Math.Ceiling(reverseFirst / car.Step);
            double cx = Math.Cos(start.H), cy = Math.Sin(start.H);
            for (int k = 1; k <= n; k++) b.Add(start.X - cx * reverseFirst * k / n, start.Y - cy * reverseFirst * k / n, start.H, true);
        }
        int reached = 0; bool through = true; int reverses = 0;
        // a route point it cannot reach (inside a boulder field, over a rim) is passed by: on to the next from where it got to
        for (int p = 0; p < points.Count; p++)
            if (DriveTo(map, car, b, points[p].X, points[p].Y, car.Arrive, ref reverses)) reached++;
        through = points.Count == 0 || reached > 0 || dock != null;
        bool docks = false;
        if (through && dock is { } d)
        {
            // stage a turn radius and a half out from the lane's mouth on its line, then a Dubins path onto the mouth, lined up, then straight in
            double hx = Math.Cos(d.Bay.H), hy = Math.Sin(d.Bay.H);
            double sx = d.MouthX - hx * car.R * 1.5, sy = d.MouthY - hy * car.R * 1.5;
            through = DriveTo(map, car, b, sx, sy, car.R, ref reverses, shared: true);
            if (through)
            {
                var mouth = new Pose(d.MouthX, d.MouthY, d.Bay.H);
                List<Pose>? arc = null;
                foreach (var cand in Dubins.All(b.Last, mouth, car.R, car.Step))
                    if (Clear(map, cand, car.HalfW, d)) { arc = cand; break; }
                arc ??= Dubins.All(b.Last, mouth, car.R, car.Step).FirstOrDefault();   // nothing clear: the shortest (the lane mouth is clear by data)
                if (arc != null) foreach (var q in arc.Skip(1)) b.Add(q.X, q.Y, q.H, false);
                double len = Math.Sqrt((d.Bay.X - b.Last.X) * (d.Bay.X - b.Last.X) + (d.Bay.Y - b.Last.Y) * (d.Bay.Y - b.Last.Y));
                int n = Math.Max(1, (int)Math.Ceiling(len / car.Step));
                var from = b.Last;
                for (int k = 1; k <= n; k++) b.Add(from.X + (d.Bay.X - from.X) * k / n, from.Y + (d.Bay.Y - from.Y) * k / n, d.Bay.H, false);
                docks = true;
            }
        }
        return new DrivePath
        {
            X = b.X.ToArray(), Y = b.Y.ToArray(), H = b.H.ToArray(), T = b.T.ToArray(), E = b.E.ToArray(),
            Reached = reached, Through = through, Docks = docks, Length = b.Len,
        };
    }

    /// <summary>Is a Dubins candidate clear for the vehicle (the pad's own lane counts as clear: data keeps it so)?</summary>
    static bool Clear(DriveMap map, List<Pose> path, double halfW, DockTarget d)
    {
        double lx = d.Bay.X - d.MouthX, ly = d.Bay.Y - d.MouthY, ll = lx * lx + ly * ly;
        foreach (var q in path)
        {
            double t = ll > 0 ? ((q.X - d.MouthX) * lx + (q.Y - d.MouthY) * ly) / ll : 0;
            if (t >= -0.05 && t <= 1.05) continue;
            if (BodyBlocked(map, q.X, q.Y, q.H, halfW)) return false;
        }
        return true;
    }

    static bool BodyBlocked(DriveMap map, double x, double y, double h, double halfW)
    {
        double nx = -Math.Sin(h), ny = Math.Cos(h);
        return map.Blocked(x, y) || map.Blocked(x + nx * halfW, y + ny * halfW) || map.Blocked(x - nx * halfW, y - ny * halfW);
    }

    /// <summary>Drives the builder's vehicle to (gx, gy) within arrive metres: corridor from the coarse field, steering by the fine look-ahead.
    /// False if it cannot get through (it stops where it is).</summary>
    static readonly HashSet<int> NoCells = new();

    static bool DriveTo(DriveMap map, Car car, Builder b, double gx, double gy, double arrive, ref int reverses, bool shared = false)
    {
        // stuck (boxed in, or round and round without getting closer): the coarse cells round the spot are shut for this leg, and the leg
        // takes its own corridor round them from where it stands; at most rules.stuck_replans times
        HashSet<int>? closed = null;
        for (int replan = 0; ; replan++)
        {
            var p0 = b.Last;
            List<(double X, double Y)>? guide;
            if (closed == null)
            {
                // worn ground to use: the leg's own search on it (a straight line or the shared field would drive past the road)
                bool near = b.Roads == null || (gx - p0.X) * (gx - p0.X) + (gy - p0.Y) * (gy - p0.Y) < 60 * 60;
                if (!near && map.CorridorAround(p0.X, p0.Y, gx, gy, NoCells, b.Roads, car) is { } worn) guide = worn;
                else if (map.CoarseClear(p0.X, p0.Y, gx, gy)) guide = new() { (gx, gy) };
                else if (!shared) guide = map.CorridorAround(p0.X, p0.Y, gx, gy, NoCells);   // a one-off point: its own search, not a field kept for everyone
                else
                {
                    int goal = map.CoarseCell(gx, gy);
                    if (!map.CoarseOpen(goal)) goal = map.NearestOpen(gx, gy);
                    guide = map.Corridor(p0.X, p0.Y, goal, gx, gy) ?? new() { (gx, gy) };
                }
            }
            else guide = map.CorridorAround(p0.X, p0.Y, gx, gy, closed, b.Roads, car);
            if (guide == null) return false;
            var (ok, stuck, bestAt) = Follow(map, car, b, guide, gx, gy, arrive, ref reverses);
            if (ok) return true;
            if (stuck is not { } at || replan >= car.Replans) return false;
            // the corridor is open but the steering cannot line up with it (a ramp's mouth beside a wall): shunt onto it from where it had
            // got furthest, and drive on. Only where no shunt does it is the ground ahead shut and a way round looked for
            if (Shunt(map, car, b, guide, bestAt)) { reverses = 0; continue; }
            closed ??= new HashSet<int>();
            var (ci, cj) = map.CoarseIJ(at.X, at.Y);
            for (int dj = -1; dj <= 1; dj++)
                for (int di = -1; di <= 1; di++)
                {
                    int i = ci + di, j = cj + dj;
                    if (i < 0 || j < 0 || i >= map.CW || j >= map.CD) continue;
                    // ahead of it only: the cells it would drive into (towards the goal), never the one it stands on
                    if (di == 0 && dj == 0) continue;
                    var (cx, cy) = map.CoarseCentre(i + j * map.CW);
                    if ((cx - at.X) * (gx - at.X) + (cy - at.Y) * (gy - at.Y) < 0) continue;
                    closed.Add(i + j * map.CW);
                }
            closed.Add(map.CoarseCell(at.X + Math.Cos(Math.Atan2(gy - at.Y, gx - at.X)) * map.Coarse, at.Y + Math.Sin(Math.Atan2(gy - at.Y, gx - at.X)) * map.Coarse));
            reverses = 0;
        }
    }

    /// <summary>Steers along a guide polyline to (gx, gy) by the fine look-ahead: true on arrival; else where it got stuck.</summary>
    static (bool Ok, Pose? Stuck, int BestAt) Follow(DriveMap map, Car car, Builder b, List<(double X, double Y)> guide, double gx, double gy, double arrive, ref int reverses)
    {
        var p0 = b.Last;
        var gxs = new List<double> { p0.X }; var gys = new List<double> { p0.Y };
        foreach (var (x, y) in guide) { gxs.Add(x); gys.Add(y); }
        int seg = 0;
        double best = double.MaxValue, sinceBest = 0, kPrev = 0;
        double start = b.Len;
        int bestAt = b.X.Count - 1;   // the route's point furthest along the guide
        while (b.Len - start < car.MaxLeg)
        {
            var p = b.Last;
            double dg = Math.Sqrt((gx - p.X) * (gx - p.X) + (gy - p.Y) * (gy - p.Y));
            if (dg <= arrive) return (true, null, bestAt);
            // progress is along the guide (a corridor round a rim goes away from the goal first): the distance left on it
            while (seg < gxs.Count - 2 && Dist(p.X, p.Y, gxs[seg + 1], gys[seg + 1]) < car.Pursuit) seg++;
            double left = Dist(p.X, p.Y, gxs[seg + 1], gys[seg + 1]);
            for (int k = seg + 1; k < gxs.Count - 1; k++) left += Dist(gxs[k], gys[k], gxs[k + 1], gys[k + 1]);
            if (left < best - 1) { best = left; sinceBest = 0; reverses = 0; bestAt = b.X.Count - 1; }   // getting on: the three-point turns start counting again
            if (sinceBest > car.StuckM) return (false, p, bestAt);
            // too close and off to the side: the goal is inside a full-lock circle, so driving on only rings it. Back straight until the
            // nose can swing onto it (the old game reversed as a normal move here); blocked behind, it drives on and loops round
            if (seg == gxs.Count - 2 && InsideTurn(p, gx, gy, car.R, arrive))
            {
                var (rx, ry, rh) = Advance(p.X, p.Y, p.H, 0, -car.Step);
                if (!BodyBlocked(map, rx, ry, rh, car.HalfW)) { b.Add(rx, ry, rh, true); sinceBest += car.Step; kPrev = 0; continue; }
            }
            var (tx, ty) = PursuitPoint(gxs, gys, seg, p.X, p.Y, car.Pursuit);
            double want = Math.Atan2(ty - p.Y, tx - p.X);
            int bestJ = -1; double bestScore = double.MaxValue;
            for (int j = 0; j < car.Arcs; j++)
            {
                double k = (-1 + 2.0 * j / (car.Arcs - 1)) / car.R;
                double h = p.H, x = p.X, y = p.Y;
                // how far the arc runs clear, up to the look-ahead: one clear for under half of it is no way out; a shorter clear run costs
                double clear = 0;
                while (clear < car.LookAhead)
                {
                    var (nx, ny, nh) = Advance(x, y, h, k, car.Step);
                    if (BodyBlocked(map, nx, ny, nh, car.HalfW)) break;
                    (x, y, h) = (nx, ny, nh); clear += car.Step;
                }
                if (clear < car.LookAhead / 2) continue;
                double headErr = Math.Abs(Math.IEEERemainder(h - want, 2 * Math.PI));
                double score = headErr + 0.15 * Math.Abs(k - kPrev) * car.R + 2 * (1 - clear / car.LookAhead);
                if (score < bestScore) { bestScore = score; bestJ = j; }
            }
            if (bestJ < 0)
            {
                // a three-point turn: back up on the other lock (away from where it wanted to go), then look again
                if (reverses >= car.MaxReverses) return (false, p, bestAt);
                reverses++;
                double turn = Math.IEEERemainder(want - p.H, 2 * Math.PI) >= 0 ? -1 : 1;
                double kr = turn / car.R;
                double x = p.X, y = p.Y, h = p.H;
                bool any = false;
                for (double s = 0; s < car.ReverseM; s += car.Step)
                {
                    var (nx, ny, nh) = Advance(x, y, h, kr, -car.Step);
                    if (BodyBlocked(map, nx, ny, nh, car.HalfW)) break;
                    (x, y, h) = (nx, ny, nh);
                    b.Add(x, y, h, true); any = true;
                }
                if (!any) return (false, p, bestAt);
                sinceBest += car.ReverseM;
                continue;
            }
            double kk = (-1 + 2.0 * bestJ / (car.Arcs - 1)) / car.R;
            kPrev = kk;
            var (ax, ay, ah) = Advance(p.X, p.Y, p.H, kk, car.Step);
            b.Add(ax, ay, ah, false);
            sinceBest += car.Step;
        }
        return (false, null, bestAt);
    }

    const int ShuntHeadings = 48;

    /// <summary>A driver's shunting, for where the steering gets stuck: a search over place and heading (hybrid A*, Dolgov et al. 2010) with
    /// full-lock and straight moves, forward and back, from the route's point at to one lined up on the guide shunt_ahead_m further along.
    /// The distance over the fine cells from there leads it. On success the route is cut back to at and the moves are added; false changes nothing.</summary>
    static bool Shunt(DriveMap map, Car car, Builder b, List<(double X, double Y)> guide, int at)
    {
        var from = new Pose(b.X[at], b.Y[at], b.H[at]);
        // where to: the first clear spot on the guide past the look-ahead from its nearest point to here
        var xs = new List<double>(); var ys = new List<double>();
        double px = b.X[at], py = b.Y[at];
        xs.Add(px); ys.Add(py);
        foreach (var (x, y) in guide) { xs.Add(x); ys.Add(y); }
        int seg = 0; double near = double.MaxValue;
        for (int k = 0; k + 1 < xs.Count; k++)
        {
            var (qx, qy) = PursuitPoint(xs, ys, k, px, py, 0);
            double d = Dist(px, py, qx, qy);
            if (d <= near && (k > 0 || xs.Count == 2)) { near = d; seg = k; }
        }
        var w = map.World;
        double cell = w.CellM;
        for (int go = 0; go < 3; go++)
        {
            double ahead = car.ShuntAhead * (1 + 0.5 * go);
            var (tx, ty) = PursuitPoint(xs, ys, seg, px, py, ahead);
            var (ux, uy) = PursuitPoint(xs, ys, seg, px, py, ahead + 8);
            if (map.Blocked(tx, ty)) continue;
            bool end = Dist(tx, ty, ux, uy) < 1;   // the guide's end: any heading does
            double th = Math.Atan2(uy - ty, ux - tx);
            // the window and the distance over its open cells to the target
            int m = (int)Math.Ceiling(3 * car.R / cell);
            int si = (int)Math.Floor((px - w.X0) / cell), sj = (int)Math.Floor((w.Y1 - py) / cell), ti = (int)Math.Floor((tx - w.X0) / cell), tj = (int)Math.Floor((w.Y1 - ty) / cell);
            int i0 = Math.Min(si, ti) - m, j0 = Math.Min(sj, tj) - m, W = Math.Abs(si - ti) + 2 * m + 1, D = Math.Abs(sj - tj) + 2 * m + 1;
            var far = new float[W * D]; Array.Fill(far, float.PositiveInfinity);
            var open = new bool[W * D];
            for (int j = 0; j < D; j++) for (int i = 0; i < W; i++) open[i + j * W] = !map.Blocked(w.X0 + (i0 + i + 0.5) * cell, w.Y1 - (j0 + j + 0.5) * cell);
            var fq = new PriorityQueue<int, float>();
            int tc = ti - i0 + (tj - j0) * W; far[tc] = 0; fq.Enqueue(tc, 0);
            while (fq.TryDequeue(out int c, out float d))
            {
                if (d > far[c]) continue;
                int ci = c % W, cj = c / W;
                for (int dj = -1; dj <= 1; dj++)
                    for (int di = -1; di <= 1; di++)
                    {
                        int ni = ci + di, nj = cj + dj;
                        if (di == 0 && dj == 0 || ni < 0 || nj < 0 || ni >= W || nj >= D || !open[ni + nj * W]) continue;
                        float nd = d + (float)(cell * (di != 0 && dj != 0 ? 1.41421356 : 1));
                        if (nd < far[ni + nj * W]) { far[ni + nj * W] = nd; fq.Enqueue(ni + nj * W, nd); }
                    }
            }
            int Cell(double x, double y) { int i = (int)Math.Floor((x - w.X0) / cell) - i0, j = (int)Math.Floor((w.Y1 - y) / cell) - j0; return i < 0 || j < 0 || i >= W || j >= D ? -1 : i + j * W; }
            int Key(double h, int c) { int q = (int)Math.Round(h / (2 * Math.PI) * ShuntHeadings) % ShuntHeadings; return (q < 0 ? q + ShuntHeadings : q) + c * ShuntHeadings; }
            if (float.IsInfinity(far[Cell(px, py)])) continue;   // no way through on the fine cells either

            var nodes = new List<(Pose P, int From, double K, bool Rev, double Cost)> { (from, -1, 0, false, 0) };
            var done = new HashSet<int>();
            var q0 = new PriorityQueue<int, double>(); q0.Enqueue(0, far[Cell(px, py)]);
            int moves = Math.Max(1, (int)Math.Ceiling(1.5 * cell / car.Step)), found = -1;
            while (q0.TryDequeue(out int n, out _) && done.Count < car.ShuntStates)
            {
                var (p, _, _, rev, cost) = nodes[n];
                int c = Cell(p.X, p.Y);
                if (!done.Add(Key(p.H, c))) continue;
                if (!rev && far[c] <= 3 * cell && (end || Math.Abs(Math.IEEERemainder(p.H - th, 2 * Math.PI)) < Math.PI / 6)) { found = n; break; }
                for (int mv = 0; mv < 6; mv++)
                {
                    bool back = mv >= 3; double k = (mv % 3 - 1) / car.R;
                    double x = p.X, y = p.Y, h = p.H; bool hit = false;
                    for (int s = 0; s < moves && !hit; s++)
                    {
                        (x, y, h) = Advance(x, y, h, k, back ? -car.Step : car.Step);
                        hit = BodyBlocked(map, x, y, h, car.HalfW);
                    }
                    int nc = hit ? -1 : Cell(x, y);
                    if (nc < 0 || float.IsInfinity(far[nc]) || done.Contains(Key(h, nc))) continue;
                    double g = cost + moves * car.Step * (back ? 2 : 1) + (back != rev ? 5 : 0);   // backing is slow, and so is changing gear
                    nodes.Add((new Pose(x, y, h), n, k, back, g));
                    q0.Enqueue(nodes.Count - 1, g + far[nc]);
                }
            }
            if (found < 0) continue;
            var way = new List<int>();
            for (int n = found; n > 0; n = nodes[n].From) way.Add(n);
            if (way.Count == 0) return false;
            b.CutTo(at);
            for (int k = way.Count - 1; k >= 0; k--)
            {
                var nd = nodes[way[k]];
                for (int s = 0; s < moves; s++)
                {
                    var l = b.Last;
                    var (x, y, h) = Advance(l.X, l.Y, l.H, nd.K, nd.Rev ? -car.Step : car.Step);
                    b.Add(x, y, h, nd.Rev);
                }
            }
            return true;
        }
        return false;
    }


    /// <summary>Can no forward arc from p come within arrive of (x, y) without first going round? True when the point lies deep inside the
    /// full-lock circle on its side (centre r to the left or right, nearer it than r - arrive).</summary>
    static bool InsideTurn(Pose p, double x, double y, double r, double arrive)
    {
        double dx = x - p.X, dy = y - p.Y;
        double ahead = dx * Math.Cos(p.H) + dy * Math.Sin(p.H), side = Math.Abs(dy * Math.Cos(p.H) - dx * Math.Sin(p.H));
        return ahead * ahead + (side - r) * (side - r) < (r - arrive) * (r - arrive);
    }

    static double Dist(double ax, double ay, double bx, double by) => Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by));

    static (double X, double Y) PursuitPoint(List<double> xs, List<double> ys, int seg, double px, double py, double ahead)
    {
        // the nearest point on segment seg, then ahead metres along the polyline from it
        double ax = xs[seg], ay = ys[seg], bx = xs[seg + 1], by = ys[seg + 1];
        double lx = bx - ax, ly = by - ay, ll = lx * lx + ly * ly;
        double t = ll > 0 ? Math.Clamp(((px - ax) * lx + (py - ay) * ly) / ll, 0, 1) : 1;
        double cx = ax + lx * t, cy = ay + ly * t;
        double left = ahead;
        int k = seg;
        while (true)
        {
            double nx = xs[k + 1], ny = ys[k + 1];
            double d = Dist(cx, cy, nx, ny);
            if (d >= left || k + 1 >= xs.Count - 1)
                return d >= left && d > 0 ? (cx + (nx - cx) * left / d, cy + (ny - cy) * left / d) : (nx, ny);
            left -= d; cx = nx; cy = ny; k++;
        }
    }

    /// <summary>One step of length ds (negative: backwards) on an arc of curvature k (1/m, positive turns left).</summary>
    static (double X, double Y, double H) Advance(double x, double y, double h, double k, double ds)
    {
        if (Math.Abs(k) < 1e-9) return (x + Math.Cos(h) * ds, y + Math.Sin(h) * ds, h);
        double nh = h + k * ds;
        return (x + (Math.Sin(nh) - Math.Sin(h)) / k, y - (Math.Cos(nh) - Math.Cos(h)) / k, nh);
    }
}

/// <summary>Dubins paths (shortest forward paths with a turn radius): left/right arcs and straights, the six words. Quarried from the old
/// game's Dubins.cs as a rule (16 m arcs, no pivots), written again small.</summary>
public static class Dubins
{
    /// <summary>Every Dubins path from a to b at radius r, shortest first, sampled every step metres (a's pose first, b's last).</summary>
    public static IEnumerable<List<Pose>> All(Pose a, Pose b, double r, double step)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y;
        double d = Math.Sqrt(dx * dx + dy * dy) / r;
        double th = Math.Atan2(dy, dx);
        double al = Mod(a.H - th), be = Mod(b.H - th);
        var words = new List<(double L, char[] W, double[] S)>();
        void Try(string name, double[]? s) { if (s != null) words.Add((s.Sum(), name.ToCharArray(), s)); }
        double sa = Math.Sin(al), sb = Math.Sin(be), ca = Math.Cos(al), cb = Math.Cos(be), cab = Math.Cos(al - be);
        // LSL
        { double p2 = 2 + d * d - 2 * cab + 2 * d * (sa - sb); if (p2 >= 0) { double t = Math.Atan2(cb - ca, d + sa - sb); Try("LSL", [Mod(-al + t), Math.Sqrt(p2), Mod(be - t)]); } }
        // RSR
        { double p2 = 2 + d * d - 2 * cab + 2 * d * (sb - sa); if (p2 >= 0) { double t = Math.Atan2(ca - cb, d - sa + sb); Try("RSR", [Mod(al - t), Math.Sqrt(p2), Mod(-be + t)]); } }
        // LSR
        { double p2 = -2 + d * d + 2 * cab + 2 * d * (sa + sb); if (p2 >= 0) { double p = Math.Sqrt(p2); double t = Math.Atan2(-ca - cb, d + sa + sb) - Math.Atan2(-2, p); Try("LSR", [Mod(-al + t), p, Mod(-Mod(be) + t)]); } }
        // RSL
        { double p2 = d * d - 2 + 2 * cab - 2 * d * (sa + sb); if (p2 >= 0) { double p = Math.Sqrt(p2); double t = Math.Atan2(ca + cb, d - sa - sb) - Math.Atan2(2, p); Try("RSL", [Mod(al - t), p, Mod(be - t)]); } }
        // RLR
        { double v = (6 - d * d + 2 * cab + 2 * d * (sa - sb)) / 8; if (Math.Abs(v) <= 1) { double p = Mod(2 * Math.PI - Math.Acos(v)); double t = Mod(al - Math.Atan2(ca - cb, d - sa + sb) + p / 2); Try("RLR", [t, p, Mod(al - be - t + p)]); } }
        // LRL
        { double v = (6 - d * d + 2 * cab + 2 * d * (sb - sa)) / 8; if (Math.Abs(v) <= 1) { double p = Mod(2 * Math.PI - Math.Acos(v)); double t = Mod(-al - Math.Atan2(ca - cb, d + sa - sb) + p / 2); Try("LRL", [t, p, Mod(Mod(be) - al - t + p)]); } }
        foreach (var w in words.OrderBy(w => w.L))
        {
            var path = Sample(a, r, w.W, w.S, step);
            var end = path[^1];
            if ((end.X - b.X) * (end.X - b.X) + (end.Y - b.Y) * (end.Y - b.Y) <= 0.25 && Math.Abs(Math.IEEERemainder(end.H - b.H, 2 * Math.PI)) < 0.05) yield return path;
        }
    }

    static double Mod(double x) { x %= 2 * Math.PI; return x < 0 ? x + 2 * Math.PI : x; }

    static List<Pose> Sample(Pose a, double r, char[] word, double[] seg, double step)
    {
        var pts = new List<Pose> { a };
        double x = a.X, y = a.Y, h = a.H;
        for (int s = 0; s < 3; s++)
        {
            double len = seg[s] * r;
            int n = Math.Max(1, (int)Math.Ceiling(len / step));
            double ds = len / n;
            double k = word[s] == 'L' ? 1 / r : word[s] == 'R' ? -1 / r : 0;
            for (int i = 0; i < n; i++)
            {
                if (Math.Abs(k) < 1e-12) { x += Math.Cos(h) * ds; y += Math.Sin(h) * ds; }
                else { double nh = h + k * ds; x += (Math.Sin(nh) - Math.Sin(h)) / k; y -= (Math.Cos(nh) - Math.Cos(h)) / k; h = nh; }
                pts.Add(new Pose(x, y, h));
            }
        }
        return pts;
    }
}

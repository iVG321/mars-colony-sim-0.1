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
        if (c < 0 || Rough(c, x, y)) return true;
        return (_bldg[c >> 6] >> (c & 63) & 1) != 0;   // in a building's box (rastered on the same cells, a cell's worth coarser than the box)
    }

    bool Rough(int c, double x, double y) => (World.Kind[c] >= (byte)GroundKind.Boulder || World.Slope[c] > MaxSlopeDeg * 4) && !Land.Levelled(x, y);
    /// <summary>Blocked by the ground itself, buildings aside.</summary>
    public bool Rough(double x, double y) => World.CellAt(x, y) is var c && (c < 0 || Rough(c, x, y));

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

    /// <summary>The nearest spot to (x, y), within most metres, that a vehicle can be asked to go to: on an open coarse cell with the fine
    /// cells round it clear. The point itself where it is one; null if there is none that near (it lies in rocks, over a rim, in a building).</summary>
    public (double X, double Y)? Spot(double x, double y, double most)
    {
        double c = World.CellM;
        bool Good(double px, double py)
        {
            if (!CoarseOpen(CoarseCell(px, py))) return false;
            for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) if (Blocked(px + i * c, py + j * c)) return false;
            return true;
        }
        if (Good(x, y)) return (x, y);
        (double X, double Y)? best = null; double bd = most * most;
        int n = (int)Math.Floor(most / c);
        for (int j = -n; j <= n; j++)
            for (int i = -n; i <= n; i++)
            {
                double d = (i * i + j * j) * c * c;
                if (d < bd && Good(x + i * c, y + j * c)) { bd = d; best = (x + i * c, y + j * c); }
            }
        return best;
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
    public List<(double X, double Y)>? CorridorAround(double x, double y, double gx, double gy, HashSet<int> closed, RoadsSnap? roads = null, RoutePlanner.Car? car = null,
        RoutePlanner.Tracks? tracks = null, List<(double X, double Y)>? on = null)
    {
        // what a metre costs in a coarse cell, as a share of loose ground's (1 everywhere without roads)
        if (roads != null && (car == null || roads.CW != CW)) roads = null;
        float Cost(int c) => (roads == null ? 1f : (float)car!.CostOn(roads.Coarse[c])) * (tracks == null ? 1f : (float)tracks.Cost(c, car!.Trail));
        float least = (roads == null ? 1f : (float)car!.CostOn(3)) * (tracks == null ? 1f : (float)(car!.Trail * car.Trail));
        bool priced = roads != null || tracks != null;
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
        while (pq.TryDequeue(out int c, out float fc) && guard++ < (!priced ? 60000 : 150000))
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
                if (priced) cost += Cost(cc) * len / (n + 1);
            }
            return !priced || cost <= most;
        }
        var pts = new List<(double X, double Y)>();
        var (ax, ay) = (x, y);
        int at = 0;
        while (at < cells.Count - 1)
        {
            int far = at + 1;
            // on a track: from where it runs in one cell to where it runs in the next
            if (tracks != null && tracks.Cells.TryGetValue(cells[far], out var tr) && far < cells.Count - 1) { pts.Add((tr.X, tr.Y)); on?.Add((tr.X, tr.Y)); (ax, ay) = (tr.X, tr.Y); at = far; continue; }
            // with roads a corner is cut only where the straight line costs no more than the way the search found (it would leave the track)
            for (int k = !priced ? cells.Count - 1 : Math.Min(cells.Count - 1, at + 24); k > at + 1; k--)
            {
                if (tracks != null && cells.Skip(at + 1).Take(k - at - 1).Any(tracks.Cells.ContainsKey)) continue;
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
/// the points, so a load plans the same leg again (vehicle routes are rebuilt, never saved).
///
/// The points are a line to follow, not marks to touch. The coarse grid gives the way from one to the next, and all of it is one guide the
/// vehicle follows forwards: each step it looks look_ahead_m ahead on the fine cells along arc_count arcs, none tighter than its turn radius,
/// and takes the clear one nearest the guide (AutoNav-style), so it rounds corners and snakes through boulder fields. A point in the rocks is
/// moved to the open ground beside it, or passed by. It backs up only where a search finds that the shortest way (Shunt).
///
/// The planner tries things; the route it hands over holds none of the tries that failed (Builder.CutTo). It once did, and the rover drove
/// every one of them: 791 metres of forward and back on one spot beside a rock (docs/journal/rover-loop.md).
///
/// The pad: a Dubins path (arcs of the turn radius and straights) onto the lane's mouth, lined up, then straight in. Never a pivot.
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
        public double Step, Pursuit, Arrive, MaxLeg, StuckM, ShuntAhead, ShuntBack, BackCost, GearM, DockLook, CurveM, Slack; public int Arcs, Replans, ShuntStates, LegStates;
        /// <summary>Passing this near a route point counts as having been there: its radar's strip, or rules.route_pass_m without one.</summary>
        public double Pass;
        /// <summary>A route point this near ground the leg has driven already needs no going back to (rules.route_pass_m).</summary>
        public double Seen;
        /// <summary>The longest way round that counts as a ring: the tightest circle and a little (rules.ring_factor).</summary>
        public double RingM;
        /// <summary>How much more ground a road gives per second and per joule (rules.road_gain; a third of it per stage), what a metre off the
        /// track counts as for a vehicle that keeps to tracks (1: it does not mind), and the stage that counts as one.</summary>
        public double RoadGain, OffTrack = 1; public int TrackStage;
        /// <summary>How hard it pulls away and brakes (m/s2): full speed in rules.pull_away_s and brake_s with nothing in tow, less by all it tows and carries.</summary>
        public double Pull, Brake;
        /// <summary>What a metre on wheel marks counts as (rules.trail_cost), and how far behind the way must lie for it to back round (rad).</summary>
        public double Trail, TurnBack;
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
            MassKg = d.Need("mass_kg") + extraKg; double alone = d.Need("mass_kg") / MassKg; Pull = Speed / rules.Need("pull_away_s") * alone; Brake = Speed / rules.Need("brake_s") * alone; Crr = d.Need("rolling_resistance"); Eff = d.Need("drive_efficiency"); AuxW = d.Need("aux_kw") * 1000; G = gravity;
            Step = rules.Need("step_m"); Pursuit = rules.Need("pursuit_m"); Arrive = rules.Need("arrive_m");
            MaxLeg = rules.Need("max_leg_m"); Arcs = Math.Max(3, (int)rules.Need("arc_count")) | 1;
            StuckM = rules.Need("stuck_m"); Replans = (int)rules.Need("stuck_replans");
            ShuntAhead = rules.Need("shunt_ahead_m"); ShuntStates = (int)rules.Need("shunt_states"); LegStates = (int)rules.Need("shunt_leg_states"); ShuntBack = rules.Need("shunt_back_m");
            BackCost = rules.Need("back_cost"); GearM = rules.Need("gear_change_m"); DockLook = rules.Need("dock_look_m");
            Trail = rules.Need("trail_cost"); TurnBack = rules.Need("turn_back_deg") * Math.PI / 180;
            CurveM = rules.Need("curve_m"); Slack = rules.Need("line_slack_m");
            RingM = 2 * Math.PI * R * rules.Need("ring_factor"); Seen = rules.Need("route_pass_m"); Pass = v.Sensor("ground_radar") is { } radar ? radar.Need("strip_m") : Seen;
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
        /// <summary>The point where the drive proper begins: off the bay.</summary>
        public int Off;
        /// <summary>Places the shunting searches have looked at so far this leg (rules.shunt_leg_states).</summary>
        public int Looked;
        readonly Car _c; readonly Land _w;
        public readonly RoadsSnap? Roads;
        /// <summary>The tracks there were before this leg (null: none, or it does not mind), and the stretch of them it follows.</summary>
        public Tracks? Tracks;
        public readonly List<(double X, double Y)> Trail = new();
        public Builder(Car c, Land w, Pose p, RoadsSnap? roads) { _c = c; _w = w; Roads = roads; X.Add(p.X); Y.Add(p.Y); H.Add(p.H); T.Add(0); E.Add(0); }
        /// <summary>Did it get to point i backwards?</summary>
        public bool Back(int i) => i > 0 && (X[i] - X[i - 1]) * Math.Cos(H[i]) + (Y[i] - Y[i - 1]) * Math.Sin(H[i]) < 0;
        public Pose Last => new(X[^1], Y[^1], H[^1]);
        /// <summary>Forgets the route past point i (a try that led nowhere).</summary>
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

    /// <summary>A place the leg goes by (or ends at): route point Point, or -1 for the staging point of the pad.</summary>
    sealed class Stop { public required double X, Y; public required int Point; public List<(double X, double Y)>? Way; }

    /// <summary>Plans a leg: from start (backing out reverseFirst metres straight first: off a pad's bay), along the points in order, then
    /// onto the dock if one is given, else stopping at the last point.</summary>
    public static DrivePath Plan(DriveMap map, Car car, Pose start, double reverseFirst, IReadOnlyList<(double X, double Y)> points, DockTarget? dock, RoadsSnap? roads = null, TrackMark[]? marks = null)
    {
        var b = new Builder(car, map.Land, start, roads) { Tracks = car.Trail < 1 && car.OffTrack <= 1 && marks is { Length: > 8 } ? TracksOf(map, marks) : null };
        // off the bay: straight back down the lane (the pad and its lane are clear by data: nothing may be built on them)
        if (reverseFirst > 0)
        {
            int n = (int)Math.Ceiling(reverseFirst / car.Step);
            double cx = Math.Cos(start.H), cy = Math.Sin(start.H);
            for (int k = 1; k <= n; k++)
            {
                double x = start.X - cx * reverseFirst * k / n, y = start.Y - cy * reverseFirst * k / n;
                // past the lane the ground is anybody's: it stops short of a rock there (it backed onto one, and never left the pad again)
                if (dock is { } own && Dist(x, y, start.X, start.Y) > Dist(own.MouthX, own.MouthY, own.Bay.X, own.Bay.Y) && BodyBlocked(map, x, y, start.H, car.HalfW)) break;
                b.Add(x, y, start.H, true);
            }
            b.Off = b.X.Count - 1;
        }
        else Leave(map, car, b);
        // a point nobody can stand on is moved to the open ground beside it; with none that near it is passed by
        var stops = new List<Stop>();
        for (int p = 0; p < points.Count; p++)
            if (map.Spot(points[p].X, points[p].Y, car.Pass) is { } at) stops.Add(new Stop { X = at.X, Y = at.Y, Point = p });
        var stops0 = stops.ToArray();
        if (dock is { } d)
        {
            // the pad: stage a turn radius and a half out from the lane's mouth on its line, nearer where something stands there
            var (sx, sy) = (d.MouthX, d.MouthY);
            for (double r = 1.5; r > 0; r -= 0.5)
            {
                var (x, y) = (d.MouthX - Math.Cos(d.Bay.H) * car.R * r, d.MouthY - Math.Sin(d.Bay.H) * car.R * r);
                if (map.Spot(x, y, 0) != null) { (sx, sy) = (x, y); break; }
            }
            stops.Add(new Stop { X = sx, Y = sy, Point = -1 });
        }
        var passed = new int[points.Count];
        Array.Fill(passed, -1);
        // from beside its own lane (the cargo pad): the shortest way in with a change of gear or two, not out and round
        bool hop = points.Count == 0 && reverseFirst <= 0 && dock is { } near0 && Dist(b.Last.X, b.Last.Y, near0.MouthX, near0.MouthY) < 3 * car.R
            && Search(map, car, b, b.X.Count - 1, near0.MouthX, near0.MouthY, near0.Bay.H, 0, near0);
        if (!hop && stops.Count > 0) BackRound(map, car, b, stops[0]);
        bool there = hop || Line(map, car, b, stops, passed, dock);
        bool docks = there && dock != null;
        b = Ease(map, car, b, start);
        if (docks)
        {
            // from the lane's mouth, lined up, straight in
            var bay = dock!.Value.Bay;
            var from = b.Last;
            int n = Math.Max(1, (int)Math.Ceiling(Dist(bay.X, bay.Y, from.X, from.Y) / car.Step));
            for (int k = 1; k <= n; k++) b.Add(from.X + (bay.X - from.X) * k / n, from.Y + (bay.Y - from.Y) * k / n, bay.H, false);
        }
        // a point given up on, or on a circle cut out of the route, may still lie beside it
        foreach (var s in stops0)
        {
            if (passed[s.Point] >= 0) continue;
            double near = car.Pass;
            for (int k = 0; k < b.X.Count; k++) if (Dist(b.X[k], b.Y[k], s.X, s.Y) is var away && away < near) { near = away; passed[s.Point] = k; }
        }
        int reached = passed.Count(k => k >= 0);
        var speeds = Pace(car, b);
        return new DrivePath
        {
            V = speeds,
            X = b.X.ToArray(), Y = b.Y.ToArray(), H = b.H.ToArray(), T = b.T.ToArray(), E = b.E.ToArray(),
            Reached = reached, PassedAt = passed, Through = dock != null ? docks : points.Count == 0 || there, Docks = docks, Length = b.Len,
        };
    }

    /// <summary>The clock along a planned route, set anew: a rover pulls away, brakes before it stands still, and comes to a stop where it changes between forward and
    /// back. The time it takes longer costs its lights and radar (aux_kw). Returns its speed at every sample (m/s). Part of the plan, so the sim, a loaded save and the
    /// picture all have the same rover in the same place.</summary>
    static double[] Pace(Car car, Builder b)
    {
        int n = b.X.Count;
        var v = new double[n];
        if (n < 2) return v;
        var ds = new double[n];
        for (int k = 1; k < n; k++) ds[k] = Dist(b.X[k], b.Y[k], b.X[k - 1], b.Y[k - 1]);
        // the most it may do at a sample: the slower of the ground before and after it, nothing at the ends and where it turns back
        double Top(int k) => ds[k] / Math.Max(1e-9, b.T[k] - b.T[k - 1]);
        bool was = b.Back(1);
        for (int k = 1; k < n - 1; k++)
        {
            bool back = ds[k + 1] > 1e-6 ? b.Back(k + 1) : was;
            v[k] = back != was ? 0 : ds[k] <= 1e-6 || ds[k + 1] <= 1e-6 ? Math.Max(ds[k] > 1e-6 ? Top(k) : 0, ds[k + 1] > 1e-6 ? Top(k + 1) : 0) : Math.Min(Top(k), Top(k + 1));
            was = back;
        }
        for (int k = 1; k < n; k++) v[k] = Math.Min(v[k], Math.Sqrt(v[k - 1] * v[k - 1] + 2 * car.Pull * ds[k]));
        for (int k = n - 1; k > 0; k--) v[k - 1] = Math.Min(v[k - 1], Math.Sqrt(v[k] * v[k] + 2 * car.Brake * ds[k]));
        double late = 0, before = b.T[0];
        for (int k = 1; k < n; k++)
        {
            double was0 = b.T[k] - before; before = b.T[k];
            // one step between two stops: it gets as fast as the step lets it, and stands again
            double s = ds[k], mean = (v[k - 1] + v[k]) / 2, dt = s <= 1e-9 ? was0 : mean > 1e-9 ? s / mean : 2 * s / Math.Sqrt(2 * s * car.Pull * car.Brake / (car.Pull + car.Brake));
            late += Math.Max(0, dt - was0);
            b.T[k] = b.T[k - 1] + dt; b.E[k] += late * car.AuxW;
        }
        return v;
    }

    /// <summary>
    /// The line as a driver would take it: every forward stretch of the route eased into long curves, off the planned line by up to
    /// rules.line_slack_m (Ivo: "the rover doesn't need to follow 100% exact trajectory, some error is fine"). A smoothing spline: the least
    /// bending for the least straying, rules.curve_m saying how long a bend it looks for, solved in one pass. Where that would touch a rock,
    /// turn tighter than the vehicle can or stray too far, the line is held closer to the plan and solved again; at the last the stretch
    /// stays as planned, which is always drivable. Backing, and both ends of a stretch with their headings, stay as they are.
    /// </summary>
    static Builder Ease(DriveMap map, Car car, Builder b, Pose start)
    {
        if (car.CurveM <= 0 || car.Slack <= 0) return b;
        double[] x = b.X.ToArray(), y = b.Y.ToArray(), h = b.H.ToArray();
        int n = x.Length;
        for (int from = Math.Max(0, b.Off), to; from < n - 1; from = to)
        {
            to = from + 1;
            bool back = b.Back(to);
            while (to < n - 1 && b.Back(to + 1) == back) to++;
            if (!back && to - from >= 8) EaseStretch(map, car, b, x, y, h, from, to);
        }
        var eased = new Builder(car, map.Land, start, b.Roads) { Off = b.Off, Looked = b.Looked };
        for (int k = 1; k < n; k++) eased.Add(x[k], y[k], h[k], b.Back(k));
        return eased;
    }

    const int EaseRounds = 14;
    const double Held = 1e7;   // a point held this hard lies where it was planned

    static void EaseStretch(DriveMap map, Car car, Builder b, double[] x, double[] y, double[] h, int from, int to)
    {
        int n = to - from + 1;
        double bend = Math.Pow(car.CurveM / car.Step, 4);
        var hold = new double[n];
        var most = new double[n];
        for (int i = 0; i < n; i++)
        {
            // worn ground is left where it is: a vehicle that keeps to tracks not at all, another only a wheel's width
            bool worn = b.Roads != null && b.Roads.StageAt(x[from + i], y[from + i]) >= car.TrackStage;
            if (!worn) foreach (var (tx, ty) in b.Trail) if (Math.Abs(tx - x[from + i]) < 5 && Math.Abs(ty - y[from + i]) < 5) { worn = true; break; }
            most[i] = worn ? car.OffTrack > 1 ? 0 : Math.Min(car.Slack, car.HalfW) : car.Slack;
            hold[i] = i < 2 || i >= n - 2 || most[i] <= 0 ? Held : 1;
        }
        double[] ex = new double[n], ey = new double[n], eh = new double[n];
        var press = new bool[n];
        for (int round = 0; round < EaseRounds; round++)
        {
            Spline(x, from, hold, bend, ex); Spline(y, from, hold, bend, ey);
            Array.Clear(press);
            bool good = true;
            for (int i = 0; i < n; i++)
            {
                int p = Math.Max(0, i - 1), q = Math.Min(n - 1, i + 1);
                eh[i] = i == 0 || i == n - 1 ? h[from + i] : Math.Atan2(ey[q] - ey[p], ex[q] - ex[p]);
            }
            for (int i = 1; i < n; i++)
            {
                double ds = Dist(ex[i], ey[i], ex[i - 1], ey[i - 1]), turn = Math.Abs(Math.IEEERemainder(eh[i] - eh[i - 1], 2 * Math.PI));
                bool ok = Dist(ex[i], ey[i], x[from + i], y[from + i]) <= most[i] + 0.05 && turn * car.R <= ds * 1.05 + 0.02 && !BodyBlocked(map, ex[i], ey[i], eh[i], car.HalfW);
                if (ok || hold[i] >= Held) continue;
                good = false; press[i] = true;
            }
            if (good)
            {
                for (int i = 1; i < n - 1; i++) (x[from + i], y[from + i], h[from + i]) = (ex[i], ey[i], eh[i]);
                return;
            }
            // held closer where it went wrong and a little to both sides, so it leaves the plan again gently
            int reach = Math.Max(2, (int)(car.CurveM / car.Step / 2));
            for (int i = 0, last = -1000; i < n; i++)
            {
                if (press[i]) last = i;
                int next = -1;
                for (int k = i; k < Math.Min(n, i + reach); k++) if (press[k]) { next = k; break; }
                if (i - last < reach || next >= 0) hold[i] = Math.Min(Held, hold[i] * 5);
            }
        }
    }

    /// <summary>The spline through at[from..] with the least of bend x (second differences squared) + hold x (distance from the points squared):
    /// a five-wide band, solved in one sweep there and back.</summary>
    static void Spline(double[] at, int from, double[] hold, double bend, double[] into)
    {
        int n = hold.Length;
        // the system for the shift away from the points: (hold + bend D'D) shift = -bend D'D at
        var d = new double[n]; var e = new double[n]; var f = new double[n];
        for (int i = 0; i < n; i++) { d[i] = hold[i]; into[i] = 0; }
        for (int i = 1; i < n - 1; i++)
        {
            double second = at[from + i - 1] - 2 * at[from + i] + at[from + i + 1];
            d[i - 1] += bend; d[i] += 4 * bend; d[i + 1] += bend;
            e[i - 1] -= 2 * bend; e[i] -= 2 * bend; f[i - 1] += bend;
            into[i - 1] -= bend * second; into[i] += 2 * bend * second; into[i + 1] -= bend * second;
        }
        for (int i = 0; i < n; i++)
        {
            if (i + 1 < n) { double l = e[i] / d[i]; d[i + 1] -= l * e[i]; if (i + 2 < n) e[i + 1] -= l * f[i]; into[i + 1] -= l * into[i]; e[i] = l; }
            if (i + 2 < n) { double l = f[i] / d[i]; d[i + 2] -= l * f[i]; into[i + 2] -= l * into[i]; f[i] = l; }
        }
        for (int i = n - 1; i >= 0; i--)
        {
            into[i] /= d[i];
            if (i + 1 < n) into[i] -= e[i] * into[i + 1];
            if (i + 2 < n) into[i] -= f[i] * into[i + 2];
        }
        for (int i = 0; i < n; i++) into[i] += at[from + i];
    }

    /// <summary>Something was built on the vehicle, or closer than the berth a route keeps: it leaves that berth first, the shortest way over
    /// ground it can drive.</summary>
    static void Leave(DriveMap map, Car car, Builder b)
    {
        var p = b.Last;
        bool Free(double x, double y, double h) => !BodyBlocked(map, x, y, h, car.HalfW) && map.CoarseOpen(map.CoarseCell(x, y));
        if (!BodyBlocked(map, p.X, p.Y, p.H, car.HalfW)) return;
        double least = double.MaxValue, bestK = 0, bestM = 0; bool bestBack = false;
        for (int mv = 0; mv < 6; mv++)
        {
            bool back = mv >= 3; double k = (mv % 3 - 1) / car.R;
            var (x, y, h) = (p.X, p.Y, p.H);
            for (double m = car.Step; m <= 4 * car.R && m * (back ? car.BackCost : 1) < least; m += car.Step)
            {
                (x, y, h) = Advance(x, y, h, k, back ? -car.Step : car.Step);
                if (map.Rough(x, y)) break;
                if (Free(x, y, h)) { least = m * (back ? car.BackCost : 1); (bestK, bestM, bestBack) = (k, m, back); break; }
            }
        }
        for (double m = 0; m < bestM; m += car.Step)
        {
            var l = b.Last;
            var (x, y, h) = Advance(l.X, l.Y, l.H, bestK, bestBack ? -car.Step : car.Step);
            b.Add(x, y, h, bestBack);
        }
        b.Off = b.X.Count - 1;
    }

    /// <summary>Is a Dubins candidate clear for the vehicle (the pad's own lane counts as clear: data keeps it so)?</summary>
    static bool Clear(DriveMap map, List<Pose> path, double halfW, DockTarget d)
    {
        double lx = d.Bay.X - d.MouthX, ly = d.Bay.Y - d.MouthY, ll = lx * lx + ly * ly;
        foreach (var q in path)
        {
            double t = ll > 0 ? ((q.X - d.MouthX) * lx + (q.Y - d.MouthY) * ly) / ll : 0;
            // the lane itself only: without the sideways limit, anything level with it was clear, however far off (rocks and rooms 30 m away)
            if (t >= -0.05 && t <= 1.05 && Math.Abs((q.X - d.MouthX) * ly - (q.Y - d.MouthY) * lx) <= 2 * halfW * Math.Sqrt(ll)) continue;
            if (BodyBlocked(map, q.X, q.Y, q.H, halfW)) return false;
        }
        return true;
    }

    static bool BodyBlocked(DriveMap map, double x, double y, double h, double halfW)
    {
        double nx = -Math.Sin(h), ny = Math.Cos(h);
        return map.Blocked(x, y) || map.Blocked(x + nx * halfW, y + ny * halfW) || map.Blocked(x - nx * halfW, y - ny * halfW);
    }

    static readonly HashSet<int> NoCells = new();

    /// <summary>The way between two spots as corner points ending at (gx, gy): along worn ground where that is cheaper, straight where the
    /// coarse grid is open, else round what is in between. Null if there is none. shared: a goal many vehicles head for (a pad) keeps its field.</summary>
    static List<(double X, double Y)>? Way(DriveMap map, Car car, RoadsSnap? roads, double x, double y, double gx, double gy, bool shared, HashSet<int>? closed)
    {
        if (closed != null) return map.CorridorAround(x, y, gx, gy, closed, roads, car);
        // worn ground to use: the leg's own search on it (a straight line or the shared field would drive past the road)
        bool near = roads == null || (gx - x) * (gx - x) + (gy - y) * (gy - y) < 60 * 60;
        if (!near && map.CorridorAround(x, y, gx, gy, NoCells, roads, car) is { } worn) return worn;
        if (map.CoarseClear(x, y, gx, gy)) return new() { (gx, gy) };
        if (!shared) return map.CorridorAround(x, y, gx, gy, NoCells);   // a one-off point: its own search, not a field kept for everyone
        int goal = map.CoarseCell(gx, gy);
        if (!map.CoarseOpen(goal)) goal = map.NearestOpen(gx, gy);
        return map.Corridor(x, y, goal, gx, gy) ?? new() { (gx, gy) };
    }

    /// <summary>
    /// The tracks there are, one line for all who went the same way: a mark counts only where nobody had driven within TrackApartM before (TripS earlier or more);
    /// whoever came later gave that line their vote. Per cell of the coarse grid: where the line runs in it, and how many times it was driven.
    /// </summary>
    public sealed class Tracks
    {
        const double TrackApartM = 16, TripS = 400 / 88775.0;
        public readonly Dictionary<int, (double X, double Y, int N, int Uses, float Last)> Cells = new();
        public Tracks(DriveMap map, TrackMark[] marks)
        {
            var first = new Dictionary<(int, int), List<TrackMark>>();
            foreach (var q in marks)
            {
                int i = (int)Math.Floor(q.X / TrackApartM), j = (int)Math.Floor(q.Y / TrackApartM);
                TrackMark? older = null; double near = TrackApartM;
                for (int o = 0; o < 9; o++)
                    if (first.TryGetValue((i + o % 3 - 1, j + o / 3 - 1), out var l))
                        foreach (var w in l) if (q.Sol - w.Sol > TripS && Dist(q.X, q.Y, w.X, w.Y) is var d && d < near) (older, near) = (w, d);
                if (older is { } track)
                {
                    int c0 = map.CoarseCell(track.X, track.Y);
                    if (c0 >= 0 && Cells.TryGetValue(c0, out var was) && q.Sol - was.Last > TripS) Cells[c0] = was with { Uses = was.Uses + 1, Last = q.Sol };
                    continue;
                }
                if (!first.TryGetValue((i, j), out var list)) first[(i, j)] = list = new();
                list.Add(q);
                int c = map.CoarseCell(q.X, q.Y);
                if (c < 0) continue;
                Cells[c] = Cells.TryGetValue(c, out var e) ? e with { X = (e.X * e.N + q.X) / (e.N + 1), Y = (e.Y * e.N + q.Y) / (e.N + 1), N = e.N + 1, Last = q.Sol } : (q.X, q.Y, 1, 1, q.Sol);
            }
        }
        /// <summary>What a metre in cell c counts as: trail where somebody drove once, less where more did.</summary>
        public double Cost(int c, double trail) => Cells.TryGetValue(c, out var e) ? Math.Pow(trail, 0.5 + Math.Min(3, e.Uses) / 2.0) : 1;
    }

    static Tuple<TrackMark[], DriveMap, Tracks>? s_tracks;   // one object: legs are planned on several threads
    /// <summary>The tracks of these marks: kept for the next who asks with the same ones (a route being drawn asks at every move of the mouse).</summary>
    static Tracks TracksOf(DriveMap map, TrackMark[] marks)
    {
        if (s_tracks is { } s && ReferenceEquals(s.Item1, marks) && ReferenceEquals(s.Item2, map)) return s.Item3;
        var made = new Tracks(map, marks);
        s_tracks = Tuple.Create(marks, map, made);
        return made;
    }

    /// <summary>The way from a pose to (gx, gy) with the tracks there are to choose from, or null: no tracks, too near, no way, or it uses none of them. Notes the stretch on them (b.Trail).</summary>
    static List<(double X, double Y)>? TrailWay(DriveMap map, Car car, Builder b, Pose at, double gx, double gy, bool lane)
    {
        if (b.Tracks is not { Cells.Count: > 0 } t || Dist(at.X, at.Y, gx, gy) < (lane ? 4 : 2) * car.R) return null;
        var on = new List<(double X, double Y)>();
        var way = map.CorridorAround(at.X, at.Y, gx, gy, NoCells, b.Roads, car, t, on);
        if (way == null || on.Count == 0) return null;
        // the first of them lie inside its turning circle or beside it: it takes the track up where it can get onto it
        while (way.Count > 1 && (Dist(at.X, at.Y, way[0].X, way[0].Y) < car.R || InsideTurn(at, way[0].X, way[0].Y, car.R, 0))) way.RemoveAt(0);
        // and leaves it in time for its last turn: two circles' breadth before a pad's lane, where the tracks are full of everybody's turning
        while (way.Count > 1 && Dist(gx, gy, way[^2].X, way[^2].Y) < car.R * (lane ? 2 : 1)) way.RemoveAt(way.Count - 2);
        b.Trail.Clear(); b.Trail.AddRange(on);
        return way;
    }

    /// <summary>The way lies behind it: it backs round with its wheels locked over until half the turn is done, and the rest is driven forwards. From heading straight away it comes
    /// back on the very line it came by. Where something stands in the way it tries the other side, and then leaves it: the wide loop as ever.</summary>
    static void BackRound(DriveMap map, Car car, Builder b, Stop to)
    {
        var p = b.Last;
        double Left(Pose q, double x, double y) => Math.IEEERemainder(Math.Atan2(y - q.Y, x - q.X) - q.H, 2 * Math.PI);
        if (Dist(p.X, p.Y, to.X, to.Y) < 2 * car.R || Math.Abs(Left(p, to.X, to.Y)) < Math.PI / 2) return;
        var way = TrailWay(map, car, b, p, to.X, to.Y, to.Point < 0) ?? Way(map, car, b.Roads, p.X, p.Y, to.X, to.Y, to.Point < 0, null);
        if (way == null) return;
        var g = new Guide(p);
        foreach (var (x, y) in way) g.Add(x, y, -1);
        var (tx, ty) = g.Ahead(0, p.X, p.Y, 2.5 * car.R);
        double left = Left(p, tx, ty);
        if (Math.Abs(left) < car.TurnBack) return;
        int at = b.X.Count - 1;
        foreach (int side in new[] { Math.Sign(left), -Math.Sign(left) })
        {
            if (side != Math.Sign(left) && Math.Abs(left) < 150 * Math.PI / 180) break;
            double turned = 0; var q = p; bool free = true;
            while (free && turned < Math.Abs(Left(q, tx, ty)) && turned < Math.PI * 0.6)
            {
                var (x, y, h) = Advance(q.X, q.Y, q.H, -side / car.R, -car.Step);
                if (free = !map.Rough(x, y) && !BodyBlocked(map, x, y, h, car.HalfW)) { b.Add(x, y, h, true); q = new Pose(x, y, h); turned += car.Step / car.R; }
            }
            if (free || turned > Math.PI / 4) return;
            b.CutTo(at);
        }
    }

    /// <summary>
    /// Drives the builder's vehicle along the stops in order, as one line, to the last one (with a dock: onto its lane's mouth, lined up).
    /// Where the steering gets stuck the try is cut back out of the route, then: a shunt from where it had got furthest; if none does it (or
    /// one was just made there) the ground ahead is shut for this stretch and another way looked for from the stretch's start. A stop still
    /// out of reach after rules.stuck_replans tries is passed by. False if the last stop cannot be reached: the route ends where it got furthest.
    /// </summary>
    static bool Line(DriveMap map, Car car, Builder b, List<Stop> stops, int[] passed, DockTarget? dock)
    {
        int at = 0, from = b.X.Count - 1, tries = 0;   // the stop it drives to now, and where in the route that stretch begins
        HashSet<int>? closed = null;
        (double X, double Y)? shunted = null;
        var been = new Stack<(int From, int Point)>();   // the stretches driven: where each began and the point it went by
        // no way home from here: the last point led into a pocket, so that point is given up, not the trip
        bool Retreat()
        {
            if (dock == null || been.Count == 0) return false;
            var (f, pt) = been.Pop();
            passed[pt] = -1; b.CutTo(f); Stretch(at, f);
            return true;
        }
        void Stretch(int next, int start) { at = next; from = start; tries = 0; closed = null; shunted = null; }
        while (at < stops.Count)
        {
            if (Seen(car, b, stops, at)) { passed[stops[at].Point] = b.X.Count - 1; Stretch(at + 1, b.X.Count - 1); continue; }
            // the way from one stop to the next was asked for from the stop; one that was only gone by is behind it now: from here
            var guide = new Guide(b.Last);
            for (int k = at; k < stops.Count; k++)
            {
                var s = stops[k];
                var p = k == at ? (b.Last.X, b.Last.Y) : (stops[k - 1].X, stops[k - 1].Y);
                var way = k == at ? (k == 0 || s.Point < 0) && closed == null && TrailWay(map, car, b, b.Last, s.X, s.Y, s.Point < 0) is { } trod ? trod : Way(map, car, b.Roads, p.X, p.Y, s.X, s.Y, s.Point < 0, closed) : s.Way ??= Way(map, car, b.Roads, p.X, p.Y, s.X, s.Y, s.Point < 0, null);
                if (way == null)
                {
                    // no way to it at all: the line goes on without it (what comes after is asked for again from the stop before)
                    if (k == stops.Count - 1 && s.Point < 0) break;
                    if (k > at) { stops.RemoveAt(k); if (k < stops.Count) stops[k].Way = null; k--; continue; }
                    break;
                }
                for (int q = 0; q < way.Count; q++) guide.Add(way[q].X, way[q].Y, q == way.Count - 1 ? k : -1);
            }
            bool last = at == stops.Count - 1;
            if (guide.Count == 1)
            {
                b.CutTo(from);
                if (last) { if (Retreat()) continue; return false; }
                stops.RemoveAt(at); stops[at].Way = null; Stretch(at, from);
                continue;
            }
            var end = Follow(map, car, b, guide, stops, dock, (stop, index) => { been.Push((from, stops[stop].Point)); passed[stops[stop].Point] = index; Stretch(stop + 1, index); });
            if (end.Ok) return true;
            if (end.Ring >= 0 && passed.Any(k => k > end.Ring))
            {
                // once round to go by a stop, and back at the same place the same way: the circle is cut out, and it goes on from there.
                // (Never twice for the same stops, so this ends; a circle with no stop on it is only being stuck, below)
                b.CutTo(end.Ring);
                for (int k = 0; k < passed.Length; k++) if (passed[k] > end.Ring) passed[k] = -1;
                while (been.Count > 0 && been.Peek().From > end.Ring) been.Pop();
                Stretch(at, end.Ring);
                continue;
            }
            if (end.Best < 0) continue;   // the next stop was gone by already: on to the one after it
            last = at == stops.Count - 1;
            int best = Math.Max(from, end.Best);
            b.CutTo(best);
            // the line need not be followed to the metre (Ivo): no shunting to get closer to a point its radar has seen
            if (GoneBy(b, stops, at, car.Pass)) { passed[stops[at].Point] = best; Stretch(at + 1, best); continue; }
            if (tries++ >= car.Replans)
            {
                if (last) { if (Retreat()) continue; return false; }
                b.CutTo(from);
                stops.RemoveAt(at); stops[at].Way = null; Stretch(at, from);
                continue;
            }
            // the corridor is open but the steering cannot line up with it (a ramp's mouth beside a wall)
            var stuck = b.Last;
            if ((shunted is not { } sh || Dist(sh.X, sh.Y, stuck.X, stuck.Y) > 2 * car.R) && Shunt(map, car, b, guide, from, best)) { shunted = (b.Last.X, b.Last.Y); continue; }
            closed ??= new HashSet<int>();
            var (ax, ay) = guide.Ahead(guide.Near(stuck.X, stuck.Y), stuck.X, stuck.Y, map.Coarse * 2);
            double dir = Math.Atan2(ay - stuck.Y, ax - stuck.X);
            var (ci, cj) = map.CoarseIJ(stuck.X, stuck.Y);
            for (int dj = -1; dj <= 1; dj++)
                for (int di = -1; di <= 1; di++)
                {
                    int i = ci + di, j = cj + dj;
                    // ahead of it only: the cells it would drive into, never the one it stands on
                    if (i < 0 || j < 0 || i >= map.CW || j >= map.CD || di == 0 && dj == 0) continue;
                    var (cx, cy) = map.CoarseCentre(i + j * map.CW);
                    if ((cx - stuck.X) * Math.Cos(dir) + (cy - stuck.Y) * Math.Sin(dir) > map.Coarse * 0.25) closed.Add(i + j * map.CW);
                }
            shunted = null;
            // another way round is looked for from where the stretch began, so the route has no dead end in it; the last tries, and the way home,
            // from where it got to
            if (!last || dock == null) b.CutTo(from);
        }
        return true;
    }

    /// <summary>Has the route so far gone by stop k near enough (a line drawn back over itself, a tight curl)? Never the spot a leg ends at.</summary>
    static bool Seen(Car car, Builder b, List<Stop> stops, int k)
    {
        // it does not turn round for one its radar has seen
        return k < stops.Count - 1 && GoneBy(b, stops, k, Behind(b.Last, stops[k].X, stops[k].Y) ? car.Pass : car.Seen);
    }

    static bool GoneBy(Builder b, List<Stop> stops, int k, double near)
    {
        if (k >= stops.Count - 1) return false;
        for (int i = b.X.Count - 1; i >= 0; i -= 2) if (Dist(b.X[i], b.Y[i], stops[k].X, stops[k].Y) <= near) return true;
        return false;
    }

    /// <summary>The line a vehicle follows: corner points from where it stands, each with the stop it is (-1: only a corner of the way there).</summary>
    sealed class Guide
    {
        public readonly List<double> X = new(), Y = new();
        public readonly List<int> Stop = new();
        double[]? _left;
        public Guide(Pose from) { X.Add(from.X); Y.Add(from.Y); Stop.Add(-1); }
        public int Count => X.Count;
        public void Add(double x, double y, int stop) { X.Add(x); Y.Add(y); Stop.Add(stop); }
        /// <summary>Metres of guide left past corner k.</summary>
        public double Left(int k)
        {
            if (_left == null)
            {
                _left = new double[Count];
                for (int q = Count - 2; q >= 0; q--) _left[q] = _left[q + 1] + Dist(X[q], Y[q], X[q + 1], Y[q + 1]);
            }
            return _left[k];
        }
        public (double X, double Y) Ahead(int seg, double x, double y, double ahead) => PursuitPoint(X, Y, seg, x, y, ahead);
        /// <summary>The segment nearest to (x, y).</summary>
        public int Near(double x, double y)
        {
            int seg = 0; double near = double.MaxValue;
            for (int k = 0; k + 1 < Count; k++)
            {
                var (qx, qy) = PursuitPoint(X, Y, k, x, y, 0);
                double d = Dist(x, y, qx, qy);
                if (d <= near) { near = d; seg = k; }
            }
            return seg;
        }
    }

    /// <summary>Steers forwards along the guide by the fine look-ahead, telling pass of every stop it goes by. Ok at the end of it; else Best is
    /// the route's point where it had got furthest. Ring: the route's point it has come back to by going round once, or -1. Best -1 where the stop after the one it just went by has been gone by too.</summary>
    static (bool Ok, int Best, int Ring) Follow(DriveMap map, Car car, Builder b, Guide g, List<Stop> stops, DockTarget? dock, Action<int, int> pass)
    {
        int seg = 0, end = g.Count - 1;
        // along tracks it keeps to them: it looks a shorter way ahead, or it would cut every bend of them a little more each trip
        double Look(Pose p) { foreach (var (x, y) in b.Trail) if (Math.Abs(x - p.X) < 8 && Math.Abs(y - p.Y) < 8) return Math.Min(car.Pursuit, car.R * 0.75); return car.Pursuit; }
        double best = double.MaxValue, sinceBest = 0, kPrev = 0;
        int bestAt = b.X.Count - 1, start = bestAt;   // start: where the stretch it is on began
        bool complete = g.Stop[end] == stops.Count - 1;
        for (int step = 0; b.Len < car.MaxLeg; step++)
        {
            var p = b.Last; double look = Look(p);
            // corners behind it, or as near as its turn onto the next stretch needs
            while (seg < end - 1)
            {
                double vx = g.X[seg + 1], vy = g.Y[seg + 1], dv = Dist(p.X, p.Y, vx, vy);
                int stop = g.Stop[seg + 1];
                if (stop < 0 ? dv >= look : dv > TurnIn(car, p, vx, vy, g.X[seg + 2], g.Y[seg + 2]) && !(dv <= car.Pass && Behind(p, vx, vy)) && !InsideTurn(p, vx, vy, car.R, car.Arrive)) break;
                seg++;
                if (stop >= 0) { pass(stop, b.X.Count - 1); best = double.MaxValue; start = b.X.Count - 1; if (Seen(car, b, stops, stop + 1)) return (false, -1, -1); }
            }
            double gx = g.X[end], gy = g.Y[end], dg = Dist(p.X, p.Y, gx, gy);
            if (seg == end - 1 && complete)
            {
                if (dock is { } d)
                {
                    // home: onto the lane as soon as a clear way in without going round shows, at the latest from the staging point
                    bool stage = dg <= car.R;
                    if (stage || step % 4 == 0 && Dist(p.X, p.Y, d.MouthX, d.MouthY) <= car.DockLook) { if (LaneIn(map, car, b, d, start, stage)) return (true, 0, -1); }
                    if (stage) return (false, b.X.Count - 1, -1);
                }
                else
                {
                    if (dg <= car.Arrive) { pass(g.Stop[end], b.X.Count - 1); return (true, 0, -1); }
                    // too close and off to the side: driving on only rings it. The shortest way onto it, backing up if it must
                    if (InsideTurn(p, gx, gy, car.R, car.Arrive))
                    {
                        int i = b.X.Count - 1;
                        if (Search(map, car, b, i, gx, gy, null, car.Arrive * 0.75) || dg <= car.Pass) { pass(g.Stop[end], b.X.Count - 1); return (true, 0, -1); }
                        return (false, bestAt, -1);
                    }
                }
            }
            // back where it was, the same way round
            if (RingAt(car, b) is var ring and >= 0) return (false, bestAt, ring);
            // getting on is measured along the guide (a corridor round a rim goes away from the goal first)
            double left = Dist(p.X, p.Y, g.X[seg + 1], g.Y[seg + 1]) + g.Left(seg + 1);
            if (left < best - 1) { best = left; sinceBest = 0; bestAt = b.X.Count - 1; }
            if (sinceBest > car.StuckM) return (false, bestAt, -1);
            var (tx, ty) = g.Ahead(seg, p.X, p.Y, look);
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
            if (bestJ < 0) return (false, bestAt, -1);   // boxed in
            double kk = (-1 + 2.0 * bestJ / (car.Arcs - 1)) / car.R;
            kPrev = kk;
            var (ax, ay, ah) = Advance(p.X, p.Y, p.H, kk, car.Step);
            b.Add(ax, ay, ah, false);
            sinceBest += car.Step;
        }
        return (false, bestAt, -1);
    }

    /// <summary>The route's point where it stood the same way as now, one tightest circle ago; -1 if it has not gone round.</summary>
    static int RingAt(Car car, Builder b)
    {
        int n = b.X.Count - 1, most = (int)(car.RingM / car.Step), least = (int)(Math.PI * car.R / car.Step);
        for (int i = n - least; i >= Math.Max(b.Off, n - most); i--)
            if (Dist(b.X[i], b.Y[i], b.X[n], b.Y[n]) <= car.Arrive / 2 && Math.Abs(Math.IEEERemainder(b.H[i] - b.H[n], 2 * Math.PI)) < car.Arrive / 2 / car.R && !b.Back(i)) return i;
        return -1;
    }

    /// <summary>How far before a corner at (vx, vy) the vehicle turns for (nx, ny): where an arc of its turn radius onto the next stretch begins.</summary>
    static double TurnIn(Car car, Pose p, double vx, double vy, double nx, double ny)
    {
        double turn = Math.Abs(Math.IEEERemainder(Math.Atan2(ny - vy, nx - vx) - Math.Atan2(vy - p.Y, vx - p.X), 2 * Math.PI));
        return Math.Clamp(car.R * Math.Tan(Math.Min(turn, 3) / 2), car.Arrive, car.Pursuit);
    }

    static bool Behind(Pose p, double x, double y) => (x - p.X) * Math.Cos(p.H) + (y - p.Y) * Math.Sin(p.H) < 0;

    /// <summary>The run onto a pad's lane: the shortest clear Dubins path onto its mouth, lined up. One that goes round (over rules' three
    /// quarters of a circle of steering) only when it must; then backing round is tried first.</summary>
    static bool LaneIn(DriveMap map, Car car, Builder b, DockTarget d, int from, bool must)
    {
        Pose In(double share) => new(d.MouthX + (d.Bay.X - d.MouthX) * share, d.MouthY + (d.Bay.Y - d.MouthY) * share, d.Bay.H);
        bool Take(bool round, double share = 0)
        {
            foreach (var cand in Dubins.All(b.Last, In(share), car.R, car.Step))
            {
                if (!round && Turning(cand) > 1.5 * Math.PI || !Clear(map, cand, car.HalfW, d)) continue;
                foreach (var q in cand.Skip(1)) b.Add(q.X, q.Y, q.H, false);
                return true;
            }
            return false;
        }
        if (Take(false)) return true;
        if (!must) return false;
        int at = b.X.Count - 1;
        // a boulder before the mouth: it comes onto the lane from the side, further in (maps where it never left its pad: no way home)
        if (map.Spot(d.MouthX - Math.Cos(d.Bay.H) * car.R / 2, d.MouthY - Math.Sin(d.Bay.H) * car.R / 2, 0) == null)
            foreach (double share in LaneShares)
            {
                if (Take(false, share)) return true;
                var into = In(share);
                if (Search(map, car, b, at, into.X, into.Y, into.H, 0, d)) return true;
            }
        // seen in time (from up to dock_look_m before) it swings wide and needs no backing; else from here
        for (int back = Math.Max(from, at - (int)(car.DockLook / car.Step)); ; back = at)
        {
            if (Search(map, car, b, back, d.MouthX, d.MouthY, d.Bay.H, 0, d)) return true;
            if (back == at) break;
        }
        return Take(true);
    }

    static readonly double[] LaneShares = { 0.25, 0.5 };

    static double Turning(List<Pose> path)
    {
        double sum = 0;
        for (int k = 1; k < path.Count; k++) sum += Math.Abs(Math.IEEERemainder(path[k].H - path[k - 1].H, 2 * Math.PI));
        return sum;
    }

    const int ShuntHeadings = 48;

    /// <summary>A driver's shunting, for where the steering gets stuck: onto the guide shunt_ahead_m further along, lined up. From shunt_back_m
    /// before the spot first (seen in time, most tight corners need no reverse), then from the spot itself.</summary>
    static bool Shunt(DriveMap map, Car car, Builder b, Guide g, int from, int at)
    {
        int back = Math.Max(from, at - (int)Math.Round(car.ShuntBack / car.Step));
        int seg = g.Near(b.X[at], b.Y[at]);
        for (int go = 0; go < 3; go++)
        {
            double ahead = car.ShuntAhead * (1 + 0.5 * go);
            var (tx, ty) = g.Ahead(seg, b.X[at], b.Y[at], ahead);
            var (ux, uy) = g.Ahead(seg, b.X[at], b.Y[at], ahead + 8);
            if (map.Blocked(tx, ty)) continue;
            double? th = Dist(tx, ty, ux, uy) < 1 ? null : Math.Atan2(uy - ty, ux - tx);   // the guide's end: any heading does
            if (back < at && Search(map, car, b, back, tx, ty, th, 3 * map.World.CellM)) return true;
            if (Search(map, car, b, at, tx, ty, th, 3 * map.World.CellM)) return true;
        }
        return false;
    }

    /// <summary>The cheapest full-lock and straight moves, forward and back, from the route's point at to within near metres of (tx, ty), heading
    /// th if one is given (dock: a lane's mouth): a search over place and heading (hybrid A*, Dolgov et al. 2010), led by the distance over the
    /// fine cells and the turning left to do, and ending on a clear Dubins path onto the spot lined up wherever one shows. Backing
    /// costs back_cost times the metres and a change of gear gear_change_m. On success the route is cut back to at and the moves are added;
    /// false changes nothing. A leg's searches share rules.shunt_leg_states (the run onto a pad's lane may go to twice
    /// that, so it can still get home): past it, a stuck vehicle goes round or leaves the point out.</summary>
    static bool Search(DriveMap map, Car car, Builder b, int at, double tx, double ty, double? th, double near, DockTarget? dock = null)
    {
        if (b.Looked >= (dock == null ? car.LegStates : 2 * car.LegStates)) return false;
        var from = new Pose(b.X[at], b.Y[at], b.H[at]);
        var w = map.World;
        double cell = w.CellM;
        // the window and the distance over its open cells to the target
        int m = (int)Math.Ceiling(3 * car.R / cell);
        int si = (int)Math.Floor((from.X - w.X0) / cell), sj = (int)Math.Floor((w.Y1 - from.Y) / cell), ti = (int)Math.Floor((tx - w.X0) / cell), tj = (int)Math.Floor((w.Y1 - ty) / cell);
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
        int Key(double h, int c, bool rev) { int q = (int)Math.Round(h / (2 * Math.PI) * ShuntHeadings) % ShuntHeadings; return ((q < 0 ? q + ShuntHeadings : q) + c * ShuntHeadings) * 2 + (rev ? 1 : 0); }
        int c0 = Cell(from.X, from.Y);
        if (float.IsInfinity(far[c0])) return false;   // no way through on the fine cells either

        // what is left at least: the way over the cells, or the turn at full lock
        double Left(int c, double h) => th is { } to ? Math.Max(far[c], Math.Abs(Math.IEEERemainder(h - to, 2 * Math.PI)) * car.R) : far[c];
        List<Pose>? In(Pose p)
        {
            foreach (var cand in Dubins.All(p, new Pose(tx, ty, th!.Value), car.R, car.Step))
                if (Turning(cand) <= 1.5 * Math.PI && (dock is { } d ? Clear(map, cand, car.HalfW, d) : !cand.Any(q => BodyBlocked(map, q.X, q.Y, q.H, car.HalfW)))) return cand;
            return null;
        }
        var nodes = new List<(Pose P, int From, double K, bool Rev, double Cost)> { (from, -1, 0, false, 0) };
        List<Pose>? tail = null; double tailCost = double.MaxValue; int tailFrom = -1;
        var done = new HashSet<int>();
        var open2 = new PriorityQueue<int, double>(); open2.Enqueue(0, far[c0]);
        int moves = Math.Max(1, (int)Math.Ceiling(1.5 * cell / car.Step)), found = -1;
        while (open2.TryDequeue(out int n, out double least) && done.Count < car.ShuntStates)
        {
            if (least >= tailCost) break;   // nothing left can beat the curve in hand
            var (p, _, _, rev, cost) = nodes[n];
            int c = Cell(p.X, p.Y);
            if (!done.Add(Key(p.H, c, rev))) continue;
            if (!rev && Dist(p.X, p.Y, tx, ty) <= near && (th is not { } want || Math.Abs(Math.IEEERemainder(p.H - want, 2 * Math.PI)) < Math.PI / 6)) { found = n; break; }
            if (th != null && done.Count % 24 == 1 && Dist(p.X, p.Y, tx, ty) <= 5 * car.R && In(p) is { } curve)
            {
                double all = cost + (rev ? car.GearM : 0) + curve.Count * car.Step;
                if (all < tailCost) { tail = curve; tailCost = all; tailFrom = n; }
            }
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
                if (nc < 0 || float.IsInfinity(far[nc]) || done.Contains(Key(h, nc, back))) continue;
                double g = cost + moves * car.Step * (back ? car.BackCost : 1) + (back != rev ? car.GearM : 0);
                nodes.Add((new Pose(x, y, h), n, k, back, g));
                open2.Enqueue(nodes.Count - 1, g + Left(nc, h));
            }
        }
        b.Looked += done.Count;
        if (found < 0 && tail == null) return false;
        if (found < 0) found = tailFrom; else tail = null;
        var way = new List<int>();
        for (int n = found; n > 0; n = nodes[n].From) way.Add(n);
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
        if (tail != null) foreach (var q in tail.Skip(1)) b.Add(q.X, q.Y, q.H, false);
        return true;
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

using MarsColony.Data;
using MarsColony.Snapshot;
using MarsColony.World;

namespace MarsColony.View;

/// <summary>
/// Where the yard's lights stand: pure geometry from the layout, worked out on a worker (YardLights asks), never saved. From every airlock's
/// outer door a way is found to each place people walk to, round the buildings and the rocks as the crew go (Sim/Nav.cs has the same clearance),
/// and the ways join where that is no detour. The lamps stand beside them, one every few metres, clear of walls, cables, pipes, wheel
/// tracks, the ground the rovers turn on and every trodden path. The same layout always gives the same lamps.
/// </summary>
public static class YardPlan
{
    /// <summary>One lamp or mast. X, Y: its foot (sim metres). AimX, AimY: the middle of what it lights (a lamp's own foot). Order: 0 at the airlock
    /// to 1 at the far end, the order they come on in.</summary>
    public readonly record struct Light(bool Mast, double X, double Y, double AimX, double AimY, float Order);

    /// <summary>What it is asked with: all of it either never changes once made or is this plan's own copy.</summary>
    public sealed class Ask
    {
        public required YardRules Rules;
        public required Land? Land;
        public required FootSnap? Feet;
        public required TurnedBox[] Walls;                          // every building
        public required (double X, double Y)[] Doors;               // outside every airlock
        public required TurnedBox[] Places;                         // what people walk to
        public required TurnedBox[] Clear;                          // ground kept free: where the rovers turn
        public required List<(double X, double Y, double R)> KeepOff;   // cables, pipes, wheel tracks
        public required TurnedBox[] Yards;                          // what a mast lights
        public required (double X, double Y)[] Ships;
    }

    const double CellM = 1, BodyM = 0.45, RimM = 1.7, Look = 0.5, PathWorn = 0.6, FeetM = 1.2;
    const int MostCells = 6_000_000;

    sealed class Grid
    {
        public double X0, Y0; public int W, H;
        public bool[] Shut = null!;      // nobody walks there
        public float[] Way = null!;      // on a way: how far from the airlock along it (m), else infinity
        public int Of(double x, double y) => (int)Math.Floor((x - X0) / CellM) is var i && (int)Math.Floor((y - Y0) / CellM) is var j && i >= 0 && j >= 0 && i < W && j < H ? i + j * W : -1;
        public (double X, double Y) At(int c) => (X0 + (c % W + 0.5) * CellM, Y0 + (c / W + 0.5) * CellM);
        public void Under(in TurnedBox b, double grow, Action<int> each)
        {
            var g = b.Grow(grow);
            int i0 = Math.Max(0, (int)((g.X - g.Ex - X0) / CellM)), i1 = Math.Min(W - 1, (int)((g.X + g.Ex - X0) / CellM));
            int j0 = Math.Max(0, (int)((g.Y - g.Ey - Y0) / CellM)), j1 = Math.Min(H - 1, (int)((g.Y + g.Ey - Y0) / CellM));
            for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) if (g.Holds(X0 + (i + 0.5) * CellM, Y0 + (j + 0.5) * CellM)) each(i + j * W);
        }
    }

    public static List<Light> Make(Ask a)
    {
        var lights = new List<Light>();
        var ways = a.Doors.Length > 0 && a.Places.Length > 0 ? Ways(a) : new();
        var no = new Spots(a, ways);
        Markers(a, ways, no, lights);
        Masts(a, no, lights);
        // the order they come on in
        double far = lights.Count > 0 ? Math.Max(1, lights.Max(l => l.Order)) : 1;
        return lights.ConvertAll(l => l with { Order = (float)(l.Order / far) });
    }

    // ---------------------------------------------------------------- the ways

    /// <summary>One way: its corners, and how far from the airlock it begins (0: at the door).</summary>
    sealed record Path(List<(double X, double Y)> Points, double From);

    static List<Path> Ways(Ask a)
    {
        var r = a.Rules;
        var ways = new List<Path>();
        double Near(in TurnedBox b) { double best = double.MaxValue; foreach (var (x, y) in a.Doors) best = Math.Min(best, b.Away(x, y)); return best; }
        var places = Together(a.Places.Where(b => Near(b) <= r.LongestM).ToList(), r.OnePlaceM);
        if (places.Count == 0) return ways;

        var g = new Grid();
        double margin = 12, x1 = double.MinValue, y1 = double.MinValue;
        g.X0 = g.Y0 = double.MaxValue;
        void Take(double x, double y, double ex, double ey) { g.X0 = Math.Min(g.X0, x - ex); g.Y0 = Math.Min(g.Y0, y - ey); x1 = Math.Max(x1, x + ex); y1 = Math.Max(y1, y + ey); }
        foreach (var (x, y) in a.Doors) Take(x, y, margin, margin);
        foreach (var p in places) foreach (var b in p) Take(b.X, b.Y, b.Ex + margin, b.Ey + margin);
        (g.X0, g.Y0) = (Math.Floor(g.X0), Math.Floor(g.Y0));   // on whole metres: a base that grows does not shift the cells
        g.W = (int)Math.Ceiling((x1 - g.X0) / CellM); g.H = (int)Math.Ceiling((y1 - g.Y0) / CellM);
        if ((long)g.W * g.H > MostCells) return ways;
        int n = g.W * g.H;
        g.Shut = new bool[n]; g.Way = new float[n]; Array.Fill(g.Way, float.PositiveInfinity);
        foreach (var b in a.Walls) g.Under(b, BodyM, c => g.Shut[c] = true);
        if (a.Land is { } land)
            for (int c = 0; c < n; c++) if (!g.Shut[c] && g.At(c) is var (x, y) && !land.Map.OnFlat(x, y) && land.WalkBlocked(x, y)) g.Shut[c] = true;

        var dist = new float[n]; var back = new int[n]; Array.Fill(dist, float.PositiveInfinity);
        var touched = new List<int>(); var rim = new HashSet<int>(); var onWay = new List<int>();
        var queue = new PriorityQueue<int, (float All, float Gone)>();
        foreach (var (x, y) in a.Doors) if (Free(g, x, y) is var c and >= 0 && float.IsInfinity(g.Way[c])) { g.Way[c] = 0; onWay.Add(c); }

        foreach (var place in places.OrderBy(p => p.Min(b => Near(b))))
        {
            rim.Clear();
            foreach (var b in place) g.Under(b, RimM, c => { if (!g.Shut[c]) rim.Add(c); });
            if (rim.Count == 0 || rim.Any(c => !float.IsInfinity(g.Way[c]))) continue;   // a way goes by it already
            // looked for toward the place, and nowhere it is too far from: what is still to go at the least counts with what is gone
            double px0 = place.Min(b => b.X - b.Ex) - RimM, px1 = place.Max(b => b.X + b.Ex) + RimM, py0 = place.Min(b => b.Y - b.Ey) - RimM, py1 = place.Max(b => b.Y + b.Ey) + RimM;
            float ToGo(int c) { var (x, y) = g.At(c); double dx = Math.Max(0, Math.Max(px0 - x, x - px1)), dy = Math.Max(0, Math.Max(py0 - y, y - py1)); return (float)Math.Sqrt(dx * dx + dy * dy); }
            void Try(int c, int from, float d)
            {
                if (d >= dist[c] || d + ToGo(c) is var all && all > r.LongestM) return;
                if (float.IsInfinity(dist[c])) touched.Add(c);
                dist[c] = d; back[c] = from; queue.Enqueue(c, (all, d));
            }
            foreach (int c in touched) dist[c] = float.PositiveInfinity;
            touched.Clear(); queue.Clear();
            foreach (int c in onWay) Try(c, -1, g.Way[c] * (float)r.ShareTheWay);
            int end = -1;
            while (queue.TryDequeue(out int c, out var key))
            {
                float at = key.Gone;
                if (at > dist[c]) continue;
                if (rim.Contains(c)) { end = c; break; }
                int cx = c % g.W, cy = c / g.W;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = cx + dx, ny = cy + dy, to = nx + ny * g.W;
                        if ((dx | dy) == 0 || nx < 0 || ny < 0 || nx >= g.W || ny >= g.H || g.Shut[to]) continue;
                        if (dx != 0 && dy != 0 && (g.Shut[cx + ny * g.W] || g.Shut[nx + cy * g.W])) continue;   // no corner cut
                        Try(to, c, at + (dx != 0 && dy != 0 ? 1.41421f : 1f) * (float)CellM);
                    }
            }
            if (end < 0) continue;
            var cells = new List<int>();
            for (int c = end; c >= 0; c = back[c]) cells.Add(c);
            cells.Reverse();
            var path = new Path(Bent(a, g, Straight(g, cells)), g.Way[cells[0]]);
            ways.Add(path);
            // the ground it takes up, and how far along it that is
            double gone = path.From;
            for (int k = 1; k < path.Points.Count; k++)
            {
                var (p, q) = (path.Points[k - 1], path.Points[k]);
                double len = Far(p, q); int steps = Math.Max(1, (int)Math.Ceiling(len / (0.5 * CellM)));
                for (int s = 0; s <= steps; s++)
                {
                    int c = g.Of(p.X + (q.X - p.X) * s / steps, p.Y + (q.Y - p.Y) * s / steps);
                    float d = (float)(gone + len * s / steps);
                    if (c >= 0 && !g.Shut[c] && d < g.Way[c]) { if (float.IsInfinity(g.Way[c])) onWay.Add(c); g.Way[c] = d; }
                }
                gone += len;
            }
        }
        return ways;
    }

    static double Far((double X, double Y) p, (double X, double Y) q) => Math.Sqrt((p.X - q.X) * (p.X - q.X) + (p.Y - q.Y) * (p.Y - q.Y));

    /// <summary>The open cell nearest a point, or -1.</summary>
    static int Free(Grid g, double x, double y)
    {
        int best = -1; double near = double.MaxValue;
        for (int dy = -4; dy <= 4; dy++)
            for (int dx = -4; dx <= 4; dx++)
                if (g.Of(x + dx * CellM, y + dy * CellM) is var c and >= 0 && !g.Shut[c] && Far(g.At(c), (x, y)) is var d && d < near) (near, best) = (d, c);
        return best;
    }

    /// <summary>A way through cells as people walk it: only the corners something stands in the way of.</summary>
    static List<(double X, double Y)> Straight(Grid g, List<int> cells)
    {
        var points = new List<(double X, double Y)> { g.At(cells[0]) };
        for (int i = 0; i < cells.Count - 1;)
        {
            int j = i + 1;
            for (int k = cells.Count - 1; k > j; k--) if (Sees(g, g.At(cells[i]), g.At(cells[k]))) { j = k; break; }
            points.Add(g.At(cells[j]));
            i = j;
        }
        return points;
    }

    /// <summary>The same way bent as the feet on it are (World/WalkLine.cs), or they would walk into its lamps.</summary>
    static List<(double X, double Y)> Bent(Ask a, Grid g, List<(double X, double Y)> way)
    {
        if (a.Land is not { } land || way.Count < 2) return way;
        bool Open(double x, double y) => g.Of(x, y) is var c and >= 0 && !g.Shut[c];
        var via = new double[2 * (way.Count + MostBends)];
        for (int k = 1; k < way.Count - 1; k++) (via[2 * k - 2], via[2 * k - 1]) = way[k];
        int n = WalkLine.Bend(land.Map, way[0].X, way[0].Y, way[^1].X, way[^1].Y, via, way.Count - 2, 0, 0, 0, Open, (x0, y0, x1, y1) => Sees(g, (x0, y0), (x1, y1)));
        var bent = new List<(double X, double Y)> { way[0] };
        for (int k = 0; k < n; k++) bent.Add((via[2 * k], via[2 * k + 1]));
        bent.Add(way[^1]);
        return bent;
    }
    const int MostBends = 48;

    static bool Sees(Grid g, (double X, double Y) p, (double X, double Y) q)
    {
        int steps = (int)Math.Ceiling(Far(p, q) / (0.4 * CellM));
        for (int s = 1; s < steps; s++) if (g.Of(p.X + (q.X - p.X) * s / steps, p.Y + (q.Y - p.Y) * s / steps) is var c && (c < 0 || g.Shut[c])) return false;
        return true;
    }

    /// <summary>Boxes in groups, each within gap of another one of its group.</summary>
    static List<List<TurnedBox>> Together(List<TurnedBox> all, double gap)
    {
        var groups = new List<List<TurnedBox>>();
        var left = new List<TurnedBox>(all);
        while (left.Count > 0)
        {
            var one = new List<TurnedBox> { left[0] };
            left.RemoveAt(0);
            for (int k = 0; k < one.Count; k++)
                for (int i = left.Count - 1; i >= 0; i--)
                {
                    var (b, o) = (one[k], left[i]);
                    if (Math.Abs(b.X - o.X) > b.Ex + o.Ex + gap || Math.Abs(b.Y - o.Y) > b.Ey + o.Ey + gap || b.GapTo(o).Gap > gap) continue;
                    one.Add(o); left.RemoveAt(i);
                }
            groups.Add(one);
        }
        return groups;
    }

    // ---------------------------------------------------------------- where a pole may stand

    /// <summary>What a pole keeps clear of, sorted into squares so a base for a thousand asks only what is near.</summary>
    sealed class Spots
    {
        const double SquareM = 12;
        readonly Dictionary<(int, int), List<int>> _boxes = new(), _off = new(), _lines = new();
        readonly List<(TurnedBox Box, double M)> _box = new();
        readonly List<(double X, double Y, double R)> _round;
        readonly List<((double X, double Y) A, (double X, double Y) B)> _line = new();
        readonly double _wayM;
        readonly Ask _a;

        public Spots(Ask a, List<Path> ways)
        {
            _a = a;
            double clear = a.Rules.Marker.ClearM;
            _wayM = clear;
            foreach (var b in a.Walls) Add(b, clear);
            foreach (var b in a.Clear) Add(b, 0);
            _round = a.KeepOff;
            for (int k = 0; k < _round.Count; k++) Put(_off, _round[k].X, _round[k].Y, _round[k].R, _round[k].R, k);
            foreach (var w in ways)
                for (int k = 1; k < w.Points.Count; k++)
                {
                    var (p, q) = (w.Points[k - 1], w.Points[k]);
                    _line.Add((p, q));
                    Put(_lines, (p.X + q.X) / 2, (p.Y + q.Y) / 2, Math.Abs(p.X - q.X) / 2 + clear, Math.Abs(p.Y - q.Y) / 2 + clear, _line.Count - 1);
                }
        }

        void Add(in TurnedBox b, double m) { _box.Add((b, m)); Put(_boxes, b.X, b.Y, b.Ex + m, b.Ey + m, _box.Count - 1); }

        static void Put(Dictionary<(int, int), List<int>> to, double x, double y, double ex, double ey, int what)
        {
            for (int j = (int)Math.Floor((y - ey) / SquareM); j <= (int)Math.Floor((y + ey) / SquareM); j++)
                for (int i = (int)Math.Floor((x - ex) / SquareM); i <= (int)Math.Floor((x + ex) / SquareM); i++)
                {
                    if (!to.TryGetValue((i, j), out var l)) to[(i, j)] = l = new();
                    l.Add(what);
                }
        }

        public bool Fits(double x, double y, double more = 0)
        {
            var at = ((int)Math.Floor(x / SquareM), (int)Math.Floor(y / SquareM));
            if (_boxes.TryGetValue(at, out var boxes)) foreach (int k in boxes) if (_box[k].Box.Holds(x, y, _box[k].M + more)) return false;
            if (_off.TryGetValue(at, out var off)) foreach (int k in off) if (Far((_round[k].X, _round[k].Y), (x, y)) < _round[k].R) return false;
            if (_lines.TryGetValue(at, out var lines)) foreach (int k in lines) if (From(_line[k].A, _line[k].B, (x, y)) < _wayM) return false;
            if (_a.Land is { } land && !land.Map.OnFlat(x, y) && land.WalkBlocked(x, y)) return false;
            return Worn(x, y) < PathWorn;
        }

        /// <summary>How trodden the ground is: 0 not at all, 1 a road.</summary>
        double Worn(double x, double y)
        {
            if (_a.Feet is not { } f) return 0;
            int i = (int)Math.Floor((x - f.X0) / f.CellM), j = (int)Math.Floor((f.Y1 - y) / f.CellM);
            return i < 0 || j < 0 || i >= f.W || j >= f.D ? 0 : f.Level[i + j * f.W] / 255.0;
        }

        static double From((double X, double Y) a, (double X, double Y) b, (double X, double Y) p)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y, l2 = dx * dx + dy * dy, t = l2 > 0 ? Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / l2, 0, 1) : 0;
            return Far((a.X + dx * t, a.Y + dy * t), p);
        }
    }

    // ---------------------------------------------------------------- the lamps along the ways

    static void Markers(Ask a, List<Path> ways, Spots spots, List<Light> into)
    {
        var m = a.Rules.Marker;
        double apart = m.EveryM * 0.72;   // ways that run close together share their lamps
        Dictionary<(int, int), List<(double X, double Y)>> near = new();   // typed: with var the .NET 8 SDK takes it for maybe-null below
        (int, int) Square(double x, double y) => ((int)Math.Floor(x / apart), (int)Math.Floor(y / apart));
        bool Alone(double x, double y)
        {
            var (i, j) = Square(x, y);
            for (int dj = -1; dj <= 1; dj++) for (int di = -1; di <= 1; di++)
                if (near.TryGetValue((i + di, j + dj), out var l)) foreach (var o in l) if (Far(o, (x, y)) < apart) return false;
            return true;
        }
        bool Stand(double x, double y, double ux, double uy, double order)
        {
            foreach (double side in new[] { m.AsideM, -m.AsideM })
            {
                double lx = x + uy * side, ly = y - ux * side;
                if (!Alone(lx, ly) || !spots.Fits(lx, ly)) continue;
                into.Add(new Light(false, lx, ly, lx, ly, (float)order));
                var sq = Square(lx, ly);
                if (!near.TryGetValue(sq, out var l)) near[sq] = l = new();
                l.Add((lx, ly));
                return true;
            }
            return false;
        }
        foreach (var w in ways)
        {
            double all = 0, next = w.From > 0 ? 0 : m.FirstM;
            for (int k = 1; k < w.Points.Count; k++)
            {
                var (p, q) = (w.Points[k - 1], w.Points[k]);
                double len = Far(p, q);
                if (len <= 0) continue;
                double ux = (q.X - p.X) / len, uy = (q.Y - p.Y) / len;
                for (; next <= all + len; next += Look)
                {
                    double s = next - all, x = p.X + ux * s, y = p.Y + uy * s;
                    if (Stand(x, y, ux, uy, w.From + next)) next += m.EveryM - Look;
                }
                all += len;
                // the last lamp stands where the way ends, a step before the wall
                if (k == w.Points.Count - 1) for (double s = len; s > Math.Max(0, len - 3); s -= Look) if (Stand(p.X + ux * s, p.Y + uy * s, ux, uy, w.From + all)) break;
            }
        }
    }

    // ---------------------------------------------------------------- the masts

    static void Masts(Ask a, Spots spots, List<Light> into)
    {
        var m = a.Rules.Mast;
        double Order(double x, double y) { double best = double.MaxValue; foreach (var d in a.Doors) best = Math.Min(best, Far(d, (x, y))); return a.Doors.Length > 0 ? Math.Min(best, a.Rules.LongestM) : 0; }
        void Raise(double x, double y, bool ship)
        {
            // round the middle of the yard, to one side of it as the usual view has it (from the south-west): neither before the crates nor behind them
            (double X, double Y)? best = null; double most = double.MinValue;
            for (double off = m.StandsOffM; off <= m.StandsOffM + 4 && best == null; off += 1)
                for (int k = 0; k < 24; k++)
                {
                    double t = k * Math.PI / 12, px = x + Math.Cos(t) * off, py = y + Math.Sin(t) * off;
                    if (!spots.Fits(px, py, FeetM) || a.Ships.Any(s => Far(s, (px, py)) < 6)) continue;
                    double good = ship ? py : Math.Abs((px - x) - (py - y)) + 0.05 * Order(px, py);   // the ships come down in rows that run on south: north of them is never in the way
                    if (good > most) (most, best) = (good, (px, py));
                }
            if (best is { } at) into.Add(new Light(true, at.X, at.Y, x, y, (float)Order(at.X, at.Y)));
        }
        foreach (var yard in Together(a.Yards.ToList(), Math.Max(0, m.OneForM - 6)).Select(g => (X: g.Average(b => b.X), Y: g.Average(b => b.Y))).OrderBy(y => Order(y.X, y.Y))) Raise(yard.X, yard.Y, false);
        var ships = a.Ships.Select(s => new TurnedBox(s.X, s.Y, 2, 2, 1, 0)).ToList();
        foreach (var g in Together(ships, m.OneForM - 4)) Raise(g.Average(b => b.X), g.Average(b => b.Y), true);
    }
}

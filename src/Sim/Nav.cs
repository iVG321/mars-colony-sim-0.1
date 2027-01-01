using MarsColony.Data;
using MarsColony.World;

namespace MarsColony.Sim;

/// <summary>
/// Walking routes (ARCHITECTURE.md section 6: shared path maps to common places). Derived from the model, like the model never saved:
/// a new layout makes a new map.
///
/// Outside: one walking grid per site (a box round the site's buildings plus a margin, every building's footprint blocked with a body's
/// clearance), and one shared distance field per place the crew walk to (a building's standing spot), made the first time anyone walks
/// there. A colonist follows the field downhill from where they stand and keeps only the corners (line of sight), so a walk of any length
/// costs a few hundred cell reads, whatever the crew count. A leg with a clear line costs one line check and no field at all.
/// Inside: the rooms of a site are a graph, joined where two footprints meet (a dock), and a walk between rooms goes through each door.
///
/// Quarried from the old game's Pathfinder (8-way steps, no corner cutting, footprints grown by a body's clearance, nearest free cell,
/// corners kept by line of sight), not its shape: no per-colonist A*, no statics, no wear. The map (World layer) blocks its cells too:
/// boulders, rims, pits, outcrops and ground steeper than the walk limit (terrain.slopes.walk_max), read once when a site's grid is made (levelled ground is clear);
/// on the flat build zone it blocks nothing, so a start costs what it did. A walk with an end off the site's grid (a survey spot out on
/// the map) gets a grid of its own on the map's 2 m cells, made for that walk and dropped (FarGrid).
/// The fields are filled lazily under one lock: a field is a pure function of the layout, so who asks first never changes an answer.
/// </summary>
internal sealed class NavMap
{
    const ushort Far = ushort.MaxValue;
    const int Straight = 10, Diagonal = 14;
    static readonly int[] StepX = { 1, -1, 0, 0, 1, -1, 1, -1 };
    static readonly int[] StepY = { 0, 0, 1, -1, 1, 1, -1, -1 };

    readonly Model _m;
    readonly double _cell, _body, _pass, _margin, _dockGap, _farMargin;
    readonly object _gate = new();

    // per site, the grid: origin (world m), size in cells, blocked cells; made on first use
    readonly Grid?[] _grid;
    // the grids of the map this one replaced: a site whose footprints did not change keeps its grid and every field on it
    readonly Grid?[] _inherit;
    // scratch, used under the lock
    ushort[] _tmp = Array.Empty<ushort>();
    readonly List<int> _path = new();
    const int Buckets = Diagonal + 1;
    readonly int[][] _bucket = Enumerable.Range(0, Buckets).Select(_ => new int[256]).ToArray();
    readonly int[] _bucketN = new int[Buckets];

    void Push(int bk, int c)
    {
        if (_bucketN[bk] == _bucket[bk].Length) Array.Resize(ref _bucket[bk], _bucket[bk].Length * 2);
        _bucket[bk][_bucketN[bk]++] = c;
    }

    // rooms: per site, the indoor buildings and the doors between them (made in the constructor: a few per site)
    readonly int[] _roomStart, _roomList;
    readonly List<(int A, int B, double X, double Y)>[] _doors;

    sealed class Grid
    {
        public double X0, Y0, Cell;
        public int W, H;
        public bool[] Blocked = Array.Empty<bool>();
        // the footprints in the box grown by the pass clearance, for line checks against the real shapes: x0, x1, y0, y1 of the upright box
        // round each, then its centre, half sizes and turn (cos, sin)
        public double[] Box = Array.Empty<double>();
        // the cells the map blocks (rocks, rims, steep ground), for line checks; null when the box holds none (the flat zone)
        public bool[]? Rough;
        // the distance fields made on this grid, by their seed cell (locked on itself: a grid can outlive its map, see the constructor)
        public readonly Dictionary<int, ushort[]> Fields = new();
    }


    internal NavMap(Model m, NavMap? old)
    {
        _m = m;
        var crew = m.Data.Crew;
        _cell = crew.Need("nav_cell_m"); _body = crew.Need("nav_body_m"); _pass = crew.Need("nav_pass_m"); _margin = crew.Need("nav_margin_m"); _dockGap = crew.Need("nav_dock_gap_m");
        _farMargin = crew.Need("nav_far_margin_m");
        _free = Free; _clear = (ax, ay, bx, by) => Clear(_on, _box.AsSpan(0, _boxN), ax, ay, bx, by) && Free((ax * 2 + bx) / 3, (ay * 2 + by) / 3) && Free((ax + bx * 2) / 3, (ay + by * 2) / 3);
        int S = m.SiteId.Length;
        _grid = new Grid?[S];
        _inherit = old != null && old._grid.Length == S ? (Grid?[])old._grid.Clone() : new Grid?[S];
        // rooms per site, in building order
        _roomStart = new int[S + 1];
        for (int b = 0; b < m.BuildingCount; b++) if (m.BIndoor[b]) _roomStart[m.BSite[b] + 1]++;
        for (int s = 0; s < S; s++) _roomStart[s + 1] += _roomStart[s];
        _roomList = new int[_roomStart[S]];
        var fill = (int[])_roomStart.Clone();
        for (int b = 0; b < m.BuildingCount; b++) if (m.BIndoor[b]) _roomList[fill[m.BSite[b]]++] = b;
        _doors = new List<(int, int, double, double)>[m.BuildingCount];
        for (int s = 0; s < S; s++)
            for (int p = _roomStart[s]; p < _roomStart[s + 1]; p++)
                for (int q = p + 1; q < _roomStart[s + 1]; q++)
                {
                    int a = _roomList[p], b = _roomList[q];
                    if (m.BShut[a] || m.BShut[b]) continue; // shut off for a hole: no way in or out
                    foreach (var d in Doors(a, b))
                    {
                        (_doors[a] ??= new()).Add((a, b, d.X, d.Y));
                        (_doors[b] ??= new()).Add((b, a, d.X, d.Y));
                    }
                }
    }

    bool[]? _withHome;

    /// <summary>Room b is its site's first home, or joined to it through any number of rooms: the heat pipe's water runs through all of them. One shut off for a hole is not, nor what lies behind it.</summary>
    public bool WithHome(int b)
    {
        if (_withHome is { } known) return known[b];
        var with = new bool[_m.BuildingCount]; var todo = new Queue<int>();
        foreach (int home in _m.SiteHome) if (home >= 0 && !with[home]) { with[home] = true; todo.Enqueue(home); }
        while (todo.Count > 0) foreach (var d in _doors[todo.Dequeue()] ?? new()) if (!with[d.B]) { with[d.B] = true; todo.Enqueue(d.B); }
        _withHome = with;
        return with[b];
    }

    /// <summary>Where two rooms meet: their footprints touch (within the dock gap) along a shared stretch at least a body wide. The door is
    /// the middle of that stretch, on the line between them. Rooms may stand wall to wall without a way through: their hatches have to meet too.</summary>
    (double X, double Y)? Door(int a, int b)
        => AngledDoor(a, b) is { } hatch ? hatch : WallDoor(a, b) is { } door && Placement.Hatch(_m.BDef[a], _m.BX[a], _m.BY[a], _m.BRot[a], _m.BDef[b], _m.BX[b], _m.BY[b], _m.BRot[b]) != null ? door : null;

    /// <summary>Every way through between two rooms: a door wherever their door spots meet.</summary>
    IEnumerable<(double X, double Y)> Doors(int a, int b)
    {
        var m = _m;
        if (m.Data.OldRooms) { if (Door(a, b) is { } one) yield return one; yield break; }
        if (Door(a, b) != null) foreach (var h in Placement.Hatches(m.BDef[a], m.BX[a], m.BY[a], m.BRot[a], m.BDef[b], m.BX[b], m.BY[b], m.BRot[b])) yield return h;
    }

    (double X, double Y)? WallDoor(int a, int b)
    {
        var m = _m;
        if (!m.BBox[a].Square || !m.BBox[b].Square) return TurnedDoor(m.BBox[a], m.BBox[b]);
        double gx = Math.Abs(m.BX[a] - m.BX[b]) - m.BHalfX[a] - m.BHalfX[b];
        double gy = Math.Abs(m.BY[a] - m.BY[b]) - m.BHalfY[a] - m.BHalfY[b];
        double minWidth = 2 * _body;
        if (gx <= _dockGap && gx >= -0.5 && gy < -minWidth)
        {
            // side by side along x: the shared stretch is in y
            double y0 = Math.Max(m.BY[a] - m.BHalfY[a], m.BY[b] - m.BHalfY[b]), y1 = Math.Min(m.BY[a] + m.BHalfY[a], m.BY[b] + m.BHalfY[b]);
            double xa = m.BX[a] + Math.Sign(m.BX[b] - m.BX[a]) * m.BHalfX[a], xb = m.BX[b] + Math.Sign(m.BX[a] - m.BX[b]) * m.BHalfX[b];
            return ((xa + xb) / 2, (y0 + y1) / 2);
        }
        if (gy <= _dockGap && gy >= -0.5 && gx < -minWidth)
        {
            double x0 = Math.Max(m.BX[a] - m.BHalfX[a], m.BX[b] - m.BHalfX[b]), x1 = Math.Min(m.BX[a] + m.BHalfX[a], m.BX[b] + m.BHalfX[b]);
            double ya = m.BY[a] + Math.Sign(m.BY[b] - m.BY[a]) * m.BHalfY[a], yb = m.BY[b] + Math.Sign(m.BY[a] - m.BY[b]) * m.BHalfY[b];
            return ((x0 + x1) / 2, (ya + yb) / 2);
        }
        return null;
    }

    /// <summary>The same for rooms at an angle: only walls that lie flat against each other have a door, worked out in the first room's frame.</summary>
    (double X, double Y)? TurnedDoor(in TurnedBox a, in TurnedBox b)
    {
        // what is between their turns: a quarter turn swaps the second one's sides, anything else is no flat wall
        double c = Math.Abs(a.C * b.C + a.S * b.S), s = Math.Abs(a.S * b.C - a.C * b.S);
        if (Math.Min(c, s) > 1e-3) return null;
        var (bx, by) = a.Local(b.X, b.Y);
        double hx = c > s ? b.Hx : b.Hy, hy = c > s ? b.Hy : b.Hx, width = 2 * _body;
        double gx = Math.Abs(bx) - a.Hx - hx, gy = Math.Abs(by) - a.Hy - hy;
        if (gx <= _dockGap && gx >= -0.5 && gy < -width)
            return a.World(Math.Sign(bx) * (a.Hx + gx / 2), (Math.Max(-a.Hy, by - hy) + Math.Min(a.Hy, by + hy)) / 2);
        if (gy <= _dockGap && gy >= -0.5 && gx < -width)
            return a.World((Math.Max(-a.Hx, bx - hx) + Math.Min(a.Hx, bx + hx)) / 2, Math.Sign(by) * (a.Hy + gy / 2));
        return null;
    }

    /// <summary>Rooms joined by a hatch at an angle (a bent passage): no flat wall between them, the way through is where the hatches meet.</summary>
    (double X, double Y)? AngledDoor(int a, int b)
    {
        var m = _m;
        if (m.BDef[a].BendOf == null && m.BDef[b].BendOf == null) return null;
        double reach = m.BHalfX[a] + m.BHalfX[b] + m.BHalfY[a] + m.BHalfY[b] + _dockGap;
        if (Math.Abs(m.BX[a] - m.BX[b]) > reach || Math.Abs(m.BY[a] - m.BY[b]) > reach) return null;
        return Placement.Hatch(m.BDef[a], m.BX[a], m.BY[a], m.BRot[a], m.BDef[b], m.BX[b], m.BY[b], m.BRot[b]);
    }

    /// <summary>Is room b the only way between two rooms that open onto it?</summary>
    public bool Joins(int b)
    {
        if (_doors[b] is not { Count: > 1 } ds) return false;
        var seen = new HashSet<int> { b, ds[0].B };
        var todo = new Queue<int>(); todo.Enqueue(ds[0].B);
        while (todo.Count > 0)
            foreach (var d in _doors[todo.Dequeue()] ?? new()) if (seen.Add(d.B)) todo.Enqueue(d.B);
        return ds.Any(d => !seen.Contains(d.B));
    }

    /// <summary>Would any room at its site, standing, shut or being built, lose its way to the first home if room b were gone? Unlike Joins
    /// it sees through shut hatches: a room closed up today is wanted tomorrow.</summary>
    public bool CutsOff(int b)
    {
        var m = _m;
        int home = m.SiteHome[m.BSite[b]];
        if (home < 0 || home == b) return true;
        var rooms = new List<int>();
        for (int k = 0; k < m.BuildingCount; k++) if (k != b && m.BSite[k] == m.BSite[b] && m.BDef[k].Pressurised && m.BDef[k].Fit == null) rooms.Add(k);
        var near = rooms.Where(k => Door(k, b) != null).ToHashSet();
        near.Remove(home);
        return near.Any(k => !Reaches(k));

        bool Reaches(int from)
        {
            var seen = new HashSet<int> { from };
            var todo = new Queue<int>(); todo.Enqueue(from);
            while (todo.Count > 0)
            {
                int at = todo.Dequeue();
                if (at == home) return true;
                foreach (int k in rooms) if (!seen.Contains(k) && Door(at, k) != null) { seen.Add(k); todo.Enqueue(k); }
            }
            return false;
        }
    }

    // ---------------------------------------------------------------- inside

    /// <summary>The doors on a walk inside from (x0, y0) in room <paramref name="from"/> to room <paramref name="to"/>: the fewest doors
    /// (rooms in building order break ties). Writes the door points into via (x, y pairs); returns how many, 0 for the same room or no way
    /// through (then the walk is the old straight line).</summary>
    public int Inside(int site, double x0, double y0, int from, int to, Span<double> via)
    {
        var m = _m;
        int here = RoomAt(site, x0, y0);
        if (here >= 0) from = here;
        if (from == to || from < 0 || to < 0 || !m.BIndoor[from] || !m.BIndoor[to]) return 0;
        int r0 = _roomStart[site], n = _roomStart[site + 1] - r0;
        if (n <= 1) return 0;
        Span<int> back = n <= 128 ? stackalloc int[n] : new int[n];
        Span<int> queue = n <= 128 ? stackalloc int[n] : new int[n];
        back.Fill(-2);
        int Local(int b) { for (int k = 0; k < n; k++) if (_roomList[r0 + k] == b) return k; return -1; }
        int start = Local(from), goal = Local(to);
        if (start < 0 || goal < 0) return 0;
        int head = 0, tail = 0;
        queue[tail++] = start; back[start] = -1;
        while (head < tail && back[goal] == -2)
        {
            int k = queue[head++];
            var ds = _doors[_roomList[r0 + k]];
            if (ds == null) continue;
            foreach (var d in ds)
            {
                int j = Local(d.B);
                if (j >= 0 && back[j] == -2) { back[j] = k; queue[tail++] = j; }
            }
        }
        if (back[goal] == -2) return 0;
        int count = 0;
        for (int k = goal; back[k] >= 0; k = back[k]) count++;
        if (count * 2 > via.Length) return 0;
        int w = count;
        Span<int> rooms = count <= 128 ? stackalloc int[count] : new int[count];
        for (int k = goal; back[k] >= 0; k = back[k]) rooms[--w] = _roomList[r0 + k];
        double px = x0, py = y0; int now = from;
        foreach (int b in rooms)
        {
            // of the doors between the two, the one least out of the way
            double best = double.MaxValue, dx = px, dy = py;
            foreach (var d in _doors[now]!)
            {
                if (d.B != b) continue;
                double far = Math.Sqrt((d.X - px) * (d.X - px) + (d.Y - py) * (d.Y - py)) + Math.Sqrt((d.X - m.BX[b]) * (d.X - m.BX[b]) + (d.Y - m.BY[b]) * (d.Y - m.BY[b]));
                if (far < best - 1e-9) (best, dx, dy) = (far, d.X, d.Y);
            }
            via[2 * w] = px = dx; via[2 * w + 1] = py = dy; w++; now = b;
        }
        return count;
    }

    /// <summary>The room of a site that holds a point (a body's clearance of slack), or -1.</summary>
    public int RoomAt(int site, double x, double y)
    {
        var m = _m;
        for (int p = _roomStart[site]; p < _roomStart[site + 1]; p++)
        {
            int b = _roomList[p];
            if (m.BBox[b].Holds(x, y, _body)) return b;
        }
        return -1;
    }

    // ---------------------------------------------------------------- outside

    /// <summary>The corners of a walk outside at a site from (x0, y0) to (x1, y1), round every building. shared: the field seeded on
    /// (sx, sy) is kept for everyone who walks there (a building's standing spot); false for a one-off spot (a field for this walk only). Writes the
    /// corners into via (x, y pairs, the ends not included); returns how many (0: a straight line is clear, or there is no way round:
    /// then the walk is the old straight line, never a stuck colonist).
    /// The way is then bent as people walk (World/WalkLine.cs): who and when they set off give this walk its own small straying.
    /// (ox, oy): the standing spot of the building they leave (NaN: none). A way between two buildings is worked out from the same end whichever
    /// way it is walked, and turned round for the other: ties and corners fall differently from the two ends, and going and coming wore two paths.</summary>
    public int Outside(int site, double x0, double y0, double x1, double y1, bool shared, double sx, double sy, double ox, double oy, int who, double when, Span<double> via)
    {
        // only from about that spot: the field seeded on it must lead to where they really stand
        bool back = (ox - x0) * (ox - x0) + (oy - y0) * (oy - y0) < AboutSpotM * AboutSpotM && (ox < sx || ox == sx && oy < sy);
        if (back) { (x0, y0, x1, y1) = (x1, y1, x0, y0); (sx, sy) = (ox, oy); }
        lock (_gate)
        {
            var g = GridOf(site);
            // an end off the site's grid (a survey spot out on the map): a grid for this walk alone, on the map's own cells
            if (!OnGrid(g, x0, y0) || !OnGrid(g, x1, y1)) { g = FarGrid(x0, y0, x1, y1); shared = false; }
            int n = Corners(g, x0, y0, x1, y1, shared, sx, sy, via);
            Near(g, x0, y0, x1, y1, via[..(2 * n)]);
            double side = who * 0.7548776662 % 1 * 2 - 1, sway = (who * 0.5698402910 + when * 0.0137) % 1;   // neighbours in the list far apart
            n = WalkLine.Bend(_m.Land, x0, y0, x1, y1, via, n, _m.World.Walks.StrayM, side, sway, _free, _clear);
            if (back)
                for (int a = 0, b = n - 1; a < b; a++, b--)
                {
                    (via[2 * a], via[2 * b]) = (via[2 * b], via[2 * a]);
                    (via[2 * a + 1], via[2 * b + 1]) = (via[2 * b + 1], via[2 * a + 1]);
                }
            return n;
        }
    }
    const double AboutSpotM = 10;

    // what bending a way asks of the ground: the footprints about it and the grid it is on (scratch, used under the lock)
    Grid _on = null!;
    double[] _box = new double[64 * BoxLen];
    int _boxN;
    readonly Func<double, double, bool> _free;
    readonly Func<double, double, double, double, bool> _clear;

    /// <summary>Keeps the footprints a bent way could come near: a base for a thousand has hundreds, a walk passes a few.</summary>
    void Near(Grid g, double x0, double y0, double x1, double y1, ReadOnlySpan<double> via)
    {
        double ax = Math.Min(x0, x1), bx = Math.Max(x0, x1), ay = Math.Min(y0, y1), by = Math.Max(y0, y1), far = 2 * (_m.World.Walks.BendM + _m.World.Walks.StrayM) + _body + 5;   // 5: the most a stone pushes it on top
        for (int k = 0; k < via.Length; k += 2) { ax = Math.Min(ax, via[k]); bx = Math.Max(bx, via[k]); ay = Math.Min(ay, via[k + 1]); by = Math.Max(by, via[k + 1]); }
        ax -= far; ay -= far; bx += far; by += far;
        _on = g; _boxN = 0;
        var box = g.Box;
        for (int k = 0; k < box.Length; k += BoxLen)
        {
            if (box[k] > bx || box[k + 1] < ax || box[k + 2] > by || box[k + 3] < ay) continue;
            if (_boxN + BoxLen > _box.Length) Array.Resize(ref _box, _box.Length * 2);
            Array.Copy(box, k, _box, _boxN, BoxLen); _boxN += BoxLen;
        }
    }

    /// <summary>Is there room for a body at a point: off every footprint by its clearance, and on ground people walk on?</summary>
    bool Free(double x, double y)
    {
        double more = _body - _pass;
        for (int k = 0; k < _boxN; k += BoxLen)
        {
            if (x < _box[k] - more || x > _box[k + 1] + more || y < _box[k + 2] - more || y > _box[k + 3] + more) continue;
            if (_box[k + 9] == 0 || new TurnedBox(_box[k + 4], _box[k + 5], _box[k + 6], _box[k + 7], _box[k + 8], _box[k + 9]).Holds(x, y, more)) return false;
        }
        return _on.Rough is not { } rough || !(OnGrid(_on, x, y) && rough[CellX(_on, x) + CellY(_on, y) * _on.W]) && !_m.Land.WalkBlocked(x, y);
    }

    /// <summary>The corners of the straight way round what stands there.</summary>
    int Corners(Grid g, double x0, double y0, double x1, double y1, bool shared, double sx, double sy, Span<double> via)
    {
        if (Clear(g, x0, y0, x1, y1)) return 0;
        ushort[] field;
        if (shared)
        {
            int key = Math.Clamp(CellX(g, sx), 0, g.W - 1) + Math.Clamp(CellY(g, sy), 0, g.H - 1) * g.W;
            lock (g.Fields)
                if (!g.Fields.TryGetValue(key, out field!)) g.Fields[key] = field = MakeField(g, sx, sy, null);
        }
        else field = MakeField(g, x1, y1, _tmp.Length >= g.W * g.H ? _tmp : (_tmp = new ushort[g.W * g.H]));
        int s = FreeNear(g, CellX(g, x0), CellY(g, y0), field);
        if (s < 0) return 0;
        // downhill to the seed, cell by cell
        _path.Clear();
        int c = s, guard = g.W * g.H;
        _path.Add(c);
        while (field[c] > 0 && guard-- > 0)
        {
            int best = -1; ushort bestD = field[c];
            for (int k = 0; k < 8; k++)
            {
                int n = Step(g, c, k);
                if (n >= 0 && field[n] < bestD) { bestD = field[n]; best = n; }
            }
            if (best < 0) break;
            c = best;
            _path.Add(c);
        }
        // the corners: from each kept point, a far point on the path still in plain sight
        int count = 0;
        double ax = x0, ay = y0;
        int i = -1, last = _path.Count; // points: path cells 0..last-1, then the goal (index last); i = -1 is the start
        while (true)
        {
            int j = i + 1; // the next point is taken even out of sight (a start inside a grown footprint steps out to its free cell)
            // looked for in doubling strides, then halving ones: a line past a rock is long, and asking cell by cell walked it dozens of times
            int stride = 1;
            while (j < last && SeeFrom(g, ax, ay, Math.Min(last, j + stride), x1, y1)) { j = Math.Min(last, j + stride); stride *= 2; }
            for (stride /= 2; stride > 0 && j < last; stride /= 2)
                if (j + stride <= last && SeeFrom(g, ax, ay, j + stride, x1, y1)) j += stride;
            if (j >= last) break;
            if (2 * count + 2 > via.Length) break; // too many corners: the rest of the way is straight
            var (px, py) = Centre(g, _path[j]);
            via[2 * count] = px; via[2 * count + 1] = py; count++;
            (ax, ay) = (px, py);
            i = j;
        }
        return count;
    }

    bool SeeFrom(Grid g, double ax, double ay, int k, double x1, double y1)
    {
        var (bx, by) = k >= _path.Count ? (x1, y1) : Centre(g, _path[k]);
        return Clear(g, ax, ay, bx, by);
    }

    Grid GridOf(int site)
    {
        if (_grid[site] is { } done) return done;
        var m = _m;
        double minX = m.SiteX[site], maxX = minX, minY = m.SiteY[site], maxY = minY;
        for (int b = 0; b < m.BuildingCount; b++)
        {
            if (m.BSite[b] != site || m.BField[b]) continue;   // a dig site out in the field: walks to it are far walks, the base's grid stays small
            minX = Math.Min(minX, m.BX[b] - m.BHalfX[b]); maxX = Math.Max(maxX, m.BX[b] + m.BHalfX[b]);
            minY = Math.Min(minY, m.BY[b] - m.BHalfY[b]); maxY = Math.Max(maxY, m.BY[b] + m.BHalfY[b]);
        }
        var g = new Grid { X0 = minX - _margin, Y0 = minY - _margin, Cell = _cell };
        g.W = (int)Math.Ceiling((maxX - minX + 2 * _margin) / _cell);
        g.H = (int)Math.Ceiling((maxY - minY + 2 * _margin) / _cell);
        g.Blocked = new bool[g.W * g.H];
        Stamp(g);
        // the map's own blocked ground under the box: a rock or a rim is a footprint like any other
        var world = m.World;
        if (!(g.X0 >= world.Flat.X0 && g.X0 + g.W * _cell <= world.Flat.X1 && g.Y0 >= world.Flat.Y0 && g.Y0 + g.H * _cell <= world.Flat.Y1))
        {
            var rough = new bool[g.W * g.H];
            bool any = false;
            for (int y = 0; y < g.H; y++)
                for (int x = 0; x < g.W; x++)
                    if (m.Land.WalkBlocked(g.X0 + (x + 0.5) * _cell, g.Y0 + (y + 0.5) * _cell)) { rough[x + y * g.W] = true; g.Blocked[x + y * g.W] = true; any = true; }
            if (any) g.Rough = rough;
        }
        // the same footprints as on the map before: its grid, fields and all (a building placed elsewhere costs this site nothing)
        if (_inherit[site] is { } was && was.W == g.W && was.H == g.H && was.X0 == g.X0 && was.Y0 == g.Y0 && was.Box.AsSpan().SequenceEqual(g.Box)) g = was;
        _inherit[site] = null;
        return _grid[site] = g;
    }

    /// <summary>Blocks the cells under every building's footprint and keeps the footprints for the line of sight.</summary>
    void Stamp(Grid g)
    {
        var m = _m;
        double cell = g.Cell, x1 = g.X0 + g.W * cell, y1 = g.Y0 + g.H * cell;
        var box = new List<double>();
        // every footprint in the box (a neighbour site's too), grown by a body's clearance: a cell is blocked when its centre is inside
        for (int b = 0; b < m.BuildingCount; b++)
        {
            var body = m.BBox[b].Grow(_body); var pass = m.BBox[b].Grow(_pass);
            double hx = body.Ex, hy = body.Ey;
            if (m.BX[b] + hx < g.X0 || m.BX[b] - hx > x1 || m.BY[b] + hy < g.Y0 || m.BY[b] - hy > y1) continue;
            double px = pass.Ex, py = pass.Ey;
            box.Add(m.BX[b] - px); box.Add(m.BX[b] + px); box.Add(m.BY[b] - py); box.Add(m.BY[b] + py);
            box.Add(pass.X); box.Add(pass.Y); box.Add(pass.Hx); box.Add(pass.Hy); box.Add(pass.C); box.Add(pass.S);
            int cx0 = Math.Max(0, (int)Math.Ceiling((m.BX[b] - hx - g.X0) / cell - 0.5)), cx1 = Math.Min(g.W - 1, (int)Math.Floor((m.BX[b] + hx - g.X0) / cell - 0.5));
            int cy0 = Math.Max(0, (int)Math.Ceiling((m.BY[b] - hy - g.Y0) / cell - 0.5)), cy1 = Math.Min(g.H - 1, (int)Math.Floor((m.BY[b] + hy - g.Y0) / cell - 0.5));
            for (int y = cy0; y <= cy1; y++)
                for (int x = cx0; x <= cx1; x++)
                    if (body.Square || body.Holds(g.X0 + (x + 0.5) * cell, g.Y0 + (y + 0.5) * cell)) g.Blocked[x + y * g.W] = true;
        }
        g.Box = box.ToArray();
    }

    static bool OnGrid(Grid g, double x, double y) => x >= g.X0 && y >= g.Y0 && x < g.X0 + g.W * g.Cell && y < g.Y0 + g.H * g.Cell;

    /// <summary>A one-off grid for a walk with an end out on the map: the box round both ends plus a margin, on the map's cells (2 m), every
    /// building's footprint and the map's rocks, rims and steep ground blocked. Made per walk (a player's order, a few a sol), never kept.</summary>
    Grid FarGrid(double x0, double y0, double x1, double y1)
    {
        var m = _m;
        var world = m.World;
        double cell = world.CellM;
        var g = new Grid { Cell = cell };
        g.X0 = Math.Floor((Math.Min(x0, x1) - _farMargin) / cell) * cell; g.Y0 = Math.Floor((Math.Min(y0, y1) - _farMargin) / cell) * cell;
        g.W = (int)Math.Ceiling((Math.Max(x0, x1) + _farMargin - g.X0) / cell); g.H = (int)Math.Ceiling((Math.Max(y0, y1) + _farMargin - g.Y0) / cell);
        g.Blocked = new bool[g.W * g.H];
        Stamp(g);
        var rough = new bool[g.W * g.H];
        for (int y = 0; y < g.H; y++)
            for (int x = 0; x < g.W; x++)
                if (m.Land.WalkBlocked(g.X0 + (x + 0.5) * cell, g.Y0 + (y + 0.5) * cell)) { rough[x + y * g.W] = true; g.Blocked[x + y * g.W] = true; }
        g.Rough = rough;
        return g;
    }

    /// <summary>Distances (tenths of a cell step, 8-way, no corner cutting) from every free cell to the cell nearest (sx, sy).</summary>
    ushort[] MakeField(Grid g, double sx, double sy, ushort[]? into)
    {
        int n = g.W * g.H;
        var d = into ?? new ushort[n];
        Array.Fill(d, Far, 0, n);
        int seed = FreeNear(g, Math.Clamp(CellX(g, sx), 0, g.W - 1), Math.Clamp(CellY(g, sy), 0, g.H - 1), null);
        if (seed < 0) return d;
        // Dial's buckets: steps cost 10 or 14, so every cell waiting sits within 15 of the one leaving
        for (int k = 0; k < Buckets; k++) _bucketN[k] = 0;
        d[seed] = 0;
        Push(0, seed);
        int waiting = 1;
        for (int at = 0; waiting > 0; at++)
        {
            int bk = at % Buckets;
            while (_bucketN[bk] > 0)
            {
                int c = _bucket[bk][--_bucketN[bk]];
                waiting--;
                if (d[c] != at) continue;
                for (int k = 0; k < 8; k++)
                {
                    int nb = Step(g, c, k);
                    if (nb < 0) continue;
                    int nd = at + (k < 4 ? Straight : Diagonal);
                    if (nd < d[nb] && nd < Far) { d[nb] = (ushort)nd; Push(nd % Buckets, nb); waiting++; }
                }
            }
        }
        return d;
    }

    /// <summary>The cell one step k from c, or -1 when it is off the grid, blocked, or a diagonal that would clip a blocked corner.</summary>
    static int Step(Grid g, int c, int k)
    {
        int x = c % g.W + StepX[k], y = c / g.W + StepY[k];
        if (x < 0 || y < 0 || x >= g.W || y >= g.H) return -1;
        int n = x + y * g.W;
        if (g.Blocked[n]) return -1;
        if (k >= 4 && (g.Blocked[x + (c / g.W) * g.W] || g.Blocked[c % g.W + y * g.W])) return -1;
        return n;
    }

    /// <summary>The free cell nearest (cx, cy) (with a finite distance in field, if given), searched in growing rings; -1 if none near.</summary>
    static int FreeNear(Grid g, int cx, int cy, ushort[]? field)
    {
        cx = Math.Clamp(cx, 0, g.W - 1); cy = Math.Clamp(cy, 0, g.H - 1);
        for (int r = 0; r <= 12; r++)
        {
            int best = -1, bestD = int.MaxValue;
            for (int y = cy - r; y <= cy + r; y++)
                for (int x = cx - r; x <= cx + r; x++)
                {
                    if (Math.Max(Math.Abs(x - cx), Math.Abs(y - cy)) != r || x < 0 || y < 0 || x >= g.W || y >= g.H) continue;
                    int c = x + y * g.W;
                    if (g.Blocked[c] || (field != null && field[c] == Far)) continue;
                    int dd = (x - cx) * (x - cx) + (y - cy) * (y - cy);
                    if (dd < bestD) { bestD = dd; best = c; }
                }
            if (best >= 0) return best;
        }
        return -1;
    }

    static int CellX(Grid g, double x) => (int)Math.Floor((x - g.X0) / g.Cell);
    static int CellY(Grid g, double y) => (int)Math.Floor((y - g.Y0) / g.Cell);
    static (double X, double Y) Centre(Grid g, int c) => (g.X0 + (c % g.W + 0.5) * g.Cell, g.Y0 + (c / g.W + 0.5) * g.Cell);

    /// <summary>Whether a straight walk from a to b keeps the pass clearance from every footprint near the site (slab test on each grown
    /// footprint). A footprint that holds either end does not count, so a spot at a building's edge can still be left and reached.</summary>
    const int BoxLen = 10;

    bool Clear(Grid g, double ax, double ay, double bx, double by) => Clear(g, g.Box, ax, ay, bx, by);

    bool Clear(Grid g, ReadOnlySpan<double> box, double ax, double ay, double bx, double by)
    {
        if (g.Rough is { } rough && !ClearOfRough(g, rough, ax, ay, bx, by)) return false;
        double dx = bx - ax, dy = by - ay;
        for (int k = 0; k < box.Length; k += BoxLen)
        {
            double x0 = box[k], x1 = box[k + 1], y0 = box[k + 2], y1 = box[k + 3];
            if (Math.Max(ax, bx) < x0 || Math.Min(ax, bx) > x1 || Math.Max(ay, by) < y0 || Math.Min(ay, by) > y1) continue;
            if (box[k + 9] != 0)   // at an angle: the same two checks in its own frame
            {
                var b = new TurnedBox(box[k + 4], box[k + 5], box[k + 6], box[k + 7], box[k + 8], box[k + 9]);
                if (b.Holds(ax, ay) || b.Holds(bx, by) || !b.Crosses(ax, ay, bx, by)) continue;
                return false;
            }
            if ((ax >= x0 && ax <= x1 && ay >= y0 && ay <= y1) || (bx >= x0 && bx <= x1 && by >= y0 && by <= y1)) continue;
            double t0 = 0, t1 = 1;
            if (!Slab(ax, dx, x0, x1, ref t0, ref t1) || !Slab(ay, dy, y0, y1, ref t0, ref t1)) continue;
            return false;
        }
        return true;
    }

    /// <summary>Whether a straight walk crosses none of the map's blocked cells (sampled every half cell; the end cells do not count, so a
    /// spot beside a rock can still be left and reached).</summary>
    bool ClearOfRough(Grid g, bool[] rough, double ax, double ay, double bx, double by)
    {
        double len = Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
        int n = (int)Math.Ceiling(len / (0.5 * g.Cell));
        int first = CellX(g, ax) + CellY(g, ay) * g.W, last = CellX(g, bx) + CellY(g, by) * g.W;
        // in cells from the grid's corner, a step at a time: with rocks round the base every walk asks this, many times over
        int w = g.W, h = g.H;
        double x = (ax - g.X0) / g.Cell, y = (ay - g.Y0) / g.Cell, sx = (bx - ax) / g.Cell / n, sy = (by - ay) / g.Cell / n;
        for (int k = 1; k < n; k++)
        {
            x += sx; y += sy;
            if (x < 0 || y < 0) continue;
            int cx = (int)x, cy = (int)y;
            if (cx >= w || cy >= h) continue;
            int c = cx + cy * w;
            if (rough[c] && c != first && c != last) return false;
        }
        return true;
    }

    static bool Slab(double a, double d, double lo, double hi, ref double t0, ref double t1)
    {
        if (Math.Abs(d) < 1e-12) return a >= lo && a <= hi;
        double u = (lo - a) / d, v = (hi - a) / d;
        if (u > v) (u, v) = (v, u);
        t0 = Math.Max(t0, u); t1 = Math.Min(t1, v);
        return t0 <= t1;
    }
}

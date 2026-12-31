using MarsColony.Data;
using MarsColony.Snapshot;
using MarsColony.View.Models;
using MarsColony.World;

namespace MarsColony.View;

/// <summary>
/// The dug soil banked up against a building with bags of regolith on it (data/bags.json, bank; upgrades.json says how high on each kind): up to just under the windows, its top uneven, running
/// out at the foot, with stones in it and a few sacks lying there. View only: the game knows nothing of it. It reaches out over the footprint, so it is worked out for each building from what
/// stands round it: it runs out before docked rooms, passages, doors, cables and the ground a rover turns on, and leaves a way between two buildings (everything keeps 3 m from the
/// next, Data/Placement.cs). The sim's walkers pass closer to a wall than that, so whoever would wade through it is drawn walking round its foot (Aside).
/// Drawn with the ground's own shader (TerrainLayer.BankMaterial), so it is the same soil in every light and weather.
/// </summary>
public sealed partial class Banks : Node3D
{
    sealed class Bank
    {
        public required float UnderM;   // how far its back runs in under the hull
        public required string Host;
        public int Key, Step = -1;
        public Transform3D World, Back;
        public required Vector2[] P, N;      // its line inside the wall and the way out there (building frame, x and z)
        public required float[] Out, Top;    // how far it reaches from there, how high it is
        public float ReachM;                 // from the building's middle
        public required TurnedBox Box;
        public float Grown;
        public MeshInstance3D? Far;                    // the coarse soil, always there
        public readonly List<MeshInstance3D> Close = new();   // fine soil, stones, sacks: only while the camera is near
    }

    /// <summary>Points and buildings of the map by square, so that each bank asks only about its own neighbourhood.</summary>
    sealed class Grid<T>
    {
        const double CellM = 16;
        readonly Dictionary<(int, int), List<T>> _cells = new();
        static int At(double v) => (int)Math.Floor(v / CellM);
        public void Put(double x, double y, T what) => (_cells.TryGetValue((At(x), At(y)), out var l) ? l : _cells[(At(x), At(y))] = new()).Add(what);
        public IEnumerable<T> Within(double x, double y, double r)
        {
            for (int j = At(y - r); j <= At(y + r); j++)
                for (int i = At(x - r); i <= At(x + r); i++)
                    if (_cells.TryGetValue((i, j), out var l))
                        foreach (var t in l) yield return t;
        }
    }

    /// <summary>What a bank may run into, sorted once a change.</summary>
    sealed record Around(Grid<int> Buildings, double Widest, Grid<(double X, double Y, double R)> Spots, List<BuildingSnap> Piped);
    /// <summary>How far past its range the fine part is made ready, and how far past that it is kept.</summary>
    const float ReadyM = 15, KeptM = 40;

    const float StepM = 0.22f, CornerM = 0.35f, LookM = 0.08f, InsideM = 0.55f;
    const int Rows = 11, GrowSteps = 10, Shapes = 8;
    readonly GameData _data;
    readonly TerrainLayer _terrain;
    readonly BagRules.BankRule _q = BagRules.Book.Bank;
    readonly (float Share, Color Rgb)[] _stoneColours;
    readonly ShaderMaterial _stone = new() { Shader = GD.Load<Shader>("res://art/shaders/bank_stone.gdshader") };
    readonly (Vector3[] V, Vector3[] N, Color[] C)[] _chips;
    readonly Dictionary<string, Bank> _banks = new(StringComparer.Ordinal);
    (int, Land?) _shown = (-1, null);
    int _going;

    /// <summary>All of them now, for who walks there.</summary>
    static Bank[] s_all = [];
    static Grid<Bank> s_near = new();
    static float s_widest;   // the furthest any of them reaches from its building's middle
    /// <summary>The ground they take up, for whatever else looks for a place there (map).</summary>
    public static TurnedBox[] Boxes { get; private set; } = [];
    public static void Clear() { s_all = []; s_near = new(); Boxes = []; }

    public Banks(GameData data, TerrainLayer terrain, StoneRules stones)
    {
        Name = "Banks"; _data = data; _terrain = terrain; _stoneColours = stones.Colours;
        _chips = Enumerable.Range(0, Shapes).Select(i =>
        {
            var a = Stones.Flake(ViewStyle.PebbleSeed + 900 + (ulong)i, 4 + i % 3).SurfaceGetArrays(0);
            return (a[(int)Mesh.ArrayType.Vertex].AsVector3Array(), a[(int)Mesh.ArrayType.Normal].AsVector3Array(), a[(int)Mesh.ArrayType.Color].AsColorArray());
        }).ToArray();
        foreach (var m in new[] { _stone, terrain.BankMaterial })
        {
            m.SetShaderParameter("bank_cut_m", _q.CutM);
            m.SetShaderParameter("bank_turns", new Vector2(Inside.Book.TurnsFrom, Inside.Book.TurnsTo));
        }
    }

    /// <summary>Roofs on or off: before the walls that are cut open it is cut down with them.</summary>
    public void Cut(bool cut) { foreach (var m in new[] { _stone, _terrain.BankMaterial }) m.SetShaderParameter("bank_cut", cut ? 1f : 0f); }

    /// <summary>One building's own roof on (0) or off (1) by itself (Roofs): its bank alone goes down with the walls.</summary>
    public void Open(string id, float off)
    {
        if (off > 0) _open[id] = off; else if (!_open.Remove(id)) return;
        if (!_banks.TryGetValue(id, out var b)) return;
        if (b.Far != null) Lower(b.Far, off);
        foreach (var node in b.Close) Lower(node, off);
    }
    readonly Dictionary<string, float> _open = new(StringComparer.Ordinal);
    void Lower(MeshInstance3D node, float off) { if (node.MaterialOverride == _stone || node.MaterialOverride == _terrain.BankMaterial) node.SetInstanceShaderParameter("bank_open", off); }

    // ---------------------------------------------------------------- who walks there

    /// <summary>A spot out of doors (map) as it is drawn: out of a bank, a boot's width off its foot; as it is where there is none.</summary>
    public static (double X, double Y) Aside(double x, double y)
    {
        foreach (var b in s_near.Within(x, y, s_widest))
        {
            double dx = x - b.Box.X, dy = y - b.Box.Y;
            if (dx * dx + dy * dy > b.ReachM * b.ReachM) continue;
            var l = b.Back * new Vector3((float)x, 0, (float)-y);
            var p = new Vector2(l.X, l.Z);
            // the bit of its line nearest to them
            float best = float.MaxValue, along = 0; int at = 0; Vector2 foot = default;
            for (int i = 0; i < b.P.Length; i++)
            {
                int j = (i + 1) % b.P.Length; var d = b.P[j] - b.P[i];
                float t = Mathf.Clamp((p - b.P[i]).Dot(d) / Mathf.Max(d.LengthSquared(), 1e-6f), 0, 1);
                var q = b.P[i] + d * t; float m = q.DistanceSquaredTo(p);
                if (m < best) (best, at, along, foot) = (m, i, t, q);
            }
            int next = (at + 1) % b.P.Length;
            var n = b.N[at].Lerp(b.N[next], along).Normalized(); var off = p - foot;
            if (off.Dot(n) < -0.05f) continue;   // indoors
            float reach = Mathf.Lerp(b.Out[at], b.Out[next], along), dist = Mathf.Sqrt(best), want = reach + BagRules.Book.Bank.BootsM * Mathf.Min(1, reach / 0.4f);
            if (dist >= want || reach <= 0.01f) continue;
            var to = foot + (dist > 0.05f ? off / dist : n) * want;
            var w = b.World * new Vector3(to.X, 0, to.Y);
            (x, y) = (w.X, -w.Z);
        }
        return (x, y);
    }

    /// <summary>How far out of a building's box its own bank gets on its south side at the most (m), 0 without one.</summary>
    public static float SouthOf(BuildingSnap b) => s_all.Any(k => k.Box == b.Box) ? BagRules.Book.Bank.ReachM : 0;

    // ---------------------------------------------------------------- what is there

    /// <summary>With every snapshot: what is new is worked out, all else stays.</summary>
    public void Apply(ColonySnapshot s, UpgradeLayer fits, PowerLines cables, LockLayer locks)
    {
        int going = 0;
        foreach (var (_, job, _) in fits.Covered) if (job >= 0) going = going * 31 + StepOf(s, job);
        var now = (fits.Version, OnLand.Now);
        if (now == _shown)
        {
            // only a job went on: its own banks grow, nothing round them moved
            if (going == _going) return;
            _going = going;
            foreach (var (host, job, _) in fits.Covered)
                if (job >= 0 && _banks.TryGetValue(s.Buildings[host].Id, out var grows) && grows.Step != StepOf(s, job)) { grows.Step = StepOf(s, job); Heap(grows, grows.Step / (float)GrowSteps); }
            return;
        }
        _shown = now; _going = going;
        var covered = fits.Covered.Where(c => c.Fit.Look.On.TryGetValue(s.Buildings[c.Host].Kind, out var on) && on.ContainsKey("bank")).ToList();
        var bagged = covered.Select(c => c.Host).ToHashSet();
        var keep = new HashSet<string>(StringComparer.Ordinal);
        var around = Sorted(s, cables, locks);
        foreach (var (host, job, fit) in covered)
        {
            var b = s.Buildings[host];
            if (!keep.Add(b.Id)) continue;
            var near = Near(s, host, bagged, around);
            int key = near.Key, step = job < 0 ? GrowSteps : StepOf(s, job);
            if (!_banks.TryGetValue(b.Id, out var bank) || bank.Key != key)
            {
                if (bank != null) Drop(bank);
                _banks[b.Id] = bank = Shape(b, fit.Look.On[b.Kind], near);
                bank.Key = key;
            }
            if (bank.Step != step) { bank.Step = step; Heap(bank, step / (float)GrowSteps); }
        }
        foreach (var id in _banks.Keys.Where(id => !keep.Contains(id)).ToList()) { Drop(_banks[id]); _banks.Remove(id); }
        s_all = _banks.Values.ToArray();
        s_near = new(); s_widest = s_all.Length == 0 ? 0 : s_all.Max(b => b.ReachM);
        foreach (var b in s_all) s_near.Put(b.Box.X, b.Box.Y, b);
        Boxes = s_all.Select(b => b.Box.Grow(_q.ReachM + _q.BootsM)).ToArray();
    }

    /// <summary>Once a frame: the fine part (its stones alone are tens of thousands of corners) is made for the banks near the camera, one a frame, the nearest first, and dropped far off.</summary>
    public void Follow(Vector3 eye)
    {
        Bank? next = null; float least = _q.NearToM + ReadyM;
        foreach (var b in s_all)
        {
            float d = eye.DistanceTo(b.World.Origin);
            if (b.Close.Count > 0) { if (d > _q.NearToM + ReadyM + KeptM) Thin(b); }
            else if (d < least && b.Far != null) (next, least) = (b, d);
        }
        if (next != null) Fine(next);
    }

    Around Sorted(ColonySnapshot s, PowerLines cables, LockLayer locks)
    {
        var buildings = new Grid<int>(); var spots = new Grid<(double, double, double)>(); double widest = 0;
        for (int i = 0; i < s.Buildings.Count; i++)
        {
            var o = s.Buildings[i];
            if (_data.Buildings[o.Kind].Fit != null) continue;
            buildings.Put(o.X, o.Y, i);
            widest = Math.Max(widest, Math.Max(o.Box.Ex, o.Box.Ey));
        }
        void Spot(double x, double y, double r) => spots.Put(x, y, (x, y, r));
        foreach (var (x, y) in cables.Along) Spot(x, y, _q.OffCablesM);
        foreach (var (x, y) in cables.Home) Spot(x, y, _q.OffCablesM + 0.35);   // the cabinet on the wall
        foreach (var (x, y) in locks.Doors()) Spot(x, y, _q.OffDoorsM);
        return new Around(buildings, widest, spots, s.Buildings.Where(o => o.PipeKm > 0).ToList());
    }

    /// <summary>How far the bank is while the crew are at it, in steps: it is up first, the sacks come after.</summary>
    static int StepOf(ColonySnapshot s, int job) => s.Buildings[job].Work is { } w ? (int)(Math.Clamp((w.Down ? 1 - w.Done : w.Built) / BagRules.Book.BankFirst, 0, 1) * GrowSteps) : GrowSteps;

    /// <summary>What it may not lie on round one building: boxes (map) with what it keeps from each, and round spots.</summary>
    sealed record Round(List<(TurnedBox Box, double Off)> Boxes, List<(double X, double Y, double R)> Spots, int Key);

    Round Near(ColonySnapshot s, int host, HashSet<int> bagged, Around all)
    {
        var h = s.Buildings[host]; var box = h.Box;
        double reach = Math.Sqrt(box.Hx * box.Hx + box.Hy * box.Hy) + _q.ReachM + 3;
        var boxes = new List<(TurnedBox, double)>(); var spots = new List<(double, double, double)>();
        foreach (int i in all.Buildings.Within(h.X, h.Y, reach + all.Widest))
        {
            var o = s.Buildings[i];
            if (i == host || Math.Abs(o.X - h.X) > reach + o.Box.Ex || Math.Abs(o.Y - h.Y) > reach + o.Box.Ey) continue;
            var (gap, over) = o.Box.GapTo(box);
            // a room docked to it: close up; another building: a way stays free between them, half way if that one has a bank too
            boxes.Add((o.Box, over || gap < 0.7 ? _q.OffRoomsM : bagged.Contains(i) ? (gap + _q.WalkM) / 2 : _q.WalkM));
            if (Placement.YardOf(_data.Buildings[o.Kind], o.X, o.Y, o.RotDeg) is { } yard) boxes.Add((yard, _q.OffRoomsM));
        }
        void Spot(double x, double y, double r) { if (Math.Abs(x - h.X) < reach && Math.Abs(y - h.Y) < reach) spots.Add((x, y, r)); }
        foreach (var (x, y, r) in all.Spots.Within(h.X, h.Y, reach)) Spot(x, y, r);
        foreach (var o in all.Piped)
        {
            double dx = o.PipeX - o.X, dy = o.PipeY - o.Y, len = Math.Max(0.1, Math.Sqrt(dx * dx + dy * dy)), mid = ((h.X - o.X) * dx + (h.Y - o.Y) * dy) / len;
            for (double t = Math.Max(0, mid - reach); t < Math.Min(len, mid + reach); t += 0.5) Spot(o.X + dx * t / len, o.Y + dy * t / len, _q.OffCablesM);
        }
        var key = new HashCode();
        key.Add(h.Kind); key.Add(box); key.Add(h.RotDeg);
        foreach (var b in boxes) key.Add(b);
        foreach (var p in spots) key.Add(p);
        for (int k = 0; k < 8; k++) key.Add(OnLand.At(h.X + (box.Ex + 1) * Math.Cos(k * Math.PI / 4), h.Y + (box.Ey + 1) * Math.Sin(k * Math.PI / 4)));
        return new Round(boxes, spots, key.ToHashCode());
    }

    // ---------------------------------------------------------------- its shape

    static float Hash(int i, int j) { unchecked { uint h = (uint)(i * 374761393 + j * 668265263); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffffff) / 16777215f; } }
    static float Noise(float x, float y)
    {
        int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y); float u = x - i, v = y - j;
        u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
        return Mathf.Lerp(Mathf.Lerp(Hash(i, j), Hash(i + 1, j), u), Mathf.Lerp(Hash(i, j + 1), Hash(i + 1, j + 1), u), v);
    }

    /// <summary>Its line, just inside the wall all the way round, and at each step of it how far out and how high it gets.</summary>
    Bank Shape(BuildingSnap b, IReadOnlyDictionary<string, double> on, Round near)
    {
        float N(string key, float or = 0) => on.TryGetValue(key, out double v) ? (float)v : or;
        var p = new List<Vector2>(); var n = new List<Vector2>();
        const float In = 0.12f;
        var def = _data.Buildings[b.Kind];
        float fx = (float)def.FootprintW / 2, fz = (float)def.FootprintD / 2, x0, x1, half;
        if (N("drum_r") is var drum and > 0)
        {
            int k = Mathf.CeilToInt(Mathf.Tau * drum / StepM);
            for (int i = 0; i < k; i++) { var o = Vector2.FromAngle(i * Mathf.Tau / k); n.Add(o); p.Add(o * (drum - 0.3f)); }
        }
        else
        {
            if (N("barrel_r") > 0) (x0, x1, half) = (N("from_x") + In, N("to_x") - In, N("bank_z"));
            else (x0, x1, half) = (-N("half_x") + In, N("half_x") - In, N("half_z") - In);
            var corner = new[] { new Vector2(x1, half), new Vector2(x0, half), new Vector2(x0, -half), new Vector2(x1, -half) };
            for (int c = 0; c < 4; c++)
            {
                float a0 = c * Mathf.Pi / 2;
                var mid = corner[c] - new Vector2(corner[c].X > (x0 + x1) / 2 ? 1 : -1, corner[c].Y > 0 ? 1 : -1) * CornerM;
                for (int i = 0; i <= 7; i++) { var o = Vector2.FromAngle(a0 + i / 7f * Mathf.Pi / 2); n.Add(o); p.Add(mid + o * CornerM); }
                // and on along the side to the next corner
                var m2 = corner[(c + 1) % 4]; var way = Vector2.FromAngle(a0 + Mathf.Pi / 2); var turn = Vector2.FromAngle(a0 + Mathf.Pi);
                var from = p[^1]; var to = m2 - new Vector2(m2.X > (x0 + x1) / 2 ? 1 : -1, m2.Y > 0 ? 1 : -1) * CornerM + way * CornerM;
                int steps = Mathf.CeilToInt(from.DistanceTo(to) / StepM);
                for (int i = 1; i < steps; i++) { n.Add(way); p.Add(from.Lerp(to, i / (float)steps)); }
            }
        }
        var world = BuildingLayer.WorldOf(b);
        int count = p.Count;
        var out_ = new float[count]; var top = new float[count];
        var gaps = new List<(Vector2 At, float R)>();
        if (N("clear_r") > 0) gaps.Add((new Vector2(N("clear_x"), N("clear_z")), N("clear_r")));
        float high = N("bank");
        for (int i = 0; i < count; i++)
        {
            var at = world * new Vector3(p[i].X, 0, p[i].Y);
            // it comes from under the wall: what it reaches is counted from the footprint's edge
            float edge = Mathf.Min(Mathf.Abs(n[i].X) > 0.01f ? (fx - p[i].X * Mathf.Sign(n[i].X)) / Mathf.Abs(n[i].X) : 9, Mathf.Abs(n[i].Y) > 0.01f ? (fz - p[i].Y * Mathf.Sign(n[i].Y)) / Mathf.Abs(n[i].Y) : 9);
            float hump = 0.65f * Noise(at.X / _q.WaveM + 3.1f, at.Z / _q.WaveM) + 0.35f * Noise(at.X / _q.WaveM * 2.3f, at.Z / _q.WaveM * 2.3f + 7.7f);
            hump = Mathf.SmoothStep(0.25f, 0.72f, hump);
            float want = Mathf.Max(0.4f, edge) + _q.ReachM * Mathf.Lerp(_q.ReachLeast, 1, 0.7f * hump + 0.3f * Noise(at.X * 1.3f, at.Z * 1.3f + 40)), free = 0;
            for (float t = 0; t <= want; t += LookM)
            {
                var q = p[i] + n[i] * t;
                if (gaps.Exists(g => g.At.DistanceTo(q) < g.R)) break;
                var w = world * new Vector3(q.X, 0, q.Y); double x = w.X, y = -w.Z;
                if (near.Boxes.Exists(o => o.Box.Away(x, y) < o.Off) || near.Spots.Exists(o => (o.X - x) * (o.X - x) + (o.Y - y) * (o.Y - y) < o.R * o.R)) break;
                free = t;
            }
            out_[i] = free >= want - LookM ? want : free;
            top[i] = high * Mathf.Lerp(_q.TopLeast, 1, hump);
            // before a hatch nobody uses it stays under the sill
            foreach (var d in def.Docks)
                if (n[i].Dot(new Vector2((float)d.Nx, (float)-d.Ny)) > 0.5f)
                {
                    float off = Mathf.Abs((p[i] - new Vector2((float)d.X, (float)-d.Y)).Dot(new Vector2((float)d.Ny, (float)d.Nx)));
                    top[i] = Mathf.Min(top[i], high * Mathf.Lerp(_q.HatchLow, 1, Mathf.SmoothStep(_q.HatchHalfM, _q.HatchHalfM + 1.5f, off)));
                }
        }
        // it runs out before what it stops at, not off a cliff
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < 2 * count; i++) { int a = i % count, c = (i + 1) % count; out_[c] = Mathf.Min(out_[c], out_[a] + _q.RunsOut * p[a].DistanceTo(p[c])); }
            for (int i = 2 * count; i > 0; i--) { int a = i % count, c = (i - 1) % count; out_[c] = Mathf.Min(out_[c], out_[a] + _q.RunsOut * p[a].DistanceTo(p[c])); }
        }
        for (int i = 0; i < count; i++) top[i] = Mathf.Min(top[i], _q.Steep * Mathf.Max(0, out_[i] - 0.1f));
        return new Bank
        {
            Host = b.Id, World = world, Back = world.AffineInverse(), P = p.ToArray(), N = n.ToArray(), Out = out_, Top = top, Box = b.Box,
            UnderM = Models.Models.Stepped(def.Model, def.FootprintW, def.FootprintD) ? 0.03f : InsideM,   // a room on the 3 m steps has straight walls: its floor begins right behind them
            ReachM = Enumerable.Range(0, count).Max(i => (p[i] + n[i] * (out_[i] + _q.BootsM)).Length()) + 0.1f,
        };
    }

    /// <summary>How high it is a share t of the way out: a rounded top, a steep face, a foot that runs out.</summary>
    static float Face(float t) { t = Mathf.Clamp((t - 0.10f) / 0.90f, 0, 1); return Mathf.Pow(1 - t, 1.25f) * (1 - 0.25f * t * (1 - t)); }

    /// <summary>A point of it: scene, and how high over the ground.</summary>
    (Vector3 At, float High) On(Bank b, int i, float t, float grown)
    {
        float o = b.Out[i] * Mathf.Lerp(0.55f, 1, grown);
        var q = b.P[i] + b.N[i] * (o * t);
        var w = b.World * new Vector3(q.X, 0, q.Y);
        float high = b.Top[i] * grown * Face(t), lump = _q.LumpM * Mathf.Min(1, high / 0.25f);
        high += lump * (2.2f * Noise(w.X * 1.7f, w.Z * 1.7f + 11) + 1.2f * Noise(w.X * 4.3f + 5, w.Z * 4.3f) - 1.7f);
        high = Mathf.Max(high, 0);
        w.Y = OnLand.At(w.X, -w.Z) + high;
        return (w, high);
    }

    void Drop(Bank b) { Thin(b); b.Far?.QueueFree(); b.Far = null; }

    /// <summary>Back to the coarse soil alone.</summary>
    void Thin(Bank b)
    {
        foreach (var node in b.Close) node.QueueFree();
        b.Close.Clear();
        if (b.Far != null) b.Far.VisibilityRangeBegin = 0;
    }

    void Heap(Bank b, float grown)
    {
        Drop(b);
        b.Grown = grown;
        if (grown <= 0 || b.Out.Max() < 0.2f) return;
        b.Far = Add(b, Soil(b, grown, b.World.Origin, 3, 4), _terrain.BankMaterial, false, 0, _q.SeenToM);
    }

    void Fine(Bank b)
    {
        var origin = b.World.Origin;
        void Near(ArrayMesh? mesh, Material look, bool shadow, float to) { if (Add(b, mesh, look, shadow, 0, to) is { } node) b.Close.Add(node); }
        Near(Soil(b, b.Grown, origin, 1, Rows), _terrain.BankMaterial, true, _q.NearToM);
        if (b.Grown >= 1)
        {
            Near(Strew(b, origin), _stone, false, _q.StonesToM);
            Near(Left(b, origin), BuildingLayer.BagsMaterial(false), true, _q.NearToM);
        }
        b.Far!.VisibilityRangeBegin = _q.NearToM;
    }

    MeshInstance3D? Add(Bank b, ArrayMesh? mesh, Material look, bool shadow, float from, float to)
    {
        if (mesh == null) return null;
        var node = new MeshInstance3D { Mesh = mesh, MaterialOverride = look, Position = b.World.Origin, CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeBegin = from, VisibilityRangeEnd = to };
        AddChild(node);
        if (_open.TryGetValue(b.Host, out float off)) Lower(node, off);
        return node;
    }

    static ArrayMesh Made(Vector3[] v, Vector3[] n, Color[] c, Vector2[] uv, Vector2[] uv2, int[]? idx)
    {
        var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex] = v; a[(int)Mesh.ArrayType.Normal] = n; a[(int)Mesh.ArrayType.Color] = c; a[(int)Mesh.ArrayType.TexUV] = uv; a[(int)Mesh.ArrayType.TexUV2] = uv2;
        if (idx != null) a[(int)Mesh.ArrayType.Index] = idx;
        var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
        return mesh;
    }

    Vector2 Side(Bank b, int i) { var w = b.World.Basis * new Vector3(b.N[i].X, 0, b.N[i].Y); return new Vector2(w.X, w.Z).Normalized(); }

    /// <summary>The soil. UV.x: how high over the ground; UV2: the side of the building it lies on.</summary>
    ArrayMesh Soil(Bank b, float grown, Vector3 origin, int every, int rows)
    {
        int cols = b.P.Length / every, wide = rows + 2, count = cols * wide;
        var v = new Vector3[count]; var n = new Vector3[count]; var c = new Color[count]; var uv = new Vector2[count]; var uv2 = new Vector2[count]; var idx = new List<int>(cols * (wide - 1) * 6);
        var ground = ViewStyle.Ground with { A = 1 };
        for (int k = 0; k < cols; k++)
        {
            int i = k * every; var side = Side(b, i);
            for (int r = 0; r < wide; r++)
            {
                // the first row is its back, down in under the hull; the last lies a little under the ground, so no edge of it shows
                var (at, high) = On(b, i, r == 0 ? 0 : (r - 1) / (float)rows, grown);
                if (r == 0) { at -= new Vector3(side.X, 0, side.Y) * b.UnderM; at.Y -= high + 0.05f; high = 0; }
                else if (r == wide - 1) { at.Y -= high + 0.05f; high = 0; }
                int q = k * wide + r;
                v[q] = at - origin; c[q] = ground; uv[q] = new Vector2(high, 0); uv2[q] = side;
            }
        }
        void Tri(int x, int y, int z)
        {
            idx.Add(x); idx.Add(y); idx.Add(z);
            var m = (v[z] - v[x]).Cross(v[y] - v[x]);
            if (m.Y < 0 && Math.Max(x, Math.Max(y, z)) % wide != 0) m = -m;
            n[x] += m; n[y] += m; n[z] += m;
        }
        for (int k = 0; k < cols; k++)
        {
            int j = (k + 1) % cols;
            if (b.Out[k * every] < 0.05f && b.Out[j * every] < 0.05f) continue;
            for (int r = 0; r + 1 < wide; r++) { int p = k * wide + r, q = j * wide + r; Tri(p, p + 1, q); Tri(q, p + 1, q + 1); }
        }
        for (int q = 0; q < count; q++) n[q] = n[q].LengthSquared() > 1e-12f ? n[q].Normalized() : Vector3.Up;
        // where it ends it lies on the ground: lit as the ground is
        for (int k = 0; k < cols; k++) n[k * wide + wide - 1] = n[k * wide + wide - 1].Lerp(Vector3.Up, 0.7f).Normalized();
        return idx.Count == 0 ? new ArrayMesh() : Made(v, n, c, uv, uv2, idx.ToArray());
    }

    /// <summary>The stones in it: sharp chips, the bigger ones rolled to its foot and a little past it.</summary>
    ArrayMesh? Strew(Bank b, Vector3 origin)
    {
        var rng = new SplitMix64((ulong)(long)Math.Round(b.World.Origin.X * 7) * 31 ^ (ulong)(long)Math.Round(b.World.Origin.Z * 7));
        float U(double from, double to) => (float)rng.Uniform(from, to);
        var v = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color>(); var uv = new List<Vector2>(); var uv2 = new List<Vector2>();
        float whole = _stoneColours.Sum(k => k.Share);
        for (int i = 0; i < b.P.Length; i++)
        {
            float area = b.P[i].DistanceTo(b.P[(i + 1) % b.P.Length]) * b.Out[i] * 1.5f, much = _q.StonesPerM2 * area;
            if (b.Out[i] < 0.3f) continue;
            var side = Side(b, i);
            for (float left = much; left > 0 && (left >= 1 || U(0, 1) < left); left--)
            {
                float t = Mathf.Pow(U(0, 1), 0.75f) * 1.22f, r = _q.StoneMinM + (_q.StoneMaxM - _q.StoneMinM) * Mathf.Pow(U(0, 1), _q.StoneSteep) * Mathf.Lerp(0.45f, 1, Mathf.Clamp(t * 1.3f, 0, 1));
                int j = (i + (int)U(0, 2)) % b.P.Length;
                var (at, high) = On(b, j, t, 1);
                var (up, _) = On(b, j, Mathf.Max(0, t - 0.06f), 1);
                var slope = new Vector3(up.X - at.X, up.Y - at.Y, up.Z - at.Z).Normalized();
                var across = new Vector3(-side.Y, 0, side.X); var normal = across.Cross(slope).Normalized(); if (normal.Y < 0) normal = -normal;
                var turn = new Basis(new Quaternion(Vector3.Up, normal.IsEqualApprox(Vector3.Up) ? Vector3.Up : normal)) * new Basis(Vector3.Up, U(0, Mathf.Tau)) * new Basis(Vector3.Right, U(-0.4, 0.4));
                var shape = _chips[(int)U(0, Shapes - 0.01)];
                var size = new Vector3(r, r * U(0.5, 0.95), r * U(0.55, 1));
                float pick = U(0, whole); var tone = _stoneColours[^1].Rgb;
                foreach (var (share, rgb) in _stoneColours) { if (pick < share) { tone = rgb; break; } pick -= share; }
                if (U(0, 1) < 0.4f) tone = tone.Lerp(ViewStyle.Ground, 0.75f);   // a clod of the same soil, or a stone still dusty with it
                tone = tone.Lightened(U(0.05, 0.25));
                for (int k = 0; k < shape.V.Length; k++)
                {
                    v.Add(at - origin + turn * (shape.V[k] * size) - normal * r * 0.12f);
                    n.Add((turn * (shape.N[k] / size)).Normalized()); c.Add(tone * shape.C[k]); uv.Add(new Vector2(high, 0)); uv2.Add(side);
                }
            }
        }
        return v.Count == 0 ? null : Made(v.ToArray(), n.ToArray(), c.ToArray(), uv.ToArray(), uv2.ToArray(), null);
    }

    /// <summary>A few sacks lying at its foot, two or three in a row and one on them.</summary>
    ArrayMesh? Left(Bank b, Vector3 origin)
    {
        var q = BagRules.Book.Sack; var pile = new Models.Models.SackPile((int)(b.World.Origin.X * 13 + b.World.Origin.Z * 7));
        float since = _q.SacksEveryM * (0.35f + 0.4f * Hash((int)b.World.Origin.X, (int)b.World.Origin.Z));
        int count = b.P.Length;
        for (int i = 0; i < count; i++)
        {
            since += b.P[i].DistanceTo(b.P[(i + 1) % count]);
            if (since < _q.SacksEveryM || b.Top[i] < 0.5f * b.Top.Max()) continue;
            int run = 2 + (int)(2 * Hash(i, count)), step = Math.Max(1, Mathf.RoundToInt(q.LongM * 0.98f / Mathf.Max(0.05f, b.P[i].DistanceTo(b.P[(i + 1) % count]))));
            bool room = true;
            for (int k = 0; k < run * step && room; k++) room = b.Out[(i + k) % count] > 0.75f && b.N[(i + k) % count].Dot(b.N[i]) > 0.98f;
            if (!room) continue;
            for (int k = 0; k <= run; k++)
            {
                bool over = k == run; int j = (i + (over ? step / 2 : k * step)) % count;
                var side = Side(b, j); var o = new Vector3(side.X, 0, side.Y);
                var (at, _) = On(b, j, 0.86f + 0.05f * Hash(k, i), 1);
                var up = (Vector3.Up + o * 0.22f).Normalized();
                var along = up.Cross(o).Normalized();
                pile.Lay(at - origin + up * (over ? q.HighM * 1.18f : q.HighM * 0.26f), along, up, q.LongM, q.WideM, k, 0, q.SagM * 0.5f);
            }
            since = 0;
        }
        return pile.Sacks.Count == 0 ? null : pile.Sew(true);
    }
}

using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// The kit crates, read from the snapshot: stacked on a cargo pad by its kit stores, set down beside a site by the kit delivered and
/// not yet built in, and in the hands of a colonist carrying one. One MultiMesh, rewritten each frame (a handful of crates; the carried
/// ones move with their colonist). A crate is one trip's load (the kit over its crate count, up to crew.json carry_kg).
/// </summary>
public sealed partial class CrateLayer : Node3D
{
    MultiMesh _mm = null!;
    GameData _data = null!;
    double _carryKg, _fullPad;
    readonly Dictionary<string, double> _cargoCrateKg = new(StringComparer.Ordinal);   // what Earth crates (data/earth.json): food pallets, water tanks, spares
    readonly List<Transform3D> _at = new();
    const float Pitch = 1.05f;   // crate spacing on the ground (m)
    const int MaxPerStack = 2;
    const float HeldScale = 0.45f; static readonly Vector3 HeldAt = new(0, -0.05f, 0.12f);   // the crate in somebody's arms, from the middle between their hands

    public void Setup(GameData data)
    {
        _data = data;
        _carryKg = data.Crew.Need("carry_kg");
        _fullPad = data.Crew.Need("pad_stack_crates");
        foreach (var it in data.Earth.Catalogue.Values)
            if (!it.Seat && it.Resource != null && !it.Resource.StartsWith("kit_", StringComparison.Ordinal) && it.Kg > 0) _cargoCrateKg[it.Resource] = it.Kg;
    }

    readonly ShaderMaterial _look = (ShaderMaterial)BuildingLayer.VertexMaterial().Duplicate();   // its own: the pad's floods go out
    float _lit = -1;

    /// <summary>How far the floods over the pads burn (0 to 1): what they throw on the crates.</summary>
    public void Lit(float share)
    {
        if (share == _lit) return;
        _lit = share;
        _look.SetShaderParameter("floodlit", share);
    }

    public override void _Ready()
    {
        _mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = Models.Models.Crate() };
        AddChild(new MultiMeshInstance3D { Multimesh = _mm, MaterialOverride = _look });
        CartMeshes();
        // surveyor's stakes round ground being levelled: a thin pale post, an orange flag at its top
        _posts = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = new BoxMesh { Size = new Vector3(0.07f, 1.2f, 0.07f) } };
        _flags = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = new BoxMesh { Size = new Vector3(0.34f, 0.22f, 0.03f) } };
        AddChild(new MultiMeshInstance3D { Multimesh = _posts, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.85f, 0.83f, 0.78f), Roughness = 0.8f } });
        AddChild(new MultiMeshInstance3D { Multimesh = _flags, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.42f, 0.1f), Roughness = 0.7f } });
    }

    // skeleton: a crude hand cart in front of whoever pushes a load, its heap in the colour of what lies on it
    MultiMesh _carts = null!, _heaps = null!;
    readonly List<Transform3D> _cartAt = new();
    readonly List<string> _cartOf = new();

    void CartMeshes()
    {
        static Mesh Boxes(params (Vector3 Size, Vector3 At)[] all)
        {
            var st = new SurfaceTool();
            st.Begin(Mesh.PrimitiveType.Triangles);
            foreach (var (size, at) in all) st.AppendFrom(new BoxMesh { Size = size }, 0, new Transform3D(Basis.Identity, at));
            return st.Commit();
        }
        _carts = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = Boxes(
            (new(0.9f, 0.06f, 1.2f), new(0, 0.42f, 0)), (new(0.05f, 0.3f, 1.2f), new(0.45f, 0.57f, 0)), (new(0.05f, 0.3f, 1.2f), new(-0.45f, 0.57f, 0)),
            (new(0.9f, 0.3f, 0.05f), new(0, 0.57f, 0.6f)), (new(0.9f, 0.3f, 0.05f), new(0, 0.57f, -0.6f)), (new(0.1f, 0.5f, 0.5f), new(0.55f, 0.25f, 0.1f)), (new(0.1f, 0.5f, 0.5f), new(-0.55f, 0.25f, 0.1f)),
            (new(0.05f, 0.05f, 0.5f), new(0.35f, 0.95f, -0.75f)), (new(0.05f, 0.05f, 0.5f), new(-0.35f, 0.95f, -0.75f)), (new(0.05f, 0.4f, 0.05f), new(0.35f, 0.8f, -0.58f)), (new(0.05f, 0.4f, 0.05f), new(-0.35f, 0.8f, -0.58f))) };
        _heaps = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = Boxes((new(0.82f, 0.22f, 1.1f), new(0, 0.6f, 0)), (new(0.5f, 0.16f, 0.7f), new(0, 0.76f, 0))) };
        AddChild(new MultiMeshInstance3D { Multimesh = _carts, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.9f, 0.45f, 0.1f), Roughness = 0.7f } });
        AddChild(new MultiMeshInstance3D { Multimesh = _heaps, MaterialOverride = new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 0.9f } });
    }

    MultiMesh _posts = null!, _flags = null!;
    readonly List<Vector3> _stakes = new();

    /// <summary>Stakes along the edge of a site's levelled ground, about every 3 m, on the ground as it is now.</summary>
    void Stake(BuildingSnap b)
    {
        double hx = b.Box.Hx + 0.9, hy = b.Box.Hy + 0.9;
        void Side(double x0, double y0, double x1, double y1)
        {
            int n = Math.Max(1, (int)Math.Round((Math.Abs(x1 - x0) + Math.Abs(y1 - y0)) / 3));
            for (int k = 0; k < n; k++)
            {
                var (x, y) = b.Box.World(x0 + (x1 - x0) * k / n, y0 + (y1 - y0) * k / n);
                _stakes.Add(new Vector3((float)x, OnLand.At(x, y), (float)-y));
            }
        }
        Side(-hx, -hy, hx, -hy); Side(hx, -hy, hx, hy); Side(hx, hy, -hx, hy); Side(-hx, hy, -hx, -hy);
    }

    double CrateKg(string kind) => _data.Buildings.TryGetValue(kind, out var d) && d.Cost.KitKg > 0
        ? Math.Min(d.Cost.KitKg / Math.Max(1, d.Cost.Crates), _carryKg) : _carryKg;

    public void Draw(ColonySnapshot s, double now, float indoorY, CrewLayer crew)
    {
        _at.Clear();
        _stakes.Clear();
        if (s.Buildings.Count <= 400)   // a big colony's pads are a blur from the camera that sees them all; the carried crates still show
            foreach (var b in s.Buildings)
            {
                var world = BuildingLayer.WorldOf(b);
                if (b.Work is { Down: false } w)
                {
                    if (w.Levelling) Stake(b);
                    // the kit set down along the site's south side, used up as the work goes in
                    double left = Math.Max(0, w.KitKg - w.Built * w.KitNeedKg);
                    int n = (int)Math.Ceiling(left / Math.Max(1, w.CrateKg) - 1e-6);
                    Row(world, b, n, alongSouth: true);
                    continue;
                }
                int crates = 0;
                bool pad = false;
                foreach (var st in b.Stores)
                    if (st.Resource.StartsWith("kit_", StringComparison.Ordinal)) { pad = true; if (st.Level > 1e-6) crates += (int)Math.Ceiling(st.Level / CrateKg(st.Resource[4..]) - 1e-6); }
                // a pad (it holds kits) also stacks what Earth landed in crates: a crate per catalogue line's kg
                if (pad)
                    foreach (var st in b.Stores)
                        if (st.Level > 1e-6 && _cargoCrateKg.TryGetValue(st.Resource, out var kg)) crates += (int)Math.Ceiling(st.Level / kg - 1e-6);
                if (crates > 0) Grid(world, b, crates);
            }
        for (int i = 0; i < s.Colonists.Count && i < crew.Grip.Length; i++)
        {
            var c = s.Colonists[i];
            if (!c.Alive) continue;
            bool empty = c.Hands == 1 && c.Outside && c.Load != null;   // the cart stands there while they load it
            if (!empty && !Acting.Holds(c, now)) continue;
            var xf = CrewLayer.Place(c, now, indoorY);
            if (c.Outside && c.Load is { } load && (empty || load.Kg > 0)) { _cartAt.Add(new Transform3D(xf.Basis, xf.Origin + xf.Basis * new Vector3(0, 0, 1.15f))); _cartOf.Add(empty ? "" : load.Word); continue; }
            _at.Add(new Transform3D(xf.Basis.Scaled(Vector3.One * HeldScale), crew.Grip[i] + xf.Basis * HeldAt));   // on their forearms, moving with them
        }
        if (_carts.InstanceCount != _cartAt.Count) _carts.InstanceCount = _heaps.InstanceCount = _cartAt.Count;
        for (int i = 0; i < _cartAt.Count; i++)
        {
            _carts.SetInstanceTransform(i, _cartAt[i]); _heaps.SetInstanceTransform(i, _cartOf[i].Length > 0 ? _cartAt[i] : new Transform3D(Basis.Identity.Scaled(Vector3.Zero), _cartAt[i].Origin));
            _heaps.SetInstanceColor(i, _cartOf[i] switch { "ice" => new Color(0.75f, 0.88f, 0.95f), "slag" => new Color(0.16f, 0.15f, 0.15f), "steel" or "beams" => new Color(0.55f, 0.58f, 0.62f), "dirt" => new Color(0.55f, 0.27f, 0.14f), "iron sand" => new Color(0.24f, 0.17f, 0.15f), _ => new Color(0.8f, 0.76f, 0.7f) });
        }
        _cartAt.Clear(); _cartOf.Clear();
        if (_mm.InstanceCount != _at.Count) _mm.InstanceCount = _at.Count;
        for (int i = 0; i < _at.Count; i++) _mm.SetInstanceTransform(i, _at[i]);
        if (_posts.InstanceCount != _stakes.Count) _posts.InstanceCount = _flags.InstanceCount = _stakes.Count;
        for (int i = 0; i < _stakes.Count; i++)
        {
            _posts.SetInstanceTransform(i, new Transform3D(Basis.Identity, _stakes[i] + new Vector3(0, 0.6f, 0)));
            _flags.SetInstanceTransform(i, new Transform3D(new Basis(Vector3.Up, 0.5f + 0.35f * (i % 3)), _stakes[i] + new Vector3(0.12f, 1.08f, 0.05f)));
        }
    }

    /// <summary>Crates on a pad: rows across its footprint, two high when it fills. A landing is far more crates than there is room to draw, so the stack
    /// is a share: full at pad_stack_crates (data/crew.json), and lower as they are carried off. The last crate there is always drawn.</summary>
    void Grid(Transform3D world, BuildingSnap b, int n)
    {
        var (hx, hy) = MarsColony.Data.Placement.Turned(b.RotDeg) ? (b.Box.Hy, b.Box.Hx) : (b.Box.Hx, b.Box.Hy);   // its own width and depth
        int cols = Math.Max(1, (int)((2 * hx - 0.8) / Pitch)), rows = Math.Max(1, (int)((2 * hy - 0.8) / Pitch));
        int cap = cols * rows * MaxPerStack;
        n = Math.Min(cap, (int)Math.Ceiling(n / _fullPad * cap - 1e-6));
        for (int k = 0; k < n; k++)
        {
            int layer = k / (cols * rows), cell = k % (cols * rows), r = cell / cols, col = cell % cols;
            float x = (float)(-(cols - 1) * Pitch / 2 + col * Pitch), z = (float)(-(rows - 1) * Pitch / 2 + r * Pitch);
            float yaw = ((k * 37) % 7 - 3) * 0.03f;
            _at.Add(world * new Transform3D(new Basis(Vector3.Up, yaw), new Vector3(x, 0.08f + layer * 0.76f, z)));
        }
    }

    /// <summary>Crates set down in a row just off a site's south edge.</summary>
    void Row(Transform3D world, BuildingSnap b, int n, bool alongSouth)
    {
        if (n <= 0) return;
        int per = Math.Max(1, (int)((2 * b.Box.Hx) / Pitch));
        n = Math.Min(n, per * 2 * MaxPerStack);
        double off = b.Box.Hy + 1.8 + Stands.FurtherSouth(b);   // the builders work between them and the wall
        for (int k = 0; k < n; k++)
        {
            int layer = k / (per * 2), cell = k % (per * 2), r = cell / per, col = cell % per;
            float x = (float)(-(per - 1) * Pitch / 2 + col * Pitch);
            float z = (float)(off + r * Pitch);
            var (px, py) = b.Box.World(x, -z);
            _at.Add(new Transform3D(new Basis(Vector3.Up, (float)Math.Atan2(-b.Box.S, b.Box.C)), new Vector3((float)px, OnLand.At(px, py) + layer * 0.76f, (float)-py)));
        }
    }
}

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
    double _carryKg;
    readonly Dictionary<string, double> _cargoCrateKg = new(StringComparer.Ordinal);   // what Earth crates (data/earth.json): food pallets, water tanks, spares
    readonly List<Transform3D> _at = new();
    const float Pitch = 1.05f;   // crate spacing on the ground (m)
    const int MaxPerStack = 2;

    public void Setup(GameData data)
    {
        _data = data;
        _carryKg = data.Crew.Need("carry_kg");
        foreach (var it in data.Earth.Catalogue.Values)
            if (!it.Seat && it.Resource != null && !it.Resource.StartsWith("kit_", StringComparison.Ordinal) && it.Kg > 0) _cargoCrateKg[it.Resource] = it.Kg;
    }

    public override void _Ready()
    {
        _mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = Models.Models.Crate() };
        AddChild(new MultiMeshInstance3D { Multimesh = _mm, MaterialOverride = BuildingLayer.VertexMaterial() });
    }

    double CrateKg(string kind) => _data.Buildings.TryGetValue(kind, out var d) && d.Cost.KitKg > 0
        ? Math.Min(d.Cost.KitKg / Math.Max(1, d.Cost.Crates), _carryKg) : _carryKg;

    public void Draw(ColonySnapshot s, double now, float indoorY)
    {
        _at.Clear();
        if (s.Buildings.Count <= 400)   // a big colony's pads are a blur from the camera that sees them all; the carried crates still show
            foreach (var b in s.Buildings)
            {
                var world = BuildingLayer.WorldOf(b);
                if (b.Work is { Down: false } w)
                {
                    // the kit set down along the site's south side, used up as the work goes in
                    double left = Math.Max(0, w.KitKg - w.Done * w.KitNeedKg);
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
        foreach (var c in s.Colonists)
        {
            if (!c.Alive || c.CarryKg <= 0) continue;
            var xf = CrewLayer.Place(c, now, indoorY);
            _at.Add(new Transform3D(xf.Basis.Scaled(new Vector3(0.62f, 0.62f, 0.62f)), xf.Origin + xf.Basis * new Vector3(0, 0.75f, 0.5f)));
        }
        if (_mm.InstanceCount != _at.Count) _mm.InstanceCount = _at.Count;
        for (int i = 0; i < _at.Count; i++) _mm.SetInstanceTransform(i, _at[i]);
    }

    /// <summary>Crates on a pad: rows across its footprint, two high when it fills.</summary>
    void Grid(Transform3D world, BuildingSnap b, int n)
    {
        int cols = Math.Max(1, (int)((2 * b.HalfX - 0.8) / Pitch)), rows = Math.Max(1, (int)((2 * b.HalfY - 0.8) / Pitch));
        int cap = cols * rows * MaxPerStack;
        n = Math.Min(n, cap);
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
        int per = Math.Max(1, (int)((2 * b.HalfX) / Pitch));
        n = Math.Min(n, per * 2 * MaxPerStack);
        for (int k = 0; k < n; k++)
        {
            int layer = k / (per * 2), cell = k % (per * 2), r = cell / per, col = cell % per;
            float x = (float)(-(per - 1) * Pitch / 2 + col * Pitch);
            float z = (float)(b.HalfY + 0.7 + r * Pitch);
            _at.Add(new Transform3D(Basis.Identity, new Vector3((float)b.X + x, layer * 0.76f, (float)-b.Y + z)));
        }
    }
}

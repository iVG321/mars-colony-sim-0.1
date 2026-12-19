using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// What is selected, drawn on the ground (the old game's RTS rings, View/ColonistView.cs and View/PointerFeedback.cs, rewritten):
/// a ring under every selected colonist (one MultiMesh, so a group of 300 costs one draw) and a band round the selected building's
/// footprint. View only: it reads the snapshot and the selection, nothing else.
/// </summary>
public sealed partial class SelectionMarks : Node3D
{
    public static readonly Color Accent = new(1f, 0.82f, 0.28f);

    const float RingY = 0.05f;
    readonly RingSet _picked = new(Accent, 0.95f), _lit = new(HoverTint, 0.75f);
    readonly MeshInstance3D _band = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
    readonly MeshInstance3D _hoverBand = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
    readonly MeshInstance3D _hoverRing = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
    readonly Label3D _hoverTag = Tag(new Color(0.92f, 0.96f, 1f));
    (string Id, double X, double Y, double Hx, double Hy) _bandKey, _hoverKey;

    public static readonly Color HoverTint = new(0.8f, 0.92f, 1f);

    /// <summary>A name tag that keeps one size on screen at any zoom, drawn over the models.</summary>
    public static Label3D Tag(Color c) => new()
    {
        Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FixedSize = true, PixelSize = 0.0011f, FontSize = 22, OutlineSize = 7,
        NoDepthTest = true, Visible = false, Modulate = c, OutlineModulate = new Color(0, 0, 0, 0.85f), RenderPriority = 10, OutlineRenderPriority = 9,
    };

    public override void _Ready()
    {
        AddChild(_picked.Node);
        AddChild(_lit.Node);
        _band.MaterialOverride = Flat(Accent, 0.9f);
        AddChild(_band);
        _hoverBand.MaterialOverride = Flat(HoverTint, 0.6f);
        AddChild(_hoverBand);
        _hoverRing.Mesh = RingSet.Torus();
        _hoverRing.MaterialOverride = Flat(HoverTint, 0.7f);
        AddChild(_hoverRing);
        AddChild(_hoverTag);
    }

    /// <summary>Rings for a list of colonists in one MultiMesh: the selection, or the ones a drag box covers.</summary>
    sealed class RingSet
    {
        public readonly MultiMeshInstance3D Node;
        readonly MultiMesh _mm = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D };
        float[] _buf = Array.Empty<float>();

        public RingSet(Color colour, float alpha)
        {
            _mm.Mesh = Torus();
            Node = new MultiMeshInstance3D { Multimesh = _mm, MaterialOverride = Flat(colour, alpha), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        }

        public static TorusMesh Torus() => new() { InnerRadius = 0.42f, OuterRadius = 0.6f, Rings = 24, RingSegments = 4 };

        public void Set(IReadOnlyList<CrewMemberSnap> crew, IReadOnlyList<int> who, double t, float indoorY)
        {
            int n = 0;
            foreach (int i in who) if (i >= 0 && i < crew.Count && crew[i].Alive) n++;
            int count = Math.Max(n, 1);
            if (_buf.Length != count * 12) { _buf = new float[count * 12]; _mm.InstanceCount = count; }
            n = 0;
            foreach (int i in who)
            {
                if (i < 0 || i >= crew.Count || !crew[i].Alive) continue;
                var p = CrewLayer.Place(crew[i], t, indoorY).Origin;
                Put(n++, p.X, (crew[i].Outside ? 0 : indoorY) + RingY, p.Z, 1f);
            }
            if (n == 0) Put(0, 0, -100, 0, 0);
            _mm.Buffer = _buf;
        }

        void Put(int k, float x, float y, float z, float scale)
        {
            int o = k * 12;
            _buf[o + 0] = scale; _buf[o + 1] = 0; _buf[o + 2] = 0; _buf[o + 3] = x;
            _buf[o + 4] = 0; _buf[o + 5] = scale; _buf[o + 6] = 0; _buf[o + 7] = y;
            _buf[o + 8] = 0; _buf[o + 9] = 0; _buf[o + 10] = scale; _buf[o + 11] = z;
        }
    }

    /// <summary>An unshaded see-through material that reads by night as by day.</summary>
    public static StandardMaterial3D Flat(Color c, float alpha, bool vertexColour = false) => new()
    {
        AlbedoColor = new Color(c, alpha),
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        VertexColorUseAsAlbedo = vertexColour,
    };

    /// <summary>Rings under these colonists (dead ones get none), placed where the crew layer draws them at time t.</summary>
    public void Crew(IReadOnlyList<CrewMemberSnap> crew, IReadOnlyList<int> picked, double t, float indoorY) => _picked.Set(crew, picked, t, indoorY);

    /// <summary>Fainter rings under the colonists a drag box covers now (empty: none).</summary>
    public void Lit(IReadOnlyList<CrewMemberSnap> crew, IReadOnlyList<int> covered, double t, float indoorY) => _lit.Set(crew, covered, t, indoorY);

    /// <summary>The thing under the mouse: a faint ring under a colonist or a faint band round a building, and a small name tag over it.</summary>
    public void Hover(CrewMemberSnap? c, BuildingSnap? b, float buildingHeight, string? tag, double t, float indoorY)
    {
        _hoverRing.Visible = c != null;
        if (c != null)
        {
            var p = CrewLayer.Place(c, t, indoorY).Origin;
            _hoverRing.Position = new Vector3(p.X, (c.Outside ? 0 : indoorY) + RingY + 0.01f, p.Z);
            _hoverTag.Position = p + new Vector3(0, 2.0f, 0);
        }
        _hoverBand.Visible = b != null;
        if (b != null)
        {
            var key = (b.Id, b.X, b.Y, b.HalfX, b.HalfY);
            if (key != _hoverKey) { _hoverKey = key; _hoverBand.Mesh = Band(b.X, b.Y, b.HalfX, b.HalfY, 0.3, 0.22, 0.07f); }
            _hoverTag.Position = new Vector3((float)b.X, Mathf.Max(2.5f, buildingHeight + 1.2f), (float)-b.Y);
        }
        _hoverTag.Visible = tag != null && (c != null || b != null);
        if (tag != null && _hoverTag.Text != tag) _hoverTag.Text = tag;
    }

    /// <summary>A band round a building's footprint (null: none). Rebuilt only when the building or its footprint changes.</summary>
    public void Building(BuildingSnap? b)
    {
        if (b == null) { _band.Visible = false; _bandKey = default; return; }
        var key = (b.Id, b.X, b.Y, b.HalfX, b.HalfY);
        if (key != _bandKey) { _bandKey = key; _band.Mesh = Band(b.X, b.Y, b.HalfX, b.HalfY, 0.35, 0.45, 0.06f); }
        _band.Visible = true;
    }

    /// <summary>A flat rectangular band on the ground round (x, y) with half sizes hx, hy: inset metres out from the footprint, width wide.</summary>
    public static ArrayMesh Band(double x, double y, double hx, double hy, double inset, double width, float lift)
    {
        float ix = (float)(hx + inset), iy = (float)(hy + inset), ox = ix + (float)width, oy = iy + (float)width;
        float cx = (float)x, cz = (float)-y;
        Vector3 V(float dx, float dy) => new(cx + dx, lift, cz - dy);
        var o = new[] { V(-ox, -oy), V(ox, -oy), V(ox, oy), V(-ox, oy) };
        var i = new[] { V(-ix, -iy), V(ix, -iy), V(ix, iy), V(-ix, iy) };
        var verts = new List<Vector3>(24);
        for (int k = 0; k < 4; k++)
        {
            int n = (k + 1) % 4;
            verts.AddRange(new[] { o[k], o[n], i[n], o[k], i[n], i[k] });
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = verts.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}

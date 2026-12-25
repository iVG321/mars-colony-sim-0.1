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
    readonly RingSet _picked = new(Accent, 0.95f, through: true), _lit = new(HoverTint, 0.75f);
    readonly MeshInstance3D _band = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
    readonly MeshInstance3D _hoverBand = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
    readonly MeshInstance3D _hoverRing = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
    readonly WorldTag _hoverTag = Tag(new Color(0.92f, 0.96f, 1f), 4);
    (string Id, MarsColony.Data.TurnedBox Box, MarsColony.World.Land? Land) _bandKey, _hoverKey;

    public static readonly Color HoverTint = new(0.8f, 0.92f, 1f);

    /// <summary>A name tag over the thing under the mouse or the selection.</summary>
    public static WorldTag Tag(Color c, int priority) => new() { Visible = false, Modulate = c, Priority = priority };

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

        /// <summary>through: a fainter copy of the same rings drawn over walls and roofs, so a picked colonist behind one still shows
        /// where they are (the visible ring sits on top of it).</summary>
        public RingSet(Color colour, float alpha, bool through = false)
        {
            _mm.Mesh = Torus();
            Node = new MultiMeshInstance3D { Multimesh = _mm, MaterialOverride = Flat(colour, alpha), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            if (!through) return;
            var see = Flat(colour, 0.45f);
            see.NoDepthTest = true;
            see.RenderPriority = 5;
            Node.AddChild(new MultiMeshInstance3D { Multimesh = _mm, MaterialOverride = see, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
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
                Put(n++, p.X, OnLand.At(p.X, -p.Z) + (crew[i].Outside ? 0 : indoorY) + RingY, p.Z, 1f);
            }
            if (n == 0) Put(0, 0, -100, 0, 0);
            _mm.Buffer = _buf;
        }

        /// <summary>Small rings on the ground at these colonists' "go here" spots.</summary>
        public void SetAt(IReadOnlyList<int> who, IReadOnlyList<CrewMemberSnap> crew)
        {
            int n = 0;
            foreach (int i in who) if (Going(crew[i])) n++;
            int count = Math.Max(n, 1);
            if (_buf.Length != count * 12) { _buf = new float[count * 12]; _mm.InstanceCount = count; }
            n = 0;
            foreach (int i in who)
                if (Going(crew[i]) && crew[i].OrderAt is { } at) Put(n++, (float)at.X, OnLand.At(at.X, at.Y) + 0.06f, (float)-at.Y, 0.7f);
            if (n == 0) Put(0, 0, -100, 0, 0);
            _mm.Buffer = _buf;
        }

        // once they stand on it their own ring says so
        static bool Going(CrewMemberSnap c) => c.OrderAt != null && !(c.ToSpot && c.Doing is CrewDoing.Chore or CrewDoing.Indoors);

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
            _hoverRing.Position = new Vector3(p.X, OnLand.At(p.X, -p.Z) + (c.Outside ? 0 : indoorY) + RingY + 0.01f, p.Z);
            _hoverTag.Position = p + new Vector3(0, 2.0f, 0);
        }
        _hoverBand.Visible = b != null;
        if (b != null)
        {
            var key = (b.Id, b.Box, OnLand.Now);
            if (key != _hoverKey) { _hoverKey = key; _hoverBand.Mesh = OnLand.Frame(b.Box.Grow(0.3), 0.22f, 0.11f); }
            _hoverTag.Position = new Vector3((float)b.X, (float)b.Z + Mathf.Max(2.5f, buildingHeight + 1.2f), (float)-b.Y);
        }
        _hoverTag.Visible = tag != null && (c != null || b != null);
        if (tag != null && _hoverTag.Text != tag) _hoverTag.Text = tag;
    }

    // ---- orders: a flash where an order landed, a line from each selected colonist to their live order, a ring on a "go here" spot

    public static readonly Color OrderGreen = new(0.35f, 0.95f, 0.45f), Refused = new(1f, 0.38f, 0.3f), Warned = new(1f, 0.86f, 0.4f);
    const float PingS = 0.8f;
    readonly List<(MeshInstance3D Node, StandardMaterial3D Mat, double Born, float Radius)> _pings = new();
    readonly MeshInstance3D _lines = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    readonly ArrayMesh _lineMesh = new();
    readonly List<Vector3> _lineVerts = new();
    readonly Godot.Collections.Array _lineArrays = new();
    readonly RingSet _spots = new(OrderGreen, 0.9f);
    bool _linesReady;

    void LinesReady()
    {
        if (_linesReady) return;
        _linesReady = true;
        _lines.Mesh = _lineMesh;
        _lines.MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(OrderGreen, 0.85f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, NoDepthTest = true };
        AddChild(_lines);
        AddChild(_spots.Node);
    }

    /// <summary>A ring at (x, y) that shrinks to radius and fades: green where an order landed, red where it was refused.</summary>
    public void Ping(double x, double y, float radius, bool ok)
    {
        var mat = Flat(ok ? OrderGreen : Refused, 1f);
        var node = new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.86f, OuterRadius = 1f, Rings = 32, RingSegments = 4 }, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        node.Position = new Vector3((float)x, OnLand.At(x, y) + 0.12f, (float)-y);
        AddChild(node);
        _pings.Add((node, mat, Time.GetTicksMsec() / 1000.0, radius));
        Animate();
    }

    /// <summary>The pings' frame: each one shrinks from 1.6x to its radius and fades out in PingS.</summary>
    public void Animate()
    {
        double now = Time.GetTicksMsec() / 1000.0;
        for (int k = _pings.Count - 1; k >= 0; k--)
        {
            var (node, mat, born, r) = _pings[k];
            float f = (float)((now - born) / PingS);
            if (f >= 1) { node.QueueFree(); _pings.RemoveAt(k); continue; }
            float sc = r * (1.6f - 0.6f * f);
            node.Scale = new Vector3(sc, 1, sc);
            mat.AlbedoColor = new Color(mat.AlbedoColor, 1f - f * f);
        }
    }

    /// <summary>Dashed lines from each colonist to where their order points (a, b in the scene), and a ring on each "go here" spot.</summary>
    public void Orders(IReadOnlyList<(Vector3 A, Vector3 B)> lines, IReadOnlyList<CrewMemberSnap> crew, IReadOnlyList<int> spotsOf, double t, float indoorY)
    {
        LinesReady();
        _lineMesh.ClearSurfaces();
        _lineVerts.Clear();
        // dashed (0.7 m on, 0.5 m off, at most 40 dashes a line, longer ones stretch); a big group's lines are solid: one array, one upload
        bool dashed = lines.Count <= 40;
        foreach (var (a, b) in lines)
        {
            float len = a.DistanceTo(b);
            if (len < 0.3f) continue;
            if (!dashed) { _lineVerts.Add(a); _lineVerts.Add(b); continue; }
            var dir = (b - a) / len;
            float period = Mathf.Max(1.2f, len / 40f), on = period * 0.58f;
            for (float d = 0; d < len; d += period)
            {
                _lineVerts.Add(a + dir * d);
                _lineVerts.Add(a + dir * Mathf.Min(d + on, len));
            }
        }
        if (_lineVerts.Count > 0)
        {
            _lineArrays.Resize((int)Mesh.ArrayType.Max);
            _lineArrays[(int)Mesh.ArrayType.Vertex] = _lineVerts.ToArray();
            _lineMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Lines, _lineArrays);
        }
        _spots.SetAt(spotsOf, crew);
    }

    /// <summary>A band round a building's footprint (null: none). Rebuilt only when the building or its footprint changes.</summary>
    public void Building(BuildingSnap? b)
    {
        if (b == null) { _band.Visible = false; _bandKey = default; return; }
        var key = (b.Id, b.Box, OnLand.Now);
        if (key != _bandKey) { _bandKey = key; _band.Mesh = OnLand.Frame(b.Box.Grow(0.35), 0.45f, 0.1f); }
        _band.Visible = true;
    }

    readonly List<MeshInstance3D> _alike = new();
    IReadOnlyList<BuildingSnap>? _alikeNow;

    /// <summary>A band round each of the buildings picked with it (null: none). Built once for a list.</summary>
    public void Alike(IReadOnlyList<BuildingSnap>? all)
    {
        if (ReferenceEquals(all, _alikeNow)) return;
        _alikeNow = all;
        int n = all?.Count ?? 0;
        for (int i = 0; i < Math.Max(n, _alike.Count); i++)
        {
            if (i >= _alike.Count) { _alike.Add(new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = _band.MaterialOverride }); AddChild(_alike[i]); }
            _alike[i].Visible = i < n;
            _alike[i].Mesh = i < n ? OnLand.Frame(all![i].Box.Grow(0.35), 0.45f, 0.1f) : null;
        }
    }
}

using MarsColony.Data;
using MarsColony.Host;
using MarsColony.Snapshot;
using MarsColony.World;

namespace MarsColony.View;

/// <summary>
/// The building being placed: its real model, a light tint with bright edges, green where it fits and red where it does not, its footprint and the ground
/// its neighbours keep free of it drawn on the ground, everything in the way lit amber (the first outlined in red), and the placement rule's words over it ("too close to Wind turbine: move it 5 m off (needs 80 m)"). The
/// On a slope it stands at the level its ground will be made to, and the ground it needs shows what that takes: amber where soil comes off, blue
/// where it goes on, deeper colour for more (a room that docks takes its neighbour's floor level, so it may be all one or the other). The
/// words and the colour come from the same check the sim runs on the order (Placement.Check through the Host); the ghost decides nothing.
/// </summary>
public sealed partial class Ghost : Node3D
{
    static readonly Color Ok = new(0.25f, 0.95f, 0.35f, 0.42f), Bad = new(1f, 0.2f, 0.12f, 0.45f);
    /// <summary>A light tint, stronger where the surface turns away: the shape reads by its edges and what stands behind shows through.</summary>
    const string EdgeTint = """
        shader_type spatial;
        render_mode unshaded, cull_back, depth_draw_always, shadows_disabled;
        uniform vec4 tint : source_color;
        uniform float body = 0.1;
        uniform float edge = 0.75;
        uniform float grow = 0.0;
        void vertex() { VERTEX += NORMAL * grow; }
        void fragment() {
            float turned = 1.0 - abs(dot(normalize(NORMAL), normalize(VIEW)));
            ALBEDO = tint.rgb;
            ALPHA = mix(body, edge, smoothstep(0.45, 1.0, turned));
        }
        """;
    static readonly Shader EdgeShader = new() { Code = EdgeTint };
    readonly ShaderMaterial _okModel = Edge(Ok, 0.12f, 0.8f, 0), _badModel = Edge(Bad, 0.1f, 0.8f, 0), _carriedModel = Edge(new Color(0.85f, 0.93f, 1f), 0.1f, 0.7f, 0), _okFlat = Edge(Ok, 0.4f, 0.85f, 0), _badFlat = Edge(Bad, 0.4f, 0.85f, 0),
        _hitMat = Edge(new Color(1f, 0.72f, 0.1f), 0.5f, 0.95f, 0.04f);
    readonly Node3D _hits = new();
    (string Kind, double X, double Y, double Rot, int Layout) _hitsKey;
    readonly Dictionary<string, Node3D> _models = new(StringComparer.Ordinal);
    readonly StandardMaterial3D _okMat = Mat(Ok), _badMat = Mat(Bad);
    readonly StandardMaterial3D _lineOk = Line(new Color(0.45f, 1f, 0.5f, 0.9f)), _lineBad = Line(new Color(1f, 0.35f, 0.25f, 0.95f)), _lineCarried = Line(new Color(0.9f, 0.95f, 1f, 0.6f)), _ringMat = Line(new Color(1f, 1f, 1f, 0.45f));
    readonly MeshInstance3D _foot = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    readonly MeshInstance3D _ring = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    readonly MeshInstance3D _blocker = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    readonly MeshInstance3D _ports = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    readonly ShaderMaterial _poorFlat = Edge(new Color(1f, 0.66f, 0.12f, 0.42f), 0.4f, 0.85f, 0);
    readonly StandardMaterial3D _linePoor = Line(new Color(1f, 0.74f, 0.2f, 0.95f));
    readonly StandardMaterial3D _portMat = Line(new Color(0.45f, 1f, 0.5f, 0.85f));
    readonly MeshInstance3D _portFill = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = Line(new Color(0.35f, 1f, 0.45f, 0.28f)) };
    readonly MeshInstance3D _shutPorts = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = Line(new Color(0.72f, 0.74f, 0.77f, 0.8f)) };
    readonly MeshInstance3D _onShut = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = Line(new Color(0.72f, 0.74f, 0.77f, 0.5f)) };
    (int Count, (double, double) First, (double, double) Last, float Half, Land? Land) _shutKey;
    ((double X, double Y)? At, float Half) _onShutKey;
    readonly MeshInstance3D _onPort = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = Line(new Color(0.5f, 1f, 0.55f, 0.75f)) };
    readonly MeshInstance3D _ownPorts = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = Line(new Color(0.8f, 1f, 0.82f, 0.7f)) };
    (string, double, double, double) _ownKey;
    (int Count, (double, double) First, (double, double) Last, float Half, Land? Land) _portsKey;
    ((double X, double Y)? At, float Half) _onKey;
    const int MostArrows = 32;   // the nearest hatches; in a big colony the rest have their squares
    readonly MultiMeshInstance3D _arrows = new()
    {
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = Line(new Color(0.4f, 1f, 0.5f, 0.95f)),
        Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = new CylinderMesh { TopRadius = 1, BottomRadius = 0, Height = 2, RadialSegments = 4, Rings = 1 }, InstanceCount = MostArrows, VisibleInstanceCount = 0 },
    };
    readonly MeshInstance3D _soil = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = Soil() };
    (TurnedBox Box, double Z, Land? Land) _soilKey;
    (TurnedBox Box, bool Ok, Land? Land) _footKey, _ringKey;
    readonly MeshInstance3D _kept = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = Kept() };
    (string Kind, double Turn, int Cx, int Cy, int Layout, Land? Land) _keptKey;
    readonly MeshInstance3D _perimeter = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = Line(new Color(1f, 0.78f, 0.15f, 0.9f)) };
    (string, (double, double, double), int, Land?) _perimeterKey;
    readonly WorldTag _label = new() { Priority = 6 };
    Node3D? _shown;
    readonly Node3D _street = new() { Visible = false };
    readonly Dictionary<string, List<(MultiMeshInstance3D Node, Transform3D At)>> _streetOf = new(StringComparer.Ordinal);   // per kind of piece: its model's parts, one instance a piece

    static ShaderMaterial Edge(Color c, float body, float edge, float grow)
    {
        var m = new ShaderMaterial { Shader = EdgeShader, RenderPriority = 5 };
        m.SetShaderParameter("tint", c); m.SetShaderParameter("body", body); m.SetShaderParameter("edge", edge); m.SetShaderParameter("grow", grow);
        return m;
    }

    static StandardMaterial3D Mat(Color c) => new()
    {
        AlbedoColor = c, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled, NoDepthTest = false, RenderPriority = 5,
    };

    static StandardMaterial3D Line(Color c) => new()
    {
        AlbedoColor = c, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        NoDepthTest = true, RenderPriority = 6, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };

    static StandardMaterial3D Kept() => new()
    {
        AlbedoColor = new Color(1f, 0.42f, 0.25f, 0.2f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled, RenderPriority = 3,
    };

    static StandardMaterial3D Soil() => new()
    {
        AlbedoColor = Colors.White, VertexColorUseAsAlbedo = true, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled, RenderPriority = 4,
    };

    public override void _Ready()
    {
        AddChild(_kept);
        AddChild(_perimeter);
        AddChild(_soil);
        AddChild(_foot);
        AddChild(_ring);
        AddChild(_blocker);
        AddChild(_hits);
        AddChild(_ports);
        AddChild(_portFill);
        AddChild(_onPort);
        AddChild(_shutPorts);
        AddChild(_onShut);
        AddChild(_arrows);
        AddChild(_ownPorts);
        AddChild(_label);
        AddChild(_street);
        Visible = false;
    }

    /// <summary>The ghost of kind at sim (x, y) turned rot, coloured by the check, with its words.</summary>
    public void Show(BuildingDef def, GameData data, double x, double y, double rot, PlaceCheck check, bool carried, string words, BuildingSnap? blocker, float height, bool poor = false)
    {
        poor &= check.Ok && !carried;   // it may stand there, and gives less than it could: amber
        Visible = true;
        _street.Visible = false;
        if (!_models.TryGetValue(def.Id, out var node))
        {
            node = new Node3D();
            foreach (var part in BuildingLayer.ModelOf(def, data).Parts)
                node.AddChild(new MeshInstance3D { Mesh = part.Mesh, Transform = part.At, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            AddChild(node);
            _models[def.Id] = node;
        }
        if (_shown != node)
        {
            if (_shown != null) _shown.Visible = false;
            _shown = node;
        }
        node.Visible = true;
        var box = TurnedBox.Of(def, x, y, rot);
        // refused ground has no level: the ghost stands on the middle of it
        float z = check.Ok ? (float)check.Level.Z : OnLand.At(x, y);
        // a panel or a skid is low and lies flat to the camera: its faces need more colour than a room's
        var mat = carried ? _carriedModel : def.Pressurised ? check.Ok ? _okModel : _badModel : poor ? _poorFlat : check.Ok ? _okFlat : _badFlat;
        foreach (var child in node.GetChildren())
            if (child is MeshInstance3D mi && mi.MaterialOverride != mat) mi.MaterialOverride = mat;
        node.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(-(float)rot)), new Vector3((float)x, z + 0.02f, (float)-y));

        var footKey = (box, check.Ok, OnLand.Now);
        if (footKey != _footKey) { _footKey = footKey; _foot.Mesh = OnLand.Frame(box, 0.12f); }
        _foot.MaterialOverride = carried ? _lineCarried : poor ? _linePoor : check.Ok ? _lineOk : _lineBad;
        _foot.Visible = true;
        var soilKey = (box, (double)z, OnLand.Now);
        _soil.Visible = check.Ok && check.Level.WorkS > 0;
        if (_soil.Visible && soilKey != _soilKey) { _soilKey = soilKey; _soil.Mesh = CutAndFill(box, z); }
        // the room it lacks, only when that is what is wrong; for the rest the tint (KeptGround) shows the ground they need
        double ring = def.Pressurised && !carried && check.Problem == PlaceProblem.Clearance ? check.NeedM : 0;
        _ring.Visible = ring > 0.05;
        if (_ring.Visible)
        {
            var ringKey = (box.Grow(ring), true, OnLand.Now);
            if (ringKey != _ringKey) { _ringKey = ringKey; _ring.Mesh = OnLand.Frame(box.Grow(ring), 0.08f); }
            _ring.MaterialOverride = _ringMat;
        }
        // once it is on a hatch, its own hatches, small: why it fits this way round, and where the next room can go
        _ownPorts.Visible = check.Ok && def.Pressurised && def.Docks.Count > 0;
        if (_ownPorts.Visible && _ownKey != (def.Id, x, y, rot))
        {
            _ownKey = (def.Id, x, y, rot);
            _ownPorts.Mesh = Squares(Placement.Docks(def, x, y, rot).Select(d => (d.X, d.Y)).ToList(), 0.45f, false);
        }
        _blocker.Visible = blocker != null;
        if (blocker != null)
        {
            _blocker.Mesh = Outline((float)blocker.Box.Hx + 0.3f, (float)blocker.Box.Hy + 0.3f, 0.18f);
            _blocker.Rotation = new Vector3(0, (float)Math.Atan2(-blocker.Box.S, blocker.Box.C), 0);
            _blocker.MaterialOverride = _lineBad;
            _blocker.Position = new Vector3((float)blocker.X, (float)blocker.Z + 0.08f, (float)-blocker.Y);
        }
        _label.Text = $"{def.Name}\n{words.Replace(". ", ".\n").Replace(": move it", ":\nmove it").Replace("; no power", ";\nno power").Replace(" and it snaps", "\nand it snaps")}";
        _label.Modulate = carried ? Colors.White : poor ? new Color(1f, 0.8f, 0.4f) : check.Ok ? new Color(0.78f, 1f, 0.78f) : new Color(1f, 0.72f, 0.66f);
        _label.Position = new Vector3((float)x, z + height + 1.5f, (float)-y);
    }

    readonly Dictionary<string, Node3D> _hitNodes = new(StringComparer.Ordinal);   // the amber models made so far, kept while the layout stays: the ghost goes back and forth over the same few
    readonly HashSet<string> _hitNow = new(StringComparer.Ordinal);

    /// <summary>Everything in the way of the ghost, lit up: its own model, in amber, over the one that stands.</summary>
    public void InTheWay(GameData data, BuildingDef def, double x, double y, double rot, PlaceCheck check, ColonySnapshot s)
    {
        _hits.Visible = check.BlockerId != null;
        if (!_hits.Visible) return;
        var key = (def.Id, x, y, rot, s.LayoutVersion);
        if (key == _hitsKey) return;
        if (_hitsKey.Layout != s.LayoutVersion)
        {
            foreach (var old in _hitNodes.Values) old.QueueFree();
            _hitNodes.Clear();
        }
        _hitsKey = key;
        _hitNow.Clear();
        int fresh = 0;
        const int AFrame = 2;   // new amber models in one frame; the rest come in the next ones
        const int Most = 24;   // a perimeter over a whole colony: the nearest rule breaker is in the words, the rest is plain to see
        foreach (var b in s.Buildings)
        {
            var o = new Footprint(b.Id, b.Kind, b.X, b.Y, b.RotDeg);
            if (b.Id != check.BlockerId && (_hitNow.Count >= Most || !Placement.InTheWay(data, def.Id, x, y, rot, o))) continue;
            _hitNow.Add(b.Id);
            if (_hitNodes.ContainsKey(b.Id)) continue;
            if (b.Id != check.BlockerId && fresh >= AFrame) { _hitsKey.Kind = ""; continue; }   // asked again next frame
            fresh++;
            var node = new Node3D { Transform = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(-(float)b.RotDeg)), new Vector3((float)b.X, (float)b.Z, (float)-b.Y)) };
            foreach (var part in BuildingLayer.ModelOf(data.Buildings[b.Kind], data).Parts)
                node.AddChild(new MeshInstance3D { Mesh = part.Mesh, Transform = part.At, MaterialOverride = _hitMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            _hits.AddChild(node);
            _hitNodes[b.Id] = node;
        }
        foreach (var (id, node) in _hitNodes) if (_hitNow.Contains(id) != node.Visible) node.Visible = !node.Visible;
    }

    /// <summary>A kind that keeps every room this far off gets its perimeter drawn (a reactor), not only its tint.</summary>
    const double PerimeterFromM = 60;

    /// <summary>The perimeters rooms must stay out of: round the ghost while it is a reactor, round every reactor that stands while it is a room.</summary>
    public void Perimeters(GameData data, BuildingDef def, double x, double y, double rot, ColonySnapshot s)
    {
        var key = (def.Id, def.Pressurised ? (0, 0, 0) : (x, y, rot), s.LayoutVersion, OnLand.Now);
        if (key == _perimeterKey) return;
        _perimeterKey = key;
        var at = new List<Vector3>();
        void Line(TurnedBox box, double ring)
        {
            // dashes a metre and a half long, a stretch of the line each
            foreach (var (px, py, nx, ny) in PowerLines.Round(box, ring, 3))
            {
                Vector3 On(double u, double v) { double ax = px - ny * u + nx * v, ay = py + nx * u + ny * v; return new((float)ax, OnLand.At(ax, ay) + 0.12f, (float)-ay); }
                Quad(at, On(-0.75, 0), On(0.75, 0), On(0.75, 0.3), On(-0.75, 0.3));
            }
        }
        if (def.Pressurised)
        {
            foreach (var b in s.Buildings)
                if (data.Buildings[b.Kind].Clearance.Rooms is >= PerimeterFromM and var ring) Line(b.Box, ring);
        }
        else if (def.Clearance.Rooms >= PerimeterFromM)
            Line(TurnedBox.Of(def, x, y, rot), def.Clearance.Rooms);
        _perimeter.Mesh = Soup(at.ToArray());
    }

    const double KeptReachM = 26, KeptStepM = 6, KeptCellM = 0.25;
    Task<Vector3[]>? _keptWork;
    (string Kind, double Turn, int Cx, int Cy, int Layout, Land? Land) _keptAsked;

    /// <summary>The ground round the ghost that the buildings near it keep free of this kind (Placement.KeptClear), tinted: it fits wherever its
    /// footprint stays off the tint. Made again only when what it shows changes (the kind, the layout, the turn of a kind that stands in rows) or the
    /// ghost has moved a few metres on, and off the frame: the tint reaches far past the ghost, so the old one serves until the new one is in.</summary>
    public void KeptGround(GameData data, BuildingDef def, double x, double y, double rot, ColonySnapshot s)
    {
        // a room goes onto a hatch (its squares) and an upgrade onto its building: neither looks for free ground
        _perimeter.Visible = true;
        _kept.Visible = !def.Pressurised && def.Upgrades == null;
        if (!_kept.Visible) return;
        if (_keptWork is { IsCompleted: true } done)
        {
            _keptWork = null;
            _keptKey = _keptAsked;
            if (done.Exception is { } wrong) GD.PushError($"kept ground: {wrong.InnerException}");
            _kept.Mesh = done.IsCompletedSuccessfully ? Soup(done.Result) : null;
        }
        int kx = (int)Math.Round(x / KeptStepM), ky = (int)Math.Round(y / KeptStepM);
        double turn = def.Clearance.Row != null ? Math.Round(Placement.Turn360(rot) % 180, 6) : 0;   // half a turn round, a row's gaps are the same
        var key = (def.Id, turn, kx, ky, s.LayoutVersion, OnLand.Now);
        if (_keptKey.Kind != def.Id || _keptKey.Layout != s.LayoutVersion) _kept.Mesh = null;   // another kind's tint, or one with a building short, would lie
        if (key == _keptKey || _keptWork != null) return;
        _keptAsked = key;
        var land = OnLand.Now;
        _keptWork = Task.Run(() => KeptCells(data, def, kx * KeptStepM - KeptReachM, ky * KeptStepM - KeptReachM, rot, s, land));
    }

    /// <summary>The tinted cells from (x0, y0) on, as triangles on the ground. Off the main thread: it reads only what nobody writes.</summary>
    static Vector3[] KeptCells(GameData data, BuildingDef def, double x0, double y0, double rot, ColonySnapshot s, Land? land)
    {
        int n = (int)(2 * KeptReachM / KeptCellM);
        var tint = new bool[n * n];
        foreach (var b in s.Buildings)
        {
            // only the cells its ring can reach
            double ring = Math.Max(def.Clearance.Largest, data.Buildings[b.Kind].Clearance.Largest);
            int Cell(double at, double from) => (int)Math.Clamp(Math.Floor((at - from) / KeptCellM), -1, n);
            int i0 = Math.Max(0, Cell(b.X - b.HalfX - ring, x0)), i1 = Math.Min(n - 1, Cell(b.X + b.HalfX + ring, x0));
            int j0 = Math.Max(0, Cell(b.Y - b.HalfY - ring, y0)), j1 = Math.Min(n - 1, Cell(b.Y + b.HalfY + ring, y0));
            if (i0 > i1 || j0 > j1 || Placement.KeptClear(data, def, rot, new Footprint(b.Id, b.Kind, b.X, b.Y, b.RotDeg)) is not { } kept) continue;
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                    if (!tint[j * n + i]) tint[j * n + i] = kept.Holds(x0 + (i + 0.5) * KeptCellM, y0 + (j + 0.5) * KeptCellM);
        }
        var at = new List<Vector3>();
        Vector3 On(double px, double py) => new((float)px, (float)(land?.HeightAt(px, py) ?? 0) + 0.05f, (float)-py);
        const int Longest = 16;   // cells in one strip, short enough to lie on a slope
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                if (!tint[j * n + i]) continue;
                int from = i;
                while (i + 1 < n && i + 1 - from < Longest && tint[j * n + i + 1]) i++;
                double ax = x0 + from * KeptCellM, bx = x0 + (i + 1) * KeptCellM, ay = y0 + j * KeptCellM, by = ay + KeptCellM;
                Quad(at, On(ax, ay), On(bx, ay), On(bx, by), On(ax, by));
            }
        return at.ToArray();
    }

    static void Quad(List<Vector3> at, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        at.Add(a); at.Add(b); at.Add(c);
        at.Add(a); at.Add(c); at.Add(d);
    }

    /// <summary>Loose triangles as a mesh, handed over whole (a call to the engine for every corner is what made placing stutter); null for none.</summary>
    static ArrayMesh? Soup(Vector3[] at, Color[]? tints = null)
    {
        if (at.Length == 0) return null;
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = at;
        if (tints != null) arrays[(int)Mesh.ArrayType.Color] = tints;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    /// <summary>A street being dragged: every passage it would lay, and its words over the far end.</summary>
    public void ShowStreet(BuildingDef def, GameData data, IReadOnlyList<StreetPiece> pieces, bool ok, string words, double endX, double endY, float height)
    {
        Visible = true;
        if (_shown != null) _shown.Visible = false;
        _foot.Visible = _ring.Visible = _blocker.Visible = _ownPorts.Visible = _shutPorts.Visible = _onShut.Visible = _ports.Visible = _portFill.Visible = _onPort.Visible = _arrows.Visible = _hits.Visible = _soil.Visible = _kept.Visible = _perimeter.Visible = false;
        foreach (var parts in _streetOf.Values) foreach (var (node, _) in parts) node.Visible = false;
        foreach (var kind in pieces.GroupBy(p => p.Kind))
        {
            if (!_streetOf.TryGetValue(kind.Key, out var parts))
            {
                _streetOf[kind.Key] = parts = new();
                foreach (var part in BuildingLayer.ModelOf(data.Buildings[kind.Key], data).Parts)
                {
                    var node = new MultiMeshInstance3D { Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = part.Mesh }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                    _street.AddChild(node);
                    parts.Add((node, part.At));
                }
            }
            var at = kind.Select(p => new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(-(float)p.Rot)), new Vector3((float)p.X, OnLand.At(p.X, p.Y) + 0.02f, (float)-p.Y))).ToList();
            foreach (var (node, own) in parts)
            {
                if (node.Multimesh.InstanceCount < at.Count) node.Multimesh.InstanceCount = at.Count + 8;
                for (int i = 0; i < at.Count; i++) node.Multimesh.SetInstanceTransform(i, at[i] * own);
                node.Multimesh.VisibleInstanceCount = at.Count;
                node.MaterialOverride = def.Pressurised ? ok ? _okModel : _badModel : ok ? _okFlat : _badFlat;
                node.Visible = true;
            }
        }
        _street.Visible = pieces.Count > 0;
        _label.Text = $"{def.Name}\n{words}";
        _label.Modulate = ok ? new Color(0.78f, 1f, 0.78f) : new Color(1f, 0.72f, 0.66f);
        _label.Position = new Vector3((float)endX, OnLand.At(endX, endY) + height + 1.5f, (float)-endY);
    }

    /// <summary>The free hatches a room being placed fits on, all green: green means it goes here. Bigger when seen from far off; the one the
    /// room is on now is filled in. An arrow over each of the others, the same size on screen however far the camera is.</summary>
    public void Hatches(IReadOnlyList<(double X, double Y)> at, (double X, double Y)? on, double x, double y, float viewM)
    {
        int n = 0;
        float big = Mathf.Max(0.35f, viewM * 0.012f);
        foreach (var h in at.Count <= MostArrows ? at : at.OrderBy(h => (h.X - x) * (h.X - x) + (h.Y - y) * (h.Y - y)).Take(MostArrows + 1))
        {
            if (h == on || n == MostArrows) continue;
            _arrows.Multimesh.SetInstanceTransform(n++, new Transform3D(Basis.FromScale(Vector3.One * big), new Vector3((float)h.X, OnLand.At(h.X, h.Y) + 4.5f + big, (float)-h.Y)));
        }
        _arrows.Multimesh.VisibleInstanceCount = n;
        _arrows.Visible = _ports.Visible = _portFill.Visible = at.Count > 0;
        float half = SquareHalf(viewM);
        if (at.Count > 0)
        {
            var key = (at.Count, at[0], at[^1], half, OnLand.Now);
            if (key != _portsKey) { _portsKey = key; _ports.Mesh = Squares(at, half, false); _portFill.Mesh = Squares(at, half, true); }
            _ports.MaterialOverride = _portMat;
        }
        _onPort.Visible = on != null;
        if (on is { } o && _onKey != (on, half)) { _onKey = (on, half); _onPort.Mesh = Squares(new[] { o }, half, true); }
    }

    /// <summary>Half a hatch square's side, bigger from far off: in steps, so a turn of the wheel does not make the squares again every frame.</summary>
    static float SquareHalf(float viewM) => Mathf.Clamp(0.9f * Mathf.Pow(1.25f, Mathf.Round(Mathf.Log(Mathf.Max(viewM, 1) / 50f) / Mathf.Log(1.25f))), 0.9f, 2.8f);

    /// <summary>The free hatches it does not fit on, grey; the one the pointer is on is filled, and the ghost's words say why.</summary>
    public void ShutHatches(IReadOnlyList<(double X, double Y)> at, (double X, double Y)? on, float viewM)
    {
        float half = SquareHalf(viewM) * 0.8f;
        _shutPorts.Visible = at.Count > 0;
        if (at.Count > 0 && (at.Count, at[0], at[^1], half, OnLand.Now) is var key && key != _shutKey) { _shutKey = key; _shutPorts.Mesh = Squares(at, half, false); }
        _onShut.Visible = on != null;
        if (on is { } o && _onShutKey != (on, half)) { _onShutKey = (on, half); _onShut.Mesh = Squares(new[] { o }, half, true); }
    }

    /// <summary>Squares on the ground, half a side each way: their frames, or filled.</summary>
    static ArrayMesh Squares(IReadOnlyList<(double X, double Y)> at, float half, bool filled)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        foreach (var f in at)
        {
            float px = (float)f.X, pz = (float)-f.Y, h = half, t = 0.24f * half, y = OnLand.At(f.X, f.Y) + 0.1f;
            void Bar(float x0, float z0, float x1, float z1)
            {
                st.AddVertex(new Vector3(x0, y, z0)); st.AddVertex(new Vector3(x1, y, z0)); st.AddVertex(new Vector3(x1, y, z1));
                st.AddVertex(new Vector3(x0, y, z0)); st.AddVertex(new Vector3(x1, y, z1)); st.AddVertex(new Vector3(x0, y, z1));
            }
            if (filled) { Bar(px - h, pz - h, px + h, pz + h); continue; }
            Bar(px - h, pz - h, px + h, pz - h + t); Bar(px - h, pz + h - t, px + h, pz + h);
            Bar(px - h, pz - h, px - h + t, pz + h); Bar(px + h - t, pz - h, px + h, pz + h);
        }
        return st.Commit();
    }

    static readonly Color CutColour = new(1f, 0.62f, 0.15f), FillColour = new(0.25f, 0.6f, 1f);

    /// <summary>The ground a building needs, metre by metre: amber to come off, blue to go on (none within a few centimetres of level).</summary>
    static ArrayMesh? CutAndFill(TurnedBox box, double z)
    {
        double w = box.Hx + 1.5, h = box.Hy + 1.5;   // with the shoulder kept flat round it
        int nx = Math.Clamp((int)Math.Round(2 * w), 2, 60), ny = Math.Clamp((int)Math.Round(2 * h), 2, 60);
        var at = new List<Vector3>(); var tints = new List<Color>();
        for (int j = 0; j < ny; j++)
            for (int i = 0; i < nx; i++)
            {
                double x0 = -w + 2 * w * i / nx, x1 = -w + 2 * w * (i + 0.86) / nx, y0 = -h + 2 * h * j / ny, y1 = -h + 2 * h * (j + 0.86) / ny;
                var (mx, my) = box.World((x0 + x1) / 2, (y0 + y1) / 2);
                double over = OnLand.At(mx, my) - z;
                if (Math.Abs(over) < 0.06) continue;
                var tint = (over > 0 ? CutColour : FillColour) with { A = (float)Math.Min(0.85, 0.25 + 0.5 * Math.Abs(over)) };
                Vector3 On(double lx, double ly) { var (px, py) = box.World(lx, ly); return new((float)px, OnLand.At(px, py) + 0.1f, (float)-py); }
                Quad(at, On(x0, y0), On(x1, y0), On(x1, y1), On(x0, y1));
                for (int k = 0; k < 6; k++) tints.Add(tint);
            }
        return Soup(at.ToArray(), tints.ToArray());
    }

    /// <summary>A rectangle of flat bars on the ground, half extents hx (x) by hy (north), bar width t.</summary>
    static ArrayMesh Outline(float hx, float hy, float t)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        void Bar(float x0, float z0, float x1, float z1)
        {
            var a = new Vector3(x0, 0, z0); var b = new Vector3(x1, 0, z0); var c = new Vector3(x1, 0, z1); var d = new Vector3(x0, 0, z1);
            st.AddVertex(a); st.AddVertex(b); st.AddVertex(c);
            st.AddVertex(a); st.AddVertex(c); st.AddVertex(d);
        }
        Bar(-hx - t, -hy - t, hx + t, -hy);
        Bar(-hx - t, hy, hx + t, hy + t);
        Bar(-hx - t, -hy, -hx, hy);
        Bar(hx, -hy, hx + t, hy);
        return st.Commit();
    }
}

using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// The building being placed: its real model, see-through green where it fits and red where it does not, its footprint and its clearance ring
/// drawn on the ground, the blocker outlined in red, and the placement rule's words over it ("too close to Wind turbine, needs 80 m"). The
/// words and the colour come from the same check the sim runs on the order (Placement.Check through the Host); the ghost decides nothing.
/// </summary>
public sealed partial class Ghost : Node3D
{
    static readonly Color Ok = new(0.25f, 0.95f, 0.35f, 0.42f), Bad = new(1f, 0.2f, 0.12f, 0.45f);
    readonly Dictionary<string, Node3D> _models = new(StringComparer.Ordinal);
    readonly StandardMaterial3D _okMat = Mat(Ok), _badMat = Mat(Bad);
    readonly StandardMaterial3D _lineOk = Line(new Color(0.45f, 1f, 0.5f, 0.9f)), _lineBad = Line(new Color(1f, 0.35f, 0.25f, 0.95f)), _ringMat = Line(new Color(1f, 1f, 1f, 0.45f));
    readonly MeshInstance3D _foot = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    readonly MeshInstance3D _ring = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    readonly MeshInstance3D _blocker = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    readonly MeshInstance3D _ports = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    readonly StandardMaterial3D _portMat = Line(new Color(0.45f, 1f, 0.5f, 0.85f));
    readonly MeshInstance3D _turnPorts = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    readonly StandardMaterial3D _turnMat = Line(new Color(1f, 0.85f, 0.25f, 0.9f));
    readonly WorldTag _label = new() { Priority = 6 };
    Node3D? _shown;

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

    public override void _Ready()
    {
        AddChild(_foot);
        AddChild(_ring);
        AddChild(_blocker);
        AddChild(_ports);
        AddChild(_turnPorts);
        AddChild(_label);
        Visible = false;
    }

    /// <summary>The ghost of kind at sim (x, y) turned rot, coloured by the check, with its words.</summary>
    public void Show(BuildingDef def, GameData data, double x, double y, double rot, PlaceCheck check, string words, BuildingSnap? blocker, float height)
    {
        Visible = true;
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
        var mat = check.Ok ? _okMat : _badMat;
        foreach (var child in node.GetChildren())
            if (child is MeshInstance3D mi && mi.MaterialOverride != mat) mi.MaterialOverride = mat;
        node.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(-(float)rot)), new Vector3((float)x, 0.02f, (float)-y));

        var (hx, hy) = Placement.Half(def, rot);
        _foot.Mesh = Outline((float)hx, (float)hy, 0.12f);
        _foot.MaterialOverride = check.Ok ? _lineOk : _lineBad;
        _foot.Position = new Vector3((float)x, 0.06f, (float)-y);
        // the ring that matters: against the blocker, the gap it needs; else the kind's ring against anything
        double ring = check.Problem == PlaceProblem.Clearance ? check.NeedM : def.Clearance.All;
        _ring.Visible = ring > 0.05;
        if (_ring.Visible)
        {
            _ring.Mesh = Outline((float)(hx + ring), (float)(hy + ring), 0.08f);
            _ring.MaterialOverride = _ringMat;
            _ring.Position = new Vector3((float)x, 0.05f, (float)-y);
        }
        _blocker.Visible = blocker != null;
        if (blocker != null)
        {
            _blocker.Mesh = Outline((float)blocker.HalfX + 0.3f, (float)blocker.HalfY + 0.3f, 0.18f);
            _blocker.MaterialOverride = _lineBad;
            _blocker.Position = new Vector3((float)blocker.X, 0.08f, (float)-blocker.Y);
        }
        _label.Text = $"{def.Name}\n{words}";
        _label.Modulate = check.Ok ? new Color(0.78f, 1f, 0.78f) : new Color(1f, 0.72f, 0.66f);
        _label.Position = new Vector3((float)x, height + 1.5f, (float)-y);
    }

    /// <summary>The free hatches a room being placed may dock to (Placement.FreeDocks): a green square where it fits as it is turned now,
    /// a yellow one where it has to be turned first, so the player sees every place it can go before pointing there.</summary>
    public void Ports(IReadOnlyList<(double X, double Y)> fits, IReadOnlyList<(double X, double Y)> turns)
    {
        Squares(_ports, _portMat, fits);
        Squares(_turnPorts, _turnMat, turns);
    }

    static void Squares(MeshInstance3D node, Material mat, IReadOnlyList<(double X, double Y)> at)
    {
        node.Visible = at.Count > 0;
        if (at.Count == 0) return;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        foreach (var f in at)
        {
            float px = (float)f.X, pz = (float)-f.Y, h = 0.9f, t = 0.22f;
            void Bar(float x0, float z0, float x1, float z1)
            {
                st.AddVertex(new Vector3(x0, 0, z0)); st.AddVertex(new Vector3(x1, 0, z0)); st.AddVertex(new Vector3(x1, 0, z1));
                st.AddVertex(new Vector3(x0, 0, z0)); st.AddVertex(new Vector3(x1, 0, z1)); st.AddVertex(new Vector3(x0, 0, z1));
            }
            Bar(px - h, pz - h, px + h, pz - h + t); Bar(px - h, pz + h - t, px + h, pz + h);
            Bar(px - h, pz - h, px - h + t, pz + h); Bar(px + h - t, pz - h, px + h, pz + h);
        }
        node.Mesh = st.Commit();
        node.MaterialOverride = mat;
        node.Position = new Vector3(0, 0.1f, 0);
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

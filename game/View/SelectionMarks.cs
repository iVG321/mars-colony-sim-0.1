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
    readonly MultiMesh _rings = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true };
    readonly MeshInstance3D _band = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
    float[] _buf = Array.Empty<float>();
    (string Id, double X, double Y, double Hx, double Hy) _bandKey;

    public override void _Ready()
    {
        _rings.Mesh = new TorusMesh { InnerRadius = 0.42f, OuterRadius = 0.6f, Rings = 24, RingSegments = 4 };
        AddChild(new MultiMeshInstance3D { Multimesh = _rings, MaterialOverride = Flat(Colors.White, 0.95f, vertexColour: true), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        _band.MaterialOverride = Flat(Accent, 0.9f);
        AddChild(_band);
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
    public void Crew(IReadOnlyList<CrewMemberSnap> crew, IReadOnlyList<int> picked, double t, float indoorY)
    {
        int n = 0;
        foreach (int i in picked) if (i >= 0 && i < crew.Count && crew[i].Alive) n++;
        int count = Math.Max(n, 1);
        if (_buf.Length != count * 16) { _buf = new float[count * 16]; _rings.InstanceCount = count; }
        n = 0;
        foreach (int i in picked)
        {
            if (i < 0 || i >= crew.Count || !crew[i].Alive) continue;
            var p = CrewLayer.Place(crew[i], t, indoorY).Origin;
            Put(n++, p.X, (crew[i].Outside ? 0 : indoorY) + RingY, p.Z, 1f, Accent);
        }
        if (n == 0) Put(0, 0, -100, 0, 0, Accent);
        _rings.Buffer = _buf;
    }

    void Put(int k, float x, float y, float z, float scale, Color c)
    {
        int o = k * 16;
        _buf[o + 0] = scale; _buf[o + 1] = 0; _buf[o + 2] = 0; _buf[o + 3] = x;
        _buf[o + 4] = 0; _buf[o + 5] = scale; _buf[o + 6] = 0; _buf[o + 7] = y;
        _buf[o + 8] = 0; _buf[o + 9] = 0; _buf[o + 10] = scale; _buf[o + 11] = z;
        _buf[o + 12] = c.R; _buf[o + 13] = c.G; _buf[o + 14] = c.B; _buf[o + 15] = c.A;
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

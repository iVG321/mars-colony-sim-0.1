namespace MarsColony.View;

/// <summary>
/// What people pull over or in front of themselves indoors: the blanket of whoever sleeps in a bed, and the shower's curtain while somebody is behind it.
/// CrewLayer says who, each frame; two MultiMeshes hold them all (cover.gdshader shapes and lights them), so a full dormitory is two draws.
/// </summary>
public sealed partial class CoverLayer : Node3D
{
    const int Stride = 20, Grow = 32;
    sealed class Lot
    {
        public readonly MultiMesh Mesh = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true };
        public float[] Buf = Array.Empty<float>();
        public int Used;
    }
    readonly Lot _blankets = new(), _curtains = new();

    public override void _Ready()
    {
        var shader = GD.Load<Shader>("res://art/shaders/cover.gdshader");
        foreach (var (lot, mesh, blanket) in new[] { (_blankets, Models.Models.Blanket(), 1f), (_curtains, Models.Models.ShowerCurtain(), 0f) })
        {
            lot.Mesh.Mesh = mesh;
            // the shader gives them their shape: the box they can fill is said here
            lot.Mesh.CustomAabb = new Aabb(new Vector3(-5000, -500, -5000), new Vector3(10000, 1500, 10000));
            var look = new ShaderMaterial { Shader = shader };
            look.SetShaderParameter("blanket", blanket);
            var warm = Inside.Book.Lamp.SrgbToLinear();
            look.SetShaderParameter("room_warm", new Vector3(warm.R, warm.G, warm.B) * Inside.Book.Crew);
            look.SetShaderParameter("room_dark", new Vector2(Inside.Book.Daylight, Inside.Book.Nightlight));
            AddChild(new MultiMeshInstance3D { Multimesh = lot.Mesh, MaterialOverride = look, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
    }

    public void BeginFrame() => _blankets.Used = _curtains.Used = 0;

    /// <summary>at: the sleeper's feet on the mattress, +z toward the pillow. pulled: how far up it is (0 to 1). side: which way they lie (Acting.Side).
    /// room: the light there, as BuildingLayer.RoomLight has it.</summary>
    public void Blanket(Transform3D at, float pulled, float side, int who, int room)
    {
        var all = Models.ViewStyle.Blanket;
        Put(_blankets, at, all[who * 7 % all.Length], pulled, side, who * 0.618034f % 1, room);
    }

    /// <summary>at: where they stand under the shower, +z toward the room.</summary>
    public void Curtain(Transform3D at, int room) => Put(_curtains, at, Models.ViewStyle.ShowerCurtain, 1, 0, 0, room);

    static void Put(Lot lot, Transform3D at, Color c, float r, float g, float b, float a)
    {
        int o = lot.Used++ * Stride;
        if (o + Stride > lot.Buf.Length) Array.Resize(ref lot.Buf, lot.Buf.Length + Grow * Stride);
        var (x, y, z, p, f) = (at.Basis.Column0, at.Basis.Column1, at.Basis.Column2, at.Origin, lot.Buf);
        f[o] = x.X; f[o + 1] = y.X; f[o + 2] = z.X; f[o + 3] = p.X;
        f[o + 4] = x.Y; f[o + 5] = y.Y; f[o + 6] = z.Y; f[o + 7] = p.Y;
        f[o + 8] = x.Z; f[o + 9] = y.Z; f[o + 10] = z.Z; f[o + 11] = p.Z;
        f[o + 12] = c.R; f[o + 13] = c.G; f[o + 14] = c.B; f[o + 15] = c.A;
        f[o + 16] = r; f[o + 17] = g; f[o + 18] = b; f[o + 19] = a;
    }

    public void EndFrame()
    {
        foreach (var lot in new[] { _blankets, _curtains })
        {
            int room = lot.Buf.Length / Stride;
            if (lot.Mesh.InstanceCount != room) lot.Mesh.InstanceCount = room;
            if (lot.Used > 0) lot.Mesh.Buffer = lot.Buf;
            lot.Mesh.VisibleInstanceCount = lot.Used;
        }
    }
}

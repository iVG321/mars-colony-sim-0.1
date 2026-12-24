using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// The picture on a colonist's card: their own head and shoulders, in what they wear indoors, in a small room of its own with three lamps. It is taken
/// when somebody else is picked and at no other time, so it costs nothing while the card stands open.
/// </summary>
public sealed partial class Portraits : Node
{
    const int Pixels = 224;                                   // twice the card's well
    const float LensDeg = 20, FromM = 1.72f, EyesM = 1.60f, LookAtM = 1.55f;   // the camera: its lens, how far off, how high, and what it looks at on somebody of middling height

    SubViewport? _room;
    readonly MultiMesh _mm = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true };
    Camera3D _camera = null!;
    int _who = -1;

    public bool Empty => _room == null;

    /// <summary>Colonist c's picture. It is drawn in this very frame, before the window that shows it.</summary>
    public Texture2D Of(CrewMemberSnap c)
    {
        if (_room == null) Furnish();
        if (_who != c.Index)
        {
            _who = c.Index;
            var own = CrewLayer.Colours(c.Index, suit: false);
            float tall = 1 + 0.09f * ((own.A * 61.7f + 0.13f) % 1 - 0.5f);   // as crew.gdshader makes them
            float turn = (own.A * 7.3f % 1 - 0.5f) * 0.5f;                       // no two stand quite alike; the head comes back round to the camera
            _mm.SetInstanceTransform(0, new Transform3D(new Basis(Vector3.Up, turn), Vector3.Zero));
            _mm.SetInstanceColor(0, own with { A = 1 + Mathf.PosMod(-turn * 0.6f / Mathf.Tau, 1) * 0.9999f });
            _mm.SetInstanceCustomData(0, CrewLayer.InClip(Motions.Book.Portrait, 0, own.A));
            _camera.LookAtFromPosition(new Vector3(0, EyesM * tall, FromM), new Vector3(0, LookAtM * tall, 0));
            _room!.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        }
        return _room!.GetTexture();
    }

    void Furnish()
    {
        var win = GetTree().Root;
        _room = new SubViewport { Size = new Vector2I(Pixels, Pixels), OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled, HandleInputLocally = false, GuiDisableInput = true, Msaa3D = Viewport.Msaa.Msaa4X, UseDebanding = win.UseDebanding };
        _camera = new Camera3D
        {
            Fov = LensDeg, Near = 0.1f, Far = 20,
            Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Models.ViewStyle.PortraitWall, AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = Models.ViewStyle.PortraitFill, AmbientLightEnergy = 0.55f, TonemapMode = Godot.Environment.ToneMapper.Filmic },
        };
        _room.AddChild(_camera);
        void Light(float pitch, float yaw, Color c, float bright) => _room.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(pitch, yaw, 0), LightColor = c, LightEnergy = bright, ShadowEnabled = false });
        Light(-28, 38, Models.ViewStyle.PortraitKey, 1.2f);
        Light(-10, -70, Models.ViewStyle.PortraitFill, 0.45f);
        Light(-25, 200, Models.ViewStyle.PortraitRim, 1.2f);
        _mm.Mesh = Models.Models.CrewFigure(false, detail: true);
        _mm.InstanceCount = 1;
        var look = CrewLayer.Figure(suit: false, detail: true);
        look.SetShaderParameter("studio", 1f);
        _room.AddChild(new MultiMeshInstance3D { Multimesh = _mm, MaterialOverride = look, CustomAabb = new Aabb(new Vector3(-1, 0, -1), new Vector3(2, 2, 2)) });
        AddChild(_room);
    }
}

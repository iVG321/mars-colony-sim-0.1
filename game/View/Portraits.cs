using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// The colonists' pictures, on their card and on the Crew tab: their own head and shoulders, in what they wear indoors, in a small room of its own with three
/// lamps. Each is taken once, when somebody first needs it, and kept while it is among the last few dozen looked at: it costs nothing while it only hangs there.
/// </summary>
public sealed partial class Portraits : Node
{
    const int Pixels = 224;                                   // twice the card's well
    const int SmallPixels = 128, SmallMost = 72;              // a plate's picture, and how many are kept
    const float ApartM = 6;                                   // everybody stands this far from the next in the one room
    const float LensDeg = 20, FromM = 1.72f, EyesM = 1.60f, LookAtM = 1.55f;   // the camera: its lens, how far off, how high, and what it looks at on somebody of middling height

    /// <summary>One place in the room: a camera of its own on whoever stands there.</summary>
    sealed class Spot
    {
        public SubViewport View = null!;
        public Camera3D Camera = null!;
        public readonly MultiMesh Mm = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true };
        public int Who = -1, At;
        public ulong Used;
    }

    Spot? _card;
    World3D _world = null!;
    readonly List<Spot> _small = new();
    readonly Dictionary<int, Spot> _of = new();
    ulong _count;

    public bool Empty => _card == null;

    /// <summary>Everybody's picture on one sheet, for the Crew tab's drawers.</summary>
    public FaceSheet Sheet { get; private set; } = null!;
    public override void _Ready() => AddChild(Sheet = new FaceSheet(this));
    /// <summary>A place in the room for the sheet to photograph people one after another, and somebody put there.</summary>
    internal (int At, SubViewport View) Seat(int pixels) { _card ??= Furnish(); _seats.Add(Stand(SmallMost + 1 + _seats.Count, pixels)); return (_seats.Count - 1, _seats[^1].View); }
    internal void Sit(int seat, CrewMemberSnap c) => Take(_seats[seat], c);
    readonly List<Spot> _seats = new();

    /// <summary>Colonist c's picture. It is drawn in this very frame, before the window that shows it.</summary>
    public Texture2D Of(CrewMemberSnap c)
    {
        _card ??= Furnish();
        if (_card.Who != c.Index) Take(_card, c);
        return _card.View.GetTexture();
    }

    /// <summary>The same, small, for a plate or a lamp of the Crew tab.</summary>
    public Texture2D Small(CrewMemberSnap c)
    {
        _card ??= Furnish();
        if (!_of.TryGetValue(c.Index, out var spot))
        {
            if (_small.Count < SmallMost) _small.Add(spot = Stand(_small.Count + 1, SmallPixels));
            else { spot = _small.MinBy(x => x.Used)!; _of.Remove(spot.Who); }
            _of[c.Index] = spot;
            Take(spot, c);
        }
        spot.Used = ++_count;
        return spot.View.GetTexture();
    }

    void Take(Spot p, CrewMemberSnap c)
    {
        p.Who = c.Index;
        float x = p.At * ApartM;
        var own = CrewLayer.Colours(c.Index, suit: false);
        float tall = 1 + 0.09f * ((own.A * 61.7f + 0.13f) % 1 - 0.5f);   // as crew.gdshader makes them
        float turn = (own.A * 7.3f % 1 - 0.5f) * 0.5f;                       // no two stand quite alike; the head comes back round to the camera
        p.Mm.SetInstanceTransform(0, new Transform3D(new Basis(Vector3.Up, turn), new Vector3(x, 0, 0)));
        p.Mm.SetInstanceColor(0, own with { A = 1 + Mathf.PosMod(-turn * 0.6f / Mathf.Tau, 1) * 0.9999f });
        p.Mm.SetInstanceCustomData(0, CrewLayer.InClip(Motions.Book.Portrait, 0, own.A));
        p.Camera.LookAtFromPosition(new Vector3(x, EyesM * tall, FromM), new Vector3(x, LookAtM * tall, 0));
        p.View.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }

    Godot.Environment _air = null!;
    ShaderMaterial _look = null!;
    Mesh _figure = null!;

    Spot Stand(int at, int pixels)
    {
        var p = new Spot { At = at };
        p.View = new SubViewport { Size = new Vector2I(pixels, pixels), World3D = _world, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled, HandleInputLocally = false, GuiDisableInput = true, Msaa3D = Viewport.Msaa.Msaa4X, UseDebanding = GetTree().Root.UseDebanding };
        p.Camera = new Camera3D { Fov = LensDeg, Near = 0.1f, Far = 4, Environment = _air };
        p.View.AddChild(p.Camera);
        p.Mm.Mesh = _figure;
        p.Mm.InstanceCount = 1;
        p.View.AddChild(new MultiMeshInstance3D { Multimesh = p.Mm, MaterialOverride = _look, CustomAabb = new Aabb(new Vector3(at * ApartM - 1, 0, -1), new Vector3(2, 2, 2)) });
        AddChild(p.View);
        return p;
    }

    /// <summary>The room, its lamps and the first place in it, the card's.</summary>
    Spot Furnish()
    {
        _world = new World3D();
        _air = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Models.ViewStyle.PortraitWall, AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = Models.ViewStyle.PortraitFill, AmbientLightEnergy = 0.55f, TonemapMode = Godot.Environment.ToneMapper.Filmic };
        _figure = Models.Models.CrewFigure(false, detail: true);
        _look = CrewLayer.Figure(suit: false, detail: true);
        _look.SetShaderParameter("studio", 1f);
        var first = Stand(0, Pixels);
        void Light(float pitch, float yaw, Color c, float bright) => first.View.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(pitch, yaw, 0), LightColor = c, LightEnergy = bright, ShadowEnabled = false });
        Light(-28, 38, Models.ViewStyle.PortraitKey, 1.2f);
        Light(-10, -70, Models.ViewStyle.PortraitFill, 0.45f);
        Light(-25, 200, Models.ViewStyle.PortraitRim, 1.2f);
        return first;
    }
}

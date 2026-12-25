using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// Everybody's face on one picture, each cell as many pixels as a face is shown at: a thousand faces are then one texture and no nodes. Each is taken once, a few a frame,
/// at three times the size and brought down here, so a small one is as smooth as a big one. It is made in the background from the first moment on and only again
/// when the faces are shown at another size.
/// </summary>
public sealed partial class FaceSheet : Node
{
    const int Fine = 3, AtOnce = 14, Behind = 4, Edge = 1;     // times finer than shown; how many are taken together, and how many while nobody looks; an empty line round each
    readonly Portraits _room;
    readonly List<(int At, SubViewport View)> _seats = new();
    readonly List<(int Seat, int Who)> _sitting = new();
    readonly Queue<int> _waiting = new();
    readonly Painter _painter = new();
    SubViewport? _sheet;
    bool[] _have = Array.Empty<bool>();
    int _px, _across, _room4;
    IReadOnlyList<CrewMemberSnap> _all = Array.Empty<CrewMemberSnap>();
    bool _taken;

    public FaceSheet(Portraits room) => _room = room;

    /// <summary>Somebody new is on the sheet.</summary>
    public event Action? Changed;
    /// <summary>Somebody looks at it now: it is worth hurrying.</summary>
    public bool Hurry { get; set; }
    public Texture2D? Texture => _sheet?.GetTexture();
    public bool Has(int who) => who < _have.Length && _have[who];
    public Rect2 Cell(int who) => new(who % _across * (_px + Edge) + Edge, who / _across * (_px + Edge) + Edge, _px, _px);

    /// <summary>These people, each cell px real pixels wide.</summary>
    public void Want(int px, IReadOnlyList<CrewMemberSnap> all)
    {
        _all = all;
        if (px != _px || all.Count > _room4)
        {
            (_px, _room4) = (px, (all.Count / 128 + 1) * 128);
            _across = Mathf.CeilToInt(Mathf.Sqrt(_room4));
            _have = new bool[_room4];
            _asked = new bool[_room4];
            _waiting.Clear(); _sitting.Clear(); _taken = false;
            _sheet?.QueueFree();
            foreach (var (_, v) in _seats) v.Size = new Vector2I(px, px) * Fine;
            _painter.GetParent()?.RemoveChild(_painter);
            int side = _across * (_px + Edge) + Edge;
            _sheet = new SubViewport { Size = new Vector2I(side, side), Disable3D = true, TransparentBg = true, RenderTargetClearMode = SubViewport.ClearMode.Once, RenderTargetUpdateMode = SubViewport.UpdateMode.Once, HandleInputLocally = false, GuiDisableInput = true };
            _painter.Size = _sheet.Size;
            _sheet.AddChild(_painter);
            AddChild(_sheet);
        }
        for (int i = 0; i < all.Count; i++) if (all[i].Alive && !_asked[i]) { _asked[i] = true; _waiting.Enqueue(i); }
        if (_waiting.Count > 0) SetProcess(true);
    }
    bool[] _asked = Array.Empty<bool>();

    public override void _Ready() => SetProcess(false);

    public override void _Process(double delta)
    {
        if (_sheet == null) return;
        if (_taken)
        {
            // taken in the last frame: now onto the sheet
            _taken = false;
            _painter.Put(_sitting.Select(x => ((Texture2D)_seats[x.Seat].View.GetTexture(), Cell(x.Who))).ToList());
            _sheet.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
            foreach (var (_, who) in _sitting) _have[who] = true;
            _sitting.Clear();
            Changed?.Invoke();
            return;
        }
        if (_waiting.Count == 0) { SetProcess(false); return; }
        int most = Hurry ? AtOnce : Behind;
        for (int k = 0; k < most && _waiting.Count > 0; k++)
        {
            if (k >= _seats.Count) _seats.Add(_room.Seat(_px * Fine));
            int who = _waiting.Dequeue();
            _room.Sit(_seats[k].At, _all[who]);
            _sitting.Add((k, who));
        }
        _taken = true;
    }

    /// <summary>Lays the new faces on the sheet; what lies there already stays, the sheet is never wiped.</summary>
    sealed partial class Painter : Control
    {
        List<(Texture2D Face, Rect2 At)> _new = new();
        public Painter()
        {
            Material = new ShaderMaterial { Shader = new Shader { Code = """
                shader_type canvas_item;
                render_mode blend_disabled, unshaded;
                void fragment() {
                    vec3 sum = vec3(0.0);
                    for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) sum += texture(TEXTURE, UV + vec2(float(x), float(y)) * TEXTURE_PIXEL_SIZE).rgb;
                    COLOR = vec4(sum / 9.0, 1.0);
                }
                """ } };
            TextureFilter = TextureFilterEnum.Nearest;
        }
        public void Put(List<(Texture2D, Rect2)> faces) { _new = faces; QueueRedraw(); }
        public override void _Draw() { foreach (var (face, at) in _new) DrawTextureRect(face, at, false); }
    }
}

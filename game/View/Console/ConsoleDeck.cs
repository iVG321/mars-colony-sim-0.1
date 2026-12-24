using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>One thing to press on the console: its id, its words, its key letter, its hover, whether it works now and whether it is lit.</summary>
public sealed record DeckKey(string Id, string Label, string Letter, string Tip, bool Enabled = true, bool Lit = false);

/// <summary>
/// The bottom console (the old game's HUD console, carried over): one solid machine across the bottom, a worn metal frame with rivets, grills,
/// hazard trim and corner caps. Left shoulder: the minimap and its overlay buttons. Centre: the selection card, or with nothing selected
/// the tabs (Colony, Goals, Build...). HALE-9 speaks on his own card (HaleCard.cs). Right shoulder: the hotkey grid. Nothing here grows a row per colonist or building:
/// the frame redraws on a resize, the words at the HUD's refresh rate.
/// </summary>
public sealed partial class ConsoleDeck : Control
{
    public event Action<string>? KeyPressed;     // a keycap's id (the grid, the card's buttons, the minimap's buttons)
    public event Action<string>? TabPressed;     // colony, goals, build...
    public event Action<string>? NeedPressed;    // a row's building id
    public event Action<Vector2>? MapPressed;    // the minimap: a world x, y (north) to look at

    public const int Keys = 9;

    public MiniMap Map { get; } = new();
    readonly Shoulder _leftShoulder = new(left: true), _rightShoulder = new(left: false);
    readonly List<KeyCap> _mapKeys = new();
    readonly List<KeyCap> _keys = new();
    readonly DeckBody _body = new();
    readonly Label _caption = new() { MouseFilter = MouseFilterEnum.Ignore, HorizontalAlignment = HorizontalAlignment.Right };
    Vector2 _laidFor;

    public float DeckH { get; private set; } = 182;
    /// <summary>The deck grew or shrank (a card asked for more room): whatever sits above it moves with it.</summary>
    public event Action? HeightChanged;
    public float Rise { get; private set; } = 14;
    public float TotalH => DeckH + Rise;
    float _leftW, _rightW;

    public DeckBody Body => _body;

    public ConsoleDeck()
    {
        MouseFilter = MouseFilterEnum.Stop;
        TextureRepeat = TextureRepeatEnum.Enabled;
        Theme = MetalPaint.ConsoleTheme(13);
    }

    public override void _Ready()
    {
        AddChild(_leftShoulder);
        AddChild(_rightShoulder);
        _leftShoulder.AddChild(Map);
        Map.Pressed += xy => MapPressed?.Invoke(xy);
        foreach (var (id, label, tip) in new[] { ("power", "Power", "Power overlay (P): what each building makes or draws"), ("air", "Air", "Air overlay (O): each room's O₂ and CO₂"), ("fit", "Fit", "Frame the whole colony") })
        {
            var k = new KeyCap { Compact = true };
            k.Show(new DeckKey(id, label, "", tip));
            k.Pressed += () => KeyPressed?.Invoke(k.Id);
            _mapKeys.Add(k);
            _leftShoulder.AddChild(k);
        }
        AddChild(_body);
        _body.TabPressed += t => TabPressed?.Invoke(t);
        _body.NeedPressed += id => NeedPressed?.Invoke(id);
        _body.KeyPressed += id => KeyPressed?.Invoke(id);
        _body.WantChanged += () => { _laidFor = default; Relayout(); HeightChanged?.Invoke(); };
        for (int i = 0; i < Keys; i++)
        {
            var k = new KeyCap();
            k.Pressed += () => { if (k.Id.Length > 0) KeyPressed?.Invoke(k.Id); };
            _keys.Add(k);
            _rightShoulder.AddChild(k);
        }
        _caption.AddThemeFontOverride("font", MetalPaint.Caps);
        _caption.AddThemeFontSizeOverride("font_size", 10);
        _caption.AddThemeColorOverride("font_color", MetalPaint.InkFaint);
        _rightShoulder.AddChild(_caption);
        GetViewport().SizeChanged += Relayout;
        Relayout();
    }

    /// <summary>The deck's height for a window: under a sixth of it, 132 px at 720 and 154 at 900. The rest is Mars.</summary>
    public static float HeightFor(Vector2 view) => Mathf.Clamp(Mathf.Round(view.Y * 0.17f) + 1, 132, 186);

    const float BodyY = 11;   // under the hazard trim

    void Relayout()
    {
        var view = GetViewportRect().Size;
        if (view == _laidFor) return;
        _laidFor = view;
        Rise = view.Y < 800 ? 10 : 14;
        bool small = view.X < 1500;
        // the shoulders keep the deck's own height; the centre plate rises to show all of a card or a tab (to 42% of the window, 45% of a small one)
        float baseH = HeightFor(view), chrome = BodyY + 7, most = Mathf.Round(view.Y * (small ? 0.45f : 0.42f));
        _body.MaxH = most - chrome;
        DeckH = Mathf.Max(baseH, Mathf.Min(most, _body.WantH + chrome));
        float shoulderH = baseH + Rise;
        float keyH = Mathf.Floor((shoulderH - 26 - 2 * 4) / 3f);
        float keyW = Mathf.Floor(keyH * (small ? 1.22f : 1.3f));
        _rightW = 3 * keyW + 2 * 4 + 26;
        _leftW = Mathf.Round(shoulderH * (small ? 1.2f : 1.32f));
        AnchorLeft = 0; AnchorRight = 1; AnchorTop = 1; AnchorBottom = 1;
        OffsetLeft = 0; OffsetRight = 0; OffsetTop = -DeckH; OffsetBottom = 0;
        _leftShoulder.Position = new Vector2(0, DeckH - baseH - Rise);
        _leftShoulder.Size = new Vector2(_leftW, shoulderH);
        _rightShoulder.Position = new Vector2(view.X - _rightW, DeckH - baseH - Rise);
        _rightShoulder.Size = new Vector2(_rightW, shoulderH);
        float btnH = small ? 22 : 25;
        Map.Position = new Vector2(14, 12);
        Map.Size = new Vector2(_leftW - 28, shoulderH - 12 - btnH - 16);
        float bx = 14, bw = Mathf.Floor((_leftW - 28 - 2 * 4) / 3f), by = shoulderH - btnH - 9;
        foreach (var k in _mapKeys) { k.Position = new Vector2(bx, by); k.Size = new Vector2(bw, btnH); bx += bw + 4; }
        for (int i = 0; i < _keys.Count; i++)
        {
            int row = i / 3, col = i % 3;
            _keys[i].Position = new Vector2(13 + col * (keyW + 4), 10 + row * (keyH + 4));
            _keys[i].Size = new Vector2(keyW, keyH);
        }
        _caption.Position = new Vector2(8, shoulderH - 14);
        _caption.Size = new Vector2(_rightW - 30, 12);
        float cx = _leftW + 6, cw = view.X - _leftW - _rightW - 12;
        _body.Position = new Vector2(cx + 10, BodyY);
        _body.Size = new Vector2(cw - 20, DeckH - chrome);
        _body.Small = small;
        _body.Arrange();
        QueueRedraw();
        _leftShoulder.QueueRedraw();
        _rightShoulder.QueueRedraw();
    }

    public override void _Draw()
    {
        var view = GetViewportRect().Size;
        float cx = _leftW - 10, cw = view.X - _leftW - _rightW + 20;
        var plate = new Rect2(cx, 0, cw, DeckH);
        MetalPaint.Plate(this, MetalPaint.Chamfer(plate, 0), MetalPaint.Steel, 2f);
        MetalPaint.Hazard(this, new Rect2(cx + 14, 2, cw - 28, 6), 9f, 0.75f);
        var bay = new Rect2(_body.Position.X - 5, _body.Position.Y - 2, _body.Size.X + 10, DeckH - _body.Position.Y - 3);
        MetalPaint.Inset(this, bay, new Color(0.07f, 0.085f, 0.10f, 0.98f), MetalPaint.GlassEdge with { A = 0.35f }, 5f);
        for (float x = cx + 30; x < cx + cw - 20; x += 120) MetalPaint.Rivet(this, new Vector2(x, DeckH - 3), 1.8f);
    }

    public void ShowKeys(IReadOnlyList<DeckKey?> keys, string caption)
    {
        for (int i = 0; i < _keys.Count; i++) _keys[i].Show(i < keys.Count ? keys[i] : null);
        if (_caption.Text != caption) _caption.Text = caption;
    }

    public void ShowOverlay(string? on)
    {
        foreach (var k in _mapKeys) k.Lit = k.Id == on;
    }

    /// <summary>The screen area the deck covers, for keeping world clicks and the camera's frame out from under it.</summary>
    public float TopEdgeY => GetViewportRect().Size.Y - TotalH;

    /// <summary>A raised shoulder: a thick plate with a chamfered inner top corner, a corner cap and rivets, and a grill along its inner edge.</summary>
    sealed partial class Shoulder : Control
    {
        readonly bool _left;
        public Shoulder(bool left) { _left = left; }

        public override void _Ready()
        {
            MouseFilter = MouseFilterEnum.Stop;
            TextureRepeat = TextureRepeatEnum.Enabled;
        }

        public override void _Draw()
        {
            var r = new Rect2(Vector2.Zero, Size);
            float cut = 16;
            bool left = _left;
            var pts = MetalPaint.Chamfer(r, cut, tl: !left, tr: left, br: false, bl: false);
            MetalPaint.Plate(this, pts, MetalPaint.Steel.Darkened(0.05f), 3f);
            var capA = left ? new Vector2(r.End.X - cut - 22, 0) : new Vector2(cut + 22, 0);
            var cap = left
                ? new[] { new Vector2(r.End.X - cut - 26, 0), new Vector2(r.End.X - cut, 0), new Vector2(r.End.X, cut), new Vector2(r.End.X, cut + 26) }
                : new[] { new Vector2(cut + 26, 0), new Vector2(cut, 0), new Vector2(0, cut), new Vector2(0, cut + 26) };
            DrawColoredPolygon(cap, MetalPaint.SteelDark with { A = 0.75f });
            MetalPaint.Hazard(this, new Rect2(left ? 14 : 14 + cut, 3, Size.X - 28 - cut, 4), 7f, 0.6f);
            MetalPaint.Rivet(this, new Vector2(6, Size.Y - 6), 2.4f);
            MetalPaint.Rivet(this, new Vector2(Size.X - 6, Size.Y - 6), 2.4f);
            MetalPaint.Rivet(this, left ? new Vector2(6, 10) : new Vector2(Size.X - 6, 10), 2.4f);
            MetalPaint.Rivet(this, capA + new Vector2(left ? 10 : -10, 9), 2.2f);
            float gx = left ? Size.X - 9 : 3;
            MetalPaint.Grill(this, new Rect2(gx, cut + 30, 6, Size.Y - cut - 46), false, 2f, 3f);
        }
    }
}

/// <summary>One chunky keycap: its key letter in the corner and its words in the middle; lit teal when on. Compact: a slim key for the strip.</summary>
public sealed partial class KeyCap : Button
{
    public string Id { get; private set; } = "";
    public bool Compact { get; set; }
    string _label = "", _letter = "";
    bool _lit;

    public bool Lit
    {
        get => _lit;
        set { if (_lit == value) return; _lit = value; QueueRedraw(); }
    }

    public KeyCap()
    {
        FocusMode = FocusModeEnum.None;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        foreach (var s in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" }) AddThemeStyleboxOverride(s, new StyleBoxEmpty());
        ClipText = true;
    }

    public void Show(DeckKey? k)
    {
        string id = k?.Id ?? "", label = k?.Label ?? "", letter = k?.Letter ?? "", tip = k?.Tip ?? "";
        bool disabled = k == null || !k.Enabled, lit = k?.Lit ?? false;
        if (id == Id && label == _label && letter == _letter && tip == TooltipText && disabled == Disabled && lit == _lit) return;
        Id = id; _label = label; _letter = letter; _lit = lit;
        Disabled = disabled;
        TooltipText = tip;
        QueueRedraw();
    }

    public override void _Notification(int what)
    {
        if (what is (int)NotificationMouseEnter or (int)NotificationMouseExit) QueueRedraw();
    }

    public override void _Draw()
    {
        var r = new Rect2(Vector2.Zero, Size);
        bool down = IsPressed() || _lit, hover = IsHovered() && !Disabled;
        bool empty = Id.Length == 0;
        DrawRect(r, new Color(0.03f, 0.03f, 0.04f, 0.9f));
        var top = new Rect2(r.Position + new Vector2(2, down ? 3 : 1), r.Size - new Vector2(4, down ? 4 : 5));
        var face = empty ? new Color(0.13f, 0.14f, 0.15f) : Disabled ? new Color(0.16f, 0.17f, 0.18f) : hover ? new Color(0.27f, 0.29f, 0.31f) : new Color(0.21f, 0.23f, 0.25f);
        if (_lit) face = new Color(0.10f, 0.24f, 0.26f);
        MetalPaint.Plate(this, MetalPaint.Chamfer(top, Compact ? 3 : 4), face, 2f, 0.6f);
        if (!down) DrawLine(new Vector2(top.Position.X + 3, top.End.Y + 1.5f), new Vector2(top.End.X - 3, top.End.Y + 1.5f), new Color(0, 0, 0, 0.6f), 2f);
        if (empty) return;
        var ink = Disabled ? MetalPaint.InkFaint : _lit ? MetalPaint.Teal : MetalPaint.Ink;
        int letterSize = Compact ? 9 : 11;
        if (_letter.Length > 0)
            MetalPaint.Text(this, MetalPaint.Bold, new Vector2(top.End.X - (Compact ? 4 : 6) - MetalPaint.Width(MetalPaint.Bold, _letter, letterSize), top.Position.Y + (Compact ? 9 : 13)),
                _letter, letterSize, _lit ? MetalPaint.Teal : MetalPaint.Amber with { A = Disabled ? 0.4f : 0.9f });
        int size = Compact ? 13 : Size.Y < 46 ? 12 : 13;
        string label = _label;
        // a small window: a size or two smaller before the word is cut ("Camera", not "Ca…")
        while (size > 9 && MetalPaint.Width(MetalPaint.Face, label, size) > top.Size.X - 8) size--;
        while (label.Length > 3 && MetalPaint.Width(MetalPaint.Face, label, size) > top.Size.X - 8) label = label[..^2] + "…";
        float w = MetalPaint.Width(MetalPaint.Face, label, size);
        float baseline = Compact ? top.Position.Y + top.Size.Y / 2 + size * 0.36f + (_letter.Length > 0 ? 2 : 0) : top.End.Y - 8;
        float lx = top.Position.X + (top.Size.X - w) / 2;
        if (Compact && _letter.Length > 0) lx -= 3;
        MetalPaint.Text(this, MetalPaint.Face, new Vector2(lx, baseline), label, size, ink);
    }
}


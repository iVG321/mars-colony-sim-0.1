using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>One thing to press on the console: its id, its words, its key letter, its hover, whether it works now and whether it is lit.</summary>
public sealed record DeckKey(string Id, string Label, string Letter, string Tip, bool Enabled = true, bool Lit = false);

/// <summary>
/// The bottom console (the old game's HUD console, carried over): one solid machine across the bottom, a worn metal frame with rivets, grills,
/// hazard trim and corner caps. Left shoulder: the minimap and its overlay buttons. Centre: HALE-9's one line over the selection card, or with
/// nothing selected the tabs Colony / Needs you / Goals. Right shoulder: the hotkey grid. Nothing here grows a row per colonist or building:
/// the frame redraws on a resize, the words at the HUD's refresh rate.
/// </summary>
public sealed partial class ConsoleDeck : Control
{
    public event Action<string>? KeyPressed;     // a keycap's id (the grid, the card's buttons, the minimap's buttons)
    public event Action<string>? TabPressed;     // colony, needs, goals
    public event Action<string>? NeedPressed;    // a need row's building id
    public event Action<Vector2>? MapPressed;    // the minimap: a world x, y (north) to look at

    public const int Keys = 9;

    public MiniMap Map { get; } = new();
    readonly Shoulder _leftShoulder = new(left: true), _rightShoulder = new(left: false);
    readonly List<KeyCap> _mapKeys = new();
    readonly List<KeyCap> _keys = new();
    readonly HaleLine _hale = new();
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
    public HaleLine Hale => _hale;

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
        AddChild(_hale);
        _hale.TabPressed += t => { if (t.StartsWith("press:", StringComparison.Ordinal)) NeedPressed?.Invoke(t); else TabPressed?.Invoke(t); };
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

    /// <summary>The deck's height for a window: a fifth of it, 148 px at 720 and 182 at 900.</summary>
    public static float HeightFor(Vector2 view) => Mathf.Clamp(Mathf.Round(view.Y * 0.2f) + 2, 148, 210);

    void Relayout()
    {
        var view = GetViewportRect().Size;
        if (view == _laidFor) return;
        _laidFor = view;
        Rise = view.Y < 800 ? 10 : 14;
        bool small = view.X < 1500;
        float haleH = small ? 32 : 36;   // two lines: HALE-9's sentence is never cut in the middle of its point
        // the shoulders keep the deck's own height; the centre plate rises to show all of a card or a tab (to 42% of the window, 45% of a small one)
        float baseH = HeightFor(view), chrome = 14 + haleH + 6 + 9, most = Mathf.Round(view.Y * (small ? 0.45f : 0.42f));
        _body.MaxH = most - chrome;
        DeckH = Mathf.Max(baseH + 9, Mathf.Min(most, _body.WantH + chrome));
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
        _hale.Position = new Vector2(cx + 10, 14);
        _hale.Size = new Vector2(cw - 20, haleH);
        _body.Position = new Vector2(cx + 10, 14 + haleH + 6);
        _body.Size = new Vector2(cw - 20, DeckH - 14 - haleH - 6 - 9);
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
        var bay = new Rect2(_hale.Position.X - 5, _hale.Position.Y - 3, _hale.Size.X + 10, DeckH - _hale.Position.Y - 4);
        MetalPaint.Inset(this, bay, new Color(0.07f, 0.085f, 0.10f, 0.98f), MetalPaint.GlassEdge with { A = 0.35f }, 5f);
        DrawLine(new Vector2(bay.Position.X + 6, _body.Position.Y - 3), new Vector2(bay.End.X - 6, _body.Position.Y - 3), new Color(1, 1, 1, 0.07f), 1f);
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

/// <summary>
/// HALE-9's one line on top of the centre: the lander AI's name, a dot in the tone of what it says, the line (from Advice: the most urgent
/// need, or the forecast's all-clear), and two chips: what needs you and the goals.
/// </summary>
public sealed partial class HaleLine : Control
{
    public event Action<string>? TabPressed;

    readonly Label _name = new() { Text = "HALE-9", VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
    readonly Control _line = new() { MouseFilter = MouseFilterEnum.Stop };   // the sentence, on one line or two, whole in its hover
    string _says = "", _short = "";
    Color _sayInk = MetalPaint.Ink;
    readonly Button _needs = new() { FocusMode = FocusModeEnum.None };
    readonly Button _goals = new() { FocusMode = FocusModeEnum.None };
    readonly Button _act = new() { FocusMode = FocusModeEnum.None, Visible = false };   // the hint's button: its verb, pressed as a key
    readonly Button _lab = new() { FocusMode = FocusModeEnum.None, Visible = false };   // the lab's line: its job and time left; opens the tech map
    string? _actPress;
    Color _dot = MetalPaint.Green;

    public HaleLine() { MouseFilter = MouseFilterEnum.Pass; }

    public override void _Ready()
    {
        _name.AddThemeFontOverride("font", MetalPaint.Bold);
        _name.AddThemeFontSizeOverride("font_size", 15);
        _name.AddThemeColorOverride("font_color", MetalPaint.Teal);
        AddChild(_name);
        _line.Draw += DrawLineText;
        AddChild(_line);
        _needs.Pressed += () => TabPressed?.Invoke("needs");
        _needs.TooltipText = "What needs you, most urgent first (N)";
        AddChild(_needs);
        _act.Pressed += () => { if (_actPress != null) TabPressed?.Invoke("press:" + _actPress); };
        _act.AddThemeColorOverride("font_color", MetalPaint.Teal);
        _act.AddThemeFontSizeOverride("font_size", 13);
        AddChild(_act);
        _lab.Pressed += () => TabPressed?.Invoke("press:tech");
        _lab.TooltipText = "The science lab's job and its time left: click for the tech map (K)";
        _lab.AddThemeFontSizeOverride("font_size", 13);
        _lab.AddThemeColorOverride("font_color", MetalPaint.Amber);
        AddChild(_lab);
        _goals.Pressed += () => TabPressed?.Invoke("goals");
        _goals.TooltipText = "Earth's goals (G)";
        AddChild(_goals);
        Resized += Arrange;
    }

    public void Show(string line, Tone tone, int needs, Tone needsTone, string goals, string? verb = null, string? press = null, string? lab = null)
    {
        bool labMoved = _lab.Visible != (lab != null) || (lab != null && _lab.Text != lab);
        if (labMoved) { _lab.Visible = lab != null; _lab.Text = lab ?? ""; }
        string actText = verb != null ? "▸ " + verb : "";
        bool actMoved = _act.Text != actText || _act.Visible != (verb != null);
        _actPress = press;
        _act.Visible = verb != null && press != null;
        _act.Text = actText;
        _act.TooltipText = verb ?? "";
        var ink = tone <= Tone.Good ? MetalPaint.InkDim : MetalPaint.Ink;
        if (_says != line || ink != _sayInk) { _says = line; _sayInk = ink; _line.TooltipText = MetalPaint.Tip(line); _short = Brief(line); _line.QueueRedraw(); }
        var dot = MetalPaint.ToneInk(tone, MetalPaint.Green);
        if (dot != _dot) { _dot = dot; QueueRedraw(); }
        string n = needs == 0 ? "Nothing needs you" : needsTone < Tone.Warning ? $"{needs} to look at" : needs == 1 ? "1 needs you" : $"{needs} need you";
        bool moved = _needs.Text != n || _goals.Text != goals || actMoved || labMoved;
        _needs.Text = n;
        _needs.AddThemeColorOverride("font_color", needs == 0 ? MetalPaint.InkDim : MetalPaint.ToneInk(needsTone, MetalPaint.InkDim));
        _goals.Text = goals;
        if (moved) Arrange();
    }

    void Arrange()
    {
        float h = Size.Y, x = 0;
        float nameW = MetalPaint.Width(MetalPaint.Bold, "HALE-9", 15) + 8;
        _name.Position = new Vector2(x, 0);
        _name.Size = new Vector2(nameW, h);
        x += nameW + 16;
        float right = Size.X;
        foreach (var b in new[] { _goals, _lab, _needs, _act })
        {
            if (!b.Visible) continue;
            float w = MetalPaint.Width(MetalPaint.Face, b.Text, 13) + 18;
            right -= w;
            b.Position = new Vector2(right, (h - 24) / 2);
            b.Size = new Vector2(w, 24);
            right -= 6;
        }
        _line.Position = new Vector2(x, 0);
        _line.Size = new Vector2(Mathf.Max(0, right - x - 8), h);
        _line.QueueRedraw();
        QueueRedraw();
    }

    /// <summary>What the bar says of a long message: its sentences up to the first aside. The whole of it is in the hover and in Needs you.</summary>
    static string Brief(string line)
    {
        int cut = line.IndexOf("; ", StringComparison.Ordinal);
        return cut > 0 ? line[..cut] + "." : line;
    }

    void DrawLineText()
    {
        float w = _line.Size.X, h = _line.Size.Y;
        int one = MetalPaint.FitSize(MetalPaint.Face, _short, 15, 14, w);
        if (MetalPaint.Width(MetalPaint.Face, _short, one) <= w) { MetalPaint.Text(_line, MetalPaint.Face, new Vector2(0, h / 2 + one * 0.36f), _short, one, _sayInk); return; }
        var lines = MetalPaint.Wrap(MetalPaint.Face, _short, 13, w, 2);
        float y = lines.Count == 1 ? h / 2 + 5 : h / 2 - 3;
        foreach (var l in lines) { MetalPaint.Text(_line, MetalPaint.Face, new Vector2(0, y), l, 13, _sayInk); y += 15; }
    }

    public override void _Draw()
    {
        float nameW = MetalPaint.Width(MetalPaint.Bold, "HALE-9", 15) + 8;
        var c = new Vector2(nameW + 7, Size.Y / 2);
        DrawCircle(c, 5.5f, _dot with { A = 0.25f });
        DrawCircle(c, 3.5f, _dot);
    }
}

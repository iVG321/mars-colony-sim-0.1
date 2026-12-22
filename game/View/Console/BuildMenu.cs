using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>Where a kind stands for the player: it can go up now, something is short, no kit is here, or the tech map holds it back.</summary>
public enum BuildState { Ready, Short, NoKit, Locked }

/// <summary>One kind in the build menu. Badge: its state in a few words (on the card); Says: the same in a sentence and what to do about it
/// (in the detail pane); Costs: what it takes, each line with what is here; Blurb: what it is.</summary>
public sealed record BuildChip(string Kind, string Name, string Group, string? Thumb, BuildState State, string Badge, string Says, string Blurb, IReadOnlyList<DeckRow> Costs);

/// <summary>The kind being placed: its card, what the ghost says about the spot under the mouse (empty: the mouse is off the ground) and whether it fits there.</summary>
public sealed record PlacingNow(BuildChip Chip, string Words, bool Fits);

/// <summary>
/// The Build tab. A row of group buttons ("Ready now" first, then air, water, power...), the group's kinds as cards with a picture, the name in
/// full and one line on whether it can go up, and beside them the detail of the card under the mouse: what it is, what it costs and what is
/// missing. A click starts placing; the tab then shrinks to that one kind and what the ghost says, so the ground is free. The wheel scrolls a
/// group that does not fit. Buttons are made once per card and reused; everything is drawn by hand.
/// </summary>
public sealed partial class BuildMenu : Control
{
    public event Action<string>? KindPressed;
    const string ReadyGroup = "ready";
    /// <summary>The order a colony needs them in; a group the data adds later follows these.</summary>
    static readonly string[] Order = { "air", "water", "power", "food", "habitat", "industry", "research" };

    readonly List<Button> _cards = new();
    readonly List<Button> _tabs = new();
    readonly Dictionary<string, Texture2D?> _thumbs = new(StringComparer.Ordinal);
    IReadOnlyList<BuildChip> _all = Array.Empty<BuildChip>();
    List<BuildChip> _shown = new();
    List<(string Group, int Ready, int Total)> _groups = new();
    PlacingNow? _placing;
    string _group = ReadyGroup;
    string? _look;      // the kind the detail pane shows: the card last under the mouse
    int _scroll;        // rows scrolled off the top
    int _cols = 1, _rows = 1;

    const float TabH = 24, Gap = 5, BarW = 8;
    bool Small => Size.X < 950;
    float CardH => HeightOf(Small);
    static float HeightOf(bool small) => small ? 44 : 54;
    float DetailW => Mathf.Clamp(Size.X * 0.32f, 270, 400);
    float GridW => Size.X - DetailW - 16;

    public BuildMenu() { MouseFilter = MouseFilterEnum.Stop; ClipContents = true; }

    /// <summary>The height that shows the largest group whole at this width; while placing, just the one kind's.</summary>
    public float WantFor(float width)
    {
        if (_placing != null) return 0;
        bool small = width < 950;
        int cols = Columns(width - Mathf.Clamp(width * 0.32f, 270, 400) - 16, small);
        int most = _all.Count == 0 ? 1 : Math.Max(_all.Count(c => c.State == BuildState.Ready), _all.GroupBy(c => c.Group).Max(g => g.Count()));
        int rows = Math.Max(3, (most + cols - 1) / cols);
        return TabH + 6 + rows * (HeightOf(small) + Gap);
    }

    static int Columns(float gridW, bool small) => Math.Max(1, (int)((gridW - BarW + Gap) / ((small ? 148 : 166) + Gap)));

    public static Color Swatch(string group) => group switch
    {
        "power" => new Color(0.95f, 0.74f, 0.32f), "food" => new Color(0.56f, 0.82f, 0.45f), "air" => new Color(0.36f, 0.78f, 0.74f),
        "habitat" => new Color(0.66f, 0.70f, 0.82f), "industry" => new Color(0.86f, 0.54f, 0.38f), "water" => new Color(0.40f, 0.66f, 0.95f),
        ReadyGroup => MetalPaint.Green, _ => new Color(0.72f, 0.62f, 0.86f),
    };

    static Color StateInk(BuildState st) => st switch
    {
        BuildState.Ready => MetalPaint.Green, BuildState.Short or BuildState.NoKit => MetalPaint.Amber, _ => MetalPaint.InkFaint,
    };

    public override void _Ready() => Resized += Lay;

    public void Show(IReadOnlyList<BuildChip> chips, PlacingNow? placing)
    {
        _all = chips;
        _placing = placing;
        _groups = chips.GroupBy(c => c.Group).Select(g => (g.Key, g.Count(c => c.State == BuildState.Ready), g.Count()))
            .OrderBy(g => Array.IndexOf(Order, g.Key) is var i and >= 0 ? i : Order.Length).ToList();
        _groups.Insert(0, (ReadyGroup, _groups.Sum(g => g.Ready), 0));
        Lay();
    }

    IEnumerable<BuildChip> Members(string group)
        => group == ReadyGroup ? _groups.Skip(1).SelectMany(g => _all.Where(c => c.Group == g.Group && c.State == BuildState.Ready)) : _all.Where(c => c.Group == group);

    void Lay()
    {
        bool list = _placing == null;
        // the group buttons, squeezed evenly if the window is narrow
        float x = 0, want = 0;
        int fs = Small ? 12 : 13;
        var widths = _groups.Select(g => MetalPaint.Width(MetalPaint.Face, TabText(g), fs) + (Small ? 22 : 30)).ToList();
        want = widths.Sum() + 4 * (widths.Count - 1);
        float squeeze = want > GridW ? (GridW - 4 * (widths.Count - 1)) / widths.Sum() : 1;
        for (int i = 0; i < Math.Max(_groups.Count, _tabs.Count); i++)
        {
            if (i >= _tabs.Count) _tabs.Add(NewButton(_tabs.Count, DrawTab, idx => { if (idx < _groups.Count) Pick(_groups[idx].Group); }, null));
            var b = _tabs[i];
            b.Visible = list && i < _groups.Count;
            if (!b.Visible) continue;
            float w = Mathf.Floor(widths[i] * squeeze);
            b.Position = new Vector2(x, 0);
            b.Size = new Vector2(w, TabH);
            b.TooltipText = _groups[i].Group == ReadyGroup ? "Everything whose kit and materials are here now" : $"{_groups[i].Ready} of {_groups[i].Total} can go up now";
            x += w + 4;
            b.QueueRedraw();
        }
        _shown = list ? Members(_group).ToList() : new List<BuildChip>();
        _cols = Columns(GridW, Small);
        _rows = Math.Max(1, (int)((Size.Y - TabH - 6 + Gap) / (CardH + Gap)));
        int total = (_shown.Count + _cols - 1) / _cols;
        _scroll = Math.Clamp(_scroll, 0, Math.Max(0, total - _rows));
        float cardW = Mathf.Floor((GridW - BarW - (_cols - 1) * Gap) / _cols);
        for (int i = 0; i < Math.Max(_shown.Count, _cards.Count); i++)
        {
            if (i >= _cards.Count) _cards.Add(NewButton(_cards.Count, DrawCard, idx => { if (idx < _shown.Count) KindPressed?.Invoke(_shown[idx].Kind); },
                idx => { if (idx < _shown.Count && _look != _shown[idx].Kind) { _look = _shown[idx].Kind; QueueRedraw(); } }));
            var b = _cards[i];
            int row = i / _cols - _scroll;
            b.Visible = i < _shown.Count && row >= 0 && row < _rows;
            if (!b.Visible) continue;
            b.Position = new Vector2(i % _cols * (cardW + Gap), TabH + 6 + row * (CardH + Gap));
            b.Size = new Vector2(cardW, CardH);
            b.QueueRedraw();
        }
        QueueRedraw();
    }

    Button NewButton(int idx, Action<Button, int> draw, Action<int> press, Action<int>? enter)
    {
        var b = new Button { Flat = true, FocusMode = FocusModeEnum.None, ClipText = true, MouseDefaultCursorShape = CursorShape.PointingHand, MouseFilter = MouseFilterEnum.Pass };
        foreach (var st in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" }) b.AddThemeStyleboxOverride(st, new StyleBoxEmpty());
        b.Pressed += () => press(idx);
        b.Draw += () => draw(b, idx);
        if (enter != null) b.MouseEntered += () => enter(idx);
        AddChild(b);
        return b;
    }

    /// <summary>Show a group (its first card in the detail pane).</summary>
    public void Pick(string group)
    {
        _group = group;
        _look = null;
        _scroll = 0;
        Lay();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { Pressed: true } mb || mb.ButtonIndex is not (MouseButton.WheelUp or MouseButton.WheelDown)) return;
        _scroll += mb.ButtonIndex == MouseButton.WheelUp ? -1 : 1;
        Lay();
        AcceptEvent();
    }

    Texture2D? Thumb(string? path)
    {
        if (path == null) return null;
        if (!_thumbs.TryGetValue(path, out var tex)) _thumbs[path] = tex = ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
        return tex;
    }

    static string TabText((string Group, int Ready, int Total) g)
        => g.Group == ReadyGroup ? $"Ready now  {g.Ready}" : $"{char.ToUpperInvariant(g.Group[0])}{g.Group[1..]}  {g.Ready}/{g.Total}";

    // ---- drawing ------------------------------------------------------------------------------------------------------

    void DrawTab(Button b, int i)
    {
        if (i >= _groups.Count) return;
        var g = _groups[i];
        bool on = g.Group == _group;
        var r = new Rect2(Vector2.Zero, b.Size);
        var tint = Swatch(g.Group);
        MetalPaint.Key(b, r, on, b.IsHovered());
        b.DrawRect(new Rect2(2, r.Size.Y - 4, r.Size.X - 4, 2), tint with { A = on ? 1f : 0.55f });
        string text = TabText(g);
        int fs = MetalPaint.FitSize(MetalPaint.Face, text, Small ? 12 : 13, 9, r.Size.X - 8);
        float w = MetalPaint.Width(MetalPaint.Face, text, fs);
        MetalPaint.Text(b, MetalPaint.Face, new Vector2((r.Size.X - w) / 2, r.Size.Y / 2 + fs * 0.36f - 1), text, fs,
            on ? Colors.White : g.Ready > 0 ? MetalPaint.Ink : MetalPaint.InkDim);
    }

    void DrawCard(Button b, int i)
    {
        if (i >= _shown.Count) return;
        var c = _shown[i];
        var r = new Rect2(Vector2.Zero, b.Size);
        bool locked = c.State == BuildState.Locked, hover = b.IsHovered();
        MetalPaint.Key(b, r, false, hover, locked);
        b.DrawRect(new Rect2(1, 2, 3, r.Size.Y - 5), Swatch(c.Group) with { A = locked ? 0.4f : 1f });
        float pic = r.Size.Y - 9;
        var well = new Rect2(7, 4, pic, pic);
        b.DrawRect(well, new Color(0.04f, 0.05f, 0.06f));
        if (Thumb(c.Thumb) is { } tex) b.DrawTextureRect(tex, well.Grow(-1), false, locked ? new Color(0.55f, 0.55f, 0.6f, 0.55f) : c.State == BuildState.Ready ? Colors.White : new Color(0.8f, 0.8f, 0.8f));
        if (hover) b.DrawRect(r.Grow(-1), Swatch(c.Group) with { A = 0.8f }, false, 1f);
        float tx = well.End.X + 7, room = r.Size.X - tx - 6;
        // the name in full, on two lines when it needs them; then its state
        var name = MetalPaint.Wrap(MetalPaint.Bold, c.Name, 13, room, 2);
        float y = Small ? name.Count > 1 ? 13 : 17 : name.Count > 1 ? 15 : 20;
        foreach (var line in name) { MetalPaint.Text(b, MetalPaint.Bold, new Vector2(tx, y), line, 13, locked ? MetalPaint.InkDim : MetalPaint.Ink); y += Small ? 12 : 14; }
        y = r.Size.Y - (Small ? 7 : 9);
        float bx = tx;
        if (locked) { MetalPaint.Padlock(b, new Vector2(tx + 4, y - 4), MetalPaint.InkFaint); bx += 12; }
        else { b.DrawCircle(new Vector2(tx + 3, y - 4), 3f, StateInk(c.State)); bx += 10; }
        MetalPaint.Text(b, MetalPaint.Face, new Vector2(bx, y), MetalPaint.Fit(MetalPaint.Face, c.Badge, 12, r.Size.X - bx - 5), 12, StateInk(c.State).Lerp(MetalPaint.Ink, 0.15f));
    }

    public override void _Draw()
    {
        if (_placing is { } now) { DrawPlacing(now); return; }
        int total = (_shown.Count + _cols - 1) / _cols;
        if (total > _rows)
        {
            float top = TabH + 6, h = Size.Y - top - 4, bar = Mathf.Max(18, h * _rows / total);
            DrawRect(new Rect2(GridW - 4, top, 4, h), new Color(1, 1, 1, 0.06f));
            DrawRect(new Rect2(GridW - 4, top + (h - bar) * _scroll / (total - _rows), 4, bar), MetalPaint.InkDim);
        }
        if (_shown.Count == 0)
            MetalPaint.Text(this, MetalPaint.Face, new Vector2(2, TabH + 28), "No kit on the pad right now. The groups show what each building still needs.", 14, MetalPaint.InkDim);
        var look = _shown.FirstOrDefault(c => c.Kind == _look) ?? _shown.FirstOrDefault();
        if (look != null) DrawDetail(look, new Rect2(GridW + 16, 0, DetailW, Size.Y - 2));
    }

    /// <summary>The detail pane: picture, name and whether it can go up; what it takes against what is here; what it is.</summary>
    void DrawDetail(BuildChip c, Rect2 r)
    {
        MetalPaint.Inset(this, r, new Color(0.045f, 0.055f, 0.068f, 0.98f), Swatch(c.Group) with { A = 0.45f }, 5f);
        float pic = Small ? 58 : 76, pad = 9;
        var well = new Rect2(r.Position + new Vector2(pad, pad), new Vector2(pic, pic));
        DrawRect(well, new Color(0.03f, 0.035f, 0.04f));
        if (Thumb(c.Thumb) is { } tex) DrawTextureRect(tex, well, false, c.State == BuildState.Locked ? new Color(0.7f, 0.7f, 0.75f, 0.8f) : Colors.White);
        DrawRect(well, new Color(1, 1, 1, 0.12f), false, 1f);
        float x = well.End.X + 10, room = r.End.X - x - pad, y = r.Position.Y + 22;
        foreach (var line in MetalPaint.Wrap(MetalPaint.Bold, c.Name, 16, room, 2)) { MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x, y), line, 16, MetalPaint.Ink); y += 18; }
        y -= 1;
        foreach (var line in MetalPaint.Wrap(MetalPaint.Face, c.Says, 13, room, 4))
        {
            MetalPaint.Text(this, MetalPaint.Face, new Vector2(x, y), line, 13, c.State == BuildState.Locked ? new Color(0.56f, 0.74f, 0.92f) : StateInk(c.State));
            y += 15;
        }
        x = r.Position.X + pad; room = r.Size.X - 2 * pad;
        y = Mathf.Max(y - 8, well.End.Y + 4);
        DrawLine(new Vector2(x, y + 2), new Vector2(x + room, y + 2), new Color(1, 1, 1, 0.09f), 1f);
        y += 17;
        foreach (var row in c.Costs)
        {
            MetalPaint.Text(this, MetalPaint.Face, new Vector2(x, y), row.Left, 13, MetalPaint.InkDim);
            string right = MetalPaint.Fit(MetalPaint.Bold, row.Right, 13, room - MetalPaint.Width(MetalPaint.Face, row.Left, 13) - 10);
            MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x + room - MetalPaint.Width(MetalPaint.Bold, right, 13), y), right, 13, MetalPaint.ToneInk(row.Tone, MetalPaint.Ink));
            y += 16;
        }
        y += 4;
        int lines = (int)((r.End.Y - 6 - y) / 15) + 1;
        if (lines > 0)
            foreach (var line in MetalPaint.Wrap(MetalPaint.Face, c.Blurb, 13, room, lines)) { MetalPaint.Text(this, MetalPaint.Face, new Vector2(x, y), line, 13, MetalPaint.InkDim); y += 15; }
    }

    /// <summary>While placing: the kind, what the ghost says about the spot, and the keys that matter now.</summary>
    void DrawPlacing(PlacingNow p)
    {
        float pic = Mathf.Min(Size.Y - 4, 96);
        var well = new Rect2(0, 1, pic, pic);
        MetalPaint.Inset(this, well, new Color(0.03f, 0.035f, 0.04f), Swatch(p.Chip.Group) with { A = 0.6f }, 4f);
        if (Thumb(p.Chip.Thumb) is { } tex) DrawTextureRect(tex, well.Grow(-3), false);
        float x = pic + 14, room = Size.X - x - 4, y = 17;
        MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x, y), $"Placing: {p.Chip.Name}", 17, MetalPaint.Ink);
        y += 22;
        bool off = p.Words.Length == 0;
        var ink = off ? MetalPaint.InkDim : p.Fits ? MetalPaint.Green : MetalPaint.Red.Lightened(0.15f);
        string words = off ? "Move the mouse over the ground to pick a spot." : p.Fits ? $"{Capital(p.Words)}." : $"Not here: {p.Words}.";
        DrawCircle(new Vector2(x + 4, y - 5), 4f, ink);
        foreach (var line in MetalPaint.Wrap(MetalPaint.Face, words, 15, room - 16, 2)) { MetalPaint.Text(this, MetalPaint.Face, new Vector2(x + 14, y), line, 15, ink); y += 18; }
        // the keys, along the bottom
        float kx = x, ky = Mathf.Min(Size.Y - 8, pic - 4);
        foreach (var (key, what) in new[] { ("Click", "place it"), ("R", "turn"), ("Shift + click", "place more"), ("Right click", "back to the menu") })
        {
            float kw = MetalPaint.Width(MetalPaint.Bold, key, 12) + 12, tw = MetalPaint.Width(MetalPaint.Face, what, 13);
            if (kx + kw + 6 + tw > Size.X) break;
            MetalPaint.Key(this, new Rect2(kx, ky - 14, kw, 19), false, false);
            MetalPaint.Text(this, MetalPaint.Bold, new Vector2(kx + 6, ky - 1), key, 12, MetalPaint.Amber);
            kx = MetalPaint.Text(this, MetalPaint.Face, new Vector2(kx + kw + 6, ky - 1), what, 13, MetalPaint.InkDim) + 18;
        }
    }

    static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}

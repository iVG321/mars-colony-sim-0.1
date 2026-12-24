using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>Where a kind stands for the player: it can go up now, something is short, no kit is here, or the tech map holds it back.</summary>
public enum BuildState { Ready, Short, NoKit, Locked }

/// <summary>One kind in the build menu. Badge: its state in a few words (on the card); Says: the same in a sentence and what to do about it
/// (in the detail pane); Costs: what it takes, each line with what is here; Blurb: what it is. Hinted: HALE-9's card asks for this one now. Kits: how many are on the pad.</summary>
public sealed record BuildChip(string Kind, string Name, string Group, string? Thumb, BuildState State, string Badge, string Says, string Blurb, IReadOnlyList<DeckRow> Costs, bool Hinted = false, int Kits = 0, bool Bends = false);

/// <summary>The kind being placed: its card, what the ghost says about the spot under the mouse (empty: the mouse is off the ground) and whether it fits there.</summary>
public sealed record PlacingNow(BuildChip Chip, string Words, bool Fits);

/// <summary>
/// The Build tab. A row of group buttons ("Ready now" first, then air, water, power...), the group's kinds as cards with a picture ("Ready now"
/// keeps the groups together, each on its own tinted plate under its name), the name in full and one line on whether it can go up, and beside them the detail of the card under the mouse: what it is, what it costs and what is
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
    Sheet _sheet = new();

    const float TabH = 24, Gap = 5, BarW = 8, Top = TabH + 6;
    const float HeadH = 19, PlateGap = 12, PlateRim = 4;   // "Ready now": a group's name, the space between columns, the plate's edge round its cards
    const float TallCard = 54, LowCard = 44, SlimCard = 25;   // slim: one line, for a crowded "Ready now"
    bool Small => Size.X < 950;
    float DetailW => Mathf.Clamp(Size.X * 0.32f, 270, 400);
    float GridW => Size.X - DetailW - 16;

    public BuildMenu() { MouseFilter = MouseFilterEnum.Stop; ClipContents = true; }

    /// <summary>The height that shows the largest group whole at this width (room: the most there is); while placing, just the one kind's.</summary>
    public float WantFor(float width, float room)
    {
        if (_placing != null) return 0;
        bool small = width < 950;
        float gridW = width - Mathf.Clamp(width * 0.32f, 270, 400) - 16;
        float most = 3 * ((small ? LowCard : TallCard) + Gap);
        foreach (var g in _groups) most = Math.Max(most, SheetFor(g.Group, gridW, small, room - Top).Height);
        return Top + most;
    }

    /// <summary>Where a group's cards go, before scrolling: Spots in the order of Members, Plates (Ready now only) with their name, Steps the
    /// offsets the wheel stops at, one per row.</summary>
    sealed class Sheet
    {
        public float CardW, CardH, Height;
        public readonly List<Vector2> Spots = new();
        public readonly List<(string Group, Rect2 Area, int First, int Count)> Plates = new();
        public readonly List<float> Steps = new();
    }

    Sheet SheetFor(string group, float gridW, bool small, float room)
    {
        if (group != ReadyGroup) return Lined(_all.Count(c => c.Group == group), gridW, small);
        // the tallest cards that all fit; if none do, the slim ones, and the wheel
        var counts = _groups.Skip(1).Where(g => g.Ready > 0).Select(g => (g.Group, g.Ready)).ToList();
        foreach (float h in small ? new[] { LowCard } : new[] { TallCard, LowCard })
            if (Plated(counts, gridW, small, h) is var sheet && sheet.Height <= room + Gap) return sheet;
        return Plated(counts, gridW, small, SlimCard);
    }

    static int Columns(float gridW, bool small, float gap) => Math.Max(1, (int)((gridW - BarW + gap) / ((small ? 148 : 166) + gap)));

    /// <summary>One group: its cards row by row.</summary>
    static Sheet Lined(int count, float gridW, bool small)
    {
        int cols = Columns(gridW, small, Gap);
        var sheet = new Sheet { CardH = small ? LowCard : TallCard, CardW = Mathf.Floor((gridW - BarW - (cols - 1) * Gap) / cols) };
        for (int i = 0; i < count; i++) sheet.Spots.Add(new Vector2(i % cols * (sheet.CardW + Gap), i / cols * (sheet.CardH + Gap)));
        int rows = (count + cols - 1) / cols;
        for (int i = 0; i < rows; i++) sheet.Steps.Add(i * (sheet.CardH + Gap));
        sheet.Height = rows * (sheet.CardH + Gap);
        return sheet;
    }

    /// <summary>Several groups, each a block of whole columns under its name. The blocks keep their order and stand side by side on shelves;
    /// of all the ways to cut the order into shelves, the lowest one.</summary>
    static Sheet Plated(List<(string Group, int Ready)> groups, float gridW, bool small, float cardH)
    {
        int cols = Columns(gridW - 2 * PlateRim, small, PlateGap), n = groups.Count;
        var sheet = new Sheet { CardH = cardH, CardW = Mathf.Floor((gridW - 2 * PlateRim - BarW - (cols - 1) * PlateGap) / cols) };
        float rowH = cardH + Gap, shelfH = HeadH + 2 * PlateRim;
        // best[i]: the least height for the groups from i on; cut[i]: that shelf's rows and the group the next one starts with
        var best = new float[n + 1];
        var cut = new (int Rows, int Next)[n + 1];
        for (int i = n - 1; i >= 0; i--)
        {
            best[i] = float.MaxValue;
            for (int rows = 1; rows <= groups.Skip(i).Max(g => g.Ready); rows++)
                for (int j = i, wide = 0; j < n && (wide += (groups[j].Ready + rows - 1) / rows) <= cols; j++)
                    if (shelfH + rows * rowH + best[j + 1] is var h && h < best[i]) { best[i] = h; cut[i] = (rows, j + 1); }
        }
        float y = 0;
        for (int i = 0; i < n; i = cut[i].Next)
        {
            int col = 0;
            for (int k = i; k < cut[i].Next; k++)
            {
                int count = groups[k].Ready, wide = (count + cut[i].Rows - 1) / cut[i].Rows, tall = (count + wide - 1) / wide;
                float x = PlateRim + col * (sheet.CardW + PlateGap);
                sheet.Plates.Add((groups[k].Group, new Rect2(x - PlateRim, y, wide * (sheet.CardW + PlateGap) - PlateGap + 2 * PlateRim, HeadH + tall * rowH - Gap + PlateRim), sheet.Spots.Count, count));
                for (int c = 0; c < count; c++) sheet.Spots.Add(new Vector2(x + c % wide * (sheet.CardW + PlateGap), y + HeadH + c / wide * rowH));
                col += wide;
            }
            for (int row = 0; row < cut[i].Rows; row++) sheet.Steps.Add(y + row * rowH);
            y += shelfH + cut[i].Rows * rowH;
        }
        sheet.Height = Math.Max(0, y - PlateRim);
        return sheet;
    }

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
        float view = Size.Y - Top;
        _sheet = list ? SheetFor(_group, GridW, Small, view) : new Sheet();
        int last = _sheet.Steps.FindIndex(at => _sheet.Height - at <= view + Gap);
        _scroll = Math.Clamp(_scroll, 0, last >= 0 ? last : Math.Max(0, _sheet.Steps.Count - 1));
        float head = _sheet.Plates.Count > 0 ? HeadH : 0;
        for (int i = 0; i < Math.Max(_shown.Count, _cards.Count); i++)
        {
            if (i >= _cards.Count) _cards.Add(NewButton(_cards.Count, DrawCard, idx => { if (idx < _shown.Count) KindPressed?.Invoke(_shown[idx].Kind); },
                idx => { if (idx < _shown.Count && _look != _shown[idx].Kind) { _look = _shown[idx].Kind; QueueRedraw(); } }));
            var b = _cards[i];
            float y = i < _sheet.Spots.Count ? _sheet.Spots[i].Y - Scrolled : -1;
            b.Visible = i < _shown.Count && y >= head - 0.5f && y + _sheet.CardH <= view + 0.5f;
            if (!b.Visible) continue;
            b.Position = new Vector2(_sheet.Spots[i].X, Top + y);
            b.Size = new Vector2(_sheet.CardW, _sheet.CardH);
            b.QueueRedraw();
        }
        QueueRedraw();
    }

    float Scrolled => _scroll < _sheet.Steps.Count ? _sheet.Steps[_scroll] : 0;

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
        => g.Group == ReadyGroup ? $"Ready now  {g.Ready}" : $"{Capital(g.Group)}  {g.Ready}/{g.Total}";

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
        bool locked = c.State == BuildState.Locked, hover = b.IsHovered(), low = r.Size.Y < TallCard;
        MetalPaint.Key(b, r, false, hover, locked);
        b.DrawRect(new Rect2(1, 2, 3, r.Size.Y - 5), Swatch(c.Group) with { A = locked ? 0.4f : 1f });
        float pic = r.Size.Y - (r.Size.Y < LowCard ? 7 : 9);
        var well = new Rect2(7, r.Size.Y < LowCard ? 3 : 4, pic, pic);
        b.DrawRect(well, new Color(0.04f, 0.05f, 0.06f));
        if (Thumb(c.Thumb) is { } tex) b.DrawTextureRect(tex, well.Grow(-1), false, locked ? new Color(0.55f, 0.55f, 0.6f, 0.55f) : c.State == BuildState.Ready ? Colors.White : new Color(0.8f, 0.8f, 0.8f));
        if (hover) b.DrawRect(r.Grow(-1), Swatch(c.Group) with { A = 0.8f }, false, 1f);
        else if (c.Hinted) b.DrawRect(r.Grow(-1), MetalPaint.Teal with { A = 0.45f }, false, 1f);
        float tx = well.End.X + 7, room = r.Size.X - tx - 6;
        if (r.Size.Y < LowCard)
        {
            // slim: the name, how many if more than one, HALE-9's mark
            float end = r.Size.X - 7, mid = r.Size.Y / 2 + 4;
            if (c.Hinted) { Pointer(b, new Vector2(end - 6, mid - 5)); end -= 12; }
            if (c.Kits > 1) { string n = $"×{c.Kits}"; end -= MetalPaint.Width(MetalPaint.Face, n, 12); MetalPaint.Text(b, MetalPaint.Face, new Vector2(end, mid), n, 12, StateInk(c.State)); end -= 5; }
            int fs = MetalPaint.FitSize(MetalPaint.Bold, c.Name, 13, 11, end - tx);
            MetalPaint.Text(b, MetalPaint.Bold, new Vector2(tx, mid), MetalPaint.Fit(MetalPaint.Bold, c.Name, fs, end - tx), fs, MetalPaint.Ink);
            return;
        }
        // the name in full, on two lines when it needs them; then its state
        var name = MetalPaint.Wrap(MetalPaint.Bold, c.Name, 13, room, 2);
        float y = low ? name.Count > 1 ? 13 : 17 : name.Count > 1 ? 15 : 20;
        foreach (var line in name) { MetalPaint.Text(b, MetalPaint.Bold, new Vector2(tx, y), line, 13, locked ? MetalPaint.InkDim : MetalPaint.Ink); y += low ? 12 : 14; }
        y = r.Size.Y - (low ? 7 : 9);
        float bx = tx;
        if (locked) { MetalPaint.Padlock(b, new Vector2(tx + 4, y - 4), MetalPaint.InkFaint); bx += 12; }
        else { b.DrawCircle(new Vector2(tx + 3, y - 4), 3f, StateInk(c.State)); bx += 10; }
        MetalPaint.Text(b, MetalPaint.Face, new Vector2(bx, y), MetalPaint.Fit(MetalPaint.Face, c.Badge, 12, r.Size.X - bx - (c.Hinted ? 17 : 5)), 12, StateInk(c.State).Lerp(MetalPaint.Ink, 0.15f));
        if (c.Hinted) Pointer(b, new Vector2(r.Size.X - 13, y - 4));
    }

    /// <summary>HALE-9's mark: the small arrow of its button in the line above.</summary>
    static void Pointer(CanvasItem ci, Vector2 at) => ci.DrawColoredPolygon(new[] { at + new Vector2(0, -4), at + new Vector2(6, 0), at + new Vector2(0, 4) }, MetalPaint.Teal);

    public override void _Draw()
    {
        if (_placing is { } now) { DrawPlacing(now); return; }
        float view = Size.Y - Top;
        // the plates behind the cards; one that starts above the top keeps its name in sight
        foreach (var (group, area, first, count) in _sheet.Plates)
        {
            float bottom = -1;
            for (int i = first; i < first + count; i++) if (_cards[i].Visible) bottom = Math.Max(bottom, _cards[i].Position.Y + _cards[i].Size.Y);
            if (bottom < 0) continue;
            float y = Top + Math.Max(0, area.Position.Y - Scrolled);
            var tint = Swatch(group);
            DrawRect(new Rect2(area.Position.X, y, area.Size.X, bottom + PlateRim - y), tint with { A = 0.09f });
            DrawRect(new Rect2(area.Position.X, y, area.Size.X, 1), tint with { A = 0.6f });
            MetalPaint.Text(this, MetalPaint.Bold, new Vector2(area.Position.X + PlateRim + 1, y + 14), Capital(group), 13, tint);
        }
        if (_sheet.Height > view + Gap)
        {
            float h = view - 4, bar = Mathf.Max(18, h * view / _sheet.Height);
            DrawRect(new Rect2(GridW - 4, Top, 4, h), new Color(1, 1, 1, 0.06f));
            DrawRect(new Rect2(GridW - 4, Top + (h - bar) * Mathf.Min(1, Scrolled / (_sheet.Height - view)), 4, bar), MetalPaint.InkDim);
        }
        if (_shown.Count == 0)
            MetalPaint.Text(this, MetalPaint.Face, new Vector2(2, TabH + 28), "No kit on the pad right now. The groups show what each building still needs.", 14, MetalPaint.InkDim);
        var look = _shown.FirstOrDefault(c => c.Kind == _look) ?? _shown.FirstOrDefault(c => c.Hinted) ?? _shown.FirstOrDefault();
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
        if (c.Hinted) { Pointer(this, new Vector2(x, y - 4)); MetalPaint.Text(this, MetalPaint.Face, new Vector2(x + 11, y), "HALE-9 asks for this one next.", 13, MetalPaint.Teal); y += 15; }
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
        // what follows on a line of its own (the view it blocks, a night too long for the battery) warns: amber, on the same line while it fits
        var said = words.Split('\n', 2);
        float end = x + 14;
        foreach (var line in MetalPaint.Wrap(MetalPaint.Face, said.Length > 1 ? said[0] + "." : said[0], 15, room - 16, 2)) { end = MetalPaint.Text(this, MetalPaint.Face, new Vector2(x + 14, y), line, 15, ink); y += 18; }
        if (said.Length > 1)
        {
            string more = string.Join(". ", said[1].Split('\n').Select(Capital));
            bool same = end + 8 + MetalPaint.Width(MetalPaint.Face, more, 15) <= x + room;
            foreach (var line in MetalPaint.Wrap(MetalPaint.Face, more, 15, room - 16, 2)) { MetalPaint.Text(this, MetalPaint.Face, new Vector2(same ? end + 8 : x + 14, same ? y - 18 : y), line, 15, MetalPaint.Amber); y += 18; }
        }
        // the keys, along the bottom
        float kx = x, ky = Mathf.Min(Size.Y - 8, pic - 4);
        foreach (var (key, what) in p.Chip.Bends
            ? new[] { ("Click", "place it"), ("Drag", "lay a street, round curves too"), ("Q  E", "or"), ("Ctrl + wheel", "bend it left or right"), ("R", "turn it"), ("Shift + click", "place more"), ("Right click", "back to the menu") }
            : new[] { ("Click", "place it"), ("Q  E", "or"), ("Ctrl + wheel", "turn it"), ("R", "quarter turn"), ("Ctrl", "no lining up"), ("Shift + click", "place more"), ("Right click", "back to the menu") })
        {
            float kw = MetalPaint.Width(MetalPaint.Bold, key, 12) + 12, tw = MetalPaint.Width(MetalPaint.Face, what, 13);
            if (kx + kw + 6 + tw > Size.X) break;
            MetalPaint.Key(this, new Rect2(kx, ky - 14, kw, 19), false, false);
            MetalPaint.Text(this, MetalPaint.Bold, new Vector2(kx + 6, ky - 1), key, 12, MetalPaint.Amber);
            kx = MetalPaint.Text(this, MetalPaint.Face, new Vector2(kx + kw + 6, ky - 1), what, 13, MetalPaint.InkDim) + (what == "or" ? 8 : 18);
        }
    }

    static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}

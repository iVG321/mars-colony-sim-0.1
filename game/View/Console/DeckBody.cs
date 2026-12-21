using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>
/// The console's centre body: with nothing selected the tabs Colony / Needs you / Goals; with a selection its head (picture, name, state, the
/// lever buttons) and its why line over three columns. A fixed pool of labels and buttons: a refresh sets words, it never builds rows.
/// </summary>
public sealed partial class DeckBody : Control
{
    public event Action<string>? TabPressed;
    public event Action<string>? NeedPressed;
    public event Action<string>? KeyPressed;
    /// <summary>The height the content asks for changed (a card with more rows or levers): the deck sizes itself to it.</summary>
    public event Action? WantChanged;

    /// <summary>The body height the shown content needs to show all of it; 0 for the tabs (they fit the deck's own height).</summary>
    public float WantH { get; private set; }

    public bool Small { get; set; }

    readonly List<Button> _tabs = new();
    readonly Label _tabHint = Caps("");
    readonly NeedsList _needs = new();
    readonly BuildGrid _build = new();
    readonly ManifestGrid _catalogue = new();
    readonly DeckColumns _manifest = new();
    readonly WorkGrid _jobs = new();
    readonly DeckColumns _columns = new();
    readonly SelectionHead _head = new();
    readonly Label _why = new() { ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, MouseFilter = MouseFilterEnum.Stop };
    string _tab = "colony";
    bool _nothing = true;
    bool _hintGold;
    static readonly string[] TabIds = { "colony", "needs", "power", "goals", "earth", "build", "jobs" };

    public string Tab => _tab;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Pass;
        foreach (var (id, label) in new[] { ("colony", "Colony"), ("needs", "Needs you"), ("power", "Power"), ("goals", "Goals"), ("earth", "Earth"), ("build", "Build"), ("jobs", "Jobs") })
        {
            var b = new Button { Text = label, ToggleMode = true, FocusMode = FocusModeEnum.None };
            string tab = id;
            b.Pressed += () => TabPressed?.Invoke(tab);
            _tabs.Add(b);
            AddChild(b);
        }
        _tabHint.HorizontalAlignment = HorizontalAlignment.Right;
        // gold (a tab over a selection): a click on the line brings the picked thing's card back
        _tabHint.GuiInput += e => { if (_hintGold && e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) { KeyPressed?.Invoke("card"); _tabHint.AcceptEvent(); } };
        AddChild(_tabHint);
        AddChild(_needs);
        _needs.NeedPressed += id => NeedPressed?.Invoke(id);
        AddChild(_build);
        _build.KindPressed += kind => KeyPressed?.Invoke("place:" + kind);
        AddChild(_catalogue);
        _catalogue.ItemPressed += id => KeyPressed?.Invoke("manifest:" + id);
        AddChild(_manifest);
        AddChild(_jobs);
        _jobs.Pressed += id => KeyPressed?.Invoke(id);
        AddChild(_columns);
        _columns.Picked += id => NeedPressed?.Invoke(id);
        AddChild(_head);
        _head.KeyPressed += id => KeyPressed?.Invoke(id);
        _why.AddThemeFontSizeOverride("font_size", 14);
        AddChild(_why);
        Resized += Arrange;
    }

    static Label Caps(string text)
    {
        var l = new Label { Text = text, MouseFilter = MouseFilterEnum.Ignore };
        l.AddThemeFontOverride("font", MetalPaint.Caps);
        l.AddThemeFontSizeOverride("font_size", 9);
        l.AddThemeColorOverride("font_color", MetalPaint.InkFaint);
        return l;
    }

    public void Arrange()
    {
        float w = Size.X, h = Size.Y;
        float tabH = Small ? 21 : 23, x = 0;
        foreach (var t in _tabs)
        {
            t.Visible = true; // the tabs stay up with a selection: one click back to the colony, the build menu or the jobs
            float tw = MetalPaint.Width(MetalPaint.Face, t.Text, 13) + 22;
            t.Position = new Vector2(x, 0);
            t.Size = new Vector2(tw, tabH);
            x += tw + 4;
        }
        _tabHint.Visible = _nothing;
        _tabHint.Position = new Vector2(x + 10, 6);
        _tabHint.Size = new Vector2(Mathf.Max(0, w - x - 10), tabH);
        float top = tabH + 6;
        float headW = _nothing ? 0 : Mathf.Clamp(w * 0.31f, 240, 360);
        _head.Visible = !_nothing;
        _head.Position = new Vector2(0, top);
        _head.Size = new Vector2(headW, h - top);
        _head.Small = Small;
        _needs.Visible = _nothing && _tab == "needs";
        _needs.Position = new Vector2(0, top);
        _needs.Size = new Vector2(w, h - top);
        _needs.Small = Small;
        _build.Visible = _nothing && _tab == "build";
        _build.Position = new Vector2(0, top);
        _build.Size = new Vector2(w, h - top);
        bool earth = _nothing && _tab == "earth";
        float catW = Mathf.Floor(w * 0.5f);
        _catalogue.Visible = earth;
        _catalogue.Position = new Vector2(0, top);
        _catalogue.Size = new Vector2(catW, h - top);
        _manifest.Visible = earth;
        _manifest.Position = new Vector2(catW + 16, top);
        _manifest.Size = new Vector2(Mathf.Max(0, w - catW - 16), h - top);
        _manifest.Small = true;
        _manifest.QueueRedraw();
        _jobs.Visible = _nothing && _tab == "jobs";
        _jobs.Position = new Vector2(0, top);
        _jobs.Size = new Vector2(w, h - top);
        _columns.Visible = !_needs.Visible && !_build.Visible && !earth && !_jobs.Visible;
        float cx = _nothing ? 0 : headW + 16;
        float whyH = _nothing ? 0 : Small ? 19 : 21;
        _why.Visible = !_nothing;
        _why.Position = new Vector2(cx, top);
        _why.Size = new Vector2(Mathf.Max(0, w - cx), whyH);
        _columns.Position = new Vector2(cx, top + whyH + (_nothing ? 0 : 3));
        _columns.Size = new Vector2(w - cx, h - top - whyH - (_nothing ? 0 : 3));
        _columns.Small = Small;
        _columns.QueueRedraw();
    }

    void Want(float h)
    {
        h = Mathf.Ceil(h);
        if (Mathf.Abs(h - WantH) < 1) return;
        WantH = h;
        WantChanged?.Invoke();
    }

    public void SetTab(string tab)
    {
        if (tab == _tab) return;
        _tab = tab;
        Arrange();
    }

    public void ShowNothing(IReadOnlyList<Need> needs, IReadOnlyList<DeckColumn> colony, IReadOnlyList<DeckColumn> goals, IReadOnlyList<BuildChip> build,
        IReadOnlyList<ManifestChip> catalogue, IReadOnlyList<DeckColumn> manifest, string? buildHint, IReadOnlyList<JobRow> jobs, string? overHint = null)
    {
        if (!_nothing) { _nothing = true; Arrange(); }
        Want(0);
        TabLabels(needs.Count, true);
        // the selection-gold hint when a tab sits over a selection, so it reads as "still picked", not as the tab's help
        if ((overHint != null) != _hintGold) { _hintGold = overHint != null; _tabHint.AddThemeColorOverride("font_color", _hintGold ? new Color(1f, 0.82f, 0.28f) : MetalPaint.InkFaint);
            _tabHint.MouseFilter = _hintGold ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
            _tabHint.MouseDefaultCursorShape = _hintGold ? CursorShape.PointingHand : CursorShape.Arrow; }
        _tabHint.Text = _tab switch
        {
            "build" when buildHint != null => buildHint,
            _ when overHint != null => overHint.ToUpperInvariant(),
            "needs" => "MOST URGENT FIRST · EACH ROW LIGHTS ITS NUMBER UP TOP · CLICK GOES TO THE BUILDING",
            "goals" => "WHAT EARTH PAYS MISSION SUPPORT FOR · EACH PAYS ONCE",
            "earth" => "AMBER: THE ORBITAL DEPOT · CLICK BUYS ONE DROP · GREY: THE NEXT LAUNCH'S MANIFEST · CLICK ADDS · RIGHT CLICK TAKES OFF",
            "build" => "PICK ONE · ITS KIT COMES FROM THE CARGO PAD · THE CREW CARRY IT AND BUILD IT",
            "power" => "BANDS TOP FIRST · EACH MAY DRAW THE BATTERY DOWN TO ITS FLOOR · CLICK A BUILDING: BAND UP / DOWN ON ITS CARD (PGUP / PGDN)",
            "jobs" => "1 FIRST · 2 NORMAL · 3 LAST · – NEVER · CLICK STEPS · RIGHT CLICK BACK · A HEAD SETS THE COLUMN",
            _ => "THE COLONY AT A GLANCE · HOVER THE TOP STRIP FOR MORE",
        };
        if (_tab == "needs") _needs.Show(needs);
        else if (_tab == "build") _build.Show(build);
        else if (_tab == "earth") { _catalogue.Show(catalogue); _manifest.Show(manifest); }
        else if (_tab == "jobs") _jobs.Show(jobs);
        else _columns.Show(_tab == "goals" ? goals : colony);
    }

    // the tabs stay up with a selection too, so their count is kept current either way
    void TabLabels(int needCount, bool pressed)
    {
        for (int i = 0; i < _tabs.Count; i++)
        {
            _tabs[i].SetPressedNoSignal(pressed && TabIds[i] == _tab);
            string text = TabIds[i] switch { "needs" => needCount > 0 ? $"Needs you · {needCount}" : "Needs you", _ => _tabs[i].Text };
            if (_tabs[i].Text != text) { _tabs[i].Text = text; Arrange(); }
        }
    }

    public void ShowSelection(DeckCard card, string? thumb, IReadOnlyList<DeckKey?> levers, int needCount)
    {
        if (_nothing) { _nothing = false; Arrange(); }
        TabLabels(needCount, false);
        // all of the card: the head's name and levers, or the why line over the longest column, whichever is taller
        float tabH = Small ? 21 : 23, bh = Small ? 21 : 23, line = Small ? 17 : 19, colHead = Small ? 9 : 10, whyH = Small ? 19 : 21;
        int leverRows = (Math.Min(levers.Count(k => k != null), SelectionHead.LeverPool) + 1) / 2;
        float headNeed = (Small ? 42 : 46) + leverRows * (bh + 3) + 2;
        int rows = card.Columns.Count == 0 ? 0 : card.Columns.Max(c => Math.Max(1, c.Rows.Count));
        float colNeed = whyH + 3 + colHead + 3 + rows * line + 6;
        Want(tabH + 6 + Math.Max(headNeed, colNeed));
        _head.Show(card, thumb, levers);
        if (_why.Text != card.Why) { _why.Text = card.Why; _why.TooltipText = card.Why; }
        _why.AddThemeColorOverride("font_color", card.StatusTone >= Tone.Notice ? MetalPaint.ToneInk(card.StatusTone, MetalPaint.Ink) : MetalPaint.Ink);
        _columns.Show(card.Columns);
    }
}

/// <summary>One kind in the build menu: its picture, name, its group (the header's menu), the kits on the pad as a badge, a hover, lit while placing.</summary>
/// <summary>A build menu chip. Locked: the tech map holds the kind back (drawn dim, its badge says what it needs; a click opens the map).</summary>
public sealed record BuildChip(string Kind, string Name, string Group, string? Thumb, string Badge, Tone BadgeTone, string Tip, bool Lit, bool Locked = false);

/// <summary>
/// The Build tab (the old game's build menu, in the console): the kinds grouped by their header's menu, each a chip with its picture, its name
/// and how many kits wait on the pad. A click starts placing it. A fixed pool of buttons, drawn by hand.
/// </summary>
public sealed partial class BuildGrid : Control
{
    public event Action<string>? KindPressed;
    const int Pool = 32;
    readonly List<Button> _chips = new();
    IReadOnlyList<BuildChip> _shown = Array.Empty<BuildChip>();
    readonly Dictionary<string, Texture2D?> _thumbs = new(StringComparer.Ordinal);
    readonly List<(string Title, float X, Color Swatch)> _groups = new();

    static Color Swatch(string group) => group switch
    {
        "power" => new Color(0.95f, 0.74f, 0.32f), "food" => new Color(0.56f, 0.82f, 0.45f), "air" => new Color(0.36f, 0.78f, 0.74f),
        "habitat" => new Color(0.66f, 0.70f, 0.82f), "industry" => new Color(0.86f, 0.54f, 0.38f), "water" => new Color(0.40f, 0.66f, 0.95f), _ => new Color(0.72f, 0.62f, 0.86f),
    };

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Pass;
        for (int i = 0; i < Pool; i++)
        {
            int idx = i;
            var b = new Button { Flat = true, FocusMode = FocusModeEnum.None, ClipText = true, MouseDefaultCursorShape = CursorShape.PointingHand };
            foreach (var st in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" }) b.AddThemeStyleboxOverride(st, new StyleBoxEmpty());
            b.Pressed += () => { if (idx < _shown.Count) KindPressed?.Invoke(_shown[idx].Kind); };
            b.Draw += () => DrawChip(b, idx);
            _chips.Add(b);
            AddChild(b);
        }
        Resized += () => Show(_shown);
    }

    public void Show(IReadOnlyList<BuildChip> chips)
    {
        _shown = chips;
        _groups.Clear();
        float chipH = Mathf.Min(46, (Size.Y - 18) / 2 - 3), titleH = 14, x = 0;
        int rows = Math.Max(1, (int)((Size.Y - titleH) / (chipH + 4)));
        // every group's columns fit the body's width: the chips narrow (to 84 px, the picture dropped under 120) rather than run under the right shoulder
        var groups = chips.Select(c => c.Group).Distinct().ToList();
        int allCols = groups.Sum(g => (chips.Count(c => c.Group == g) + rows - 1) / rows);
        float chipW = allCols == 0 ? 196 : Mathf.Clamp((Size.X - 14 * (groups.Count - 1) - 4 * allCols) / allCols, 84, 196);
        int i = 0;
        foreach (var group in groups)
        {
            var members = chips.Where(c => c.Group == group).ToList();
            int cols = (members.Count + rows - 1) / rows;
            _groups.Add((group.ToUpperInvariant(), x, Swatch(group)));
            for (int k = 0; k < members.Count && i < Pool; k++, i++)
            {
                var b = _chips[i];
                int col = k / rows, row = k % rows;
                b.Visible = true;
                b.Position = new Vector2(x + col * (chipW + 4), titleH + row * (chipH + 4));
                b.Size = new Vector2(chipW, chipH);
                b.TooltipText = members[k].Tip;
                b.QueueRedraw();
            }
            x += cols * (chipW + 4) + 14;
        }
        // the pool follows the chips' order: rebuild the order to match the buttons
        _shown = chips.GroupBy(c => c.Group).SelectMany(g => g).ToList();
        for (; i < Pool; i++) _chips[i].Visible = false;
        QueueRedraw();
    }

    public override void _Draw()
    {
        foreach (var (title, x, swatch) in _groups)
        {
            DrawRect(new Rect2(x, 2, 8, 8), swatch);
            MetalPaint.Text(this, MetalPaint.Caps, new Vector2(x + 13, 10), title, 9, MetalPaint.InkFaint);
        }
    }

    void DrawChip(Button b, int i)
    {
        if (i >= _shown.Count) return;
        var c = _shown[i];
        var r = new Rect2(Vector2.Zero, b.Size);
        var face = c.Lit ? new Color(0.10f, 0.24f, 0.26f) : b.IsHovered() ? new Color(0.20f, 0.22f, 0.24f) : new Color(0.13f, 0.145f, 0.16f);
        b.DrawRect(r, face);
        b.DrawRect(r, c.Lit ? MetalPaint.Teal : Swatch(c.Group) with { A = 0.55f }, false, 1f);
        b.DrawRect(new Rect2(0, 0, 3, r.Size.Y), Swatch(c.Group));
        float pic = r.Size.X < 120 ? -7 : r.Size.Y - 6;   // a narrow chip (a full menu) gives its picture's room to the name
        if (c.Thumb != null && pic > 0)
        {
            if (!_thumbs.TryGetValue(c.Thumb, out var tex)) _thumbs[c.Thumb] = tex = ResourceLoader.Exists(c.Thumb) ? GD.Load<Texture2D>(c.Thumb) : null;
            if (tex != null) b.DrawTextureRect(tex, new Rect2(6, 3, pic, pic), false, c.Locked ? new Color(1, 1, 1, 0.3f) : new Color(1, 1, 1));
        }
        float tx = 6 + pic + 7;
        string name = c.Name;
        while (name.Length > 4 && MetalPaint.Width(MetalPaint.Bold, name, 13) > r.Size.X - tx - 6) name = name[..^2] + "…";
        MetalPaint.Text(b, MetalPaint.Bold, new Vector2(tx, r.Size.Y / 2 - 2), name, 13, c.Lit ? MetalPaint.Teal : c.Locked ? MetalPaint.InkFaint : MetalPaint.Ink);
        string badge = c.Badge;
        int bs = MetalPaint.Width(MetalPaint.Face, badge, 11) > r.Size.X - tx - 6 ? 10 : 11;   // one size down before cutting it
        while (badge.Length > 4 && MetalPaint.Width(MetalPaint.Face, badge, bs) > r.Size.X - tx - 6) badge = badge[..^2] + "…";
        MetalPaint.Text(b, MetalPaint.Face, new Vector2(tx, r.Size.Y / 2 + 13), badge, bs, MetalPaint.ToneInk(c.BadgeTone, MetalPaint.InkDim));
    }
}

/// <summary>Up to four columns of label and number rows, each with a small-caps head. Drawn by hand from the words, so a refresh is a redraw.</summary>
public sealed partial class DeckColumns : Control
{
    public bool Small { get; set; }
    IReadOnlyList<DeckColumn> _cols = Array.Empty<DeckColumn>();
    readonly List<(Rect2 Rect, string Tip)> _tips = new();
    readonly List<(Rect2 Rect, string Id)> _picks = new();
    /// <summary>A row that names a building was clicked: its id.</summary>
    public event Action<string>? Picked;

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb)
            foreach (var (r, id) in _picks)
                if (r.HasPoint(mb.Position)) { Picked?.Invoke(id); AcceptEvent(); return; }
        if (e is InputEventMouseMotion mm)
        {
            var shape = _picks.Any(p => p.Rect.HasPoint(mm.Position)) ? CursorShape.PointingHand : CursorShape.Arrow;
            if (MouseDefaultCursorShape != shape) MouseDefaultCursorShape = shape;
        }
    }

    public DeckColumns() { MouseFilter = MouseFilterEnum.Pass; TooltipText = " "; }

    public void Show(IReadOnlyList<DeckColumn> cols)
    {
        _cols = cols;
        QueueRedraw();
    }

    public override string _GetTooltip(Vector2 at)
    {
        foreach (var (r, tip) in _tips) if (r.HasPoint(at)) return tip;
        return "";
    }

    public override void _Draw()
    {
        _tips.Clear();
        _picks.Clear();
        int n = Math.Max(1, _cols.Count);
        float gap = 18, w = (Size.X - gap * (n - 1)) / n;
        int size = Small ? 13 : 14, head = Small ? 9 : 10;
        float line = Small ? 17 : 19;
        int fit = (int)Math.Max(1, Math.Floor((Size.Y - head - 6) / line));
        for (int i = 0; i < _cols.Count; i++)
        {
            float x = i * (w + gap);
            if (i > 0) DrawLine(new Vector2(x - gap / 2, 2), new Vector2(x - gap / 2, Size.Y - 2), new Color(1, 1, 1, 0.07f), 1f);
            var col = _cols[i];
            // an overflowing column wraps into an empty neighbour rather than hiding rows behind "+N more"
            bool wrap = col.Rows.Count > fit && i + 1 < _cols.Count && _cols[i + 1].Rows.Count == 0;
            float y0 = head + 6;
            MetalPaint.Text(this, MetalPaint.Caps, new Vector2(x, head + 3), col.Head, head, MetalPaint.InkFaint);
            int rows = Math.Min(col.Rows.Count, wrap ? fit * 2 : fit);
            if (col.Rows.Count == 0) MetalPaint.Text(this, MetalPaint.Face, new Vector2(x, y0 + line - 4), "nothing", size, MetalPaint.InkFaint);
            for (int k = 0; k < rows; k++)
            {
                var row = col.Rows[k];
                float y = y0 + (k % fit + 1) * line;
                if (k == fit) x += w + gap;
                var ink = MetalPaint.ToneInk(row.Tone, MetalPaint.Ink);
                float rw = row.Right.Length > 0 ? MetalPaint.Width(MetalPaint.Bold, row.Right, size) : 0;
                string left = row.Left;
                float room = w - rw - 10;
                while (left.Length > 3 && MetalPaint.Width(MetalPaint.Face, left, size) > room) left = left[..^2] + "…";
                var leftInk = row.Right.Length == 0 ? (row.Tone == Tone.Calm ? MetalPaint.Ink : ink) : MetalPaint.InkDim.Lerp(ink, row.Tone == Tone.Calm ? 0.15f : 0.6f);
                MetalPaint.Text(this, MetalPaint.Face, new Vector2(x, y - 4), left, size, leftInk);
                if (row.Right.Length > 0) MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x + w - rw, y - 4), row.Right, size, ink);
                if (row.Tip.Length > 0 || left != row.Left) _tips.Add((new Rect2(x, y - line, w, line), row.Tip.Length > 0 ? row.Tip : row.Left));
                if (row.Pick != null) _picks.Add((new Rect2(x, y - line, w, line), row.Pick));
            }
            if (col.Rows.Count > rows)
            {
                string more = $"+{col.Rows.Count - rows} more";
                MetalPaint.Text(this, MetalPaint.Face, new Vector2(x + w - MetalPaint.Width(MetalPaint.Face, more, 11), head + 3), more, 11, MetalPaint.InkFaint);
                _tips.Add((new Rect2(x, 0, w, head + 6), string.Join("\n", col.Rows.Skip(rows).Select(r => r.Right.Length > 0 ? $"{r.Left}: {r.Right}" : r.Left))));
            }
            if (wrap) i++;   // the neighbour's room is used: skip its (empty) column
        }
    }
}

/// <summary>
/// The Needs you tab: the rows in two columns, most urgent first, each a dot in its tone, its title and its detail. A fixed pool of rows;
/// a click on a row with a building selects it. The rest is "+N more".
/// </summary>
public sealed partial class NeedsList : Control
{
    public event Action<string>? NeedPressed;
    public bool Small { get; set; }
    const int Pool = 12;
    readonly List<Button> _rows = new();
    readonly List<(Color Dot, string Title, string Detail, string? Id, int Lines, string? Verb)> _shown = new();
    readonly Label _more = new() { MouseFilter = MouseFilterEnum.Ignore, HorizontalAlignment = HorizontalAlignment.Right };
    readonly Label _calm = new() { MouseFilter = MouseFilterEnum.Ignore, Text = "Nothing needs you right now. HALE-9 watches the rest." };

    public override void _Ready()
    {
        for (int i = 0; i < Pool; i++)
        {
            int idx = i;
            var b = new Button { Flat = true, FocusMode = FocusModeEnum.None, ClipText = true, Alignment = HorizontalAlignment.Left };
            b.AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
            b.AddThemeStyleboxOverride("disabled", new StyleBoxEmpty());
            b.Pressed += () => { if (idx < _shown.Count && _shown[idx].Id is { } id) NeedPressed?.Invoke(id); };   // a hint's id is "press:" + its press
            b.Draw += () => DrawRow(b, idx);
            _rows.Add(b);
            AddChild(b);
        }
        _more.AddThemeFontSizeOverride("font_size", 11);
        _more.AddThemeColorOverride("font_color", MetalPaint.InkFaint);
        AddChild(_more);
        _calm.AddThemeColorOverride("font_color", MetalPaint.InkDim);
        _calm.AddThemeFontSizeOverride("font_size", 14);
        AddChild(_calm);
        Resized += () => Show(_last);
    }

    IReadOnlyList<Need> _last = Array.Empty<Need>();

    public void Show(IReadOnlyList<Need> needs)
    {
        _last = needs;
        float line = Small ? 19 : 21;
        int perCol = Math.Max(1, (int)Math.Floor(Size.Y / line));
        int fit = Math.Min(Pool, perCol * 2);
        int shown = Math.Min(needs.Count, needs.Count > fit ? fit - 1 : fit);
        _shown.Clear();
        float colW = (Size.X - 20) / 2;
        // one column (every row fits down the left, its second lines counted): rows use the whole width; else two columns, or a row
        // packed into the second column would sit under a full-width row of the first
        int fullLines = 0;
        for (int i = 0; i < shown; i++) fullLines += perCol > 1 && !DetailFits(needs[i], Size.X) ? 2 : 1;
        float rowW = fullLines <= perCol && needs.Count <= shown ? Size.X : colW;
        // greedy packing: a row whose detail does not fit on its line takes a second line (never cut a fix text), then the next column
        int col = 0, used = 0;
        for (int i = 0; i < _rows.Count; i++)
        {
            var b = _rows[i];
            b.Visible = i < shown;
            if (i >= shown) continue;
            var n = needs[i];
            int lines = perCol > 1 && !DetailFits(n, rowW) ? 2 : 1;
            if (used + lines > perCol) { col++; used = 0; }
            if (col > 1) { b.Visible = false; shown = i; continue; }
            string? id = n.Press != null && n.Verb != null ? "press:" + n.Press : n.BuildingId;
            _shown.Add((MetalPaint.ToneInk(n.Tone, MetalPaint.InkDim), n.Title, n.Detail, id, lines, n.Press != null ? n.Verb : null));
            b.Position = new Vector2(col * (colW + 20), used * line);
            b.Size = new Vector2(rowW, line * lines);
            used += lines;
            b.Disabled = id == null;
            b.MouseDefaultCursorShape = id != null ? CursorShape.PointingHand : CursorShape.Arrow;
            b.TooltipText = (n.Detail.Length > 0 ? $"{n.Title}: {n.Detail}" : n.Title) + (n.Press != null && n.Verb != null ? $"\nClick: {n.Verb}" : "");
            b.QueueRedraw();
        }
        _more.Visible = needs.Count > shown;
        _more.Text = $"+{needs.Count - shown} more";
        _more.Position = new Vector2(colW + 20, (perCol - 1) * line + 2);
        _more.Size = new Vector2(colW, line);
        _calm.Visible = needs.Count == 0;
        _calm.Position = new Vector2(0, 2);
        _calm.Size = new Vector2(Size.X, line);
    }

    float TextSize => Small ? 13 : 14;

    float ChipW(string verb) => MetalPaint.Width(MetalPaint.Bold, "▸ " + verb, (int)TextSize - 2) + 14;

    bool DetailFits(Need n, float rowW)
    {
        if (n.Detail.Length == 0) return true;
        float x = 16 + MetalPaint.Width(MetalPaint.Bold, n.Title, (int)TextSize);
        float chip = n.Press != null && n.Verb != null ? ChipW(n.Verb) + 8 : 0;
        return MetalPaint.Width(MetalPaint.Face, "  " + n.Detail, (int)TextSize - 1) <= rowW - x - 4 - chip;
    }

    void DrawRow(Button b, int i)
    {
        if (i >= _shown.Count) return;
        var (dot, title, detail, id, lines, verb) = _shown[i];
        float line = b.Size.Y / lines, size = TextSize;
        if (b.IsHovered() && id != null) b.DrawRect(new Rect2(Vector2.Zero, b.Size), new Color(1, 1, 1, 0.05f));
        b.DrawCircle(new Vector2(6, line / 2), 3.5f, dot);
        // a hint's button: its verb in a teal chip at the row's right end (the whole row presses it)
        float chip = 0;
        if (verb != null)
        {
            chip = ChipW(verb) + 8;
            var r = new Rect2(b.Size.X - chip + 6, 2, chip - 8, line - 4);
            b.DrawRect(r, MetalPaint.Teal with { A = b.IsHovered() ? 0.30f : 0.16f });
            b.DrawRect(r, MetalPaint.Teal with { A = 0.7f }, false, 1);
            MetalPaint.Text(b, MetalPaint.Bold, new Vector2(r.Position.X + 6, line / 2 + (size - 2) * 0.36f), "▸ " + verb, (int)size - 2, MetalPaint.Ink);
        }
        float x = MetalPaint.Text(b, MetalPaint.Bold, new Vector2(16, line / 2 + size * 0.36f), title, (int)size, MetalPaint.Ink);
        if (detail.Length == 0) return;
        int fs = (int)size - 1;
        float room = b.Size.X - x - 4 - chip;
        string d = "  " + detail, rest = "";
        if (lines > 1 && MetalPaint.Width(MetalPaint.Face, d, fs) > room)
        {
            // break at the last space that fits on the first line; the rest goes under the title
            int cut = d.Length;
            while (cut > 3 && (d[cut - 1] != ' ' || MetalPaint.Width(MetalPaint.Face, d[..cut], fs) > room)) cut--;
            if (cut <= 3) cut = d.Length;
            rest = d[cut..].TrimStart();
            d = d[..cut];
        }
        while (d.Length > 4 && MetalPaint.Width(MetalPaint.Face, d, fs) > room) d = d[..^2] + "…";
        MetalPaint.Text(b, MetalPaint.Face, new Vector2(x, line / 2 + size * 0.36f), d, fs, MetalPaint.InkDim);
        if (rest.Length == 0) return;
        float room2 = b.Size.X - 16 - 4;
        while (rest.Length > 4 && MetalPaint.Width(MetalPaint.Face, rest, fs) > room2) rest = rest[..^2] + "…";
        MetalPaint.Text(b, MetalPaint.Face, new Vector2(16, line * 1.5f + size * 0.36f), rest, fs, MetalPaint.InkDim);
    }
}

/// <summary>The selection's head: a picture in a recessed well, the name, what it is, its state in a pill, and the lever buttons.</summary>
public sealed partial class SelectionHead : Control
{
    public event Action<string>? KeyPressed;
    public bool Small { get; set; }
    DeckCard? _card;
    Texture2D? _thumb;
    string? _thumbPath;
    public const int LeverPool = 6;
    readonly List<Button> _levers = new();
    readonly List<string> _leverIds = new();

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Pass;
        for (int i = 0; i < LeverPool; i++)
        {
            int idx = i;
            var b = new Button { FocusMode = FocusModeEnum.None, Visible = false, ToggleMode = true };
            b.AddThemeFontSizeOverride("font_size", 12);
            b.Pressed += () => { if (idx < _leverIds.Count) KeyPressed?.Invoke(_leverIds[idx]); };
            _levers.Add(b);
            AddChild(b);
        }
    }

    public void Show(DeckCard card, string? thumb, IReadOnlyList<DeckKey?> levers)
    {
        _card = card;
        if (thumb != _thumbPath)
        {
            _thumbPath = thumb;
            _thumb = thumb != null && ResourceLoader.Exists(thumb) ? GD.Load<Texture2D>(thumb) : null;
        }
        // the levers: two rows of two beside the picture, against the bottom
        float pic = Pic, x0 = pic + 12, bh = Small ? 21 : 23;
        float bw = Mathf.Floor((Size.X - x0 - 4) / 2);
        _leverIds.Clear();
        int shown = 0, count = levers.Count(k => k != null), rows = (Math.Min(count, _levers.Count) + 1) / 2;
        foreach (var k in levers)
        {
            if (k == null || shown >= _levers.Count) continue;
            var b = _levers[shown];
            _leverIds.Add(k.Id);
            b.Visible = true;
            b.Text = k.Label;
            b.Disabled = !k.Enabled;
            b.TooltipText = k.Tip;
            b.ButtonPressed = k.Lit;
            int row = shown / 2, col = shown % 2;
            b.Position = new Vector2(x0 + col * (bw + 4), Size.Y - (rows - row) * (bh + 3) + 3);
            b.Size = new Vector2(bw, bh);
            shown++;
        }
        for (int i = shown; i < _levers.Count; i++) _levers[i].Visible = false;
        QueueRedraw();
    }

    float Pic => Mathf.Min(Size.Y - 4, Small ? 84 : 104);

    public override void _Draw()
    {
        if (_card == null) return;
        float pic = Pic;
        var well = new Rect2(0, 2, pic, pic);
        MetalPaint.Inset(this, well, new Color(0.04f, 0.05f, 0.06f, 0.98f), null, 4f);
        if (_thumb != null)
        {
            var ts = _thumb.GetSize();
            float s = Mathf.Min((pic - 8) / ts.X, (pic - 8) / ts.Y);
            var sz = ts * s;
            DrawTextureRect(_thumb, new Rect2(well.GetCenter() - sz / 2, sz), false);
        }
        else
        {
            var c = well.GetCenter();
            DrawCircle(c + new Vector2(0, -pic * 0.12f), pic * 0.13f, MetalPaint.InkDim);
            DrawCircle(c + new Vector2(0, pic * 0.22f), pic * 0.22f, MetalPaint.InkDim);
            DrawRect(new Rect2(well.Position.X + 4, c.Y + pic * 0.34f, pic - 8, pic * 0.16f - 4), new Color(0.04f, 0.05f, 0.06f, 0.98f));
        }
        var dot = MetalPaint.ToneInk(_card.StatusTone, MetalPaint.Green);
        DrawCircle(new Vector2(pic - 7, 9), 3.5f, dot);
        float x = pic + 12, size = Small ? 17 : 19;
        string title = _card.Title;
        float room = Size.X - x - 4;
        while (title.Length > 4 && MetalPaint.Width(MetalPaint.Bold, title, (int)size) > room) title = title[..^2] + "…";
        MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x, size + 1), title, (int)size, MetalPaint.Ink);
        float sx = MetalPaint.Text(this, MetalPaint.Face, new Vector2(x, size + 17), _card.Sub, 12, MetalPaint.InkDim);
        // the state pill, after what it is
        int ps = 11;
        float pw = MetalPaint.Width(MetalPaint.Face, _card.Status, ps) + 16, py = size + 4;
        x = sx + 8;
        var pill = new Rect2(x, py, pw, 17);
        DrawRect(pill, dot with { A = 0.16f });
        DrawRect(pill, dot with { A = 0.7f }, false, 1f);
        MetalPaint.Text(this, MetalPaint.Face, new Vector2(x + 8, py + 13), _card.Status, ps, dot.Lightened(0.2f));
    }
}

/// <summary>A line Mission Support can buy: its name, its price, how many are on the manifest, whether the account can pay for one more.</summary>
public sealed record ManifestChip(string Item, string Label, string Price, int Count, bool Afford, string Tip, bool Depot = false, int Left = 0);

/// <summary>
/// The Earth tab's catalogue: small chips in rows, each a line Mission Support buys. A click adds one to the manifest ("manifest:+ITEM"),
/// a right click takes one off ("manifest:-ITEM"). A fixed pool of buttons, drawn by hand.
/// </summary>
public sealed partial class ManifestGrid : Control
{
    public event Action<string>? ItemPressed;
    const int Pool = 28;
    readonly List<Button> _chips = new();
    IReadOnlyList<ManifestChip> _shown = Array.Empty<ManifestChip>();

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Pass;
        for (int i = 0; i < Pool; i++)
        {
            int idx = i;
            var b = new Button { Flat = true, FocusMode = FocusModeEnum.None, ClipText = true, MouseDefaultCursorShape = CursorShape.PointingHand,
                ButtonMask = MouseButtonMask.Left | MouseButtonMask.Right };
            foreach (var st in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" }) b.AddThemeStyleboxOverride(st, new StyleBoxEmpty());
            b.GuiInput += e =>
            {
                if (e is InputEventMouseButton mb && mb.Pressed && idx < _shown.Count && mb.ButtonIndex is MouseButton.Left or MouseButton.Right)
                {
                    ItemPressed?.Invoke((mb.ButtonIndex == MouseButton.Right ? "-" : "+") + _shown[idx].Item);
                    b.AcceptEvent();
                }
            };
            b.Draw += () => DrawChip(b, idx);
            _chips.Add(b);
            AddChild(b);
        }
        Resized += () => Show(_shown);
    }

    public void Show(IReadOnlyList<ManifestChip> chips)
    {
        _shown = chips;
        int rows = Math.Max(1, (int)(Size.Y / 24f)), cols = Math.Max(1, (chips.Count + rows - 1) / rows);
        float chipW = (Size.X - (cols - 1) * 4) / cols, chipH = Mathf.Min(24, Size.Y / rows) - 3;
        for (int i = 0; i < Pool; i++)
        {
            var b = _chips[i];
            b.Visible = i < chips.Count;
            if (!b.Visible) continue;
            int col = i / rows, row = i % rows;
            b.Position = new Vector2(col * (chipW + 4), row * (chipH + 3));
            b.Size = new Vector2(chipW, chipH);
            b.TooltipText = chips[i].Tip;
            b.QueueRedraw();
        }
    }

    void DrawChip(Button b, int i)
    {
        if (i >= _shown.Count) return;
        var c = _shown[i];
        var r = new Rect2(Vector2.Zero, b.Size);
        if (c.Depot)
        {
            // a depot line: amber, what is left, the price of one drop; dim when the depot has none left
            bool any = c.Left > 0;
            b.DrawRect(r, b.IsHovered() && any ? new Color(0.24f, 0.19f, 0.10f) : new Color(0.16f, 0.13f, 0.08f));
            b.DrawRect(r, any ? MetalPaint.Amber with { A = 0.75f } : new Color(1, 1, 1, 0.10f), false, 1f);
            float yd = r.Size.Y / 2 + 4;
            float pwd = MetalPaint.Width(MetalPaint.Bold, c.Price, 11);
            string named = $"{c.Left}× {c.Label}";
            while (named.Length > 4 && MetalPaint.Width(MetalPaint.Face, named, 12) > r.Size.X - pwd - 14) named = named[..^2] + "…";
            MetalPaint.Text(b, MetalPaint.Face, new Vector2(5, yd), named, 12, any ? MetalPaint.Ink : MetalPaint.InkFaint);
            MetalPaint.Text(b, MetalPaint.Bold, new Vector2(r.Size.X - pwd - 5, yd), c.Price, 11, any && c.Afford ? MetalPaint.Amber : MetalPaint.InkFaint);
            return;
        }
        bool lit = c.Count > 0;
        b.DrawRect(r, lit ? new Color(0.10f, 0.24f, 0.26f) : b.IsHovered() ? new Color(0.20f, 0.22f, 0.24f) : new Color(0.13f, 0.145f, 0.16f));
        b.DrawRect(r, lit ? MetalPaint.Teal : new Color(1, 1, 1, 0.12f), false, 1f);
        float y = r.Size.Y / 2 + 4;
        float pw = MetalPaint.Width(MetalPaint.Bold, c.Price, 11);
        string name = (lit ? $"{c.Count}× " : "") + c.Label;
        while (name.Length > 4 && MetalPaint.Width(MetalPaint.Face, name, 12) > r.Size.X - pw - 14) name = name[..^2] + "…";
        MetalPaint.Text(b, MetalPaint.Face, new Vector2(5, y), name, 12, lit ? MetalPaint.Teal : MetalPaint.Ink);
        MetalPaint.Text(b, MetalPaint.Bold, new Vector2(r.Size.X - pw - 5, y), c.Price, 11, c.Afford ? MetalPaint.InkDim : MetalPaint.InkFaint);
    }
}

using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>
/// The console's centre body: with nothing selected the tabs (Colony, Power, Goals, Earth...); with a selection its head (picture, name, state, the
/// lever buttons) and its why line over three columns. A fixed pool of labels and buttons: a refresh sets words, it never builds rows.
/// </summary>
public sealed partial class DeckBody : Control
{
    public event Action<string>? TabPressed;
    public event Action<string>? NeedPressed;
    public event Action<string>? KeyPressed;
    /// <summary>The height the content asks for changed (a card with more rows or levers): the deck sizes itself to it.</summary>
    public event Action? WantChanged;

    /// <summary>The body height the shown content needs to show all of it; 0 for the Colony tab, which stays low: it is the one left open.</summary>
    public float WantH { get; private set; }
    /// <summary>The tallest the deck lets the body get in this window.</summary>
    public float MaxH { get; set; } = 200;
    string _wantFor = "";   // the tab WantH was asked for: while it stays open the deck only grows, so a row that comes and goes never makes it jump

    public bool Small { get; set; }

    readonly List<Button> _tabs = new();
    readonly Label _tabHint = Hint("");
    readonly Button _goalsChip = Chip("Earth's goals (G), and what there is to spend"), _labChip = Chip("The science lab's job and its time left: click for the tech map (K)");
    readonly BuildMenu _build = new();
    readonly EarthList _catalogue = new();
    readonly DeckColumns _manifest = new();
    readonly WorkGrid _jobs = new();
    readonly StaffList _staff = new();
    readonly PowerPanel _power = new();
    readonly DeckColumns _columns = new();
    readonly SelectionHead _head = new();
    readonly Label _why = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart, MaxLinesVisible = 2, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, MouseFilter = MouseFilterEnum.Stop };
    float _whyH = 21;   // the why line's height: one line or two
    string _tab = "colony";
    bool _nothing = true;
    bool _hintGold;
    static readonly string[] TabIds = { "colony", "power", "goals", "earth", "build", "workers", "jobs", "log" };

    public string Tab => _tab;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Pass;
        foreach (var (id, label) in new[] { ("colony", "Colony"), ("power", "Power"), ("goals", "Goals"), ("earth", "Earth"), ("build", "Build"), ("workers", "Workers"), ("jobs", "Jobs"), ("log", "Log") })
        {
            var b = new Button { Text = label, ToggleMode = true, FocusMode = FocusModeEnum.None };
            string tab = id;
            b.Pressed += () => TabPressed?.Invoke(tab);
            foreach (var (state, fill) in new[] { ("normal", Colors.Transparent), ("disabled", Colors.Transparent), ("focus", Colors.Transparent),
                ("hover", new Color(1, 1, 1, 0.07f)), ("pressed", new Color(0.12f, 0.34f, 0.36f)), ("hover_pressed", new Color(0.14f, 0.39f, 0.41f)) })
            {
                var box = new StyleBoxFlat { BgColor = fill, AntiAliasing = true };
                box.SetCornerRadiusAll(12);
                b.AddThemeStyleboxOverride(state, box);
            }
            b.AddThemeColorOverride("font_color", MetalPaint.InkDim);
            b.AddThemeColorOverride("font_pressed_color", Colors.White);
            _tabs.Add(b);
            AddChild(b);
        }
        _tabHint.HorizontalAlignment = HorizontalAlignment.Right;
        // gold (a tab over a selection): a click on the line brings the picked thing's card back
        _tabHint.GuiInput += e => { if (_hintGold && e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) { KeyPressed?.Invoke("card"); _tabHint.AcceptEvent(); } };
        AddChild(_tabHint);
        _goalsChip.Pressed += () => TabPressed?.Invoke("goals");
        _labChip.Pressed += () => KeyPressed?.Invoke("tech");
        _labChip.AddThemeColorOverride("font_color", MetalPaint.Amber);
        AddChild(_goalsChip);
        AddChild(_labChip);
        AddChild(_build);
        _build.KindPressed += kind => KeyPressed?.Invoke("place:" + kind);
        AddChild(_catalogue);
        _catalogue.ItemPressed += id => KeyPressed?.Invoke("manifest:" + id);
        AddChild(_manifest);
        AddChild(_jobs);
        _jobs.Pressed += id => KeyPressed?.Invoke(id);
        AddChild(_staff);
        _staff.Pressed += id => KeyPressed?.Invoke(id);
        AddChild(_power);
        _power.Picked += id => NeedPressed?.Invoke(id);
        _power.KeyPressed += id => KeyPressed?.Invoke(id);
        AddChild(_columns);
        _columns.Picked += id => NeedPressed?.Invoke(id);
        _columns.KeyPressed += id => KeyPressed?.Invoke(id);
        AddChild(_head);
        _head.KeyPressed += id => KeyPressed?.Invoke(id);
        _why.AddThemeFontSizeOverride("font_size", 14);
        _why.AddThemeConstantOverride("line_spacing", -1);
        AddChild(_why);
        Resized += Arrange;
    }

    static Button Chip(string tip)
    {
        var b = new Button { FocusMode = FocusModeEnum.None, TooltipText = tip };
        b.AddThemeFontSizeOverride("font_size", 13);
        b.ClipText = true; b.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        return b;
    }

    /// <summary>The right end of the tab row: the goals met with the money in the account, and the lab's job.</summary>
    public void Chips(string goals, string? lab)
    {
        if (_goalsChip.Text == goals && (_labChip.Visible ? _labChip.Text : null) == lab) return;
        (_goalsChip.Text, _labChip.Text, _labChip.Visible) = (goals, lab ?? "", lab != null);
        Arrange();
    }

    static Label Hint(string text)
    {
        var l = new Label { Text = text, MouseFilter = MouseFilterEnum.Ignore };
        l.AddThemeFontSizeOverride("font_size", 13);
        l.AddThemeColorOverride("font_color", MetalPaint.InkFaint);
        l.ClipText = true;
        l.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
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
            x += tw + 1;
        }
        _trackW = x - 1;
        QueueRedraw();
        float right = w;
        foreach (var chip in new[] { _goalsChip, _labChip })
        {
            if (!chip.Visible) continue;
            float cw = Mathf.Min(MetalPaint.Width(MetalPaint.Face, chip.Text, 13) + 18, Mathf.Max(60, right - x - 6));   // a long lab job in a small window ends in dots
            right -= cw;
            chip.Position = new Vector2(right, 0);
            chip.Size = new Vector2(cw, tabH);
            right -= 4;
        }
        float hintW = Mathf.Max(0, right - x - 16);
        _tabHint.Visible = hintW >= 120;   // half a sentence helps nobody
        _tabHint.Position = new Vector2(x + 10, 2);
        _tabHint.Size = new Vector2(hintW, tabH - 2);
        float top = tabH + 6;
        float headW = _nothing ? 0 : Mathf.Clamp(w * 0.31f, 240, 360);
        _head.Visible = !_nothing;
        _head.Position = new Vector2(0, top);
        _head.Size = new Vector2(headW, h - top);
        _head.Small = Small;
        _build.Visible = _nothing && _tab == "build";
        _build.Position = new Vector2(0, top);
        _build.Size = new Vector2(w, h - top);
        bool earth = _nothing && _tab == "earth";
        float catW = Mathf.Floor(w * EarthShare);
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
        _staff.Visible = _nothing && _tab == "workers";
        _staff.Position = new Vector2(0, top);
        _staff.Size = new Vector2(w, h - top);
        _power.Visible = _nothing && _tab == "power";
        _power.Small = Small;
        _power.Position = new Vector2(0, top);
        _power.Size = new Vector2(w, h - top);
        _columns.Visible = !_power.Visible && !_build.Visible && !earth && !_jobs.Visible && !_staff.Visible;
        float cx = _nothing ? 0 : headW + 16;
        float whyH = _nothing ? 0 : _whyH;
        _why.Visible = !_nothing;
        _why.Position = new Vector2(cx, top);
        _why.Size = new Vector2(Mathf.Max(0, w - cx), whyH);
        _columns.Position = new Vector2(cx, top + whyH + (_nothing ? 0 : 3));
        _columns.Size = new Vector2(w - cx, h - top - whyH - (_nothing ? 0 : 3));
        _columns.Small = Small;
        _columns.QueueRedraw();
    }

    const float EarthShare = 0.58f;
    float _trackW;

    /// <summary>The groove the tabs sit in.</summary>
    public override void _Draw()
    {
        float tabH = Small ? 21 : 23;
        MetalPaint.Pill(this, new Rect2(-2, -2, _trackW + 4, tabH + 4), new Color(0.025f, 0.03f, 0.038f), new Color(1, 1, 1, 0.10f));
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

    public void ShowNothing(IReadOnlyList<DeckColumn> colony, IReadOnlyList<DeckColumn> goals, IReadOnlyList<BuildChip> build,
        IReadOnlyList<ManifestChip> catalogue, IReadOnlyList<DeckColumn> manifest, PlacingNow? placing, IReadOnlyList<JobRow> jobs, IReadOnlyList<WorkRow> work, (string, Tone) hands, string? overHint = null, PowerCard? power = null)
    {
        if (!_nothing) { _nothing = true; Arrange(); }
        TabLabels(true);
        // the selection-gold hint when a tab sits over a selection, so it reads as "still picked", not as the tab's help
        if ((overHint != null) != _hintGold) { _hintGold = overHint != null; _tabHint.AddThemeColorOverride("font_color", _hintGold ? new Color(1f, 0.82f, 0.28f) : MetalPaint.InkFaint);
            _tabHint.MouseFilter = _hintGold ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
            _tabHint.MouseDefaultCursorShape = _hintGold ? CursorShape.PointingHand : CursorShape.Arrow; }
        SetHint(_tab switch
        {
            _ when overHint != null => overHint,
            "goals" => "What Earth pays for, one at a time. Each pays once.",
            "earth" => "Click buys. On the next launch, right click takes one off.",
            "build" => placing != null ? "" : "Click one, then click the ground. The crew do the rest.",
            "power" => "Click a building for its card: there it moves up or down.",
            "workers" => "Set how many work where. The colony picks who, and they stay.",
            "log" => "What happened here, newest first. A line with a photo opens it.",
            "jobs" => "Click a word to change it. Click a heading to change everyone.",
            _ => "Hover the numbers up top for more.",
        });
        float w = Size.X, tabTop = (Small ? 21 : 23) + 6;
        if (_tab == "build") _build.Show(build, placing);
        else if (_tab == "earth") { _catalogue.Show(catalogue); _manifest.Show(manifest); }
        else if (_tab == "jobs") _jobs.Show(jobs);
        else if (_tab == "workers") _staff.Show(work, hands);
        else if (_tab == "power" && power != null) _power.Show(power);
        else _columns.Show(_tab == "goals" ? goals : colony);
        float room = MaxH - tabTop, want = _tab switch
        {
            "build" => _build.WantFor(w, room),
            "earth" => Math.Max(_catalogue.WantFor(Mathf.Floor(w * EarthShare)), _manifest.WantFor(manifest, w - Mathf.Floor(w * EarthShare) - 16)),
            "jobs" => _jobs.WantFor(jobs.Count),
            "workers" => _staff.WantFor(work.Count),
            "goals" => _columns.WantFor(goals, w),
            "power" => power != null ? _power.WantFor(power, w, room) : 0,
            "log" => _columns.WantFor(colony, w),
            _ => Small ? _columns.WantFor(new[] { new DeckColumn("", Enumerable.Repeat(new DeckRow("x", "0"), 4).ToList()) }, w) : 0,   // a small window: four rows of the colony, not three
        };
        want = want <= 0 ? 0 : Math.Min(want, room) + tabTop;
        string key = _tab + (placing != null ? ":placing" : "") + (_tab == "earth" ? _catalogue.Shelf : "") + (int)w;
        if (key == _wantFor) want = Math.Max(want, Math.Min(WantH, MaxH));
        _wantFor = key;
        Want(want);
    }

    void SetHint(string text)
    {
        if (_tabHint.Text == text) return;
        _tabHint.Text = text;
        _tabHint.TooltipText = text;
    }

    void TabLabels(bool pressed)
    {
        for (int i = 0; i < _tabs.Count; i++) _tabs[i].SetPressedNoSignal(pressed && TabIds[i] == _tab);
    }

    public void ShowSelection(DeckCard card, string? thumb, IReadOnlyList<DeckKey?> levers, string hint, Texture2D? face = null)
    {
        if (_nothing) { _nothing = false; Arrange(); }
        TabLabels(false);
        _wantFor = "";
        if (_hintGold) { _hintGold = false; _tabHint.AddThemeColorOverride("font_color", MetalPaint.InkFaint); _tabHint.MouseDefaultCursorShape = CursorShape.Arrow; }
        SetHint(hint);
        // all of the card: the head's name and levers, or the why line over the longest column, whichever is taller
        float tabH = Small ? 21 : 23, whyH = MetalPaint.Wrap(MetalPaint.Face, card.Why, 14, _columns.Size.X, 2).Count > 1 ? 38 : Small ? 19 : 21;
        if (whyH != _whyH) { _whyH = whyH; Arrange(); }
        Want(tabH + 6 + Math.Max(_head.WantFor(levers.Count(k => k != null)), whyH + 3 + _columns.WantFor(card.Columns, _columns.Size.X)));
        _head.Show(card, thumb, levers, face);
        if (_why.Text != card.Why) { _why.Text = card.Why; _why.TooltipText = MetalPaint.Tip(card.Why); }
        _why.AddThemeColorOverride("font_color", card.StatusTone >= Tone.Notice ? MetalPaint.ToneInk(card.StatusTone, MetalPaint.Ink) : MetalPaint.Ink);
        _columns.Show(card.Columns);
    }
}

/// <summary>Columns of label and number rows, each under a small head. A long column splits in two where there is width for it, and a line of
/// plain words wraps, so the deck can grow to show every row. Drawn by hand from the words, so a refresh is a redraw.</summary>
public sealed partial class DeckColumns : Control
{
    public bool Small { get; set; }
    IReadOnlyList<DeckColumn> _cols = Array.Empty<DeckColumn>();
    readonly List<(Rect2 Rect, string Tip)> _tips = new();
    readonly List<(Rect2 Rect, string Id)> _picks = new();
    /// <summary>A row that names a building was clicked: its id.</summary>
    public event Action<string>? Picked;
    /// <summary>A small key on a row was pressed: its id.</summary>
    public event Action<string>? KeyPressed;
    readonly List<(Rect2 Rect, RowKey Key)> _keys = new();
    Vector2 _mouse = new(-1, -1);

    const float Gap = 18, HeadH = 17;
    const int MostWrap = 3;
    int FontSize => Small ? 13 : 14;
    float Line => Small ? 18 : 20;

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb)
        {
            foreach (var (r, k) in _keys)
                if (r.HasPoint(mb.Position)) { if (k.Enabled) KeyPressed?.Invoke(k.Id); AcceptEvent(); return; }
            foreach (var (r, id) in _picks)
                if (r.HasPoint(mb.Position)) { Picked?.Invoke(id); AcceptEvent(); return; }
        }
        if (e is InputEventMouseMotion mm)
        {
            _mouse = mm.Position;
            if (_keys.Count > 0) QueueRedraw();
            var shape = _picks.Any(p => p.Rect.HasPoint(mm.Position)) || _keys.Any(k => k.Key.Enabled && k.Rect.HasPoint(mm.Position)) ? CursorShape.PointingHand : CursorShape.Arrow;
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
        foreach (var (r, k) in _keys) if (r.HasPoint(at)) return MetalPaint.Tip(k.Tip);
        foreach (var (r, tip) in _tips) if (r.HasPoint(at)) return MetalPaint.Tip(tip);
        return "";
    }

    /// <summary>One drawn column: a stretch of a column's rows; Next: it carries on the one before.</summary>
    readonly record struct Strip(DeckColumn Col, int From, int To, bool Next);

    /// <summary>A row on its lines, what stands at the left and at the right of each: plain words up to three lines; the words beside a
    /// number up to two; and where the value leaves no room for the words' longest one (a sentence, a narrow column), the words on a line of
    /// their own and the value under them.</summary>
    List<(string Left, string Right)> Lay(DeckRow row, float w)
    {
        if (row.Right.Length == 0) return MetalPaint.Wrap(MetalPaint.Face, row.Left, FontSize, w, MostWrap).Select(l => (l, "")).ToList();
        float room = w - MetalPaint.Width(MetalPaint.Bold, row.Right, FontSize) - 10;
        if (row.Left.Split(' ').All(word => MetalPaint.Width(MetalPaint.Face, word, FontSize) <= room))
            return MetalPaint.Wrap(MetalPaint.Face, row.Left, FontSize, room, 2).Select((l, i) => (l, i == 0 ? row.Right : "")).ToList();
        var lines = new List<(string, string)> { (MetalPaint.Fit(MetalPaint.Face, row.Left, FontSize, w), "") };
        lines.AddRange(MetalPaint.Wrap(MetalPaint.Bold, row.Right, FontSize, w, MostWrap).Select(r => ("", r)));
        return lines;
    }

    int LinesOf(DeckRow row, float w) => w < 40 ? 1 : row.Keys != null ? NamedAbove(row, w) ? 2 : 1 : Lay(row, w).Count;

    /// <summary>A keyed row with a name and no room for it beside its keys: the name takes the line above them.</summary>
    static bool NamedAbove(DeckRow row, float w) => row.Keys != null && row.Left.Length > 0 && w - RowKeys.Width - 6 <= 40;

    int LinesOf(Strip st, float w)
    {
        int n = 0;
        for (int k = st.From; k < st.To; k++) n += LinesOf(st.Col.Rows[k], w);
        return Math.Max(1, n);
    }

    /// <summary>The columns to draw at a width: whole ones, then the longest halved while it is far longer than the rest and there is width.</summary>
    static List<Strip> Strips(IReadOnlyList<DeckColumn> cols, float width)
    {
        var list = cols.Select(c => new Strip(c, 0, c.Rows.Count, false)).ToList();
        while (list.Count > 0 && (width - Gap * list.Count) / (list.Count + 1) is var w && w >= (list.Max(x => x.To - x.From) > 12 ? 145 : 165))
        {
            int at = 0;
            for (int i = 1; i < list.Count; i++) if (list[i].To - list[i].From > list[at].To - list[at].From) at = i;
            int rows = list[at].To - list[at].From, next = list.Where((_, i) => i != at).Select(x => x.To - x.From).DefaultIfEmpty(0).Max();
            if (rows <= 6 || rows <= next + 2) break;
            int mid = list[at].From + (rows + 1) / 2;
            var tail = new Strip(list[at].Col, mid, list[at].To, true);
            list[at] = list[at] with { To = mid };
            list.Insert(at + 1, tail);
        }
        return list;
    }

    /// <summary>The strips' widths: even, but a column with the worker number's keys is never narrower than they are.</summary>
    static float[] Widths(List<Strip> strips, float width)
    {
        float room = width - Gap * (strips.Count - 1), even = room / Math.Max(1, strips.Count);
        var keyed = strips.Select(st => even < RowKeys.Width && st.Col.Rows.Any(r => r.Keys != null)).ToArray();
        int wide = keyed.Count(k => k);
        float rest = wide == 0 || wide == strips.Count ? even : (room - wide * RowKeys.Width) / (strips.Count - wide);
        return keyed.Select(k => k ? RowKeys.Width : rest).ToArray();
    }

    /// <summary>The height that shows every row of these columns at a width.</summary>
    public float WantFor(IReadOnlyList<DeckColumn> cols, float width)
    {
        var strips = Strips(cols, width);
        if (strips.Count == 0) return 0;
        var ws = Widths(strips, width);
        return HeadH + strips.Select((st, i) => LinesOf(st, ws[i])).Max() * Line + 3;
    }

    public override void _Draw()
    {
        _tips.Clear();
        _picks.Clear();
        _keys.Clear();
        var strips = Strips(_cols, Size.X);
        int size = FontSize;
        float line = Line, x = 0;
        var ws = Widths(strips, Size.X);
        int fit = (int)Math.Max(1, Math.Floor((Size.Y - HeadH) / line));
        for (int i = 0; i < strips.Count; i++)
        {
            if (i > 0) x += ws[i - 1] + Gap;
            float w = ws[i];
            var (col, from, to, next) = strips[i];
            if (i > 0 && !next) DrawLine(new Vector2(x - Gap / 2, 2), new Vector2(x - Gap / 2, Size.Y - 2), new Color(1, 1, 1, 0.09f), 1f);
            if (!next) MetalPaint.Text(this, MetalPaint.Caps, new Vector2(x, 12), MetalPaint.Fit(MetalPaint.Caps, col.Head, 11, LinesOf(strips[i], w) > fit && to - from > fit ? w - 52 : w), 11, MetalPaint.InkFaint);
            if (col.Rows.Count == 0) MetalPaint.Text(this, MetalPaint.Face, new Vector2(x, HeadH + line - 4), "nothing", size, MetalPaint.InkFaint);
            int spare = fit - (to - from);   // lines left over once every row has one: the first rows that need a second get it, the rest are cut to one
            int used = 0, k = from;
            for (; k < to && used < fit; k++)
            {
                var row = col.Rows[k];
                float y = HeadH + (used + 1) * line;
                var ink = MetalPaint.ToneInk(row.Tone, MetalPaint.Ink);
                if (row.Keys != null)
                {
                    // a row with keys: the words left of them where there is width, else on the line above
                    float left = w - RowKeys.Width - 6;
                    bool above = NamedAbove(row, w);
                    if (above && used + 2 > fit) break;   // never keys without their name
                    if (above) { MetalPaint.Text(this, MetalPaint.Face, new Vector2(x, y - 4), MetalPaint.Fit(MetalPaint.Face, row.Left, size, w), size, MetalPaint.InkDim); used++; y += line; }
                    if (left > 40) MetalPaint.Text(this, MetalPaint.Face, new Vector2(x, y - 4), MetalPaint.Fit(MetalPaint.Face, row.Left, size, left), size, MetalPaint.InkDim);
                    RowKeys.Draw(this, row.Keys, left > 40 ? x + w : x + RowKeys.Width, y - line + 1, line - 1, _mouse, _keys);
                    if (row.Tip.Length > 0) _tips.Add((new Rect2(x, y - line, w, line), row.Tip));
                    used++;
                    continue;
                }
                bool plain = row.Right.Length == 0;
                var laid = Lay(row, w);
                if (!plain && laid.Count > 1 && (spare -= laid.Count - 1) < 0)
                {
                    // one line a row: the value whole if it can be, the words cut to what it leaves
                    string value = MetalPaint.Fit(MetalPaint.Bold, row.Right, size, w * 0.7f);
                    laid = new() { (MetalPaint.Fit(MetalPaint.Face, row.Left, size, w - MetalPaint.Width(MetalPaint.Bold, value, size) - 10), value) };
                }
                int lines = Math.Min(laid.Count, fit - used);
                var wordInk = plain ? ink : MetalPaint.InkDim.Lerp(ink, row.Tone == Tone.Calm ? 0.25f : 0.6f);
                bool cut = lines < laid.Count;
                for (int l = 0; l < lines; l++)
                {
                    var (left, right) = laid[l];
                    cut |= left.EndsWith('…') || right.EndsWith('…');
                    if (left.Length > 0) MetalPaint.Text(this, MetalPaint.Face, new Vector2(x, y - 4 + l * line), left, size, wordInk);
                    if (right.Length > 0) MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x + w - MetalPaint.Width(MetalPaint.Bold, right, size), y - 4 + l * line), right, size, ink);
                }
                if (row.Bar is { } bar)
                {
                    float by = y + (lines - 1) * line - 1.5f;
                    DrawRect(new Rect2(x, by, w, 2.5f), new Color(1, 1, 1, 0.10f));
                    DrawRect(new Rect2(x, by, w * (float)Math.Clamp(bar, 0, 1), 2.5f), (row.Tone == Tone.Calm ? MetalPaint.Teal : ink) with { A = 0.75f });
                }
                var r = new Rect2(x, y - line, w, line * lines);
                string whole = plain ? row.Left : $"{row.Left}: {row.Right}";
                if (row.Tip.Length > 0 || cut) _tips.Add((r, !cut ? row.Tip : row.Tip.Length > 0 ? $"{whole}\n{row.Tip}" : whole));
                if (row.Pick != null) _picks.Add((r, row.Pick));
                used += lines;
            }
            if (k < to)
            {
                string more = $"+{to - k} more";
                MetalPaint.Text(this, MetalPaint.Face, new Vector2(x + w - MetalPaint.Width(MetalPaint.Face, more, 12), 12), more, 12, MetalPaint.InkDim);
                _tips.Add((new Rect2(x, 0, w, HeadH), string.Join("\n", col.Rows.Skip(k).Take(to - k).Select(r => r.Right.Length > 0 ? $"{r.Left}: {r.Right}" : r.Left))));
            }
        }
    }
}

/// <summary>The selection's head: a picture in a recessed well, the name, what it is, its state in a pill, and the lever buttons.</summary>
public sealed partial class SelectionHead : Control
{
    public event Action<string>? KeyPressed;
    public bool Small { get; set; }
    DeckCard? _card;
    Texture2D? _thumb, _face;   // _face: a person's own picture (Portraits)
    string? _thumbPath;
    public const int LeverPool = 8;   // a room can ask for seven: priority two, switch, take down, details, next tier, upgrades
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

    /// <summary>The height for the name, what it is, its state and this many levers.</summary>
    public float WantFor(int levers) => (Small ? 60 : 66) + (Math.Min(levers, LeverPool) + 1) / 2 * ((Small ? 21 : 23) + 3) + 2;

    public void Show(DeckCard card, string? thumb, IReadOnlyList<DeckKey?> levers, Texture2D? face = null)
    {
        _card = card;
        _face = face;
        if (thumb != _thumbPath)
        {
            _thumbPath = thumb;
            _thumb = thumb != null && ResourceLoader.Exists(thumb) ? GD.Load<Texture2D>(thumb) : null;
        }
        // the levers: two a row beside the picture, under the state
        float pic = Pic, x0 = pic + 12, bh = Small ? 21 : 23;
        float bw = Mathf.Floor((Size.X - x0 - 4) / 2);
        _leverIds.Clear();
        int shown = 0;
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
            b.Position = new Vector2(x0 + col * (bw + 4), (Small ? 64 : 68) + row * (bh + 3));
            b.Size = new Vector2(bw, bh);
            shown++;
        }
        for (int i = shown; i < _levers.Count; i++) _levers[i].Visible = false;
        QueueRedraw();
    }

    float Pic => Mathf.Min(Size.Y - 4, Small ? 84 : 112);

    public override void _Draw()
    {
        if (_card == null) return;
        float pic = Pic;
        var well = new Rect2(0, 2, pic, pic);
        MetalPaint.Inset(this, well, new Color(0.04f, 0.05f, 0.06f, 0.98f), null, 4f);
        if (_face != null) DrawTextureRect(_face, well.Grow(-3), false);
        else if (_thumb != null)
        {
            var ts = _thumb.GetSize();
            float s = Mathf.Min((pic - 8) / ts.X, (pic - 8) / ts.Y);
            var sz = ts * s;
            DrawTextureRect(_thumb, new Rect2(well.GetCenter() - sz / 2, sz), false);
        }
        else if (_card.Kind == "crew")
        {
            var c = well.GetCenter();
            DrawCircle(c + new Vector2(0, -pic * 0.12f), pic * 0.13f, MetalPaint.InkDim);
            DrawCircle(c + new Vector2(0, pic * 0.22f), pic * 0.22f, MetalPaint.InkDim);
            DrawRect(new Rect2(well.Position.X + 4, c.Y + pic * 0.34f, pic - 8, pic * 0.16f - 4), new Color(0.04f, 0.05f, 0.06f, 0.98f));
        }
        var dot = MetalPaint.ToneInk(_card.StatusTone, MetalPaint.InkDim);   // green is for work done: "Idle" and "Not growing" are neither good nor bad
        int size = Small ? 17 : 19;
        float x = pic + 12, room = Size.X - x - 4;
        size = MetalPaint.FitSize(MetalPaint.Bold, _card.Title, size, 14, room);
        MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x, 19), MetalPaint.Fit(MetalPaint.Bold, _card.Title, size, room), size, MetalPaint.Ink);
        MetalPaint.Text(this, MetalPaint.Face, new Vector2(x, 35), MetalPaint.Fit(MetalPaint.Face, _card.Sub, 13, room), 13, MetalPaint.InkDim);
        // its state, on a line of its own under what it is
        string status = MetalPaint.Fit(MetalPaint.Face, _card.Status, 12, room - 16);
        var pill = new Rect2(x, 41, MetalPaint.Width(MetalPaint.Face, status, 12) + 16, 18);
        DrawRect(pill, dot with { A = 0.16f });
        DrawRect(pill, dot with { A = 0.7f }, false, 1f);
        MetalPaint.Text(this, MetalPaint.Face, new Vector2(x + 8, 54), status, 12, dot.Lightened(0.25f));
    }
}


using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>
/// The console's centre body: with nothing selected the tabs (Colony, Power, Goals, Earth...); with a selection its card (PickCard.cs) under the same tab
/// keys. A fixed pool of labels and buttons: a refresh sets words, it never builds rows. Its height never changes: what is longer scrolls.
/// </summary>
public sealed partial class DeckBody : Control
{
    public event Action<string>? TabPressed;
    public event Action<string>? NeedPressed;
    public event Action<string>? KeyPressed;
    public bool Small { get; set; }

    readonly KeyRow _tabs = new() { Heavy = true };
    readonly SunkDisplay _hint = new();
    readonly RubberKey _back = new() { Heavy = true, Latches = false, PrintWord = true };      // stands where the hint does while a tab is open over something picked: back to its card
    string _hintText = "";
    readonly RubberKey _goals = new() { Heavy = true, Latches = false }, _lab = new() { Heavy = true, Latches = false }, _free = new() { Heavy = true, Latches = false };
    string _goalsSaid = "", _labSaid = ""; int _freeSaid = -1;
    readonly BuildMenu _build = new();
    readonly EarthList _catalogue = new();
    readonly DeckColumns _manifest = new() { HeadH = EarthList.RowsFrom };     // its rows level with the shop's
    readonly BuildCard _buildCard = new();
    readonly CrewPage _crew = new();
    readonly RubberKey[] _pages = CrewPage.Keys.Select(_ => new RubberKey()).ToArray();     // the Crew tab's own keys, in the tabs' metal
    readonly PowerPanel _power = new();
    readonly DeckColumns _columns = new();
    readonly ScrollBox _columnsBox, _powerBox, _manifestBox;     // whatever is longer than the console is high scrolls: the console itself never changes
    string _columnsOf = "";     // what the columns show: something else starts at its top
    readonly PickCard _card = new();
    readonly UpgradePlate _plate = new();
    readonly SeatPicker _who = new();       // over the console: who shall have that place
    Func<int, Texture2D?>? _faceOf;
    /// <summary>Somebody's picture.</summary>
    public Func<int, Texture2D?>? FaceOf { set { _faceOf = value; _card.FaceOf = value; } }
    /// <summary>The faces to choose from for a place of the picked building; list null: closed.</summary>
    public void Choose(string title, IReadOnlyList<SeatChoice>? list, int more)
    {
        if (list == null || _nothing || _card.SeatsAt is not { } x) { _who.Close(); return; }
        _who.Show(title, list, more, _faceOf, _card.Position.X + x, Size.X);
    }
    string _tab = "colony";
    bool _nothing = true;
    bool _hintGold;
    static readonly (string Id, string Word)[] Tabs = { ("colony", "Colony"), ("power", "Power"), ("goals", "Goals"), ("earth", "Earth"), ("build", "Build"), ("crew", "Crew"), ("log", "Log") };
    static readonly Color TabLamp = new(1.0f, 0.63f, 0.20f);   // a warm amber bulb

    /// <summary>The tab keys, by the room there is.</summary>
    static RowLook TabLook(float width) => width < 760 ? new(32, 2, 3, 11, 0, 5, 4) : width < 1000 ? new(33, 2, 3, 13, 15, 7, 5) : width < 1300 ? new(37, 3, 3, 13, 17, 12, 7) : new(41, 3, 4, 15, 20, 15, 8);
    const float Under = 4, PanelFrame = 3;     // between the tabs and what is under them; the metal round a card's panel
    /// <summary>From the top of the body to the content under the tab keys.</summary>
    float TabTop => TabLook(Size.X).High + Under;
    /// <summary>The key that is down: the Crew tab's three pages are one tab.</summary>
    string TabKey => CrewPage.Is(_tab) ? "crew" : _tab;

    public DeckBody() => (_columnsBox, _powerBox, _manifestBox) = (new ScrollBox(_columns), new ScrollBox(_power), new ScrollBox(_manifest));

    public string Tab => _tab;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Pass;
        _tabs.Show(Tabs.Select(t => new KeyFace(t.Id, t.Word.ToUpperInvariant(), t.Id == "crew" ? "tab_workers" : "tab_" + t.Id, null, TabLamp, null, "")).ToList());
        _tabs.Picked += tab => TabPressed?.Invoke(tab);
        AddChild(_tabs);
        // right of the tabs, in the same metal: what only tells is a display, what can be pressed is a key
        _tabs.AddChild(_hint);
        foreach (var k in new[] { _back, _free, _lab, _goals }) _tabs.AddKey(k);
        for (int i = 0; i < _pages.Length; i++)
        {
            string id = CrewPage.Keys[i].Id;
            _pages[i].Pressed += () => _crew.Key(id);
            _pages[i].Visible = false;
            _tabs.AddKey(_pages[i]);
        }
        _crew.KeysChanged += HoldPages;
        _back.Pressed += () => KeyPressed?.Invoke("card");
        _goals.Pressed += () => TabPressed?.Invoke("goals");
        _lab.Pressed += () => KeyPressed?.Invoke("tech");
        _free.Pressed += () => KeyPressed?.Invoke("idle");
        AddChild(_build);
        _build.KindPressed += kind => KeyPressed?.Invoke("place:" + kind);
        AddChild(_catalogue);
        _catalogue.ItemPressed += id => KeyPressed?.Invoke("manifest:" + id);
        AddChild(_manifestBox);
        _build.Looks += (chip, x) => _buildCard.Show(chip, new Vector2(_build.Position.X + x, 0), Size.X);
        AddChild(_buildCard);
        AddChild(_crew);
        _crew.Pressed += id => { if (id.StartsWith("tab:", StringComparison.Ordinal)) TabPressed?.Invoke(id[4..]); else KeyPressed?.Invoke(id); };
        AddChild(_powerBox);
        _power.Picked += id => NeedPressed?.Invoke(id);
        _power.KeyPressed += id => KeyPressed?.Invoke(id);
        AddChild(_columnsBox);
        _columns.Picked += id => NeedPressed?.Invoke(id);
        _columns.KeyPressed += id => KeyPressed?.Invoke(id);
        AddChild(_card);
        _card.KeyPressed += id => KeyPressed?.Invoke(id);
        _card.Picked += id => NeedPressed?.Invoke(id);
        AddChild(_who);
        _who.Pressed += id => KeyPressed?.Invoke(id);
        AddChild(_plate);
        _plate.Pressed += id => KeyPressed?.Invoke(id);
        Resized += Arrange;
    }

    /// <summary>The right end of the tab row: the goals met, the lab's job, and how many people have nothing to do.</summary>
    public void Chips(string goals, string? lab, int free)
    {
        if (_goalsSaid == goals && _labSaid == (lab ?? "") && _freeSaid == free) return;
        (_goalsSaid, _labSaid, _freeSaid) = (goals, lab ?? "", free);
        _free.Show(Small ? "FREE" : "FREE HANDS", null, free.ToString(System.Globalization.CultureInfo.InvariantCulture), TabLamp, free > 0 ? MetalPaint.Amber : null, MetalPaint.Tip(free == 0
            ? "People with nothing to do in their work hours: nobody now" : $"{(free == 1 ? "1 colonist has" : $"{free} colonists have")} nothing to do in their work hours. Click: go to them"));
        var (g1, g2) = Halves(goals, 1);
        _goals.Show(g1.ToUpperInvariant(), null, null, TabLamp, null, "Earth's goals (G): each pays once", g2);
        // the lab's running job: its name beside LAB, how far and how long under it
        var (l1, l2) = Halves(_labSaid, _labSaid.Count(ch => ch == '·') > 1 ? 2 : 1);
        string labTip = MetalPaint.Tip($"The science lab's job and its time left: click for the tech map (K)\n{_labSaid}");
        // idle: one line, as the goals beside it
        if (_labSaid.Count(ch => ch == '·') > 1) _lab.Show(l1, null, null, TabLamp, MetalPaint.Amber, labTip, l2); else _lab.Show(l1, null, l2, TabLamp, MetalPaint.Amber, labTip);
        Arrange();
    }

    /// <summary>The words before and after the nth dot between them.</summary>
    static (string, string?) Halves(string s, int nth)
    {
        int at = -1;
        for (int i = 0; i < nth; i++) at = s.IndexOf(" · ", at + 1, StringComparison.Ordinal);
        return at < 0 ? (s, null) : (s[..at], s[(at + 3)..]);
    }

    public void Arrange()
    {
        float w = Size.X, h = Size.Y;
        var look = TabLook(w);
        // the metal runs the whole width; its right end holds the goals, the lab and, in what is left, the hint
        float tabs = _tabs.Lay(look, w, _side), y = look.Rail + look.Frame, high = look.High - 2 * y, right = w - _tabs.Cap;
        _tabs.Size = new Vector2(w, look.High);
        _side.Clear();
        void Put(Control c, float width)
        {
            c.Visible = true;
            c.Position = new Vector2(right - look.Frame - width, y);
            c.Size = new Vector2(width, high);
            _side.Add(new Rect2(c.Position, c.Size));
            right -= width + 2 * look.Frame + 1;
        }
        foreach (var k in new[] { _goals, _lab, _free }) k.FontPx = k.Under == null ? look.Font - 2 : Math.Min(look.Font - 2, RubberKey.TwoLines(high));
        _lab.Visible = _free.Visible = false;
        float goals = Mathf.Max(Mathf.Ceil(_goals.Inner), MetalPaint.Width(MetalPaint.Bold, "GOALS 00 OF 00", look.Font - 2)) + 2 * look.Pad;
        // a small window with the interface scaled up: the tabs come first, what stands beside them only where there is room
        _goals.Visible = false;
        bool Room(float width) => right - width - 2 * look.Frame >= tabs - _tabs.Cap;
        if (Room(goals)) Put(_goals, goals);
        float free = Mathf.Max(Mathf.Ceil(_free.Inner), 56) + 2 * look.Pad;
        if (_freeSaid >= 0 && Room(free)) Put(_free, free);
        float lab = Mathf.Clamp(Mathf.Ceil(_lab.Inner) + 2 * look.Pad, 56, Small ? 120 : 190);
        if (_labSaid.Length > 0 && Room(lab)) Put(_lab, lab);
        var pages = PageKeys(look, tabs, right);
        // the display takes what is left, whatever it says, so nothing beside it moves when the words change
        float left = Mathf.Min(360, right - (pages.Count > 0 ? _pagesEnd + look.Frame : tabs - _tabs.Cap) - 2 * look.Frame - (Small ? 1 : 12));
        bool room = left >= (pages.Count > 0 ? 150 : 100);
        _hint.Visible = _back.Visible = false;
        if (room && (pages.Count == 0 || _hintGold)) Put(_hintGold ? _back : _hint, left);     // the Crew tab's keys leave no room for words of help: only for the way back
        _hint.FontPx = look.Font - 2;
        SayHint();
        _side.Reverse();
        _side.InsertRange(0, pages);
        _tabs.Lay(look, w, _side);
        float top = TabTop;
        void Whole(Control c, bool on) { c.Visible = on; c.Position = new Vector2(0, top); c.Size = new Vector2(w, h - top); }
        // words stand on the card's own lines: under the first and the last key above them, their heads where a panel has its title
        float side = _tabs.Cap + look.Frame, first = top + PanelFrame + ConsoleLook.Card.Top;
        void Page(Control c, bool on, float from, float wide, float at) { c.Visible = on; c.Position = new Vector2(from, at); c.Size = new Vector2(Mathf.Max(0, wide), h - at); }
        Whole(_card, !_nothing);
        Whole(_build, _nothing && _tab == "build");
        if (!_build.Visible) _buildCard.Show(null, default, 0);
        bool earth = _nothing && _tab == "earth";
        float catW = Mathf.Floor((w - 2 * side) * EarthShare);
        Page(_catalogue, earth, side, catW, first - EarthList.HeadUp);
        Page(_manifestBox, earth, side + catW + 16, w - 2 * side - catW - 16, first);
        _manifest.Small = _catalogue.Small = Small;
        _manifest.QueueRedraw();
        bool crew = _nothing && TabKey == "crew";
        Whole(_crew, crew);
        _crew.Inset = new Vector2(side, first - top);
        _power.Small = Small;
        Page(_powerBox, _nothing && _tab == "power", side, w - 2 * side, first);
        Page(_columnsBox, _nothing && !_powerBox.Visible && !_build.Visible && !earth && !crew, side, w - 2 * side, first);
        _columns.Small = Small;
        _columns.QueueRedraw();
    }

    /// <summary>The Crew tab's pages and its search, right of the tabs and smaller than they are: with words, else as signs, else in a row of their own on the page.
    /// Returns their wells; tabs: where the tabs' metal ends; right: where the goals begin.</summary>
    List<Rect2> PageKeys(RowLook look, float tabs, float right)
    {
        bool crew = _nothing && TabKey == "crew";
        var wells = new List<Rect2>();
        foreach (var k in _pages) k.Visible = false;
        if (!crew) { _crew.OwnKeys = false; return wells; }
        const float Low = 2, Between = 7;     // how much lower than a tab, and the metal between two
        float x = tabs - _tabs.Cap + 12, y = look.Rail + look.Frame + Low, high = look.High - 2 * y, room = right - 4 - x;
        for (int i = 0; i < _pages.Length; i++)
        {
            var f = CrewPage.Keys[i];
            (_pages[i].FontPx, _pages[i].SignPx, _pages[i].Space) = (look.Font - 1, 0, look.Space);
            _pages[i].Show(f.Word, f.Sign, f.Count, f.Lamp, f.Print, f.Tip);
        }
        float words = _pages.Sum(k => Mathf.Ceil(k.Inner)), gaps = Between * (_pages.Length - 1), pad = Mathf.Min(look.Pad - 2, Mathf.Floor((room - words - gaps) / (2 * _pages.Length)));
        bool signs = pad < 4;
        if (signs)
        {
            float sign = Mathf.Min(17, high - 6);
            for (int i = 0; i < _pages.Length; i++) { var f = CrewPage.Keys[i]; (_pages[i].SignPx, _pages[i].Space) = (sign, 0); _pages[i].Show("", f.Sign, null, f.Lamp, null, f.Word[0] + f.Word[1..].ToLowerInvariant() + ". " + f.Tip); }
            words = _pages.Sum(k => Mathf.Ceil(k.Inner));
            pad = Mathf.Min(9, Mathf.Floor((room - words - gaps) / (2 * _pages.Length)));
        }
        _crew.OwnKeys = pad < 3;
        HoldPages();
        if (_crew.OwnKeys) return wells;
        foreach (var k in _pages)
        {
            float wide = Mathf.Ceil(k.Inner) + 2 * pad;
            (k.Visible, k.Position, k.Size) = (true, new Vector2(x, y), new Vector2(wide, high));
            k.QueueRedraw();
            wells.Add(new Rect2(k.Position, k.Size));
            x += wide + Between;
        }
        _pagesEnd = x;
        return wells;
    }
    float _pagesEnd;

    void HoldPages() { for (int i = 0; i < _pages.Length; i++) _pages[i].Latch(CrewPage.Keys[i].Id == _crew.KeyDown, false); }

    const float EarthShare = 0.58f;
    readonly List<Rect2> _side = new();     // the wells right of the tabs, left to right

    public void SetTab(string tab)
    {
        if (tab == "crew") tab = CrewPage.People;
        bool same = tab == _tab;
        _tab = tab;
        if (TabKey == "crew") { _crew.Page(tab); HoldPages(); }
        _tabs.Hold(TabKey, true);
        if (same) return;
        if (tab == "build") _build.Opened();
        Arrange();
    }

    /// <summary>The build menu shows the key HALE-9 asks for, lit.</summary>
    public bool BuildGlows => _build.Glows;

    public void ShowNothing(IReadOnlyList<DeckColumn> colony, IReadOnlyList<DeckColumn> goals, IReadOnlyList<BuildChip> build,
        IReadOnlyList<ManifestChip> catalogue, IReadOnlyList<DeckColumn> manifest, PlacingNow? placing, IReadOnlyList<JobRow> jobs, IReadOnlyList<WorkRow> work, (string, Tone) hands, string? overHint = null, PowerCard? power = null)
    {
        _plate.Close();
        if (!_nothing) { _nothing = true; Arrange(); }
        TabLabels(true);
        // the selection-gold hint when a tab sits over a selection, so it reads as "still picked", not as the tab's help
        Gold(overHint != null);
        SetHint(_tab switch
        {
            _ when overHint != null => overHint,
            "goals" => "What Earth pays for, one at a time. Each pays once.",
            "earth" => "Click buys. On the next launch, right click takes one off.",
            "build" => placing != null ? "" : "Click one, then click the ground. / searches.",
            "power" => "Click a building for its card: there it moves up or down.",
            "people" => "Click somebody to pick them, again to go there.",
            "workers" => "Set how many work where. The colony picks who.",
            "log" => "Newest first. A line with a photo opens it.",
            "jobs" => "Click a word to change it, a heading for everyone.",
            _ => "Hover the numbers up top for more.",
        });
        if (_tab == "build") _build.Show(build, placing);
        else if (_tab == "earth") { _catalogue.Show(catalogue); _manifest.Show(manifest); float high = Size.Y - _manifestBox.Position.Y; Ends(_manifestBox, high, _manifest.WantFor(manifest, _manifestBox.Size.X), _manifest.WholeLines(high), _manifest.RowHigh); _manifestBox.Fit(w => _manifest.WantFor(manifest, w)); }
        else if (_tab == "jobs") _crew.Grid.Show(jobs);
        else if (_tab == "workers") _crew.Staff.Show(work, hands);
        else if (_tab == "power" && power != null)
        {
            float high = Size.Y - _powerBox.Position.Y;
            Ends(_powerBox, high, _power.WantFor(power, _powerBox.Size.X), _power.WholeLines(high, _powerBox.Size.X - DeckBar.Wide - 6), _power.RowHigh);
            _powerBox.Fit(w => _power.WantFor(power, w));
            _power.Show(power);
        }
        else ShowColumns(_tab == "goals" ? goals : colony, _tab);
    }

    void ShowColumns(IReadOnlyList<DeckColumn> cols, string of)
    {
        _columns.Show(cols);
        float high = Size.Y - _columnsBox.Position.Y;
        // closer lines where a list would scroll otherwise
        _columns.Dense = false;
        _columns.Dense = !_columns.Fits(cols, _columnsBox.Size.X, high);
        Ends(_columnsBox, high, _columns.WantFor(cols, _columnsBox.Size.X), _columns.WholeLines(high) + (_columns.BarsUnder(cols) ? 2 : 0), _columns.RowHigh);
        _columnsBox.Fit(w => _columns.WantFor(cols, w));
        if (of != _columnsOf) { _columnsOf = of; _columnsBox.ToTop(); }
    }

    /// <summary>A list longer than its place ends on a whole row (and the bar under it), and the wheel goes by whole rows.</summary>
    static void Ends(ScrollBox box, float high, float want, float whole, float row)
    {
        box.Step = 2 * row;
        box.Size = new Vector2(box.Size.X, want > high + 0.5f ? Mathf.Min(high, whole) : high);
    }

    void SetHint(string text)
    {
        if (_hintText == text) return;
        _hintText = text;
        SayHint();
    }

    void Gold(bool on)
    {
        if (_hintGold == on) return;
        _hintGold = on;
        Arrange();
    }

    void SayHint()
    {
        if (!_hintGold) { _hint.Say(_hintText); return; }
        // a whole sentence on a key: over two lines
        float room = Mathf.Max(40, _back.Size.X - 14);
        _back.FontPx = TabLook(Size.X).Font - 2;
        if (MetalPaint.Width(MetalPaint.Bold, _hintText, _back.FontPx) > room) _back.FontPx = Math.Min(_back.FontPx, RubberKey.TwoLines(_back.Size.Y));
        IReadOnlyList<string> lines = MetalPaint.Wrap(MetalPaint.Bold, _hintText, _back.FontPx, room, 9);
        if (lines.Count > 2 && _hintText.IndexOf(" still selected", StringComparison.Ordinal) is > 0 and var at)     // too long: what is picked and what a click does; all of it is in the hover
            lines = new[] { _hintText[..at] + " selected", "Click for the card" };
        var gold = new Color(1f, 0.82f, 0.28f);
        _back.Show(lines.Count > 0 ? lines[0] : "", null, null, gold, gold, MetalPaint.Tip(_hintText), lines.Count > 1 ? lines[1] : null);
    }

    void TabLabels(bool pressed) => _tabs.Hold(pressed ? TabKey : null, false);

    public void ShowSelection(DeckCard card, string? thumb, IReadOnlyList<DeckKey?> keys, string hint, Texture2D? face = null, string? tile = null)
    {
        if (_nothing) { _nothing = false; Arrange(); }
        TabLabels(false);
        Gold(false);
        SetHint(hint);
        _card.Show(card, thumb, keys, face, tile);
        if (tile != null && card.Upgrades?.Tiles.FirstOrDefault(t => t.Id == tile) is { } open && _card.TileAt(tile) is { } x) _plate.Show(open, _card.Position.X + x, Size.X); else _plate.Close();
    }

    /// <summary>The Crew tab's people, from a snapshot (every page shows its counts).</summary>
    public CrewPage Crew => _crew;

    /// <summary>The search field opens (/): the Crew tab's while its people show, else the Build tab's.</summary>
    public bool CrewBack() => _crew.Visible && _crew.Back();
    public void Search() { if (_tab == CrewPage.People && _nothing) _crew.Search(true); else _build.Search(true); }
    /// <summary>It is open, and takes the keys: letters typed into it are no orders.</summary>
    public bool Searching => _build.Visible && _build.Searching || _crew.Visible && _crew.Searching;
}

/// <summary>Columns of label and number rows, each under a small head. A long column splits in two where there is width for it, and a line of
/// plain words wraps, so the deck can grow to show every row. Drawn by hand from the words, so a refresh is a redraw.</summary>
public sealed partial class DeckColumns : Control
{
    public bool Small { get; set; }
    /// <summary>Closer lines, for a list that would not fit on its glass otherwise.</summary>
    public bool Dense { get; set; }
    /// <summary>How high the glass is: a list that would be longer stands in halves sooner. 0: nobody said.</summary>
    public float FitHigh { get; set; }
    /// <summary>Every row can be read at that width without scrolling.</summary>
    public bool Fits(IReadOnlyList<DeckColumn> cols, float width, float high) { FitHigh = high; return WantFor(cols, width) <= high + 0.5f; }
    /// <summary>And no row breaks in two: every word and its number on one line.</summary>
    public bool OneLine(IReadOnlyList<DeckColumn> cols, float width)
    {
        var strips = Strips(cols, width);
        var ws = Widths(strips, width);
        return !strips.Where((st, i) => st.Col.Mid.Length == 0 && !Stands(st.Col, ws[i]) && LinesOf(st, ws[i]) > Math.Max(1, st.To - st.From) + st.Col.Rows.Skip(st.From).Take(st.To - st.From).Count(r => r.Right.Length == 0 && r.Keys == null)).Any();
    }
    /// <summary>A column of more rows than this may stand in two halves, each at least so wide.</summary>
    public int SplitOver { get; init; } = 6;
    public float SplitWide { get; init; } = 165;
    /// <summary>A bar runs all the way to its number, however wide the column is.</summary>
    public bool WideBars { get; init; }
    IReadOnlyList<DeckColumn> _cols = Array.Empty<DeckColumn>();
    readonly List<(Rect2 Rect, string Tip)> _tips = new();
    readonly List<(Rect2 Rect, string Id)> _picks = new();
    /// <summary>A row that names a building was clicked: its id.</summary>
    public event Action<string>? Picked;
    /// <summary>A small key on a row was pressed: its id.</summary>
    public event Action<string>? KeyPressed;
    readonly List<(Rect2 Rect, RowKey Key)> _keys = new();
    Vector2 _mouse = new(-1, -1);

    const float Gap = 19;
    /// <summary>From the top to the first row, with the heads in it.</summary>
    public float HeadH { get => Dense ? 13 : _headH; init => _headH = value; }
    readonly float _headH = 17;
    const int MostWrap = 3;
    int FontSize => Small || Dense ? 13 : 14;
    float Line => Dense ? 17 : Small ? 18 : 20;

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb)
        {
            foreach (var (r, k) in _keys)
                if (r.HasPoint(mb.Position) && Slides(k) is { } bar) { _slide = bar; _slideTo = StopAt(mb.Position.X); QueueRedraw(); AcceptEvent(); return; }
                else if (r.HasPoint(mb.Position)) { if (k.Enabled) KeyPressed?.Invoke(k.Id); AcceptEvent(); return; }
            foreach (var (r, id) in _picks)
                if (r.HasPoint(mb.Position)) { Picked?.Invoke(id); AcceptEvent(); return; }
        }
        if (e is InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Left } && _slide is { } held)
        {
            // let go: the stop it stands at now is what is asked for
            _slide = null;
            QueueRedraw();
            AcceptEvent();
            if (StopsOf(held.Row) is { } stops && _slideTo < stops.Count && stops[_slideTo] is { Enabled: true } to) KeyPressed?.Invoke(to.Id);
            return;
        }
        if (e is InputEventMouseMotion mm)
        {
            _mouse = mm.Position;
            if (_slide != null && StopAt(mm.Position.X) is var at && at != _slideTo) { _slideTo = at; QueueRedraw(); }
            if (_keys.Count > 0) QueueRedraw();
            var shape = _picks.Any(p => p.Rect.HasPoint(mm.Position)) || _keys.Any(k => k.Key.Enabled && k.Rect.HasPoint(mm.Position)) ? CursorShape.PointingHand : CursorShape.Arrow;
            if (MouseDefaultCursorShape != shape) MouseDefaultCursorShape = shape;
        }
    }

    /// <summary>The slider under the finger: its row, where it lies and how many stops it has. The knob goes along; what it stands at counts when it is let go.</summary>
    (string Row, float X, float Wide, int Stops)? _slide;
    int _slideTo;
    int StopAt(float x) => _slide is not { } s ? 0 : Mathf.Clamp((int)((x - s.X) / s.Wide * s.Stops), 0, s.Stops - 1);
    IReadOnlyList<RowKey>? StopsOf(string row) => _cols.SelectMany(c => c.Rows).FirstOrDefault(r => r.Left == row && r.Keys != null)?.Keys!.FirstOrDefault(k => k.Stops != null)?.Stops;
    (string, float, float, int)? Slides(RowKey k)
    {
        foreach (var row in _cols.SelectMany(c => c.Rows))
            if (row.Keys?.FirstOrDefault(x => x.Stops != null)?.Stops is { } stops && stops.Contains(k))
            {
                var own = _keys.Where(h => stops.Contains(h.Key)).Select(h => h.Rect).ToList();
                return (row.Left, own.Min(r => r.Position.X), own.Max(r => r.End.X) - own.Min(r => r.Position.X), stops.Count);
            }
        return null;
    }

    public DeckColumns() { MouseFilter = MouseFilterEnum.Pass; TooltipText = " "; AddChild(_leds); AddChild(_board); _board.Pressed += id => KeyPressed?.Invoke(id); AddChild(_items); _items.Pressed += id => KeyPressed?.Invoke(id); }

    readonly SeatBoard _board = new();     // a column of places (DeckColumn.Seats) is keys, not rows
    /// <summary>How worn the small metal of its keys is (PickCard.cs).</summary>
    public float Worn { set => _board.Worn = _items.Worn = value; }
    readonly ItemBoard _items = new();     // a column of tiles (DeckColumn.Tiles) stands alone in its panel
    /// <summary>Somebody's picture, for the places they have.</summary>
    public Func<int, Texture2D?>? FaceOf { set => _board.FaceOf = value; }
    /// <summary>How high the panel these columns stand in is: the places fill it, however far the rows beside them scroll.</summary>
    public float PanelHigh { get; set; }
    /// <summary>Where the places are, from the left; null: there are none.</summary>
    public float? SeatsAt => _board.Visible ? _board.Position.X : null;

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

    /// <summary>A row on its lines, what stands at the left and at the right of each: plain words up to three lines, the words beside a
    /// number too; and where the value leaves no room for the words' longest one (a sentence, a narrow column), the words on a line of
    /// their own and the value under them.</summary>
    List<(string Left, string Right)> Lay(DeckRow row, float w)
    {
        if (row.Right.Length == 0) return MetalPaint.Wrap(MetalPaint.Face, row.Left, FontSize, w, MostWrap).Select(l => (l, "")).ToList();
        float room = w - MetalPaint.Width(MetalPaint.Bold, row.Right, FontSize) - 10;
        if (row.Left.Split(' ').All(word => MetalPaint.Width(MetalPaint.Face, word, FontSize) <= room))
            return MetalPaint.Wrap(MetalPaint.Face, row.Left, FontSize, room, MostWrap).Select((l, i) => (l, i == 0 ? row.Right : "")).ToList();
        var lines = new List<(string, string)> { (MetalPaint.Fit(MetalPaint.Face, row.Left, FontSize, w), "") };
        lines.AddRange(MetalPaint.Wrap(MetalPaint.Bold, row.Right, FontSize, w, MostWrap).Select(r => ("", r)));
        return lines;
    }

    // ---- the meters ----

    readonly LedBoard _leds = new();       // every bar of these columns
    float _shelfTop;

    /// <summary>A row with lights and a number beside its name.</summary>
    static bool Metered(DeckRow row) => row.Bar != null && row.Right.Length > 0 && row.Keys == null && row.Mid.Length == 0;

    /// <summary>Where a column's meters stand between its names and its numbers, all of them in one line under each other; null: no room, they lie under the words.</summary>
    (float X, float Wide)? MeterAt(DeckColumn col, float w)
    {
        float left = 0, right = 0;
        foreach (var r in col.Rows)
            if (Metered(r)) (left, right) = (Mathf.Max(left, MetalPaint.Width(MetalPaint.Face, r.Left, FontSize)), Mathf.Max(right, MetalPaint.Width(MetalPaint.Bold, r.Right, FontSize)));
        float room = w - left - right - 20;
        return left == 0 || room < ConsoleLook.Lamp.BarLeast ? null : (Mathf.Round(left + 10), Mathf.Floor(Mathf.Min(room, WideBars ? room : ConsoleLook.Lamp.BarMost)));
    }
    const float StandWide = 38, SplitNarrow = 118;

    /// <summary>A row's bar, on the lamps' own layer. Returns its colour.</summary>
    Led.Hue Lamps(DeckColumn col, DeckRow row, Rect2 at, LedKind kind) => _leds.Put(col.Key + row.Left, new Rect2(at.Position + new Vector2(0, _shelfTop), at.Size), kind, row.Bar!.Value, row.Meter, row.Tone, row.Need is { } need && ConsoleLook.LedNeeds.TryGetValue(need, out var lines) ? lines : null);

    /// <summary>Its meters stand up: every row has one, and there is room for all of them side by side.</summary>
    static bool Stands(DeckColumn col, float w) => col.Standing && col.Rows.Count > 0 && w / col.Rows.Count >= StandWide && col.Rows.All(r => r.Bar != null);

    /// <summary>The meters standing side by side: the number at the top right of each, its name under it.</summary>
    void DrawStanding(DeckColumn col, float x, float w, float high)
    {
        float each = Mathf.Floor(w / col.Rows.Count), top = HeadH + 5, foot = high - 21, wide = Mathf.Clamp(each * 0.28f, 13, 17);
        int size = FontSize;
        for (int i = 0; i < col.Rows.Count; i++)
        {
            var row = col.Rows[i];
            float at = x + i * each;
            var slot = new Rect2(Mathf.Round(at), top, Mathf.Round(wide), foot - top);
            var ink = Led.WordInk(Lamps(col, row, slot, LedKind.Up)) ?? MetalPaint.Ink;
            // "74%" is 74 here; a unit that is no percent stands small under its number
            var says = row.Right.TrimEnd('%').Split(' ', 2);
            float right = slot.End.X + 5, room = at + each - right - 2;
            MetalPaint.Text(this, MetalPaint.Bold, new Vector2(right, top + size - 1), MetalPaint.Fit(MetalPaint.Bold, says[0], size, room + 4), size, ink);
            if (says.Length > 1) MetalPaint.Text(this, MetalPaint.Face, new Vector2(right, top + 2 * size), MetalPaint.Fit(MetalPaint.Face, says[1], size - 2, room + 4), size - 2, MetalPaint.InkDim);
            int name = MetalPaint.FitSize(MetalPaint.Face, row.Left, size, 9, each - 3);
            MetalPaint.Text(this, MetalPaint.Face, new Vector2(at, high - 5), MetalPaint.Fit(MetalPaint.Face, row.Left, name, each - 3), name, ink);
            _tips.Add((new Rect2(at - 2, HeadH, each, high - HeadH), $"{row.Left}: {row.Right}" + (row.Tip.Length > 0 ? "\n" + row.Tip : "")));
        }
    }

    int LinesOf(DeckRow row, float w) => w < 40 || row.Mid.Length > 0 ? 1 : row.Keys != null ? NamedAbove(row, w) ? 2 : 1 : Lay(row, w).Count;

    /// <summary>A keyed row with a name and no room for it beside its keys: the name takes the line above them.</summary>
    bool NamedAbove(DeckRow row, float w) => row.Keys != null && row.Left.Length > 0 && w - RowKeys.WidthOf(row.Keys) - (row.Keys.Any(k => k.Stops != null) ? 3 : 6) < Mathf.Max(row.Keys.Any(k => k.Stops != null) ? 0 : 40, MetalPaint.Width(MetalPaint.Face, row.Left, FontSize));

    int LinesOf(Strip st, float w)
    {
        int n = 0;
        bool beside = MeterAt(st.Col, w) != null;
        for (int k = st.From; k < st.To; k++) n += beside && Metered(st.Col.Rows[k]) ? 1 : LinesOf(st.Col.Rows[k], w);
        return Math.Max(1, n);
    }

    /// <summary>The columns to draw at a width: whole ones, then the longest halved while it is far longer than the rest and there is width.</summary>
    List<Strip> Strips(IReadOnlyList<DeckColumn> cols, float width)
    {
        var list = cols.Select(c => new Strip(c, 0, c.Rows.Count, false)).ToList();
        // beside places for people only what they leave is shared out
        if (cols.Count > 1 && cols.FirstOrDefault(c => c.Seats != null)?.Seats is { } seats)
        {
            var rest = Strips(cols.Where(c => c.Seats == null).ToList(), width - Gap - SeatBoard.Want(seats, PanelHigh));
            int before = cols.TakeWhile(c => c.Seats == null).Count(), at = rest.TakeWhile(r => cols.Take(before).Contains(r.Col)).Count();
            rest.Insert(at, list[before]);
            return rest;
        }
        while (list.Count > 0 && (width - Gap * list.Count) / (list.Count + 1) is var w && w >= Math.Min(SplitNarrow, SplitWide))
        {
            // the longest would run off its glass: in halves as soon as they can be read, before that only where there is good width for them
            float now = (width - Gap * (list.Count - 1)) / list.Count;
            bool off = FitHigh > 0 && HeadH + list.Max(x => LinesOf(x, now)) * Line + (BarsUnder(cols) ? 3 : 0) > FitHigh + 0.5f;
            if (!off && w < (list.Max(x => x.To - x.From) > 12 ? Math.Min(145, SplitWide) : SplitWide)) break;
            int at = 0;
            for (int i = 1; i < list.Count; i++) if (list[i].To - list[i].From > list[at].To - list[at].From) at = i;
            int rows = list[at].To - list[at].From, next = list.Where((_, i) => i != at).Select(x => x.To - x.From).DefaultIfEmpty(0).Max();
            if (rows <= (off ? 2 : SplitOver) || rows <= next + (off ? 1 : 2) || list[at].Col.Mid.Length > 0 || Stands(list[at].Col, (width - Gap * (list.Count - 1)) / list.Count)) break;
            int mid = list[at].From + (rows + 1) / 2;
            var tail = new Strip(list[at].Col, mid, list[at].To, true);
            list[at] = list[at] with { To = mid };
            list.Insert(at + 1, tail);
        }
        return list;
    }

    /// <summary>The strips' widths: even, but a column is never narrower than the keys in it while another has room to spare.</summary>
    float[] Widths(List<Strip> strips, float width)
    {
        float room = width - Gap * (strips.Count - 1), even = room / Math.Max(1, strips.Count);
        if (strips.Any(st => st.Col.Seats != null))
        {
            // the places take what they need, the rest share what is left; alone they have the whole panel
            if (strips.Count == 1) return new[] { room };
            var own = strips.Select(st => st.Col.Seats is { } p ? Mathf.Min(SeatBoard.Want(p, PanelHigh), room - 90 * (strips.Count - 1)) : 0).ToArray();
            float left = room - own.Sum(), share = left / Math.Max(1, own.Count(o => o == 0));
            return own.Select(o => o > 0 ? o : share).ToArray();
        }
        return Whole(ByNeed(strips, even), width);
    }

    /// <summary>Even widths; but where a row would break in two while a column beside it has room to spare, that column gives it some. In steps, so a digit more moves nothing.</summary>
    float[] ByNeed(List<Strip> strips, float even)
    {
        const float step = 12;
        var need = strips.Select(st => st.Col.Mid.Length > 0 || Stands(st.Col, even) ? even : Need(st)).ToArray();
        float Need(Strip st)
        {
            bool beside = MeterAt(st.Col, even) != null;
            float most = 0;
            for (int k = st.From; k < st.To; k++)
            {
                var r = st.Col.Rows[k];
                if (r.Keys != null) most = Mathf.Max(most, RowKeys.WidthOf(r.Keys));
                else if (beside && Metered(r)) most = Mathf.Max(most, even);     // its lights stand there as they are
                else if (r.Right.Length > 0) most = Mathf.Max(most, MetalPaint.Width(MetalPaint.Face, r.Left, FontSize) + MetalPaint.Width(MetalPaint.Bold, r.Right, FontSize) + 10);
                else most = Mathf.Max(most, Mathf.Min(even, MetalPaint.Width(MetalPaint.Face, r.Left, FontSize)));
            }
            return Mathf.Ceil(most / step) * step is var steps && steps > even && most <= even ? even : steps;
        }
        // the keys in a column stand whole whatever the others have
        var keys = strips.Select(st => st.Col.Rows.Where(r => r.Keys != null).Select(r => RowKeys.WidthOf(r.Keys!)).DefaultIfEmpty(0).Max()).ToArray();
        int wide = keys.Count(k => k > even);
        float rest = wide == 0 || wide == strips.Count ? even : (even * strips.Count - keys.Where(k => k > even).Sum()) / (strips.Count - wide);
        var ws = keys.Select(k => k > even ? k : rest).ToArray();
        float Spare(int i) => Mathf.Max(0, ws[i] - Mathf.Max(need[i], LeastWide));
        foreach (int at in Enumerable.Range(0, need.Length).Where(i => need[i] > ws[i]).OrderBy(i => need[i]))
        {
            float more = need[at] - ws[at], spare = Enumerable.Range(0, need.Length).Sum(Spare);
            if (more > spare) break;
            for (int i = 0; i < ws.Length; i++) ws[i] -= Spare(i) * more / spare;
            ws[at] = need[at];
        }
        return ws;
    }

    /// <summary>The same widths with every column from a whole pixel to a whole pixel, the last one ending where the panel does.</summary>
    static float[] Whole(float[] ws, float width)
    {
        float x = 0, at = 0;
        for (int i = 0; i < ws.Length; i++)
        {
            x += ws[i];
            float end = i == ws.Length - 1 ? Mathf.Floor(width) : Mathf.Round(x);
            ws[i] = Mathf.Max(0, end - at);
            x += Gap; at = end + Gap;
        }
        return ws;
    }

    /// <summary>As much of a height as whole lines under the head fill.</summary>
    public float RowHigh => Line;
    /// <summary>A bar may lie under a last line: that needs a little more.</summary>
    public bool BarsUnder(IReadOnlyList<DeckColumn> cols) => cols.Any(c => c.Rows.Any(r => r.Bar != null));
    public float WholeLines(float high) => Mathf.Min(high, HeadH + Mathf.Floor((high - HeadH) / Line) * Line + 1);

    /// <summary>The height that shows every row of these columns at a width.</summary>
    public float WantFor(IReadOnlyList<DeckColumn> cols, float width) => Shelves(cols, width).Sum(shelf => High(shelf, width));

    /// <summary>The columns side by side; in a window so narrow that no word would fit in them, a few to a shelf, one shelf under the other.</summary>
    static IEnumerable<IReadOnlyList<DeckColumn>> Shelves(IReadOnlyList<DeckColumn> cols, float width)
    {
        int most = Math.Max(1, (int)((width + Gap) / (LeastWide + Gap)));
        if (cols.Count <= most) return new[] { cols };
        int shelves = (cols.Count + most - 1) / most, each = (cols.Count + shelves - 1) / shelves;
        return cols.Chunk(each);
    }
    const float LeastWide = 104;

    float High(IReadOnlyList<DeckColumn> cols, float width)
    {
        var strips = Strips(cols, width);
        if (strips.Count == 0) return 0;
        var ws = Widths(strips, width);
        return HeadH + strips.Select((st, i) => Stands(st.Col, ws[i]) ? 3 : LinesOf(st, ws[i])).Max() * Line + (BarsUnder(cols) ? 3 : 0);
    }

    public override void _Draw()
    {
        _tips.Clear();
        _picks.Clear();
        _keys.Clear();
        _leds.Begin();
        _board.Visible = _cols.Any(c => c.Seats != null);
        _items.Visible = _cols.Count == 1 && _cols[0].Tiles != null;
        if (_items.Visible)
        {
            (_items.Position, _items.Size) = (Vector2.Zero, new Vector2(Size.X, PanelHigh > 0 ? PanelHigh : Size.Y));
            _items.Show(_cols[0].Tiles!);
        }
        else DrawShelves();
        _leds.End();
    }

    void DrawShelves()
    {
        _shelfTop = 0;
        var shelves = Shelves(_cols, Size.X).ToList();
        if (shelves.Count == 1) { DrawShelf(_cols, Size.Y, _mouse); return; }
        float top = 0;
        foreach (var shelf in shelves)
        {
            float high = High(shelf, Size.X);
            int tips = _tips.Count, picks = _picks.Count, keys = _keys.Count;
            DrawSetTransform(new Vector2(0, top));
            _shelfTop = top;
            DrawShelf(shelf, high, _mouse - new Vector2(0, top));
            Rect2 Down(Rect2 r) => new(r.Position + new Vector2(0, top), r.Size);
            for (int i = tips; i < _tips.Count; i++) _tips[i] = _tips[i] with { Rect = Down(_tips[i].Rect) };
            for (int i = picks; i < _picks.Count; i++) _picks[i] = _picks[i] with { Rect = Down(_picks[i].Rect) };
            for (int i = keys; i < _keys.Count; i++) _keys[i] = _keys[i] with { Rect = Down(_keys[i].Rect) };
            top += high;
        }
        DrawSetTransform(Vector2.Zero);
    }

    void DrawShelf(IReadOnlyList<DeckColumn> cols, float high, Vector2 mouse)
    {
        var strips = Strips(cols, Size.X);
        int size = FontSize;
        float line = Line, x = 0;
        var ws = Widths(strips, Size.X);
        int fit = (int)Math.Max(1, Math.Floor((high - HeadH) / line));
        for (int i = 0; i < strips.Count; i++)
        {
            if (i > 0) x += ws[i - 1] + Gap;
            float w = ws[i];
            var (col, from, to, next) = strips[i];
            if (i > 0 && !next) DrawRect(new Rect2(Mathf.Floor(x - (Gap + 1) / 2), 2, 1, high - 4), new Color(1, 1, 1, 0.09f));
            if (col.Seats is { } places)
            {
                (_board.Position, _board.Size) = (new Vector2(x, _shelfTop), new Vector2(w, Mathf.Min(high, PanelHigh > 0 ? PanelHigh : high)));
                _board.Show(col.Head, places);
                continue;
            }
            if (!next) MetalPaint.Text(this, MetalPaint.Caps, new Vector2(x, 12), MetalPaint.Fit(MetalPaint.Caps, col.Head, 11, LinesOf(strips[i], w) > fit && to - from > fit ? w - 52 : w), 11, MetalPaint.InkFaint);
            // the note at the head's right end; over the second half when the column stands in two
            if (col.Note.Length > 0 && (i + 1 >= strips.Count || !strips[i + 1].Next))
            {
                string note = col.Mid.Length > 0 ? col.Note : MetalPaint.Fit(MetalPaint.Face, col.Note, 12, next ? w : w - MetalPaint.Width(MetalPaint.Caps, col.Head, 11) - 14);
                MetalPaint.Text(this, MetalPaint.Face, new Vector2(x + w - MetalPaint.Width(MetalPaint.Face, note, 12), 12), note, 12, col.Mid.Length > 0 ? MetalPaint.InkFaint : MetalPaint.InkDim.Lightened(0.2f));
            }
            if (Stands(col, w)) { DrawStanding(col, x, w, high); continue; }
            var meter = MeterAt(col, w);
            float midEnd = x + Mathf.Round(w * 0.68f);
            if (col.Mid.Length > 0) MetalPaint.Text(this, MetalPaint.Face, new Vector2(midEnd - MetalPaint.Width(MetalPaint.Face, col.Mid, 12), 12), col.Mid, 12, MetalPaint.InkFaint);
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
                    float keys = RowKeys.WidthOf(row.Keys), left = w - keys - 6;
                    bool above = NamedAbove(row, w);
                    if (above && used + 2 > fit) break;   // never keys without their name
                    if (above) { MetalPaint.Text(this, MetalPaint.Face, new Vector2(x, y - 4), MetalPaint.Fit(MetalPaint.Face, row.Left, size, w), size, MetalPaint.InkDim); used++; y += line; }
                    if (!above) MetalPaint.Text(this, MetalPaint.Face, new Vector2(x, y - 4), MetalPaint.Fit(MetalPaint.Face, row.Left, size, left), size, MetalPaint.InkDim);
                    RowKeys.Draw(this, row.Keys, above ? x + keys : x + w, y - line + 1, line - 1, mouse, _keys, _slide is { } sl && sl.Row == row.Left ? _slideTo : null);
                    if (row.Tip.Length > 0) _tips.Add((new Rect2(x, y - line, w, line), row.Tip));
                    used++;
                    continue;
                }
                if (col.Mid.Length > 0)
                {
                    // a name and two amounts: takes, makes
                    float from2 = midEnd - MetalPaint.Width(MetalPaint.Bold, row.Mid, size);
                    MetalPaint.Text(this, MetalPaint.Face, new Vector2(x, y - 4), MetalPaint.Fit(MetalPaint.Face, row.Left, size, (row.Mid.Length > 0 ? from2 : x + w - MetalPaint.Width(MetalPaint.Bold, row.Right, size)) - x - 6), size, MetalPaint.InkDim.Lerp(MetalPaint.Ink, 0.25f));
                    MetalPaint.Text(this, MetalPaint.Bold, new Vector2(from2, y - 4), row.Mid, size, MetalPaint.Ink);
                    MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x + w - MetalPaint.Width(MetalPaint.Bold, row.Right, size), y - 4), row.Right, size, ink);
                    _tips.Add((new Rect2(x, y - line, w, line), row.Left + (row.Tip.Length > 0 ? "\n" + row.Tip : "")));
                    used++;
                    continue;
                }
                if (meter is { } m && Metered(row))
                {
                    // the name, its lights, the number
                    var word = Led.WordInk(Lamps(col, row, new Rect2(x + m.X, y - line + 3, m.Wide, line - 6), LedKind.Along));
                    MetalPaint.Text(this, MetalPaint.Face, new Vector2(x, y - 4), row.Left, size, word ?? MetalPaint.InkDim.Lerp(ink, row.Tone == Tone.Calm ? 0.25f : 0.6f));
                    MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x + w - MetalPaint.Width(MetalPaint.Bold, row.Right, size), y - 4), row.Right, size, word ?? ink);
                    var hit = new Rect2(x, y - line, w, line);
                    if (row.Tip.Length > 0) _tips.Add((hit, row.Tip));
                    if (row.Pick != null) _picks.Add((hit, row.Pick));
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
                if (row.Bar != null)
                {
                    float by = y + (lines - 1) * line - 1.5f;
                    Lamps(col, row, new Rect2(x, Dense ? by : by + 1, w, ConsoleLook.Lamp.UnderHigh - (Dense ? 1 : 0)), LedKind.Under);   // closer lines: clear of the words below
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

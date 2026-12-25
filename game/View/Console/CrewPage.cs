using MarsColony.Advice;
using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// The Crew tab: a row of keys (its three pages, who to show, the search) and under it the page. People: a plate for everybody while they are few, the worst
/// off first; past that a list. A click picks somebody, a second one sends the camera to them. Workplaces and Job order are the lists of old.
/// Ids it sends: "tab:PAGE", "person:N" (the page stays open over them).
/// </summary>
public sealed partial class CrewPage : Control
{
    public event Action<string>? Pressed;
    public const string People = "people", Workplaces = "workers", Jobs = "jobs";
    public static bool Is(string tab) => tab is People or Workplaces or Jobs;

    readonly KeyRow _pages = new(), _who = new(), _findKey = new();
    readonly MetalStrip _findStrip = new() { Frame = 3, Visible = false };
    readonly LineEdit _find = new() { PlaceholderText = "Who are you looking for?", CaretBlink = true, ContextMenuEnabled = false };
    readonly MetalStrip _plates = new() { Frame = 3 };
    readonly List<RubberKey> _keys = new();
    readonly RubberKey _back = new() { Latches = false }, _on = new() { Latches = false };
    readonly PeopleList _list = new();
    public WorkGrid Grid { get; } = new();
    public StaffList Staff { get; } = new();

    readonly CrewBoard? _board = CrewBoard.Asked();   // a layout for many people that is being tried out (--crew-layout A, B or C)
    string _page = People, _filter = "all";
    ColonySnapshot? _s;
    GameData _data = null!;
    Portraits _faces = null!;
    int _picked = -1, _first, _fit = 1;
    List<Soul> _all = new(), _shown = new();
    int _workplaces;
    IReadOnlyDictionary<string, BuildingSnap> _byId = new Dictionary<string, BuildingSnap>();

    static readonly Color Lamp = new(1.0f, 0.63f, 0.20f);
    const float StepWide = 20;
    static RowLook KeysLook(float width) => width < 700 ? new(26, 0, 3, 10, 12, 6, 4) : width < 1000 ? new(26, 0, 3, 11, 13, 7, 5) : width < 1300 ? new(29, 0, 3, 12, 15, 9, 6) : new(32, 0, 3, 13, 17, 12, 7);
    float Top => KeysLook(Size.X).High + 3;

    public CrewPage()
    {
        MouseFilter = MouseFilterEnum.Stop;
        foreach (var r in new[] { _pages, _who, _findKey }) AddChild(r);
        _pages.Picked += id => Pressed?.Invoke("tab:" + id);
        _who.Picked += id => { _filter = id; _first = 0; _list.ToTop(); Lay(); };
        _findKey.Picked += _ => Search(true);
        AddChild(_findStrip);
        _findStrip.AddChild(_find);
        foreach (var st in new[] { "normal", "focus", "read_only" }) _find.AddThemeStyleboxOverride(st, new StyleBoxFlat { BgColor = new Color(0.03f, 0.04f, 0.046f), ContentMarginLeft = 8, ContentMarginRight = 6, BorderColor = MetalPaint.Amber with { A = 0.55f }, BorderWidthBottom = 1 });
        _find.TextChanged += _ => { _first = 0; _list.ToTop(); Lay(); };
        _find.TextSubmitted += _ => { if (_shown.Count > 0) { int who = _shown[0].Index; Search(false); Pressed?.Invoke("person:" + who); } };
        _find.GuiInput += e => { if (e is InputEventKey { Pressed: true, Keycode: Key.Escape }) { _find.AcceptEvent(); Search(false); } };
        VisibilityChanged += () => { if (!IsVisibleInTree() && Searching) Search(false); };
        AddChild(_plates);
        _back.Show("‹", null, null, MetalPaint.Amber, null, "Back along the row (the wheel does it too)");
        _on.Show("›", null, null, MetalPaint.Amber, null, "On along the row (the wheel does it too)");
        _back.Pressed += () => Step(-Math.Max(1, _fit - 1));
        _on.Pressed += () => Step(Math.Max(1, _fit - 1));
        _plates.AddKey(_back); _plates.AddKey(_on);
        AddChild(_list);
        _list.Picked += i => Pressed?.Invoke("person:" + i);
        if (_board != null) { AddChild(_board); _board.Picked += i => Pressed?.Invoke("person:" + i); }
        AddChild(Grid); AddChild(Staff);
        Grid.Pressed += id => Pressed?.Invoke(id);
        Staff.Pressed += id => Pressed?.Invoke(id);
    }

    public override void _Ready() => Resized += Lay;

    public void Page(string page) { if (_page == page) return; _page = page; Search(false); Lay(); }

    /// <summary>Everybody as they are now. Picked: whose plate is lit, -1 nobody's.</summary>
    public void Show(ColonySnapshot s, GameData data, Portraits faces, int picked)
    {
        (_s, _data, _faces, _picked) = (s, data, faces, picked);
        _all = CrewBoard.Mixed(Deck.People(s, data));
        _workplaces = s.Buildings.Count(b => b.Work == null && b.OperateSeats > 0);
        if (_page == People) _byId = s.Buildings.ToDictionary(b => b.Id, StringComparer.Ordinal);
        Lay();
    }

    public bool Searching { get; private set; }
    public bool Typing => Searching && _find.HasFocus();

    public void Search(bool open)
    {
        if (Searching == open) { if (open) _find.Edit(); return; }
        Searching = open; _first = 0;
        _find.Text = "";
        if (!open) _find.ReleaseFocus();
        Lay();
        if (open) _find.Edit();
    }

    public override void _Input(InputEvent e)
    {
        if (Typing && e is InputEventMouseButton { Pressed: true } mb && !_findStrip.GetGlobalRect().HasPoint(mb.Position)) _find.ReleaseFocus();
    }

    bool Shows(Soul p, string filter) => filter switch { "free" => p.Free, "unhappy" => p.Mark <= CrewMark.Unhappy, "outside" => p.Outside, _ => true };

    void Lay()
    {
        if (_s == null || Size.X < 50) return;
        var look = KeysLook(Size.X);
        int alive = _all.Count, unhappy = _all.Count(p => Shows(p, "unhappy"));
        string N(int n) => n.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);
        _pages.Show(new KeyFace[]
        {
            new(People, "PEOPLE", null, N(alive), Lamp, MetalPaint.Amber, "Everyone here: what they do, how they feel"),
            new(Workplaces, "WORKPLACES", null, N(_workplaces), Lamp, MetalPaint.Green, "How many work where (U)"),
            new(Jobs, "JOB ORDER", null, null, Lamp, null, "Who does which work first (J)"),
        });
        _pages.Hold(_page, false);
        bool people = _page == People;
        _who.Visible = _findKey.Visible = people && !Searching;
        _findStrip.Visible = people && Searching;
        float gap = Mathf.Min(28, Size.X * 0.02f), find = 0;
        if (people)
        {
            // the search stands at the right end, the filters between it and the pages; a narrow strip keeps only the search's sign
            _findKey.Show(new KeyFace[] { new("search", Size.X < 700 ? "" : "SEARCH", "search", Size.X < 700 ? null : "/", MetalPaint.Amber, MetalPaint.Amber, "Find somebody by name (/)") });
            find = _findKey.Lay(look, Size.X);
            _findKey.Size = new Vector2(find, look.High);
            _findKey.Position = new Vector2(Size.X - find, 0);
            _who.Show(new KeyFace[]
            {
                new("all", "EVERYONE", null, null, Lamp, null, "Everyone, the worst off first"),
                new("free", "FREE", null, N(_all.Count(p => p.Free)), Lamp, MetalPaint.Green, "Nothing to do right now: they take your orders at once"),
                new("unhappy", "UNHAPPY", null, N(unhappy), Lamp, unhappy > 0 ? MetalPaint.Amber : MetalPaint.Green, "Low, fed up, or short of something: each with the reason"),
                new("outside", "OUTSIDE", null, N(_all.Count(p => p.Outside)), Lamp, MetalPaint.Green, "In a suit outside, or aboard a rover"),
            });
            _who.Hold(_filter, false);
        }
        float pages = _pages.Lay(look, people ? (Size.X - find) * 0.46f : Size.X);
        _pages.Size = new Vector2(pages, look.High);
        if (_who.Visible)
        {
            _who.Position = new Vector2(pages + gap, 0);
            _who.Size = new Vector2(_who.Lay(look, Size.X - find - pages - 2 * gap), look.High);
        }
        if (Searching)
        {
            float cap = _findStrip.Cap + 3, wide = Mathf.Min(320, Size.X - pages - gap - 2 * cap);
            _findStrip.Position = new Vector2(Size.X - wide - 2 * cap, 0);
            _findStrip.Size = new Vector2(wide + 2 * cap, look.High);
            _find.AddThemeFontSizeOverride("font_size", look.Font + 1);
            (_find.Position, _find.Size) = (new Vector2(cap, 3), new Vector2(wide, look.High - 6));
            _findStrip.Wells(new[] { new Rect2(_find.Position, _find.Size) });
        }
        foreach (var (c, on) in new (Control, bool)[] { (Grid, _page == Jobs), (Staff, _page == Workplaces) })
            (c.Visible, c.Position, c.Size) = (on, new Vector2(0, Top), new Vector2(Size.X, Size.Y - Top));
        _shown = !people ? new() : Searching ? Found(_find.Text) : _filter == "all" ? _all : _all.Where(p => Shows(p, _filter)).ToList();
        bool plates = people && alive <= ConsoleLook.PlatesMost;
        _plates.Visible = plates && _shown.Count > 0;
        _list.Visible = people && !plates;
        if (_board != null)
        {
            if (_board.Visible = people && !Searching && _filter == "all") _plates.Visible = _list.Visible = false;
            (_board.Position, _board.Size) = (new Vector2(0, Top), new Vector2(Size.X, Size.Y - Top));
            _board.Show(_s, _all, p => Deck.Words(_s, _data, p, _byId), _faces, _picked, _byId);
        }
        if (_plates.Visible) LayPlates();
        if (_list.Visible)
        {
            (_list.Position, _list.Size) = (new Vector2(0, Top), new Vector2(Size.X, Size.Y - Top));
            _list.Show(_shown, p => Deck.Words(_s, _data, p, _byId), _picked);
        }
        QueueRedraw();
    }

    List<Soul> Found(string typed)
    {
        var words = typed.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        // a word starts a part of the name
        bool Fits(string name) => words.All(w => name.StartsWith(w, StringComparison.OrdinalIgnoreCase) || name.Contains(" " + w, StringComparison.OrdinalIgnoreCase));
        return _all.Where(p => Fits(_s!.Colonists[p.Index].Name)).OrderBy(p => _s!.Colonists[p.Index].Name, StringComparer.Ordinal).ToList();
    }

    void Step(int by) { _first += by; Lay(); }

    public override void _GuiInput(InputEvent e)
    {
        if (!_plates.Visible || e is not InputEventMouseButton { Pressed: true } mb || mb.ButtonIndex is not (MouseButton.WheelUp or MouseButton.WheelDown)) return;
        Step(mb.ButtonIndex == MouseButton.WheelUp ? -1 : 1);
        AcceptEvent();
    }

    /// <summary>A plate a person: one row while they all fit, two where the strip is high enough, and small keys at the ends for the rest.</summary>
    void LayPlates()
    {
        float high = Size.Y - Top, cap = _plates.Cap, between = 2 * _plates.Frame + 1, room = Size.X - 2 * cap + 1, least = ConsoleLook.PlateWide(Size.X);
        int across = Math.Max(1, (int)(room / (least + between))), rows = _shown.Count > across && high >= ConsoleLook.PlateTwoRows ? 2 : 1;
        bool more = _shown.Count > across * rows;
        if (more) across = Math.Max(1, (int)((room - 2 * (StepWide + between)) / (least + between)));
        else if (rows == 2) across = Math.Max(across, (_shown.Count + 1) / 2);
        _fit = across * rows;
        _first = Math.Clamp(_first, 0, Math.Max(0, _shown.Count - _fit));
        (_plates.Position, _plates.Size) = (new Vector2(0, Top), new Vector2(Size.X, high));
        int share = more ? across : Math.Max(rows == 2 ? across : Math.Min(_shown.Count, across), Math.Min(across, 4));   // a handful does not blow up to half the strip each
        float wide = Mathf.Floor((room - (more ? 2 * (StepWide + between) : 0)) / share) - between, tall = (high - 2 * _plates.Frame - (rows - 1) * between) / rows;
        float x0 = cap + _plates.Frame + (more ? StepWide + between : 0);
        var wells = new List<Rect2>();
        _back.Visible = _on.Visible = more;
        if (more)
        {
            _back.Disabled = _first == 0; _on.Disabled = _first + _fit >= _shown.Count;
            foreach (var (k, x) in new[] { (_back, cap + _plates.Frame), (_on, Size.X - cap - _plates.Frame - StepWide) })
            {
                (k.Position, k.Size) = (new Vector2(x, _plates.Frame), new Vector2(StepWide, high - 2 * _plates.Frame));
                wells.Add(new Rect2(k.Position, k.Size)); k.QueueRedraw();
            }
        }
        for (int i = 0; i < Math.Max(_fit, _keys.Count); i++)
        {
            if (i >= _keys.Count) AddPlate();
            var k = _keys[i];
            k.Visible = i < _fit && _first + i < _shown.Count;
            if (!k.Visible) continue;
            var p = _shown[_first + i];
            var w = Deck.Words(_s!, _data, p, _byId);
            var r = new Rect2(x0 + i % across * (wide + between), Mathf.Round(_plates.Frame + i / across * (tall + between)), wide, Mathf.Floor(tall));
            if (k.Position != r.Position || k.Size != r.Size) { (k.Position, k.Size) = (r.Position, r.Size); k.QueueRedraw(); }
            k.FontPx = Size.X < 700 ? 12 : rows == 2 || Size.X < 1000 ? 13 : 15;
            k.Show("", null, null, Lamp, null, MetalPaint.Tip($"{w.Name}: {w.Mood}{(w.Why.Length > 0 ? ". " + w.Why : "")}\n{w.Doing}\n{w.Where}\n{(p.Index == _picked ? "Click: the camera goes there" : "Click picks them, a second click goes there")}"));
            k.Person = new RubberKey.Somebody(_faces.Small(_s!.Colonists[p.Index]), w.Name, w.Doing, w.Why.Length > 0 ? w.Why : w.Where, w.Why.Length > 0, w.Mood, ConsoleLook.MarkInk(p.Mark), p.Mood);
            k.Lit = p.Index == _picked;
            wells.Add(r);
        }
        _plates.Wells(wells);
    }

    void AddPlate()
    {
        int at = _keys.Count;
        var k = new RubberKey { Latches = false };
        k.Pressed += () => { if (_first + at < _shown.Count) Pressed?.Invoke("person:" + _shown[_first + at].Index); };
        _keys.Add(k);
        _plates.AddKey(k);
    }

    public override void _Draw()
    {
        if (_page != People || _shown.Count > 0 || _all.Count == 0) return;
        string none = Searching ? "Nobody by that name. Esc closes." : _filter switch { "free" => "Nobody is free right now.", "unhappy" => "Nobody is unhappy. Well done.", "outside" => "Nobody is outside.", _ => "" };
        MetalPaint.Text(this, MetalPaint.Face, new Vector2(12, Top + 28), none, 14, MetalPaint.InkDim);
    }
}

/// <summary>People in a list, one thin row each: a lamp, the name, what they do, where, how they feel. Drawn by hand, and only the rows on the screen: a thousand
/// cost what ten do.</summary>
public sealed partial class PeopleList : Control
{
    public event Action<int>? Picked;
    IReadOnlyList<Soul> _people = Array.Empty<Soul>();
    Func<Soul, SoulWords> _words = null!;
    int _picked, _scroll;
    Vector2 _mouse = new(-1, -1);
    readonly DeckBar _bar = new();
    const float RowH = 19, Gap = 14;

    public PeopleList()
    {
        MouseFilter = MouseFilterEnum.Stop; ClipContents = true; TooltipText = " ";
        MouseDefaultCursorShape = CursorShape.PointingHand;
        AddChild(_bar);
        _bar.Moved += at => { _scroll = Mathf.RoundToInt(at); QueueRedraw(); };
        MouseExited += () => { _mouse = new Vector2(-1, -1); QueueRedraw(); };
    }

    public void Show(IReadOnlyList<Soul> people, Func<Soul, SoulWords> words, int picked)
    {
        (_people, _words, _picked) = (people, words, picked);
        _scroll = Math.Clamp(_scroll, 0, Most);
        QueueRedraw();
    }

    public void ToTop() => _scroll = 0;

    int Across => Math.Max(1, (int)((Size.X - DeckBar.Wide) / ConsoleLook.RowWide));
    int Down => Math.Max(1, (int)(Size.Y / RowH));
    int Lines => (_people.Count + Across - 1) / Across;
    int Most => Math.Max(0, Lines - Down);
    float ColW => (Size.X - DeckBar.Wide - 6) / Across;

    /// <summary>They read across, then down: the worst off stand in the first line.</summary>
    int At(Vector2 p)
    {
        int col = (int)(p.X / ColW), line = (int)(p.Y / RowH), i = (_scroll + line) * Across + col;
        return p.X < 0 || col >= Across || line >= Down || i >= _people.Count ? -1 : i;
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion mm) { _mouse = mm.Position; QueueRedraw(); return; }
        if (e is not InputEventMouseButton { Pressed: true } mb) return;
        AcceptEvent();
        if (mb.ButtonIndex == MouseButton.WheelUp) { _scroll = Math.Max(0, _scroll - 1); QueueRedraw(); }
        else if (mb.ButtonIndex == MouseButton.WheelDown) { _scroll = Math.Min(Most, _scroll + 1); QueueRedraw(); }
        else if (mb.ButtonIndex == MouseButton.Left && At(mb.Position) is var i and >= 0) Picked?.Invoke(_people[i].Index);
    }

    public override string _GetTooltip(Vector2 at)
    {
        if (At(at) is not (var i and >= 0)) return "";
        var w = _words(_people[i]);
        return MetalPaint.Tip($"{w.Name}: {w.Mood}{(w.Why.Length > 0 ? ". " + w.Why : "")}\n{w.Doing}\n{w.Where}");
    }

    public override void _Draw()
    {
        int across = Across, hover = At(_mouse);
        float w = ColW - Gap;
        for (int k = 0; k < Down * across; k++)
        {
            int i = _scroll * across + k;
            if (i >= _people.Count) break;
            var p = _people[i];
            var said = _words(p);
            var r = new Rect2(k % across * ColW, k / across * RowH, w, RowH - 1);
            if (p.Index == _picked) { DrawRect(r, new Color(0.30f, 0.19f, 0.05f, 0.8f)); DrawRect(r, MetalPaint.Amber with { A = 0.7f }, false, 1); }
            else if (i == hover) DrawRect(r, new Color(1, 1, 1, 0.07f));
            else if (k / across % 2 == 1) DrawRect(r, new Color(1, 1, 1, 0.03f));
            var ink = ConsoleLook.MarkInk(p.Mark);
            float y = r.Position.Y + 14, x = r.Position.X;
            DrawCircle(new Vector2(x + 8, r.GetCenter().Y), 3.5f, ink, true, -1, true);
            float name = w * 0.26f, doing = w * 0.40f, last = w - 18 - name - doing;
            MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x + 18, y), MetalPaint.Fit(MetalPaint.Bold, said.Name, 13, name - 6), 13, MetalPaint.Ink);
            MetalPaint.Text(this, MetalPaint.Face, new Vector2(x + 18 + name, y), MetalPaint.Fit(MetalPaint.Face, said.Doing, 13, doing - 6), 13, MetalPaint.InkDim.Lerp(MetalPaint.Ink, 0.4f));
            string end = said.Why.Length > 0 ? said.Why : said.Mood;
            MetalPaint.Text(this, MetalPaint.Face, new Vector2(x + 18 + name + doing, y), MetalPaint.Fit(MetalPaint.Face, end, 13, last), 13, ink);
        }
        _bar.Set(new Rect2(Vector2.Zero, Size), _scroll, Down, Lines);
    }
}

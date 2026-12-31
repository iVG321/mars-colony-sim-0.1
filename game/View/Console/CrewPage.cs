using MarsColony.Advice;
using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// The Crew tab under its keys. People: the drawers (CrewDrawers.cs), and over them, when a group is opened or somebody is searched, that group as a list. A click opens
/// their card and sends the camera to them. Workplaces and Job order are the lists of old. Its four keys stand in the tabs' own metal (DeckBody.cs); only a window
/// too narrow for them there has them here in a row of their own.
/// Ids it sends: "tab:PAGE", "person:N" (their card, in the page's place), "search".
/// </summary>
public sealed partial class CrewPage : Control
{
    public event Action<string>? Pressed;
    public const string People = "people", Workplaces = "workers", Jobs = "jobs";
    public static bool Is(string tab) => tab is People or Workplaces or Jobs;

    static readonly Color Lamp = new(1.0f, 0.63f, 0.20f);
    /// <summary>The page's keys: where each goes, its word, its sign for where the words do not fit, its hover.</summary>
    public static readonly KeyFace[] Keys =
    {
        new(People, "PEOPLE", "people", null, Lamp, null, "Everybody here, by what they do and what is wrong"),
        new(Workplaces, "WORKPLACES", "workplaces", null, Lamp, null, "How many work where (U)"),
        new(Jobs, "JOB ORDER", "tab_jobs", null, Lamp, null, "Who does which work first (J)"),
        new("search", "SEARCH", "search", "/", Lamp, MetalPaint.Amber, "Find somebody by name (/)"),
    };

    readonly KeyRow _keys = new() { Visible = false };
    readonly CrewDrawers _drawers = new();
    readonly PersonCard _who = new();
    readonly MetalStrip _head = new() { Frame = 3, Visible = false };
    readonly SunkDisplay _title = new() { FontPx = 14 };
    readonly LineEdit _find = new() { PlaceholderText = "Who are you looking for?", CaretBlink = true, ContextMenuEnabled = false };
    readonly RubberKey _back = new() { Latches = false };
    readonly PeopleList _list = new() { Visible = false };
    public WorkGrid Grid { get; } = new();
    public StaffList Staff { get; } = new();

    string _page = People;
    ColonySnapshot? _s;
    GameData _data = null!;
    Portraits _faces = null!;
    int _picked = -1;
    (int Drawer, int Row)? _group;               // the group that is open as a list
    List<Soul> _all = new();
    IReadOnlyDictionary<string, BuildingSnap> _byId = new Dictionary<string, BuildingSnap>();
    static readonly RowLook KeysLook = new(26, 0, 3, 11, 13, 7, 5);
    const float HeadH = 26;
    /// <summary>Up to so many people the page is one list, with a face, their rest and a day-off key on every row.</summary>
    const int Handful = 12;

    /// <summary>No room for the page's keys beside the tabs: they stand here, over the page.</summary>
    public bool OwnKeys { get => _keys.Visible; set { if (_keys.Visible == value) return; _keys.Visible = value; Lay(); } }
    /// <summary>From the page's edges to the words of its lists, left and right alike, and from its top to their heads.</summary>
    public Vector2 Inset { get => _inset; set { if (_inset == value) return; _inset = value; Lay(); } }
    Vector2 _inset = new(RowPad, 0);
    const float RowPad = 4;     // how far the shade behind a row reaches past its words
    /// <summary>The key that is down.</summary>
    public string KeyDown => Searching ? "search" : _page;

    public CrewPage()
    {
        MouseFilter = MouseFilterEnum.Pass;
        _keys.Show(Keys);
        _keys.Picked += Key;
        AddChild(_keys);
        AddChild(_drawers);
        _drawers.Words = p => Deck.Words(_s!, _data, CrewRules.Lines, p, _byId);
        _drawers.Picked += i => Pressed?.Invoke("person:" + i);
        _drawers.Opened += (d, r) => { _group = (d, r); _list.ToTop(); Lay(); };
        _drawers.Over += Hover;
        AddChild(_head);
        _head.AddChild(_title); _head.AddChild(_find);
        _back.Show("BACK", null, null, MetalPaint.Amber, null, "Back to the drawers (Esc)");
        _back.Pressed += () => Back();
        _head.AddKey(_back);
        foreach (var st in new[] { "normal", "focus", "read_only" }) _find.AddThemeStyleboxOverride(st, new StyleBoxFlat { BgColor = new Color(0.03f, 0.04f, 0.046f), ContentMarginLeft = 8, ContentMarginRight = 6, BorderColor = MetalPaint.Amber with { A = 0.55f }, BorderWidthBottom = 1 });
        _find.TextChanged += _ => { _list.ToTop(); Lay(); };
        _find.TextSubmitted += _ => { if (Found() is { Count: > 0 } f) { int who = f[0].Index; Search(false); Pressed?.Invoke("person:" + who); } };
        _find.GuiInput += e => { if (e is InputEventKey { Pressed: true, Keycode: Godot.Key.Escape }) { _find.AcceptEvent(); Search(false); } };
        VisibilityChanged += () => { if (!IsVisibleInTree()) { Back(); Hover(-1, default); } };
        AddChild(_list);
        _list.Picked += i => Pressed?.Invoke("person:" + i);
        _list.DayOff += i => Pressed?.Invoke("dayoff:" + i);
        AddChild(Grid); AddChild(Staff);
        Grid.Pressed += id => Pressed?.Invoke(id);
        Staff.Pressed += id => Pressed?.Invoke(id);
        AddChild(_who);
    }

    public override void _Ready() => Resized += Lay;

    /// <summary>One of the page's keys was pressed, here or beside the tabs.</summary>
    public void Key(string id) => Pressed?.Invoke(id == "search" ? "search" : "tab:" + id);

    public void Page(string page) { if (_page == page) { if (page == People) Back(); return; } _page = page; Back(); Lay(); }

    /// <summary>Everybody as they are now. picked: who is selected, -1 nobody; times: how fast the game runs.</summary>
    public void Show(ColonySnapshot s, GameData data, Portraits faces, int picked, double times)
    {
        (_s, _data, _faces, _picked) = (s, data, faces, picked);
        if (_page != People) { Lay(); return; }
        _all = Deck.People(s, data, CrewRules.Lines);
        _byId = s.Buildings.ToDictionary(b => b.Id, StringComparer.Ordinal);
        Lay();
        if (_drawers.Visible) _drawers.Show(s, _all, faces, picked, times);
        if (_drawers.Visible && _over >= 0) Hover(_over, _overAt);
    }

    /// <summary>Another tab is open: only the faces are made ready.</summary>
    public void Prepare(ColonySnapshot s, Portraits faces) => _drawers.Prepare(s, faces);

    int _over = -1;
    Rect2 _overAt;
    void Hover(int who, Rect2 at)
    {
        (_over, _overAt) = (who, at);
        int n = who < 0 || _s == null ? -1 : _all.FindIndex(p => p.Index == who);
        if (n < 0) { _who.Show(null, null, default, 0); return; }
        var p = _all[n];
        _who.Show(Deck.Words(_s!, _data, CrewRules.Lines, p, _byId), _faces.Small(_s!.Colonists[who]), at.Position + _drawers.Position + new Vector2(at.Size.X / 2, 0), Size.X, ConsoleLook.MarkInk(p.Mark), who == _picked);
    }

    public bool Searching { get; private set; }
    public bool Typing => Searching && _find.HasFocus();

    public void Search(bool open)
    {
        if (Searching == open) { if (open) _find.Edit(); return; }
        Searching = open; _group = null;
        _find.Text = "";
        if (!open) _find.ReleaseFocus();
        _list.ToTop();
        Lay();
        KeysChanged?.Invoke();
        if (open) _find.Edit();
    }
    /// <summary>Another of its keys is down.</summary>
    public event Action? KeysChanged;

    /// <summary>A list or the search closes, the drawers are back. False: there was none.</summary>
    public bool Back()
    {
        if (Searching) { Search(false); return true; }
        if (_group == null) return false;
        _group = null;
        Lay();
        return true;
    }

    public override void _Input(InputEvent e)
    {
        if (Typing && e is InputEventMouseButton { Pressed: true } mb && !_head.GetGlobalRect().HasPoint(mb.Position)) _find.ReleaseFocus();
    }

    void Lay()
    {
        if (Size.X < 50) return;
        float top = 0;
        if (_keys.Visible)
        {
            _keys.Hold(KeyDown, false);
            _keys.Size = new Vector2(_keys.Lay(KeysLook, Size.X), KeysLook.High);
            top = KeysLook.High + 2;
        }
        foreach (var (c, on) in new (Control, bool)[] { (Grid, _page == Jobs), (Staff, _page == Workplaces) })
            (c.Visible, c.Position, c.Size) = (on, new Vector2(_inset.X - RowPad, top + _inset.Y), new Vector2(Mathf.Max(0, Size.X - 2 * (_inset.X - RowPad)), Size.Y - top - _inset.Y));
        // a handful of people: everybody in one list from the start, with how rested they are and their day off. The drawers are for a crowd
        bool people = _page == People, few = people && _all.Count is > 0 and <= Handful && !Searching && _group == null, list = people && (Searching || _group != null);
        _drawers.Position = new Vector2(0, top);
        _drawers.Size = new Vector2(Size.X, Size.Y - top);
        bool back = !_drawers.Visible && people && !list && !few;
        _drawers.Visible = people && !list && !few;
        if (!_drawers.Visible) Hover(-1, default);
        _head.Visible = list;
        _list.Visible = list || few;
        if (few && _s != null)
        {
            (_list.Position, _list.Size) = (new Vector2(_inset.X - RowPad, top + 3), new Vector2(Size.X - 2 * (_inset.X - RowPad), Size.Y - top - 3));
            _list.Show(_all.OrderBy(p => p.Index).ToList(), p => Deck.Words(_s, _data, CrewRules.Lines, p, _byId), _picked, _s, _faces);   // always in the same order: a row stays where it is
        }
        if (back && _s != null) _drawers.Show(_s, _all, _faces, _picked, 1);
        if (!list || _s == null) return;
        var shown = Searching ? Found() : _drawers.In(_group!.Value.Drawer, _group.Value.Row);
        float cap = _head.Cap, high = HeadH - 6, key = 64, find = Mathf.Min(300, Size.X * 0.4f);
        (_head.Position, _head.Size) = (new Vector2(0, top), new Vector2(Size.X, HeadH));
        _find.Visible = Searching;
        (_find.Position, _find.Size) = (new Vector2(cap + 3, 3), new Vector2(find, high));
        _find.AddThemeFontSizeOverride("font_size", 14);
        float x = Searching ? cap + find + 10 : cap + 3;
        (_title.Position, _title.Size) = (new Vector2(x, 3), new Vector2(Mathf.Min(360, Size.X - x - key - 2 * cap - 14), high));
        (_back.Position, _back.Size) = (new Vector2(Size.X - cap - 3 - key, 3), new Vector2(key, high));
        _back.FontPx = 12;
        var wells = new List<Rect2> { new(_title.Position, _title.Size), new(_back.Position, _back.Size) };
        if (Searching) wells.Insert(0, new Rect2(_find.Position, _find.Size));
        _head.Wells(wells);
        string many = shown.Count.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);
        if (Searching) _title.Say(shown.Count == 0 ? "Nobody by that name" : shown.Count == 1 ? "1 person" : many + " people");
        else
        {
            var d = CrewRules.Drawers[_group!.Value.Drawer];
            _title.Say($"{d.Name}{(_group.Value.Row >= 0 ? ", " + d.Rows[_group.Value.Row] : "")}: {many}", d.Ink);
        }
        (_list.Position, _list.Size) = (new Vector2(_inset.X - RowPad, top + HeadH + 3), new Vector2(Size.X - 2 * (_inset.X - RowPad), Size.Y - top - HeadH - 3));
        _list.Show(shown, p => Deck.Words(_s, _data, CrewRules.Lines, p, _byId), _picked, _s, null);
    }

    List<Soul> Found()
    {
        var words = _find.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        // a word starts a part of the name
        bool Fits(string name) => words.All(w => name.StartsWith(w, StringComparison.OrdinalIgnoreCase) || name.Contains(" " + w, StringComparison.OrdinalIgnoreCase));
        return _all.Where(p => Fits(_s!.Colonists[p.Index].Name)).OrderBy(p => _s!.Colonists[p.Index].Name, StringComparer.Ordinal).ToList();
    }
}

/// <summary>Who the mouse is on, over the strip: a bigger face, the name, what they do, where and until when, and all that is wrong.</summary>
public sealed partial class PersonCard : Control
{
    SoulWords? _w;
    Texture2D? _face;
    Color _ink;
    bool _picked;
    const float Rim = 6, Pic = 84, Above = 6, Wide = 320;

    public PersonCard() { MouseFilter = MouseFilterEnum.Ignore; TextureRepeat = TextureRepeatEnum.Enabled; Visible = false; }

    /// <summary>at: the middle of the top of their face; room: the width it may use.</summary>
    public void Show(SoulWords? w, Texture2D? face, Vector2 at, float room, Color ink = default, bool picked = false)
    {
        (_w, _face, _ink, _picked) = (w, face, ink, picked);
        Visible = w != null;
        if (w == null) return;
        Size = new Vector2(Wide, Mathf.Max(Pic + 2 * Rim + 16, 2 * Rim + 74 + 16 * w.Ills.Count));
        // over the whole strip, whatever row they are in: it never lies on the faces beside them
        Position = new Vector2(Mathf.Round(Mathf.Clamp(at.X - Wide / 2, 0, Mathf.Max(0, room - Wide))), -Size.Y - ConsoleDeckTop - Above);
        QueueRedraw();
    }

    /// <summary>From this page's top to over the strip's trim.</summary>
    float ConsoleDeckTop => GetParent<Control>().Position.Y + 14;

    public override void _Draw()
    {
        if (_w is not { } w) return;
        var all = new Rect2(Vector2.Zero, Size);
        for (int i = 1; i <= 3; i++) DrawRect(all.Grow(i * 3), new Color(0, 0, 0, 0.10f));
        WornMetal.Plate(this, MetalPaint.Chamfer(all, 6), new Color(0.50f, 0.485f, 0.47f), new Vector2(2600, 30), 0.8f);
        SunkDisplay.Glass(this, all.Grow(-Rim));
        var well = new Rect2(Rim + 8, Rim + 8, Pic, Pic);
        if (_face != null) DrawTextureRect(_face, well, false);
        DrawRect(well, _ink with { A = 0.8f }, false, 1.5f);
        float x = well.End.X + 11, room = Size.X - x - Rim - 8, y = Rim + 21;
        float mood = MetalPaint.Width(MetalPaint.Face, w.Mood, 13);
        MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x, y), MetalPaint.Fit(MetalPaint.Bold, w.Name, 16, room - mood - 8), 16, MetalPaint.Ink);
        MetalPaint.Text(this, MetalPaint.Face, new Vector2(Size.X - Rim - 8 - mood, y), w.Mood, 13, MetalPaint.InkDim);
        y += 19;
        MetalPaint.Text(this, MetalPaint.Face, new Vector2(x, y), MetalPaint.Fit(MetalPaint.Face, w.Doing, 14, room), 14, MetalPaint.Ink with { A = 0.9f });
        y += 17;
        MetalPaint.Text(this, MetalPaint.Face, new Vector2(x, y), MetalPaint.Fit(MetalPaint.Face, w.Where, 13, room), 13, MetalPaint.InkDim);
        y += 18;
        foreach (var (text, red) in w.Ills)
        {
            var ink = red ? MetalPaint.Red : MetalPaint.Amber;
            DrawCircle(new Vector2(x + 4, y - 4.5f), 3, ink, true, -1, true);
            MetalPaint.Text(this, MetalPaint.Face, new Vector2(x + 13, y), MetalPaint.Fit(MetalPaint.Face, text, 13, room - 13), 13, ink);
            y += 16;
        }
        if (w.Ills.Count < 2) MetalPaint.Text(this, MetalPaint.Face, new Vector2(x, Size.Y - Rim - 7), _picked ? "Click: the camera goes there" : "Click picks them, again goes there", 12, MetalPaint.InkFaint);
    }
}

/// <summary>People in a list, one thin row each: a lamp, the name, what they do, how they feel, how rested they are, and the key for a day off. Drawn by hand, and only the rows on the screen: a thousand
/// cost what ten do.</summary>
public sealed partial class PeopleList : Control
{
    public event Action<int>? Picked;
    /// <summary>The key at a row's end: the day off for them, or back to work.</summary>
    public event Action<int>? DayOff;
    ColonySnapshot _s = null!;
    Portraits? _faces;
    readonly LedBoard _leds = new();
    IReadOnlyList<Soul> _people = Array.Empty<Soul>();
    Func<Soul, SoulWords> _words = null!;
    int _picked, _scroll;
    Vector2 _mouse = new(-1, -1);
    readonly DeckBar _bar = new();
    /// <summary>With faces the rows are higher: there are only a few.</summary>
    float RowH => _faces != null ? 23 : 19;
    const float Gap = 14, KeyW = 66, RestW = 126, LampsW = 50;

    public PeopleList()
    {
        MouseFilter = MouseFilterEnum.Stop; ClipContents = true; TooltipText = " ";
        MouseDefaultCursorShape = CursorShape.PointingHand;
        AddChild(_leds);
        AddChild(_bar);
        _bar.Moved += at => { _scroll = Mathf.RoundToInt(at); QueueRedraw(); };
        MouseExited += () => { _mouse = new Vector2(-1, -1); QueueRedraw(); };
    }

    public void Show(IReadOnlyList<Soul> people, Func<Soul, SoulWords> words, int picked, ColonySnapshot s, Portraits? faces)
    {
        (_people, _words, _picked, _s, _faces) = (people, words, picked, s, faces);
        _scroll = Math.Clamp(_scroll, 0, Most);
        QueueRedraw();
    }

    public void ToTop() => _scroll = 0;

    int Across => _faces != null && _people.Count <= Down ? 1 : Math.Max(1, (int)((Size.X - DeckBar.Wide) / Math.Max(520, ConsoleLook.RowWide)));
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
        else if (mb.ButtonIndex == MouseButton.Left && At(mb.Position) is var i and >= 0)
        {
            if (OnKey(mb.Position)) { if (!_s.Colonists[_people[i].Index].Child) DayOff?.Invoke(_people[i].Index); }
            else Picked?.Invoke(_people[i].Index);
        }
    }

    /// <summary>Is the mouse on the key at the end of a row?</summary>
    bool OnKey(Vector2 p) => p.X % ColW is var x && x >= ColW - Gap - KeyW && x <= ColW - Gap;

    public override string _GetTooltip(Vector2 at)
    {
        if (At(at) is not (var i and >= 0)) return "";
        var c = _s.Colonists[_people[i].Index];
        if (OnKey(at) && !c.Child) return MetalPaint.Tip(double.IsNaN(c.OffTillS) ? "Off till the next morning: they rest, eat and wash. Given in the evening, it is all of tomorrow" : "They have the day off. Press to call them back to work");
        var w = _words(_people[i]);
        return MetalPaint.Tip($"{w.Name}: {w.Mood}{(w.Why.Length > 0 ? ". " + w.Why : "")}\n{w.Doing}\n{w.Where}");
    }

    public override void _Draw()
    {
        int across = Across, hover = At(_mouse);
        float w = ColW - Gap;
        _leds.Begin();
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
            float y = r.Position.Y + (RowH + 9) / 2, x = r.Position.X;
            var c = _s.Colonists[p.Index];
            DrawCircle(new Vector2(x + 8, r.GetCenter().Y), 3.5f, ink, true, -1, true);
            if (_faces != null) { DrawTextureRect(_faces.Small(c), new Rect2(x + 18, r.Position.Y + 1, RowH - 3, RowH - 3), false); x += RowH + 2; }
            float text = r.End.X - x - 18 - RestW - KeyW - 10, name = text * 0.26f, doing = text * 0.44f, last = text - name - doing - 8;
            MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x + 18, y), MetalPaint.Fit(MetalPaint.Bold, said.Name, 13, name - 6), 13, MetalPaint.Ink);
            MetalPaint.Text(this, MetalPaint.Face, new Vector2(x + 18 + name, y), MetalPaint.Fit(MetalPaint.Face, said.Doing, 13, doing - 6), 13, MetalPaint.InkDim.Lerp(MetalPaint.Ink, 0.4f));
            string end = said.Why.Length > 0 ? said.Why : said.Mood;
            MetalPaint.Text(this, MetalPaint.Face, new Vector2(x + 18 + name + doing, y), MetalPaint.Fit(MetalPaint.Face, end, 13, last), 13, ink);
            // how rested they are, as on their card, and the day off
            float rx = r.End.X - KeyW - 8 - RestW;
            var hue = _leds.Put("rest" + p.Index, new Rect2(rx, r.GetCenter().Y - 4, LampsW, 8), LedKind.Along, c.Rested, Meter.Level, Tone.Calm, ConsoleLook.LedNeeds.GetValueOrDefault("rest"));
            MetalPaint.Text(this, MetalPaint.Bold, new Vector2(rx + LampsW + 7, y), $"Rest {Mathf.RoundToInt((float)c.Rested * 100)}%", 13, hue is not (Led.Hue.Low or Led.Hue.Bad) ? MetalPaint.Ink : Led.Ink(hue));
            if (c.Child) continue;
            bool off = !double.IsNaN(c.OffTillS), over = i == hover && OnKey(_mouse);
            var key = new Rect2(r.End.X - KeyW, r.Position.Y + 1, KeyW, r.Size.Y - 2);
            DrawRect(key, off ? new Color(0.34f, 0.21f, 0.05f) : over ? new Color(0.22f, 0.24f, 0.26f) : new Color(0.13f, 0.14f, 0.15f));
            DrawRect(key, off ? MetalPaint.Amber : MetalPaint.InkDim with { A = over ? 0.9f : 0.45f }, false, 1);
            float kw = MetalPaint.Width(MetalPaint.Bold, "DAY OFF", 12);
            MetalPaint.Text(this, MetalPaint.Bold, new Vector2(key.GetCenter().X - kw / 2, key.GetCenter().Y + 4.5f), "DAY OFF", 12, off ? MetalPaint.Amber : MetalPaint.Ink with { A = 0.85f });
        }
        _leds.End();
        _bar.Set(new Rect2(Vector2.Zero, Size), _scroll, Down, Lines);
    }
}

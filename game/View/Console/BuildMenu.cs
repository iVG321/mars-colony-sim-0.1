using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>Where a kind stands for the player: it can go up now, something is short, no kit is here, or the tech map holds it back.</summary>
public enum BuildState { Ready, Short, NoKit, Locked }

/// <summary>One kind in the build menu. Badge: its state in a few words (on the card); Says: the same in a sentence and what to do about it
/// (in the detail pane); Costs: what it takes, each line with what is here; Blurb: what it is. Hinted: HALE-9's card asks for this one now. Kits: how many are on the pad.
/// Early: short of something that is being made here, so it can be placed now and gets the rest as it comes. Stands: one of them is up already. Tier: its place in the group (0: none); Shut: that tier is not open yet. HintWhy: why HALE-9 asks for it, one line.</summary>
public sealed record BuildChip(string Kind, string Name, string Group, string? Thumb, BuildState State, string Badge, string Says, string Blurb, IReadOnlyList<DeckRow> Costs, bool Hinted = false, int Kits = 0, bool Bends = false)
{
    public bool Early { get; init; }
    /// <summary>What it is short of is made here, but not for a good while: no business of Ready now.</summary>
    public bool Far { get; init; }
    public bool Stands { get; init; }
    /// <summary>Its key works: everything is here, or comes by itself.</summary>
    public bool Goes => State == BuildState.Ready || Early;
    public int Tier { get; init; }
    public bool Shut { get; init; }
    public string HintWhy { get; init; } = "";
    /// <summary>What it needs from the colony before it is any use (data: a building's waits), or empty; Warns: it does nothing till then.</summary>
    public string Waits { get; init; } = "";
    public bool WaitsWarns { get; init; }
}

/// <summary>The kind being placed: its card, what the ghost says about the spot under the mouse (empty: the mouse is off the ground) and whether it fits there.</summary>
public sealed record PlacingNow(BuildChip Chip, string Words, bool Fits);

/// <summary>
/// The Build tab: a row of group keys ("Ready now" first, then air, water, power...) with the search at its end, and under it one row of big rubber keys, a kind each, with
/// its picture, its name and whether it can go up. What it takes and what it is stands on a card over the strip (<see cref="BuildCard"/>) for the key
/// under the mouse, else for the one HALE-9 asks for, which is lit. A click starts placing; the tab then shows that one kind and what the ghost says.
/// The tiers of a group that are not open yet fold into one slim key at its end. The wheel runs along a row that is longer than the strip. Only the keys on screen exist.
/// </summary>
public sealed partial class BuildMenu : Control
{
    public event Action<string>? KindPressed;
    /// <summary>The kind the card over the strip is about (null: none), and where its key starts.</summary>
    public event Action<BuildChip?, float>? Looks;
    const string ReadyGroup = "ready", SearchGroup = "search";
    /// <summary>The order a colony needs them in; a group the data adds later follows these.</summary>
    internal static readonly string[] Order = { "air", "water", "power", "food", "habitat", "industry", "research", "vehicles" };

    readonly KeyRow _tabs = new();
    readonly MetalStrip _row = new() { Frame = 3 };
    readonly List<RubberKey> _keys = new();
    readonly RubberKey _back = new() { Latches = false }, _on = new() { Latches = false }, _later = new() { Latches = false };
    readonly HashSet<string> _spread = new(StringComparer.Ordinal);   // the groups whose later tiers the player has spread out
    List<BuildChip> _shut = new();                                     // what the slim key stands for
    bool _opened, _overLater;
    readonly MetalStrip _findStrip = new() { Frame = 3, Visible = false };
    readonly LineEdit _find = new() { PlaceholderText = "What do you want to build?", CaretBlink = true, ContextMenuEnabled = false };
    readonly SunkDisplay _found = new();
    static readonly Dictionary<string, Texture2D?> _thumbs = new(StringComparer.Ordinal);
    IReadOnlyList<BuildChip> _all = Array.Empty<BuildChip>();
    List<BuildChip> _shown = new();
    List<(string Group, int Ready, int Total)> _groups = new();
    PlacingNow? _placing;
    string _group = ReadyGroup;
    string? _over;      // the kind under the mouse
    int _first;         // the first key on screen
    int _fit = 1;       // how many there is room for

    /// <summary>The search field is open: what is typed goes into it.</summary>
    public bool Searching { get; private set; }

    /// <summary>The group keys, by the room there is: a size under the tabs above them.</summary>
    static RowLook GroupLook(float width) => width < 1000 ? new(26, 0, 3, 11, 13, 7, 4) : width < 1300 ? new(29, 0, 3, 12, 15, 8, 5) : new(32, 0, 3, 13, 17, 11, 6);
    float Top => GroupLook(Size.X).High + 3;
    float KeyWide => Size.X < 1000 ? 156 : Size.X < 1300 ? 172 : 190;
    float StepWide => ConsoleLook.ArrowWide(Size.X);
    const float LaterWide = 74;

    /// <summary>The key HALE-9 asks for burns on screen now: his own key goes dark for it.</summary>
    public bool Glows => IsVisibleInTree() && _row.Visible && _keys.Any(k => k.Visible && k.Lit);

    /// <summary>The tab has just been opened: its row starts at the first key, on the group with what HALE-9 asks for.</summary>
    public void Opened() { _opened = true; _first = 0; }

    public BuildMenu()
    {
        MouseFilter = MouseFilterEnum.Stop;
        AddChild(_tabs);
        _tabs.Picked += Pick;
        AddChild(_row);
        _back.Pressed += () => Step(-Math.Max(1, _fit - 1));
        _on.Pressed += () => Step(Math.Max(1, _fit - 1));
        _later.Pressed += () => { if (!_spread.Remove(_group)) _spread.Add(_group); _overLater = false; Lay(); };
        _later.MouseEntered += () => { _overLater = true; Look(); };
        _later.MouseExited += () => { _overLater = false; Look(); };
        _row.AddKey(_back); _row.AddKey(_on); _row.AddKey(_later);
        AddChild(_findStrip);
        _findStrip.AddChild(_find); _findStrip.AddChild(_found);
        foreach (var st in new[] { "normal", "focus", "read_only" }) _find.AddThemeStyleboxOverride(st, new StyleBoxFlat { BgColor = new Color(0.03f, 0.04f, 0.046f), ContentMarginLeft = 8, ContentMarginRight = 6, BorderColor = MetalPaint.Amber with { A = 0.55f }, BorderWidthBottom = 1 });
        _find.TextChanged += _ => { _first = 0; _over = null; Lay(); };
        _find.TextSubmitted += _ => { if (_shown.Count > 0) { string kind = _shown[0].Kind; Search(false); KindPressed?.Invoke(kind); } };
        _find.GuiInput += e => { if (e is InputEventKey { Pressed: true, Keycode: Key.Escape }) { _find.AcceptEvent(); Search(false); } };
        VisibilityChanged += () => { if (IsVisibleInTree()) _first = 0; else if (Searching) Search(false); };
    }

    public override void _Ready() => Resized += Lay;

    public void Show(IReadOnlyList<BuildChip> chips, PlacingNow? placing)
    {
        _all = chips;
        _placing = placing;
        _groups = chips.GroupBy(c => c.Group).Select(g => (g.Key, g.Count(c => c.Goes), g.Count()))
            .OrderBy(g => Array.IndexOf(Order, g.Key) is var i and >= 0 ? i : Order.Length).ToList();
        _groups.Insert(0, (ReadyGroup, _groups.Sum(g => g.Ready), 0));
        if (_opened)
        {
            _opened = false;
            if (chips.FirstOrDefault(c => c.Hinted) is { } asked)
            {
                _group = Members(ReadyGroup).Contains(asked) ? ReadyGroup : asked.Group;
                if (asked.Shut) _spread.Add(asked.Group);
                _first = 0;
            }
        }
        Lay();
    }

    /// <summary>Opens the search field in place of the group keys, or closes it.</summary>
    public void Search(bool open)
    {
        if (Searching == open) { if (open) _find.Edit(); return; }
        Searching = open;
        _first = 0; _over = null;
        _find.Text = "";
        if (!open) _find.ReleaseFocus();
        Lay();
        if (open) _find.Edit();
    }

    /// <summary>A click elsewhere: the letters go to the game again.</summary>
    public override void _Input(InputEvent e)
    {
        if (Searching && _find.HasFocus() && e is InputEventMouseButton { Pressed: true } mb && !_findStrip.GetGlobalRect().HasPoint(mb.Position)) _find.ReleaseFocus();
    }

    IEnumerable<BuildChip> Members(string group)
        => group == ReadyGroup ? _groups.Skip(1).SelectMany(g => _all.Where(c => c.Group == g.Group && (c.Goes || c.Kits > 0 && !c.Far))).OrderByDescending(c => c.Hinted).ThenBy(c => c.State)
            : _all.Where(c => c.Group == group).OrderBy(c => c.Tier == 0 ? 1.5f : c.Tier);

    /// <summary>Every kind in the menu that answers to all the words typed: by its name first, then by what people call it (data/console.json), its group, and last by what is said of it.
    /// Of two that answer as well, one that can go up now stands first.</summary>
    IEnumerable<BuildChip> Finds(string typed)
    {
        var words = typed.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return _groups.Skip(1).SelectMany(g => _all.Where(c => c.Group == g.Group));
        static int In(string text, string word)
        {
            int at = text.IndexOf(word, StringComparison.OrdinalIgnoreCase);
            for (; at >= 0; at = text.IndexOf(word, at + 1, StringComparison.OrdinalIgnoreCase)) if (at == 0 || !char.IsLetterOrDigit(text[at - 1])) return at == 0 ? 0 : 1;
            return -1;
        }
        int Rank(BuildChip c)
        {
            int worst = 0;
            foreach (var w in words)
            {
                int name = In(c.Name, w);
                int rank = name >= 0 ? name : ConsoleLook.Everyday.TryGetValue(c.Kind, out var said) && In(said, w) >= 0 ? 2 : In(c.Group, w) >= 0 ? 3 : w.Length > 2 && In(c.Blurb, w) >= 0 ? 4 : 99;
                worst = Math.Max(worst, rank);
            }
            return worst;
        }
        return _all.Select((c, i) => (C: c, Rank: Rank(c), At: i)).Where(x => x.Rank < 99).OrderBy(x => x.Rank).ThenBy(x => x.C.State).ThenBy(x => x.At).Select(x => x.C);
    }

    void Lay()
    {
        bool list = _placing == null;
        _tabs.Visible = list && !Searching;
        _findStrip.Visible = list && Searching;
        _row.Visible = list;
        var look = GroupLook(Size.X);
        if (_tabs.Visible)
        {
            _tabs.Show(_groups.Select(g => new KeyFace(g.Group, (g.Group == ReadyGroup ? "Ready now" : g.Group).ToUpperInvariant(), g.Group, g.Ready.ToString(), Swatch(g.Group), Swatch(g.Group),
                g.Group == ReadyGroup ? "Everything that can go up now, then the kits on the pad that wait for something" : $"{Capital(g.Group)}: {g.Ready} of {g.Total} can go up now"))
                .Append(new KeyFace(SearchGroup, "SEARCH", SearchGroup, "/", MetalPaint.Amber, MetalPaint.Amber, "Find anything to build by its name or an everyday word (/)")).ToList());
            _tabs.Hold(_group, false);
            _tabs.Lay(look, Size.X);
            _tabs.Size = new Vector2(Size.X, look.High);     // plain metal to the end, as over and under it
        }
        _shown = !list ? new List<BuildChip>() : Searching ? Finds(_find.Text).ToList() : Members(_group).ToList();
        _shut = list && !Searching && _group != ReadyGroup ? _shown.Where(c => c.Shut).ToList() : new List<BuildChip>();
        if (_shut.Count > 0 && !_spread.Contains(_group)) _shown.RemoveAll(c => c.Shut);
        if (_findStrip.Visible)
        {
            float cap = _findStrip.Cap + 3, h = look.High - 6, wide = Mathf.Min(300, Size.X * 0.4f), told = Mathf.Min(420, Size.X - wide - 2 * cap - 8);
            _findStrip.Size = new Vector2(2 * cap + wide + 7 + told, look.High);
            _find.AddThemeFontSizeOverride("font_size", look.Font + 1);
            (_find.Position, _find.Size) = (new Vector2(cap, 3), new Vector2(wide, h));
            (_found.Position, _found.Size, _found.FontPx) = (new Vector2(cap + wide + 7, 3), new Vector2(told, h), look.Font);
            _findStrip.Wells(new[] { new Rect2(_find.Position, _find.Size), new Rect2(_found.Position, _found.Size) });
            _found.Say(_shown.Count == 0 ? "Nothing by that name. Esc closes." : $"{_shown.Count} found. Enter picks the first, Esc closes.");
        }
        LayRow();
        QueueRedraw();
    }

    /// <summary>The row of kinds: the keys that fit, and an arrow key at each end, with how many are hidden there, when there are more.</summary>
    void LayRow()
    {
        float high = Size.Y - Top, cap = _row.Cap, between = 2 * _row.Frame + 1;
        (_row.Position, _row.Size) = (new Vector2(0, Top), new Vector2(Size.X, high));
        float room = Size.X - 2 * cap + 1 - (_shut.Count > 0 ? LaterWide + between : 0);
        int all = Math.Max(1, (int)(room / (KeyWide + between)));
        bool more = _shown.Count > all;
        if (more) all = Math.Max(1, (int)((room - 2 * (StepWide + between)) / (KeyWide + between)));
        _fit = all;
        _first = Math.Clamp(_first, 0, Math.Max(0, _shown.Count - all));
        // the keys share the row's whole width, so a full one ends where the strip does
        float each = (room - (more ? 2 * (StepWide + between) : 0)) / all, x = cap + _row.Frame, y = _row.Frame, h = high - 2 * _row.Frame;
        var wells = new List<Rect2>();
        _back.Visible = _on.Visible = _row.Visible && more;
        _later.Visible = _row.Visible && _shut.Count > 0;
        void Put(RubberKey k, float w) { (k.Position, k.Size) = (new Vector2(x, y), new Vector2(w, h)); wells.Add(new Rect2(k.Position, k.Size)); x += w + between; k.QueueRedraw(); }
        void Arrow(RubberKey k, string sign, int hidden, string way)
        {
            (k.FontPx, k.UnderPx) = (ConsoleLook.ArrowPx, ConsoleLook.ArrowCountPx);
            k.Disabled = hidden == 0;
            k.Show(sign, null, null, MetalPaint.Amber, hidden > 0 ? MetalPaint.Amber : null, hidden > 0 ? $"{hidden} more {way} (the wheel does it too)" : "This is the end of the row", hidden > 0 ? hidden.ToString() : "");
            Put(k, StepWide);
        }
        if (more) Arrow(_back, "‹", _first, "back this way");
        for (int i = 0; i < Math.Max(all, _keys.Count); i++)
        {
            if (i >= _keys.Count) AddKind();
            var k = _keys[i];
            int at = _first + i;
            k.Visible = i < all && at < _shown.Count && _row.Visible;
            if (!k.Visible) continue;
            var c = _shown[at];
            k.FontPx = Size.X < 1000 ? 12 : 14;
            k.Show(c.Name, null, null, MetalPaint.Amber, null, "");
            k.Card = new RubberKey.Face(Thumb(c.Thumb), c.Badge, InkOf(c), c.State == BuildState.Locked, _group == ReadyGroup && !Searching && !c.Goes, c.Stands);
            k.Lit = c.Hinted;
            Put(k, Mathf.Round(each * (i + 1)) - Mathf.Round(each * i) - between);     // to the last pixel: a full row ends where the strip does
        }
        if (_later.Visible)
        {
            bool open = _spread.Contains(_group);
            _later.FontPx = Size.X < 1000 ? 11 : 12;
            _later.Even = true;
            _later.Show(open ? "FEWER" : $"{_shut.Count} MORE", null, null, MetalPaint.Amber, null, "", open ? "KEYS" : "LATER");
            Put(_later, LaterWide);
        }
        if (more) { x = Size.X - cap - _row.Frame - StepWide; Arrow(_on, "›", Math.Max(0, _shown.Count - _first - all), "on this way"); }
        _row.Blanks = wells.Count == 0 && Searching ? new[] { new Rect2(cap, 0, Size.X - 2 * cap, high) } : Array.Empty<Rect2>();   // nothing found: a blank plate, no hole
        _row.Wells(wells);
        Look();
    }

    void AddKind()
    {
        int at = _keys.Count;
        var k = new RubberKey { Latches = false };
        k.Pressed += () => { if (_first + at < _shown.Count) { string kind = _shown[_first + at].Kind; if (Searching) Search(false); KindPressed?.Invoke(kind); } };
        k.MouseEntered += () => { if (_first + at < _shown.Count) { _over = _shown[_first + at].Kind; Look(); } };
        k.MouseExited += () => { if (_first + at < _shown.Count && _over == _shown[_first + at].Kind) { _over = null; Look(); } };
        _keys.Add(k);
        _row.AddKey(k);
    }

    /// <summary>The card over the strip: the key under the mouse, and nothing without one (a lit key glows, its card waits for the mouse); while searching the first find, which Enter takes.</summary>
    void Look()
    {
        if (_overLater && _later.Visible) { Looks?.Invoke(Later(), _later.Position.X); return; }
        int at = _over != null ? _shown.FindIndex(c => c.Kind == _over) : -1;
        if (at < 0) at = Searching ? (_find.Text.Length > 0 && _shown.Count > 0 ? 0 : -1) : -1;
        bool on = _row.Visible && at >= _first && at < _first + _fit;
        Looks?.Invoke(on ? _shown[at] : null, on ? _keys[at - _first].Position.X : 0);
    }

    /// <summary>What the slim key stands for: what opens the next tier, and what is in it.</summary>
    BuildChip Later()
    {
        int next = _shut.Min(c => c.Tier);
        var now = _shut.Where(c => c.Tier == next).ToList();
        int beyond = _shut.Count - now.Count;
        return now[0] with { Name = $"{Capital(_group)} {next}", Thumb = now[0].Thumb, State = BuildState.Locked, Hinted = false, Stands = false, Costs = Array.Empty<DeckRow>(),
            Blurb = $"In it: {string.Join(", ", now.Select(c => c.Name.ToLowerInvariant()))}." + (beyond > 0 ? $" {beyond} more come{(beyond == 1 ? "s" : "")} after that." : "") };
    }

    void Step(int by) { _first += by; _over = null; LayRow(); }

    /// <summary>Show a group.</summary>
    public void Pick(string group)
    {
        if (group == SearchGroup) { Search(true); return; }
        _tabs.Hold(group, true);
        _group = group;
        _over = null;
        _first = 0;
        Lay();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { Pressed: true } mb || mb.ButtonIndex is not (MouseButton.WheelUp or MouseButton.WheelDown)) return;
        Step(mb.ButtonIndex == MouseButton.WheelUp ? -1 : 1);
        AcceptEvent();
    }

    public static Texture2D? Thumb(string? path)
    {
        if (path == null) return null;
        if (!_thumbs.TryGetValue(path, out var tex)) _thumbs[path] = tex = ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
        return tex;
    }

    public static Color Swatch(string group) => group switch
    {
        "power" => new Color(0.95f, 0.74f, 0.32f), "food" => new Color(0.56f, 0.82f, 0.45f), "air" => new Color(0.36f, 0.78f, 0.74f),
        "habitat" => new Color(0.66f, 0.70f, 0.82f), "industry" => new Color(0.86f, 0.54f, 0.38f), "vehicles" => new Color(0.80f, 0.77f, 0.70f), "water" => new Color(0.40f, 0.66f, 0.95f),
        ReadyGroup => MetalPaint.Green, _ => new Color(0.72f, 0.62f, 0.86f),
    };

    /// <summary>What stands and needs no other kit is no warning.</summary>
    static Color InkOf(BuildChip c) => c.Early || c.Stands && c.State == BuildState.NoKit ? MetalPaint.Green : StateInk(c.State);

    public static Color StateInk(BuildState st) => st switch
    {
        BuildState.Ready => MetalPaint.Green, BuildState.Short or BuildState.NoKit => MetalPaint.Amber, _ => MetalPaint.InkFaint,
    };

    // ---- drawing ------------------------------------------------------------------------------------------------------

    public override void _Draw()
    {
        if (_placing is { } now) { DrawPlacing(now); return; }
        if (_shown.Count == 0 && !Searching)
            MetalPaint.Text(this, MetalPaint.Face, new Vector2(12, Top + 28), "No kit on the pad right now. The groups show what each building still needs.", 14, MetalPaint.InkDim);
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
            : new[] { ("Click", "place it"), ("Q  E", "or"), ("Ctrl + wheel", "turn it"), ("R", "quarter turn"), ("Ctrl", "no lining up"), ("Drag", "a row"), ("Shift + click", "place more"), ("Right click", "back to the menu") })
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

/// <summary>What one kind in the Build tab is and takes, on a card of the console's metal that floats over the strip above its key. It only tells: the mouse goes through it.</summary>
public sealed partial class BuildCard : Control
{
    BuildChip? _chip;
    const float Rim = 6, Over = 20;     // its edge, and how far its foot stands over the body: clear of the strip's trim
    static float Wide(float room) => Mathf.Clamp(room * 0.29f, 320, 404);

    public BuildCard() { MouseFilter = MouseFilterEnum.Ignore; TextureRepeat = TextureRepeatEnum.Enabled; Visible = false; }

    /// <summary>at.X: where its key starts; room: the width of the strip it may use.</summary>
    public void Show(BuildChip? chip, Vector2 at, float room)
    {
        _chip = chip;
        Visible = chip != null;
        if (chip == null) return;
        float w = Wide(room);
        Size = new Vector2(w, Mathf.Ceil(Detail(this, chip, new Rect2(Rim, Rim, w - 2 * Rim, 0), false) + 2 * Rim));
        Position = new Vector2(Mathf.Round(Mathf.Clamp(at.X, 0, Mathf.Max(0, room - w))), -Over - Size.Y);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_chip is not { } c || Size.Y < 30) return;
        var all = new Rect2(Vector2.Zero, Size);
        for (int i = 1; i <= 3; i++) DrawRect(all.Grow(i * 3), new Color(0, 0, 0, 0.10f));
        WornMetal.Plate(this, MetalPaint.Chamfer(all, 6), new Color(0.50f, 0.485f, 0.47f), new Vector2(2600, 30), 0.8f);
        SunkDisplay.Glass(this, all.Grow(-Rim));
        Detail(this, c, new Rect2(Rim, Rim, Size.X - 2 * Rim, 0), true);
    }

    /// <summary>HALE-9's mark.</summary>
    static void Pointer(CanvasItem ci, Vector2 at) => ci.DrawColoredPolygon(new[] { at + new Vector2(0, -4), at + new Vector2(6, 0), at + new Vector2(0, 4) }, MetalPaint.Amber);

    /// <summary>Picture, name and whether it can go up; what it takes against what is here; what it is. Returns the height it takes (draw off: only that).</summary>
    static float Detail(CanvasItem on, BuildChip c, Rect2 r, bool draw)
    {
        bool wide = r.Size.X >= 380;
        float pic = wide ? 92 : 76, pad = 9;
        var well = new Rect2(r.Position + new Vector2(pad, pad), new Vector2(pic, pic));
        if (draw)
        {
            on.DrawRect(well, new Color(0.03f, 0.035f, 0.04f));
            if (BuildMenu.Thumb(c.Thumb) is { } tex) on.DrawTextureRect(tex, well, false, c.State == BuildState.Locked ? new Color(0.7f, 0.7f, 0.75f, 0.8f) : Colors.White);
            on.DrawRect(well, new Color(1, 1, 1, 0.12f), false, 1f);
        }
        void Say(Font font, Vector2 at, string text, int size, Color ink) { if (draw) MetalPaint.Text(on, font, at, text, size, ink); }
        float x = well.End.X + 10, room = r.End.X - x - pad, y = r.Position.Y + (wide ? 20 : 22);
        foreach (var line in MetalPaint.Wrap(MetalPaint.Bold, c.Name, 16, room, 2)) { Say(MetalPaint.Bold, new Vector2(x, y), line, 16, MetalPaint.Ink); y += 18; }
        y -= 1;
        // what HALE-9 asks for says why, not that it is ready: its key is lit
        foreach (var line in c.Hinted && c.State == BuildState.Ready && c.HintWhy.Length > 0 ? new List<string>() : MetalPaint.Wrap(MetalPaint.Face, c.Says, 13, room, 6))
        {
            Say(MetalPaint.Face, new Vector2(x, y), line, 13, c.State == BuildState.Locked ? new Color(0.56f, 0.74f, 0.92f) : c.Stands && c.State == BuildState.NoKit ? MetalPaint.InkDim : c.Early ? MetalPaint.Green : BuildMenu.StateInk(c.State));
            y += 15;
        }
        if (c.Hinted)
        {
            if (draw) Pointer(on, new Vector2(x, y - 4));
            Say(MetalPaint.Face, new Vector2(x + 11, y), MetalPaint.Fit(MetalPaint.Face, "HALE-9: build this next.", 13, room - 11), 13, MetalPaint.Amber);
            y += 15;
            foreach (var line in MetalPaint.Wrap(MetalPaint.Face, c.HintWhy, 13, room, 3)) { Say(MetalPaint.Face, new Vector2(x, y), line, 13, MetalPaint.Ink); y += 15; }
        }
        if (c.Waits.Length > 0)
        {
            y += 3;
            foreach (var line in MetalPaint.Wrap(MetalPaint.Bold, c.Waits, 13, room, 4)) { Say(MetalPaint.Bold, new Vector2(x, y), line, 13, c.WaitsWarns ? MetalPaint.Amber : MetalPaint.Green); y += 15; }
        }
        if (!wide) { x = r.Position.X + pad; room = r.Size.X - 2 * pad; y = Mathf.Max(y - 8, well.End.Y + 4); }
        else y -= 10;
        if (draw) on.DrawLine(new Vector2(x, y + 2), new Vector2(x + room, y + 2), new Color(1, 1, 1, 0.09f), 1f);
        y += 17;
        foreach (var row in c.Costs)
        {
            Say(MetalPaint.Face, new Vector2(x, y), row.Left, 13, MetalPaint.InkDim);
            // a long one runs on to a second line (a number stays with its unit), so nothing is lost beside the picture
            foreach (var right in MetalPaint.Wrap(MetalPaint.Bold, System.Text.RegularExpressions.Regex.Replace(row.Right, @"(\d) (?=(m|h|kg|kW)\b)", "$1\u00a0"), 13, room - MetalPaint.Width(MetalPaint.Face, row.Left, 13) - 10, 2))
            {
                Say(MetalPaint.Bold, new Vector2(x + room - MetalPaint.Width(MetalPaint.Bold, right, 13), y), right, 13, MetalPaint.ToneInk(row.Tone, MetalPaint.Ink));
                y += 16;
            }
        }
        if (wide) { x = r.Position.X + pad; room = r.Size.X - 2 * pad; y = Mathf.Max(y, well.End.Y + 14); }
        y += 4;
        foreach (var line in MetalPaint.Wrap(MetalPaint.Face, c.Blurb, 13, room, 12)) { Say(MetalPaint.Face, new Vector2(x, y), line, 13, MetalPaint.InkDim); y += 15; }
        return y - 15 + 7 - r.Position.Y;
    }
}

using MarsColony.Advice;
using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// The screen: the mission control console carried over from the old game. Top: the strip of real amounts and forecast clocks with the speed
/// keys. Bottom: the console (map, the tabs or the card of what is picked, the pad of what can be done with it). Top right: HALE-9's corner. Every word
/// comes from Advice, every number from a snapshot; this class only places them. It refreshes a few times a second, not per tick.
/// </summary>
public sealed partial class Hud : CanvasLayer
{
    public event Action<int>? SpeedPicked;          // index into the ladder
    public event Action<string>? KeyPressed;        // a keycap or lever id
    public event Action<string>? NeedPicked;        // a need row's building id
    public event Action<Vector2>? MapPicked;        // a world x, y (north)

    TopStrip _strip = null!;
    ConsoleDeck _deck = null!;
    readonly Portraits _faces = new();
    ConsoleWindow _more = null!;
    Label _moreWhy = null!;
    VBoxContainer _moreLines = null!;
    readonly ScrollContainer _moreScroll = new() { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
    readonly ConsoleWindow _keysHelp = new("KEYS AND MOUSE", closes: true) { Visible = false };
    readonly FrameLine _perf = new();
    GameData _data = null!;

    /// <summary>F3: what a frame costs (FrameLine.cs), and what it says of the colony's thread.</summary>
    public Func<(double MsPerTick, string More)>? PerfSim { set => _perf.Sim = value; }
    public bool PerfShown { get => _perf.Visible; set => _perf.Visible = value; }
    public string Tab => _deck.Body.Tab;
    /// <summary>The building a place of which is being given: the faces to choose from stand over the console. Null: none.</summary>
    public string? SeatFor { get; set; }
    ColonySnapshot? _last;
    public float DeckTopY => _deck.TopEdgeY;
    public float StripBottomY => _strip.StripH;

    public void Setup(GameData data) => _data = data;

    /// <summary>What needs the player, as of the last refresh (auto-slow reads it).</summary>
    public IReadOnlyList<Need> Needs { get; private set; } = Array.Empty<Need>();

    /// <summary>The one confirm card (taking down or switching off a power source).</summary>
    public ConfirmCard Confirm { get; } = new();
    /// <summary>Taking a building apart: keep the kit or strip it (DismantleCard.cs).</summary>
    public DismantleCard Dismantle { get; } = new();
    /// <summary>The tech map (K, or the lab line on HALE-9's bar).</summary>
    public TechMap Tech { get; } = new();
    /// <summary>The album's print of a log line as a press id, and how many it holds (-1: no album): for the Log tab.</summary>
    public Func<LogSnap, string?>? PhotoOf;
    public int PrintCount = -1;
    /// <summary>HALE-9's first lessons (a new game only): they speak on his card.</summary>
    public LessonCard Lesson { get; } = new();
    /// <summary>And at 22:00 his report of the sol (EveningCard.cs).</summary>
    public EveningCard Evening { get; } = new();
    public FoundCard Found { get; } = new();
    /// <summary>His one card, top right.</summary>
    public HaleCard Hale { get; } = new();
    string _whoIds = ""; int _whoAt = -1;

    /// <summary>A row was clicked: its building, or the next of the people it is about ("who:4,7").</summary>
    void PickNeed(string id)
    {
        if (!id.StartsWith("who:", StringComparison.Ordinal)) { NeedPicked?.Invoke(id); return; }
        var who = id[4..].Split(',');
        _whoAt = id == _whoIds ? (_whoAt + 1) % who.Length : 0;
        _whoIds = id;
        NeedPicked?.Invoke("crew:" + who[_whoAt]);
    }

    public override void _Ready()
    {
        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Theme = MetalPaint.ConsoleTheme(14) };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);
        AddChild(_faces);

        _strip = new TopStrip();
        _strip.RightTaken = HaleCard.WideFor(GetViewport().GetVisibleRect().Size);
        root.AddChild(_strip);
        root.AddChild(_perf);
        _perf.Position = new Vector2(12, StripBottomY + 8);
        _strip.SpeedPressed += i => SpeedPicked?.Invoke(i);
        _strip.CellPressed += id => { if (id == "crew") KeyPressed?.Invoke("tab:crew"); else if (id == "money") KeyPressed?.Invoke("tab:earth"); };

        _deck = new ConsoleDeck();
        root.AddChild(_deck);
        _deck.KeyPressed += id => KeyPressed?.Invoke(id);
        _deck.TabPressed += t => KeyPressed?.Invoke("tab:" + t);
        _deck.Body.FaceOf = i => _last is { } l && i < l.Colonists.Count ? _faces.Small(l.Colonists[i]) : null;
        _deck.NeedPressed += PickNeed;   // a row that names a building goes to it
        _deck.MapPressed += xy => MapPicked?.Invoke(xy);

        // the full details card: every part and flow, over the world above the console's right side
        _more = new ConsoleWindow("", closes: true, padding: 12) { Visible = false, CloseTip = "Close (M)" };
        _more.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
        _more.GrowHorizontal = Control.GrowDirection.Begin;
        _more.GrowVertical = Control.GrowDirection.Begin;
        root.AddChild(_more);
        _more.CloseWanted += () => KeyPressed?.Invoke("more");
        var mv = new VBoxContainer { CustomMinimumSize = new Vector2(430, 0) };
        mv.AddThemeConstantOverride("separation", 4);
        _more.Put(mv);
        _moreWhy = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(444, 0) };
        _moreWhy.AddThemeColorOverride("font_color", MetalPaint.Amber);
        mv.AddChild(_moreWhy);
        mv.AddChild(new HSeparator());
        _moreLines = new VBoxContainer();
        _moreLines.AddThemeConstantOverride("separation", 0);
        _moreLines.MinimumSizeChanged += () => Callable.From(FitMore).CallDeferred();
        _moreScroll.AddChild(_moreLines);
        mv.AddChild(_moreScroll);

        _keysHelp.Put(new KeysCard());
        _keysHelp.CloseTip = "Close (F1)";
        _keysHelp.CloseWanted += ToggleKeys;
        root.AddChild(_keysHelp);
        root.AddChild(Hale);
        root.MoveChild(Hale, _deck.GetIndex() + 1);   // under every window that opens over the world
        Hale.KeyPressed += id => { if (!id.StartsWith("talk:", StringComparison.Ordinal)) KeyPressed?.Invoke(id); else if (EveningCard.Is(Hale.Talk)) Evening.Done(); else if (FoundCard.Is(Hale.Talk)) Found.Done(); else Lesson.Press(id); };
        Hale.Acted += t => { if (EveningCard.Is(t)) Evening.Done(); else if (FoundCard.Is(t)) Found.Done(); };
        Hale.Picked += PickNeed;
        Hale.Cleared += n => { _heard.Clear(n); KeyPressed?.Invoke("cleared"); };
        Hale.Moved += PlaceMore;
        root.AddChild(Tech);
        Tech.Faces = _faces;
        Tech.CloseWanted += () => KeyPressed?.Invoke("tech");
        Tech.Pressed += id =>
        {
            // the lab takes it where you stand; a walk outside, a rover's loop or a kit in the hand is something to see, so the map makes room
            if (!id.StartsWith("lab:", StringComparison.Ordinal) || id.Contains('@')) KeyPressed?.Invoke("tech");
            KeyPressed?.Invoke(id);
        };
        root.AddChild(Dismantle);
        root.AddChild(Confirm);
        root.AddChild(_strip.Tip);   // last: a hover card is over everything (Ivo, 25 Dec)
        GetViewport().SizeChanged += PlaceMore;
    }

    void PlaceMore()
    {
        var view = GetViewport().GetVisibleRect().Size;
        _perf.Position = new Vector2(12, StripBottomY + 8);
        _strip.RightTaken = HaleCard.WideFor(view);
        // a tall window over the console's right end stands beside HALE-9's corner, not on it
        float free = view.Y - _deck.TotalH - 20 - Hale.Reach.Y;
        float Right(Control w) => w.GetCombinedMinimumSize().Y > free ? -(Hale.Reach.X + 14) : -14;
        _more.OffsetRight = Right(_more);
        _more.OffsetBottom = -(_deck.TotalH + 10);
        _keysHelp.Size = _keysHelp.GetCombinedMinimumSize();
        _keysHelp.Position = (view - _keysHelp.Size) / 2;
    }

    public void ToggleKeys()
    {
        _keysHelp.Visible = !_keysHelp.Visible;
        PlaceMore();
    }

    public void Speed(int index) => _strip.ShowSpeed(index);

    /// <summary>How fast the clock runs, and what the hour makes of the picked speed: over 1 in the small hours.</summary>
    public void Pace(double pace, double night, bool held) { (_pace, _night, _held) = (pace, night, held); _strip.ShowNight(night); }
    double _pace, _night = 1;
    bool _held;

    public void Clock(ColonySnapshot s) => _strip.ShowClock(s.Sol, s.LocalHour);

    public void SetTab(string tab) => _deck.Body.SetTab(tab);
    /// <summary>The Build tab's search field opens.</summary>
    public void Search() => _deck.Body.Search();
    /// <summary>A list or the search over the Crew tab closes; false: none was open.</summary>
    public bool CrewBack() => _deck.Body.CrewBack();

    /// <summary>What HALE-9 said last.</summary>
    public Voice? Voice { get; private set; }
    readonly Heard _heard = new();

    /// <summary>Everything from one snapshot and the newest forecast: the strip, HALE-9, the body, the keys, the minimap and the More card.</summary>
    public void Refresh(ColonySnapshot s, ForecastSnapshot? f, Selection sel, string? overlay, RoofsAre roofs, Vector2[] cameraGround, double timeNowS,
        string? placing = null, string? placeWords = null, bool placeFits = false, IReadOnlySet<int>? jobsLit = null, bool tabOver = false, bool iceView = false)
    {
        var voice = Deck.Speak(s, f, _data, Tab == "goals", _heard);
        Voice = voice;
        var needs = Needs = voice.Needs;
        var alarms = new Dictionary<string, Tone>(StringComparer.Ordinal);
        foreach (var n in Deck.Flat(voice.All))   // what is folded under a cause still lights its own cell
        {
            if (n.Tone >= Tone.Warning && (!alarms.TryGetValue(n.Cell, out var t) || n.Tone > t)) alarms[n.Cell] = n.Tone;
        }
        // one face for the whole crew: the worst-off person's, from the very list the Crew tab's trays go by, and how many share that row with them
        var souls = Deck.Souls(s, _data, CrewRules.Lines);
        var worst = Deck.WorstOff(souls);
        int with = 0;
        if (worst is { } low) { var row = CrewRules.Of(low); foreach (var p in souls) if (CrewRules.Of(p) == row) with++; }
        var cells = Deck.Strip(s, f, _data, voice.Card.GoalId).ToList();
        if (cells.FindIndex(c => c.Id == "crew") is var at and >= 0) cells[at] = Deck.WithWorst(cells[at], s, worst);
        _strip.ShowCrew(souls.Count > 0 ? worst?.Worst ?? default : null, with);
        _strip.ShowCells(cells, alarms);
        _strip.ClockTip(Deck.ClockCell(s, _data, _pace, _night, _held));
        Evening.Refresh(s, _data, voice, EveningCard.Is(Hale.Talk) && Visible, f != null);
        Found.Refresh(s, _data, FoundCard.Is(Hale.Talk) && Visible, Tech.Open);
        int loud = needs.TakeWhile(n => n.Tone >= Tone.Warning).Count();
        Hale.Show(voice.Card, voice.Bought.Count == 0 ? needs : needs.Take(loud).Concat(voice.Bought).Concat(needs.Skip(loud)).ToList(), Evening.Now ?? Found.Now ?? Lesson.Now, _data, DeckTopY);
        Lesson.Visible = Hale.Talk != null && !EveningCard.Is(Hale.Talk) && !FoundCard.Is(Hale.Talk);
        _deck.Body.Chips(Deck.GoalsLine(s), Deck.LabLine(s, _data), Deck.IdleCount(s));
        Tech.Refresh(s, f, _data);

        if (_faces.Empty && s.Colonists.Count > 0) _faces.Of(s.Colonists[0]);   // the first picture sets up the room and its shaders: not at the first click

        // the card of what is picked, with its two keys, and the pad of what can be done with it (Hud.Pad.cs)
        var (cardKeys, padKeys) = KeysOf(s, sel);
        if (!tabOver)
        {
            var body = _deck.Body;
            _last = s;
            if (sel.Building?.Id != SeatFor) SeatFor = null;
            if (sel.Building is { } b)
            {
                var card = Deck.Building(s, b, _data, f);
                if (b.Id != _tileOf) (_tileOf, TileOpen) = (b.Id, null);
                if (sel.Alike > 1) card = card with { Upgrades = null, Title = Deck.ManyNames(sel.Many!), Why = (sel.Many!.Any(x => x.Kind != b.Kind) ? Deck.ManyKinds(sel.Many!) + ". " : "") + $"The numbers are the first one's. {card.Why}" };
                body.ShowSelection(card, _data.Buildings.TryGetValue(b.Kind, out var def) ? Thumb(def) : null, cardKeys, sel.Alike > 1 ? b.Work is { Down: false } ? "Every key goes to all of them. Shift and a click: one more, or one less." : "Every key but Copy goes to all of them. Shift and a click: one more, or one less." : "", tile: TileOpen);
            }
            else if (sel.Colonist is { } c) body.ShowSelection(Deck.Colonist(s, c), null, cardKeys, "Right click a building, a site or the pad: they do that now.", _faces.Of(c));
            else if (sel.Group is { Count: > 0 } g) body.ShowSelection(Deck.Group(s, g), null, cardKeys, "Right click a building, a site or the pad: they all go.");
            else if (sel.Vehicle is { } veh) body.ShowSelection(Deck.Vehicle(s, veh, sel.Route, sel.RoutePoints), Thumb(veh.Model), cardKeys, sel.Drawing ? "Right click: one step back. Double click or the base: send it." : "Right click the ground: it drives there.");
            else if (sel.Ship is { } ship) body.ShowSelection(Deck.Ship(s, _data, ship), Thumb("lander"), cardKeys, "");
            else if (sel.Capsule is { } drop) body.ShowSelection(Deck.Capsule(s, _data, drop), Thumb("drop_capsule"), cardKeys, "");
            else if (sel.Ice is { } ice) body.ShowSelection(Deck.Ice(s, _data, ice), null, cardKeys, "");
            else if (sel.Site is { } site) body.ShowSelection(Deck.Site(s, _data, site), Thumb("site_" + site.Model), cardKeys, Deck.SiteRefusal(s, _data, site) is { } no && site.State == SiteState.Open ? no : "");
        }
        if (tabOver) SeatFor = null;
        if (tabOver || sel.Building == null) TileOpen = null;
        if (SeatFor != null && sel.Building is { } sb && Deck.SeatChoices(s, sb, SeatPicker.Most) is var (who, others)) _deck.Body.Choose($"Who {(sb.Work is { Down: false } ? "builds" : "works at")} {sb.Name}?", who, others);
        else _deck.Body.Choose("", null, 0);
        // a tab opened over the selection: the tab shows, and its hint says what is still picked
        string? overHint = !tabOver || sel.None ? null
            : sel.Building is { } ob ? $"{ob.Name} still selected. Click here for its card, Esc clears."
            : sel.Colonist is { } oc ? $"{oc.Name} still selected: right click gives orders. Click here for their card."
            : sel.Group is { Count: > 0 } og ? $"{og.Count} colonists still selected: right click gives orders. Click here for their card."
            : sel.Vehicle is { } ov ? $"{ov.Name} still selected: right click drives it there. Click here for its card."
            : sel.Ice is { } oi ? $"{Deck.Ice(s, _data, oi).Title} still selected. Click here for its card, Esc clears."
            : sel.Site is { } os ? $"{os.Label} still selected. Click here for its card, Esc clears."
            : sel.Capsule != null ? "The capsule still selected. Click here for its card, Esc clears."
            : "The lander still selected. Click here for its card, Esc clears.";
        var chips = Tab == "build" && (sel.None || tabOver) ? BuildChips(s, f, voice.Card) : new List<BuildChip>();
        if (sel.None || tabOver) _deck.Body.ShowNothing(Tab == "log" ? Deck.Log(s, PhotoOf, PrintCount) : Deck.Colony(s, f, _data), Tab == "goals" ? Deck.Goals(s, _data, voice.Goals, voice.Card.GoalId) : Array.Empty<DeckColumn>(), chips,
            Tab == "earth" ? ManifestChips(s) : Array.Empty<ManifestChip>(), Tab == "earth" ? Deck.Manifest(s, f, _data) : Array.Empty<DeckColumn>(),
            chips.FirstOrDefault(c => c.Kind == placing) is { } pc ? new PlacingNow(pc, placeWords ?? "", placeFits) : null,
            Tab == "jobs" ? JobRows(s, jobsLit) : Array.Empty<JobRow>(),
            Tab == "workers" ? Deck.WorkRows(s, _data) : Array.Empty<WorkRow>(), Tab == "workers" ? Deck.HandsLine(s) : ("", Tone.Calm), overHint, Tab == "power" ? Deck.PowerNow(s, f, _data) : null);

        Hale.Quiet(placing != null || _deck.Body.BuildGlows);

        if (CrewPage.Is(Tab) && (sel.None || tabOver)) _deck.Body.Crew.Show(s, _data, _faces, sel.Colonist?.Index ?? -1, _pace);
        else _deck.Body.Crew.Prepare(s, _faces);

        _deck.ShowKeys(Enumerable.Range(0, KeyPad.Fixed).Select(i => i < padKeys.Length ? padKeys[i] : null).Concat(LookKeys(roofs, iceView)).ToList());
        _deck.ShowOverlay(overlay);

        Minimap(s, overlay, cameraGround, timeNowS);
        MoreCard(s, sel);
    }

    /// <summary>What the pad's tools for the whole base could do now.</summary>
    public BaseTools Tools { get; set; }

    /// <summary>The upgrade whose plate stands open over its tile on the building's card (Deck.Tiles). Null: none.</summary>
    public string? TileOpen { get; set; }
    string? _tileOf;

    /// <summary>The Jobs tab: every living colonist, the ones picked last lit and first.</summary>
    static List<JobRow> JobRows(ColonySnapshot s, IReadOnlySet<int>? lit)
    {
        var rows = new List<JobRow>(s.Colonists.Count);
        foreach (var c in s.Colonists)
        {
            if (!c.Alive) continue;
            var lv = new byte[WorkKind.Names.Length];
            for (int w = 0; w < lv.Length; w++) lv[w] = c.Priorities.Count > w ? c.Priorities[w] : (byte)WorkKind.Normal;
            rows.Add(new JobRow(c.Index, c.Name, Deck.StatusIn(s, c) + (c.ByYou ? " · your order" : ""), lv, lit?.Contains(c.Index) == true));
        }
        if (lit is { Count: > 0 }) rows = rows.OrderByDescending(r => r.Lit).ToList();
        return rows;
    }

    /// <summary>The Earth tab's catalogue: every line Mission Support buys (data/earth.json), its price, how many are on the manifest.</summary>
    List<ManifestChip> ManifestChips(ColonySnapshot s)
    {
        var chips = new List<ManifestChip>();
        if (s.Earth is not { } e) return chips;
        // the orbital depot first: a click buys one drop capsule now
        foreach (var d in e.Depot)
            chips.Add(new ManifestChip("depot:" + d.Item, d.Label, e.Money(d.Price), 0, !e.CutOff && d.Price <= e.MsHeld + 1e-9, Deck.DepotTip(e, d) + Deck.PartFor(_data, d.Item), Depot: true, Left: d.Left) { Group = Shelf(d.Item), Gone = Deck.DepotGone(s, d) });
        foreach (var c in e.Catalogue)
        {
            int n = e.Manifest.FirstOrDefault(l => l.Item == c.Item)?.Count ?? 0;
            string what = c.Seat ? "a crew seat: a colonist for good" : c.Kg > 0 ? $"{c.Kg:0} kg" : "";
            chips.Add(new ManifestChip(c.Item, c.Label, e.Money(c.Price), n, !e.CutOff && c.Price <= e.MsHeld + 1e-9,
                $"{c.Label}: {what}, {e.Money(c.Price)}.\nClick adds one to the manifest; right click takes one off (the money comes back)." + Deck.PartFor(_data, c.Item)) { Group = c.Seat ? "crew" : Shelf(c.Item) });
        }
        return chips;
    }

    /// <summary>The group a line stands in: a kit's place in the build menu, else supplies.</summary>
    string Shelf(string item) => item.StartsWith("kit:", StringComparison.Ordinal) && _data.Buildings.TryGetValue(item[4..], out var d) && d.Menu != null ? d.Menu : "supplies";

    /// <summary>The build menu's cards: every kind with a menu in its header, in the data's order (the ladder of each group), with what it takes
    /// against what is here and, where it cannot go up now, the reason and the way out. asks: HALE-9's card, whose button may name one of them.</summary>
    List<BuildChip> BuildChips(ColonySnapshot s, ForecastSnapshot? f, OneCard asks)
    {
        string? hint = asks.Press;
        var up = new Dictionary<string, (int On, int Off, int Sites, int Runs)>(StringComparer.Ordinal);   // what stands or is going up already
        foreach (var b in s.Buildings)
        {
            var n = up.GetValueOrDefault(b.Kind);
            up[b.Kind] = b.Work is { Down: true } ? n : b.Work != null ? n with { Sites = n.Sites + 1 } : b.Off ? n with { Off = n.Off + 1 } : n with { On = n.On + 1, Runs = n.Runs + (b.Parts.Count == 0 || b.Parts.Any(p => p.Run > 0) ? 1 : 0) };
        }
        var held = new Dictionary<string, double>(StringComparer.Ordinal); // every resource in the colony's stores
        foreach (var st in s.Stores) held[st.Resource] = held.GetValueOrDefault(st.Resource) + st.Level;
        var chips = new List<BuildChip>();
        foreach (var def in _data.Buildings.Values)
        {
            if (def.Menu == null || !def.Buildable || def.BendOf != null) continue;   // a bend is laid with the straight passage in hand
            var cost = def.Cost;
            if (def.Marked)
            {
                if (s.Tech?.Locks.ContainsKey(def.Id) == true) continue;   // a slag heap: nothing to say about it before there is slag
                chips.Add(new BuildChip(def.Id, def.Name, def.Menu, Thumb(def), BuildState.Ready, "Free", "Mark it where you want it. No kit, no work: it is there at once.", def.Blurb,
                    new List<DeckRow> { new("Cost", "nothing", Tone.Good), new("Ground", $"{def.FootprintW:0.#} × {def.FootprintD:0.#} m") }, hint == "place:" + def.Id, 0, false));
                continue;
            }
            bool needsKit = cost.KitKg > 0;
            double kg = held.GetValueOrDefault(def.KitResource ?? "");
            int lying = needsKit ? (int)Math.Floor(kg / cost.KitKg + 1e-9) : 0, kits = needsKit ? Deck.KitsLeft(s, def)?.Left ?? 0 : 0;   // less those that sites already laid out wait for
            var rows = new List<DeckRow>(5);
            if (needsKit) rows.Add(new DeckRow(cost.EarthPart ?? "Kit from Earth", kits > 0 ? kits < lying ? $"{lying} on the pad, {kits} to spare" : $"{kits} on the pad" : lying > 0 ? $"{lying} on the pad, for sites" : kg > 0 ? $"part of one, {kg:0} of {cost.KitKg:0} kg" : "none here", kits > 0 ? Tone.Good : Tone.Warning));
            string? shortBadge = null;
            var missing = new List<string>();
            foreach (var (res, need) in cost.Local)
            {
                double have = held.GetValueOrDefault(res);
                bool ok = have >= need - 1e-6;
                string name = _data.Resources[res].Name;
                rows.Add(new DeckRow(name, ok ? $"{need:0} kg, in store" : $"{have:0} of {need:0} kg", ok ? Tone.Good : Tone.Warning));
                if (ok) continue;
                missing.Add(name.ToLowerInvariant());
                shortBadge ??= $"{have:0}/{need:0} kg {name.ToLowerInvariant()}";
            }
            if (Deck.AirRow(s, _data, def) is { } airRow) rows.Add(airRow);
            rows.Add(new DeckRow("Work", $"{cost.CrewHours:0.#} h, up to {cost.Crew} crew" + (cost.PowerKw > 0 ? $", {cost.PowerKw:0.#} kW tools" : "")));
            var ring = def.Clearance;
            string apart = ring.Row is { } row ? $", rows {row.EndM:0.#} m apart, {ring.Rooms:0} m from rooms" : ring.Homes > ring.All ? $", {ring.Homes:0} m from homes" : ring.Same > ring.All ? $", {ring.Same:0} m from another" : ring.Rooms > ring.All ? $", {ring.Rooms:0} m from rooms" : ring.All > 0 ? $", {ring.All:0.#} m clear" : "";
            rows.Add(new DeckRow("Ground", $"{def.FootprintW:0.#} × {def.FootprintD:0.#} m{apart}"));

            BuildState state; string badge, says; string? later = null; bool far = false;
            if (s.Tech is { } tm && tm.Locks.TryGetValue(def.Id, out var lk))
            {
                // the tech map holds it back: a click opens the map there
                state = BuildState.Locked;
                var first = (lk.NeedsResearch ? new[] { lk.Node } : lk.DarkParents).Select(id => tm.Node(id)?.Label ?? id).ToList();
                if (lk.ByTier) (badge, says) = (Deck.LockBadge(lk, _data), Deck.TierWords(lk, _data));
                else (badge, says) = (lk.NeedsResearch ? $"Research {first[0]}" : $"Needs {first.FirstOrDefault()}" + (first.Count > 1 ? $" +{first.Count - 1}" : ""),
                    (lk.NeedsResearch ? $"Research {first[0]} in the science lab first." : $"Needs {string.Join(" and ", first)} on the tech map first.") + " Click to see it there.");
            }
            else if (needsKit && kits == 0)
            {
                state = BuildState.NoKit;
                var coming = Deck.OnItsWay(s.Earth, "kit:" + def.Id);
                var depot = s.Earth?.Depot.FirstOrDefault(d => d.Item == "kit:" + def.Id && d.Left > 0);
                var line = s.Earth?.Catalogue.FirstOrDefault(c => c.Item == "kit:" + def.Id);
                string word = def.KitWord;   // "kit", or the Earth half's own name
                bool halves = cost.EarthPart != null && cost.Local.Count > 0;
                badge = coming != null ? $"Lands {Deck.LandsAt(s, coming)}" : depot != null ? $"{(cost.EarthPart != null ? "Earth part" : "Buy a kit")}, {s.Earth!.Money(depot.Price)}" : cost.EarthPart != null ? "No Earth part here" : lying > 0 ? "Kits spoken for" : "No kit here";
                says = halves ? Deck.BothHalves(_data, def, depot?.Price ?? line?.Price, s.Earth) + (depot != null ? $" The orbital depot has the {word} (Earth tab)." : line != null ? $" Earth can send the {word} on the next launch (Earth tab)." : $" Earth does not sell the {word} now.")
                    : depot != null ? $"No {word} here. The orbital depot sells one for {s.Earth!.Money(depot.Price)} (Earth tab)."
                    : line != null ? $"No {word} here. Earth can send one on the next launch for {s.Earth!.Money(line.Price)} (Earth tab)." : $"No {word} here, and Earth does not sell one now.";
                if (lying > 0 && !halves) says = $"The sites laid out already take every {word} on the pad. " + (says.IndexOf(". ", StringComparison.Ordinal) is > 0 and var cutAt ? says[(cutAt + 2)..] : "");
                if (coming != null) says = $"One is bought. Its capsule lands {Deck.LandsAt(s, coming)}, by the cargo pad." + (halves ? " " + says : "");
            }
            else if (missing.Count > 0)
            {
                state = BuildState.Short;
                later = Deck.ComesLater(s, _data, def);
                var made = later != null ? Deck.ShortFor(s, f, _data, def) : null;
                far = made is { Far: true };
                badge = later == null ? shortBadge! : made is not { } m ? $"Place now, {later} comes later" : far ? $"{later[..1].ToUpperInvariant()}{later[1..]} {m.In}" : $"Place now, {later} {m.In}";
                says = (cost.EarthPart != null ? $"The {def.KitWord} is here. " : "") + (later != null ? $"Place it now. {shortBadge} here: the crew carry the rest over as it is made." : $"Short of {string.Join(" and ", missing)}. You can place it: the site waits for the rest.")
                    + (Deck.MadeBy(s, f, _data, def) is { Length: > 0 } madeBy ? " " + madeBy : "");
            }
            else
            {
                state = BuildState.Ready;
                badge = needsKit && cost.EarthPart == null ? kits == 1 ? "1 kit" : $"{kits} kits" : "Ready";
                says = needsKit ? $"Ready. The crew carry the {def.KitWord} over from the cargo pad." : "Ready. Everything it needs is in store.";
            }
            // what stands or is on its way up says so: no other kit here is no news then
            var here = up.GetValueOrDefault(def.Id);
            if (state == BuildState.NoKit && here.On + here.Off + here.Sites > 0)
            {
                badge = here.Runs > 0 ? $"{here.Runs} running" : here.On > 0 ? $"{here.On} here" : here.Sites > 0 ? "Being built" : $"{here.Off} switched off";
                says = (here.On + here.Off > 0 ? $"{here.On + here.Off} stand{(here.On + here.Off == 1 ? "s" : "")} here" : "One is being built") + $". For another: {says[..1].ToLowerInvariant()}{says[1..]}";
            }
            bool asked = hint == "place:" + def.Id;
            var waits = def.Waits is { } wd && !wd.Until.Any(u => held.GetValueOrDefault(u) > 1e-6 || up.GetValueOrDefault(u) is { } st && st.On + st.Off > 0) ? wd : null;
            var held2 = s.Tech?.Locks.GetValueOrDefault(def.Id);
            chips.Add(new BuildChip(def.Id, def.Name, def.Menu, Thumb(def), state, badge, says, def.Blurb, rows, asked, kits, def.Bend != null)
            {
                Early = later != null && !far, Far = far, Stands = here.On + here.Off > 0, Tier = _data.Tech.TierOf(def.Id)?.Tier ?? 0, Shut = held2 is { ByTier: true, Tier: > 0 }, HintWhy = asked ? asks.Why : "",
                Waits = waits?.Say ?? "", WaitsWarns = waits is { Works: false },
            });
        }
        return chips;
    }

    /// <summary>A pad that comes with a vehicle shows the vehicle.</summary>
    string? Thumb(BuildingDef def) => Thumb(def.Special?.Brings is { } v && _data.Vehicles.TryGetValue(v, out var brings) ? brings.Model : def.Model);
    static string? Thumb(string model) => model.Length > 0 ? $"res://art/thumbs/{model}.png" : null;

    void Minimap(ColonySnapshot s, string? overlay, Vector2[] cameraGround, double now)
    {
        var map = _deck.Map;
        var cut = new HashSet<string>(StringComparer.Ordinal);
        foreach (var c in s.Cuts) if (!c.Spare) cut.Add(c.BuildingId);
        Dictionary<string, AirSnap>? air = null;
        if (overlay == "air")
        {
            air = new Dictionary<string, AirSnap>(StringComparer.Ordinal);
            foreach (var a in s.Air) air[a.Site] = a;
        }
        double hypoxia = _data.Crew.Need("hypoxia_kpa"), co2Danger = _data.Crew.Need("co2_danger_kpa");
        int alive = 0;
        foreach (var c in s.Colonists) if (c.Alive) alive++;
        map.Begin(s.Buildings.Count, alive);
        for (int i = 0; i < s.Buildings.Count; i++)
        {
            var b = s.Buildings[i];
            var area = new Rect2((float)(b.X - b.HalfX), (float)(b.Y - b.HalfY), (float)(2 * b.HalfX), (float)(2 * b.HalfY));
            map.SetBuilding(i, area, MapColour(b, overlay, cut, air, hypoxia, co2Danger));
        }
        int k = 0;
        foreach (var c in s.Colonists)
        {
            if (!c.Alive) continue;
            var (x, y) = c.At(now);
            map.SetCrew(k++, new Vector2((float)x, (float)y));
        }
        map.End(cameraGround);
    }

    static readonly Color MapIndoor = new(0.86f, 0.82f, 0.72f), MapMaker = new(0.38f, 0.56f, 0.86f), MapOther = new(0.58f, 0.58f, 0.60f), MapOff = new(0.55f, 0.16f, 0.14f);

    static Color MapColour(BuildingSnap b, string? overlay, HashSet<string> cut, Dictionary<string, AirSnap>? air, double hypoxia, double co2Danger)
    {
        if (b.Off || b.WornOut) return MapOff;
        bool makes = false;
        foreach (var fl in b.Flows) if (fl.Resource == "power" && fl.PerS > 0) { makes = true; break; }
        if (overlay == "power") return cut.Contains(b.Id) ? MetalPaint.Amber : makes ? MetalPaint.Green : b.PowerW > 1 ? new Color(0.62f, 0.68f, 0.76f) : new Color(0.38f, 0.38f, 0.40f);
        if (overlay == "air")
        {
            if (!b.Indoor || air == null || !air.TryGetValue(b.Site, out var a) || a.VolumeM3 <= 0) return new Color(0.34f, 0.34f, 0.36f);
            return a.O2Kpa < hypoxia || a.Co2Kpa > co2Danger ? MetalPaint.Red : MetalPaint.Teal;
        }
        return cut.Contains(b.Id) ? MetalPaint.Amber : b.Indoor ? MapIndoor : makes ? MapMaker : MapOther;
    }

    void MoreCard(ColonySnapshot s, Selection sel)
    {
        Card? card = !sel.MoreOpen ? null : sel.Building is { } b ? Cards.Building(s, b) : sel.Colonist is { } c ? Cards.Colonist(s, c) : null;
        _more.Visible = card != null;
        if (card == null) return;
        _more.Title = card.Title;
        _moreWhy.Text = card.Why;
        while (_moreLines.GetChildCount() < card.Lines.Count)
        {
            var l = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(430, 0) };
            l.AddThemeFontSizeOverride("font_size", 13);
            _moreLines.AddChild(l);
        }
        for (int i = 0; i < _moreLines.GetChildCount(); i++)
        {
            var l = (Label)_moreLines.GetChild(i);
            l.Visible = i < card.Lines.Count;
            if (!l.Visible) continue;
            l.Text = card.Lines[i];
            l.AddThemeColorOverride("font_color", card.Lines[i].StartsWith("Cut", StringComparison.Ordinal) ? MetalPaint.Amber : card.Lines[i].StartsWith("+", StringComparison.Ordinal) ? MetalPaint.Green : MetalPaint.Ink);
        }
        FitMore();
    }

    /// <summary>The details as tall as their lines, up to the room between the two strips; more than that scrolls.</summary>
    void FitMore()
    {
        float room = GetViewport().GetVisibleRect().Size.Y - _deck.TotalH - _strip.StripH - 110 - _moreWhy.GetCombinedMinimumSize().Y;
        _moreScroll.CustomMinimumSize = new Vector2(444, Mathf.Min(_moreLines.GetCombinedMinimumSize().Y, room));
        _more.Size = Vector2.Zero;
        PlaceMore();
    }
}

/// <summary>The tools for the whole base, on the pad while nothing is picked: what Ctrl+Z takes back (null: nothing), how many sites there are to call off, how many
/// people have nothing to do; whether Cancel sites is on, and "Go here" with somebody picked.</summary>
public readonly record struct BaseTools(string? Undo, int Sites, int Idle, bool Cancelling, bool GoHere);

/// <summary>What is selected, as the console needs it: the building or colonist, and which levers work now.</summary>
public readonly record struct Selection(BuildingSnap? Building, CrewMemberSnap? Colonist, bool CanUp, bool CanDown, bool? SwitchedOn, bool MoreOpen, ShipSnap? Ship = null,
    IReadOnlyList<CrewMemberSnap>? Group = null)
{
    /// <summary>A vehicle, and the survey route being drawn for it (its card's numbers, how many points, whether the tool is on).</summary>
    public VehicleSnap? Vehicle { get; init; }
    /// <summary>A known site (data/expeditions.json).</summary>
    public ExpeditionSnap? Site { get; init; }
    /// <summary>A landed drop capsule.</summary>
    public DropSnap? Capsule { get; init; }
    /// <summary>A spot with ice under it, or maybe.</summary>
    public IceSpot? Ice { get; init; }
    public RouteCostSnap? Route { get; init; }
    public int RoutePoints { get; init; }
    public bool Drawing { get; init; }
    /// <summary>The camera goes along with it.</summary>
    public bool Following { get; init; }
    /// <summary>All the buildings picked together, the one whose card is open first; empty: it alone.</summary>
    public IReadOnlyList<BuildingSnap>? Many { get; init; }
    public int Alike => Many?.Count ?? 0;
    public bool None => Building == null && Colonist == null && Ship == null && Group == null && Vehicle == null && Site == null && Ice == null && Capsule == null;
}

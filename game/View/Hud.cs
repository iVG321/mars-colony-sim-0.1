using MarsColony.Advice;
using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// The screen: the mission control console carried over from the old game. Top: the strip of real amounts and forecast clocks with the speed
/// keycaps. Bottom: the console (minimap, the selection card or the tabs, the hotkey grid). Top right: HALE-9's corner. Every word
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
    readonly ConsoleWindow _keysHelp = new("KEYS AND MOUSE", closes: true) { Visible = false };
    readonly FrameLine _perf = new();
    GameData _data = null!;

    /// <summary>F3: what a frame costs (FrameLine.cs), and what it says of the colony's thread.</summary>
    public Func<(double MsPerTick, string More)>? PerfSim { set => _perf.Sim = value; }
    public bool PerfShown { get => _perf.Visible; set => _perf.Visible = value; }
    public string Tab => _deck.Body.Tab;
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

        _deck = new ConsoleDeck();
        root.AddChild(_deck);
        _deck.KeyPressed += id => KeyPressed?.Invoke(id);
        _deck.TabPressed += t => KeyPressed?.Invoke("tab:" + t);
        _deck.NeedPressed += PickNeed;   // a row that names a building goes to it
        _deck.MapPressed += xy => MapPicked?.Invoke(xy);

        // the full details card: every part and flow, over the world above the console's right side
        _more = new ConsoleWindow("", closes: true, padding: 12) { Visible = false, CloseTip = "Close (M)" };
        _more.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
        _more.GrowHorizontal = Control.GrowDirection.Begin;
        _more.GrowVertical = Control.GrowDirection.Begin;
        root.AddChild(_more);
        _more.CloseWanted += () => KeyPressed?.Invoke("more");
        root.AddChild(_upgrades);
        _upgrades.CloseWanted += () => KeyPressed?.Invoke("upgrades");
        _upgrades.Pressed += id => KeyPressed?.Invoke(id);
        var mv = new VBoxContainer { CustomMinimumSize = new Vector2(430, 0) };
        mv.AddThemeConstantOverride("separation", 4);
        _more.Put(mv);
        _moreWhy = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(430, 0) };
        _moreWhy.AddThemeColorOverride("font_color", MetalPaint.Amber);
        mv.AddChild(_moreWhy);
        mv.AddChild(new HSeparator());
        _moreLines = new VBoxContainer();
        _moreLines.AddThemeConstantOverride("separation", 0);
        mv.AddChild(_moreLines);

        _keysHelp.Put(new KeysCard());
        _keysHelp.CloseTip = "Close (F1)";
        _keysHelp.CloseWanted += ToggleKeys;
        root.AddChild(_keysHelp);
        root.AddChild(Hale);
        root.MoveChild(Hale, _deck.GetIndex() + 1);   // under every window that opens over the world
        Hale.KeyPressed += id => { if (!id.StartsWith("talk:", StringComparison.Ordinal)) KeyPressed?.Invoke(id); else if (EveningCard.Is(Hale.Talk)) Evening.Done(); else Lesson.Press(id); };
        Hale.Acted += t => { if (EveningCard.Is(t)) Evening.Done(); };
        Hale.Picked += PickNeed;
        Hale.Moved += PlaceMore;
        root.AddChild(Tech);
        Tech.CloseWanted += () => KeyPressed?.Invoke("tech");
        Tech.Pressed += id => { KeyPressed?.Invoke("tech"); KeyPressed?.Invoke(id); };   // the map makes room: the kit is in the hand, or the route tool is up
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
        _upgrades.OffsetRight = Right(_upgrades); _upgrades.OffsetBottom = -(_deck.TotalH + 10);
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

    /// <summary>Everything from one snapshot and the newest forecast: the strip, HALE-9, the body, the keys, the minimap and the More card.</summary>
    public void Refresh(ColonySnapshot s, ForecastSnapshot? f, Selection sel, string? overlay, bool roofsOff, Vector2[] cameraGround, double timeNowS,
        string? placing = null, string? placeWords = null, bool placeFits = false, IReadOnlySet<int>? jobsLit = null, bool tabOver = false)
    {
        var voice = Deck.Speak(s, f, _data, Tab == "goals");
        var needs = Needs = voice.Needs;
        var alarms = new Dictionary<string, Tone>(StringComparer.Ordinal);
        foreach (var n in Deck.Flat(needs))   // what is folded under a cause still lights its own cell
        {
            if (n.Tone >= Tone.Warning && (!alarms.TryGetValue(n.Cell, out var t) || n.Tone > t)) alarms[n.Cell] = n.Tone;
        }
        _strip.ShowCells(Deck.Strip(s, f, _data), alarms);
        _strip.ClockTip(Deck.ClockCell(s, _data, _pace, _night, _held));
        Evening.Refresh(s, _data, voice, EveningCard.Is(Hale.Talk) && Visible, f != null);
        Hale.Show(voice.Card, needs, Evening.Now ?? Lesson.Now, _data, DeckTopY);
        Lesson.Visible = Hale.Talk != null && !EveningCard.Is(Hale.Talk);
        _deck.Body.Chips(Deck.GoalsLine(s), Deck.LabLine(s, _data));
        Tech.Refresh(s, f, _data);

        if (_faces.Empty && s.Colonists.Count > 0) _faces.Of(s.Colonists[0]);   // the first picture sets up the room and its shaders: not at the first click

        // the selection, its levers, and the key grid's first row
        var levers = new List<DeckKey?>();
        const string caption = "F1  ALL KEYS";
        if (sel.Building is { } b)
        {
            levers.Add(new DeckKey("up", "Priority up", "PgUp", sel.CanUp ? "Power and materials go to it before others of its kind" : Deck.NoBandUp(b), sel.CanUp));
            levers.Add(new DeckKey("down", "Priority down", "PgDn", "Power and materials go to it after others of its kind", sel.CanDown));
            if (b.Work is { Down: false })
                levers.Add(new DeckKey("remove", "Cancel site", "Del", "Take the site away: its kit, delivered or in the crew's hands, goes back to the cargo pad"));
            else if (b.Work == null)
            {
                levers.Add(Deck.RoomLever(b) is { } rl ? new DeckKey("switch", rl.Label, "X", rl.Tip, rl.Can) : sel.SwitchedOn is { } on ? new DeckKey("switch", on ? "Switch off" : "Switch on", "X", on ? "Switch it off: its parts stop asking" : "Switch it back on") : null);
                var (tip, can) = Deck.DismantleLever(s, b, _data);
                levers.Add(new DeckKey("remove", "Dismantle", "Del", tip, can));
            }
            else levers.Add(null);
            levers.Add(new DeckKey("more", sel.MoreOpen ? "Close details" : "Full details", "M", "Every part, flow and store, with the numbers", true, sel.MoreOpen));
            if (Deck.Upgrade(s, _data, b) is { } up)
                levers.Add(new DeckKey("upgrade:" + b.Id, "Next tier", "", up.No != null ? $"To {up.To.Name}: {up.Cost}. {up.No}" : $"{up.To.Name}: {up.To.Blurb} Takes {up.Cost}. It runs on while they build", up.No == null));
            if (b.Work == null && _data.Upgrades.Values.Any(u => u.Fits.Contains(b.Kind)))
                levers.Add(new DeckKey("upgrades", "Upgrades", "", Deck.SlotWords(_data, b) is { Length: > 0 } sw ? $"Mars-made parts for this building: slots {sw}" : "Mars-made parts for every building of its kind", true, UpgradesOpen));
            string? thumb = _data.Buildings.TryGetValue(b.Kind, out var def) ? Thumb(def) : null;
            if (!tabOver) _deck.Body.ShowSelection(Deck.Building(s, b, _data), thumb, levers, "");
        }
        else if (sel.Colonist is { } c)
        {
            if (Deck.VehicleOf(s, c) is { } ride) levers.Add(new DeckKey("veh:" + ride.Id, ride.Name, "", $"They are aboard the {ride.Name}: pick the vehicle, to drive it or send it on a route"));
            levers.Add(new DeckKey("rest", "Go inside", "I", "Go inside and rest: they put down their job and rest at home for a while, then back to their day", c.Alive));
            levers.Add(new DeckKey("stop", "Stop order", "X", "Stop the order they are on: they put it down and go back to their own day", c.Alive && c.HasOrder));
            levers.Add(new DeckKey("follow", "Follow", "F", "The camera follows them until you pan (WASD or middle drag)"));
            levers.Add(new DeckKey("tab:jobs", "Jobs", "J", "Their work priorities: build, haul, operate, repair, dig"));
            levers.Add(new DeckKey("more", sel.MoreOpen ? "Close details" : "Full details", "M", "Everything about them, with the numbers", true, sel.MoreOpen));
            if (!tabOver) _deck.Body.ShowSelection(Deck.Colonist(s, c), null, levers, "Right click a building, a site or the pad: they do that now.", _faces.Of(c));
        }
        else if (sel.Group is { Count: > 0 } g)
        {
            levers.Add(new DeckKey("rest", "Go inside", "I", "All of them: go inside and rest a while"));
            levers.Add(new DeckKey("stop", "Stop orders", "X", "Stop the orders they are on: back to their own day", g.Any(c => c.Alive && c.HasOrder)));
            levers.Add(new DeckKey("tab:jobs", "Jobs", "J", "Their work priorities"));
            levers.Add(null);
            if (!tabOver) _deck.Body.ShowSelection(Deck.Group(s, g), null, levers, "Right click a building, a site or the pad: they all go.");
        }
        else if (sel.Vehicle is { } veh)
        {
            bool surveys = veh.Radar > 0 && !veh.KeepsToTracks && !sel.Drawing;
            if (surveys)
                levers.Add(new DeckKey("survey", "Survey", "I", veh.Trip == VehicleTrip.Survey ? "It is out on a survey already"
                    : "Off round the nearest orbital hint nobody has looked at yet, and home again. A colonist who does drive work takes the seat", veh.Trip != VehicleTrip.Survey));
            levers.Add(new DeckKey("route", sel.Drawing ? (sel.RoutePoints > 0 ? "Send route" : "Drawing…") : "Draw route", sel.Drawing ? "Enter" : "T",
                sel.Drawing ? "Send the route you drew: a crew member who does drive work takes the seat and drives it, then home to a pad" : (veh.Radar > 0 ? "Draw a survey route out from the base: its radar maps ice along the way." : "Draw a route for it to drive (no radar: it maps nothing).") + " Click or drag; a right click takes the last step back; a double click, or a click on the base, sends it", !sel.Drawing || sel.RoutePoints > 0));
            levers.Add(sel.Drawing ? new DeckKey("routecancel", "Cancel", "Esc", "Stop drawing; nothing is sent") : new DeckKey("home", "Come home", "H", "Drive home now (its own pad, else a free one)", !veh.Docked));
            levers.Add(new DeckKey("follow", "Follow", "F", "The camera follows it until you pan"));
            levers.Add(sel.Drawing ? new DeckKey("routeundo", "Undo", "⌫", "Take the last step back (a right click does it too)", sel.RoutePoints > 0) : null);
            if (surveys) levers.Add(new DeckKey("keepsurvey", "Keep surveying", "", veh.KeepSurvey ? "On: by day it goes round the orbital hints one after the other. Press to stop that"
                : "Let it go round the orbital hints by itself, one after the other, by day, home between them", true, veh.KeepSurvey));
            if (!tabOver) _deck.Body.ShowSelection(Deck.Vehicle(s, veh, sel.Route, sel.RoutePoints), Thumb(veh.Model), levers,
                sel.Drawing ? "Right click: one step back. Double click or the base: send it." : "Right click the ground: it drives there.");
        }
        else if (sel.Ship is { } ship)
        {
            levers.Add(null); levers.Add(null); levers.Add(null);
            if (!tabOver) _deck.Body.ShowSelection(Deck.Ship(s, ship), Thumb("lander"), levers, "");
        }
        else if (sel.Site is { } site)
        {
            string? no = Deck.SiteRefusal(s, _data, site);
            levers.Add(new DeckKey("site:" + site.Id, "Send a rover", "", no ?? "A crew member drives there, works the site on foot and brings home what it holds", no == null));
            levers.Add(site.VehicleId is { } sv ? new DeckKey("veh:" + sv, "The rover", "", "Pick the rover that is on this trip") : null);
            levers.Add(null);
            if (!tabOver) _deck.Body.ShowSelection(Deck.Site(s, _data, site), Thumb("site_" + site.Model), levers, no != null && site.State == SiteState.Open ? no : "");
        }
        // a tab opened over the selection: the tab shows, and its hint says what is still picked
        string? overHint = !tabOver ? null
            : sel.Building is { } ob ? $"{ob.Name} still selected. Click here for its card, Esc clears."
            : sel.Colonist is { } oc ? $"{oc.Name} still selected: right click gives orders. Click here for their card."
            : sel.Group is { Count: > 0 } og ? $"{og.Count} colonists still selected: right click gives orders. Click here for their card."
            : sel.Vehicle is { } ov ? $"{ov.Name} still selected: right click drives it there. Click here for its card."
            : sel.Site is { } os ? $"{os.Label} still selected. Click here for its card, Esc clears."
            : "The lander still selected. Click here for its card, Esc clears.";
        var chips = Tab == "build" && (sel.None || tabOver) ? BuildChips(s, voice.Card.Press) : new List<BuildChip>();
        if (sel.None || tabOver) _deck.Body.ShowNothing(Tab == "log" ? Deck.Log(s, PhotoOf, PrintCount) : Deck.Colony(s, f, _data), Tab == "goals" ? Deck.Goals(s, _data, voice.Goals, voice.Card.GoalId) : Array.Empty<DeckColumn>(), chips,
            Tab == "earth" ? ManifestChips(s) : Array.Empty<ManifestChip>(), Tab == "earth" ? Deck.Manifest(s, f) : Array.Empty<DeckColumn>(),
            chips.FirstOrDefault(c => c.Kind == placing) is { } pc ? new PlacingNow(pc, placeWords ?? "", placeFits) : null,
            Tab == "jobs" ? JobRows(s, jobsLit) : Array.Empty<JobRow>(),
            Tab == "workers" ? Deck.WorkRows(s) : Array.Empty<WorkRow>(), Tab == "workers" ? Deck.HandsLine(s) : ("", Tone.Calm), overHint, Tab == "power" ? Deck.PowerNow(s, f, _data) : null);

        var keys = new List<DeckKey?>(ConsoleDeck.Keys)
        {
            // with nothing picked the first row opens the tabs' other lists: no blank caps
            sel.None ? new DeckKey("tab:jobs", "Jobs", "J", "Who does which work first") : Short(levers, 0),
            sel.None ? new DeckKey("tab:earth", "Earth", "L", "Buy from orbit, and load the next ship") : Short(levers, 1),
            sel.None ? new DeckKey("tech", "Tech map", "K", "What each building needs first, research and experiments") : Short(levers, 2),
            new DeckKey("power", "Power", "P", "Power overlay: what each building makes or draws", true, overlay == "power"),
            new DeckKey("air", "Air", "O", "Air overlay: each room's O₂ and CO₂", true, overlay == "air"),
            new DeckKey("roofs", "Roofs", "R", "Roofs off to see inside, or on. Every game starts with them on", true, roofsOff),
            new DeckKey("build", "Build", "B", "The build menu: pick a kind, place its site; the crew carry its kit from the cargo pad and build it", true, Tab == "build" && (sel.None || tabOver)),
            new DeckKey("camera", "Camera", "Tab", "Camera: isometric / top-down (the old game's views)"),
            new DeckKey("tab:colony", "Colony", "C", "The colony at a glance (Esc clears the selection)", true, (sel.None || tabOver) && Tab == "colony"),
        };
        _deck.ShowKeys(keys, caption);
        _deck.ShowOverlay(overlay);

        Minimap(s, overlay, cameraGround, timeNowS);
        MoreCard(s, sel);
        bool ups = UpgradesOpen && sel.Building is { Work: null } ub && _data.Upgrades.Values.Any(u => u.Fits.Contains(ub.Kind));
        _upgrades.Visible = ups;
        if (ups) { _more.Visible = false; _upgrades.Show(s, _data, sel.Building!, GetViewport().GetVisibleRect().Size.Y - _deck.TotalH - _strip.StripH - 90); PlaceMore(); }
    }

    /// <summary>The upgrades card is asked for (it shows while a building that takes one is picked).</summary>
    public bool UpgradesOpen { get; set; }
    readonly UpgradeCard _upgrades = new();

    /// <summary>The Jobs tab: every living colonist, the ones picked last lit and first.</summary>
    static List<JobRow> JobRows(ColonySnapshot s, IReadOnlySet<int>? lit)
    {
        var rows = new List<JobRow>(s.Colonists.Count);
        foreach (var c in s.Colonists)
        {
            if (!c.Alive) continue;
            var lv = new byte[WorkKind.Names.Length];
            for (int w = 0; w < lv.Length; w++) lv[w] = c.Priorities.Count > w ? c.Priorities[w] : (byte)WorkKind.Normal;
            rows.Add(new JobRow(c.Index, c.Name, Deck.Status(c, s.TimeS) + (c.ByYou ? " · your order" : ""), lv, lit?.Contains(c.Index) == true));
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
            chips.Add(new ManifestChip("depot:" + d.Item, d.Label, $"{d.Price:0} {e.Unit}", 0, !e.CutOff && d.Price <= e.MsHeld + 1e-9, Deck.DepotTip(e, d) + Deck.PartFor(_data, d.Item), Depot: true, Left: d.Left));
        foreach (var c in e.Catalogue)
        {
            int n = e.Manifest.FirstOrDefault(l => l.Item == c.Item)?.Count ?? 0;
            string what = c.Seat ? "a crew seat: a colonist for good" : c.Kg > 0 ? $"{c.Kg:0} kg" : "";
            chips.Add(new ManifestChip(c.Item, c.Label, $"{c.Price:0} {e.Unit}", n, !e.CutOff && c.Price <= e.MsHeld + 1e-9,
                $"{c.Label}: {what}, {c.Price:0} {e.Unit}.\nClick adds one to the manifest; right click takes one off (the {e.Unit} comes back)." + Deck.PartFor(_data, c.Item)));
        }
        return chips;
    }

    /// <summary>The build menu's cards: every kind with a menu in its header, in the data's order (the ladder of each group), with what it takes
    /// against what is here and, where it cannot go up now, the reason and the way out. Hint: the press id of HALE-9's button now.</summary>
    List<BuildChip> BuildChips(ColonySnapshot s, string? hint)
    {
        var held = new Dictionary<string, double>(StringComparer.Ordinal); // every resource in the colony's stores
        foreach (var st in s.Stores) held[st.Resource] = held.GetValueOrDefault(st.Resource) + st.Level;
        var chips = new List<BuildChip>();
        foreach (var def in _data.Buildings.Values)
        {
            if (def.Menu == null || !def.Buildable || def.BendOf != null) continue;   // a bend is laid with the straight passage in hand
            var cost = def.Cost;
            if (def.Marked)
            {
                chips.Add(new BuildChip(def.Id, def.Name, def.Menu, Thumb(def), BuildState.Ready, "Free", "Mark it where you want it. No kit, no work: it is there at once.", def.Blurb,
                    new List<DeckRow> { new("Cost", "nothing", Tone.Good), new("Ground", $"{def.FootprintW:0.#} × {def.FootprintD:0.#} m") }, hint == "place:" + def.Id, 0, false));
                continue;
            }
            bool needsKit = cost.KitKg > 0;
            double kg = held.GetValueOrDefault("kit_" + def.Id);
            int kits = needsKit ? (int)Math.Floor(kg / cost.KitKg + 1e-9) : 0;
            var rows = new List<DeckRow>(5);
            if (needsKit) rows.Add(new DeckRow(cost.EarthPart ?? "Kit from Earth", kits > 0 ? $"{kits} on the pad" : kg > 0 ? $"part of one, {kg:0} of {cost.KitKg:0} kg" : "none here", kits > 0 ? Tone.Good : Tone.Warning));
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

            BuildState state; string badge, says;
            if (s.Tech is { } tm && tm.Locks.TryGetValue(def.Id, out var lk))
            {
                // the tech map holds it back: a click opens the map there
                state = BuildState.Locked;
                var first = (lk.NeedsResearch ? new[] { lk.Node } : lk.DarkParents).Select(id => tm.Node(id)?.Label ?? id).ToList();
                badge = lk.NeedsResearch ? $"Research {first[0]}" : $"Needs {first.FirstOrDefault()}" + (first.Count > 1 ? $" +{first.Count - 1}" : "");
                says = (lk.NeedsResearch ? $"Research {first[0]} in the science lab first." : $"Needs {string.Join(" and ", first)} on the tech map first.") + " Click to see it there.";
            }
            else if (needsKit && kits == 0)
            {
                state = BuildState.NoKit;
                var depot = s.Earth?.Depot.FirstOrDefault(d => d.Item == "kit:" + def.Id && d.Left > 0);
                var line = s.Earth?.Catalogue.FirstOrDefault(c => c.Item == "kit:" + def.Id);
                string word = def.KitWord;   // "kit", or the Earth half's own name
                bool halves = cost.EarthPart != null && cost.Local.Count > 0;
                badge = depot != null ? $"{(cost.EarthPart != null ? "Earth part" : "Buy a kit")}, {depot.Price:0} {s.Earth!.Unit}" : cost.EarthPart != null ? "No Earth part here" : "No kit here";
                says = halves ? Deck.BothHalves(_data, def, depot?.Price ?? line?.Price, s.Earth?.Unit ?? "") + (depot != null ? $" The orbital depot has the {word} (Earth tab)." : line != null ? $" Earth can send the {word} on the next launch (Earth tab)." : $" Earth does not sell the {word} now.")
                    : depot != null ? $"No {word} here. The orbital depot sells one for {depot.Price:0} {s.Earth!.Unit} (Earth tab)."
                    : line != null ? $"No {word} here. Earth can send one on the next launch for {line.Price:0} {s.Earth!.Unit} (Earth tab)." : $"No {word} here, and Earth does not sell one now.";
            }
            else if (missing.Count > 0)
            {
                state = BuildState.Short;
                badge = shortBadge!;
                says = (cost.EarthPart != null ? $"The {def.KitWord} is here. " : "") + $"Short of {string.Join(" and ", missing)}. You can place it: the site waits for the rest.";
            }
            else
            {
                state = BuildState.Ready;
                badge = cost.EarthPart != null ? "Ready to build" : needsKit ? kits == 1 ? "1 kit ready" : $"{kits} kits ready" : "Materials ready";
                says = needsKit ? $"Ready. The crew carry the {def.KitWord} over from the cargo pad." : "Ready. Everything it needs is in store.";
            }
            chips.Add(new BuildChip(def.Id, def.Name, def.Menu, Thumb(def), state, badge, says, def.Blurb, rows, hint == "place:" + def.Id, kits, def.Bend != null));
        }
        return chips;
    }

    /// <summary>A pad that comes with a vehicle shows the vehicle.</summary>
    string? Thumb(BuildingDef def) => Thumb(def.Special?.Brings is { } v && _data.Vehicles.TryGetValue(v, out var brings) ? brings.Model : def.Model);
    static string? Thumb(string model) => model.Length > 0 ? $"res://art/thumbs/{model}.png" : null;

    /// <summary>A lever as a keycap: the same id and key, a word short enough for the cap.</summary>
    static DeckKey? Short(List<DeckKey?> levers, int i)
    {
        if (i >= levers.Count || levers[i] is not { } k) return null;
        string label = k.Id switch { "up" => "Up", "down" => "Down", "switch" => k.Label switch { "Switch off" => "Off", "Close up" => "Close", "Open up" => "Open", _ => "On" }, "route" when k.Label is "Draw route" or "Send route" => k.Label[..4] == "Send" ? "Send" : "Route", "home" => "Home", "remove" => k.Label == "Cancel site" ? "Cancel" : "Dismantle", _ => k.Label };
        return k with { Label = label };
    }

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
        _more.Size = Vector2.Zero;
        PlaceMore();
    }
}

/// <summary>What is selected, as the console needs it: the building or colonist, and which levers work now.</summary>
public readonly record struct Selection(BuildingSnap? Building, CrewMemberSnap? Colonist, bool CanUp, bool CanDown, bool? SwitchedOn, bool MoreOpen, ShipSnap? Ship = null,
    IReadOnlyList<CrewMemberSnap>? Group = null)
{
    /// <summary>A vehicle, and the survey route being drawn for it (its card's numbers, how many points, whether the tool is on).</summary>
    public VehicleSnap? Vehicle { get; init; }
    /// <summary>A known site (data/expeditions.json).</summary>
    public ExpeditionSnap? Site { get; init; }
    public RouteCostSnap? Route { get; init; }
    public int RoutePoints { get; init; }
    public bool Drawing { get; init; }
    public bool None => Building == null && Colonist == null && Ship == null && Group == null && Vehicle == null && Site == null;
}

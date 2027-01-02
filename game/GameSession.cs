using System.Diagnostics;
using System.Globalization;
using System.IO;
using MarsColony.Advice;
using MarsColony.Data;
using MarsColony.Host;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// One running game (ARCHITECTURE.md section 1, the View): reads snapshots through the Host and sends orders to Plan. The colony
/// runs on its own thread (LiveColony); this node only draws the newest snapshot and places the colonists between ticks. The
/// screen is the mission control console (Hud): it refreshes a few times a second from the snapshot, the forecast and Advice.
/// Main makes one per game (and a frozen one behind the start menu) and frees it when the game ends.
///
/// Switches it reads (after --): --skip-to SOL, --speed 0-4, --select ID (a building id, or crew:N), --order bump:ID:+1 (up) or
/// -1 (down),off:ID, --cam base|wide|top|colony|block, --roofs auto|on|off (on: none goes by itself either), --overlay power|air, --tab colony|needs|goals|build|earth, --manifest ITEM,COUNT;... (bought after --skip-to),
/// --trouble storm|flare|puncture[,SOLS];... (one on its way, after --skip-to or --load), --more, --perf on|off,
/// --place KIND,X,Y[,ROT];... (sites placed before --skip-to runs), --ghost KIND,X,Y[,ROT] (placing, the ghost held there, not at the mouse),
/// --look X,Y,DIST (the camera on that spot), --sites-at 0.97 (every building site drawn that far),
/// --inside A|B (which version of data/inside.json is drawn with the roofs off).
/// </summary>
public partial class GameSession : Node3D
{
    /// <summary>Esc with nothing to close: the pause menu.</summary>
    public event Action? MenuWanted;
    /// <summary>The end screen's buttons: start the same start again, or the main menu.</summary>
    public event Action? RestartWanted, MainMenuWanted;
    readonly DustDevils _devils = new();
    readonly HoleLayer _holes = new();
    readonly SoilLayer _soil = new();
    SoundScene? _sound;          // what the colony sounds like from here (null: no sound)
    EndScreen _end = null!;
    bool _endShown;
    /// <summary>A line for the toast ("Slowed to 1x: ...").</summary>
    public event Action<string>? Said;

    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    /// <summary>The speeds by key: 0 stands still, the rest are data/clock.json's.</summary>
    public static double[] Ladder { get; private set; } = { 0, 1, 1, 1, 1 };
    const double HudEveryS = 0.25;         // the console's words refresh this often (the clock every snapshot)

    readonly ColonyHost _host;
    readonly Dictionary<string, string> _args;
    readonly string? _autosavePath;
    readonly bool _backdrop;
    readonly string? _loadedFrom;   // the save file it came from
    WorldText _labels = null!;
    OpeningRules _openingRules = null!;
    Opening? _opening;           // the first shot of a new colony
    LiveColony _live = null!;
    FrameWatchdog? _watchdog;
    GameData _data = null!;
    WorldLayer _world = null!;
    ScoutLayer _scout = null!;
    BuildingLayer _buildings = null!;
    CrewLayer _crew = null!;
    LockLayer _locks = null!;
    CrateLayer _crates = null!;
    readonly HeapLayer _heaps = new();
    UpgradeLayer _upgradeMarks = null!;
    Banks _banks = null!;
    Roofs _roofs = null!;
    ShipLayer _ships = null!;
    VehicleLayer _vehicles = null!;
    readonly PipeLayer _pipes = new();
    readonly PowerLines _power = new();
    YardLights _yard = null!;
    readonly StormDust _stormDust = new();
    TyreMarks _tyres = null!;
    WearRules _wearRules = null!;
    readonly SiteLayer _siteMarks = new();
    WearLayer? _wear;
    // a survey route being drawn for the picked vehicle: its points (a new list on every change), and the route card's answer for it
    Ghost _ghost = null!;
    string? _placing;            // the kind being placed, or null
    List<(double X, double Y)>? _street;   // a passage in hand and the button held: the path dragged so far (Host/Street.cs)
    StreetPlan? _streetPlan;
    int _bend;                     // a passage in hand on a hatch: straight on, or bent to the left (-1) or the right (1)
    string _ghostKind = "";        // the kind the ghost shows and a click places: the one in hand, or its bent piece
    bool _turnedByHand;            // Q or E: the angle is the player's own, neighbours no longer line it up
    double _placeRot, _ghostRot;   // the turn the player has; the turn the ghost shows (a hatch may turn it)
    (double X, double Y)? _ghostPinned;
    Vector2 _mouse = new(-1, -1);   // --ghost: held at a spot instead of the mouse
    PlaceCheck _placeCheck;
    (double X, double Y) _placeAt;
    string? _placeWords;
    (string, long, ForecastSnapshot?) _nightOf;   // what the night says of the kind in the hand (Deck.NightWords), asked again when either changes
    (string, int, int) _gasOf;   // and what the gas tanks say of it (Deck.GasWords)
    string _gasWords = "";
    string _nightWords = "";
    CameraRig _rig = null!;
    Hud _hud = null!;
    Node3D _marker = null!;
    SelectionMarks _marks = null!;
    readonly CrewGrid _grid = new();
    double _gridAt = double.NegativeInfinity, _hoverAt = double.NegativeInfinity, _litAt = double.NegativeInfinity;
    readonly List<int> _near = new(), _boxLit = new();
    Vector2 _boxEnd;
    int _hoverCrew = -1;            // the colonist under the mouse, or -1
    string? _hoverBuilding;         // else the building under the mouse
    const double GridEveryS = 0.1, HoverEveryS = 0.05, LitEveryS = 0.04;
    WorldTag _nameTag = null!;
    ColonySnapshot? _shown;
    Rect2 _rect;
    int _speedIndex = 1, _lastRunning = 1;
    Node3D? _thumb;

    /// <summary>A card picture: one kind's model (or "lander") alone on open ground well away from the base, no labels, no console. All the
    /// pictures come from here (tools/thumbs.sh), so a card shows what stands on the plain.</summary>
    public bool ShowThumb(string kind)
    {
        var spot = new Vector3(_rect.End.X + 38, 0, -(_rect.Position.Y - 38));
        const float yard = 45;   // the picture's own ground, level and swept of rocks
        var pad = new LevelPad(spot.X - yard, -spot.Z - yard, spot.X + yard, -spot.Z + yard, 0);
        _world.Terrain.Reshape(new World.Land(_host.World, new[] { pad }), new[] { pad });
        Node3D node;
        var built = kind.Split('@');   // KIND@25: a quarter built, as its site looks then
        var fitted = built[0].Split('+');   // KIND+UPGRADE+UPGRADE: with those fitted to it; KIND!: with its roof off
        bool open = fitted[0].EndsWith('!'); fitted[0] = fitted[0].TrimEnd('!');
        var a = fitted[0].Split(',');   // KIND[,X,Z,SIZE[,UP]]: one corner of a wide one (a pad's charger, not its long lane)
        float share = built.Length > 1 ? float.Parse(built[1], Inv) / 100 : 1;
        if (_data.Buildings.TryGetValue(kind = a[0], out var def))
        {
            node = open ? BuildingLayer.Open(def, _data, spot) : BuildingLayer.Lone(def, _data, spot, fitted.Length > 1 ? 1 : share);
            UpgradeLayer.Lone(node, kind, fitted[1..], _data, share, open);
            if (def is { Marked: true, Pile: { } heap }) node.AddChild(HeapLayer.Lone((float)heap.MaxRadiusM * 0.7f));   // a spot alone says little: its card shows it in use
            if (def.Stacks.Count > 0) node.AddChild(HeapLayer.LoneStacks(def.Stacks));
        }
        else if (kind == "lander") node = BuildingLayer.Lone(Models.Models.Lander(), spot);
        else if (kind == "drop_capsule") node = BuildingLayer.Lone(Models.Models.DropCapsule(open: true), spot);
        else if (_data.Vehicles.TryGetValue(kind, out var rover)) { node = _vehicles.Portrait(rover); node.Transform = new Transform3D(new Basis(Vector3.Up, 0.5f + Mathf.Pi), spot); }
        else if (kind.StartsWith("site_", StringComparison.Ordinal)) SiteLayer.Raise(node = new Node3D { Position = spot }, kind[5..]);
        else return false;
        _thumb?.QueueFree();
        AddChild(_thumb = node);
        // framed by what is really there: a mast or a long vault fills the square as well as a hut does
        var box = new Aabb();
        void Take(Node n, Transform3D to)
        {
            if (n is Node3D { Visible: false }) return;
            if (n is Node3D at && n != node) to *= at.Transform;
            Aabb? b = n is MeshInstance3D { Mesh: { } mesh } ? to * mesh.GetAabb() : n is MultiMeshInstance3D { Multimesh: { } many } ? to * (many.GetInstanceTransform(0) * many.Mesh.GetAabb()) : null;
            if (b is { } got) box = box.Size == Vector3.Zero ? got : box.Merge(got);
            foreach (var c in n.GetChildren()) Take(c, to);
        }
        Take(node, new Transform3D(node.Basis, Vector3.Zero));
        if (a.Length > 3) { float r = float.Parse(a[3], Inv); box = new Aabb(new Vector3(float.Parse(a[1], Inv) - r, a.Length > 4 ? float.Parse(a[4], Inv) : 0, float.Parse(a[2], Inv) - r), new Vector3(2 * r, r, 2 * r)); }
        const float yaw = -35, pitch = 30;
        var look = Basis.FromEuler(new Vector3(Mathf.DegToRad(-pitch), Mathf.DegToRad(yaw), 0));
        float half = 0;
        for (int i = 0; i < 8; i++)
        {
            var p = look.Inverse() * (box.GetEndpoint(i) - box.GetCenter());
            half = Mathf.Max(half, Mathf.Max(Mathf.Abs(p.X), Mathf.Abs(p.Y)) + 0.35f * p.Z);
        }
        _rig.Lens(CameraRig.FreeFovDeg);
        _rig.Frame(spot + box.GetCenter(), Mathf.Max(half * 0.92f / Mathf.Tan(Mathf.DegToRad(CameraRig.FreeFovDeg) / 2), 1), yaw, pitch);
        _rig.Lens(ThumbLensDeg);
        return true;
    }
    const float ThumbLensDeg = 26;

    bool _thumbOnly;   // --thumb KIND: the console hidden, one model framed for a card picture
    string? _selected;           // building id, or "crew:N"
    List<int>? _group;           // a box of colonists (two or more); _selected is null then
    // a console tab opened over the selection: the tab shows, the selection (rings, right click orders) stays.
    // It holds for the selection it was opened on; a new pick shows the card again.
    string? _tabOverSel; List<int>? _tabOverGroup; bool _tabOverOn;
    bool Picked => _selected != null || _group != null;
    bool TabOver => _tabOverOn && Picked && _tabOverSel == _selected && ReferenceEquals(_tabOverGroup, _group);
    void OpenTabOver() { _tabOverOn = Picked; _tabOverSel = _selected; _tabOverGroup = _group; _hudDirty = true; }
    HashSet<int>? _jobsLit;      // the colonists picked when the Jobs tab opened: lit and first in its grid
    BoxMarquee _box = null!;
    bool _boxing;
    Vector2 _rPressAt;
    readonly TurnHint _turnHint = new();   // the turning keys, by the pointer while a building is in hand
    Label _intentLabel = null!;     // what a right click would do now, by the pointer (crew selected)
    OrderIntent? _intent;
    Input.CursorShape _cursor = Input.CursorShape.Arrow;
    readonly List<(Vector3 A, Vector3 B)> _orderLines = new();
    readonly List<int> _spotCrew = new();
    readonly Dictionary<int, double> _orderEndSeen = new();   // per colonist: the end time of their last order already said
    string? _overlay;            // power, air
    string? _tagHover;           // the building under the mouse when the tags were last set
    Dictionary<string, MapTag> _tags = NoTags;
    bool _moreOpen;
    double _hudAt = double.NegativeInfinity;
    bool _hudDirty = true;
    HashSet<string>? _warned;   // the warning and critical rows already seen, for auto-slow
    bool _frozen;
    static readonly Dictionary<string, MapTag> NoTags = new();
    BaseSheet? _base;
    readonly FxLayer _fx = new();
    double _clock;              // view seconds, for the shaders
    const double ClockWrapS = 10000;
    double _autosaveSeen = -1;
    double _viewMs, _frameMsAvg, _hudMs;
    Vector2 _pressAt;
    RoofsAre _roofsAre;   // R goes round the three; auto at every new or loaded game (--roofs sets it for a picture, and on behind the start menu)
    const float PickPx = 30f;   // a click this close to a colonist on screen picks them, before the building they stand at

    /// <param name="backdrop">Behind the start menu: no console, no sim thread.</param>
    public GameSession(ColonyHost host, Dictionary<string, string> args, string? autosavePath, int speedIndex, bool backdrop = false, string? loadedFrom = null)
    {
        _loadedFrom = loadedFrom;
        _host = host; _args = args; _autosavePath = autosavePath; _speedIndex = speedIndex; _backdrop = backdrop;
        _lastRunning = Math.Max(1, speedIndex);
    }

    public LiveColony Live => _live;

    /// <summary>Saves the colony (LiveColony.Save) and, once that file is there, the boot prints and the pace log beside it.</summary>
    public Task<SaveCost> Save(string path)
    {
        var save = _live.Save(path);
        KeepPrints(path, save);
        return save;
    }

    /// <summary>The prints copied now and written on another thread, after the save they go with (a save that fails leaves the old ones).</summary>
    void KeepPrints(string path, Task save)
    {
        var prints = _crew.Prints.Copy();
        ulong seed = _host.WorldSeed;
        var pace = _paceLog.Copy(seed);
        _printsKept = Task.WhenAll(_printsKept, save.ContinueWith(t => { if (t.IsCompletedSuccessfully && ColonyHost.ReadInfo(path) is { CanLoad: true } info) { PrintLayer.Write(path, seed, info.Sol, prints); pace(path, info.Sol); } }, TaskScheduler.Default));
    }
    Task _printsKept = Task.CompletedTask;

    PaceLog _paceLog = null!;
    double _paceAtS = double.NaN, _handsStillS;
    Vector2 _mouseWas; int _speedWas; long _ordersWas;

    /// <summary>The frame's share of the pace log. Not counted: a menu, the curtain, the first shot, a window that is not in front, and a pause with nobody there.</summary>
    void LogPace(double sol, double nowS, double delta)
    {
        double gameH = double.IsNaN(_paceAtS) ? 0 : Math.Max(0, nowS - _paceAtS) / _host.SolS * 24;
        _paceAtS = nowS;
        long orders = _live.OrdersGiven;
        var mouse = GetViewport().GetMousePosition();
        _handsStillS = mouse != _mouseWas || _speedIndex != _speedWas || orders != _ordersWas || ViewStillS < _handsStillS ? 0 : _handsStillS + delta;
        if (orders != _ordersWas) _paceLog.Ordered(sol, (int)(orders - _ordersWas));
        (_mouseWas, _speedWas, _ordersWas) = (mouse, _speedIndex, orders);
        if (_backdrop || _frozen || _covered || _opening != null || !DisplayServer.WindowIsFocused() || _speedIndex == 0 && _handsStillS > _data.Clock.AwayAfterS) return;
        _paceLog.Ran(sol, _speedIndex, delta, gameH);
    }
    const int PrintsWaitMs = 2000;   // leaving the game waits this long for a file being written
    public int SpeedIndex => _speedIndex;

    /// <summary>How long ago (s) the player last moved the view.</summary>
    public double ViewStillS => _rig?.StillS ?? double.MaxValue;

    /// <summary>All that the camera sees stands and lies there: the picture may be shown.</summary>
    public bool InView => _seenFrames > 1 && _world.Terrain.InView && _wear is { Settled: true } && _tyres.Settled;
    int _seenFrames;

    /// <summary>It is behind Main's curtain: the clock and the first shot wait, and the ground comes up as fast as it can.</summary>
    public bool Covered
    {
        get => _covered;
        set
        {
            if (value == _covered) return;
            _world.Terrain.Covered = value;
            if (value) { _covered = true; _uncovered = _speedIndex; if (_speedIndex > 0) _live.Speed = Ladder[0]; }
            else { _covered = false; if (_speedIndex == _uncovered) _live.Speed = Ladder[_speedIndex]; }
        }
    }
    bool _covered; int _uncovered;

    /// <summary>Under a menu: hears no keys or clicks, the camera holds still.</summary>
    public bool Frozen
    {
        get => _frozen;
        set { _frozen = value; if (_rig != null) _rig.Frozen = value; }
    }

    public override void _Ready()
    {
        var args = _args;
        var host = _host;
        _data = host.Data;
        Ladder = _data.Clock.Speeds.Prepend(0).ToArray();
        // --tick-rate R: ticks a second at 1x, for pictures on a slow machine: things move and raise dust, the light stays where it was
        _live = new LiveColony(host, args.TryGetValue("tick-rate", out var tr1) ? double.Parse(tr1, Inv) : null, autosavePath: _autosavePath);
        if (args.TryGetValue("place", out var places))
            foreach (var pl in places.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var a = pl.Split(',');
                host.Order(new PlaceOrder(a[0], double.Parse(a[1], Inv), double.Parse(a[2], Inv), a.Length > 3 ? double.Parse(a[3], Inv) : 0));
                host.ApplyOrders();
            }
        if (args.TryGetValue("skip-to", out var skip)) _live.SkipTo(double.Parse(skip, Inv));
        if (args.TryGetValue("order", out var orders))
            foreach (var o in orders.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                var p = o.Split(':');
                // bump:ID:+1 is one band up (higher priority), like the card's Band up; the order counts in band steps down
                if (p[0] == "bump") _live.Order(new BumpOrder(p[1], -int.Parse(p[2], Inv)));
                else if (p[0] == "off") _live.Order(new SwitchOrder(p[1], false));
                else if (p[0] == "eva") _live.Order(new EvaOrder(p[1]));
            }
        // --drive ID:x,y;x,y|...: vehicles sent out on those routes (for shots of a rover under way)
        if (args.TryGetValue("drive", out var drives))
            foreach (var one in drives.Split('|', StringSplitOptions.RemoveEmptyEntries))
                if (one.IndexOf(':') is var at and > 0) host.Order(new VehicleRouteOrder(one[..at], one[(at + 1)..]));
        if (args.TryGetValue("then-skip", out var later)) _live.SkipTo(double.Parse(later, Inv));   // on again, so the driver is aboard and under way
        // --manifest ITEM,COUNT;...: lines bought after --skip-to (Mission Support is earned by then), as the Earth tab's clicks would
        if (args.TryGetValue("manifest", out var man))
            foreach (var line in man.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var a = line.Split(',');
                _live.Order(new ManifestOrder(a[0], a.Length > 1 ? int.Parse(a[1], Inv) : 1));
            }
        // --trouble KIND[,SOLS];...: a storm, flare or puncture, that many sols from now (else at once, a storm and a flare after their warning)
        if (args.TryGetValue("trouble", out var tr))
            foreach (var one in tr.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var a = one.Split(',');
                _live.Order(new TroubleOrder(a[0], a.Length > 1 ? double.Parse(a[1], Inv) : a[0] == "storm" ? 2.99 : a[0] == "flare" ? 0.04 : 0));
            }
        _selected = args.TryGetValue("select", out var sel) ? sel : null;
        // --route ID:x,y;x,y...: the route tool open on vehicle ID with those points drawn (for shots of the route card)
        if (args.TryGetValue("route", out var rt) && rt.IndexOf(':') is var colon and > 0)
        {
            _selected = "veh:" + rt[..colon];
            _route = VehicleRouteOrder.Points(rt[(colon + 1)..]);
            _routeSteps.AddRange(Enumerable.Range(0, _route.Count));
        }
        if (args.TryGetValue("overlay", out var ov) && ov is "power" or "air") _overlay = ov;
        _moreOpen = args.ContainsKey("more");

        var s = _live.Latest;
        _rect = Bounds(s);
        _world = new WorldLayer { LatitudeDeg = (float)_data.Law("latitude"), Posed = _backdrop ? MenuSun : null };
        AddChild(_world);
        OnLand.Clear(); CrewLayer.Clear(); Rooms.Clear(); Stands.Clear(); Banks.Clear();
        OnLand.Take(s, _host.World, k => TyreMarks.IsPad(_data, k));
        AddChild(_devils);
        _devils.Build(_host.World, _data.Clock.GameSPerRealS);
        _world.Build(_host.World, OnLand.Now!, s.Buildings.Select(b =>
        {
            var (hx, hy) = _data.Buildings.TryGetValue(b.Kind, out var bd) ? Placement.Half(bd, b.RotDeg) : (1.0, 1.0);
            return new Rect2((float)(b.X - hx), (float)(b.Y - hy), (float)(2 * hx), (float)(2 * hy));
        }));
        _world.Ground(s.Ground);
        AddChild(_holes);
        SoilLayer.Prewarm(_data);
        AddChild(_soil);
        _scout = new ScoutLayer { ScannedShare = _data.Hints.SurveyRadarDoneShare, Data = _data };
        AddChild(_scout);
        _scout.Build(_host.World, _world.Terrain, s);
        if (args.ContainsKey("ice")) _scout.SetIceView(true);   // --ice: start on the ice view (shots)
        _buildings = new BuildingLayer();
        AddChild(_buildings);
        _buildings.RememberHeights(_data);
        double bakeMs = BuildingLayer.Prewarm(_data);
        if (!_backdrop) GD.Print($"models baked up front: {bakeMs:0} ms");
        _buildings.Build(s, _data);
        _locks = new LockLayer { Soil = _world.Terrain.BankMaterial, Loose = _world.Terrain.StoneBook };
        AddChild(_locks);
        LockLayer.Current = _locks;
        _locks.Build(s, _data);
        if (args.TryGetValue("roofs", out var roofs)) _roofsAre = roofs switch { "off" => RoofsAre.Off, "on" => RoofsAre.On, _ => RoofsAre.Auto };
        _crew = new CrewLayer();
        CrewLayer.ChildHeight = (float)_data.People.Num("child_height"); CrewLayer.SolS = s.SolS;
        AddChild(_crew);
        if (_loadedFrom != null) _crew.Prints.Read(_loadedFrom, host.WorldSeed, s.Sol);
        _paceLog = _loadedFrom != null ? PaceLog.Read(_loadedFrom, host.WorldSeed, s.Sol, Ladder.Length) : new PaceLog(Ladder.Length);
        _crates = new CrateLayer();
        _crates.Setup(_data);
        AddChild(_crates);
        _heaps.Setup(_data);
        AddChild(_heaps);
        UpgradeLayer.Check(_data);
        BuildingLayer.SitesAt = args.TryGetValue("sites-at", out var sitesAt) ? float.Parse(sitesAt, Inv) : null;
        UpgradeLayer.All = args.TryGetValue("upgrades", out var all);   // all, or one of them by its id
        UpgradeLayer.Only = all is null or "all" ? null : all;
        _upgradeMarks = new UpgradeLayer();
        AddChild(_upgradeMarks);
        AddChild(_banks = new Banks(_data, _world.Terrain, _world.Terrain.StoneBook));
        _banks.Cut(_buildings.Cutaway);
        AddChild(_roofs = new Roofs(_banks, _buildings, _upgradeMarks, _soil, _locks));
        _ships = new ShipLayer();
        AddChild(_ships);
        _vehicles = new VehicleLayer();
        AddChild(_vehicles);
        AddChild(_fx);
        AddChild(_pipes);
        AddChild(_power);
        AddChild(_tyres = new TyreMarks(_wearRules = new WearRules(MarsColony.Data.Loader.FindDataDir(ProjectSettings.GlobalizePath("res://"))), _data));
        _crew.Prints.Rules(_wearRules);
        _buildings.Rules = _openingRules = new OpeningRules(MarsColony.Data.Loader.FindDataDir(ProjectSettings.GlobalizePath("res://")));
        AddChild(_yard = new YardLights(MarsColony.Data.Loader.FindDataDir(ProjectSettings.GlobalizePath("res://")), _data));
        AddChild(_stormDust);
        AddChild(_siteMarks);
        _ghost = new Ghost();
        AddChild(_ghost);
        _rig = new CameraRig { ProcessPriority = -1, Turning = () => _placing != null, Turn = TurnGhost, Ground = (x, z) => OnLand.At(x, -z) };
        AddChild(_rig);   // it moves before this node's own frame, so what is drawn is picked for where the camera is now
        string cam = args.TryGetValue("cam", out var cm) ? cm : "base";
        Frame(cam);
        // a normal start: the old game's isometric view on the base (its default since 2026-10-07); --preset top looks straight down
        if (args.TryGetValue("preset", out var pre)) _rig.UsePreset(pre == "top" ? 1 : 0);
        else if (!args.ContainsKey("cam")) _rig.UsePreset(0);
        if (!args.ContainsKey("look") && PickedVehicle is { } lookAt && s.Vehicles.FirstOrDefault(v => v.Id == lookAt) is { } lv)
        {
            // a picked vehicle at the start (--select veh:ID, --route): the camera on it, or on its route's middle while one is drawn
            double fx = lv.X, fy = lv.Y, size = 70;
            if (_route is { Count: > 0 } dr)
            {
                double x0 = Math.Min(lv.X, dr.Min(p => p.X)), x1 = Math.Max(lv.X, dr.Max(p => p.X)), y0 = Math.Min(lv.Y, dr.Min(p => p.Y)), y1 = Math.Max(lv.Y, dr.Max(p => p.Y));
                fx = (x0 + x1) / 2; fy = (y0 + y1) / 2; size = Math.Max(120, Math.Max(x1 - x0, y1 - y0) * 1.3);
            }
            _rig.Frame(new Vector3((float)fx, 0, (float)-fy), (float)size, CameraRig.IsoYawDeg, 42);
        }
        if (args.TryGetValue("look", out var look))
        {
            var l = look.Split(',').Select(v => float.Parse(v, Inv)).ToArray();
            _rig.Frame(new Vector3(l[0], 0, -l[1]), l.Length > 2 ? l[2] : 60, l.Length > 3 ? l[3] : -30, l.Length > 4 ? l[4] : 38);   // X,Y,DIST[,YAW,PITCH]
            if (l.Length > 5) _rig.Lens(l[5]);
        }
        if (args.TryGetValue("thumb", out var thumbKind)) _thumbOnly = ShowThumb(thumbKind);
        _rig.MaxDistance = Mathf.Max(2500f, Mathf.Max(_rect.Size.X, _rect.Size.Y) * 2);
        var map = _host.World;
        _rig.Keep(new Rect2((float)map.X0, (float)-map.Y1, (float)map.WidthM, (float)map.DepthM), MarsColony.Data.Loader.FindDataDir(ProjectSettings.GlobalizePath("res://")));
        _marker = Marker(new Color(1f, 0.85f, 0.3f));
        AddChild(_marker);
        _marks = new SelectionMarks { SheetOf = kind => _data.Buildings.TryGetValue(kind, out var def) ? Models.Models.SheetOf(def.Model, (float)def.FootprintW, (float)def.FootprintD) : null, InRows = kind => _data.Buildings.TryGetValue(kind, out var def) && def.Clearance.Row?.Group == "solar" };
        AddChild(_marks);
        var boxLayer = new CanvasLayer { Layer = 5 };
        AddChild(boxLayer);
        _box = new BoxMarquee();
        boxLayer.AddChild(_box);
        _intentLabel = new Label { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        _intentLabel.AddThemeFontSizeOverride("font_size", 17);
        _intentLabel.AddThemeConstantOverride("outline_size", 6);
        _intentLabel.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.9f));
        boxLayer.AddChild(_intentLabel);
        boxLayer.AddChild(_turnHint);
        _nameTag = SelectionMarks.Tag(new Color(1, 0.92f, 0.6f), 5);
        AddChild(_nameTag);
        AddChild(_labels = new WorldText());
        if (!_args.ContainsKey("no-hud") && !_backdrop) (_labels.Dials, _labels.Ice) = (new HatchDials(_openingRules, _data), _scout.Tags);

        if (SoundDesk.Current is { } desk) _sound = new SoundScene(desk);
        _hud = new Hud();
        _hud.Setup(_data);
        AddChild(_hud);
        var endLayer = new CanvasLayer { Layer = 30 };
        AddChild(endLayer);
        _end = new EndScreen();
        endLayer.AddChild(_end);
        _end.RestartPressed += () => RestartWanted?.Invoke();
        _end.MenuPressed += () => MainMenuWanted?.Invoke();
        _hud.PerfShown = args.TryGetValue("perf", out var perf) ? perf != "off" : GameSettings.FrameLine && !_backdrop;   // F3 in play, kept for the next start
        _hud.PerfSim = PerfSim;
        if (args.TryGetValue("tab", out var tab) && tab is "colony" or "power" or "goals" or "build" or "earth" or "crew" or "people" or "workers" or "jobs" or "log") _hud.SetTab(tab);
        if (args.TryGetValue("ghost", out var gh))
        {
            var a = gh.Split(',');
            _hud.SetTab("build");
            _placing = a[0];
            _placeRot = a.Length > 3 ? double.Parse(a[3], Inv) : 0;
            _ghostPinned = (double.Parse(a[1], Inv), double.Parse(a[2], Inv));
        }
        _hud.SpeedPicked += PickSpeed;
        _hud.KeyPressed += Press;
        _hud.Found.Heard += key => _live.Order(new HeardOrder(key));
        _hud.NeedPicked += id => { Select(id); if (id.StartsWith("site:", StringComparison.Ordinal) || id.StartsWith("crew:", StringComparison.Ordinal)) LookAt(id); };   // a site is far off, and somebody in trouble has to be found: the camera goes there
        _hud.Confirm.Confirmed += ConfirmedPowerLoss;
        _hud.Dismantle.Pressed += id => { if (id.Length > 0) Press(id); else CloseAsk(); };
        _hud.MapPicked += xy => _rig.Focus = new Vector3(xy.X, 0, -xy.Y);
        _rig.Frozen = _frozen;
        if (_thumbOnly || args.ContainsKey("no-hud")) { _hud.Visible = false; _marker.Visible = false; }   // --no-hud: the picture alone
        if (args.ContainsKey("frame-times")) TimeFrames();
        if (args.ContainsKey("opening")) AddChild(_opening = new Opening(_rig, _hud, _world, OpeningFrom, s.Colonists.Select(c => c.Name).ToArray()));
        if (_backdrop)
        {
            _hud.Visible = _scout.Visible = _siteMarks.Visible = _labels.Visible = false;   // the picture alone
            _speedIndex = 0;
        }
        SetSpeed(_speedIndex);
        OpenAlbum(s);
        if (!_backdrop && !AlbumCheck)
        {
            _live.Start();
            var live = _live;
            _watchdog = new FrameWatchdog(() =>
            {
                var snap = live.Latest;
                return string.Format(Inv, "Colony: sol {0:0.000}, speed {1:0}x, {2} buildings, layout {3}, {4} colonists. Sim thread: {5:0.0} ticks/s, {6:0.00} ms/tick.",
                    snap.Sol, live.Pace, snap.Buildings.Count, snap.LayoutVersion, snap.Colonists.Count, live.TicksPerSecond, live.MsPerTick);
            }, _autosavePath != null ? Path.GetDirectoryName(_autosavePath) : null);
        }
    }

    // the start menu's picture: the base right of the words, low and close at dusk, the camera drifting slowly round it
    static readonly Vector3 MenuFocus = new(-10.9f, 0, 5.2f);
    const float MenuYawDeg = 42, MenuPitchDeg = 7, MenuSwingDeg = 6;
    float _menuDistance;
    static readonly (float, float) MenuSun = (1.6f, 266f);
    static readonly (Vector3, float, float, float) OpeningFrom = (new Vector3(-3, 0, -2), 34, 58, 5);   // near the title's picture, the base in the middle

    void Frame(string cam)
    {
        if (cam == "wide") _rig.Frame(new Vector3(3, 0, -6), 75, -28, 40);
        else if (cam == "colony") _rig.Frame(new Vector3(_rect.GetCenter().X, 0, -_rect.GetCenter().Y), Mathf.Max(_rect.Size.X, _rect.Size.Y) * 0.75f + 80, -20, 50);
        else if (cam == "block") _rig.Frame(new Vector3(60, 0, -60), 210, -25, 38);
        else if (cam == "menu") { _rig.Frame(MenuFocus, 33, MenuYawDeg, MenuPitchDeg); _rig.Lens(CameraRig.PresetFovDeg); _menuDistance = _rig.Distance; }
        else if (cam == "top") _rig.Frame(new Vector3(2, 0, -10), 95, 0, 80);
        else _rig.Frame(new Vector3(-3, 0, 1), 46, -32, 36);   // the base, its lock and the cargo pad: where the crew walk
    }

    public void SetSpeed(int i)
    {
        if (i != _speedIndex && !_frozen) SoundDesk.Current?.Ui(i == 0 ? "pause" : _speedIndex == 0 ? "run" : "click");
        _speedIndex = i;
        if (i > 0) _lastRunning = i;
        _live.Speed = Ladder[i];
        _hud?.Speed(i);
    }

    /// <summary>The player's own pick (a key or a keycap): the nights go by faster again, if an alarm had held that off.</summary>
    void PickSpeed(int i)
    {
        if (i > 0) _live.NightHeld = false;
        SetSpeed(i);
    }

    /// <summary>Down to the slow speed for something the player should see, and that speed it is, in the small hours too. False: it already runs no faster than `above`.</summary>
    bool SlowDown(int above)
    {
        if (!GameSettings.AutoSlow || _live.Pace <= Ladder[above]) return false;
        _live.NightHeld = true;
        SetSpeed(GameSettings.SlowToIndex);
        return true;
    }

    // ---- the confirm before a power source goes: the what-if forecast (the colony without it) runs while the card is up
    string? _askId;
    volatile ForecastSnapshot? _whatIf;
    int _askSerial;

    bool IsPowerSource(BuildingSnap b) => _data.Buildings.TryGetValue(b.Kind, out var d) && d.IsPowerSource;

    void AskPowerLoss(BuildingSnap b)
    {
        var (title, body, tone) = Deck.PowerLoss(_live.Latest, b, false, _live.Forecast, null);
        _hud.Confirm.Show(title, body, tone, "Switch off");
        AskWithout(new[] { b });
    }

    void AskWithout(IReadOnlyList<BuildingSnap> all)
    {
        _askId = all[0].Id; _whatIf = null;
        _askMany = all.Count > 1 ? all.Select(b => b.Id).ToList() : null;
        int serial = ++_askSerial;
        _live.ForecastWithout(all.Select(b => b.Id).ToList()).ContinueWith(t => { if (serial == _askSerial && t.IsCompletedSuccessfully) _whatIf = t.Result; });
    }

    void ConfirmedPowerLoss()
    {
        if (_askId == null) return;
        foreach (var id in _askMany ?? new List<string> { _askId }) _live.Order(new SwitchOrder(id, false));
        _askId = null; _askMany = null;
        _hudDirty = true;
    }

    void CloseAsk() { _hud.Confirm.Close(); _hud.Dismantle.Close(); _askId = null; _askMany = null; }

    /// <summary>The card before building b is taken apart; it says why when it cannot be.</summary>
    void AskDismantle(BuildingSnap b)
    {
        var s = _live.Latest;
        if (Deck.DismantleNo(s, b) is { } no) { Said?.Invoke($"{b.Name}: {no}"); return; }
        if (_data.Buildings[b.Kind].Marked) { _live.Order(new DismantleOrder(b.Id, false)); Said?.Invoke($"{b.Name}: spot cleared"); return; }   // nothing to keep or strip: no card
        CloseAsk();
        _hud.Dismantle.Show(Deck.Dismantle(s, _data, b, _live.Forecast, null));
        AskWithout(new[] { b });
    }

    /// <summary>While the confirm is up: its words, again once the what-if is back.</summary>
    void ConfirmWords(ColonySnapshot s)
    {
        if (_askId == null || !_hud.Confirm.Open && !_hud.Dismantle.Open) return;
        if (_askMany != null)
        {
            // those that went in the meantime are out of it
            var all = Asked(s);
            if (_hud.Dismantle.Open) all = Deck.CanDismantle(s, all);
            if (all.Count == 0) CloseAsk();
            else if (_hud.Dismantle.Open) _hud.Dismantle.Show(Deck.DismantleAll(s, _data, all, _askLeft, _live.Forecast, _whatIf));
            else { var (_, words, loud) = Deck.PowerLoss(s, all, false, _live.Forecast, _whatIf); _hud.Confirm.Words(words, loud); }
            return;
        }
        var b = s.Buildings.FirstOrDefault(x => x.Id == _askId);
        if (b == null) { CloseAsk(); return; }
        if (_hud.Dismantle.Open)
        {
            if (Deck.DismantleNo(s, b) is { } no) { CloseAsk(); Said?.Invoke($"{b.Name}: {no}"); }   // it can no longer come down
            else _hud.Dismantle.Show(Deck.Dismantle(s, _data, b, _live.Forecast, _whatIf));
            return;
        }
        var (_, body, tone) = Deck.PowerLoss(s, b, false, _live.Forecast, _whatIf);
        _hud.Confirm.Words(body, tone);
    }

    /// <summary>A keycap, a lever or its hotkey.</summary>
    void Press(string id)
    {
        var s = _live.Latest;
        var b = _selected != null && !_selected.StartsWith("crew:", StringComparison.Ordinal) ? s.Buildings.FirstOrDefault(x => x.Id == _selected) : null;
        var sel = SelectionOf(s);
        switch (id)
        {
            case "up": foreach (var x in PickedBuildings(s)) if (CanBump(s, x).Up) _live.Order(new BumpOrder(x.Id, -1)); break;
            case "down": foreach (var x in PickedBuildings(s)) if (CanBump(s, x).Down) _live.Order(new BumpOrder(x.Id, +1)); break;
            case "first":
            {
                var sites = PickedBuildings(s).Where(x => x.Work is { Place: > 0 }).ToList();
                if (sites.Count == 0) break;
                bool on = !Deck.FirstKey(sites).On;
                for (int k = sites.Count - 1; k >= 0; k--) _live.Order(new BuildFirstOrder(sites[k].Id, on));   // the last given goes to the front: the picked one
                Said?.Invoke(Deck.FirstToast(sites, on));
                break;
            }
            case "alike": if (b != null) PickAlike(s, b, toggle: true); break;
            case "cleared": Said?.Invoke("Cleared. HALE-9 brings it up again if there is something new"); _hudDirty = true; break;   // a row of his, with the right button
            case "undo": if (_route != null) UndoRoute(); else _undoAsked = true; break;
            case "cancelsites": Cancelling(!_cancelling); break;
            case "clean": CleanKey(s); break;
            case "trouble": NextTrouble(); break;
            case "idle": IdleCrew(s); break;
            case "gohere": _goHere = !_goHere && SelectedCrew(s).Count > 0; break;
            case "copy": if (b != null) Copy(s, b); break;
            case "person:-1": NextPerson(s, -1); break;
            case "person:+1": NextPerson(s, +1); break;
            case "next:veh": if (sel.Vehicle is { } nv) GoTo("veh:" + After(s.Vehicles, v => v.Id == nv.Id).Id); break;
            case "next:site": if (sel.Site is { } ns) GoTo("site:" + After(s.Sites, x => x.Id == ns.Id).Id); break;
            case "look": if (_selected != null) LookAt(_selected); break;
            case "ice":
                _scout.SetIceView(!_scout.IceView);
                Said?.Invoke(_scout.IceView ? "Ice view: the ground your crew have surveyed, dry slate to icy cyan to white ice" : "Ice view off");
                break;
            case "search":
                if (CrewPage.Is(Tab) && (!Picked || TabOver)) { _hud.SetTab(CrewPage.People); _hud.Search(); break; }
                _moreOpen = false; StopPlacing(); _hud.SetTab("build"); OpenTabOver();
                _hud.Search();
                break;
            case "switch" when b != null && Alike != null: SwitchMany(s, PickedBuildings(s)); break;
            case "switch":
                if (b != null && (b.Switchable || Deck.RoomLever(b) != null))
                {
                    if (Deck.RoomLever(b) is { } rl) { Said?.Invoke(Deck.RoomToast(b)); if (rl.Can) _live.Order(new StoreRoomOrder(b.Id, b.Room!.Stage is RoomStage.InUse or RoomStage.Opening)); }
                    else if (!b.Off && IsPowerSource(b)) AskPowerLoss(b);
                    else _live.Order(new SwitchOrder(b.Id, b.Off));
                }
                break;
            case "more": if (!sel.None) _moreOpen = !_moreOpen; if (_moreOpen) _hud.TileOpen = null; break;
            case "card": _tabOverOn = false; _hudDirty = true; break;   // the gold hint under a tab: back to the picked thing's card
            case "home":
                if (sel.Colonist is { } c) Select(c.HomeId);
                else if (sel.Vehicle is { } hv) ComeHome(hv, s);
                break;
            case "route":
                if (sel.Vehicle is { } rv)
                {
                    if (_route == null) OpenRoute(rv, s);
                    else SendRoute(rv);
                }
                break;
            case "routeundo": UndoRoute(); break;
            case "routecancel": DropRoute(); break;
            case "survey": if (sel.Vehicle is { Radar: > 0 } sr && sr.Trip != VehicleTrip.Survey) SendSurvey(sr.Id, s); break;
            case "keepsurvey": if (sel.Vehicle is { Radar: > 0 } kr) KeepSurveying(kr, !kr.KeepSurvey, s); break;
            case "follow":
                if (sel.Vehicle is { } fv)
                {
                    string vid = fv.Id;
                    _rig.Follow = _rig.Follow == null ? () => _live.Now is var (fs, ft) && fs.Vehicles.FirstOrDefault(x => x.Id == vid) is { } fx ? VehicleLayer.WorldOf(fx, ft).Origin : null : null;
                }
                else if (sel.Colonist is { } fc)
                {
                    int fi = fc.Index;
                    _rig.Follow = _rig.Follow == null ? () => _live.Now is var (fs, ft) && fi < fs.Colonists.Count ? CrewLayer.Place(fs.Colonists[fi], ft, _buildings.IndoorFloorY).Origin : null : null;
                }
                break;
            case "stop":
            {
                var live = SelectedCrew(s).Where(i => s.Colonists[i].CanStop).ToList();
                double at = _live.TimeNowS;
                foreach (int ci in live) _live.Order(new StopOrder(ci, CrewLayer.WalkTime(s.Colonists[ci], at)));
                if (live.Count > 0) Said?.Invoke(Deck.Stopped(live.Select(i => s.Colonists[i]).ToList()));
                break;
            }
            case "rest":
                double rat = _live.TimeNowS;
                foreach (int ci in SelectedCrew(s)) _live.Order(new RestOrder(ci, CrewLayer.WalkTime(s.Colonists[ci], rat)));
                if (SelectedCrew(s).Count > 0) Said?.Invoke(SelectedCrew(s).Count == 1 ? $"{s.Colonists[SelectedCrew(s)[0]].Name}: going inside to rest (your order)" : $"{SelectedCrew(s).Count} colonists: going inside to rest (your order)");
                break;
            case "power": case "air": _overlay = _overlay == id ? null : id; _shown = null; break;
            case "roofs": _roofsAre = (RoofsAre)(((int)_roofsAre + 1) % 3); break;
            case "camera": _rig.NextPreset(); break;   // the old game's Tab: isometric, top-down
            case "fit": Frame("colony"); break;
            case "album": AlbumOpen(null); break;
            case "tech":
                if (_hud.Tech.Open) _hud.Tech.Close(); else { StopPlacing(); _hud.Tech.Show(null); }
                _hudDirty = true;
                break;
            case "build":
                _moreOpen = false;
                if (Tab == "build" && (!Picked || TabOver)) { StopPlacing(); _hud.SetTab("colony"); _tabOverOn = false; _hudDirty = true; }
                else { _hud.SetTab("build"); OpenTabOver(); }
                break;
            case "remove":
                if (b != null && Waits(b)) CancelSites(PickedBuildings(s).Where(Waits).ToList());
                else if (b is { Work.Down: true })
                {
                    var off = PickedBuildings(s).Where(x => x.Work is { Down: true }).ToList();
                    foreach (var x in off) _live.Order(new CancelOrder(x.Id));
                    Said?.Invoke(off.Count == 1 ? Deck.CancelToast(s, _data, off[0].Id) : $"Called off; {Deck.ManyNames(off)} stay");
                    _hudDirty = true;
                }
                else if (Alike != null) AskDismantle(s, PickedBuildings(s));
                else if (b is { Work: null }) AskDismantle(b);
                break;
            default:
                if (id.StartsWith("veh:", StringComparison.Ordinal) || id.StartsWith("crew:", StringComparison.Ordinal)) { _group = null; Select(id); }
                else if (id == "tab:needs") _hud.Hale.ToggleList();   // his list is on his card, not in the console
                else if (id.StartsWith("tab:", StringComparison.Ordinal))
                {
                    if (id is "tab:jobs" or "tab:crew") { var picked = SelectedCrew(s); _jobsLit = picked.Count > 0 ? picked.ToHashSet() : null; }
                    _moreOpen = false; if (id != "tab:build") StopPlacing(); _hud.SetTab(id[4..]); OpenTabOver();
                }
                else if (id.StartsWith("prio:", StringComparison.Ordinal))
                {
                    // prio:COLONIST:WORK:+1 / -1, a cell of the Jobs grid
                    var p = id.Split(':');
                    int ci = int.Parse(p[1], Inv), w = int.Parse(p[2], Inv), step = int.Parse(p[3], Inv);
                    if (ci < s.Colonists.Count)
                    {
                        int next = StepLevel(Level(s.Colonists[ci], w), step);
                        _live.Order(new PriorityOrder(ci, WorkKind.Names[w], next));
                        Said?.Invoke(Deck.PriorityToast(s.Colonists[ci], WorkKind.Names[w], next));
                        _hudDirty = true;
                    }
                }
                else if (id.StartsWith("prioall:", StringComparison.Ordinal))
                {
                    // a column's head: the whole column one step, from the level most of them have (only the lit ones if some are lit)
                    var p = id.Split(':');
                    int w = int.Parse(p[1], Inv), step = int.Parse(p[2], Inv);
                    var who = s.Colonists.Where(c => c.Alive && (_jobsLit == null || _jobsLit.Contains(c.Index))).ToList();
                    if (who.Count > 0)
                    {
                        int common = who.GroupBy(x => Level(x, w)).OrderByDescending(g => g.Count()).First().Key;
                        int next = StepLevel(common, step);
                        foreach (var x in who) _live.Order(new PriorityOrder(x.Index, WorkKind.Names[w], next));
                        Said?.Invoke($"{(who.Count == 1 ? who[0].Name : $"{who.Count} colonists")}: {WorkKind.Names[w]} {Deck.Level(next)}; they look again at their work now");
                        _hudDirty = true;
                    }
                }
                else if (id.StartsWith("staff:", StringComparison.Ordinal))
                {
                    // staff:+1:BUILDING, -1, auto: the worker number on a card or in the Workers list
                    var p = id.Split(':', 3);
                    if (s.Buildings.FirstOrDefault(x => x.Id == p[2]) is { } place)
                    {
                        int count = Deck.StaffStep(place, p[1]);
                        _live.Order(new StaffOrder(StaffAt(place), count));
                        Said?.Invoke(Deck.StaffToast(s, place, count));
                        _hudDirty = true;
                    }
                }
                else if (id.StartsWith("keep:", StringComparison.Ordinal))
                {
                    // keep:+:ITEM, -, auto: how much of it the colony keeps in stock, from any card that makes it
                    var p = id.Split(':', 3);
                    if (Deck.StockStep(s, p[1], p[2]) is { } kg) { _live.Order(new KeepOrder(p[2], kg)); Said?.Invoke(Deck.StockToast(s, p[2], kg)); _hudDirty = true; }
                }
                else if (id.StartsWith("first:", StringComparison.Ordinal))
                {
                    if (Deck.FirstStep(s, id[6..]) is { } on) { _live.Order(new MakeFirstOrder(id[6..], on)); Said?.Invoke(Deck.FirstToast(s, id[6..], on)); _hudDirty = true; }
                }
                else if (id.StartsWith("seat:", StringComparison.Ordinal)) { _hud.TileOpen = null; _hud.SeatFor = _hud.SeatFor == id[5..] ? null : id[5..]; _hudDirty = true; }
                else if (id.StartsWith("goto:", StringComparison.Ordinal)) GoTo(id[5..]);
                else if (id.StartsWith("seatany:", StringComparison.Ordinal))
                {
                    _hud.SeatFor = null;
                    Press("staff:open:" + id[8..]);
                }
                else if (id.StartsWith("seatgive:", StringComparison.Ordinal))
                {
                    var p = id.Split(':', 3);
                    if (s.Buildings.FirstOrDefault(x => x.Id == p[2]) is { } place && int.Parse(p[1], Inv) is var who && who < s.Colonists.Count) GiveSeat(s.Colonists[who], place);
                    _hud.SeatFor = null; _hudDirty = true;
                }
                else if (id.StartsWith("unseat:", StringComparison.Ordinal))
                {
                    var p = id.Split(':', 3);
                    int who = int.Parse(p[1], Inv);
                    _live.Order(new SeatOrder(who, ""));
                    // one step back: the place stays open, to anyone; another right click closes it
                    Said?.Invoke($"{s.Colonists[who].Name}: a free hand again" + (s.Buildings.FirstOrDefault(x => x.Id == p[2]) is { } place ? $". The place at {place.Name} is anyone's" : ""));
                    _hudDirty = true;
                }
                else if (id.StartsWith("night:", StringComparison.Ordinal))
                {
                    if (s.Buildings.FirstOrDefault(x => x.Id == id[6..]) is { } plant) { _live.Order(new NightOrder(plant.Id, plant.NightStaff == 0)); Said?.Invoke(Deck.NightToast(s, plant, plant.NightStaff == 0)); _hudDirty = true; }
                }
                else if (id.StartsWith("std:", StringComparison.Ordinal))
                {
                    var p = id.Split(':');
                    int level = Math.Clamp((p[1] == "water" ? s.WaterStandard : s.FoodStandard) + int.Parse(p[2], Inv), 0, 2);
                    _live.Order(new StandardOrder(p[1], level)); Said?.Invoke(Deck.StandardToast(p[1], level)); _hudDirty = true;
                }
                else if (id.StartsWith("pick:", StringComparison.Ordinal)) { Select(id[5..]); }
                else if (id.StartsWith("person:", StringComparison.Ordinal))
                {
                    // the Crew tab: a click on a face is a click on a face anywhere, their card and the camera with them (ALL CREW on the card leads back)
                    GoTo("crew:" + id[7..]);
                }
                else if (id.StartsWith("manifest:+depot:", StringComparison.Ordinal) || id.StartsWith("depot:", StringComparison.Ordinal))
                {
                    // a depot chip, or a hint's button: one drop capsule, paid now; the words come back with the snapshot
                    string item = id[(id.IndexOf("depot:", StringComparison.Ordinal) + 6)..];
                    var e0 = s.Earth;
                    var line = e0?.Depot.FirstOrDefault(d => d.Item == item);
                    if (e0 != null && line != null)
                    {
                        string? no = Deck.DepotRefusal(s, _data, line);
                        if (no != null) Said?.Invoke(no);
                        else { _live.Order(new DepotOrder(item)); Said?.Invoke(Deck.DepotBought(s, e0, line)); }
                    }
                }
                else if (id.StartsWith("back:", StringComparison.Ordinal) || id.StartsWith("manifest:-depot:", StringComparison.Ordinal))
                {
                    // an order to the depot taken back while its capsule is still up there
                    string item = id.StartsWith("back:", StringComparison.Ordinal) ? id[5..] : id["manifest:-depot:".Length..];
                    var (words, late) = Deck.TakenBack(s, _data, item);
                    if (!late) _live.Order(new DepotBackOrder(item));
                    Said?.Invoke(words); _hudDirty = true;
                }
                else if (id.StartsWith("manifest:", StringComparison.Ordinal))
                {
                    // the Earth tab's catalogue: a click adds a line, a right click (or shift) takes one off
                    int delta = id[9] == '-' || Input.IsKeyPressed(Key.Shift) ? -1 : 1;
                    if (Deck.CutOff(s) is { } deaf) Said?.Invoke(deaf);
                    else _live.Order(new ManifestOrder(id[10..], delta));
                }
                else if (id.StartsWith("album:", StringComparison.Ordinal)) AlbumOpen(id[6..]);
                else if (id.StartsWith("tech:", StringComparison.Ordinal)) { _hud.Tech.Show(id[5..]); _hudDirty = true; }
                else if (id.StartsWith("switch:", StringComparison.Ordinal)) { if (s.Buildings.FirstOrDefault(x => x.Id == id[7..]) is { Switchable: true } sb) _live.Order(new SwitchOrder(sb.Id, sb.Off)); _hudDirty = true; }   // HALE-9's row: a home nobody needs shut down, or back on
                else if (id.StartsWith("room:", StringComparison.Ordinal))
                {
                    if (s.Buildings.FirstOrDefault(x => x.Id == id[5..]) is { } rb && Deck.RoomLever(rb) is { } rl)
                    {
                        Said?.Invoke(Deck.RoomToast(rb));
                        if (rl.Can) _live.Order(new StoreRoomOrder(rb.Id, rb.Room!.Stage is RoomStage.InUse or RoomStage.Opening));
                        _hudDirty = true;
                    }
                }
                else if (id.StartsWith("level:", StringComparison.Ordinal))
                {
                    // the lever on a building's card: each picked one goes as near to that notch as it may
                    foreach (var x in PickedBuildings(s)) if (Deck.LeverStep(s, x, _data, id[6..]) is not 0 and var by) _live.Order(new BumpOrder(x.Id, by));
                    _hudDirty = true;
                }
                else if (id.StartsWith("bump:", StringComparison.Ordinal)) { _live.Order(new BumpOrder(id[5..], +1)); _hudDirty = true; }
                else if (id.StartsWith("dismantle:", StringComparison.Ordinal))
                {
                    // HALE-9's row: the building is picked and its card comes up; nothing happens before a yes
                    if (s.Buildings.FirstOrDefault(x => x.Id == id[10..]) is { } old) { _group = null; Select(old.Id); AskDismantle(old); }
                }
                else if (id is "keepall:" or "stripall:") DismantleMany(s, id[0] == 's');
                else if (id.StartsWith("keep:", StringComparison.Ordinal) || id.StartsWith("strip:", StringComparison.Ordinal))
                {
                    bool strip = id[0] == 's';
                    if (s.Buildings.FirstOrDefault(x => x.Id == id[(strip ? 6 : 5)..]) is { } old)
                    {
                        if (Deck.DismantleNo(s, old) is null) _live.Order(new DismantleOrder(old.Id, strip));
                        Said?.Invoke(Deck.DismantleNo(s, old) is { } no ? $"{old.Name}: {no}" : Deck.DismantleToast(old, strip));
                    }
                    CloseAsk();
                    _hudDirty = true;
                }
                else if (id.StartsWith("tile:", StringComparison.Ordinal))
                {
                    // an upgrade's tile on the building's card: its plate opens over it, a second press shuts it
                    _hud.TileOpen = _hud.TileOpen == id[5..] ? null : id[5..];
                    if (_hud.TileOpen != null) { _moreOpen = false; _hud.SeatFor = null; }
                    _hudDirty = true;
                }
                else if (id.StartsWith("upgrade:", StringComparison.Ordinal))
                {
                    if (s.Buildings.FirstOrDefault(x => x.Id == id[8..]) is { } old && Deck.Upgrade(s, _data, old) is { } up)
                    {
                        if (up.No == null) { _live.Order(new PlaceOrder(up.To.Id, old.X, old.Y, old.RotDeg)); Did(true, up.To.Name, new[] { new Spot(up.To.Id, old.X, old.Y, old.RotDeg) }); }
                        Said?.Invoke(up.No ?? $"{up.To.Name} laid out over the {old.Name}: " + (Deck.GasWords(s, _data, up.To) is { Length: > 0 } gas ? gas : up.Cost));
                    }
                }
                else if ((id.StartsWith("fit:", StringComparison.Ordinal) || id.StartsWith("unfit:", StringComparison.Ordinal)) && id.Split(':') is { Length: 3 } fit)
                {
                    // an upgrade's button: on the card, or HALE-9's
                    if (_hud.Dismantle.Open) CloseAsk();   // it was the card with the robots
                    if (s.Buildings.FirstOrDefault(x => x.Id == fit[1]) is { } onto && Deck.UpgradeRows(s, _data, onto).FirstOrDefault(r => r.Def.Id == fit[2]) is { } row)
                    {
                        if (row.No == null) _live.Order(new FitOrder(fit[1], fit[2], fit[0] == "fit"));
                        Said?.Invoke(row.No ?? (fit[0] == "fit" ? $"{row.Def.Label} for the {onto.Name}: the crew carry over {row.Takes}" : $"{row.Def.Label} comes out of the {onto.Name}; its parts go back to the stores"));
                    }
                    _hudDirty = true;
                }
                else if (id.StartsWith("brush:", StringComparison.Ordinal) && id.Split(':') is { Length: 3 } br) { _live.Order(new CrewOrder(int.Parse(br[1], Inv), br[2])); Said?.Invoke("On the way to the reactor, with a brush"); _hudDirty = true; }
                else if (id.StartsWith("dayoff:", StringComparison.Ordinal))
                {
                    int who = int.Parse(id[7..], System.Globalization.CultureInfo.InvariantCulture);
                    var them = (who >= 0 ? new List<int> { who } : SelectedCrew(s).Where(i => double.IsNaN(s.Colonists[i].OffTillS)).ToList());
                    foreach (int i in them) _live.Order(new DayOffOrder(i, double.IsNaN(s.Colonists[i].OffTillS)));
                    if (them.Count > 0) Said?.Invoke(them.Count == 1 ? Deck.DayOffToast(s.Colonists[them[0]]) : $"{them.Count} people have the day off. No alarms before breakfast");
                    _hudDirty = true;
                }
                else if (id.StartsWith("power:", StringComparison.Ordinal))   // the power switch of the whole base
                {
                    if (id[6..] != s.PowerMode) { _live.Order(new PowerModeOrder(id[6..])); Said?.Invoke(Deck.SwitchToast(id[6..])); }
                    _hudDirty = true;
                }
                else if (id.StartsWith("lift:", StringComparison.Ordinal) && s.Buildings.FirstOrDefault(x => x.Id == id[5..]) is { } lifted)
                {
                    _live.Order(new BumpOrder(lifted.Id, -1)); Said?.Invoke($"{lifted.Name}: one priority up"); _hudDirty = true;
                }
                else if (id.StartsWith("hands:", StringComparison.Ordinal))   // idle hands: a card of orders that are all somewhere else too
                {
                    CloseAsk();
                    if (id.Length == 6) _hud.Dismantle.Show(Deck.HandsOffer(s, _data));
                    else if (id == "hands:storm") _hud.Dismantle.Show(Deck.StormReadyOffer(s, _live.Forecast, _data));
                    else if (id == "hands:off") { var them = Deck.IdleHands(s); foreach (var idler in them) _live.Order(new DayOffOrder(idler.Index, true)); Said?.Invoke($"{them.Count} people have the day off. No alarms before breakfast"); }
                    else Press(id[6..]);
                    _hudDirty = true;
                }
                else if (id == "robots:")
                {
                    // HALE-9's step: which machine gets the kit from Earth
                    CloseAsk();
                    if (Deck.RobotOffer(s, _data) is { } robots) _hud.Dismantle.Show(robots); else Said?.Invoke("No kit to give, or no machine that could take it now");
                }
                else if (id.StartsWith("refit:", StringComparison.Ordinal) && id.Split(':') is { Length: 4 } move)
                {
                    // a kit from one machine to another: out there, on here (the new site waits till it is carried over)
                    if (s.Buildings.FirstOrDefault(x => x.Id == move[1]) is { } to && s.Buildings.FirstOrDefault(x => x.Id == move[3]) is { } off && Deck.UpgradeRows(s, _data, to).FirstOrDefault(r => r.Press == id) is { } row)
                    {
                        if (row.No == null) { _live.Order(new FitOrder(move[3], move[2], false)); _live.Order(new FitOrder(move[1], move[2], true)); }
                        Said?.Invoke(row.No ?? Deck.RefitToast(row.Def, to, off));
                    }
                    _hudDirty = true;
                }
                else if (id.StartsWith("cancel:", StringComparison.Ordinal)) { _live.Order(new CancelOrder(id[7..])); Said?.Invoke(Deck.CancelToast(s, _data, id[7..])); _hudDirty = true; }
                else if (id.StartsWith("site:", StringComparison.Ordinal))
                {
                    // HALE-9's offer or the site's own card: the ordinary "drive there", to the site
                    if (s.Sites.FirstOrDefault(x => x.Id == id[5..]) is { } known)
                    {
                        bool dawn = Deck.SiteVehicle(s, _data, known) == null;   // too late for it today: it is sent all the same, and leaves at first light
                        if (Deck.SiteVehicle(s, _data, known, morning: dawn) is { } go)
                        {
                            _live.Order(new VehicleGoOrder(go.Vehicle.Id, known.X, known.Y));
                            if (dawn) _live.Order(new VehicleMorningOrder(go.Vehicle.Id));
                            Said?.Invoke($"{go.Vehicle.Name}: {(dawn ? "to" : "off to")} the {known.Label.ToLowerInvariant()}{(dawn ? " at first light" : " · a driver walks out first")}");
                        }
                        else Said?.Invoke(Deck.SiteRefusal(s, _data, known) ?? known.Label);
                        Select("site:" + known.Id);
                    }
                }
                else if (id.StartsWith("crewto:", StringComparison.Ordinal))
                {
                    // HALE-9's "send hands": the free ones get the ordinary "do this now" at that site
                    if (s.Buildings.FirstOrDefault(x => x.Id == id[7..]) is { } up)
                    {
                        var hands = Deck.Hands(s, up);
                        foreach (var who in hands) _live.Order(new CrewOrder(who.Index, up.Id));
                        Said?.Invoke(Deck.HandsToast(up, hands));
                        Select(up.Id);
                    }
                    _hudDirty = true;
                }
                else if (id == "clean:") { CleanPanels(s); _hudDirty = true; }
                else if (id.StartsWith("check:", StringComparison.Ordinal))
                {
                    // the life support check-ups: one person to each stop, the ordinary "go there"
                    var trip = Deck.CheckTrip(s, _data, id);
                    foreach (var (who, at) in trip) _live.Order(new CrewOrder(who.Index, at.Id));
                    Said?.Invoke(Deck.CheckToast(trip));
                    _hudDirty = true;
                }
                else if (id.StartsWith("core:", StringComparison.Ordinal))
                {
                    // people go and drill holes: now, or at first light (Sim/IceHunt.cs)
                    int dep = int.Parse(id[5..], Inv);
                    bool off = HuntAt(s, dep) is { Keep: false } h && h.Deposit == dep;
                    _live.Order(new IceHuntOrder(dep, false, !off) { Sand = SandAt(s, dep) });
                    Said?.Invoke(Deck.HuntToast(s, _data, !off, false, dep));
                    if (!IcePicked) { Select("ice:" + dep.ToString(Inv)); LookAt("ice:" + dep.ToString(Inv)); }
                    _hudDirty = true;
                }
                else if (id.StartsWith("calloff:", StringComparison.Ordinal))
                {
                    int dep = int.Parse(id[8..], Inv);
                    if (HuntAt(s, dep) is { } on && on.Deposit == dep) { _live.Order(new IceHuntOrder(dep, on.Keep, false) { Sand = SandAt(s, dep) }); Said?.Invoke(Deck.HuntToast(s, _data, false, on.Keep, dep)); }
                    _hudDirty = true;
                }
                else if (id.StartsWith("auto:core:", StringComparison.Ordinal))
                {
                    bool off = HuntAt(s, int.Parse(id[10..], Inv)) is { Keep: true } kept && kept.Deposit == int.Parse(id[10..], Inv);
                    _live.Order(new IceHuntOrder(int.Parse(id[10..], Inv), true, !off) { Sand = SandAt(s, int.Parse(id[10..], Inv)) });
                    Said?.Invoke(Deck.HuntToast(s, _data, !off, true, int.Parse(id[10..], Inv)));
                    _hudDirty = true;
                }
                else if (id.StartsWith("auto:survey:", StringComparison.Ordinal))
                {
                    if (s.Vehicles.FirstOrDefault(x => x.Id == id[12..]) is { Radar: > 0 } going) KeepSurveying(going, !going.KeepSurvey, s);
                    _hudDirty = true;
                }
                else if (id == "callin:") { foreach (var late in Deck.OutOnOrders(s)) _live.Order(new StopOrder(late.Index)); _hudDirty = true; }
                else if (id.StartsWith("lab:", StringComparison.Ordinal))
                {
                    var job = LabOrder.Read(id[4..]);
                    _live.Order(job);
                    if (Deck.LabToast(s, _data, id[4..]) is { Length: > 0 } said) Said?.Invoke(said);
                    if (job.Who >= 0) Select("crew:" + job.Who.ToString(Inv));   // somebody walks out for it: their card, and the ring under them
                    _hudDirty = true;
                }
                else if (id.StartsWith("survey:", StringComparison.Ordinal))
                {
                    // HALE-9's samples button: the card's Survey button, with the vehicle picked so its way shows
                    // "survey:ID@N", an ice spot's own key: round that one, and its card stays open
                    var to = id[7..].Split('@');
                    string vid = to[0];
                    if (s.Vehicles.Any(x => x.Id == vid)) { if (to.Length == 1) Select("veh:" + vid); SendSurvey(vid, s, to.Length > 1 ? int.Parse(to[1], Inv) : -1); }
                }
                else if (id.StartsWith("place:", StringComparison.Ordinal) && id.Split(':') is { Length: 4 } at)
                {
                    Press("place:" + at[1]); if (_placing != at[1]) Press("place:" + at[1]);   // the press is a switch: in the hand either way
                    LookDown(double.Parse(at[2], Inv), double.Parse(at[3], Inv));
                }
                else if (id.StartsWith("place:", StringComparison.Ordinal) && Deck.Lock(s, id[6..]) is { } lk && s.Tech is { } tm)
                {
                    // the tech map holds the kind back: say why and open the map on its node
                    Said?.Invoke(Deck.LockWords(tm, lk, _data));
                    if (!lk.ByTier) _hud.Tech.Show(lk.Node);   // a tier opens by itself: nothing to do there
                    _hudDirty = true;
                }
                else if (id.StartsWith("move:", StringComparison.Ordinal) && id.Split(':') is { } mv && s.Buildings.FirstOrDefault(x => x.Id == mv[1]) is { } mover)
                {
                    CloseAsk();
                    if (Deck.DismantleNo(s, mover) is { } stays) Said?.Invoke($"{mover.Name}: {stays}");
                    else { StopPlacing(); _cancelling = _goHere = false; _placing = mv.Length > 2 ? mv[2] : Deck.MovesAs(_data, mover.Kind); _moving = mover.Id; _placeRot = _ghostRot = 0; _turnedByHand = false; _bend = 0; ShowWhereItGoes(s); if (mv.Length > 4) LookDown(double.Parse(mv[3], Inv), double.Parse(mv[4], Inv)); Said?.Invoke($"Where to? Click the new spot, and they pack the {Deck.Short(mover)} up"); }
                }
                else if (id.StartsWith("resite:", StringComparison.Ordinal) && id.Split(':') is { } rs && s.Buildings.FirstOrDefault(x => x.Id == rs[1]) is { Work: { MoveFrom: not null, CanResite: true } } gone)
                {
                    StopPlacing(); _cancelling = _goHere = false;
                    _placing = rs.Length > 2 ? rs[2] : Deck.MovesAs(_data, gone.Kind); _moving = gone.Id; _placeRot = _ghostRot = 0; _turnedByHand = false; _bend = 0;
                    if (rs.Length > 4) LookDown(double.Parse(rs[3], Inv), double.Parse(rs[4], Inv));
                    Said?.Invoke("Where to instead? Click the new spot");
                }
                else if (id.StartsWith("place:", StringComparison.Ordinal)) { _moving = null; _cancelling = _goHere = false; _row = null; _placing = _placing == id[6..] ? null : id[6..]; _placeRot = _ghostRot = 0; _turnedByHand = false; _bend = 0; _ghostPinned = null; if (_placing == null) _ghost.Visible = false; ShowWhereItGoes(s); }
                break;
        }
        _hudDirty = true;
    }

    bool IcePicked => _selected != null && _selected.StartsWith(ScoutLayer.Ice, StringComparison.Ordinal);

    /// <summary>A building that stands on a deposit out on the map (an ice well): the camera goes to the biggest one found, unless it is in view already.</summary>
    void ShowWhereItGoes(ColonySnapshot s)
    {
        if (_placing == null || !_data.Buildings.TryGetValue(_placing, out var def) ) return;
        var picked = IcePicked && s.Scout is { } fog ? _scout.Spot(_selected!, fog) : null;   // from its card: there, not the first or the biggest one
        if (def.SitsOn is { } on && s.Ground.Where(g => g.Kind == on).OrderBy(g => picked == null ? 0 : (g.X - picked.X) * (g.X - picked.X) + (g.Y - picked.Y) * (g.Y - picked.Y)).Select(g => (MarsColony.Data.GroundPatch?)g).FirstOrDefault() is { } patch)
        {
            var there = new Vector3((float)patch.X, 0, (float)-patch.Y);
            if (_rig.Focus.DistanceTo(there) >= patch.W / 2 + 40) { _rig.Focus = there; _rig.ZoomTo(Mathf.Max(90f, (float)patch.W)); }
            return;
        }
        if (def.DigsFamily is not { } family) return;
        if (s.Scout?.Found.Where(f => f.Family == family).OrderByDescending(f => f.Index == picked?.Find?.Index).ThenByDescending(f => f.WaterKg).FirstOrDefault() is not { } spot) return;
        var at = new Vector3((float)spot.X, 0, (float)-spot.Y);
        if (_rig.Focus.DistanceTo(at) < spot.RadiusM + 40) return;
        _rig.Focus = at; _rig.ZoomTo(Mathf.Max(90f, (float)spot.RadiusM));
    }

    /// <summary>The camera over a spot, near enough to place something there.</summary>
    void LookDown(double x, double y) { _rig.Focus = new Vector3((float)x, 0, (float)-y); _rig.ZoomTo(90f); }

    string Tab => _hud.Tab;

    static bool SandAt(ColonySnapshot s, int deposit) => s.Scout?.Found.Any(f => f.Index == deposit && f.Sand) == true;
    static (int Deposit, bool Keep)? HuntAt(ColonySnapshot s, int deposit) => SandAt(s, deposit) ? s.SandHunt : s.IceHunt;

    string? _moving;   // the machine that is packed up when the one in the hand is set down

    void StopPlacing()
    {
        _placing = null; _moving = null; _street = null; _streetPlan = null; _row = null;
        _ghostPinned = null;
        _ghost.Visible = false;
        _hudDirty = true;
    }

    /// <summary>The ghost at the mouse (or its pinned spot): snapped to a half-metre grid, or onto a port if one is near; checked by the same rule the sim runs.</summary>
    void PlaceGhost(ColonySnapshot s)
    {
        _world.Terrain.SetPlan(_placing != null);
        _world.FieldEdges = _placing != null;
        _scout.Digging(_placing != null && _data.Buildings.TryGetValue(_placing, out var held) && held.RichOn != null);
        if (_placing == null || !_data.Buildings.TryGetValue(_placing, out var def)) { _ghost.Visible = false; return; }
        (double X, double Y)? at = _ghostPinned;
        if (at == null)
        {
            var mouse = _mouse;
            if (mouse.Y > _hud.DeckTopY || mouse.Y < _hud.StripBottomY) { _ghost.Visible = false; return; }
            if (OnLand.Hit(_rig.Camera, mouse) is not { } g) { _ghost.Visible = false; return; }
            at = (Math.Round(g.X * 2) / 2, Math.Round(-g.Z * 2) / 2);
        }
        var (x, y) = at.Value;
        if (_street != null) { StreetTo(s, def, x, y); return; }
        if (_row != null) { RowTo(s, def, x, y); return; }
        double rot = _placeRot;
        if (def.Upgrades != null && ColonyHost.SnapToUpgrade(_data, s, def.Id, x, y, 12) is { } over) (x, y, rot) = over;   // an upgrade goes onto the building it improves
        // a room can only stand on a free hatch: near one it jumps there and turns to fit, away from all it is carried
        bool room = def.Pressurised && def.Docks.Count > 0 && def.Upgrades == null, carried = false;
        (double X, double Y, PlaceCheck Why)? shut = null;   // a hatch that cannot take it, under the pointer
        if (room)
        {
            var key = (def.Id, s.LayoutVersion);
            if (_hatchKey != key) { _hatchKey = key; FindHatches(s, def.Id); }
            shut = NearestShut(_ghostPinned == null ? _mouse : null, x, y);
            if (shut == null && NearestHatch(x, y, rot, def, _ghostPinned == null ? _mouse : null) is { } h) { (x, y, rot, _hatch) = (h.X, h.Y, h.Rot, (h.PortX, h.PortY)); def = _data.Buildings[h.Kind]; }
            else { _hatch = null; carried = _hatches.Count > 0 || shut != null; }
            _ghost.Hatches(_hatchSpots, _hatch, x, y, _rig.ViewDistance);
            _ghost.ShutHatches(_shutSpots, shut is { } on ? (on.X, on.Y) : null, _rig.ViewDistance);
        }
        else if (_hatchKey != default) { _hatchKey = default; _hatch = null; _hatches.Clear(); _hatchSpots.Clear(); _shutHatches.Clear(); _shutSpots.Clear(); _ghost.Hatches(_hatchSpots, null, 0, 0, 0); _ghost.ShutHatches(_shutSpots, null, 0); }
        // near another building it falls in line with that one, unless the player has turned it by hand or holds Ctrl
        bool loose = _ghostPinned != null || Input.IsKeyPressed(Key.Ctrl);
        var beside = loose || _turnedByHand || room || def.Upgrades != null || def.Digs != null ? null : ColonyHost.LineUp(_data, s, def.Id, x, y, rot, _host.World.Turns);
        if (beside is { } wall) rot = wall.Rot;
        // a panel falls into a row beside it; where it may not stand (too near a room) it goes to the end of a row farther off
        if (!loose && def.Clearance.Row != null
            && (ColonyHost.SnapToRow(_data, s, def.Id, x, y, rot, 2.0) ?? (ColonyHost.CheckPlace(_data, s, def.Id, x, y, rot, _host.World).Ok ? null : ColonyHost.SnapToRow(_data, s, def.Id, x, y, rot, RowReachM))) is { } line) (x, y) = line;
        else if (beside is { } by) (x, y) = (by.X, by.Y);
        if (Placement.ToolFor(_data, def.Id, x, y, rot, s.Ground) is var tool && tool != def.Id) def = _data.Buildings[tool];   // on ice a digger is a drill
        _ghostRot = rot; _ghostKind = def.Id;
        _placeAt = (x, y);
        _placeCheck = ColonyHost.CheckPlace(_data, s, def.Id, x, y, rot, _host.World, _moving != null && s.Buildings.Any(b => b.Id == _moving && Waits(b)) ? _moving : null);
        var (dirt, poor) = Why.Dirt(def, x, y, rot, s, _data);
        string words = shut is { } grey ? Why.ShutHatch(grey.Why, _data) : carried ? "bring it to a green square and it snaps on"
            : room && _hatches.Count == 0 ? "no free hatch with room beside it: it has to join the base"
            : Why.Placement(_placeCheck, _data, Deck.HolesNow(s));
        if (_placeCheck.Ok)
        {
            var spot = (def.Id, x, y, rot, s.LayoutVersion);
            if (_viewSpot != spot) { _viewSpot = spot; _viewWords = ColonyHost.ViewTaken(_data, s, def.Id, x, y, rot) is { } v ? string.Format(Inv, "\nblocks some of the {0}'s view ({1:0}% to {2:0}%): people like their windows", v.Home, v.Now * 100, v.Then * 100) : "";
                if (room && Why.BoxedIn(ColonyHost.BoxedIn(_data, s, def.Id, x, y, rot), def.Id, _data) is { Length: > 0 } boxes) _viewWords += "\nCareful: it " + boxes; }
            words += _viewWords;
            var night = (def.Id, s.LayoutVersion, _live.Forecast);
            if (_nightOf != night) { _nightOf = night; _nightWords = Deck.NightWords(s, _live.Forecast, _data, def.Id) is { Length: > 0 } n ? "\n" + n : ""; }
            words += _nightWords;
            var gas = (def.Id, (int)Deck.GasToSpare(s, _data), s.LayoutVersion);
            if (_gasOf != gas) { _gasOf = gas; _gasWords = Deck.GasWords(s, _data, def) is { Length: > 0 } g ? "\n" + g : ""; }
            words += _gasWords;
        }
        // how many are left, by the pointer; with none of its kits a click places nothing, only a drag does, on purpose
        var kits = KitsNow(s, def);
        (_kitWords, _kitsNone) = _moving != null ? ("moving it", false) : kits is { } k ? (k.Words, k.Left == 0) : ("", false);
        if (shut != null) (_kitWords, _kitsNone) = (words, true);   // by the pointer: it is on that hatch
        bool none = !carried && _moving == null && kits is { Limit: true, Left: 0 } && _placeCheck.Ok;
        _noKit = none;
        if (none) words = $"no {kits!.Value.Word} left: drag to plan {(def.Pressurised ? "one" : "a row")} without";
        if (!carried && Why.FarPlace(def, x, y, _placeCheck, s, _data) is { Length: > 0 } far) words += ". " + far;
        if (dirt.Length > 0 && _placeCheck.Ok && !none) words = dirt + ". " + words;
        _placeWords = words;   // over the ghost at once, on the console with its next refresh: they change with every step of the mouse
        var blocker = !carried && _placeCheck.BlockerId != null ? s.Buildings.FirstOrDefault(b => b.Id == _placeCheck.BlockerId) : null;
        _ghost.Show(def, _data, x, y, rot, _placeCheck, carried || none, words, blocker, _buildings.HeightOfKind(def.Id), poor && !none);
        _ghost.InTheWay(_data, def, x, y, rot, carried ? PlaceCheck.Fine : _placeCheck, s);
        _ghost.KeptGround(_data, def, x, y, rot, s);
        _ghost.Perimeters(_data, def, x, y, rot, s);
    }

    /// <summary>The street the drag so far would lay, planned again when the drag moved on.</summary>
    void StreetTo(ColonySnapshot s, BuildingDef def, double x, double y)
    {
        var path = _street!;
        if (path.Count == 0 || Math.Abs(path[^1].X - x) + Math.Abs(path[^1].Y - y) >= 1 || _streetPlan == null)
        {
            path.Add((x, y));
            _streetPlan = Street.Plan(_data, s, _host.World, def.Id, path);
        }
        var plan = _streetPlan;
        int n = plan.Pieces.Count;
        string words = n == 0 ? plan.Stop : string.Format(Inv, "{0} {1}, {2:0} m", n, n == 1 ? "tube" : "tubes", plan.Metres)
            + RowKits(s, def, n) + (plan.Stop.Length > 0 ? ", " + plan.Stop : "");
        _placeWords = words;   // over the ghost at once, on the console with its next refresh: they change with every step of the mouse
        var end = n > 0 ? (plan.Pieces[^1].X, plan.Pieces[^1].Y) : (x, y);
        _ghost.ShowStreet(def, _data, plan.Pieces, n > 0, words, end.Item1, end.Item2, _buildings.HeightOfKind(def.Id));
    }

    void LayStreet()
    {
        var plan = _streetPlan;
        _street = null; _streetPlan = null;
        if (_placing == null || plan == null) return;
        if (plan.Pieces.Count == 0) { Said?.Invoke($"No street here: {plan.Stop}"); return; }
        Lay(plan.Pieces);
        if (!Input.IsKeyPressed(Key.Shift)) StopPlacing();
    }

    (string, double, double, double, int) _viewSpot;
    string _viewWords = "";
    const double RowReachM = 25, HatchReachM = 12;
    const float ShutReachPx = 45, HatchReachPx = 110;   // at the 1080 lines the console is drawn for
    (string, int) _hatchKey;
    readonly record struct Fitting(string Kind, double X, double Y, double Rot, double PortX, double PortY, int Bend);
    readonly List<Fitting> _hatches = new();                   // every way the room being placed fits, every turn, a passage's bends too
    readonly List<(double X, double Y)> _hatchSpots = new();   // the hatches themselves, each once
    readonly Dictionary<(double X, double Y), PlaceCheck> _shutHatches = new();   // the free ones it does not fit on, and what is in the way
    readonly List<(double X, double Y)> _shutSpots = new();
    (double X, double Y)? _hatch;                              // the one the room is on now

    /// <summary>Every free hatch the kind fits on and how it stands there; counted again only when the layout or the kind changes.</summary>
    void FindHatches(ColonySnapshot s, string kind)
    {
        _hatches.Clear(); _hatchSpots.Clear(); _shutHatches.Clear(); _shutSpots.Clear(); _boxes.Clear();
        var seen = new HashSet<(double, double)>();
        Find(kind);
        if (_data.Buildings[kind].Bend is { } bent) Find(bent);
        foreach (var port in seen) _shutHatches.Remove(port);
        _shutSpots.AddRange(_shutHatches.Keys);

        void Find(string k)
        {
            var d = _data.Buildings[k];
            foreach (double rot in ColonyHost.HatchTurns(_data, s, k))
                foreach (var f in ColonyHost.DockChecks(_data, s, k, rot))
                {
                    var port = (Math.Round(f.PortX, 2), Math.Round(f.PortY, 2));
                    var check = f.Check.Ok ? ColonyHost.CheckPlace(_data, s, k, f.X, f.Y, rot, _host.World) : f.Check;   // or too steep at the base's level
                    if (!check.Ok) { if (!_shutHatches.TryGetValue(port, out var was) || Hard(check) < Hard(was)) _shutHatches[port] = check; continue; }
                    _hatches.Add(new(k, f.X, f.Y, rot, port.Item1, port.Item2, d.BendOf == null ? 0 : Way(d, f.X, f.Y, rot, f.PortX, f.PortY)));
                    if (seen.Add(port)) _hatchSpots.Add(port);
                }
        }

        // the reason said is the way round that came nearest to fitting
        static double Hard(PlaceCheck c) => c.Problem == PlaceProblem.Overlap ? 1000 : c.NeedM - c.GapM;

        // which way a bent piece turns whoever walks in at that port: its far hatch looks to the left or the right of the way in
        static int Way(BuildingDef d, double x, double y, double rot, double portX, double portY)
        {
            var ends = Placement.Docks(d, x, y, rot).OrderBy(q => Dist(q.X - portX, q.Y - portY)).ToList();
            return ends[0].Nx * ends[^1].Ny - ends[0].Ny * ends[^1].Nx < 0 ? -1 : 1;
        }
    }

    /// <summary>The way the room goes onto the hatch the player points at: the nearest on screen, by the hatch or by where the room would stand,
    /// so it works on a roof and from far off; turned as the player has it if it fits so, else the next turn that does. Null: none is near.</summary>
    Fitting? NearestHatch(double x, double y, double rot, BuildingDef def, Vector2? mouse)
    {
        var cam = _rig.Camera;
        Vector2 On(double px, double py, float up) => cam.UnprojectPosition(new Vector3((float)px, OnLand.At(px, py) + up, (float)-py));
        var at = mouse ?? On(x, y, 0);
        float reach = HatchReachPx * GetViewport().GetVisibleRect().Size.Y / 1080, mid = _buildings.HeightOfKind(def.Id) / 2;
        double wide = HatchReachM + Math.Max(def.FootprintW, def.FootprintD) + _rig.ViewDistance;   // farther than this is not near on screen either
        Fitting? best = null;
        float bestPx = float.MaxValue;
        foreach (var h in _hatches)
        {
            if (Math.Abs(h.PortX - x) > wide || Math.Abs(h.PortY - y) > wide) continue;
            var port = new Vector3((float)h.PortX, 0, (float)-h.PortY);
            if (cam.IsPositionBehind(port)) continue;
            float px = Mathf.Min(at.DistanceTo(On(h.PortX, h.PortY, 0)), at.DistanceTo(On(h.X, h.Y, mid)));
            double m = Math.Min(Dist(x - h.PortX, y - h.PortY), Dist(x - h.X, y - h.Y));
            if (px >= bestPx || (px > reach && m > HatchReachM)) continue;
            (best, bestPx) = (h, px);
        }
        if (best is not { } hit) return null;
        // that hatch, bent and turned as asked where it fits so
        return _hatches.Where(h => h.PortX == hit.PortX && h.PortY == hit.PortY).OrderBy(h => h.Bend == _bend ? 0 : h.Bend == 0 ? 1 : 2).ThenBy(h => _turnedByHand ? 0 : Boxes(h)).ThenBy(h => (h.Rot - rot + 360) % 360).ThenBy(Boxes).ThenBy(h => Dist(x - h.X, y - h.Y)).First();
    }

    /// <summary>How many rooms it would leave without a wall to the outside that way; asked only for the hatch in hand, and kept till the layout changes.</summary>
    int Boxes(Fitting h)
    {
        if (!_boxes.TryGetValue(h, out int n)) _boxes[h] = n = ColonyHost.BoxedIn(_data, _live.Latest, h.Kind, h.X, h.Y, h.Rot).Count;
        return n;
    }
    readonly Dictionary<Fitting, int> _boxes = new();

    /// <summary>The grey hatch right under the pointer, nearer to it than any green one. Null: none.</summary>
    (double X, double Y, PlaceCheck Why)? NearestShut(Vector2? mouse, double x, double y)
    {
        if (_shutSpots.Count == 0) return null;
        var cam = _rig.Camera;
        Vector2 On((double X, double Y) p) => cam.UnprojectPosition(new Vector3((float)p.X, OnLand.At(p.X, p.Y), (float)-p.Y));
        var at = mouse ?? On((x, y));
        float reach = ShutReachPx * GetViewport().GetVisibleRect().Size.Y / 1080;
        float Px((double X, double Y) p) => cam.IsPositionBehind(new Vector3((float)p.X, 0, (float)-p.Y)) ? float.MaxValue : at.DistanceTo(On(p));
        var best = _shutSpots.MinBy(Px);
        float px = Px(best);
        return px > reach || _hatchSpots.Any(h => Px(h) <= px) ? null : (best.X, best.Y, _shutHatches[best]);
    }

    static double Dist(double dx, double dy) => Math.Sqrt(dx * dx + dy * dy);

    /// <summary>Q and E: a small step round. A room on a hatch follows the hatch, so there it is R's job; a passage bends that way.</summary>
    void TurnGhost(int steps)
    {
        if (_placing == null || _street != null) return;
        if (_hatch != null && _data.Buildings[_placing].Bend != null) { _bend = Math.Clamp(_bend + Math.Sign(steps), -1, 1); _hudDirty = true; return; }
        if (_hatch != null) { TurnGhost(); return; }
        _placeRot = Placement.Turn360(_ghostRot + steps * _host.World.Turns.StepDeg);
        _turnedByHand = true;
        _hudDirty = true;
    }

    /// <summary>R: the next way round. On a hatch only the turns that fit there count.</summary>
    void TurnGhost()
    {
        double next = (_ghostRot + 90) % 360;
        if (_hatch is { } on)
        {
            if (_bend != 0) { _bend = -_bend; _hudDirty = true; return; }
            var ways = _hatches.Where(h => h.PortX == on.X && h.PortY == on.Y && h.Bend == 0).Select(h => h.Rot).ToList();
            if (ways.Count < 2) { Said?.Invoke("It fits this hatch only this way round"); return; }
            next = ways.MinBy(w => (w - next + 360) % 360);
        }
        _placeRot = next;
    }

    /// <summary>The one in the hand goes down where the ghost stands. Planned: dragged there, so it may wait for a kit.</summary>
    void PlaceHere(bool planned = false)
    {
        if (_placing != null && !_ghost.Visible) return;   // no ghost on the ground (a click on the sky): what was last checked is no spot for this
        if (_placing == null || !_placeCheck.Ok) { if (_placing != null) { Said?.Invoke($"Cannot place it here: {_placeWords}"); SoundDesk.Current?.Ui("refuse"); } return; }
        var s = _live.Latest; var def = _data.Buildings[_placing];
        if (!planned && NoKitFor(s, def)) { Said?.Invoke($"No {def.KitWord} left for a {def.Name}. Drag to plan {(def.Pressurised ? "one" : "a row")} all the same"); SoundDesk.Current?.Ui("refuse"); return; }
        SoundDesk.Current?.Ui("place");
        if (_moving == null) _live.Order(new PlaceOrder(_ghostKind, _placeAt.X, _placeAt.Y, _ghostRot));
        Placed(s, def);
    }

    public override void _Process(double delta)
    {
        long t0 = Stopwatch.GetTimestamp();
        _watchdog?.Beat("view update");
        FrameTimes.Start();
        long ordersIn = _live.OrdersInLatest;   // read before the snapshot: the snapshot is then at least this new
        var (s, now) = _live.Now;   // the snapshot and its clock read together: one frame never pairs one snapshot's walks with another's time
        double pace = _live.Pace;   // the picked speed, and more in the small hours
        // the legs' drawn stride changes once, half way through the ease: following the pace through it would jump every walker's legs at each step of it
        if (pace > 0) CrewLayer.SetSpeed(_live.Speed * (_live.Night > (1 + _data.Clock.NightTimes) / 2 ? _data.Clock.NightTimes : 1));
        _hud.Pace(pace, _live.Night, _live.NightHeld);
        LogPace(s.Sol, now, delta);
        if (!ReferenceEquals(s, _shown))
        {
            _shown = s;
            KeepPicked(s);
            if (IcePicked && s.Scout is { } known) _selected = _scout.Now(_selected!, known);
            if (OnLand.Take(s, _host.World, k => TyreMarks.IsPad(_data, k)) is { } shaped) _world.Terrain.Reshape(OnLand.Now!, shaped);
            if (_buildings.NeedsBuild(s)) { _buildings.Build(s, _data); _buildings.SetCutaway(_buildings.Cutaway); _locks.Build(s, _data); _hudDirty = true; }
            _locks.Apply(s);
            _world.Apply(s);
            _world.Ground(s.Ground);
            _pipes.Apply(s);
            _power.Apply(s, _data);
            _holes.Apply(s);
            _soil.Apply(s, _data, _buildings);
            if (_labels.Dials?.Apply(s, _buildings.HeightOfKind) is { } opened) foreach (string id in opened) _buildings.LightUp(id);
            _buildings.Apply(s);
            _scout.Tags.Stands(s, _data, _buildings.HeightOfKind);
            _upgradeMarks.Draw(s, _data, _buildings);
            _banks.Apply(s, _upgradeMarks, _power, _locks);
            _yard.Apply(s, _locks, _power);
            ShowTags(s);
            _hud.Clock(s);
            SayOrderEnds(s);
            SayGoalsMet(s);
            SayFinds(s);
            AlbumSee(s);
            // the colony is gone: the end screen, once, with the clock stopped (Look at the colony closes it; the bodies stay)
            if (!_endShown && !Frozen && Deck.ColonyLost(s)) { _endShown = true; SetSpeed(0); AlbumOnEnd(s); _end.Show(Deck.End(s)); }
        }
        FrameTimes.Mark("new snapshot");
        // the first snapshot that shows an order just given: the card's words now, the same frame (not up to HudEveryS later)
        if (ordersIn != _ordersShown) { _ordersShown = ordersIn; _hudDirty = true; }
        if (_backdrop && _menuDistance > 0) _rig.Glide(MenuFocus, _menuDistance, MenuYawDeg + MenuSwingDeg * Mathf.Sin((float)_clock * 0.035f), MenuPitchDeg);
        if (_opening != null)
        {
            _opening.Move(_covered ? 0 : delta, (float)s.SunElevationDeg, (float)s.SunAzimuthDeg);   // does nothing once it has ended
            _world.Apply(s);   // its sun climbs every frame, not once a tick
            // no fog, rings or names in the first shot; a key or click ends it between frames, so this still runs once after it
            _scout.Visible = _siteMarks.Visible = _labels.Visible = !_opening.Playing;
            if (!_opening.Playing) { _opening.QueueFree(); _opening = null; }
        }
        AlbumFly(delta);
        _world.Haze(_rig.ViewDistance);
        _labels.ViewM = _rig.ViewDistance;
        // the clock the moving parts run on (rotors, beacons): quicker with the game's speed but never a blur, and still while it is paused
        if (!_frozen || _backdrop) _clock = (_clock + delta * (_backdrop ? 1 : Math.Min(pace, 3))) % ClockWrapS;
        RenderingServer.GlobalShaderParameterSet("clock", (float)_clock);
        _world.Terrain.Blow(_frozen ? 0 : (float)(delta * Math.Min(pace, Models.ViewStyle.StormPaceMost)));
        _world.Turn(now);
        _world.ShadowReach(_rig.Camera, _rig.HighM, _rig.ViewDistance);
        _devils.Show(now, s.SolS, s.LocalHour + (now - s.TimeS) / s.SolS * 24, _world.Storm, _world.Night);
        if (s.Scout is { } fog) _scout.Apply(fog, delta);
        IceLook(s);
        // every frame, not only with a new snapshot: a sheet baked on a worker must land while the game is paused too
        _crew.Prints.Fill(_world.Fill); _world.Terrain.Fill(_world.Fill, _world.LowSun);
        _crew.Prints.Age((float)s.Sol);
        if (s.Worn is { } worn) _crew.Prints.DustFalls(worn.Dust);
        (_wear ??= new WearLayer(_world.Terrain, _host.World, _wearRules, _data, _crew.Prints, _tyres.Look)).Draw(s.Worn, _rig.Focus, _rig.ViewDistance);
        _wear.Feet(s.Feet);
        (_base ??= new BaseSheet(_world.Terrain, _tyres.DarkOf)).Apply(s, _buildings);
        _tyres.Draw(s, now, _world.Fill, _rig.Focus, _rig.ViewDistance);
        _seenFrames++;
        FrameTimes.Mark("tracks and ground");
        // the roofs are as the player set them (R), for this game only
        bool roofsOff = _roofsAre == RoofsAre.Off && _opening is not { RoofsOn: true };
        if (roofsOff != _buildings.Cutaway) { _buildings.SetCutaway(roofsOff); _banks.Cut(roofsOff); }
        _locks.SetCutaway(roofsOff);
        _roofs.Move(s, _buildings, (float)delta, _rig.Focus, _rig.Camera.GlobalPosition, _rig.HighM, _rig.ViewDistance, _roofsAre != RoofsAre.On && _opening is not { RoofsOn: true }, roofsOff);
        SeenMesh.Look(_rig.Camera, _world.ShadowPerM);
        _banks.Follow(_rig.Camera.GlobalPosition);
        _buildings.Move(_backdrop ? delta : _frozen ? 0 : delta * Math.Min(pace, 3));
        _locks.Move(now, _clock);
        _yard.Draw(_frozen ? 0 : delta, _world.Lamps);
        _stormDust.Draw(s, _buildings, _world.Storm, _rig.ViewDistance);
        _crates.Lit(_yard.Burning);
        FrameTimes.Mark("machines moving");
        _buildings.SeamsUnder(_roofs); _buildings.See(); _locks.See();
        FrameTimes.Mark("what is in view");
        _upgradeMarks.See(_frozen ? 0 : (float)delta * (float)Math.Min(pace, 3), _buildings.Cutaway);
        _roofs.See();
        FrameTimes.Mark("upgrades");
        _crew.Draw(s.Colonists, now, _buildings.IndoorFloorY, _rig.Focus, _rig.ViewDistance, _world.Night, _roofs, _frozen ? 0 : delta * pace);
        FrameTimes.Mark("crew");
        _fx.Draw(s, now, _frozen ? 0 : delta * Math.Min(pace, 3), _buildings, _locks, _vehicles, _crew, _rig.Focus, _rig.ViewDistance);
        FrameTimes.Mark("dust and steam");
        if (_args.ContainsKey("walk-probe")) WalkProbe(s, now);
        double wallNow = Time.GetTicksMsec() / 1000.0;
        if (wallNow - _gridAt >= GridEveryS) { _gridAt = wallNow; _grid.Rebuild(_crew.Drawn, _crew.DrawnAlive, s.Colonists.Count); }
        if (wallNow - _hoverAt >= HoverEveryS) { _hoverAt = wallNow; UpdateHover(s); if (_tagHover != _hoverBuilding) ShowTags(s); }
        ShowHover(s, now);
        ShowIntent();
        ShowOrders(s, now);
        if (_boxing && wallNow - _litAt >= LitEveryS) { _litAt = wallNow; CrewInBox(_pressAt, _boxEnd, _boxLit); }
        _marks.Lit(s.Colonists, _boxing ? _boxLit : NoCrew, now, _buildings.IndoorFloorY);
        FrameTimes.Mark("hover and marks");
        _crates.Draw(s, now, _buildings.IndoorFloorY, _crew);
        _heaps.Draw(s);
        _ships.Draw(s, now, _frozen ? 0 : delta * Math.Min(pace, 3), _world.Night, _fx);
        ShipComing(s, delta);
        _ships.DrawDrops(s, _data, now, _yard.Standing);
        RouteCard(s);
        RouteBand(s, now);
        _vehicles.Draw(s, now, _frozen ? 0 : delta * Math.Min(pace, 3), PickedVehicle, _route, _routeCost, _band, _canDrive);
        _siteMarks.Draw(s, _selected != null && _selected.StartsWith("site:", StringComparison.Ordinal) ? _selected[5..] : null);
        PlaceGhost(s);
        Undo(s, ordersIn);
        if (_ghost.Visible && _placing != null && _street == null && _row == null && _ghostPinned == null && !_frozen && _hud.Visible) _turnHint.Show(_mouse, _hud.StripBottomY, _hud.DeckTopY, _hatch != null, _data.Buildings[_placing].Bend != null, _moving == null && Rows(_data.Buildings[_placing]), _kitWords, _kitsNone);
        else _turnHint.Visible = false;
        PlaceMarker(s, now);
        FrameTimes.Mark("crates, ships, rovers");
        _sound?.Hear(s, now, _rig.Focus, _rig.ViewDistance, _rig.Camera.GlobalBasis.X, _world.Storm, _speedIndex, _frozen);
        FrameTimes.Mark("sound");
        double wall = Time.GetTicksMsec() / 1000.0;
        if (_hudDirty || wall - _hudAt >= HudEveryS)
        {
            long h0 = Stopwatch.GetTimestamp();
            _hudDirty = false;
            _hudAt = wall;
            ConfirmWords(s);
            _hud.Tools = Tools(s);
            _hud.Refresh(s, _live.Forecast, SelectionOf(s), _overlay, _roofsAre, CameraGround(), now, _placing, _ghost.Visible ? _placeWords : null, _placeCheck.Ok && (_row != null || _street != null || !_noKit), _jobsLit, TabOver, _scout.IceView);
            _hudMs = (Stopwatch.GetTimestamp() - h0) * 1000.0 / Stopwatch.Frequency;
            if (!_backdrop) { AutoSlow(_hud.Needs); _sound?.Needs(_hud.Needs, _speedIndex > 0); }
            if (_args.ContainsKey("lessons") && _opening is not { Playing: true }) Lessons(s);
        }
        FrameTimes.Mark("console");
        AlbumLook(s, now);
        FrameTimes.Mark("album");
        if (_live.LastAutosave is { } auto && auto.Sol != _autosaveSeen)
        {
            _autosaveSeen = auto.Sol;
            GD.Print(auto.Error != null ? $"autosave at sol {auto.Sol:0.00} failed: {auto.Error}"
                : string.Format(Inv, "autosave at sol {0:0.00}: {1:0} KB, sim thread {2:0.00} ms (copy), write {3:0.0} ms (pool thread)", auto.Sol, auto.Cost.Bytes / 1024.0, auto.Cost.CopyMs, auto.Cost.WriteMs));
            if (auto.Error == null && _autosavePath != null) KeepPrints(_autosavePath, Task.CompletedTask);
            if (auto.Error != null) Said?.Invoke("Autosave failed: " + auto.Error);
        }
        _watchdog?.Beat("drawn");
        _viewMs = _viewMs * 0.95 + (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency * 0.05;
        _frameMsAvg = _frameMsAvg * 0.95 + delta * 1000 * 0.05;
    }

    /// <summary>The colony's side of the F3 line.</summary>
    (double, string) PerfSim() => (_live.MsPerTick, string.Format(Inv, "{0:0} ticks a second   snapshot {1:0.00}   console {2:0.0}\nforecast {3:0.0} s   {4} colonists, {5} buildings",
        _live.TicksPerSecond, _live.MsPerSnapshot, _hudMs, _live.ForecastSeconds, _shown?.Colonists.Count ?? 0, _shown?.Buildings.Count ?? 0));

    /// <summary>--frame-times: the frame with everything on, then without one thing at a time.</summary>
    void TimeFrames()
    {
        if (_args["frame-times"] is "upgrades" or "yard")   // with --upgrades all: what they cost; at night: what the yard lights cost
        {
            var fits = new FrameTimes { Rounds = 8 };
            fits.Step("everything on");
            if (_args["frame-times"] == "yard") fits.Hide("no yard lights", _yard); else fits.Hide("no upgrades", _upgradeMarks);
            AddChild(fits);
            return;
        }
        string mode = _args["frame-times"];
        var t = new FrameTimes { Rounds = mode is "fair" or "machines" or "crew" ? 8 : 1 };
        var view = GetViewport();
        t.Step("everything on");
        if (mode == "crew")   // what the Crew tab's drawers cost beside another tab, at 1x and with everybody changing places at the top speed
        {
            _hud.SetTab("log");
            t.Step("the crew page", () => _hud.SetTab(CrewPage.People), () => _hud.SetTab("log"));
            t.Step("log, top speed", () => SetSpeed(Ladder.Length - 1), () => SetSpeed(1));
            t.Step("crew page, top speed", () => { SetSpeed(Ladder.Length - 1); _hud.SetTab(CrewPage.People); }, () => { SetSpeed(1); _hud.SetTab("log"); });
            AddChild(t);
            return;
        }
        if (mode == "machines")
        {
            t.Step("machines standing still", () => _buildings.Still = true, () => _buildings.Still = false);
            t.Step("time stopped", () => SetSpeed(0), () => SetSpeed(1));
            AddChild(t);
            return;
        }
        if (mode == "fair")
        {
            t.Step("time stopped", () => SetSpeed(0), () => SetSpeed(1));
            t.Step("60 a second at most", () => Engine.MaxFps = 60, () => Engine.MaxFps = 0);
            _world.Terrain.FairKnobs(t);
            t.Step("half the pixels", () => view.Scaling3DScale = 0.7f, () => view.Scaling3DScale = 1);
            AddChild(t);
            return;
        }
        if (mode == "ground") { _world.Terrain.Knobs(t); AddChild(t); return; }
        t.Step("no console", () => _hud.Visible = false, () => _hud.Visible = true);
        t.Step("no names", () => _labels.Visible = false, () => _labels.Visible = true);
        t.Hide("no crew", _crew);
        t.Hide("no buildings", _buildings);
        t.Hide("no airlock parts", _locks);
        t.Hide("no pipes", _pipes);
        t.Hide("no yard lights", _yard);
        t.Hide("no tyre marks", _tyres);
        t.Hide("no dust and steam", _fx);
        t.Hide("no crates", _crates);
        t.Hide("no rovers", _vehicles);
        t.Step("everything on again");
        _world.Knobs(t);
        t.Step("no edge smoothing", () => view.Msaa3D = Viewport.Msaa.Disabled, () => view.Msaa3D = Viewport.Msaa.Msaa4X);
        t.Step("half the pixels", () => view.Scaling3DScale = 0.7f, () => view.Scaling3DScale = 1);
        t.Step("time stopped", () => SetSpeed(0), () => SetSpeed(1));
        t.Step("10x", () => SetSpeed(4), () => SetSpeed(1));
        t.Step("everything on, last");
        AddChild(t);
    }

    /// <summary>What HALE-9's lessons wait for is read off the screen's own state.</summary>
    void Lessons(ColonySnapshot s)
    {
        var l = _hud.Lesson;
        if (_selected != null) l.Saw(_selected.StartsWith("crew:", StringComparison.Ordinal) ? "colonist" : _selected.Contains(':') ? "other" : "building");
        if (_speedIndex >= 2) l.Saw("fast");
        if (_overlay != null) l.Saw("overlay_" + _overlay);
        if (!Picked || TabOver) l.Saw("tab_" + Tab);
        if (_hud.Tech.Open) l.Saw("tech");
        if (_hud.Hale.ListOpen) l.Saw("tab_needs");
        if (_hud.Voice is { } voice) l.Refresh(s, _data, voice);
    }

    // ---- a ship coming down: the game slows for it, says so, and Z moves the camera so that both it and the base are in the picture

    int _shipSeen = -1;
    (Vector3 Focus, float Distance, float T)? _toShip;
    const float ToShipS = 1.4f, ShipViewM = 105;

    void ShipComing(ColonySnapshot s, double delta)
    {
        if (_toShip is { } go)
        {
            float t = Mathf.Min(1, go.T + (float)delta / ToShipS);
            float ease = Mathf.SmoothStep(0, 1, t), was = Mathf.SmoothStep(0, 1, go.T), part = was >= 1 ? 1 : (ease - was) / (1 - was);
            _rig.Focus = _rig.Focus.Lerp(go.Focus, part);
            _rig.ZoomTo(Mathf.Lerp(_rig.Distance, go.Distance, part));
            _toShip = t >= 1 ? null : go with { T = t };
        }
        if (_ships.Coming is not { } c) return;
        if (_shipSeen == c.Ship.Index || _backdrop || _opening is { Playing: true }) return;
        _shipSeen = c.Ship.Index;
        SlowDown(GameSettings.SlowToIndex);
        Said?.Invoke(Deck.ShipComing(c.Ship));
    }

    void WatchShip()
    {
        if (_ships.Coming is not { } c) return;
        var at = ShipLayer.WorldOf(c.Ship).Origin;
        var home = WorldOf("building:" + _live.Latest.Buildings[0].Id) ?? at;
        _rig.Follow = null;
        _toShip = (at.Lerp(home, 0.3f) with { Y = 0 }, ShipViewM * _rig.Distance / _rig.ViewDistance, 0);
    }

    /// <summary>Auto-slow (a setting, on by default, the old game's rule): a warning or critical row in Needs you that was not
    /// there before drops the two fast speeds to 1x, and the second in the small hours, when it runs as fast. Rows are known by their building, or their strip cell and tone.</summary>
    void AutoSlow(IReadOnlyList<Need> needs)
    {
        var now = new HashSet<string>(StringComparer.Ordinal);
        Need? fresh = null;
        foreach (var n in needs)
        {
            if (n.Tone < Tone.Warning) continue;
            string key = (n.BuildingId ?? n.Cell) + "|" + n.Tone;
            now.Add(key);
            if (_warned != null && !_warned.Contains(key)) fresh ??= n;
        }
        _warned = now;
        if (fresh == null || !SlowDown(GameSettings.SlowAboveIndex)) return;
        Said?.Invoke($"Slowed to {Ladder[GameSettings.SlowToIndex]:0}x: {fresh.Title}");
    }

    int Triangles(Viewport.RenderInfoType pass) => GetViewport().GetRenderInfo(pass, Viewport.RenderInfo.PrimitivesInFrame);

    /// <summary>The count: press step: which meshes the triangles belong to, the biggest first (one pass each: shadows draw them again).</summary>
    public void CountTriangles()
    {
        var rows = new List<(long Tris, string What)>();
        void Take(Node n, string path)
        {
            if (n is Node3D { Visible: false }) return;
            string shadow = n is GeometryInstance3D { CastShadow: not GeometryInstance3D.ShadowCastingSetting.Off } ? "shadow" : "no shadow";
            if (n is MultiMeshInstance3D { Multimesh: { Mesh: { } many } mm })
            {
                long count = mm.VisibleInstanceCount >= 0 ? mm.VisibleInstanceCount : mm.InstanceCount, each = many.GetFaces().Length / 3;
                rows.Add((count * each, $"{path} {count} x {each}, {shadow}"));
            }
            else if (n is MeshInstance3D { Mesh: { } one }) rows.Add((one.GetFaces().Length / 3, $"{path} {shadow}"));
            foreach (var c in n.GetChildren()) Take(c, n is Node3D and not GeometryInstance3D && n.GetParent() is GameSession or Node3D ? n.GetType().Name + "/" + c.Name : path);
        }
        Take(this, "");
        GD.Print($"count: {rows.Sum(r => r.Tris)} triangles in {rows.Count} meshes; drawn {Triangles(Viewport.RenderInfoType.Visible)} seen, {Triangles(Viewport.RenderInfoType.Shadow)} in shadows");
        foreach (var (tris, what) in rows.OrderByDescending(r => r.Tris).Take(30)) GD.Print($"count: {tris} {what}");
    }

    public string PerfLine() => string.Format(Inv, "{11:0.0#}x (picked {12:0}x), sim {0:0.000} ms/tick, {1:0.0} ticks/s, snapshot {2:0.00} ms, busy {3:0.0} ms/s; view {4:0} fps, frame {5:0.0} ms, view work {6:0.00} ms, console refresh {7:0.00} ms, {8} draws, {9} triangles seen, {10} in shadows",
        _live.MsPerTick, _live.TicksPerSecond, _live.MsPerSnapshot, _live.BusyMsPerSecond, Engine.GetFramesPerSecond(), _frameMsAvg, _viewMs, _hudMs,
        RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame), Triangles(Viewport.RenderInfoType.Visible), Triangles(Viewport.RenderInfoType.Shadow), _live.Pace, _live.Speed);

    /// <summary>For click scripts: where TARGET is on screen now (crew:N, building:ID, or a ground point X,Y), or null if off screen.</summary>
    public Vector2? ScreenOf(string target)
    {
        if (target.StartsWith("screen:", StringComparison.Ordinal))   // a window spot as it is (click scripts)
        {
            var xy = target[7..].Split(',');
            return new Vector2(float.Parse(xy[0], Inv), float.Parse(xy[1], Inv));
        }
        var p = WorldOf(target);
        if (p == null || _rig.Camera.IsPositionBehind(p.Value)) return null;
        var at = _rig.Camera.UnprojectPosition(p.Value);
        var size = GetViewport().GetVisibleRect().Size;
        return at.X < 0 || at.Y < _hud.StripBottomY || at.X > size.X || at.Y > _hud.DeckTopY ? null : at;
    }

    /// <summary>For click scripts: a console button by its id, as a click on it sends it (place:KIND, tab:jobs, prio:...).</summary>
    public void PressDeck(string id) { if (id.StartsWith("select:", StringComparison.Ordinal)) { _group = null; Select(id[7..]); } else Press(id); }

    /// <summary>For click scripts: the camera on TARGET (crew:N, veh:ID, building:ID or X,Y), optionally at a distance (",DIST" at the end).</summary>
    public void LookAt(string target)
    {
        float dist = _rig.Distance;
        if (target.Split(',') is { Length: 5 } l) { float F(int k) => float.Parse(l[k], Inv); _rig.Frame(new Vector3(F(0), 0, -F(1)), F(2), F(3), F(4)); return; }   // X,Y,DIST,YAW,PITCH, as --look
        int comma = target.LastIndexOf(',');
        if (target.Count(ch => ch == ',') == (target.Contains(':') ? 1 : 2) && float.TryParse(target[(comma + 1)..], NumberStyles.Float, Inv, out var dd)) { dist = dd; target = target[..comma]; }
        if (WorldOf(target) is { } p) { _rig.Focus = new Vector3(p.X, 0, p.Z); _rig.ZoomTo(dist); }
    }

    Vector3? WorldOf(string target)
    {
        var s = _live.Latest;
        if (target.StartsWith("crew:", StringComparison.Ordinal))
        {
            int i = int.Parse(target[5..], Inv);
            return i < s.Colonists.Count ? CrewLayer.Place(s.Colonists[i], _live.TimeNowS, _buildings.IndoorFloorY).Origin + new Vector3(0, 0.9f, 0) : null;
        }
        if (target.StartsWith("doing:", StringComparison.Ordinal))   // doing:Washing the first who does (Snapshot CrewDoing), doing:carry whoever has something in their hands
        {
            var who = s.Colonists.FirstOrDefault(c => c.Alive && (target == "doing:carry" ? c.CarryKg > 0 : c.Doing.ToString() == target[6..] && !Rooms.OtherDeck(c)));
            GD.Print($"{target}: {who?.Name ?? "nobody"} at {who?.AtId}");
            return who == null ? null : CrewLayer.Place(who, _live.TimeNowS, _buildings.IndoorFloorY).Origin + new Vector3(0, 0.9f, 0);
        }
        if (target.StartsWith("veh:", StringComparison.Ordinal))
            return s.Vehicles.FirstOrDefault(x => x.Id == target[4..]) is { } v ? VehicleLayer.WorldOf(v, _live.TimeNowS).Origin + new Vector3(0, 0.9f, 0) : null;
        if (target.StartsWith("drop:", StringComparison.Ordinal)) return _ships.DropFoot(int.Parse(target[5..], Inv)) is { } dp ? new Vector3((float)dp.X, OnLand.At(dp.X, dp.Y) + 0.9f, (float)-dp.Y) : null;
        if (target.StartsWith(ScoutLayer.Ice, StringComparison.Ordinal)) return s.Scout is { } fog ? _scout.At(target, fog) : null;
        if (target.StartsWith("site:", StringComparison.Ordinal))
            return s.Sites.FirstOrDefault(x => x.Id == target[5..]) is { } site ? SiteLayer.WorldOf(site) : null;
        if (target.StartsWith("building:", StringComparison.Ordinal))
        {
            string id = target[9..];
            var b = s.Buildings.FirstOrDefault(x => x.Id == id || (id.EndsWith('*') && x.Id.StartsWith(id[..^1], StringComparison.Ordinal)));
            return b == null ? null : new Vector3((float)b.X, (float)b.Z, (float)-b.Y);
        }
        var xy = target.Split(',');
        return xy.Length == 2 && float.Parse(xy[0], Inv) is var gx && float.Parse(xy[1], Inv) is var gy ? new Vector3(gx, OnLand.At(gx, gy), -gy) : null;
    }

    /// <summary>For click scripts: the picked id, its card's head and key, and the ids of the ice spots.</summary>
    public string PickedText()
    {
        var s = _live.Latest;
        string card = "";
        if (SelectionOf(s).Ice is { } at)
        {
            var c = Deck.Ice(s, _data, at); var next = Deck.NextOnIce(s, _data, at);
            card = $" [{c.Title} | {c.Sub} | {c.Status} | {c.Why}] key: {next?.Verb ?? "none"} ({next?.Press ?? "off"})";
        }
        return $"{_selected ?? "nothing"}{card}; ice: {string.Join(" ", _scout.Ids)}";
    }

    /// <summary>"Sol 12  06:00", for the pause menu.</summary>
    public string ClockText()
    {
        var s = _live.Latest;
        int sol = TopStrip.CalendarSol(s.Sol, s.LocalHour);   // the same sol number as the top strip's clock
        return string.Format(Inv, "Sol {0}  {1:00}:{2:00}", sol, Math.Floor(s.LocalHour), Math.Floor(s.LocalHour % 1 * 60));
    }

    /// <summary>The tags over the models: with an overlay on, its chips; else a few words where something holds one up. Small colonies only.</summary>
    Dictionary<string, MapTag> Tags(ColonySnapshot s)
    {
        _tagHover = _hoverBuilding;
        var focus = new[] { _hoverBuilding, Alike == null ? _selected : null }.OfType<string>().ToArray();
        if (s.Buildings.Count > 60) return Deck.FieldTags(s, _data, focus);
        if (_overlay != null) return Deck.OverlayTags(s, _data, _overlay, focus);
        return Deck.Tags(s, _data, focus);
    }

    /// <summary>The tags as they are now: on a new snapshot, and at once when the mouse goes to another building with an overlay on.</summary>
    void ShowTags(ColonySnapshot s) => _buildings.Labels(s, _tags = _args.ContainsKey("no-hud") ? NoTags : Tags(s));

    Selection SelectionOf(ColonySnapshot s)
    {
        if (_group != null)
        {
            var g = _group.Where(i => i < s.Colonists.Count).Select(i => s.Colonists[i]).ToList();
            return g.Count > 0 ? new Selection(null, null, false, false, null, false, null, g) : default;
        }
        if (_selected == null) return default;
        if (_selected.StartsWith("crew:", StringComparison.Ordinal))
        {
            int i = int.Parse(_selected[5..], Inv);
            return i >= 0 && i < s.Colonists.Count ? new Selection(null, s.Colonists[i], false, false, null, _moreOpen) { Following = _rig.Follow != null } : default;
        }
        if (_selected.StartsWith("ship:", StringComparison.Ordinal))
        {
            int i = int.Parse(_selected[5..], Inv);
            var sh = s.Earth?.Ships.FirstOrDefault(x => x.Index == i);
            return sh != null ? new Selection(null, null, false, false, null, false, sh) : default;
        }
        if (_selected.StartsWith("drop:", StringComparison.Ordinal))
        {
            int k = int.Parse(_selected[5..], Inv);
            return _ships.DropFoot(k) != null && s.Earth is { } de && k < de.Drops.Count ? new Selection(null, null, false, false, null, false) { Capsule = de.Drops[k] } : default;
        }
        if (_selected.StartsWith(ScoutLayer.Ice, StringComparison.Ordinal))
            return s.Scout is { } fog && _scout.Spot(_selected, fog) is { } spot ? new Selection(null, null, false, false, null, false) { Ice = spot } : default;
        if (_selected.StartsWith("site:", StringComparison.Ordinal))
        {
            var x = s.Sites.FirstOrDefault(x => x.Id == _selected[5..]);
            return x != null ? new Selection(null, null, false, false, null, false) { Site = x } : default;
        }
        if (_selected.StartsWith("veh:", StringComparison.Ordinal))
        {
            var v = s.Vehicles.FirstOrDefault(x => x.Id == _selected[4..]);
            return v != null ? new Selection(null, null, false, false, null, false) { Vehicle = v, Route = _route != null ? _routeCost ?? RouteCostSnap.None : null, RoutePoints = _route?.Count ?? 0, Drawing = _route != null, Following = _rig.Follow != null } : default;
        }
        var b = s.Buildings.FirstOrDefault(x => x.Id == _selected);
        if (b == null) return default;
        var (canUp, canDown) = CanBump(s, b);
        var same = PickedBuildings(s);
        if (same.Count > 1) { canUp = same.Any(x => CanBump(s, x).Up); canDown = same.Any(x => CanBump(s, x).Down); }
        var levers = same.Count > 1 ? same.Where(x => x.Switchable && Deck.RoomLever(x) == null).ToList() : same.Where(x => x.Switchable).ToList();
        bool? on = levers.Count > 0 ? levers.Any(x => !x.Off) : null;
        return new Selection(b, null, canUp, canDown, on, _moreOpen) { Many = same.Count > 1 ? same : Array.Empty<BuildingSnap>() };
    }

    /// <summary>Whether a building can go a band up or down from where it stands.</summary>
    (bool Up, bool Down) CanBump(ColonySnapshot s, BuildingSnap b)
    {
        int max = _data.Spine.BumpBands, at = b.BumpedBand != null ? Array.IndexOf(s.Bands, b.BumpedBand) : -1;
        return (at > 1 && b.Bump > -max, at >= 1 && at < s.Bands.Length - 1 && b.Bump < max);
    }

    /// <summary>One more of the same in the hand, turned as this one is.</summary>
    void Copy(ColonySnapshot s, BuildingSnap b)
    {
        if (Deck.CopyOf(_data, b) is not { } def) { Said?.Invoke($"{b.Name}: this one cannot be built again"); return; }
        StopPlacing();
        if (Deck.Lock(s, def.Id) == null) { _hud.SetTab("build"); OpenTabOver(); }
        Press("place:" + def.Id);
        _placeRot = _ghostRot = b.RotDeg;
    }

    static T After<T>(IReadOnlyList<T> all, Func<T, bool> now)
    {
        int at = 0;
        while (at < all.Count && !now(all[at])) at++;
        return all[(at + 1) % all.Count];
    }

    void GoTo(string id) { Select(id); LookAt(id); }

    /// <summary>The living colonist before or after the picked one, and the camera with them; if it was following, it follows this one.</summary>
    void NextPerson(ColonySnapshot s, int step)
    {
        var alive = s.Colonists.Where(c => c.Alive).ToList();
        if (alive.Count == 0) return;
        int now = SelectedCrew(s) is { Count: > 0 } picked ? alive.FindIndex(c => c.Index == picked[0]) : step > 0 ? -1 : 0;
        bool follows = _rig.Follow != null;
        GoTo("crew:" + alive[((now + step) % alive.Count + alive.Count) % alive.Count].Index);
        _rig.Follow = null;
        if (follows) Press("follow");
    }

    /// <summary>Where the corners of the world view (between the strip and the console) meet the ground, in sim x, y, for the minimap's frame.</summary>
    Vector2[] CameraGround()
    {
        var cam = _rig.Camera;
        var size = GetViewport().GetVisibleRect().Size;
        float top = _hud.StripBottomY, bottom = _hud.DeckTopY;
        var corners = new[] { new Vector2(0, top), new Vector2(size.X, top), new Vector2(size.X, bottom), new Vector2(0, bottom) };
        var pts = new Vector2[4];
        float far = _rig.Distance * 4;
        for (int i = 0; i < 4; i++)
        {
            var from = cam.ProjectRayOrigin(corners[i]);
            var dir = cam.ProjectRayNormal(corners[i]);
            float t = dir.Y < -1e-3f ? Mathf.Min(-from.Y / dir.Y, far) : far;
            var g = from + dir * t;
            pts[i] = new Vector2(g.X, -g.Z);
        }
        return pts;
    }

    /// <summary>The mouse as the last mouse event put it (all events, the console's too): the ghost follows it.
    /// And every press is forgotten here first: only one that goes on to <see cref="_UnhandledInput"/> began in the world.
    /// A console key that hides itself when pressed lets its release through to the world, where it must count for nothing.</summary>
    public override void _Input(InputEvent e)
    {
        if (e is InputEventMouse m) _mouse = m.Position;
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) _leftInWorld = false;
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right }) _rPressAt = new(-99, -99);
    }
    bool _leftInWorld;   // the left button's press began in the world: its drag and its release are the world's

    public override void _UnhandledInput(InputEvent e)
    {
        if (_frozen) return;
        if (e is InputEventKey ak && ak.Pressed && AlbumKey(ak.Keycode)) { GetViewport().SetInputAsHandled(); return; }
        if (e is InputEventKey ck && ck.Pressed && !ck.Echo && (ck.CtrlPressed || Input.IsKeyPressed(Key.Ctrl)) && ck.Keycode is Key.Z or Key.C)
        {
            Press(ck.Keycode == Key.Z ? "undo" : "copy");
            return;
        }
        if (e is InputEventKey k && k.Pressed && !k.Echo)
        {
            switch (k.Keycode)
            {
                case Key.Space: SetSpeed(_speedIndex == 0 ? _lastRunning : 0); break;
                case Key.Key1: PickSpeed(1); break;
                case Key.Key2: PickSpeed(2); break;
                case Key.Key3: PickSpeed(3); break;
                case Key.Key4: PickSpeed(4); break;
                case Key.R:
                    if (_placing != null) { TurnGhost(); break; }
                    Press("roofs"); break;
                case Key.B: Press("build"); break;
                case Key.Delete: Press("remove"); break;
                case Key.P: Press("power"); break;
                case Key.O: Press("air"); break;
                case Key.Pageup: Press("up"); break;
                case Key.Pagedown: Press("down"); break;
                case Key.X: Press(SelectedCrew(_live.Latest).Count > 0 ? "stop" : "switch"); break;
                case Key.M: Press("more"); break;
                case Key.H: Press("home"); break;
                case Key.T: Press("route"); break;
                case Key.Enter: case Key.KpEnter: if (_route != null) Press("route"); break;
                case Key.Backspace: Press("routeundo"); break;
                case Key.I: Press(PickedVehicle != null ? "survey" : "rest"); break;
                case Key.J: Press("tab:jobs"); break;
                case Key.U: Press("tab:workers"); break;
                case Key.Y: Press("tab:log"); break;
                case Key.F: Press(PickedBuilding(_live.Latest) is { Work: not null } ? "first" : "follow"); break;
                case Key.Tab: Press("camera"); break;
                case Key.V: Press("ice"); break;
                case Key.Comma: Press("person:-1"); break;
                case Key.Period: Press("person:+1"); break;
                case Key.Slash: case Key.KpDivide: Press("search"); break;
                case Key.C: Press("tab:colony"); break;
                case Key.Z: WatchShip(); break;
                case Key.N: Press("tab:needs"); break;
                case Key.G: Press("tab:goals"); break;
                case Key.L: Press("tab:earth"); break;
                case Key.K: Press("tech"); break;
                case Key.F2: Press("album"); break;
                case Key.F1: _hud.ToggleKeys(); break;
                case Key.F3: GameSettings.SetFrameLine(_hud.PerfShown = !_hud.PerfShown); break;
                case Key.Escape:
                    if (_hud.Confirm.Open || _hud.Dismantle.Open) CloseAsk();
                    else if (_hud.Tech.Open) { _hud.Tech.Close(); _hudDirty = true; }
                    else if (_route != null) { DropRoute(); _hudDirty = true; }
                    else if (_placing != null) StopPlacing();
                    else if (_cancelling || _goHere) Cancelling(false);
                    else if (_hud.CrewBack()) { }
                    else if (_hud.SeatFor != null) { _hud.SeatFor = null; _hudDirty = true; }
                    else if (_hud.TileOpen != null && _selected != null) { _hud.TileOpen = null; _hudDirty = true; }
                    else if (_selected != null || _group != null || _moreOpen) { _selected = null; _group = null; _moreOpen = false; _hudDirty = true; }
                    else MenuWanted?.Invoke();
                    break;
            }
        }
        if (e is InputEventMouseButton rb && rb.ButtonIndex == MouseButton.Right && rb.Pressed && _placing != null) { StopPlacing(); return; }
        if (e is InputEventMouseButton rx && rx.ButtonIndex == MouseButton.Right && rx.Pressed && (_cancelling || _goHere)) { Cancelling(false); _rPressAt = new(-99, -99); return; }
        if (e is InputEventMouseButton rc && rc.ButtonIndex == MouseButton.Right)
        {
            // a right click (no drag: a drag turns the camera) with crew picked: "do this now" at what is under the mouse
            if (rc.Pressed) _rPressAt = rc.Position;
            else if (rc.Position.DistanceTo(_rPressAt) < 6 && _placing == null)
            {
                if (_route != null && PickedVehicle != null) UndoRoute();   // drawing: the last step back, never the whole line
                else OrderAt(rc.Position);
            }
        }
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) _leftInWorld = true;
        if (RouteMouse(e)) return;
        if (!_leftInWorld) return;   // below: the left drag and release, of a press that began here
        if (e is InputEventMouseMotion sm && (sm.ButtonMask & MouseButtonMask.Left) != 0 && _placing != null && _street == null && _data.Buildings.TryGetValue(_placing, out var sd) && sd.Street
            && sm.Position.DistanceTo(_pressAt) >= 8 && _pressAt.Y > _hud.StripBottomY && _pressAt.Y < _hud.DeckTopY && OnLand.Hit(_rig.Camera, _pressAt) is { } s0)
            { _street = new() { (s0.X, -s0.Z) }; _streetPlan = null; }
        // a drag with anything else in hand: a row of them. A room or an upgrade has its one spot, so there the drag only means "without a kit"
        if (e is InputEventMouseMotion rm && (rm.ButtonMask & MouseButtonMask.Left) != 0 && _placing != null && _row == null && _street == null && _pressSpot is { } from && _data.Buildings.TryGetValue(_placing, out var rd) && !rd.Street && Rows(rd)
            && rm.Position.DistanceTo(_pressAt) >= 8 && _pressAt.Y > _hud.StripBottomY && _pressAt.Y < _hud.DeckTopY && _moving == null) _row = (from, null, (from.X, from.Y));
        if (e is InputEventMouseMotion mm && (mm.ButtonMask & MouseButtonMask.Left) != 0 && _placing == null)
        {
            // a left drag over the world: a box round colonists
            if (!_boxing && mm.Position.DistanceTo(_pressAt) >= 6 && _pressAt.Y > _hud.StripBottomY && _pressAt.Y < _hud.DeckTopY) _boxing = true;
            if (_boxing) { _boxEnd = mm.Position; _box.Show(_pressAt, mm.Position, _cancelling); }
        }
        if (e is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            if (mb.Pressed)
            {
                (_pressAt, _boxing, _double, _row, _street, _streetPlan) = (mb.Position, false, mb.DoubleClick, null, null, null);
                _pressSpot = _placing != null && _ghost.Visible ? new Spot(_ghostKind, _placeAt.X, _placeAt.Y, _ghostRot) : null;
            }
            else if (_street != null) LayStreet();
            else if (_row != null) LayRow();
            else if (_boxing)
            {
                _boxing = false; _box.Hide();
                if (_cancelling) CancelInBox(_live.Latest, _pressAt, mb.Position); else BoxSelect(_pressAt, mb.Position);
            }
            else if (_placing != null && _pressSpot != null && mb.Position.DistanceTo(_pressAt) >= 8 && !Rows(_data.Buildings[_placing])) PlaceHere(planned: true);
            else if (mb.Position.DistanceTo(_pressAt) < 6)
            {
                if (_placing != null) PlaceHere();
                else if (_cancelling) { if (BuildingAt(mb.Position, _live.Latest) is { } site && Waits(site)) { CancelSites(new[] { site }); if (!Input.IsKeyPressed(Key.Shift)) Cancelling(false); } else Said?.Invoke("No site there: drag a box over the ones to call off"); }
                else if (_goHere) { _goHere = false; _hudDirty = true; OrderAt(mb.Position); }
                else Pick(mb.Position);
            }
        }
    }

    Spot? _pressSpot;    // where the ghost stood when the button went down: a dragged row starts there
    bool _double;        // that press was the second of a double click

    /// <summary>A kind that can stand in a row: not a room (it goes onto a hatch), an upgrade or a field building.</summary>
    static bool Rows(BuildingDef d) => !d.Pressurised && d.Upgrades == null && d.Digs == null && !d.Street;

    static int Level(CrewMemberSnap c, int w) => c.Priorities.Count > w ? c.Priorities[w] : WorkKind.Normal;

    /// <summary>The Jobs grid's step: 2 normal, 1 first, 3 last, – never, and round again (a right click goes back).</summary>
    static int StepLevel(int v, int step)
    {
        int[] ring = { WorkKind.Normal, WorkKind.First, WorkKind.Last, WorkKind.Never };
        int at = Math.Max(0, Array.IndexOf(ring, v));
        return ring[((at + step) % ring.Length + ring.Length) % ring.Length];
    }

    /// <summary>The colonists picked now: one, a box of them, or none.</summary>
    List<int> SelectedCrew(ColonySnapshot s)
    {
        if (_group != null) return _group.Where(i => i < s.Colonists.Count && s.Colonists[i].Alive).ToList();
        if (_selected != null && _selected.StartsWith("crew:", StringComparison.Ordinal) && int.TryParse(_selected[5..], NumberStyles.Integer, Inv, out int i) && i < s.Colonists.Count && s.Colonists[i].Alive)
            return new List<int> { i };
        return new List<int>();
    }

    /// <summary>The colonists drawn inside a screen box: one is a plain pick, more a group, none clears. With Shift held, the box adds to
    /// the colonists already picked (and never clears them).</summary>
    void BoxSelect(Vector2 a, Vector2 b)
    {
        var s = _live.Latest;
        var inside = new List<int>();
        CrewInBox(a, b, inside);
        _moreOpen = false;
        if (Input.IsKeyPressed(Key.Shift))
        {
            var had = SelectedCrew(s);
            foreach (int i in inside) if (!had.Contains(i)) had.Add(i);
            inside = had;
        }
        if (inside.Count == 0 && BoxBuildings(s, a, b)) return;   // nobody in it: the buildings
        if (inside.Count == 1) { _group = null; Select($"crew:{inside[0]}"); return; }
        _selected = null;
        _group = inside.Count > 1 ? inside : null;
        _hudDirty = true;
    }

    /// <summary>The living colonists whose body is inside a screen box, found through the ground grid: the box's corners on the ground give
    /// the cells to look in, then each one there is checked on screen.</summary>
    void CrewInBox(Vector2 a, Vector2 b, List<int> into)
    {
        into.Clear();
        var rect = new Rect2(a, Vector2.Zero).Expand(b);
        var cam = _rig.Camera;
        float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue;
        bool all = false;
        foreach (var corner in new[] { rect.Position, new Vector2(rect.End.X, rect.Position.Y), rect.End, new Vector2(rect.Position.X, rect.End.Y) })
        {
            if (OnLand.Hit(cam, corner) is not { } g) { all = true; break; }   // over the horizon: look at everyone
            x0 = Mathf.Min(x0, g.X); x1 = Mathf.Max(x1, g.X); z0 = Mathf.Min(z0, g.Z); z1 = Mathf.Max(z1, g.Z);
        }
        if (all) { _near.Clear(); for (int i = 0; i < _grid.Count; i++) _near.Add(i); }
        else _grid.Query(x0, z0, x1, z1, 3f, _near);
        foreach (int i in _near)
        {
            if (i >= _grid.Count || !_grid.Alive(i) || _live.Latest.Colonists[i].Doing == CrewDoing.Driving) continue;
            var p = _grid.Position(i) + new Vector3(0, 0.9f, 0);
            if (cam.IsPositionBehind(p)) continue;
            if (rect.HasPoint(cam.UnprojectPosition(p))) into.Add(i);
        }
        into.Sort();
    }

    /// <summary>The colonist drawn nearest the mouse, within a body's width or PickPx (whichever is more), from the grid cells round the
    /// ground point under it; -1 if none. Hidden under a roof: not pickable.</summary>
    int CrewAt(Vector2 screen)
    {
        var cam = _rig.Camera;
        if (OnLand.Hit(cam, screen) is not { } g) return -1;
        // the ground cells as far as PickPx reaches on screen (a far camera: many metres), never less than 4 m
        float reach = 4f;
        if (OnLand.Hit(cam, screen + new Vector2(PickPx, PickPx)) is { } off) reach = Mathf.Clamp(off.DistanceTo(g) + 2f, 4f, 60f);
        _grid.Query(g.X, g.Z, g.X, g.Z, reach, _near);
        int best = -1; float bestD = float.MaxValue;
        foreach (int i in _near)
        {
            if (i >= _grid.Count || !_grid.Alive(i) || _live.Latest.Colonists[i].Doing == CrewDoing.Driving) continue;   // aboard: not drawn, the vehicle takes the click
            if (!_crew.DrawnOutside[i] && !_roofs.Shows(_crew.Drawn[i])) continue;
            var p = _grid.Position(i) + new Vector3(0, 0.9f, 0);
            if (cam.IsPositionBehind(p)) continue;
            var at = cam.UnprojectPosition(p);
            float d = at.DistanceTo(screen);
            float body = cam.UnprojectPosition(p + cam.GlobalBasis.X * 0.6f).DistanceTo(at);
            if (d < Mathf.Max(PickPx, body) && d < bestD) { bestD = d; best = i; }
        }
        return best;
    }

    /// <summary>What the mouse is over in the world (a colonist first, else a building or site), a few times a second.</summary>
    void UpdateHover(ColonySnapshot s)
    {
        _hoverCrew = -1; _hoverBuilding = null; _intent = null;
        if (_boxing && !_frozen) { _intent = BoxIntent(s); return; }
        if (_frozen || _placing != null || _mouse.X < 0 || _mouse.Y > _hud.DeckTopY || _mouse.Y < _hud.StripBottomY) return;
        if (GetViewport().GuiGetHoveredControl() is { MouseFilter: Control.MouseFilterEnum.Stop }) return;
        if (_route != null) { _intent = RouteIntent(s); return; }
        if (_cancelling)
        {
            _hoverBuilding = BuildingAt(_mouse, s) is { } on && Waits(on) ? on.Id : null;
            _intent = new OrderIntent(OrderVerb.TakeDown, _hoverBuilding != null ? "Cancel this site, or drag over many" : "Drag over the sites to cancel", true) { Warns = true };
            return;
        }
        _hoverCrew = CrewAt(_mouse);
        if (_hoverCrew < 0) _hoverBuilding = BuildingAt(_mouse, s)?.Id;
        // crew picked: what a right click here would do (over another colonist a click picks them: no order)
        var crew = SelectedCrew(s);
        if (crew.Count == 0 || _hoverCrew >= 0) return;
        var under = _hoverBuilding != null ? s.Buildings.FirstOrDefault(x => x.Id == _hoverBuilding) : null;
        var tag = TagAt(s, under, _mouse);
        if (tag != null || GroundAt(_mouse) != null) _intent = CrewIntent(s, crew.Select(i => s.Colonists[i]).ToList(), under, tag);
    }

    /// <summary>The ice spot still to be proved whose tag (or dot) is at that point of the screen, over whatever stands behind the tag; null: none. The ground round a spot is plain ground.</summary>
    IceSpot? TagAt(ColonySnapshot s, BuildingSnap? hit, Vector2 screen)
        => s.Scout is { } fog && _scout.Under(screen) is ({ } id, var plate) && (plate || hit == null) && _scout.Spot(id, fog) is { Dry: false, Find: null or { ByRadar: true } } spot ? spot : null;

    /// <summary>What a right click there does with these people, and on an ice tag what they do at its spot.</summary>
    OrderIntent CrewIntent(ColonySnapshot s, IReadOnlyList<CrewMemberSnap> who, BuildingSnap? hit, IceSpot? tag)
    {
        var go = Deck.Intent(s, who, tag != null ? null : hit);
        return tag != null ? Deck.IceIntent(tag, go) ?? go : go;
    }

    /// <summary>The ice tags' room on the screen, and the ground of the spots a survey could go to while the route tool is open.</summary>
    void IceLook(ColonySnapshot s)
    {
        var view = GetViewport().GetVisibleRect().Size;
        bool onMap = _hud.Visible && !_boxing && _mouse.X >= 0 && _mouse.Y > _hud.StripBottomY && _mouse.Y < _hud.DeckTopY && GetViewport().GuiGetHoveredControl() is not { MouseFilter: Control.MouseFilterEnum.Stop };
        var free = _hud.Visible ? new Rect2(0, _hud.StripBottomY, view.X, _hud.DeckTopY - _hud.StripBottomY) : new Rect2(Vector2.Zero, view);
        _labels.IceRoom = (free, _hud.Visible && _hud.Hale.Visible ? _hud.Hale.GetGlobalRect() : default, onMap ? _mouse : null);
        _scout.Pick(IcePicked ? _selected : null);
        _scout.Sending(_route != null);
    }

    /// <summary>The intent words by the pointer, green when the order can go, red with the reason when it cannot; the cursor to match.</summary>
    void ShowIntent()
    {
        var shape = Input.CursorShape.Arrow;
        if (_intent is { Verb: not OrderVerb.None } it)
        {
            if (_intentLabel.Text != it.Words) _intentLabel.Text = it.Words;
            _intentLabel.AddThemeColorOverride("font_color", !it.Ok ? SelectionMarks.Refused : it.Warns ? SelectionMarks.Warned : SelectionMarks.OrderGreen);
            // by the pointer, kept on screen: past the right edge it flips to the pointer's left, past the bottom above it
            var size = _intentLabel.GetCombinedMinimumSize();
            var view = GetViewport().GetVisibleRect().Size;
            var at = _mouse + new Vector2(20, 16);
            if (at.X + size.X > view.X - 6) at.X = _mouse.X - 12 - size.X;
            if (at.Y + size.Y > view.Y - 6) at.Y = _mouse.Y - 8 - size.Y;
            _intentLabel.Position = new Vector2(Mathf.Clamp(at.X, 6, Mathf.Max(6, view.X - 6 - size.X)), Mathf.Max(6, at.Y));
            _intentLabel.Visible = true;
            shape = it.Ok ? Input.CursorShape.Cross : Input.CursorShape.Forbidden;
        }
        else _intentLabel.Visible = false;
        if (shape != _cursor) { _cursor = shape; Input.SetDefaultCursorShape(shape); }
    }

    /// <summary>The ground point (sim x, y) under a screen point, or null above the horizon.</summary>
    (double X, double Y)? GroundAt(Vector2 screen)
    {
        return OnLand.Hit(_rig.Camera, screen) is { } g ? (g.X, -g.Z) : null;
    }

    /// <summary>An order that ended since the last snapshot is said in the toast: done for the picked colonists, any refusal for anyone
    /// (no order ends silently). Only colonists who ever had an order are looked at past the first pass.</summary>
    void SayOrderEnds(ColonySnapshot s)
    {
        bool first = _orderEndSeen.Count == 0 && !_orderEndPrimed;
        _orderEndPrimed = true;
        foreach (var c in s.Colonists)
        {
            if (c.LastOrder is not { } e) continue;
            if (_orderEndSeen.TryGetValue(c.Index, out var seen) && seen >= e.Sol) continue;
            _orderEndSeen[c.Index] = e.Sol;
            if (first) continue;   // a loaded game: old endings are not news
            bool picked = SelectedCrew(s).Contains(c.Index);
            if (e.Why == OrderEndWhy.Stopped) continue;   // the player stopped it: no news
            if (Deck.CheckFound(s, _data, c, e) is { } found) Said?.Invoke(found);
            else if (e.Why != OrderEndWhy.Done || picked) Said?.Invoke(Deck.OrderEnded(c, e));
        }
    }
    bool _orderEndPrimed;

    /// <summary>A goal met since the last snapshot: HALE-9's card says it, or a toast, once, while the card has trouble or a lesson on it (the game does not
    /// slow or pause for it). A loaded game's goals met before are not news.</summary>
    void SayGoalsMet(ColonySnapshot s)
    {
        if (s.Earth is not { } e) return;
        bool first = _goalsSeen == null;
        _goalsSeen ??= new HashSet<string>(StringComparer.Ordinal);
        foreach (var g in e.Goals)
        {
            if (g.State != GoalState.Met || !_goalsSeen.Add(g.Id) || first) continue;
            if (_hud.Hale.Card.Kind == CardKind.Trouble || _hud.Hale.Talk != null) Said?.Invoke(Deck.GoalPaid(s, g));   // else his card says it
        }
    }
    HashSet<string>? _goalsSeen;

    /// <summary>A deposit found since the last snapshot is said in the toast, once; on the first snapshot the scouting how-to instead.</summary>
    void SayFinds(ColonySnapshot s)
    {
        if (_opening is { Playing: true }) return;   // it waits for the first shot to end
        if (s.Scout is not { } fog || _thumbOnly) return;   // a card picture says nothing
        if (_findsSeen == null)
        {
            _findsSeen = fog.Found.Select(f => f.Index).ToHashSet();
            _tellScouting = _findsSeen.Count == 0;
            _tellFrom = Time.GetTicksMsec() + 3000;   // the first lesson is up by then
            return;
        }
        if (_tellScouting && !_hud.Lesson.Visible && Time.GetTicksMsec() > _tellFrom)   // after HALE-9's lessons, not over them
        {
            _tellScouting = false;
            Said?.Invoke($"The amber tags: {_host.World.Scout.Hints.Count} spots that might hold ice. Right-click a colonist onto one and they survey it");
        }
        SayIce(s, fog);
        if (_rocksSeen >= 0 && fog.DarkRocks > _rocksSeen) Said?.Invoke(Deck.OnlyRock);
        _rocksSeen = fog.DarkRocks;
        foreach (var f in fog.Found)
            if (_findsSeen.Add(f.Index))
                Said?.Invoke(Deck.IceNews(f, _scout.RichName(f.Index)));
    }
    HashSet<int>? _findsSeen; int _rocksSeen = -1;

    /// <summary>What came of the people sent to the ice: the sample is in, there is nothing there, or they left before it was done.</summary>
    void SayIce(ColonySnapshot s, ScoutSnap fog)
    {
        // what they were at when last looked at, and what has become of it
        foreach (var (id, (who, share)) in _iceOut.GroupBy(x => _scout.Now(x.Key, fog)).Select(g => (g.Key, g.MaxBy(x => x.Value.Share).Value)))   // an orbit's circle and the find in it are one spot: said once
        {
            if (_scout.Spot(id, fog) is not { } now) continue;
            if (now.Dry) Said?.Invoke(Deck.IceRock);
            else if (now.Find is { Core: not IceCoreStage.None } up) { _coreSeen.Add(up.Index); Said?.Invoke(Deck.IceCoreUp(s, _data, up)); }
            else if (now.Find is { ByRadar: false } f) { if (_findsSeen!.Contains(f.Index)) Said?.Invoke(Deck.IceProved(f, _data)); }   // else it is news of its own (SayFinds)
            else if (share is >= 0 and < 0.9 && now.Find is not { HolesWanted: > 0 } && Deck.IceGoers(s, now).Count == 0 && s.Colonists[who] is { LastOrder: not { Why: OrderEndWhy.Stopped } } c) Said?.Invoke(Deck.IceEmptyHanded(c.Name));
        }
        // the lab has looked at it
        foreach (var f in fog.Found)
            if (f.Core != IceCoreStage.None) _coreSeen.Add(f.Index);
            else if (!f.ByRadar && _coreSeen.Remove(f.Index)) Said?.Invoke(Deck.IceProved(f, _data));
        foreach (var f in fog.Found)
        {
            if (f.Bores.Count == 0) continue;
            if (_boresSeen.TryGetValue(f.Index, out int n) && n < f.Bores.Count) Said?.Invoke(Deck.BoreToast(f));
            _boresSeen[f.Index] = f.Bores.Count;
        }
        _iceOut.Clear();
        foreach (var c in s.Colonists)
            if (c is { Alive: true, ToSpot: true, OrderAt: { } o } && _scout.OpenNear(o.X, o.Y, fog.CoreReachM) is { } id && (!_iceOut.TryGetValue(id, out var had) || c.SurveyShare > had.Share)) _iceOut[id] = (c.Index, c.SurveyShare);
        _scout.Working(_iceOut);
    }
    readonly HashSet<int> _coreSeen = new();
    readonly Dictionary<int, int> _boresSeen = new() ;
    readonly Dictionary<string, (int Who, double Share)> _iceOut = new(StringComparer.Ordinal);
    bool _tellScouting;
    ulong _tellFrom;
    long _ordersShown;

    /// <summary>The live orders of the picked colonists, drawn: a dashed line from each to where it points, a ring on a "go here" spot.</summary>
    void ShowOrders(ColonySnapshot s, double now)
    {
        _orderLines.Clear(); _spotCrew.Clear();
        float floorY = _buildings.IndoorFloorY;
        foreach (int i in SelectedCrew(s))
        {
            var c = s.Colonists[i];
            if (c.OrderAt is not { } at) continue;
            var p = CrewLayer.Place(c, now, floorY).Origin;
            // the way they will walk: round the buildings on the leg they are on (its corners still ahead), then on to the order's point
            float up = (c.Outside ? 0 : floorY) + 0.1f;
            Vector3 On(double x, double y) => new((float)x, OnLand.At(x, y) + up, (float)-y);
            var from = On(p.X, -p.Z);
            if (c.Via is { } via && now < c.T1)
            {
                for (int k = c.NextCorner(now); k < via.Length / 2; k++)
                {
                    var corner = On(via[2 * k], via[2 * k + 1]);
                    _orderLines.Add((from, corner));
                    from = corner;
                }
                var end = On(c.X1, c.Y1);
                _orderLines.Add((from, end));
                from = end;
            }
            _orderLines.Add((from, On(at.X, at.Y)));
            if (c.ToSpot) _spotCrew.Add(i);
        }
        _marks.Orders(_orderLines, s.Colonists, _spotCrew, now, floorY);
        _marks.Animate();
    }

    void ShowHover(ColonySnapshot s, double now)
    {
        CrewMemberSnap? c = _hoverCrew >= 0 && _hoverCrew < s.Colonists.Count && $"crew:{_hoverCrew}" != _selected && !(_group?.Contains(_hoverCrew) ?? false) ? s.Colonists[_hoverCrew] : null;
        BuildingSnap? b = c == null && _hoverBuilding != null && _hoverBuilding != _selected ? s.Buildings.FirstOrDefault(x => x.Id == _hoverBuilding) : null;
        string? tag = c != null ? Deck.HoverTag(s, c) : b != null ? Deck.HoverTag(s, b) : null;
        // a picked vehicle standing on its pad already has its name there: the pad says nothing more
        if (b != null && PickedVehicle is { } vid && s.Vehicles.Any(v => v.Id == vid && b.Box.Holds(v.X, v.Y))) tag = null;
        if (b != null && _overlay != null && _tags.TryGetValue(b.Id, out var said) && !said.Chip) tag = null;   // the overlay's own label already names it
        _marks.Hover(c, b, b != null ? _buildings.HeightOfKind(b.Kind) : 0, tag, now, _buildings.IndoorFloorY);
    }

    // ---- --walk-probe: the right-click hop check. Every few seconds the first colonist walking outside gets a "go here" off to their side, given
    // the way a right click gives it; every frame logs where they were drawn, so a hop backwards or a slow turn shows in numbers
    // (a screenshot cannot catch either). Log: user://walk-probe.csv, plus a summary line per order on the console.
    System.IO.StreamWriter? _probeLog;
    int _probeWho = -1, _probeOrders;
    double _probeAtWall = 3, _probeSentWall = -1, _probeTurnMs = -1, _probeBackM;
    Vector3 _probeLast;
    (double X, double Y) _probeDest;
    double _probeOldT0;

    void WalkProbe(ColonySnapshot s, double now)
    {
        double wall = Time.GetTicksMsec() / 1000.0;
        _probeLog ??= new System.IO.StreamWriter(ProjectSettings.GlobalizePath("user://walk-probe.csv")) { AutoFlush = true };
        if (_probeWho >= 0 && _probeWho < _crew.Drawn.Length)
        {
            var p = _crew.Drawn[_probeWho];
            var step = p - _probeLast;
            var (hx, hy) = s.Colonists[_probeWho].Heading(CrewLayer.WalkTime(s.Colonists[_probeWho], now));
            // the first frame drawn on the new walk (the route may set off round a building, not straight at the spot)
            if (_probeSentWall >= 0 && _probeTurnMs < 0 && s.Colonists[_probeWho].T0 != _probeOldT0) _probeTurnMs = (wall - _probeSentWall) * 1000;
            // a step against the way they were walking last frame, while the order is fresh
            if (_probeSentWall >= 0 && wall - _probeSentWall < 2) _probeBackM = Math.Max(_probeBackM, -(step.X * _probeHeadX + -step.Z * _probeHeadY));
            _probeHeadX = hx; _probeHeadY = hy;
            double hl = Math.Sqrt(hx * hx + hy * hy); if (hl > 1e-9) { _probeHeadX /= hl; _probeHeadY /= hl; }
            _probeLog.WriteLine(FormattableString.Invariant($"{wall:F3},{now:F2},{_probeWho},{p.X:F3},{-p.Z:F3},{step.Length():F3},{(_probeFresh ? "order" : "")}"));
            _probeLast = p; _probeFresh = false;
        }
        if (wall < _probeAtWall) return;
        _probeAtWall = wall + 4;
        if (_probeSentWall >= 0)
        {
            string line = FormattableString.Invariant($"walk-probe: order {_probeOrders} to colonist {_probeWho}: new walk drawn after {_probeTurnMs:F0} ms, biggest step backwards {_probeBackM:F2} m");
            GD.Print(line); _probeLog.WriteLine("# " + line);
        }
        _probeSentWall = -1;
        if (_probeOrders >= 6) { GetTree().Quit(); return; }
        int who = -1;
        for (int i = 0; i < s.Colonists.Count; i++) { var c = s.Colonists[i]; if (c.Alive && c.Outside && c.T1 > now + 20) { who = i; break; } }
        if (who < 0) return;
        var cc = s.Colonists[who];
        double at = CrewLayer.WalkTime(cc, now);
        var (px, py) = cc.At(at);
        var (dx, dy) = cc.Heading(at);
        double l = Math.Sqrt(dx * dx + dy * dy); if (l < 1e-9) { dx = 1; dy = 0; l = 1; }
        _probeDest = (px - dy / l * 10 - dx / l * 5, py + dx / l * 10 - dy / l * 5);   // to their side and a little back: a sharp turn
        _probeOldT0 = cc.T0;
        _probeWho = who; _probeLast = _crew.Drawn[who]; _probeSentWall = wall; _probeTurnMs = -1; _probeBackM = 0; _probeOrders++; _probeFresh = true;
        _live.Order(new GoOrder(who, _probeDest.X, _probeDest.Y, at));
    }
    double _probeHeadX, _probeHeadY;
    bool _probeFresh;

    /// <summary>A right click with crew picked: the order Advice previews for the target under the mouse (Deck.Intent), sent to Plan for
    /// each of them; a green ring where it landed. A refusal is said, with a red ring, and nothing is sent.</summary>
    void OrderAt(Vector2 screen)
    {
        var (s, now) = _live.Now;
        var crew = SelectedCrew(s);
        if (crew.Count == 0 && PickedVehicle is { } vid && s.Vehicles.FirstOrDefault(x => x.Id == vid) is { } veh && GroundAt(screen) is { } spot)
        {
            // a right click with a vehicle picked: drive there and wait (a crew member takes the seat first); the route tool is the normal way
            _live.Order(new VehicleGoOrder(veh.Id, spot.X, spot.Y));
            Said?.Invoke(veh.HasSeat && !veh.Aboard ? $"{veh.Name}: drive there (your order) · {(veh.WaitsForNext ? "it leaves at first light" : "a driver walks out first")}" : $"{veh.Name}: drive there (your order)");
            _marks.Ping(spot.X, spot.Y, 2f, ok: true);
            _hudDirty = true;
            return;
        }
        if (crew.Count == 0 && IcePicked && s.Scout is { } fog && _scout.Spot(_selected!, fog) is { Find: { ByRadar: true, HolesWanted: > 0 } ice } && GroundAt(screen) is { } aim)
        {
            // the ice's own card is open: the next holes go round this spot
            if ((aim.X - ice.X) * (aim.X - ice.X) + (aim.Y - ice.Y) * (aim.Y - ice.Y) > ice.RadiusM * ice.RadiusM) { Said?.Invoke(ice.Sand ? "That is outside the dark patch" : "That is outside the ice"); return; }
            _live.Order(new IceAimOrder(ice.Index, aim.X, aim.Y) { Sand = ice.Sand });
            if (s.HuntFor(ice) == null) _live.Order(new IceHuntOrder(ice.Index, false, true) { Sand = ice.Sand });
            Said?.Invoke("The next holes go here. " + Deck.HuntToast(s, _data, true, s.HuntFor(ice) is { Keep: true }, ice.Index).Split(". Click")[0]);
            _marks.Ping(aim.X, aim.Y, 2f, ok: true);
            _hudDirty = true;
            return;
        }
        if (crew.Count == 0) return;
        if (CrewAt(screen) >= 0) return;   // over a colonist: no order (a left click picks them)
        var hit = BuildingAt(screen, s);
        var tag = TagAt(s, hit, screen);
        if (tag != null) hit = null;
        if ((tag != null ? (tag.X, tag.Y) : GroundAt(screen)) is not { } ground) return;
        var who = crew.Select(i => s.Colonists[i]).ToList();
        var intent = CrewIntent(s, who, hit, tag);
        float r = hit != null ? (float)Math.Max(hit.HalfX, hit.HalfY) + 0.6f : 1.1f;
        double px = hit?.X ?? ground.X, py = hit?.Y ?? ground.Y;
        if (!intent.Ok) { Said?.Invoke(intent.Words); _marks.Ping(px, py, r, ok: false); return; }
        if (intent.Take > 0) { crew = crew.Take(intent.Take).ToList(); who = who.Take(intent.Take).ToList(); }
        for (int k = 0; k < crew.Count; k++)
        {
            int i = crew[k];
            // the moment on their walk they were drawn at: the order is taken there, so they turn where they stand on screen, this frame
            double at = CrewLayer.WalkTime(s.Colonists[i], now);
            switch (intent.Verb)
            {
                case OrderVerb.GoSpot:
                    // a group spreads round the spot (a ring of 0.9 m spacing), so they do not all stand on one point
                    double ang = k * 2.39996, rad = k == 0 ? 0 : 0.9 * Math.Sqrt(k);
                    _live.Order(new GoOrder(i, ground.X + Math.Cos(ang) * rad, ground.Y + Math.Sin(ang) * rad, at));
                    break;
                case OrderVerb.Rest: _live.Order(new RestOrder(i, at)); break;
                case OrderVerb.Work:
                case OrderVerb.Site:
                    GiveSeat(s.Colonists[i], hit!, at, now: true);
                    break;
                default: _live.Order(new CrewOrder(i, hit!.Id, at)); break;
            }
        }
        Said?.Invoke(Deck.Ordered(who, intent));
        _marks.Ping(px, py, r, ok: true);
        _hudDirty = true;
    }

    /// <summary>What a worker number is set for: the building, or while it is one its site.</summary>
    static string StaffAt(BuildingSnap b) => b.Work != null ? ColonyPlan.SiteMark + b.Id : b.Id;

    /// <summary>A place of their own at a plant or on a building site, from a click on the panel or a right click on the building. now, or with an order of theirs running: they drop what they are at and go there this moment.</summary>
    void GiveSeat(CrewMemberSnap c, BuildingSnap place, double at = double.NaN, bool now = false)
    {
        _live.Order(place.Work != null ? new SiteSeatOrder(c.Index, place.Id) : new SeatOrder(c.Index, place.Id));
        if (now || c.ByYou || c.OrderWaiting || c.OrderForId != null) _live.Order(new CrewOrder(c.Index, place.Id, double.IsNaN(at) ? CrewLayer.WalkTime(c, _live.TimeNowS) : at));
        if (!now) Said?.Invoke(place.Work is { Down: false } ? $"{c.Name} builds {place.Name} until it stands" + (place.Staff < 0 ? ", and nobody else. Open another place for more hands" : "") : $"{c.Name} works at {place.Name} from now on");
    }

    string? PickedVehicle => _selected != null && _selected.StartsWith("veh:", StringComparison.Ordinal) ? _selected[4..] : null;

    /// <summary>The building whose footprint (a little margin round it) holds the ground point under the mouse; the smallest if several.</summary>
    BuildingSnap? BuildingAt(Vector2 screen, ColonySnapshot s)
    {
        if (OnLand.Hit(_rig.Camera, screen) is not { } g) return null;
        double x = g.X, y = -g.Z;
        BuildingSnap? hit = null;
        foreach (var b in s.Buildings)
            if (b.Box.Holds(x, y, 0.6) && (hit == null || b.Box.Hx * b.Box.Hy < hit.Box.Hx * hit.Box.Hy)) hit = b;
        return hit;
    }

    void Pick(Vector2 screen)
    {
        var s = _live.Latest;
        // colonists first: the nearest one on screen to the click (CrewAt: through the ground grid)
        int best = CrewAt(screen);
        if (best >= 0 && Input.IsKeyPressed(Key.Shift))
        {
            // Shift: this colonist in or out of the picked ones (the old game's shift click)
            var had = SelectedCrew(s);
            if (!had.Remove(best)) had.Add(best);
            had.Sort();
            _moreOpen = false;
            if (had.Count == 1) Select($"crew:{had[0]}");
            else { _selected = null; _group = had.Count > 1 ? had : null; _hudDirty = true; }
            return;
        }
        if (best >= 0) { _group = null; Select($"crew:{best}"); return; }
        if (_scout.Tags.OnPlate && _scout.HoveredId is { } tag) { _group = null; Select(tag); return; }   // its tag, drawn over whatever stands behind it
        if (OnLand.Hit(_rig.Camera, screen) is not { } g) return;
        // a vehicle, a lander (within its legs), then the building there
        if (VehicleLayer.At(s, _live.TimeNowS, g.X, -g.Z) is { } veh) { Select($"veh:{veh.Id}"); return; }
        if (SiteLayer.At(s, g.X, -g.Z) is { } known) { Select($"site:{known.Id}"); return; }
        if (ShipLayer.At(s, g.X, -g.Z) is { } ship) { Select($"ship:{ship.Index}"); return; }
        if (_ships.DropUnder(g.X, -g.Z) is var drop and >= 0) { Select($"drop:{drop}"); return; }
        var hit = BuildingAt(screen, s);
        bool more = Input.IsKeyPressed(Key.Shift);
        if (hit != null && _double) { PickAlike(s, hit, toggle: false, more); return; }   // all of its kind on the screen; Shift: with those picked
        if (hit != null && more && _group == null && PickedBuilding(s) != null) { PickAlso(s, hit); return; }
        _group = null;
        if (hit != null) Select(hit.Id);
        else if (!more && _scout.HoveredId is { } ice && (ice != _selected || _double)) Select(ice);   // the dot of an ice spot with no room for its tag; once more, and nothing is picked. Bare ground picks nothing
        else { _selected = null; _moreOpen = false; _hudDirty = true; }
    }

    void Select(string id)
    {
        if (id != _selected) SoundDesk.Current?.Ui("click", 0.5f);
        _selected = id;
        _group = null; _alike = null; _goHere = false;
        _tabOverOn = false;   // a click on a thing opens its card, even when it was the one still picked under a tab
        _hudDirty = true;
    }

    static readonly int[] NoCrew = Array.Empty<int>();
    readonly int[] _one = new int[1];

    /// <summary>The selection on the ground: a ring under each picked colonist, a band round a picked building, a frame under a lander.</summary>
    void PlaceMarker(ColonySnapshot s, double now)
    {
        _marker.Visible = false; _nameTag.Visible = false;
        if (Alike == null) _alikeBands = null;
        else if (_alikeBands == null || _alikeLayout != s.LayoutVersion || _alikeShown != Alike) (_alikeBands, _alikeLayout, _alikeShown) = (PickedBuildings(s), s.LayoutVersion, Alike);
        _marks.Alike(_alikeBands);
        float floorY = _buildings.IndoorFloorY;
        if (_group != null && _group.Count > 0)
        {
            // a box of crew: a ring under each, the count over the first
            _marks.Crew(s.Colonists, _group, now, floorY);
            _marks.Building(null);
            var g0 = CrewLayer.Place(s.Colonists[Math.Min(_group[0], s.Colonists.Count - 1)], now, floorY).Origin;
            _nameTag.Visible = true;
            _nameTag.Text = $"{_group.Count} colonists";
            _nameTag.Position = g0 + new Vector3(0, 2.2f, 0);
            return;
        }
        if (_selected != null && _selected.StartsWith("crew:", StringComparison.Ordinal))
        {
            int i = int.Parse(_selected[5..], Inv);
            _marks.Building(null);
            if (i < 0 || i >= s.Colonists.Count) { _marks.Crew(s.Colonists, NoCrew, now, floorY); return; }
            _one[0] = i;
            _marks.Crew(s.Colonists, _one, now, floorY);
            var p = CrewLayer.Place(s.Colonists[i], now, floorY).Origin;
            _nameTag.Visible = true;
            _nameTag.Text = s.Colonists[i].Name;
            _nameTag.Position = p + new Vector3(0, 2.2f, 0);
            return;
        }
        _marks.Crew(s.Colonists, NoCrew, now, floorY);
        if (_selected == null || _selected.StartsWith(ScoutLayer.Ice, StringComparison.Ordinal)) { _marks.Building(null); return; }   // an ice spot: its own outline (ScoutLayer)
        if (_selected.StartsWith("veh:", StringComparison.Ordinal))
        {
            _marks.Building(null);
            if (s.Vehicles.FirstOrDefault(x => x.Id == _selected[4..]) is not { } veh) return;
            _marker.Visible = true;
            var at = VehicleLayer.WorldOf(veh, now);
            _marker.Transform = new Transform3D(at.Basis * Basis.FromScale(new Vector3((float)veh.LengthM / 2 + 0.6f, 1, (float)veh.WidthM / 2 + 0.6f)), at.Origin + new Vector3(0, 0.05f, 0));
            _nameTag.Visible = true;
            _nameTag.Text = veh.Name;
            _nameTag.Position = at.Origin + new Vector3(0, 3f, 0);
            return;
        }
        if (_selected.StartsWith("site:", StringComparison.Ordinal))
        {
            _marks.Building(null);
            if (s.Sites.FirstOrDefault(x => x.Id == _selected[5..]) is not { } known) return;
            _marker.Visible = true;
            _marker.Transform = new Transform3D(SiteLayer.Lie(known.X, known.Y) * Basis.FromScale(new Vector3(5.5f, 1, 5.5f)), SiteLayer.WorldOf(known) + new Vector3(0, 0.3f, 0));
            return;
        }
        if (_selected.StartsWith("drop:", StringComparison.Ordinal))
        {
            _marks.Building(null);
            if (_ships.DropFoot(int.Parse(_selected[5..], Inv)) is not { } foot) return;
            _marker.Visible = true;
            _marker.Transform = new Transform3D(Basis.FromScale(new Vector3(1.5f, 1, 1.5f)), new Vector3((float)foot.X, OnLand.At(foot.X, foot.Y) + 0.05f, (float)-foot.Y));
            return;
        }
        if (_selected.StartsWith("ship:", StringComparison.Ordinal))
        {
            _marks.Building(null);
            int i = int.Parse(_selected[5..], Inv);
            if (s.Earth?.Ships.FirstOrDefault(x => x.Index == i) is not { } sh || !(sh.State == ShipState.Down || sh.CargoDown)) return;
            _marker.Visible = true;
            _marker.Transform = new Transform3D(Basis.FromScale(new Vector3(5.5f, 1, 5.5f)), new Vector3((float)sh.X, OnLand.At(sh.X, sh.Y) + 0.05f, (float)-sh.Y));
            return;
        }
        _marks.Building(s.Buildings.FirstOrDefault(x => x.Id == _selected));
    }

    /// <summary>A unit square frame on the ground (scaled to the selection), unshaded so it reads at night.</summary>
    static Node3D Marker(Color colour)
    {
        var n = new Node3D();
        var mat = new StandardMaterial3D { AlbedoColor = colour, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        foreach (var (pos, size) in new[] { (new Vector3(0, 0, -1), new Vector3(2.04f, 0.04f, 0.06f)), (new Vector3(0, 0, 1), new Vector3(2.04f, 0.04f, 0.06f)),
                                             (new Vector3(-1, 0, 0), new Vector3(0.06f, 0.04f, 2.04f)), (new Vector3(1, 0, 0), new Vector3(0.06f, 0.04f, 2.04f)) })
            n.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, Position = pos, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        return n;
    }

    static Rect2 Bounds(ColonySnapshot s)
    {
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        foreach (var b in s.Buildings)
        {
            x0 = Mathf.Min(x0, (float)(b.X - b.HalfX)); x1 = Mathf.Max(x1, (float)(b.X + b.HalfX));
            y0 = Mathf.Min(y0, (float)(b.Y - b.HalfY)); y1 = Mathf.Max(y1, (float)(b.Y + b.HalfY));
        }
        return new Rect2(x0, y0, x1 - x0, y1 - y0);
    }

    public override void _ExitTree() { _watchdog?.Dispose(); _live?.Dispose(); _printsKept.Wait(PrintsWaitMs); if (ReferenceEquals(LockLayer.Current, _locks)) LockLayer.Current = null; }
}

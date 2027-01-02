using System.Diagnostics;
using MarsColony.Data;
using MarsColony.Forecast;
using MarsColony.Plan;
using MarsColony.Sim;
using MarsColony.Snapshot;
using MarsColony.World;

namespace MarsColony.Host;

/// <summary>What one save cost: bytes on disk, ms to copy the colony (on the caller's thread) and ms to write it (any thread).</summary>
public readonly record struct SaveCost(long Bytes, double CopyMs, double WriteMs);

/// <summary>The one door to a running colony. Takes orders, steps time, hands out snapshots, saves and loads. Exposes no sim types.</summary>
public sealed class ColonyHost
{
    readonly Colony _colony;
    readonly string _scenarioFile;   // the file name in data/scenarios, written into saves
    readonly int _crewTarget;
    readonly List<CheckAsk> _asks = new();                               // scratch
    readonly List<(CheckAsk Ask, Task<VerdictOrder> Answer)> _checks = new(); // Earth is thinking: the copies running now

    public GameData Data { get; }
    public ScenarioDef Scenario { get; }

    ColonyHost(GameData data, ScenarioDef scenario, Colony colony, string scenarioFile, int crewTarget)
    {
        Data = data; Scenario = scenario; _colony = colony; _scenarioFile = scenarioFile; _crewTarget = crewTarget;
    }

    /// <summary>Loads data/ and a scenario. crew > 0 copies the scenario's sites until that many colonists have homes. seed: the map's
    /// (World layer); null takes data/world.json's default_seed, so headless runs and benches repeat. A new game passes a random one.</summary>
    public static ColonyHost Load(string dataDir, string scenarioPath, int crew = 0, ulong? seed = null, bool techOpen = false)
    {
        var scen = Loader.LoadScenario(scenarioPath);
        var data = Loader.Load(dataDir, scen.OldRooms, scen.OldDiggers);
        Colony.CheckUpgradeHeat(data);
        if (techOpen) scen.TechOpen = true;   // every tech map node open (a check of something else than the map)
        return new ColonyHost(data, scen, Colony.Create(data, scen, crew, seed), Path.GetFileName(scenarioPath), crew);
    }

    /// <summary>The map (World layer): baked once from the seed, never changed. The view draws it; nothing here writes it.</summary>
    public WorldMap World => _colony.World;
    public ulong WorldSeed => _colony.WorldSeed;

    /// <summary>A player's order into the plan. A bump that would move nothing (homes stand right under life support, which is locked on top) is not taken.</summary>
    public void Order(Order order)
    {
        if (order is BumpOrder b && (order = b with { Delta = _colony.BumpStep(b.BuildingId, b.Delta) }) is BumpOrder { Delta: 0 }) return;
        _colony.Plan.Give(order);
        if (order is BumpOrder or PowerModeOrder) _colony.PowerTurned();
    }

    /// <summary>Applies the orders given so far without stepping (paused: a placed site shows at once; the run is the same as taking them next tick).
    /// atS: the sim time the player gave them at, between this tick and the next (the view's clock): a colonist's order is taken then, their
    /// walk cut where they stood at that moment. Left out, an order waits for the colonist's think at the tick's end.</summary>
    public void ApplyOrders(double atS = double.NaN) => _colony.TakeOrdersNow(atS);

    /// <summary>The solver's own rules on `count` random problems from a seed on (Sim/SolverCheck.cs): the runner's --check-solver.</summary>
    public static bool CheckSolver(ulong seed, int count, Action<string> say) => SolverCheck.Run(seed, count, say);

    /// <summary>Would a building of this kind fit here? The same clearance rule the sim applies to a PlaceOrder (data/ HEADER rings and ports).</summary>
    public PlaceCheck CheckPlace(string kind, double x, double y, double rot) => CheckPlace(Data, Snapshot(), kind, x, y, rot, World);

    /// <summary>The same check against a snapshot (the view's ghost: it holds a snapshot, not the colony), then the map's word on the ground.</summary>
    public static PlaceCheck CheckPlace(GameData data, ColonySnapshot s, string kind, double x, double y, double rot, WorldMap? world = null, string? without = null)
    {
        var stand = Stand(s);
        if (without != null) stand = stand.Where(f => f.Id != without).ToList();   // a site on its way to another spot leaves its own free
        var c = Placement.Check(data, kind, x, y, rot, stand, s.Ground);
        if (!c.Ok || world == null) return c;
        var found = s.Scout?.Found;
        return Colony.TerrainCheck(data, LandOf(s, world), kind, x, y, rot, stand, found == null ? null : k => found.Any(f => f.Index == k));
    }

    /// <summary>The ground as a snapshot's colony has levelled it (World/Land.cs), kept while the layout stays the same.</summary>
    public static Land LandOf(ColonySnapshot s, WorldMap world)
    {
        lock (_landGate)
        {
            if (_land is { } l && l.Map == world && _landVersion == s.LayoutVersion) return l;
            _landVersion = s.LayoutVersion;
            return _land = new Land(world, s.OldPads.Concat(s.Buildings.Select(b => LevelPad.Under(b.Box, b.Z))));
        }
    }
    static readonly object _landGate = new();
    static Land? _land;
    static int _landVersion;

    /// <summary>A ghost near a port snaps onto it (an airlock onto the base): the centre and turn that dock it, or null if none is near.</summary>
    public static List<(double X, double Y, double PortX, double PortY)> FreeDocks(GameData data, ColonySnapshot s, string kind, double rot)
        => Placement.FreeDocks(data, kind, rot, Stand(s));

    /// <summary>The same spots and those that fail, each with its check: the hatches to mark green, and grey with the reason.</summary>
    public static List<(double X, double Y, double PortX, double PortY, PlaceCheck Check)> DockChecks(GameData data, ColonySnapshot s, string kind, double rot)
        => Placement.DockChecks(data, kind, rot, Stand(s));

    /// <summary>The rooms a room here would leave without a wall to the outside (Placement.BoxedIn).</summary>
    public static List<Footprint> BoxedIn(GameData data, ColonySnapshot s, string kind, double x, double y, double rot) => Placement.BoxedIn(data, kind, x, y, rot, Stand(s));

    /// <summary>The home whose view from its windows a building here would shut in: its name, the share open now and then. Null when it leaves every home open enough.</summary>
    public static (string Home, double Now, double Then)? ViewTaken(GameData data, ColonySnapshot s, string kind, double x, double y, double rot)
    {
        if (!data.Buildings.TryGetValue(kind, out var def) || def.Low || def.Upgrades != null) return null;
        List<Footprint>? all = null;
        (string, double, double)? worst = null; double drop = 0.02;
        double range = data.People.Num("view_range_m") + Math.Max(def.FootprintW, def.FootprintD);
        for (int i = 0; i < s.Buildings.Count; i++)
        {
            var b = s.Buildings[i];
            if (double.IsNaN(b.ViewOpen) || Math.Abs(b.X - x) > range + b.HalfX || Math.Abs(b.Y - y) > range + b.HalfY) continue;
            if (all == null) { all = s.Buildings.Select(o => new Footprint(o.Id, o.Kind, o.X, o.Y, o.RotDeg)).ToList(); all.Add(new Footprint("new", kind, x, y, rot)); }
            double then = Outlook.Open(data, all, i);
            if (Outlook.ShutIn(data, then) > 0 && b.ViewOpen - then > drop) { drop = b.ViewOpen - then; worst = (b.Name, b.ViewOpen, then); }
        }
        return worst;
    }

    /// <summary>An upgrade snaps onto the nearest building it improves: where that stands and its turn, or null if none is near.</summary>
    public static (double X, double Y, double Rot)? SnapToUpgrade(GameData data, ColonySnapshot s, string kind, double x, double y, double withinM)
        => Placement.UpgradeSpot(data, kind, x, y, Stand(s), withinM) is { } f ? (f.X, f.Y, f.Rot) : null;

    public static (double X, double Y)? SnapToDock(GameData data, ColonySnapshot s, string kind, double x, double y, double rot, double withinM)
        => Placement.SnapToDock(data, kind, x, y, rot, Stand(s), withinM);

    /// <summary>A panel near a row falls into line with it: the next spot of the row, or null if none is near.</summary>
    public static (double X, double Y)? SnapToRow(GameData data, ColonySnapshot s, string kind, double x, double y, double rot, double withinM)
        => Placement.SnapToRow(data, kind, x, y, rot, Stand(s), withinM);

    /// <summary>How an outdoor building stands here by itself: in line with a near neighbour (Placement.LineUp), else facing the base's middle
    /// (its first room); null when neither has a say.</summary>
    public static (double X, double Y, double Rot)? LineUp(GameData data, ColonySnapshot s, string kind, double x, double y, double rot, TurnRules by)
    {
        if (Placement.LineUp(data, kind, x, y, rot, Stand(s), by.ReachM, by.SlideM) is { } beside) return beside;
        if (by.FaceM <= 0) return null;
        BuildingSnap? home = null; double best = double.MaxValue;
        foreach (var b in s.Buildings)   // the first room of the nearest site
            if (b.Indoor && b.Lock == null && (home == null || b.Site != home.Site) && (b.X - x) * (b.X - x) + (b.Y - y) * (b.Y - y) is var d2 && d2 < best) (home, best) = (b, d2);
        return home != null && best >= by.FaceM * by.FaceM ? (x, y, Placement.Facing(x, y, home.X, home.Y, rot, by.StepDeg)) : null;
    }

    /// <summary>The turns worth trying for a room: each hatch of the base sets its own.</summary>
    public static IEnumerable<double> HatchTurns(GameData data, ColonySnapshot s, string kind) => Placement.HatchTurns(data, kind, Stand(s));

    /// <summary>What stands, for the placement rule: made once a snapshot, however often a ghost asks.</summary>
    static IReadOnlyList<Footprint> Stand(ColonySnapshot s)
    {
        if (_stand is { } had && ReferenceEquals(had.Of, s)) return had.All;
        var all = s.Buildings.Select(b => new Footprint(b.Id, b.Kind, b.X, b.Y, b.RotDeg) { Z = b.Z, Field = b.FieldOf }).ToArray();
        _stand = new Standing(s, all);
        return all;
    }
    sealed record Standing(ColonySnapshot Of, Footprint[] All);
    static Standing? _stand;   // swapped whole, never written into: any thread may ask

    public void Step(int ticks = 1)
    {
        for (int i = 0; i < ticks; i++)
        {
            AskEarth();
            _colony.Step();
        }
    }

    /// <summary>Earth's word (Sim/Checks.cs): starts the copies for the questions just asked on other threads, and gives the answers the coming
    /// step needs. A copy still running then is waited for: the answer never depends on how fast this machine is.</summary>
    void AskEarth()
    {
        _asks.Clear();
        _colony.ChecksWanted(_asks);
        foreach (var a in _asks)
            if (!_checks.Exists(c => c.Ask.Kind == a.Kind && c.Ask.Which == a.Which)) _checks.Add((a, Think(a)));
        for (int k = 0; k < _checks.Count;)
        {
            if (_checks[k].Ask.AnswerS > _colony.TimeS + _colony.TickS) { k++; continue; }
            _colony.Plan.Give(_checks[k].Answer.GetAwaiter().GetResult());
            _checks.RemoveAt(k);
        }
    }

    /// <summary>The copy is taken here, with the seats, the ship's crew or the child landed in it now; it runs on a pool thread.</summary>
    Task<VerdictOrder> Think(CheckAsk a)
    {
        double co2 = Data.Crew.Need("co2_danger_kpa"), cap = Data.Earth.CheckCrewSols;
        var job = a.Kind switch
        {
            CheckKind.Seats => Forecaster.PrepareSeats(_colony, a.Which, Data.Earth.SeatCheckSols, co2, cap),
            CheckKind.Landing => Forecaster.PrepareLanding(_colony, a.Which, Data.Earth.LandingCheckSols, co2, cap),
            _ => Forecaster.PrepareBirth(_colony, Data.People.Num("birth_check_sols"), co2, cap),
        };
        return Task.Run<VerdictOrder>(() =>
        {
            var (ok, why) = job();
            return a.Kind switch
            {
                CheckKind.Seats => new SeatVerdictOrder(a.Which, ok, why, a.AnswerS),
                CheckKind.Landing => new LandVerdictOrder(a.Which, ok, why, a.AnswerS),
                _ => new BirthVerdictOrder(ok, why, a.AnswerS),
            };
        });
    }

    /// <summary>A copy of the colony to save. The job puts the answers Earth is still thinking about into its plan (they wait there for their
    /// time), so a loaded colony hears the same word as one that never saved. It may wait for them: not for the sim thread.</summary>
    (Colony Copy, Action Settle) CopyToSave()
    {
        var copy = _colony.Clone();
        var open = _checks.Select(c => c.Answer).ToArray();
        return (copy, () => { foreach (var a in open) copy.Plan.Give(a.GetAwaiter().GetResult()); });
    }

    public ColonySnapshot Snapshot() => _colony.Snapshot();

    /// <summary>The route card: what a drawn route would cost vehicleId from where it stands now (length, time, battery left, back before dark).</summary>
    public RouteCostSnap RouteCost(string vehicleId, IReadOnlyList<(double X, double Y)> points) => RouteCost(Data, World, Snapshot(), vehicleId, points);

    /// <summary>The survey loop HALE-9's samples button and the Survey button send vehicleId on: three points round the
    /// nearest orbital hint not yet settled, within hints.json survey_reach_share of the vehicle's reach now (morning: tomorrow's, from first light). Null: none in reach. Off the
    /// sim tick, a pure function of a snapshot, the map and data.</summary>
    public static List<(double X, double Y)>? SurveyLoop(GameData data, WorldMap world, ColonySnapshot s, string vehicleId, bool morning = false)
    {
        if (s.Vehicles.FirstOrDefault(x => x.Id == vehicleId) is not { } v || s.Scout is not { } fog) return null;
        var h = data.Hints;
        var found = new HashSet<int>(fog.Found.Select(f => f.Index));
        var loop = world.Scout.SurveyLoop(fog.Surveyed, fog.Radar, found, v.X, v.Y, (morning ? Math.Min(v.DawnBatteryM, v.DawnDarkM) : Math.Min(v.ReachBatteryM, v.ReachDarkM)) * h.SurveyReachShare, h.SurveyDoneShare, h.SurveyRadarDoneShare);
        // the first drive of all goes over the icy patch beside the base on its way out, in a colony that landed with one
        if (loop != null && Array.TrueForAll(fog.Radar, x => x == 0) && s.Ground.Count > 0 && s.Ground.MinBy(g => (g.X - v.X) * (g.X - v.X) + (g.Y - v.Y) * (g.Y - v.Y)) is { Id: not null } near) loop.Insert(0, (near.X, near.Y));
        return loop;
    }

    /// <summary>The Survey button: the loop vehicleId goes round now, or, when it could not be back from any before dark, the one it goes round from first light
    /// (Cost.Morning), and what it costs. Null with none in reach either way. For a worker thread: it plans the drive.</summary>
    /// <param name="hint">Round this orbital hint; -1: the nearest not yet settled.</param>
    public static (List<(double X, double Y)> Loop, RouteCostSnap Cost)? Survey(GameData data, WorldMap world, ColonySnapshot s, string vehicleId, int hint = -1)
    {
        (List<(double X, double Y)> Loop, RouteCostSnap Cost)? Plan(bool morning)
            => (hint < 0 ? SurveyLoop(data, world, s, vehicleId, morning) : s.Scout is { } fog && s.Vehicles.FirstOrDefault(x => x.Id == vehicleId) is { } v ? world.Scout.LoopRound(hint, fog.Radar, v.X, v.Y) : null) is { } loop ? (loop, RouteCost(data, world, s, vehicleId, loop, morning)) : null;
        var now = Plan(false);
        return now is { Cost.Fits: true } || s.Vehicles.FirstOrDefault(x => x.Id == vehicleId) is not { Aboard: false } ? now
            : Plan(true) is { } then && (then.Cost.Fits || now == null) ? then : now;
    }

    /// <summary>Where vehicleId can drive, for the route tool's line: ground open to it at (x, y), or rocks, a rim, a slope or a building. For a worker thread
    /// the first time for a layout (it makes the driving map); the answer itself is one look in a grid.</summary>
    public static Func<double, double, bool>? CanDrive(GameData data, WorldMap world, ColonySnapshot s, string vehicleId)
        => s.Vehicles.FirstOrDefault(x => x.Id == vehicleId) is { } v && data.Vehicles.TryGetValue(v.Kind, out var def)
            && RouteMap(data, world, s, def.Drive.Need("max_slope_deg")) is var map ? (x, y) => map.CoarseOpen(map.CoarseCell(x, y)) : null;

    /// <summary>Why no survey loop is on offer: what is left out there and what else brings samples, so the words agree with the map's hints.</summary>
    public static string NoSurveyWords(GameData data, WorldMap world, ColonySnapshot s, string vehicleId)
    {
        if (s.Vehicles.FirstOrDefault(x => x.Id == vehicleId) is not { } v || s.Scout is not { } fog) return "No survey map yet";
        var h = data.Hints;
        var found = new HashSet<int>(fog.Found.Select(f => f.Index));
        double? Nearest(double reachM) => world.Scout.SurveyLoop(fog.Surveyed, fog.Radar, found, v.X, v.Y, reachM, h.SurveyDoneShare, h.SurveyRadarDoneShare) is { } l
            ? Math.Sqrt((l[0].X - v.X) * (l[0].X - v.X) + (l[0].Y - v.Y) * (l[0].Y - v.Y)) : null;
        if (Nearest(v.ReachBatteryM * h.SurveyReachShare) is { } today)
            return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"The next orbital hint is {today / 1000:0.0} km out: too far to be back before dark, even from first light");
        const string Dig = "a dig site's loads bring samples home too";
        return Nearest(double.MaxValue) is { } far
            ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Every orbital hint within a charge's drive is scanned; the next is {far / 1000:0.0} km out. Draw a route by hand (T), or build a dig site: {Dig}")
            : $"Every orbital hint on the map is scanned: {Dig}";
    }

    /// <summary>The route card from any thread (the view's, while the player drags): a pure function of a snapshot, the map and data. The
    /// driving map for the snapshot's layout is kept between calls while the layout stays the same.</summary>
    public static RouteCostSnap RouteCost(GameData data, WorldMap world, ColonySnapshot s, string vehicleId, IReadOnlyList<(double X, double Y)> points, bool morning = false)
    {
        var vs = s.Vehicles.FirstOrDefault(x => x.Id == vehicleId);
        if (vs == null || !data.Vehicles.TryGetValue(vs.Kind, out var def)) return RouteCostSnap.None;
        return Colony.RouteCost(data, LandOf(s, world), s, vehicleId, points, RouteMap(data, world, s, def.Drive.Need("max_slope_deg")), morning);
    }

    /// <summary>The runner's probe of the tracks (Sim/Shuttle.cs).</summary>
    public (List<DrivePath> Legs, List<TrackMark> Marks, List<double> PlanMs) Shuttle(ColonySnapshot s, IReadOnlyList<(double X, double Y)> goals, bool followed) => Colony.Shuttle(Data, LandOf(s, World), s, goals, followed);

    static DriveMap RouteMap(GameData data, WorldMap world, ColonySnapshot s, double slope)
    {
        DriveMap map;
        lock (_routeMaps)
        {
            var key = (s.LayoutVersion, slope);
            if (_routeMapsWorld != world || _routeMapsData != data) { _routeMaps.Clear(); _routeMapsWorld = world; _routeMapsData = data; }
            if (!_routeMaps.TryGetValue(key, out map!))
            {
                var before = _routeMaps.Values.FirstOrDefault(m => m.MaxSlopeDeg == slope);
                if (_routeMaps.Count > 4) _routeMaps.Clear();
                _routeMaps[key] = map = Colony.DriveMapFor(data, LandOf(s, world), s, slope, before);
            }
        }
        return map;
    }
    static readonly Dictionary<(int, double), DriveMap> _routeMaps = new();
    static WorldMap? _routeMapsWorld;
    static GameData? _routeMapsData;

    /// <summary>Runs the same tick ahead on a copy and reports the clocks. The colony itself does not move.</summary>
    public ForecastSnapshot Forecast(double horizonSols) => Forecaster.Prepare(_colony, horizonSols, Data.Crew.Need("co2_danger_kpa"), Data.Earth.SeatCheckSols, Data.Earth.CheckCrewSols)();

    /// <summary>Copies the colony now; the job runs the copy ahead on any thread and leaves the colony alone.</summary>
    public Func<ForecastSnapshot> PrepareForecast(double horizonSols) => Forecaster.Prepare(_colony, horizonSols, Data.Crew.Need("co2_danger_kpa"), Data.Earth.SeatCheckSols, Data.Earth.CheckCrewSols);

    /// <summary>Copies the colony now with these buildings switched off; the job runs that copy ahead (spine confirm horizon) on any thread.
    /// The confirm before taking down or switching off a power source quotes it.</summary>
    public Func<ForecastSnapshot> PrepareWithout(IReadOnlyList<string> buildingIds)
        => Forecaster.PrepareWithout(_colony, buildingIds, Data.Spine.ConfirmCheckSols, Data.Crew.Need("co2_danger_kpa"));

    /// <summary>A few sols ahead and no more (spine battery.modes look_sols), through a storm the crew know of: what a flip of the power switch comes to, while the long forecast still runs.</summary>
    public Func<ForecastSnapshot> PrepareLook()
    {
        double sols = Data.Spine.ModeLookSols;
        if (Snapshot().Storms.FirstOrDefault(x => x.Phase is StormPhase.Warned or StormPhase.Rising or StormPhase.Peak or StormPhase.Clearing) is { } st) sols = Math.Max(sols, st.EndSol + 1 - _colony.TimeS / _colony.SolS);
        return Forecaster.PrepareLook(_colony, sols, Data.Crew.Need("co2_danger_kpa"));
    }

    public long Tick => _colony.Tick;
    public double TimeS => _colony.TimeS;
    public double TickS => _colony.TickS;
    public double SolS => _colony.SolS;
    public double LocalHour => _colony.LocalHour;
    public int CrewCount => _colony.CrewCount;
    public long OddAmounts => _colony.OddAmounts;
    public int BuildingCount => _colony.BuildingCount;

    // ---- saves (generic: the Sim writes its own arrays, see src/Sim/Save.cs)

    /// <summary>Saves now, on this thread.</summary>
    public SaveCost Save(string path) => PrepareSave()(path);

    /// <summary>Copies the colony now (cheap: the forecast does the same every hour); the job writes the copy to a file on any
    /// thread, so a save never stalls the sim. The file is written beside its place and moved in whole: a crash mid-write
    /// leaves the old save.</summary>
    public Func<string, SaveCost> PrepareSave()
    {
        long t0 = Stopwatch.GetTimestamp();
        var (copy, settle) = CopyToSave();
        double copyMs = Ms(t0);
        string scenarioFile = _scenarioFile, scenarioName = Scenario.Name;
        int crewTarget = _crewTarget;
        return path =>
        {
            settle();
            long w0 = Stopwatch.GetTimestamp();
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            string temp = path + ".tmp";
            try
            {
                using (var fs = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16))
                {
                    copy.Save(fs, scenarioFile, scenarioName, crewTarget);
                    fs.Flush(flushToDisk: true);
                }
                File.Move(temp, path, overwrite: true);
            }
            catch
            {
                if (File.Exists(temp)) File.Delete(temp);
                throw;
            }
            return new SaveCost(new FileInfo(path).Length, copyMs, Ms(w0));
        };
    }

    /// <summary>What a save file holds, or why it cannot be loaded. Never throws.</summary>
    public static SaveInfo ReadInfo(string path)
    {
        try
        {
            using var fs = File.OpenRead(path);
            return Colony.ReadInfo(fs);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new SaveInfo { Format = 0, Problem = "The file cannot be read: " + e.Message };
        }
    }

    /// <summary>Loads a save: data/ and the save's scenario rebuild the colony's shape, the file fills in its state.
    /// Throws InvalidDataException with words for the player when the save does not fit.</summary>
    public static ColonyHost LoadSave(string dataDir, string savePath)
    {
        var info = ReadInfo(savePath);
        if (info.Problem != null) throw new InvalidDataException(info.Problem);
        string scenarioPath = Path.Combine(dataDir, "scenarios", info.Scenario);
        if (!File.Exists(scenarioPath)) throw new InvalidDataException($"Made with a scenario this game does not have ({info.Scenario}).");
        var scen = Loader.LoadScenario(scenarioPath);
        ColonyHost Read(bool oldRooms, bool oldDiggers)
        {
            var data = Loader.Load(dataDir, oldRooms, oldDiggers);
            Colony.CheckUpgradeHeat(data);
            using var fs = File.OpenRead(savePath);
            return new ColonyHost(data, scen, Colony.Load(data, scen, fs), info.Scenario, info.CrewTarget);
        }
        try
        {
            try { return Read(false, false); }
            catch (OldRoomsException old) { return Read(old.Rooms, old.Diggers); }   // its rooms stand as they were built, and new ones go up like them
        }
        catch (SaveException e) { throw new InvalidDataException(e.Message); }
    }

    /// <summary>Writes the colony to memory and reads it back into a new host: a save and a load without a file.</summary>
    public ColonyHost SaveAndReload()
    {
        using var ms = new MemoryStream();
        var (copy, settle) = CopyToSave();
        settle();
        copy.Save(ms, _scenarioFile, Scenario.Name, _crewTarget);
        ms.Position = 0;
        return new ColonyHost(Data, Scenario, Colony.Load(Data, Scenario, ms), _scenarioFile, _crewTarget);
    }

    /// <summary>The whole saved state as bytes (no time stamp): equal bytes, equal colonies.</summary>
    public byte[] StateBytes()
    {
        var (copy, settle) = CopyToSave();
        settle();
        return copy.StateBytes();
    }

    static double Ms(long t0) => (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
}

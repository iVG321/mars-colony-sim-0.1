using MarsColony.Snapshot;
using MarsColony.Data;
using MarsColony.Laws;
using MarsColony.Plan;
using MarsColony.Solver;

namespace MarsColony.Sim;

public sealed class LedgerException(string message) : Exception(message);

/// <summary>What a forecast watches, read from the state after a tick.</summary>
public readonly record struct Probe(double MinO2Kpa, double MaxCo2Kpa, double MinCleanWaterKg, double MinFoodKg, double MinBatteryFrac,
    double MinHomeK, double MaxHomeK, int Broken)
{
    /// <summary>Spares in all the colony's stores (kg), and what the commonest repair takes (kg): under that, the next such repair waits.</summary>
    public double SparesKg { get; init; }
    public double RepairKg { get; init; }
    /// <summary>Bit b set: a power demand in band b was cut this tick because the battery stood at band b's reserve floor
    /// (spine battery.reserve_floor), directly or as a min_load drop the floor caused.</summary>
    public int FloorBands { get; init; }
}

/// <summary>
/// Owns the colony's state as plain arrays (one owner per field) and runs the tick:
/// inputs -> solve -> apply -> observe (ARCHITECTURE.md section 3). Nothing runs outside a phase.
/// </summary>
/// <remarks>
/// Saves are generic (Save.cs): every instance field here and in the other parts of this class is written by name,
/// unless it is marked [NotSaved] (numbers from data, rebuilt from the model on load, and per-tick scratch).
/// A new state field needs nothing more; a field of a type the save cannot write fails the first save, loudly.
/// </remarks>
public sealed partial class Colony
{
    [NotSaved] internal Model M;
    [NotSaved] readonly SitePlan _sites;
    [field: NotSaved] public ColonyPlan Plan { get; private set; }

    // ---- state (copied by Clone)
    long _tick;
    double _time;
    /// <summary>This colony had to look for its first ice (scenario ice_hunt). One saved before that was a rule has its patch beside the base, and keeps it.</summary>
    [SaveMayLack] bool _iceHunt;
    /// <summary>How far out that ice lies at the least (m), as it was when the colony started. A save from before it: 0, and its ice stays where it was.</summary>
    [SaveMayLack] double _iceFromM;
    /// <summary>The newest round of starting buildings the land was drawn round (PlacedBuilding.Joined). A save from before it: 0.</summary>
    [SaveMayLack] int _landRound;
    /// <summary>Whose rooms it is built of: 0 those from before their footprints went onto steps of 3 m (data/old_rooms.json), 1 today's with a digger and an ice drill a kit each (data/old_diggers.json), 2 with one kit for both.</summary>
    [SaveMayLack] int _roomRound;
    ulong _worldSeed;      // the map's seed (World layer), and WorldMap.NaturalStart: the map itself is drawn again from it on load, never saved
    double[] _level;       // per store, J or kg
    // the layout: what stands where (Layout.cs). Changes when a building is placed, finished or torn down; the model is compiled from it
    string[] _lKind = null!, _lId = null!; // set by SetLayout in every constructor
    int[] _lSite = null!;
    double[] _lX = null!, _lY = null!, _lRot = null!;
    byte[] _lState = null!;
    bool[] _lShut = null!;
    string[] _lFit = null!;     // the upgrades fitted to it, ";" between them (Upgrades.cs)
    string[] _lField = null!;   // the field building whose own grid it is wired to ("" on the base's nets)
    double[] _lZ = null!, _lLevelS = null!;   // the level each building stands at (m) and the crew's work to level its ground (s)
    double[] _oldPads = Array.Empty<double>(); // ground levelled for buildings since taken down (x0, y0, x1, y1, z each): it stays levelled
    string[] _ventLabels = null!; // the vent ledger's columns: outlive the converters that vent, so a load keeps them in order
    int _placed;           // buildings placed so far, for their ids
    int _layoutVersion;    // counts layout changes, so the view knows to redraw the buildings
    double[] _mHave;       // per material of a site (Model.M*): delivered so far (kg): its store
    double[] _bDone;       // per building: a site's or teardown's work done (crew-seconds)
    double _builtKg;       // mass standing as buildings (kits built); the mass ledger counts it
    double[] _dust;        // per generator, output share left after dust
    double[] _genAge;      // per generator, s running
    int[] _lockQueue;      // per airlock, cycles waiting
    double[] _lockWaitS;    // per airlock: colonist-seconds spent waiting for a free suitport, since the start (the queue past its ports, a tick at a time)
    double[] _lockProgress; // per suitport (Model.APortStart): how far its cycle is, oldest first; the first min(queue, ports) are cycling
    // colonists: permanent people, needs as bulk columns
    string[] _name;        // grows when crew land (Earth.cs), never shrinks
    int[] _home;           // site
    int[] _slot;           // a colonist's place in their home's order (fixed)
    bool[] _alive;
    double[] _nO2, _nWater, _nFood, _nSleep;
    int[] _siteAlive;
    int _dead;
    // ledgers
    double _mass0, _massRounding, _eGen, _eUsed, _eLoss, _eCurtailed, _stored0, _energyRounding;
    double[] _vented;

    // ---- the last tick's question and answer: rebuilt each tick, saved so a loaded game shows the same picture as before the save
    readonly Problem _p = new();
    readonly Result _r = new();
    double[] _genWBy;      // per generator: W last tick
    double[] _levelBefore; // per store: level before the last apply
    double _solarW, _genW, _loadW;
    [NotSaved] bool _stormBands;
    bool _posed;                    // the question and answer above are real (a step or a preview has run)

    // ---- scratch (rebuilt each tick, not state)
    [NotSaved] readonly BandSolver _solver = new();
    [NotSaved] readonly List<Order> _orders = new();
    [NotSaved] int _bumpVersion = -1;
    // scratch sized by the model, made by Scratch() in every constructor and on a relayout
    [NotSaved] int[] _dBand = null!;
    [NotSaved] int[] _cBand = null!;          // a converter's band with its building's bump, refreshed when bumps change
    [NotSaved] double[] _groundRate = Array.Empty<double>(); // per ground patch, this tick: kg/s its diggers would take at full run
    double[] _groundDug = Array.Empty<double>(); // per ground patch: soil dug out of it so far (kg); the patch holds M.GroundCapKg
    [NotSaved] bool[] _bOff = null!;          // per building: switched off in the plan
    [NotSaved] double[] _netLevel = null!, _fillRate = null!, _drainRate = null!;
    [NotSaved] double[] _wSpeed = null!; // per work: the crew at the seat by how fast they work (Rest.cs)
    [NotSaved] int[] _wWorkers = null!, _wBuilders = null!;     // per work, this tick: at the seat, at or heading for the seat
    [NotSaved] int[] _mHaulers = null!, _mWaiting = null!;      // per material, this tick: walking to its source for it, waiting at the source
    [NotSaved] double[] _mInflight = null!;                     // per material: carried towards its site (kg)
    [NotSaved] bool[] _mKitOk = null!;                          // per material: a kit the pad holds whole for this site (Build.cs CountWork)
    [NotSaved] double[] _kitClaim = null!;                      // per net: kit kg the sites before it in the queue claimed this tick
    [NotSaved] double[] _siteDO2 = null!, _siteDWater = null!, _siteDFood = null!;   // per site, this tick: what its people's air, water and food needs move by
    [NotSaved] double[] _siteO2Pa = Array.Empty<double>(), _siteCo2Pa = Array.Empty<double>(); // this tick's cabin readings, for a death's why
    int _spillVent => Array.IndexOf(M.VentLabels, "spill");
    // ---- numbers from data (rebuilt on load, so a save picks up edited data)
    [NotSaved] double[] _dustStep = null!;
    [NotSaved] double _hypoxiaPa, _hypoxiaBandPa, _co2DangerPa, _co2BandPa, _o2EmptyS, _waterEmptyS, _foodEmptyS, _sleepFrom, _sleepTo;

    public static Colony Create(GameData data, ScenarioDef scenario, int crewTarget = 0, ulong? seed = null)
    {
        var (sites, entries) = SitePlan.From(scenario, crewTarget);
        ulong worldSeed = scenario.Seed ?? seed ?? MarsColony.World.WorldMap.DefaultSeed(new MarsColony.World.DataSet("world.json", data.WorldJson));
        worldSeed |= MarsColony.World.WorldMap.NaturalStart;   // the save keeps the bit: a colony from before it loads with the land it was built on
        bool copied = sites.Id.Length != scenario.Sites.Count;   // a start copied for scale: a patch at every copy, and panels somebody has kept clean
        bool hunt = scenario.IceHunt && !copied;
        double iceFromM = hunt ? new MarsColony.World.DataSet("world.json", data.WorldJson).Number("deposits.near_ride_min", "m") : 0;
        sites.Bake(data, worldSeed, entries, hunt, iceFromM, hunt && !data.OldDiggers);
        var luck = data.OldDiggers || !hunt || scenario.TechOpen ? Array.Empty<string>() : DrawLuck(data, worldSeed, sites);
        sites.IceX = IceLuck(data, luck);
        sites.Settle(data, entries);
        var problem = Placement.CheckLayout(data, entries.Select(e => new Footprint(e.Id, e.Kind, e.X, e.Y, e.Rot)).ToList(), sites.Ground);
        if (problem != null) throw new DataException($"{scenario.Name}: the starting layout breaks the clearance rule: {problem}");
        var c = new Colony(new Model(data, sites, entries), sites, entries, startS: (scenario.Underway?.Sol ?? 0) * data.Law("sol_length")) { _worldSeed = worldSeed, _iceHunt = hunt, _iceFromM = iceFromM, _roomRound = data.OldRooms ? 0 : data.OldDiggers ? 1 : 2, _landRound = entries.Select(e => e.Joined).DefaultIfEmpty().Max() };
        Array.Fill(c._genAge, scenario.RunningS);   // a colony that has run a while: its reactors are past their ramp
        if (scenario.PanelDust < 1 && !copied) for (int g = 0; g < c._dust.Length; g++) if (c.M.GDustPerSol[g] > 0 && c.M.GLaw[g] == 0) c._dust[g] = scenario.PanelDust;   // the base stood here before the crew came
        c.InitVehicles(scenario);
        for (int k = 0; k < c._depFound.Length; k++) if (scenario.Found.Contains(c.Scout.Deposits[k].Family)) { c._depFound[k] = true; c._depFoundSol[k] = 0; }
        c.DrawTraits(0);   // from the map's seed, set just above
        c.InitTech(scenario.TechOpen);
        if (luck.Length > 0) c._tMade = [.. c._tMade, .. luck];
        if (scenario.ReactorFirstStart && scenario.RunningS <= 0 && !copied) c._tMade = [.. c._tMade, WarmOn];
        c.InitExpeditions();
        c.OpenUnderway(scenario);
        c.TiersOpen();
        c.WarmDriveMaps();
        foreach (var line in scenario.Script) c.Plan.Schedule(line);
        c.Preview();
        return c;
    }

    Colony(Model m, SitePlan sites, IReadOnlyList<LayoutEntry> entries, double startS = 0)
    {
        M = m;
        _tick = (long)Math.Round(startS / m.Dt); _time = _tick * m.Dt;   // over 0 only for a start that opens part way through (Underway.cs)
        _sites = sites;
        Plan = new ColonyPlan(m.Spine);
        SetLayout(entries);
        _ventLabels = m.VentLabels;
        _mHave = new double[m.MatCount]; _bDone = new double[m.BuildingCount];
        foreach (var e in entries) if (e.State == LayoutEntry.Standing) _builtKg += m.Data.Buildings[e.Kind].Cost.At(Model.PipeKm(m.Data.Buildings[e.Kind], e.X, e.Y, m.SiteX[e.Site], m.SiteY[e.Site])).TotalKg + e.FitList.Sum(f => m.Data.Upgrades[f].CostOn(e.Kind).TotalKg);
        _level = new double[m.StoreCount];
        _dust = Enumerable.Repeat(1.0, m.GBuilding.Length).ToArray();
        _genAge = new double[m.GBuilding.Length];
        _lockQueue = new int[m.ABuilding.Length];
        _lockProgress = new double[m.APortStart[m.ABuilding.Length]];
        _lockWaitS = new double[m.ABuilding.Length];
        _vented = new double[m.VentLabels.Length];
        double gasR = m.Data.Law("gas_constant"), tempK = m.Data.Law("cabin_temp");

        // air starts at the spine's targets; CO2 at none
        for (int i = 0; i < m.StoreCount; i++)
        {
            if (!m.SAir[i]) continue;
            int r = m.SRes[i];
            if (m.Spine.StoreTargets.TryGetValue(m.ResId[r], out var t) && t.FillToKpa is { } kpa)
                _level[i] = Gas.MassKg(kpa * 1000, m.SVolume[i], tempK, m.ResMolar[r], gasR);
        }
        foreach (var (store, kg) in m.StartStore) _level[store] = kg;

        // colonists: fill homes in order, a name and a body each
        int n = m.CrewCount;
        var crew = m.Data.Crew;
        _name = new string[n]; _home = new int[n]; _slot = new int[n]; _alive = new bool[n];
        _nO2 = new double[n]; _nWater = new double[n]; _nFood = new double[n]; _nSleep = new double[n];
        _siteAlive = new int[m.SiteId.Length];
        int site = 0;
        for (int i = 0; i < n; i++)
        {
            while (site < m.SiteId.Length && (m.SiteHome[site] < 0 || _siteAlive[site] >= m.SiteBeds[site])) site++;
            if (site >= m.SiteId.Length) throw new DataException($"no home with a free bed for colonist {i + 1} of {n}");
            int f = i % crew.FirstNames.Length, l = (i / crew.FirstNames.Length + i * 7) % crew.LastNames.Length;
            _name[i] = $"{crew.FirstNames[f]} {crew.LastNames[l]}";
            _home[i] = site; _slot[i] = _siteAlive[site]; _siteAlive[site]++;
            _alive[i] = true; _nO2[i] = _nWater[i] = _nFood[i] = _nSleep[i] = 1.0;
        }
        NeedNumbers(crew);

        _genWBy = new double[m.GBuilding.Length]; _levelBefore = (double[])_level.Clone();   // nothing has flowed yet: what the batteries came with was not charged in one tick
        InitHomes();
        InitPools();
        InitSoil();
        InitWalk(crew);
        InitSurvey();
        InitRhythm(crew);
        Note(LogKind.Founded, "", _alive.Length);
        InitOrders(crew);
        HeatNumbers(crew);
        InitHeatWear(tempK);
        InitEarth();
        InitComms();
        InitStorm();
        InitFlare();
        InitPeople();
        InitBirths();
        Scratch(m);

        _mass0 = MassInStores() + _builtKg + SoilMassKg();
        _stored0 = EnergyInStores();
        _p.Size(m.NetCount, m.DemandCount, m.ConvCount, m.Bands);
    }

    void NeedNumbers(CrewDef crew)
    {
        _hypoxiaPa = crew.Need("hypoxia_kpa") * 1000; _o2EmptyS = crew.Need("o2_empty_s");
        _hypoxiaBandPa = crew.Need("hypoxia_band_kpa") * 1000; _co2DangerPa = crew.Need("co2_danger_kpa") * 1000; _co2BandPa = crew.Need("co2_band_kpa") * 1000;
        _waterEmptyS = crew.Need("water_empty_s"); _foodEmptyS = crew.Need("food_empty_s");
        _sleepFrom = crew.Need("sleep_from_h"); _sleepTo = crew.Need("sleep_to_h");
    }

    /// <summary>A net's drain target holds converter c back: always, or (spine drain_vents_only) only when all c makes leaves the colony (a relief valve, a
    /// slag conveyor; not the brick press, which only drives off its feed's damp).</summary>
    bool DrainHolds(int c, int net)
    {
        var m = M;
        if (!m.NetDrainVentsOnly[net]) return true;
        for (int k = 0; k < m.COutCount[c]; k++) if (m.COutVent[m.COutStart[c] + k] < 0) return false;
        return m.COutCount[c] > 0;
    }

    /// <summary>Per-tick scratch sized by the model (made again on a relayout).</summary>
    void Scratch(Model m)
    {
        _dBand = new int[m.DemandCount];
        _cBand = new int[m.ConvCount];
        if (_groundDug.Length != m.GroundCapKg.Length) Array.Resize(ref _groundDug, m.GroundCapKg.Length); // patches never change in a run
        _groundRate = new double[m.GroundCapKg.Length];
        _bOff = new bool[m.BuildingCount];
        _netLevel = new double[m.NetCount]; _fillRate = new double[m.NetCount]; _drainRate = new double[m.NetCount];
        _dustStep = m.GDustPerSol.Select(d => Math.Pow(1 - d, m.Dt / m.SolS)).ToArray();
        _wSpeed = new double[m.WorkCount]; _wWorkers = new int[m.WorkCount]; _wBuilders = new int[m.WorkCount];
        _mHaulers = new int[m.MatCount]; _mWaiting = new int[m.MatCount]; _mInflight = new double[m.MatCount];
        _mKitOk = new bool[m.MatCount]; _kitClaim = new double[m.NetCount];
        _siteDO2 = new double[m.SiteId.Length]; _siteDWater = new double[m.SiteId.Length]; _siteDFood = new double[m.SiteId.Length];
        HeatScratch(m);
        IndustryScratch(m);
        StockScratch(m);
        HomesScratch(m);
        _bumpVersion = -1;
    }

    void SetLayout(IReadOnlyList<LayoutEntry> entries)
    {
        int n = entries.Count;
        _lKind = new string[n]; _lId = new string[n]; _lSite = new int[n]; _lX = new double[n]; _lY = new double[n]; _lRot = new double[n]; _lState = new byte[n]; _lShut = new bool[n]; _lZ = new double[n]; _lLevelS = new double[n]; _lField = new string[n]; _lFit = new string[n];
        for (int i = 0; i < n; i++)
        {
            var e = entries[i];
            _lKind[i] = e.Kind; _lId[i] = e.Id; _lSite[i] = e.Site; _lX[i] = e.X; _lY[i] = e.Y; _lRot[i] = e.Rot; _lState[i] = e.State; _lShut[i] = e.Shut; _lZ[i] = e.Z; _lLevelS[i] = e.LevelS; _lField[i] = e.Field; _lFit[i] = e.Fits;
        }
    }

    List<LayoutEntry> Entries()
    {
        var list = new List<LayoutEntry>(_lId.Length + 1);
        for (int i = 0; i < _lId.Length; i++) list.Add(new LayoutEntry(_lKind[i], _lId[i], _lSite[i], _lX[i], _lY[i], _lRot[i], _lState[i], null) { Shut = _lShut[i], Z = _lZ[i], LevelS = _lLevelS[i], Field = _lField[i], Fits = _lFit[i] });
        return list;
    }

    Colony(Colony o, bool ahead = false)
    {
        M = o.M;
        _sites = o._sites;
        Plan = o.Plan.Clone();
        _tick = o._tick; _time = o._time; _worldSeed = o._worldSeed; _iceHunt = o._iceHunt; _iceFromM = o._iceFromM; _landRound = o._landRound; _roomRound = o._roomRound;
        _lKind = o._lKind; _lId = o._lId; _lSite = o._lSite; _lX = o._lX; _lY = o._lY; _lRot = o._lRot; _lState = o._lState; _lShut = o._lShut; _lZ = o._lZ; _lLevelS = o._lLevelS; _lField = o._lField; _lFit = o._lFit; _upAll = o._upAll; _oldPads = o._oldPads; // replaced whole on a change, never written in place
        _placed = o._placed; _layoutVersion = o._layoutVersion; _ventLabels = o._ventLabels;
        _mHave = (double[])o._mHave.Clone(); _bDone = (double[])o._bDone.Clone(); _builtKg = o._builtKg;
        _level = (double[])o._level.Clone();
        CopyPools(o);
        CopySoil(o);
        _dust = (double[])o._dust.Clone(); _genAge = (double[])o._genAge.Clone(); _genCold = (double[])o._genCold.Clone();
        _lockQueue = (int[])o._lockQueue.Clone(); _lockProgress = (double[])o._lockProgress.Clone(); _lockWaitS = (double[])o._lockWaitS.Clone();
        _name = (string[])o._name.Clone(); _home = (int[])o._home.Clone(); _slot = (int[])o._slot.Clone();
        _alive = (bool[])o._alive.Clone();
        _nO2 = (double[])o._nO2.Clone(); _nWater = (double[])o._nWater.Clone(); _nFood = (double[])o._nFood.Clone(); _nSleep = (double[])o._nSleep.Clone();
        _siteAlive = (int[])o._siteAlive.Clone(); _dead = o._dead;
        _mass0 = o._mass0; _massRounding = o._massRounding; _eGen = o._eGen; _eUsed = o._eUsed; _eLoss = o._eLoss;
        _eCurtailed = o._eCurtailed; _stored0 = o._stored0; _energyRounding = o._energyRounding;
        _vented = (double[])o._vented.Clone(); _groundDug = (double[])o._groundDug.Clone();
        NeedNumbers(M.Data.Crew);
        _genWBy = new double[M.GBuilding.Length]; _levelBefore = new double[M.StoreCount];
        CopyHomes(o);
        CopyPowerPicture(o);
        CopyWalk(o); _firstSeen = o._firstSeen;
        CopySurvey(o);
        CopyRhythm(o);
        CopyOrders(o);
        CopyHeatWear(o);
        CopyEarth(o);
        CopyStorm(o); CopyStormReport(o); CopyLog(o);
        CopyFlare(o);
        CopyHull(o);
        CopyRooms(o);
        CopyVehicles(o, ahead);
        CopyTech(o);
        CopyExpeditions(o);
        CopyComms(o);
        CopyStaff(o);
        CopyCarry(o);
        Scratch(M);
        // the last tick's question and answer, so a copy shows (and saves) the same picture
        CopyPlain(o._p, _p); CopyPlain(o._r, _r);
        _cHeld = (byte[])o._cHeld.Clone(); _cHeldNet = (int[])o._cHeldNet.Clone();
        Array.Copy(o._genWBy, _genWBy, _genWBy.Length); Array.Copy(o._levelBefore, _levelBefore, _levelBefore.Length);
        _solarW = o._solarW; _genW = o._genW; _loadW = o._loadW; _posed = o._posed;
    }

    /// <summary>The finite ground patches something digs: name, soil left (kg) and soil dug so far (kg). The forecast reads the trend.</summary>
    public IReadOnlyList<(int Patch, string Name, double LeftKg, double DugKg)> DugGround()
    {
        var m = M; var list = new List<(int, string, double, double)>();
        for (int p = 0; p < m.GroundCapKg.Length; p++)
        {
            if (double.IsInfinity(m.GroundCapKg[p])) continue;
            bool dug = false;
            for (int c = 0; c < m.ConvCount && !dug; c++) dug = m.CGround[c] == p;
            if (!dug) continue;
            list.Add((p, m.GroundName(p), Math.Max(0, m.GroundCapKg[p] - _groundDug[p]), _groundDug[p]));
        }
        return list;
    }

    /// <summary>The resources data puts a run-out clock on (resources.json runs_out), by index: the forecast watches their stock.</summary>
    public IReadOnlyList<(int Res, string Id, ResourceDef Def)> ClockedStocks()
    {
        var m = M; var list = new List<(int, string, ResourceDef)>();
        for (int r = 0; r < m.ResId.Length; r++)
            if (m.Data.Resources.TryGetValue(m.ResId[r], out var rd) && rd.RunsOut.Length > 0) list.Add((r, m.ResId[r], rd));
        return list;
    }

    /// <summary>A resource's stock at the site that holds least of it (kg; NaN where no site stores it): cheap, for the forecast's tick loop.</summary>
    public double MinStockKg(int res)
    {
        var m = M; double min = double.NaN;
        for (int n = 0; n < m.NetCount; n++)
            if (m.NetRes[n] == res && m.NetFinite[n]) { double v = NetLevelNow(n); if (double.IsNaN(min) || v < min) min = v; }
        return min;
    }

    /// <summary>Soil left in a ground patch (kg): cheap, for the forecast's tick loop.</summary>
    public double GroundLeftKg(int patch) => Math.Max(0, M.GroundCapKg[patch] - _groundDug[patch]);

    /// <summary>The map this colony stands on (World layer): baked once from the seed, shared by every copy, never changed.</summary>
    public MarsColony.World.WorldMap World => _sites.World;
    public ulong WorldSeed => _worldSeed & ~MarsColony.World.WorldMap.NaturalStart;

    /// <summary>A full copy of the state sharing the immutable model: what the forecast runs ahead on.</summary>
    public Colony Clone() => new(this);

    public long Tick => _tick;
    public double TimeS => _time;
    public double TickS => M.Dt;
    public double SolS => M.SolS;
    public int CrewCount => _alive.Length;
    public int Dead => _dead;
    public int BuildingCount => M.BuildingCount;
    /// <summary>How many numbers this colony handed the solver that were no amounts. Always 0, or something in Pose is broken.</summary>
    public long OddAmounts => _solver.OddAmounts;

    public void Step()
    {
        Inputs();
        _solver.Solve(_p, _r, M.CAge);
        _posed = true;
        Apply();
        Observe();
        WatchCuts();
    }

    // =============================================================================================
    // inputs: orders, bands, generation, stores, wants
    // =============================================================================================

    void Inputs()
    {
        TakeOrders();
        FlareStep();
        HullStep();
        RoomsStep();
        Pose();
    }

    /// <summary>The orders waiting in the plan: EVAs, and the build orders that change the layout (Build.cs).</summary>
    void TakeOrders()
    {
        var m = M;
        _orders.Clear();
        Plan.TakePending(_orders, _time / m.SolS);
        List<LayoutEntry>? layout = null; List<string>? rooms = null;
        foreach (var o in _orders)
        {
            if (o is EvaOrder eva)
                for (int a = 0; a < m.ABuilding.Length; a++)
                    if (m.BId[m.ABuilding[a]] == eva.AirlockId) _lockQueue[a] += 2;
            if (o is MoveOrder mv) MoveTaken(mv, layout ??= Entries(), ref rooms);
            if (o is CancelOrder co) CancelTaken(co, layout ??= Entries(), ref rooms);
            if (o is PlaceOrder || o is DismantleOrder down && ReadyToDismantle(down)) BuildOrder(o, layout ??= Entries(), ref rooms);
            if (o is FitOrder fo) FitOrderTaken(fo, layout ??= Entries());
            if (o is ManifestOrder mo) ManifestLine(mo);
            if (o is DepotOrder dpo) DepotBuy(dpo);
            if (o is DepotBackOrder dbo) DepotBack(dbo);
            if (o is VerdictOrder vo) VerdictTaken(vo);
            if (o is CrewOrder or RestOrder or GoOrder or StopOrder) { if (_vBore.Length > 0 && o switch { CrewOrder a1 => a1.Colonist, RestOrder a2 => a2.Colonist, GoOrder a3 => a3.Colonist, StopOrder a4 => a4.Colonist, _ => -1 } is var told and >= 0) LeaveBore(told); CrewOrderTaken(o); }
            if (o is StopCleaningOrder) CleaningStopped();
            if (o is VehicleRouteOrder or VehicleGoOrder or VehicleHomeOrder) VehicleOrderTaken(o);
            if (o is VehicleMorningOrder wait) TripWaits(wait.VehicleId);
            if (o is SurveyDueOrder due) SurveyDue(due.VehicleId);
            if (o is LabOrder lo) LabOrderTaken(lo);
            if (o is HeardOrder read) NewsHeard(read.Key);
            if (o is PushOrder push) PushTaken(push);
            if (o is DayOffOrder off) DayOffTaken(off.Colonist, off.On);
            if (o is TroubleOrder tr) TroubleOrderTaken(tr);
        }
        PrioritiesFromPlan();
        if (layout != null) Relayout(layout, rooms);
        if (_turned.Count > 0) TurnRovers();
        if (CD.On) CarrySize();   // the trays of the layout as it is now: a fresh copy, or a site just placed, has none yet, and the posts look into them
        SeatsFromPlan();
        PostsFromPlan();
        SeatsCallBack();
        FirstFromPlan();
        IceHuntStep();
    }

    /// <summary>What the stores of net n keep from band b for everybody who lives at its site (kg; spine store_targets keep_per_person_kg).</summary>
    double KeptForCrewKg(int n, int b)
    {
        if (M.NetKeepEachKg == null || M.NetKeepEachKg[n * M.Bands + b] is not (> 0 and var each)) return 0;
        if (_sitePeople.Length != M.SiteId.Length) CountPeople();
        return each * _sitePeople[M.NetSite[n]];
    }

    [NotSaved] int[] _sitePeople = Array.Empty<int>();   // the living at each site, counted every tick

    void CountPeople()
    {
        if (_sitePeople.Length != M.SiteId.Length) _sitePeople = new int[M.SiteId.Length]; else Array.Clear(_sitePeople);
        for (int i = 0; i < _alive.Length; i++) if (_alive[i]) _sitePeople[_home[i]]++;
    }

    /// <summary>The solver's question for this tick, from the state as it stands. Changes nothing but the question (and the generators' W).</summary>
    void Pose()
    {
        var m = M;
        double dt = m.Dt;
        bool stormy = _insolation < 0.97;
        if (Plan.Version != _bumpVersion || stormy != _stormBands)
        {
            _bumpVersion = Plan.Version; _stormBands = stormy;
            string keep = stormy ? Plan.StormKeep : ""; int kept = Array.IndexOf(m.Spine.Bands, "food");   // skeleton 18: what the battery pays for in a storm draws it down to the food band's floor
            for (int b = 0; b < m.BuildingCount; b++) _bOff[b] = Plan.IsOff(m.BId[b]) || StoredAt(b) is var k and >= 0 && !_moOpen[k];
            int top = m.Bands - 1;
            for (int d = 0; d < m.DemandCount; d++)
            {
                int b = m.DBandBase[d];
                // life support is locked on top: nothing bumps into it or out of it
                _dBand[d] = b == 0 ? 0 : keep.Length > 0 && CD.KeptIn(keep, m.BKind[m.DOwner[d]]) ? kept : Math.Clamp(b + Plan.BumpOf(m.BId[m.DOwner[d]]), 1, top);
            }
            for (int c = 0; c < m.ConvCount; c++)
            {
                int b = m.ConvBand[c];
                _cBand[c] = b == 0 ? 0 : keep.Length > 0 && CD.KeptIn(keep, m.BKind[m.CBuilding[c]]) ? kept : Math.Clamp(b + Plan.BumpOf(m.BId[m.CBuilding[c]]), 1, top);
            }
        }

        // levels per net
        Array.Clear(_netLevel);
        for (int i = 0; i < m.StoreCount; i++) _netLevel[m.SNet[i]] += _level[i];

        // nets for the solver
        int B = m.Bands;
        CountPeople();
        for (int n = 0; n < m.NetCount; n++)
        {
            _p.Free[n] = 0;
            _p.StoreLevel[n] = _netLevel[n];
            bool energy = m.ResKind[m.NetRes[n]] == ResourceKind.Energy;
            _p.StoreCap[n] = m.NetFinite[n] ? m.NetCap[n] : 0;
            _p.EffIn[n] = m.NetEffIn[n]; _p.EffOut[n] = m.NetEffOut[n];
            _p.StoreOut[n] = energy ? 0 : double.PositiveInfinity;
            _p.StoreIn[n] = 0;
            for (int b = 0; b < B; b++) _p.Floor[n * B + b] = energy ? BatteryFloor(n, b) : _p.StoreCap[n] > 0 ? Math.Min(1, KeptForCrewKg(n, b) / _p.StoreCap[n]) : 0;
        }
        for (int i = 0; i < m.StoreCount; i++)
        {
            if (m.ResKind[m.SRes[i]] != ResourceKind.Energy) continue;
            int n = m.SNet[i];
            _p.StoreOut[n] += m.SDischargeW[i] * dt;
            _p.StoreIn[n] += m.SChargeW[i] * dt;
        }

        // generation
        double sols = _time / m.SolS;
        double hour = LocalHour;
        var d0 = m.Data;
        // the sky: a dust storm (Storm.cs, data/events.json) is one scalar on the sunlight; the solver does the cutting
        PoseStorm();
        double cells = Known("node:cells") ? CD.Study("cells_sun") : 1;   // skeleton 18: the lab's study of clean cells
        _solarW = Rates.SunW(d0, sols, hour) * _insolation;
        double windMast = m.GLaw.Length > 0 ? WindMastAt(_time) : 0;
        _genW = 0;
        for (int g = 0; g < m.GBuilding.Length; g++)
        {
            int b = m.GBuilding[g];
            _genWBy[g] = 0; _genWasteW[g] = 0; _genCapped[g] = false;
            // a home closed up keeps the panel on its roof running; one switched off does not
            if (m.BState[b] != LayoutEntry.Standing) continue;   // coming down
            if (_bOff[b] && (StoredAt(b) < 0 || Plan.IsOff(m.BId[b])) || Broken(m.GWear[g])) continue;
            double w = m.GLaw[g] switch
            {
                0 => _solarW * m.GArea[g] * m.GEff[g] * _dust[g] * cells,
                1 => Fission.ElectricW(m.GRatedW[g], m.GFadePerYear[g], _genAge[g] / m.YearS, m.GLifeYears[g], RampedS(g), m.GRampS[g]) * _dust[g],
                _ => Laws.Wind.RotorW(Laws.Wind.AtHeight(windMast, d0.Law("wind_reference_height"), m.GHub[g], d0.Law("wind_roughness_length")),
                        d0.Law("air_density"), m.GRadius[g], m.GCp[g], m.GCutIn[g], m.GRated[g], m.GCutOut[g]) * LuckWind,
            };
            w *= WearFactor(m.GWear[g]);
            if (m.BOperate[b] is var gs and >= 0) w *= SeatShare(gs); // short of people to run it (Staff.cs)
            if (m.GThermalRatio[g] > 0)
            {
                // its waste heat has to go somewhere: no more power than its radiator can shed the heat of
                double most = m.GRadiatorW[g] / m.GThermalRatio[g];
                if (w > most) { w = most; _genCapped[g] = true; }
                _genWasteW[g] = w * m.GThermalRatio[g];
            }
            _p.Free[m.GNet[g]] += w * dt;
            if (m.GPipeM[g] > 0) _p.Free[m.SiteNet[m.BSite[b], m.ResHeat]] += PipedW(g) * dt;   // and its waste heat down the pipe to the base
            _genWBy[g] = w;
            if (m.NetOwner[m.GNet[g]] < 0) _genW += w;   // the base's own: an outpost's panels light nothing here
        }

        if (_p.Charge.Length < m.NetCount * B) _p.Charge = new double[m.NetCount * B];   // a copy for the forecast comes without it
        for (int n = 0; n < m.NetCount; n++)
            for (int b = 0; b < B; b++) _p.Charge[n * B + b] = m.ResKind[m.NetRes[n]] == ResourceKind.Energy ? ChargesFirst(n, b) : 0;

        PoseCarry();
        // converter wants, from store targets (old keep lines) and room
        Array.Clear(_fillRate); Array.Clear(_drainRate);
        PoseStocks();
        for (int c = 0; c < m.ConvCount; c++)
        {
            if (Stopped(m.CBuilding[c])) continue;
            for (int k = 0; k < m.COutCount[c]; k++)
            {
                int o = m.COutStart[c] + k, n = m.COutNet[o];
                if (n >= 0) _fillRate[n] += m.COutRate[o];
            }
            for (int k = 0; k < m.CInCount[c]; k++)
            {
                int i = m.CInStart[c] + k, n = m.CInNet[i];
                if (n >= 0 && !double.IsNaN(KeptBack(c, n)) && DrainHolds(c, n)) _drainRate[n] += m.CInRate[i];
            }
        }
        if (_groundRate.Length > 0)
        {
            Array.Clear(_groundRate);
            for (int c = 0; c < m.ConvCount; c++) if (m.CGround[c] >= 0 && !Stopped(m.CBuilding[c])) _groundRate[m.CGround[c]] += m.CGroundRate[c];
        }
        CountOperators();
        PoseSoil();
        for (int c = 0; c < m.ConvCount; c++)
        {
            // the want and the term that held it lowest (Industry.cs): the why card reads it
            byte held = HeldNone; int heldNet = -1;
            double want = 1;
            if (Stopped(m.CBuilding[c])) { want = 0; held = HeldOff; }
            else if (m.CLab[c] != 0 && LabWant(c, out byte lh) is var lw && lw < want) { want = lw; held = lh; } // the lab's job (Tech.cs)
            else if (m.CLink[c] != 0 && LinkWant(c, out byte sh) is var sw && sw < want) { want = sw; held = sh; } // a dish and the sky (Comms.cs)
            bool finiteOut = false;
            for (int k = 0; k < m.COutCount[c] && want > 0; k++)
            {
                int o = m.COutStart[c] + k, n = m.COutNet[o];
                if (n < 0) continue;
                if (m.NetStoreStart[n + 1] == m.NetStoreStart[n]) { want = 0; held = HeldNoStore; heldNet = n; break; } // nowhere to put it: it does not run
                if (_firstRank.Length > 0 && FirstAt(c, n) is var fn and >= 0) { want = 0; held = HeldWaits; heldNet = fn; break; } // the player wants that one made first
                if (m.NetWaitNet != null && !IsFirst(n) && m.NetWaitNet[n] is var wn and >= 0 && _netLevel[wn] < Mark(wn, m.NetWaitKg![n])) { want = 0; held = HeldWaits; heldNet = wn; break; } // that one first (spares before parts)
                double room = double.PositiveInfinity, full = double.PositiveInfinity;
                if (!double.IsNaN(m.NetFillKg[n])) room = m.NetFillKg[n] - _netLevel[n];
                if (_stockTo.Length > 0 && !m.CPastLevel[c] && _stockTo[n] is var level && !double.IsNaN(level)) room = level - _netLevel[n];
                if (m.NetFillBand != null && m.NetFillBand[n * m.Bands + _cBand[c]] is var fb && !double.IsNaN(fb)) room = Math.Min(room, fb - _netLevel[n]);
                if (m.NetFinite[n]) { full = m.NetCap[n] - _netLevel[n]; finiteOut = true; }
                double r = Math.Min(room, full);
                if (double.IsPositiveInfinity(r)) continue;
                double w = Math.Max(0, r) / (_fillRate[n] * dt);
                if (w < want) { want = w; held = full <= room ? HeldFull : HeldTarget; heldNet = n; }
            }
            for (int k = 0; k < m.CInCount[c] && want > 0; k++)
            {
                int i = m.CInStart[c] + k, n = m.CInNet[i];
                if (n < 0) continue;
                if (m.NetDrainVentsOnly[n] && !DrainHolds(c, n))
                {
                    // a reserve's regulator (the O2 feed) wants only what the tanks hold: an empty reserve is idle, not a life support shortfall
                    double have = _netLevel[n] / (m.CInRate[i] * dt);
                    if (have < want) { want = have; held = HeldTarget; heldNet = n; }
                    continue;
                }
                double back = KeptBack(c, n);
                if (double.IsNaN(back) || !DrainHolds(c, n)) continue;
                double w = Math.Max(0, _netLevel[n] - back) / (_drainRate[n] * dt);
                if (w < want) { want = w; held = m.Stocks.OfNet[n] >= 0 ? HeldKept : HeldTarget; heldNet = n; }
            }
            if (m.CGround[c] is var gp and >= 0 && want > 0)
            {
                // digging a finite patch: what is left of it, shared by everything digging it this tick
                double left = Math.Max(0, m.GroundCapKg[gp] - _groundDug[gp]);
                double w = left / (_groundRate[gp] * dt);
                if (w < want) { want = w; held = HeldDugOut; heldNet = -1; }
            }
            if (m.CPool[c] >= 0 && want > 0 && PoolWant(c, dt) is var pool && pool < want) { want = pool; held = m.CKeeps[c] ? HeldTarget : HeldFrozen; heldNet = -1; }
            if (m.CSoil[c] is var bed and >= 0 && want > 0)
            {
                // greenhouse beds (Soil.cs): compost goes in until they hold all they can use; a crop runs as far as its soil feeds it
                double soil = m.CDigsIn[c] ? DigInWant(c, dt) : _fertile[bed];
                if (soil < want) { want = soil; held = HeldSoil; heldNet = -1; }
            }
            if (m.CLight[c] != 0 && want > 0)
            {
                // a crop under the sky (the food ladder): sunlit racks grow as far as the sun through the glazing reaches their PPFD,
                // their fill LEDs only light the gap the sun leaves
                double light = Rates.LightCap(m.CLight[c], m.CLightK[c], _solarW) * (m.CSoil[c] >= 0 ? _fertile[m.CSoil[c]] : 1);
                if (light < want) { want = light; held = m.CLight[c] == 1 ? HeldDark : HeldSunlit; heldNet = -1; }
            }
            if (want > 0 && TrayWant(c, dt, out byte th, out int tnet) <= 0) { want = 0; held = th; heldNet = tnet; }   // skeleton: only what lies in its tray, and only while there is room in the other (Carry.cs)
            double worn = WearFactor(m.CWear[c]); // a worn part gives less, a broken one nothing
            if (worn < want) { want = worn; held = HeldWorn; heldNet = -1; }
            want = Math.Clamp(want, 0, 1);
            _cFree[c] = want;
            int seat = m.COperate[c];
            bool crewHeld = false;
            if (seat >= 0)
            {
                // a plant runs as far as crew sit at its seat
                double crew = SeatShare(seat); // a farm or a works goes on without them, slower (Staff.cs)
                if (crew < want) { want = crew; held = HeldCrew; heldNet = -1; crewHeld = !LookedAfter(seat); }
            }
            if (m.CUse[c] is var use and >= 0 && _uAt[use] / (double)m.USeats[use] is var taken && taken < want) { want = taken; held = HeldUse; heldNet = -1; } // a wash station, a gym: as far as people use it
            double min = m.CMinLoad[c];
            if (want > 0 && want < min)
            {
                // under min_load it runs at min_load or not at all; a full store says not at all, so does too few crew
                bool fits = !crewHeld;
                if (finiteOut)
                    for (int k = 0; k < m.COutCount[c]; k++)
                    {
                        int o = m.COutStart[c] + k, n = m.COutNet[o];
                        if (n >= 0 && m.NetFinite[n] && min * m.COutRate[o] * dt > m.NetCap[n] - _netLevel[n]) fits = false;
                    }
                want = fits ? min : 0;
            }
            _p.ConvWant[c] = want;
            _cHeld[c] = want >= 1 ? HeldNone : held;
            _cHeldNet[c] = want >= 1 ? -1 : heldNet;
        }

        // heat: the outside air now, each volume's heater and radiator asks (HeatWear.cs)
        PoseHeat(Rates.OutsideK(d0, sols, hour));

        // works: who is at each this tick, counted from the colonists (Build.cs); maintenance jobs the same way (HeatWear.cs)
        if (m.WorkCount > 0) CountWork();
        if (m.JobCount > 0) CountJobs();

        // demands
        PoseAirtime();
        WentDark();
        for (int d = 0; d < m.DemandCount; d++)
        {
            _p.DNet[d] = m.DNet[d]; _p.DBand[d] = m.DKind[d] == 0 ? FillBand(m.DConv[d], _dBand[d], _p.DBand[d]) : _dBand[d]; _p.DConv[d] = m.DConv[d]; _p.DOwner[d] = m.DOwner[d];
            int idx = m.DIndex[d];
            switch (m.DKind[d])
            {
                case 0: // converter input at full run
                    _p.DFull[d] = m.CInRate[idx] * dt;
                    _p.DMin[d] = m.CMinLoad[m.DConv[d]];
                    if (_cDark[m.DConv[d]]) _p.DMin[d] = Math.Max(_p.DMin[d], m.Spine.StartShare * Math.Min(1, _p.ConvWant[m.DConv[d]]));   // enough to be worth starting (PowerPicture.cs)
                    break;
                case 1: // place power
                    _p.DFull[d] = Stopped(m.PBuilding[idx]) ? 0 : m.PPowerW[idx] * dt;
                    _p.DMin[d] = 0;
                    break;
                case 2: // crew of a site
                {
                    int n = _siteAlive[idx];
                    double rate = d == m.CrewDemandO2[idx] ? m.CrewO2 : d == m.CrewDemandWater[idx] ? m.CrewWater : m.CrewFood * Portion;
                    _p.DFull[d] = n * rate * dt;
                    _p.DMin[d] = 0;
                    break;
                }
                case 3: // airlock pump, while a cycle waits, and the suit pumps
                    _p.DFull[d] = SuitPumpW(idx) * dt * (Stopped(m.ABuilding[idx]) ? 0 : 1) + (_lockQueue[idx] > 0 && !Stopped(m.ABuilding[idx]) ? Math.Min(_lockQueue[idx], m.APorts[idx]) * m.APumpW[idx] * dt : 0); // a pump per suitport cycling
                    _p.DMin[d] = 0;
                    break;
                case 4: // a work's tools, for the crew at it
                    _p.DFull[d] = _wWorkers[idx] > 0 && CanProgress(idx) ? _wWorkers[idx] * m.WToolsW[idx] * dt : 0;
                    _p.DMin[d] = 0;
                    break;
                case 5: // a site's material: what the crew waiting at its source can carry, up to the room in its store
                    _p.DFull[d] = m.MAir[idx] >= 0 ? AirPipeAskKg(idx, dt) : _mWaiting[idx] > 0 ? Math.Min(Math.Min(_mWaiting[idx] * m.MCrate[idx], MatRoom(idx)), SrcKg(idx)) : PackAskKg(idx, dt);   // or what a rover packs there for a far site (FieldWork.cs)
                    _p.DMin[d] = 0;
                    break;
                case 6: // a volume's heater up to the life support floor: no switch reaches it, only the solver
                    _p.DFull[d] = _volLsAsk[idx] * dt;
                    _p.DMin[d] = 0;
                    break;
                case 7: // the rest of the way to comfort, in the homes band
                    _p.DFull[d] = _volCfAsk[idx] * dt;
                    _p.DMin[d] = 0;
                    break;
                case 17: // the same two from the reactor's heat (HeatWear.cs)
                case 18:
                    _p.DFull[d] = (m.DKind[d] == 17 ? _volPipeLsAsk : _volPipeCfAsk)[idx] * dt;
                    _p.DMin[d] = 0;
                    break;
                case 8: // the radiator's pump, as hard as the heat it has to shed
                    _p.DFull[d] = RadPumpAskW(idx) * dt;
                    _p.DMin[d] = 0;
                    break;
                case 9: // spares: what the crew waiting at the site's pad still need for their repairs
                    _p.DFull[d] = _siteSparesAsk[idx];
                    _p.DMin[d] = 0;
                    break;
                case 12: // a patch kit: for whoever stands at the pad to mend a holed room (Hull.cs)
                    _p.DFull[d] = PatchAskKg(idx);
                    _p.DMin[d] = 0;
                    break;
                case 13: // a patched room's refill, from the tanks (Hull.cs)
                case 14: // and from the rooms next door
                    _p.DFull[d] = RefillAskKg(idx, m.DKind[d] == 13, dt);
                    _p.DMin[d] = 0;
                    break;
                case 15: // airtime for the lab's results and the crew's calls home (Comms.cs)
                case 16:
                    _p.DFull[d] = AirtimeAskGb(idx, m.DKind[d] == 16, dt);
                    _p.DMin[d] = 0;
                    break;
                case 11: // a haul pickup's store: the vehicle loading there, as fast as it loads, up to the room in its cargo (Haul.cs)
                    _p.DFull[d] = LoadAskKg(idx, dt);
                    _p.DMin[d] = 0;
                    break;
                case 10: // a pad's charging post: the vehicle on its bay, as fast as post and vehicle allow, up to the room in its battery (Vehicles.cs)
                    _p.DFull[d] = DockAskJ(idx, dt);
                    _p.DMin[d] = 0;
                    break;
            }
        }
    }

    // =============================================================================================
    // apply: move what the solver granted, run converters, bodies, leaks, the airlock, wear
    // =============================================================================================

    void Apply()
    {
        var m = M;
        double dt = m.Dt;

        Array.Copy(_level, _levelBefore, m.StoreCount);

        // stores: per net, what came out of the store and what went in
        _loadW = 0;
        for (int n = 0; n < m.NetCount; n++)
        {
            double fromStore = _r.FromStore[n], toStore = _r.ToStore[n];
            bool energy = m.ResKind[m.NetRes[n]] == ResourceKind.Energy;
            if (fromStore > 0) TakeFromNet(n, fromStore / _p.EffOut[n]);
            if (toStore > 0) PutInNetByRoom(n, toStore * _p.EffIn[n]);
            if (energy)
            {
                double used = _r.FromFree[n] + fromStore;
                _eGen += _r.FromFree[n] + toStore;
                _eUsed += used;
                _eLoss += toStore * (1 - _p.EffIn[n]) + fromStore * (1 / _p.EffOut[n] - 1);
                _eCurtailed += _r.Curtailed[n];
                if (m.NetOwner[n] < 0) _loadW += used / dt;
            }
        }

        // converters: outputs at their run
        for (int c = 0; c < m.ConvCount; c++)
        {
            double run = _r.ConvRun[c];
            if (run <= 0) continue;
            TrayRun(c, run, dt);
            if (m.CPool[c] >= 0) run *= Yield(c);   // an ice well's pool has sunk: less water for the same power (Pool.cs)
            for (int k = 0; k < m.COutCount[c]; k++)
            {
                int o = m.COutStart[c] + k;
                double amt = run * m.COutRate[o] * dt;
                int n = m.COutNet[o];
                if (n < 0) { if (m.COutVent[o] == m.BedsVent) _soilKg[m.CSoil[c]] += amt; else _vented[m.COutVent[o]] += amt; }
                else { PutInNet(n, amt); _made[m.NetRes[n]] += amt; }
            }
            for (int k = 0; k < m.CInCount[c]; k++)
            {
                int i = m.CInStart[c] + k;
                if (m.CInVent[i] >= 0) _vented[m.CInVent[i]] -= run * m.CInRate[i] * dt; // taken in from outside: the vent ledger's column runs negative
            }
            if (m.CGround[c] >= 0) _groundDug[m.CGround[c]] += run * m.CGroundRate[c] * dt;
        }

        if (m.PlConv.Length > 0) PoolStep(dt);

        // bodies: what each site's crew got, and what leaves them
        int S = m.SiteId.Length;
        bool night = IsNight(LocalHour), nightShift = IsNight((LocalHour - _nightShiftH + 24.0) % 24.0);   // bedtime now, for each shift
        double eats = Portion;
        double gasR = m.Data.Law("gas_constant"), tempK = m.Data.Law("cabin_temp");
        HomesTick(dt);
        for (int s = 0; s < S; s++)
        {
            int alive = _siteAlive[s];
            if (alive == 0 || m.CrewDemandO2[s] < 0) continue;
            double gO2 = Share(m.CrewDemandO2[s]), gW = Share(m.CrewDemandWater[s]), gF = Share(m.CrewDemandFood[s]);
            double co2 = alive * dt * (gO2 * m.CrewO2 + gF * eats * m.CrewCo2FromFood);
            double dirty = alive * dt * (gW * m.CrewWater + gF * eats * m.CrewMetabolicWater);
            double solids = alive * dt * gF * eats * m.CrewSolids;
            PutInNet(m.SiteNet[s, m.ResCo2], co2);
            PutInNet(m.SiteNet[s, m.ResWaterDirty], dirty);
            PutInNet(m.SiteNet[s, m.ResWaste], solids);

            int airNet = m.SiteNet[s, m.ResO2];
            double ppO2 = Gas.PressurePa(NetLevelNow(airNet), m.NetVolume[airNet], tempK, m.ResMolar[m.ResO2], gasR);
            int co2Net = m.SiteNet[s, m.ResCo2];
            double ppCo2 = Gas.PressurePa(NetLevelNow(co2Net), m.NetVolume[co2Net], tempK, m.ResMolar[m.ResCo2], gasR);
            // bad air is a slope: the share of the band past the hypoxia line or the CO2 danger line, whichever is worse, squared
            double bad = Math.Max(Math.Clamp((_hypoxiaPa - ppO2) / _hypoxiaBandPa, 0, 1), Math.Clamp((ppCo2 - _co2DangerPa) / _co2BandPa, 0, 1));
            if (_siteO2Pa.Length != S) { _siteO2Pa = new double[S]; _siteCo2Pa = new double[S]; }
            _siteO2Pa[s] = ppO2; _siteCo2Pa[s] = ppCo2;
            _siteDO2[s] = (bad > 0 ? -bad * bad : 1) * dt / _o2EmptyS;
            _siteDWater[s] = (gW >= 1 - 1e-9 ? 1 : gW - 1) * dt / _waterEmptyS;
            _siteDFood[s] = (gF >= 1 - 1e-9 ? 1 : gF - 1) * dt / _foodEmptyS;
        }
        for (int i = 0; i < _alive.Length; i++)
        {
            if (!_alive[i]) continue;
            int s = _home[i];
            _nO2[i] = Math.Clamp(_nO2[i] + _siteDO2[s], 0, 1);
            _nWater[i] = Math.Clamp(_nWater[i] + _siteDWater[s], 0, 1);
            _nFood[i] = Math.Clamp(_nFood[i] + _siteDFood[s], 0, 1);
            RestTick(i, _cNight[i] ? nightShift : night);
            _nWarm[i] = Math.Clamp(_nWarm[i] + WarmDelta(i), 0, 1);
            if (_nO2[i] <= 0 || _nWater[i] <= 0 || _nFood[i] <= 0 || _nWarm[i] <= 0)
            {
                _alive[i] = false; _dead++; _siteAlive[s]--; // the body stays where it fell
                Fall(i, _time + dt);
                RecordDeath(i, s, _time + dt);
            }
        }
        DoseTick(dt);
        OutsideTick(dt);

        // leaks: each air volume loses its share of its own air
        int leakVent = Array.IndexOf(m.VentLabels, "leak");
        for (int i = 0; i < m.StoreCount; i++)
        {
            if (!m.SAir[i] || m.SLeakPerS[i] <= 0) continue;
            double lost = _level[i] * m.SLeakPerS[i] * dt;
            _level[i] -= lost; _vented[leakVent] += lost;
        }

        // holes in the hull: air out, patches on, air back in (Hull.cs)
        HullApply(dt);
        RoomsApply(dt);

        // airlock (special, fenced): the pump runs on what it was granted; a finished cycle loses the vestibule's gas
        int lockVent = Array.IndexOf(m.VentLabels, "airlock");
        for (int a = 0; a < m.ABuilding.Length; a++)
        {
            if (_lockQueue[a] <= 0) continue;
            // the suitport bank: up to one cycle per port at once, all on the same pump share, so they finish in the order they began
            int p0 = m.APortStart[a], active = Math.Min(_lockQueue[a], m.APorts[a]);
            _lockWaitS[a] += (_lockQueue[a] - active) * dt;
            double step = Share(m.AirlockDemand[a]) * dt;
            int cycled = 0;
            for (int k = 0; k < active; k++)
            {
                _lockProgress[p0 + k] += step;
                if (_lockProgress[p0 + k] >= m.ACycleS[a]) cycled++;
            }
            if (cycled == 0) continue;
            for (int k = 0; k < m.APorts[a]; k++) _lockProgress[p0 + k] = k + cycled < active ? _lockProgress[p0 + k + cycled] : 0;
            _lockQueue[a] -= cycled; _lockDone[a] += cycled;
            int s = m.ASite[a];
            double pTotal = 0;
            foreach (int r in new[] { m.ResO2, m.ResN2, m.ResCo2 })
            {
                int n = m.SiteNet[s, r];
                pTotal += Gas.PressurePa(NetLevelNow(n), m.NetVolume[n], tempK, m.ResMolar[r], gasR);
            }
            if (pTotal <= 0) continue;
            foreach (int r in new[] { m.ResO2, m.ResN2, m.ResCo2 })
            {
                int n = m.SiteNet[s, r];
                double share = Math.Min(1, cycled * (1 + SU("seal_gas_more") * SealWorse(a)) * m.AVestibuleM3[a] / m.NetVolume[n] * Math.Min(1, m.APumpDownPa[a] / pTotal));
                double lost = NetLevelNow(n) * share;
                TakeFromNet(n, lost);
                _vented[lockVent] += lost;
            }
        }

        // the lab's job moves as far as its benches ran (Tech.cs)
        if (m.LabBench.Length > 0) LabApply(dt);
        SelfStep();
        WarmStep();
        if (_tick % TierLookTicks == 0) TiersOpen();
        CareApply(dt);
        DarkApply(dt);
        CommsApply(dt);

        // works: the kit the solver let the crew at the pad pick up, and the work done at the sites (Build.cs)
        List<int>? finished = m.WorkCount > 0 ? Work(dt) : null;

        // heat: each volume's new temperature; wear by run hours; the maintenance jobs (HeatWear.cs); dust, reactor age
        ApplyHeat(dt);
        ApplyWear(dt);
        if (m.JobCount > 0) ApplyJobs(dt);
        double dustF = StormDustFactor();
        for (int g = 0; g < m.GBuilding.Length; g++) { if (m.GLaw[g] == 1) { if (dustF > 1 && m.GDustPerSol[g] > 0) _dust[g] *= Math.Pow(_dustStep[g], dustF - 1); } else _dust[g] *= dustF * LuckDust is var fast && fast > 1 ? Math.Pow(_dustStep[g], fast) : _dustStep[g]; _genAge[g] += dt; }

        // Earth: launches, landings (new crew step down here and walk this tick), goals paid (Earth.cs)
        EarthStep(_time + dt);

        // vehicles: charge on their pads, drive their legs, map their strips; drivers get off at the end (Vehicles.cs)
        Vehicles(_time + dt);

        // colonists: walk their legs, take the airlock, go to bed (Walk.cs)
        QuietStep(_time + dt);
        Walk(_time + dt);
        Survey(_time + dt);
        FetchStep();
        CoreStep();
        PeopleStep(_time + dt); // moods, once an hour (People.cs)

        _time += dt;
        _tick++;

        // a finished site stands, a finished teardown is gone: the layout changes, so the model does, and the picture with it
        if (finished is { Count: > 0 })
        {
            Finish(finished);
            Preview();
        }
    }

    // =============================================================================================
    // observe: ledgers balance, no negative stock
    // =============================================================================================

    void Observe()
    {
        var m = M;
        for (int i = 0; i < m.StoreCount; i++)
        {
            double v = _level[i];
            if (v >= 0) continue;
            double scale = Math.Max(1, double.IsInfinity(m.SCap[i]) ? Math.Abs(_netLevel[m.SNet[i]]) : m.SCap[i]);
            if (!(v >= -1e-9 * scale))   // written so that a NaN fails, here and in every ledger below
                throw new LedgerException($"negative stock: {m.BId[m.SBuilding[i]]} {m.ResId[m.SRes[i]]} = {v} at tick {_tick}");
            // float rounding only: book it so the ledger stays exact
            if (m.ResKind[m.SRes[i]] == ResourceKind.Energy) _energyRounding -= v; else if (m.ResKind[m.SRes[i]] == ResourceKind.Points) _msIn -= v; else if (m.ResKind[m.SRes[i]] != ResourceKind.Data) _massRounding -= v;
            _level[i] = 0;
        }
        double massErr = MassNow() + _vented.Sum() - _mass0 - _massRounding - _landedKg;
        if (!(Math.Abs(massErr) <= 1e-9 * Math.Max(1, _mass0 + _landedKg)))
            throw new LedgerException($"mass ledger off by {massErr} kg at tick {_tick}");
        double msErr = MsError();
        if (!(Math.Abs(msErr) <= 1e-9 * Math.Max(1, _msIn)))
            throw new LedgerException($"Mission Support ledger off by {msErr} MS at tick {_tick}");
        double energyErr = EnergyError();
        if (!(Math.Abs(energyErr) <= 1e-9 * Math.Max(1, Math.Max(_eGen, _stored0))))
            throw new LedgerException($"energy ledger off by {energyErr} J at tick {_tick}");
        double vErr = VehicleEnergyError();
        if (!(Math.Abs(vErr) <= 1e-9 * Math.Max(1, Math.Max(_vEIn, _vE0))))
            throw new LedgerException($"vehicle energy ledger off by {vErr} J at tick {_tick}");
        double haulErr = AllCargoKg() - (_haulLoadedKg - _haulTippedKg);
        if (!(Math.Abs(haulErr) <= 1e-9 * Math.Max(1, _haulLoadedKg)))
            throw new LedgerException($"haul ledger off by {haulErr} kg at tick {_tick}");
        double heatErr = HeatError();
        if (!(Math.Abs(heatErr) <= 1e-9 * Math.Max(1, Math.Max(Math.Max(_heatIn, _heatOut), Math.Abs(_heat0)))))
            throw new LedgerException($"heat ledger off by {heatErr} J at tick {_tick}");
    }

    // =============================================================================================
    // helpers
    // =============================================================================================

    public double LocalHour
    {
        get
        {
            double h = M.Data.Law("start_hour") + _time / M.SolS * 24.0;
            return h % 24.0;
        }
    }

    /// <summary>Switched off by the player: asks for nothing, makes nothing. A broken part stops on its own (WearFactor); heaters and radiators have no switch.</summary>
    bool Stopped(int b) => _bOff[b];

    double LocalHourAt(double t) => (M.Data.Law("start_hour") + t / M.SolS * 24.0) % 24.0;

    double Share(int d) => _p.DFull[d] > 0 ? _r.Grant[d] / _p.DFull[d] : 1;

    double NetLevelNow(int n)
    {
        double sum = 0;
        for (int k = M.NetStoreStart[n]; k < M.NetStoreStart[n + 1]; k++) sum += _level[M.NetStoreList[k]];
        return sum;
    }

    /// <summary>Takes an amount from a net's stores, in proportion to what each holds.</summary>
    void TakeFromNet(int n, double amount)
    {
        int s0 = M.NetStoreStart[n], s1 = M.NetStoreStart[n + 1];
        double total = 0;
        for (int k = s0; k < s1; k++) total += _level[M.NetStoreList[k]];
        if (total <= 0) { if (amount > 1e-12) throw new LedgerException($"took {amount} from empty net {M.ResId[M.NetRes[n]]}"); return; }
        double f = amount / total;
        for (int k = s0; k < s1; k++) { int i = M.NetStoreList[k]; _level[i] -= f >= 1 ? _level[i] : _level[i] * f; }
    }

    /// <summary>Puts an amount into a net: air by volume, finite stores by room; what does not fit spills outside.</summary>
    void PutInNet(int n, double amount)
    {
        if (amount <= 0) return;
        int s0 = M.NetStoreStart[n], s1 = M.NetStoreStart[n + 1];
        if (s0 == s1) { _vented[_spillVent] += amount; return; }
        if (M.NetHeap[n] is var heap and >= 0) { _level[heap] += amount; return; }
        if (M.SAir[M.NetStoreList[s0]])
        {
            double vol = M.NetVolume[n];
            for (int k = s0; k < s1; k++) { int i = M.NetStoreList[k]; _level[i] += amount * M.SVolume[i] / vol; }
            return;
        }
        PutInNetByRoom(n, amount);
    }

    void PutInNetByRoom(int n, double amount)
    {
        if (M.NetHeap[n] is var heap and >= 0) { _level[heap] += amount; return; }
        int s0 = M.NetStoreStart[n], s1 = M.NetStoreStart[n + 1];
        double room = 0;
        for (int k = s0; k < s1; k++) { int i = M.NetStoreList[k]; room += Math.Max(0, M.SCap[i] - _level[i]); }
        double put = Math.Min(amount, room);
        if (room > 0)
            for (int k = s0; k < s1; k++) { int i = M.NetStoreList[k]; _level[i] += put * Math.Max(0, M.SCap[i] - _level[i]) / room; }
        double spill = amount - put;
        if (spill > 0)
        {
            if (M.ResKind[M.NetRes[n]] == ResourceKind.Energy)
            {
                if (spill > 1e-9 * Math.Max(1, M.NetCap[n])) throw new LedgerException("energy spilled from a full battery: the solver should have curtailed it");
                _energyRounding -= spill; // rounding only
            }
            else if (M.ResKind[M.NetRes[n]] != ResourceKind.Data) _vented[_spillVent] += spill;
        }
    }

    /// <summary>All the colony's mass that has not left it: stores, buildings standing, kits at sites and in the crew's hands.</summary>
    double MassNow()
    {
        double sum = MassInStores() + _builtKg;
        foreach (double k in _mHave) sum += k;
        foreach (double c in _cCarry) sum += c;
        foreach (double j in _jSpares) sum += j;
        sum += AllCargoKg() + SoilMassKg();
        return sum;
    }

    double MassInStores()
    {
        double sum = 0;
        for (int i = 0; i < M.StoreCount; i++) if (M.ResKind[M.SRes[i]] is ResourceKind.Mass or ResourceKind.Gas) sum += _level[i];
        return sum;
    }

    double EnergyInStores()
    {
        double sum = 0;
        for (int i = 0; i < M.StoreCount; i++) if (M.ResKind[M.SRes[i]] == ResourceKind.Energy) sum += _level[i];
        return sum;
    }

    double EnergyError() => _eGen - _eUsed - _eLoss - (EnergyInStores() - _stored0) + _energyRounding;
}

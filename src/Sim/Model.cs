using MarsColony.Data;
using MarsColony.Snapshot;
using MarsColony.Laws;

namespace MarsColony.Sim;

/// <summary>
/// The colony's shape, compiled from data and the layout: buildings, their parts as flat arrays, the nets and the demand
/// template. Immutable: when the layout changes (a building placed, finished, torn down), the colony compiles a new one and
/// carries its state across by key (Colony.Relayout). A forecast copy shares it until its own layout changes. Mutable state lives in
/// <see cref="Colony"/>.
/// </summary>
internal sealed class Model
{
    public readonly GameData Data;
    public readonly Spine Spine;
    int? _industryBand;
    public int IndustryBand => _industryBand ??= Array.IndexOf(Spine.Bands, "industry");
    public readonly int Bands;
    public readonly double Dt, SolS, DayS, YearS;

    // resources
    public readonly string[] ResId;
    public readonly double[] ResSitesLeaveKg;    // building sites leave this much of it in store (spine sites_leave_kg)
    public readonly string[] ResSaved, CSaved;   // the ids of the resources and the names of the converters as a save of this round has them (Save.cs); the same as ResId and CName but for one read as it was
    public readonly ResourceKind[] ResKind;
    public readonly double[] ResMolar;
    public readonly int ResO2Tank;                 // the O2 tanks, and when filling them waits for spare power (spine store_targets spare_fill; null: never)
    public readonly StoreTarget? O2Spare;
    public readonly int ResPower, ResO2, ResCo2, ResN2, ResWaterClean, ResWaterDirty, ResFood, ResWaste, ResCompost, ResSpares, ResScrap, ResMs;
    /// <summary>Every resource's words for the player, from data (one map, shared by every snapshot).</summary>
    public readonly IReadOnlyDictionary<string, ResourceLabel> Labels;

    // sites
    public readonly string[] SiteId;
    /// <summary>The map (World layer), the site plan's: Nav reads its blocked cells.</summary>
    public readonly MarsColony.World.WorldMap World;
    /// <summary>The map with this layout's levelled ground on it (World/Land.cs); each building's level and levelling work (s).</summary>
    public readonly MarsColony.World.Land Land;
    public readonly double[] BZ, BLevelS;

    /// <summary>The ground of a layout: every building's pad, and the pads of those since taken down (x0, y0, x1, y1, z each).</summary>
    internal static MarsColony.World.Land LandOf(GameData data, MarsColony.World.WorldMap world, IReadOnlyList<LayoutEntry> layout, double[] oldPads)
        => new(world, oldPads.Chunk(5).Select(p => new LevelPad(p[0], p[1], p[2], p[3], p[4])).Concat(layout.Select(e => e.Pad(data))));
    public readonly double[] SiteX, SiteY;
    public readonly int[,] SiteNet; // [site, resource] -> net, -1 if none

    // buildings
    public readonly string[] BId, BKind, BName;
    /// <summary>
    /// Nobody asks what comes first: what is placed says it. The way with the largest share of its kinds of building laid out or standing,
    /// and of two that are as far, the one begun first (a building's number goes up with every one placed).
    /// So following HALE-9's list never turns it round, and placing something of another way can.
    /// </summary>
    static string WayOf(GameData data, string[] ids, string[] kinds)
    {
        static int No(string id) => int.TryParse(id.AsSpan(id.LastIndexOf('-') + 1), out int n) ? n : 0;
        string best = ""; double far = 0; int since = 0;
        foreach (var path in data.Steps.Steps.Where(d => d.Path != null && d.Place != null).GroupBy(d => d.Path!))
        {
            var of = path.Select(d => d.Place!).Distinct().ToArray();
            int have = 0, first = int.MaxValue;
            foreach (var kind in of)
            {
                int at = int.MaxValue;
                for (int b = 0; b < kinds.Length; b++) if (kinds[b] == kind) at = Math.Min(at, No(ids[b]));
                if (at < int.MaxValue) { have++; first = Math.Min(first, at); }
            }
            double share = (double)have / of.Length;
            if (have > 0 && (share > far + 1e-9 || share > far - 1e-9 && first < since)) (best, far, since) = (path.Key, share, first);
        }
        return best;
    }

    /// <summary>Skeleton: the way the player builds along (steps.json path), "" while nothing of any is laid out.</summary>
    public readonly string Way;
    public readonly int[] BSite, BBand;
    public readonly int[] BVolume;      // its air volume's heat index, -1 if none
    public readonly int[] BCools;  // a radiator panel: the building whose waste heat it sheds (-1: none in reach, or not a panel)
    public readonly int[] GPanels; // per generator: radiator panels standing that shed for it
    public readonly double[] BX, BY, BRot, BHalfX, BHalfY; // centre in world metres; half sizes of the upright box round it
    public readonly TurnedBox[] BBox;   // its shape as it stands, at its angle
    public readonly double[] BOpen, BShutIn; // a home's view from its windows: the share open (NaN: no windows), and how shut in it feels, 0 to 1 (Outlook.cs)
    public readonly bool[] BIndoor;     // has an air volume: a pressurised room
    public readonly bool[] BSwitchable; // has something a switch turns off (a converter, a generator, a place or a special)
    /// <summary>A field building past rules.ride_beyond_m from its site's home: nobody walks there, a driver takes a vehicle with a trailer (Sim/FieldWork.cs).</summary>
    public readonly bool[] BRide;
    public readonly bool[] BFar;     // stands more than carry ride_from_m from the nearest room, where vehicles are: its repairs go by rover (FieldWork.cs), and nobody strolls out to it
    public readonly int[] RideList;
    // ice wells (Pool.cs): per pool its building, heat it holds liquid (J), loss (W), water per metre it sinks (kg), the depth that halves its yield;
    // the pool a converter works on (-1), whether it is the one that keeps it warm, and the converters that have one
    public readonly int[] PlBuilding, PlConv, CPool;
    public readonly double[] PlFullJ, PlLossW, PlKgPerM, PlScaleM;
    public readonly bool[] CKeeps;
    public readonly string[] BFieldOf; // the field building whose own grid it is wired to, by id ("" for none)
    public readonly int[] BLead;       // the building a trip to it drives to: the field building it is wired to, else itself
    public readonly bool[] BField;      // an own-grid building out in the field (a dig site): left out of the site's walking grid (walks to it are far walks)
    public readonly int[] BAirlock;     // airlock index, -1 if not an airlock
    public readonly byte[] BState;      // LayoutEntry.Standing, UnderWay (a site), ComingDown or Stripping
    public readonly int[] BWork;        // its work (a site or a teardown), -1 if it stands
    public readonly int[] BTend;        // its tend seat (a standing building with a work seat), -1 if none
    public readonly int[] BOperate;     // its operate seat (a plant run by crew at it), -1 if none
    public int BuildingCount => BId.Length;
    /// <summary>What this building stores stays in it, and in use, until the crew have it down. Not a room (its air and stores go first), nor one out in the field with nets of its own.</summary>
    static bool StoresTillDown(BuildingDef def, bool field) => !def.Pressurised && !field;
    public bool StoresTillDown(int b) => StoresTillDown(BDef[b], BField[b]);
    /// <summary>A standing radiator panel (a heat part that serves another kind).</summary>
    public bool IsPanel(int b) => BState[b] == LayoutEntry.Standing && Data.Buildings[BKind[b]].NearKind != null;
    /// <summary>How many panels generator g's rated output takes; 0 for one with no panel kind (it sheds by its own radiator).</summary>
    public int PanelsFull(int g)
    {
        double one = double.PositiveInfinity;   // the smallest panel is the unit they are counted in
        foreach (var d in Data.Buildings.Values)
            if (d.NearKind == BKind[GBuilding[g]]) one = Math.Min(one, Rates.MachineRadiatorW(Data, d.Parts.First(p => p.Type == PartType.Heat)));
        return double.IsInfinity(one) ? 0 : (int)Math.Ceiling(GRatedW[g] * GThermalRatio[g] / one - 1e-9);
    }

    // works: sites and teardowns (ARCHITECTURE.md section 2: a site is a temporary store with a target plus a work seat)
    public readonly int[] WBuilding, WSite, WSeats, WToolDemand;
    public readonly double[] WNeedS, WToolsW;
    public readonly int[] WMatStart, WMatEnd; // its materials (a site's stores with a target: the Earth kit and the Mars materials)

    // materials: one store per thing a site takes in, filled by its own pickup demand in the construction band
    public readonly int[] MAir;           // per material: the cabin gas it becomes when its site is done (an upgraded room's extra air, piped in, never carried), -1 for all others
    public readonly int[] MWork, MRes, MNet, MSource, MPickup; // source: the building the crew fetch it from (the pad, the steel rack...), -1 if none stands
    public readonly double[] MCap, MCrate;
    public readonly bool[] MIsKit;
    public readonly string[] MKey;                              // building id # resource: survives a relayout
    public int MatCount => MWork.Length;
    /// <summary>What the commonest repair takes in spares (kg), 0 if nothing wears.</summary>
    public readonly double CommonRepairKg;
    public readonly bool[] WDown;
    public int WorkCount => WBuilding.Length;
    public readonly int BuildFirstBand;   // what a site marked "Build first" ranks as against a plant's seat (spine band_of.build_first)
    public readonly int[] SiteWorkStart, SiteWorkList; // per site: its works in layout order

    // tend seats: standing buildings with a work seat (the grow module's racks)
    public readonly int[] TBuilding, TSeats;
    public readonly int[] SiteTendStart, SiteTendList;

    // operate seats: plants whose converters run only as far as crew sit at them (a work seat that serves "operate")
    /// <summary>Per seat: the share its building runs at with nobody at it for long (0: a plant, which stops), and the power its crew share is raised to (under 1: the first ones do the most).</summary>
    public readonly double[] OEmptyRun, OCurve;
    /// <summary>Per seat, with a robotics kit on the machine (upgrades.json "rounds"): the share it runs at alone (0: no kit), how long after a visit the next is due, when it slows and when it stops, and how long a visit takes (s).</summary>
    public readonly double[] OAlone, OVisitEveryS, OVisitSlowS, OVisitStopS, OVisitS;
    /// <summary>How well a building is looked after (spine work): the gain on the crew at it, the time constant (s), and the care auto crew come at and leave at.</summary>
    public readonly double CareGain, CareFadeS, CareCall, CareStay;
    public readonly int[] OBuilding, OSeats, OWork;   // OWork: the seat's kind of work for the crew's priorities (WorkKind.Operate or WorkKind.Dig)
    public readonly int[] OConvStart, OConvEnd, ODemand; // its building's converters (contiguous), and the first one's first demand (-1: none)
    public readonly int[] SiteOpStart, SiteOpList;

    // keys that survive a relayout: a store or generator is its building's id and its place among that building's parts
    public readonly string[] SKey, GKey;
    public readonly bool[] ResIsKit;
    public readonly SitePlan Sites;

    // nets
    public readonly int[] NetRes;
    public readonly int[] NetSite;
    /// <summary>Per net: the own-grid building (a dig site) whose own net it is, -1 for a site's net. The colony's alarms and power picture skip these.</summary>
    public readonly int[] NetOwner;
    public readonly double[] NetVolume;      // m3 of air (gas nets)
    public readonly double[] NetCap;         // finite store capacity
    /// <summary>The room of a store of a resource with no limit (a heap on open ground): finite so the sums stay plain numbers, never reached.</summary>
    public const double NoLimitKg = 1e12;
    public readonly int[] NetHeap;           // the store what comes into this net goes to first: the newest marked heap spot (-1: none)
    public readonly bool[] NetFinite;
    public readonly double[] NetEffIn, NetEffOut;
    public readonly double[] NetFillKg, NetDrainKg; // NaN = no target
    public readonly bool[] NetDrainVentsOnly; // the drain target holds back only converters with a vent output (spine drain_vents_only)
    /// <summary>[resource] Nobody is sent to a plant for this feed until so much of it lies there to work on (s at the machine's full rate; spine batch_h): it only trickles in.</summary>
    public readonly double[] ResBatchS;
    public readonly bool[] ResSideLine;          // nobody waits for it (spine side_line)
    /// <summary>The items with a stock level, who makes them and of what (Stocks.cs).</summary>
    internal readonly StockMap Stocks;
    public readonly int[]? NetWaitNet;             // [net] a net whose makers wait while this other one is low (spine waits_for), -1 none; null if none
    public readonly double[]? NetWaitKg;           // [net] how low (kg)
    public readonly double[]? NetFillBand;          // [net * Bands + band]: a band's own fill target (kg, spine fill_to_frac_by_band), NaN where it keeps NetFillKg; null if none has one
    public readonly double[]? NetKeepEachKg;        // [net * Bands + band]: what stays in a store for each person at its site, out of the band's reach (spine store_targets keep_per_person_kg), null if none has it
    public readonly int[] NetStoreStart, NetStoreList;
    public int NetCount => NetRes.Length;

    // stores (finite stores and the gas columns of air volumes)
    public readonly int[] SBuilding, SRes, SNet;
    public readonly double[] SCap, SChargeW, SDischargeW, SVolume, SLeakPerS;
    /// <summary>Per store: the share of its capacity a battery built during play holds when it stands up (its own arrival_charge, or the spine's); 0 for anything else.</summary>
    public readonly double[] SArrives;
    public readonly bool[] SAir;
    public int StoreCount => SNet.Length;

    // converters
    public readonly int[] CBuilding;
    public readonly string[] CName;
    public readonly double[] CMinLoad;
    /// <summary>It runs on over the stock level of what it makes (part "past_level": the scrap crucible, or the lathe's swarf would fill its bin and stop it).</summary>
    public readonly bool[] CPastLevel;
    /// <summary>Per converter: its place by age, 0 the oldest (Ages).</summary>
    public readonly int[] CAge;
    public readonly int[] CGround; public readonly double[] CGroundRate; // per converter: the ground patch its intake digs (-1 none), kg/s dug at full run
    public readonly double[] GroundCapKg;                                 // per ground patch: the soil it holds at the start (area x depth_m x soil_density_kg_m3); past GroundPatchCount, per map deposit
    public readonly int GroundPatchCount;
    /// <summary>A finite patch's name for the player: the ground kind's (data/ground.json), or "icy regolith deposit" for a map deposit.</summary>
    public string GroundName(int p)
    {
        if (p >= GroundPatchCount) return World.Scout.Deposits[p - GroundPatchCount].Family + " deposit";
        string kind = Sites.Ground[p].Kind;
        return Data.Ground.TryGetValue(kind, out var gd) ? gd.Name : kind;
    }                                 // the scenario's patches; index GroundPatchCount + k is map deposit k (World Scouting.Deposits)
    public readonly int[] CInStart, CInCount, CInRes, CInNet, CInVent; public readonly double[] CInRate; // an intake: CInRes -1, CInVent its label
    public readonly int[] COutStart, COutCount, COutNet, COutVent; public readonly double[] COutRate;
    public readonly string[] VentLabels;
    public int ConvCount => CBuilding.Length;

    // generators
    public readonly int[] GBuilding, GNet, GLaw; // 0 solar, 1 fission, 2 wind
    public readonly double[] GThermalRatio, GRadiatorW, GCleanS; // waste heat per W out (0: none to shed), what its radiator sheds (W), crew-seconds to clean it (0: none)
    /// <summary>Per generator: the run of its heat pipe to the main hab (m; 0: none) and what that loses on the way (W).</summary>
    public readonly double[] GPipeM, GPipeLossW;
    public readonly int ResHeat;   // -1 in a colony as it was before the pipe
    public readonly int[] VDemandPipe;   // per volume: its first ask for reactor heat (life support; comfort comes right after it), -1 on a site without a pipe
    public readonly int[] GWear, CWear;                          // the wear part a generator or converter wears with, -1 if none
    /// <summary>What a place of use is for (UServes).</summary>
    internal const byte UseWash = 0, UseExercise = 1, UseMeet = 2;
    /// <summary>Places people use in their own time (Leisure.cs), per place: building, what for, spots, a session (s), the extra body heat of one
    /// using it (W), its volume, the converter its use runs. CUse: per converter, the place whose use runs it, -1 none. BUse: per building.</summary>
    public readonly int[] UBuilding, USeats, UVolume, UConv, CUse, BUse;
    public readonly byte[] UServes;
    public readonly double[] UStayS, UBodyW;
    public readonly int[] COperate;                              // the operate seat a converter's run waits on, -1 if it runs without crew
    public readonly double[] CHeatShare;                         // share of a converter's power that ends as heat where it stands (data heat_share, default 1)
    /// <summary>Per converter: its science lab role (Rates.LabRole: 0 none, 1 bench, 2 wet bench, 3 fume hood); the lab job sets its want (Tech.cs).</summary>
    public readonly byte[] CLab;
    /// <summary>The dishes to Earth (Comms.cs), per converter: 1 a receiver, 2 a transmitter, and which dish; per dish: its building, receiver and transmitter,
    /// what it sends (GB/s), how long before a flare it hears of it (s), the share of clear-sky sunlight its beam needs, and which airtime
    /// demand its site has. Per demand: the results' and the calls' index.</summary>
    public readonly byte[] CLink; public readonly int[] CDish;
    public readonly int[] LkBuilding, LkReceiver, LkSender, LkAsk, LkResults, LkCalls;
    public readonly double[] LkGbS, LkWarnS, LkBlindBelow;
    /// <summary>The science labs on the tech map: each one's bench converter, wet bench and fume hood (-1 if it has none), and its bench seats.</summary>
    public readonly int[] LabBench, LabDraw, LabBurn, LabSeats;
    /// <summary>Soil beds (Soil.cs), one per building with a "soil" converter: its building, its beds (m2), what they hold at the start (kg). CSoil: per converter, the beds it
    /// digs into or grows in, -1 none; CDigsIn: it digs compost in. BedsVent: the vent label that stands for the beds, -1 with none.</summary>
    public readonly int[] SoBuilding, CSoil; public readonly bool[] CCrop; public readonly double[] SoAreaM2, SoStartKg; public readonly bool[] CDigsIn; public readonly int BedsVent;
    public readonly double SoilRawShare, SoilFullKgM2, SoilScaleKgM2;
    public readonly byte[] CLight; public readonly double[] CLightK; // a crop's light term (Rates.CropLight: 0 none, 1 sunlit, 2 LED fill) and its share of full run per W/m2 of sun
    public readonly double[] GArea, GEff, GDustPerSol, GRatedW, GFadePerYear, GRampS, GLifeYears;
    public readonly double[] GRadius, GHub, GCp, GCutIn, GRated, GCutOut;

    // air volumes' heat (Heat part on a pressurised building): one per volume
    public readonly int[] VBuilding, VSite;
    public readonly double[] VUA, VCap, VHeaterW, VRadM2, VEps, VApproach, VPumpW;
    public readonly int[] VDemandComfort, VDemandPump; // -1 if none
    public int VolumeCount => VBuilding.Length;
    public readonly int[] SiteHomeVolume;  // the volume of the site's first home, -1 if none (the fallback home of a colonist with no bed)
    public readonly double[] VDamp;        // per volume: the share of the outside air's swing its walls see (1 on the surface, less under cover)
    public readonly double GroundMeanK;    // the outside air's year mean (K): what deep ground settles at, and what covered walls see
    // radiation (habitats, 12-21): the cosmic ray dose under each building's shield part, the open ground's for the rest and outdoors
    public readonly double[] BShieldGcm2;  // per building: mass over the crew inside (g/cm2), NaN with no shield part
    public readonly bool[] BHatch;        // per building: a room with a hatch sensor of its own (it can be shut off for a hole)
    public readonly bool[] BShut;         // per building: shut off now
    public readonly double[] BHullM2, BCoverM; // per building: a room's walls (m2) and the soil over it (m)
    public readonly int[] BAirStore;      // per building: its room's first air store (O2, then N2 and CO2), -1 with no room
    public readonly int[] RfBuilding, RfStore, RfTankDemand, RfCabinDemand; // per gas (O2, buffer gas) of each shut room: the room, its air store, and what its refill asks of the tanks and of the rooms next door (Hull.cs)
    public readonly int ResPatch;         // the patch kit resource (events.json hull_strikes), -1 with none
    public readonly int[] SiteKitPad, SiteKitDemand; // per site: the building that holds the patch kits, and the ask of whoever fetches one
    public readonly int FoodBand;           // work in this band and above it goes on in a flare, wherever it is done
    public readonly IReadOnlyDictionary<string, MarsColony.Snapshot.CoverSnap> Covers;   // per kind a covering (upgrades.json covers) goes on: what it does there
    public readonly double[] BFlareShare; // per building: the share of a solar flare's dose that gets in (1 in the open)
    /// <summary>Each building as it is with its upgrades, those upgrades, and the ones every building of a kind has.</summary>
    public readonly BuildingDef[] BDef;
    public readonly string[][] BFits;
    public readonly IReadOnlyList<string> UpgradesAll;
    public readonly double[] BRoomM3;     // per building: what the people in it have to live in (m3): its air less what stands in the way (a sleep place's room_m3)
    public readonly double RoomO2KgM3, RoomN2KgM3;   // what a new room needs of each, kg a m3
    public readonly double[] BVolumeM3;   // per building: the room's air (m3), 0 outdoors
    public readonly double[] BDoseMsvYr;   // per building: the GCR dose inside (mSv a year)
    public readonly double OpenDoseMsvYr;  // the open ground's (a suited colonist outside)
    public readonly double Sigma, SinkK, CrewHeatW;

    // wear parts: each wears one converter (of) or the building's machines; a repair job each
    public readonly int[] WpBuilding;
    public readonly string[] WpName, WpKey;
    public readonly double[] WpLifeS, WpSparesKg, WpRepairS;
    public int WearCount => WpBuilding.Length;

    // maintenance jobs: a repair per wear part (JWear), then a cleaning per panel (JGen); crew work at the building
    /// <summary>The round in which a reactor got a radiator that dust chokes (skeleton 18b): a save from before has no such job (Save.cs).</summary>
    internal const int Save4 = 4;
    public readonly int[] JBuilding, JWear, JGen, JSite, JBand;
    public readonly double[] JSparesKg, JWorkS;
    public readonly string[] JKey;
    public int JobCount => JBuilding.Length;
    public readonly int[] SiteJobStart, SiteJobList;
    public readonly int[] SiteSparesDemand; // per site: the spares pickup at its pad, -1 if none
    public readonly int[] SiteSparesPad;    // per site: the building holding its spares (the cargo pad), -1 if none

    // places
    public readonly int[] PBuilding, PNet, PSite;
    public readonly double[] PSeats, PPowerW;
    public readonly int[] PBand;

    // airlocks (special, fenced: posts a want, never cuts)
    public readonly int[] ABuilding, APowerNet, ASite;
    public readonly double[] APumpW, ACycleS, AVestibuleM3, APumpDownPa;
    public readonly int[] APorts, APortStart;   // suitports per lock (cycles that run at once); each lock's first slot in the per-port arrays
    public readonly double[] AOutX, AOutY;      // the way out of each lock: the unit step from the room it docks on to the lock (axis-snapped)
    public readonly int[] SiteLockStart, SiteLockList; // per site: its airlocks

    // haul pickups: stores a vehicle's cargo loads from (a store part with haul_out), each with its loading demand (kind 11) in its building's band
    public readonly int[] HsStore, HsBuilding, HsDemand;

    // vehicle docks (special vehicle_dock, the charging pad): where a vehicle stands and charges; its draw is a demand in band_of.rover_charging
    public readonly int[] DkBuilding, DkSite, DkDemand;
    public readonly double[] DkChargeW;
    public readonly int[] BDock;                       // per building: its dock index, -1 if none

    // demand template: converter inputs first (contiguous per converter), then places, crew, airlocks
    public readonly int DemandCount;
    public readonly int[] DNet, DConv, DOwner, DBandBase, DKind, DIndex; // kind: 0 conv, 1 place, 2 crew, 3 airlock, 4 work tools, 5 kit pickup, 6 heater (life support), 7 heater (comfort), 8 radiator pump, 9 spares pickup, 10 vehicle charging, 11 vehicle loading
    public readonly int[] DHeatVol;     // power that ends as heat in this volume, -1 if none (heaters included)
    public readonly double[] DHeatShare;
    public readonly string[] DPart;
    public readonly int[] CrewDemandO2, CrewDemandWater, CrewDemandFood; // per site, -1 if none
    public readonly int[] PlaceDemand, AirlockDemand;
    public readonly int[] BPlace;                         // per building: its sleep place, -1 if none (a home)
    /// <summary>Per building: the volume a colonist at it stands in (its own; an airlock's queue, the nearest room; -1 outdoors). Habitats, 12-21.</summary>
    public readonly int[] BStandVolume;
    public readonly double DoseLimitMsv;                  // laws career_dose_limit_msv (the cards show the crew's dose against it)
    public readonly int[] PVolume;                        // per place: its building's air volume, -1 if none
    public readonly int[] SitePlaceStart, SitePlaceList;  // per site: its homes' places, in layout order
    public readonly double[] WSpoilKg; public readonly int[] WSpoilNet; // per work: spoil it digs up over its whole work (kg) and the net it goes to, -1 if none

    // crew body (per second, per person)
    public readonly double CrewO2, CrewWater, CrewFood, CrewCo2FromFood, CrewMetabolicWater, CrewSolids;

    /// <summary>The converters' order by age, read off their buildings' ids, so it is the same after a load and in any layout order. What the
    /// colony started with is oldest (all of one age: the scenario's order decides), then as the player placed them: an id ends in a count
    /// that only goes up (Colony.NewId), and a building made bigger keeps its own. Inside one building, its parts as data/ lists them.</summary>
    int[] Ages()
    {
        var old = BuildingAge();
        var age = new int[ConvCount];
        int place = 0;
        foreach (int c in Enumerable.Range(0, ConvCount).OrderBy(c => old(BId[CBuilding[c]])).ThenBy(c => BId[CBuilding[c]], StringComparer.Ordinal).ThenBy(c => c)) age[c] = place++;
        return age;
    }

    /// <summary>How old a building is by its id: the lower, the older.</summary>
    Func<string, long> BuildingAge()
    {
        var start = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var id in Sites.StartIds) start.TryAdd(id, start.Count);
        return id => start.TryGetValue(id, out int k) ? k : long.TryParse(id.AsSpan(id.LastIndexOf('-') + 1), out long n) ? start.Count + n : long.MaxValue;
    }

    /// <param name="keepVents">The vent labels of the model this one replaces, kept first and in order: the ledger's columns outlive the converters.</param>
    public Model(GameData data, SitePlan plan, IReadOnlyList<LayoutEntry> layout, IReadOnlyList<string>? keepVents = null, double[]? oldPads = null, IReadOnlyList<string>? upgrades = null, int joined = int.MaxValue, bool bareTeardowns = false)
    {
        UpgradesAll = upgrades ?? Array.Empty<string>();
        Data = data; Spine = data.Spine; Bands = Spine.Bands.Length; Sites = plan;
        Dt = data.Law("tick"); SolS = data.Law("sol_length"); DayS = data.Law("earth_day"); YearS = data.Law("earth_year");

        // what came into the game later stands at the end, so a save made before it counts the others as they are (Save.cs)
        ResId = data.Resources.Values.Where(r => r.Joined <= joined).OrderBy(r => r.Joined).ThenBy(r => r.Was ?? r.Id, StringComparer.Ordinal).Select(r => r.Id).ToArray();
        ResSaved = ResId.Select(r => data.Resources[r].IdAsOf(joined)).ToArray();
        ResKind = ResId.Select(r => data.Resources[r].Kind).ToArray();
        ResBatchS = ResId.Select(r => Spine.StoreTargets.TryGetValue(r, out var t) ? t.BatchH * 3600 : 0).ToArray();
        ResSideLine = ResId.Select(r => Spine.StoreTargets.TryGetValue(r, out var t) && t.SideLine).ToArray();
        ResSitesLeaveKg = ResId.Select(r => Spine.StoreTargets.TryGetValue(r, out var t) ? t.SitesLeaveKg : 0).ToArray();
        ResMolar = ResId.Select(r => data.Resources[r].MolarMass).ToArray();
        ResIsKit = ResId.Select(r => data.Resources[r].IsKit).ToArray();
        int R(string id) { int i = Array.IndexOf(ResId, id); return i >= 0 ? i : throw new DataException($"resource '{id}' missing from resources.json"); }
        ResO2Tank = R("o2_bottled"); O2Spare = data.Spine.StoreTargets.TryGetValue("o2_bottled", out var o2t) && o2t.SpareBand >= 0 ? o2t : null;
        ResPower = R("power"); ResO2 = R("o2"); ResCo2 = R("co2"); ResN2 = R("n2");
        ResHeat = Array.IndexOf(ResId, "heat");
        ResWaterClean = R("water_clean"); ResWaterDirty = R("water_dirty"); ResFood = R("food"); ResWaste = R("waste"); ResCompost = R("compost"); ResSpares = R("spares"); ResScrap = R("scrap"); ResMs = R(data.Earth.MsResource);
        var labels = new Dictionary<string, ResourceLabel>(StringComparer.Ordinal);
        int order = 0;
        foreach (var rd in data.Resources.Values)
            labels[rd.Id] = new ResourceLabel(rd.Id, rd.Name, rd.Name.Length > 1 && char.IsLower(rd.Name[1]) ? char.ToLowerInvariant(rd.Name[0]) + rd.Name[1..] : rd.Name,
                rd.Store, rd.Tip, rd.Cell, order++) { PieceKg = rd.PieceKg, Pieces = rd.Pieces, Plain = rd.Plain, Won = rd.Won };
        Labels = labels;
        Sigma = data.Law("stefan_boltzmann"); SinkK = data.Law("radiator_sink_k"); CrewHeatW = data.Crew.Need("heat_w");

        var links = plan.Links;
        int S = plan.Id.Length;

        SiteId = plan.Id; SiteX = plan.X; SiteY = plan.Y; World = plan.World;
        Land = LandOf(data, World, layout, oldPads ?? Array.Empty<double>());
        BZ = layout.Select(e => e.Z).ToArray(); BLevelS = layout.Select(e => e.LevelS).ToArray();

        // ---- join sites per resource through conduits (union-find)
        int nr = ResId.Length;
        var parent = new int[nr, S];
        for (int r = 0; r < nr; r++) for (int s = 0; s < S; s++) parent[r, s] = s;
        int Find(int r, int s) { while (parent[r, s] != s) { parent[r, s] = parent[r, parent[r, s]]; s = parent[r, s]; } return s; }
        foreach (var l in links)
        {
            var def = data.Buildings.TryGetValue(l.Kind, out var d) ? d : throw new DataException($"link kind '{l.Kind}' is not a building");
            int a = Array.IndexOf(SiteId, l.From), b = Array.IndexOf(SiteId, l.To);
            if (a < 0 || b < 0) throw new DataException($"link {l.From}-{l.To}: unknown site");
            foreach (var part in def.Parts.Where(p => p.Type == PartType.Conduit))
            {
                int r = R(part.Resource ?? throw new DataException($"{l.Kind}: conduit needs a resource"));
                int ra = Find(r, a), rb = Find(r, b);
                if (ra != rb) parent[r, Math.Max(ra, rb)] = Math.Min(ra, rb);
            }
        }
        SiteNet = new int[S, nr];
        var netRes = new List<int>(); var netSite = new List<int>();
        var rootNet = new Dictionary<(int, int), int>();
        for (int s = 0; s < S; s++)
            for (int r = 0; r < nr; r++)
            {
                int root = Find(r, s);
                if (!rootNet.TryGetValue((r, root), out int n)) { n = netRes.Count; rootNet[(r, root)] = n; netRes.Add(r); netSite.Add(root); }
                SiteNet[s, r] = n;
            }
        // a room shut off for a hole (Hull.cs): the air in it is on nets of its own; its machines, cables and pipes stay on the site's
        var shutNet = new Dictionary<(int Entry, int Res), int>();
        // own-grid buildings (a dig site out in the field): their parts get nets of their own, one per resource they touch, never the site's
        // (panels and batteries wired to one share its nets: the group is the field building's id)
        var ownNet = new Dictionary<(string Group, int Res), int>();
        static string GroupOf(LayoutEntry e) => e.Field.Length > 0 ? e.Field : e.Id;
        var netOwner = new List<int>();
        for (int n = 0; n < netRes.Count; n++) netOwner.Add(-1);
        for (int e = 0; e < layout.Count; e++)
        {
            var pe = layout[e];
            if (pe.State != LayoutEntry.Standing || !data.Buildings.TryGetValue(pe.Kind, out var od) || !od.OwnGrid && pe.Field.Length == 0) continue;
            var touched = new SortedSet<int>();
            foreach (var part in od.Parts)
            {
                if (part.Type == PartType.Store && part.Resource is { } sr && sr != "kits") touched.Add(R(sr));
                if (part.Type is PartType.Generator or PartType.Place) touched.Add(ResPower);
                if (part.Type == PartType.Converter)
                    foreach (var f in part.In.Concat(part.Out)) if (f.Resource != null) touched.Add(R(f.Resource));
            }
            foreach (int r in touched) if (!ownNet.ContainsKey((GroupOf(pe), r))) { ownNet[(GroupOf(pe), r)] = netRes.Count; netRes.Add(r); netSite.Add(pe.Site); netOwner.Add(e); }
        }
        for (int e = 0; e < layout.Count; e++)
            if (layout[e].Shut)
                foreach (int r in new[] { ResO2, ResN2, ResCo2 }) { shutNet[(e, r)] = netRes.Count; netRes.Add(r); netSite.Add(layout[e].Site); netOwner.Add(e); }
        NetRes = netRes.ToArray(); NetSite = netSite.ToArray(); NetOwner = netOwner.ToArray();
        int N = NetRes.Length;

        // ---- buildings and parts
        var bId = new List<string>(); var bKind = new List<string>(); var bName = new List<string>();
        var bSite = new List<int>(); var bBand = new List<int>(); var bVol = new List<int>();
        var cLink = new List<byte>(); var lkB = new List<int>(); var lkC = new List<int>(); var lkRate = new List<double>(); var lkWarn = new List<double>(); var lkBlind = new List<double>();
        var gTr = new List<double>(); var gRadW = new List<double>(); var gClean = new List<double>(); var gPipe = new List<double>(); var gWear = new List<int>(); var cWear = new List<int>(); var cHeat = new List<double>(); var cLight = new List<byte>(); var cLightK = new List<double>(); var cLab = new List<byte>();
        var vB = new List<int>(); var vS = new List<int>(); var vUA = new List<double>(); var vCap = new List<double>(); var vHeat = new List<double>();
        var vDamp = new List<double>();
        var vRad = new List<double>(); var vEps = new List<double>(); var vApp = new List<double>(); var vPump = new List<double>();
        var wpB = new List<int>(); var wpName = new List<string>(); var wpKey = new List<string>(); var wpLife = new List<double>(); var wpSp = new List<double>(); var wpRep = new List<double>();
        var panels = new List<(int B, string Serves, double Reach, double ShedW)>();
        var bX = new List<double>(); var bY = new List<double>(); var bRot = new List<double>(); var bHx = new List<double>(); var bHy = new List<double>(); var bBox = new List<TurnedBox>();
        var bIndoor = new List<bool>(); var bField = new List<bool>(); var bFieldOf = new List<string>(); var bSwitch = new List<bool>(); var bAirlock = new List<int>();
        var bState = new List<byte>(); var bWork = new List<int>(); var bTend = new List<int>();
        var wB = new List<int>(); var wS = new List<int>(); var wSeats = new List<int>(); var wM0 = new List<int>(); var wM1 = new List<int>();
        var wSpoil = new List<double>(); var wSpoilNet = new List<int>();
        var wNeed = new List<double>(); var wTools = new List<double>(); var wDown = new List<bool>();
        var mAir = new List<int>(); var mW = new List<int>(); var mR = new List<int>(); var mN = new List<int>(); var mCap = new List<double>(); var mCrate = new List<double>(); var mKit = new List<bool>(); var mKey = new List<string>();
        var tB = new List<int>(); var tSeats = new List<int>();
        var uB = new List<int>(); var uS = new List<byte>(); var uSeats = new List<int>(); var uStay = new List<double>(); var uBody = new List<double>(); var uC = new List<int>(); var cUse = new List<int>(); var bUse = new List<int>();
        var oB = new List<int>(); var oSeats = new List<int>(); var oWork = new List<int>(); var oEmpty = new List<double>(); var oAlone = new List<PartDef>(); var oCurve = new List<double>(); var bOp = new List<int>(); var cOp = new List<int>(); var oC0 = new List<int>(); var oC1 = new List<int>();
        var sKey = new List<string>(); var gKey = new List<string>(); var cInVent = new List<int>();
        var gRad = new List<double>(); var gHub = new List<double>(); var gCp = new List<double>(); var gCi = new List<double>(); var gRt = new List<double>(); var gCo = new List<double>();
        var sB = new List<int>(); var sR = new List<int>(); var sN = new List<int>(); var sCap = new List<double>();
        var sArr = new Dictionary<int, double>(); var sCh = new List<double>(); var sDis = new List<double>(); var sVol = new List<double>(); var sLeak = new List<double>(); var sAir = new List<bool>();
        var netEff = new double[N]; var netEffSet = new bool[N];
        var cB = new List<int>(); var cName = new List<string>(); var cSaved = new List<string>(); var cMin = new List<double>(); var cPast = new List<bool>();
        var cGround = new List<int>(); var cGroundRate = new List<double>();
        var cInS = new List<int>(); var cInC = new List<int>(); var inRes = new List<int>(); var inNet = new List<int>(); var inRate = new List<double>();
        var cOutS = new List<int>(); var cOutC = new List<int>(); var outNet = new List<int>(); var outVent = new List<int>(); var outRate = new List<double>();
        var vents = new List<string>(keepVents ?? Array.Empty<string>()); // the kept columns first, so every index points into VentLabels
        var gB = new List<int>(); var gN = new List<int>(); var gL = new List<int>();
        var gA = new List<double>(); var gE = new List<double>(); var gD = new List<double>(); var gW = new List<double>(); var gF = new List<double>(); var gRa = new List<double>(); var gLi = new List<double>();
        var pB = new List<int>(); var pN = new List<int>(); var pS = new List<int>(); var pSeats = new List<double>(); var pW = new List<double>(); var pBand = new List<int>();
        var aB = new List<int>(); var aN = new List<int>(); var aS = new List<int>(); var aW = new List<double>(); var aC = new List<double>(); var aV = new List<double>(); var aP = new List<double>(); var aPorts = new List<int>();
        var dkB = new List<int>(); var dkS = new List<int>(); var dkW = new List<double>();
        var bDock = new List<int>();
        var startLevels = new List<(int store, double kg)>();
        StartStore = new List<(int, double)>();

        double gasR = data.Law("gas_constant"), tempK = data.Law("cabin_temp");
        int Vent(string label) { int i = vents.IndexOf(label); if (i < 0) { i = vents.Count; vents.Add(label); } return i; }

        BuildFirstBand = Spine.BandIndex(Spine.BandOf["build_first"]);
        int construction = Spine.BandIndex(Spine.BandOf.TryGetValue("construction", out var bc) ? bc : "industry");
        var hsS = new List<int>(); var hsB = new List<int>();
        var plB = new List<int>(); var plJ = new List<double>(); var plW = new List<double>(); var plM = new List<double>(); var plS = new List<double>();
        var soB = new List<int>(); var soA = new List<double>(); var soK = new List<double>(); var cSoil = new List<int>(); var cDigs = new List<bool>(); var cCrop = new List<bool>();
        (SoilRawShare, SoilFullKgM2, SoilScaleKgM2) = (data.Law("soil_raw_share"), data.Law("soil_full_kg_m2"), data.Law("soil_scale_kg_m2"));
        var cPool = new List<int>(); var cKeeps = new List<bool>();
        int groundN = plan.Ground.Length;
        var bDef = new List<BuildingDef>(); var bFits = new List<string[]>();
        for (int entry = 0; entry < layout.Count; entry++)
        {
            var pb = layout[entry];
            {
                int s = pb.Site;
                var def = data.Building(pb.Kind, pb.FitList, UpgradesAll).AsOf(joined, data.Resources);   // with its upgrades on (Data/Upgrades.cs)
                int b = bId.Count;
                bool field = def.OwnGrid || pb.Field.Length > 0, own = field && pb.State == LayoutEntry.Standing;
                int NetOf(int r) => own ? ownNet[(GroupOf(pb), r)] : SiteNet[s, r];
                bField.Add(field); bFieldOf.Add(pb.Field);
                int famBand = Spine.BandIndex(Spine.FamilyBand[def.Family]);
                bool standing = pb.State == LayoutEntry.Standing;
                bId.Add(pb.Id); bKind.Add(def.Id); bDef.Add(def); bFits.Add(pb.FitList); bName.Add(def.Name); bSite.Add(s); bBand.Add(standing ? famBand : construction);
                bState.Add(pb.State);
                bX.Add(pb.X); bY.Add(pb.Y); bRot.Add(pb.Rot);
                var box = TurnedBox.Of(def, pb.X, pb.Y, pb.Rot);
                bBox.Add(box); bHx.Add(box.Ex); bHy.Add(box.Ey);
                bIndoor.Add(standing && def.Pressurised);
                bSwitch.Add(standing && (def.Special != null || def.Parts.Any(p => p.Type is PartType.Converter or PartType.Generator or PartType.Place)));
                bAirlock.Add(standing && def.Special?.Kind == "airlock" ? aB.Count : -1);
                bTend.Add(-1); bOp.Add(-1); bUse.Add(-1); bDock.Add(-1);
                int storeOrdinal = 0, genOrdinal = 0;
                void StorePart(PartDef part)
                {
                    if (part.Resource == "kits")
                    {
                        // a cargo pad: one store per kit, each up to capacity_kg; start "kits:<kind>" counts whole kits
                        double cap = part.Need("capacity_kg");
                        for (int kr = 0; kr < ResId.Length; kr++)
                        {
                            if (!ResIsKit[kr]) continue;
                            sKey.Add($"{pb.Id}#{storeOrdinal++}");
                            sB.Add(b); sR.Add(kr); sN.Add(SiteNet[s, kr]); sCap.Add(cap); sCh.Add(double.PositiveInfinity); sDis.Add(double.PositiveInfinity);
                            sVol.Add(0); sLeak.Add(0); sAir.Add(false);
                            string kind = ResId[kr][4..];
                            if (pb.Start != null && pb.Start.TryGetValue("kits:" + kind, out var count))
                            {
                                double kg = count * data.Buildings[kind].Cost.KitKg;
                                if (kg > cap) throw new DataException($"{pb.Id}: {count} {kind} kits ({kg} kg) are over its {cap} kg");
                                startLevels.Add((sN.Count - 1, kg));
                            }
                        }
                        return;
                    }
                    int r = R(part.Resource ?? throw new DataException($"{def.Id}: store needs a resource"));
                    int n = NetOf(r);
                    if (standing && part.Get("haul_out", 0) > 0) { hsS.Add(sN.Count); hsB.Add(b); }
                    sKey.Add($"{pb.Id}#{storeOrdinal++}");
                    int si = sN.Count;
                    if (ResKind[r] == ResourceKind.Energy)
                    {
                        double cap = part.Need("capacity_kwh") * 3.6e6;
                        double rt = part.Need("round_trip");
                        sCap.Add(cap); sCh.Add(part.Need("charge_kw") * 1000); sDis.Add(part.Need("discharge_kw") * 1000);
                        double eff = Math.Sqrt(rt);
                        if (netEffSet[n] && Math.Abs(netEff[n] - eff) > 1e-12) throw new DataException($"{def.Id}: batteries on one net must share a round trip (M1)");
                        netEff[n] = eff; netEffSet[n] = true;
                        sArr[si] = Math.Clamp(part.Get("arrival_charge", data.Spine.BatteryArrivalCharge), 0, 1);
                        if (pb.Start != null && pb.Start.TryGetValue("power_frac", out var f)) startLevels.Add((si, f * cap));
                    }
                    else
                    {
                        double cap = data.Resources[ResId[r]].NoLimit ? NoLimitKg
                            : part.Need(ResKind[r] switch { ResourceKind.Points => "capacity", ResourceKind.Data => "capacity_gb", _ => "capacity_kg" });
                        sCap.Add(cap); sCh.Add(double.PositiveInfinity); sDis.Add(double.PositiveInfinity);
                        if (pb.Start != null && pb.Start.TryGetValue(ResId[r] + "_kg", out var kg))
                        {
                            if (kg > cap) throw new DataException($"{pb.Id}: start {ResId[r]} {kg} kg is over its {cap} kg");
                            startLevels.Add((si, kg));
                        }
                    }
                    sB.Add(b); sR.Add(r); sN.Add(n); sVol.Add(0); sLeak.Add(0); sAir.Add(false);
                }
                void GeneratorPart(PartDef part)
                {
                    gB.Add(b); gN.Add(NetOf(ResPower)); gKey.Add($"{pb.Id}#{genOrdinal++}");
                    gRad.Add(0); gHub.Add(0); gCp.Add(0); gCi.Add(0); gRt.Add(0); gCo.Add(0);
                    gTr.Add(0); gRadW.Add(double.PositiveInfinity); gWear.Add(-1); gClean.Add(part.Get("clean_h", 0) * 3600); gPipe.Add(0);
                    if (part.Law == "solar")
                    {
                        gL.Add(0); gA.Add(part.Need("area_m2")); gE.Add(part.Need("cell_efficiency")); gD.Add(part.Get("dust_loss_per_sol", 0));
                        gW.Add(0); gF.Add(0); gRa.Add(0); gLi.Add(double.PositiveInfinity);
                    }
                    else if (part.Law == "fission")
                    {
                        gL.Add(1); gA.Add(0); gE.Add(0); gD.Add(joined >= Save4 ? part.Get("dust_loss_per_sol", 0) : 0);   // its radiator: only a storm dusts it (Colony.cs)
                        gW.Add(part.Need("rated_kw") * 1000); gF.Add(part.Get("fade_per_year", 0)); gRa.Add(part.Get("ramp_h", 0) * 3600); gLi.Add(part.Get("life_years", double.PositiveInfinity));
                    }
                    else if (part.Law == "wind")
                    {
                        gL.Add(2); gA.Add(0); gE.Add(0); gD.Add(0); gW.Add(0); gF.Add(0); gRa.Add(0); gLi.Add(double.PositiveInfinity);
                        int g = gRad.Count - 1;
                        gRad[g] = part.Need("rotor_radius_m"); gHub[g] = part.Need("hub_height_m"); gCp[g] = part.Need("power_coefficient");
                        gCi[g] = part.Need("cut_in_m_s"); gRt[g] = part.Need("rated_m_s"); gCo[g] = part.Need("cut_out_m_s");
                    }
                    else throw new DataException($"{def.Id}: unknown generator law '{part.Law}'");
                }
                string? useOf = null; IReadOnlyList<string>? opOf = null;
                if (!standing)
                {
                    // a site or a teardown: no parts of its own yet (or any more), only the work: a kit store with a target and a seat
                    bWork.Add(wB.Count);
                    bVol.Add(-1);
                    wB.Add(b); wS.Add(s);
                    bool strip = pb.State == LayoutEntry.Stripping, down = strip || pb.State == LayoutEntry.ComingDown;
                    double carry = data.Crew.Need("carry_kg");
                    void Mat(int r, double kg, double crate, bool kit, int air = -1)
                    {
                        mAir.Add(air);
                        mW.Add(wB.Count - 1); mR.Add(r); mN.Add(SiteNet[s, air == ResO2 ? ResO2 : r]); mCap.Add(kg); mCrate.Add(crate); mKit.Add(kit); mKey.Add($"{pb.Id}#{ResId[r]}");
                    }
                    wM0.Add(mW.Count);
                    if (!down)
                    {
                        if (def.KitResource != null) Mat(R(def.KitResource), def.Cost.KitKg, Math.Min(def.Cost.KitKg / Math.Max(1, def.Cost.Crates), carry), true);
                        foreach (var (res, kg) in def.Cost.At(PipeKm(def, pb.X, pb.Y, SiteX[s], SiteY[s])).Local.OrderBy(x => data.Resources[x.Key].Was ?? x.Key, StringComparer.Ordinal)) Mat(R(res), kg, carry, false);
                        // an upgraded room is lived in, so it can't stand shut and fill as a new one does: its extra air is
                        // piped in before it opens (Hull.cs AirPipeAskKg): buffer gas from the tanks, oxygen from the cabin beside it, which the O2 machines top up
                        if (def.Upgrades != null && def.AirM3 - data.Buildings[def.Upgrades].AirM3 is var more and > 0)
                            foreach (var (gas, tank) in new[] { (ResO2, "o2_bottled"), (ResN2, "n2_bottled") }) Mat(R(tank), more * Rates.RoomAirKgM3(data, ResId[gas]), carry, false, gas);
                    }
                    wM1.Add(mW.Count);
                    // digging: the ground moved (dig_m3) at crew.json dig_m3_per_crew_h adds to the crew hours; the spoil left over goes to the
                    // site's spoil_to net as the work goes (Build.cs Work), only while it is going up
                    double digH = def.Cost.DigM3 > 0 ? def.Cost.DigM3 / data.Crew.Need("dig_m3_per_crew_h") : 0;
                    // levelling the ground it stands on (World/Land.cs) comes on top, only while it is going up
                    wNeed.Add(Math.Max(Dt, (def.Cost.CrewHours + digH) * 3600 * (strip ? data.Salvage.WorkShare : down ? Spine.TeardownShare : 1) + (down ? 0 : pb.LevelS)));
                    wSpoil.Add(down ? 0 : def.Cost.SpoilM3 * (def.Cost.SpoilM3 > 0 ? data.Law("regolith_bulk_density") : 0));
                    wSpoilNet.Add(!down && def.Cost.SpoilTo != null ? SiteNet[s, R(def.Cost.SpoilTo)] : -1);
                    wSeats.Add(def.Cost.Crew); wTools.Add(def.Cost.PowerKw * 1000); wDown.Add(down);
                    // coming down: it runs nothing and nobody mends it, but it is still there till the work is done, and the work can be called off.
                    // So how worn, dusty and old its parts are stays on the books (stripped, the wear decides the spares it gives), and out of
                    // doors what it stores stays in it and in use. A room was emptied before the work began
                    // (bareTeardowns: as saves from before 28 Dec 2026 have it, only the wear of what is stripped: Save.cs)
                    int nth = 0;
                    if (down && def.Fit == null)
                        foreach (var part in def.Parts)
                            if (part.Type == PartType.Wear && (strip || !bareTeardowns))
                            {
                                wpB.Add(b); wpKey.Add($"{pb.Id}#w{nth++}"); wpName.Add(part.Of ?? def.Name);
                                wpLife.Add(part.Need("life_run_h") * 3600); wpSp.Add(part.Get("spares_kg", 0)); wpRep.Add(Math.Max(Dt, part.Need("repair_h") * 3600));
                            }
                            else if (bareTeardowns) continue;
                            else if (part.Type == PartType.Generator) GeneratorPart(part);
                            else if (part.Type == PartType.Store && StoresTillDown(def, field)) StorePart(part);
                    continue;
                }
                bWork.Add(-1);
                int c0 = cB.Count, g0 = gB.Count;
                if (def.Special is { Kind: "melt_pool" } mp)
                {
                    int dep = def.Digs != null ? plan.World.Scout.DepositAt(pb.X, pb.Y, def.DigsFamily!) : -1;
                    double ice = dep >= 0 ? plan.World.Scout.Deposits[dep].WaterFraction : 1;
                    plB.Add(b); plJ.Add(mp.Need("pool_kg") * data.Law("ice_latent_heat")); plW.Add(mp.Need("loss_kw") * 1000);
                    plM.Add(mp.Need("pool_area_m2") * data.Law("ice_density") * ice); plS.Add(mp.Need("depth_scale_m"));
                }
                var bed = def.Parts.FirstOrDefault(p => p.Law == Rates.Soil);
                if (bed != null) { soB.Add(b); soA.Add(bed.Need("area_m2")); soK.Add(pb.Start?.GetValueOrDefault("soil_kg") ?? 0); }
                PartDef? heatPart = null; bool hasVolume = false;
                var wearParts = new List<PartDef>();
                int PartBand(PartDef p) => p.Band != null ? Spine.BandIndex(p.Band) : famBand;
                bool anyPart = false;
                foreach (var part in def.Parts)
                {
                    anyPart = true;
                    switch (part.Type)
                    {
                        case PartType.Wear:
                            wearParts.Add(part);
                            break;
                        case PartType.Heat:
                            if (heatPart != null) throw new DataException($"{def.Id}: one heat part per building");
                            heatPart = part;
                            break;
                        case PartType.Store:
                            StorePart(part);
                            break;
                        case PartType.AirVolume:
                        {
                            hasVolume = true;
                            double vol = part.Need("volume_m3");
                            double leak = part.Get("leak_per_sol", 0) / SolS;
                            foreach (int r in new[] { ResO2, ResN2, ResCo2 })
                            {
                                sKey.Add($"{pb.Id}#{storeOrdinal++}");
                                sB.Add(b); sR.Add(r); sN.Add(pb.Shut ? shutNet[(entry, r)] : SiteNet[s, r]); sCap.Add(double.PositiveInfinity);
                                sCh.Add(double.PositiveInfinity); sDis.Add(double.PositiveInfinity); sVol.Add(vol); sLeak.Add(leak); sAir.Add(true);
                            }
                            break;
                        }
                        case PartType.Converter:
                        {
                            int c = cB.Count;
                            cB.Add(b); cName.Add(part.Name ?? def.Name); cSaved.Add(part.NameAsOf(joined) ?? def.Name);
                            int under = def.SitsOn != null ? Placement.GroundUnder(def, pb.X, pb.Y, pb.Rot, plan.Ground) : -1;
                            string intakeOf = "intake_" + def.SitsOn;
                            (double Total, double Frac)? split = null;
                            if (def.Digs != null)
                            {
                                // a dig site: its intake digs the deposit under it (a patch index past the ground patches), and the deposit's own
                                // water fraction splits what it digs between its water and rest outputs (the data's rates are the nominal grade)
                                int dep = plan.World.Scout.DepositAt(pb.X, pb.Y, def.DigsFamily!);
                                under = dep >= 0 ? groundN + dep : -1;
                                intakeOf = "intake_" + def.Digs;
                                if (dep >= 0 && def.SplitWater != null && def.SplitRest != null && part.Out.Any(f => f.Resource == def.SplitWater))
                                {
                                    double tot = part.Out.Where(f => f.Resource == def.SplitWater || f.Resource == def.SplitRest).Sum(f => f.PerSecond);
                                    split = (tot, plan.World.Scout.Deposits[dep].WaterFraction);
                                }
                            }
                            // a digger on black sand: the magnet keeps more of the same dirt
                            double rich = def.RichOn != null && part.Get("rich_iron_sand_kg_h", 0) is var more2 and > 0 && Placement.Under(def, def.RichOn, pb.X, pb.Y, pb.Rot, plan.Ground) >= 0
                                ? more2 / 3600 - part.Out.Where(f => f.Resource == "iron_sand").Sum(f => f.PerSecond) : 0;
                            // a drill on ice the lab has tested: more or less of the same dirt is ice it can use
                            double iceMore = under >= 0 && under < groundN && def.Digs == null && plan.IceX.TryGetValue(plan.GroundOf[under], out double iceX) ? (iceX - 1) * part.Out.Where(f => f.Resource == "ice").Sum(f => f.PerSecond) : 0;
                            cGround.Add(-1); cGroundRate.Add(0);
                            cPool.Add(def.Special?.Kind == "melt_pool" ? plB.Count - 1 : -1); cKeeps.Add(part.Get("keeps", 0) > 0);
                            cMin.Add(part.Get("min_load", Spine.MinLoadDefault)); cPast.Add(part.Get("past_level", 0) != 0);
                            var (ins, outs) = Rates.ConverterFlows(data, part);
                            // a pipe: warming it draws more the longer it is, and what comes out of it comes out at the site
                            bool toSite = part.Get("to_site", 0) > 0;
                            if (part.Get("power_kw_per_km", 0) is var perKm and > 0) { double more = perKm * 1000 * PipeKm(def, pb.X, pb.Y, SiteX[s], SiteY[s]); ins = ins.Select(f => f.Resource == "power" ? f with { PerSecond = f.PerSecond + more } : f).ToList(); }
                            double massIn = 0, massOut = 0;
                            cInS.Add(inRes.Count);
                            foreach (var f in ins)
                            {
                                if (f.Resource == null)
                                {
                                    // an intake from outside; one of the ground it sits on digs that patch, which counts down
                                    if (under >= 0 && f.Vent == intakeOf) { cGround[c] = under; cGroundRate[c] += f.PerSecond; }
                                    inRes.Add(-1); inNet.Add(-1); cInVent.Add(Vent(f.Vent!)); inRate.Add(f.PerSecond); massIn += f.PerSecond; continue;
                                }
                                int r = R(f.Resource);
                                inRes.Add(r); inNet.Add(NetOf(r)); inRate.Add(f.PerSecond); cInVent.Add(-1);
                                if (ResKind[r] is not (ResourceKind.Energy or ResourceKind.Data)) massIn += f.PerSecond;
                            }
                            cInC.Add(inRes.Count - cInS[c]);
                            cOutS.Add(outNet.Count);
                            foreach (var f in outs)
                            {
                                if (f.Resource == null) { outNet.Add(-1); outVent.Add(Vent(f.Vent!)); double away = f.PerSecond - iceMore; outRate.Add(away); massOut += away; continue; }
                                int r = R(f.Resource);
                                if (ResKind[r] == ResourceKind.Energy) throw new DataException($"{def.Id}: power out of a converter is not in M1");
                                double rate = f.PerSecond;
                                if (rich > 0) rate = f.Resource == "regolith" ? rate - rich : rate + rich;
                                if (f.Resource == "ice") rate += iceMore;
                                if (split is { } sp) rate = f.Resource == def.SplitWater ? sp.Total * sp.Frac : f.Resource == def.SplitRest ? sp.Total * (1 - sp.Frac) : rate;
                                outNet.Add(toSite ? SiteNet[s, r] : NetOf(r)); outVent.Add(-1); outRate.Add(rate); if (ResKind[r] != ResourceKind.Data) massOut += rate;
                            }
                            cOutC.Add(outNet.Count - cOutS[c]);
                            if (Math.Abs(massIn - massOut) > 1e-12 * Math.Max(1e-9, massIn))
                                throw new DataException($"{def.Id} {part.Name}: mass in {massIn * DayS} kg/day != mass out {massOut * DayS} kg/day");
                            ConvBand.Add(PartBand(part));
                            cWear.Add(-1);
                            double heatShare = part.Get("heat_share", 1);
                            if (heatShare < 0 || heatShare > 1) throw new DataException($"{def.Id} {part.Name}: heat_share {heatShare} must be between 0 and 1");
                            cHeat.Add(heatShare);
                            var (lk, lper) = Rates.CropLight(data, part);
                            cLight.Add(lk); cLightK.Add(lper);
                            cSoil.Add(bed != null && part.Law is ("crop" or Rates.Soil) ? soB.Count - 1 : -1); cDigs.Add(part.Law == Rates.Soil); cCrop.Add(part.Law == "crop");
                            // a lab part counts only on a kind the tech map knows (a dummy stand-in with unlock none runs no lab jobs)
                            cLab.Add(data.Tech.NodeOf(def.Id) >= 0 ? Rates.LabRole(part.Law) : (byte)0);
                            cLink.Add(Rates.LinkRole(part.Law));
                            if (cLink[c] == 1)
                            {
                                // a dish: this receiver and the transmitter beside it
                                var tx = def.Parts.FirstOrDefault(p => p.Type == PartType.Converter && Rates.LinkRole(p.Law) == 2) ?? throw new DataException($"{def.Id}: a receiver needs a transmitter (law radio or laser)");
                                lkB.Add(b); lkC.Add(c); lkRate.Add(Rates.ConverterFlows(data, tx).Out.Sum(f => f.PerSecond));
                                lkWarn.Add(tx.Get("flare_warn_h", 0) * 3600); lkBlind.Add(tx.Get("blind_below", 0));
                            }
                            break;
                        }
                        case PartType.Generator:
                            GeneratorPart(part);
                            break;
                        case PartType.Place when part.Serves is "wash" or "exercise" or "meet":
                            // a room people use in their own time (Leisure.cs): the converter it names runs as far as its spots are taken
                            if (bUse[b] >= 0) throw new DataException($"{def.Id}: one place of use per building");
                            bUse[b] = uB.Count; useOf = part.Of ?? throw new DataException($"{def.Id}: a place that serves {part.Serves} names the converter its use runs (of)");
                            uB.Add(b); uS.Add(part.Serves switch { "wash" => UseWash, "meet" => UseMeet, _ => UseExercise }); uSeats.Add(Math.Max(1, (int)part.Need("seats")));
                            uStay.Add(part.Need("session_h") * 3600); uBody.Add(part.Get("body_heat_kw", 0) * 1000);
                            break;
                        case PartType.Place:
                            pB.Add(b); pN.Add(NetOf(ResPower)); pS.Add(s);
                            pSeats.Add(part.Need("seats")); pW.Add(part.Get("power_kw", 0) * 1000); pBand.Add(PartBand(part));
                            if (part.Serves != "sleep") throw new DataException($"{def.Id}: place serves '{part.Serves}': sleep, wash, exercise or meet");
                            break;
                        case PartType.Conduit:
                            break; // conduits join nets above; a placed conduit building joins nothing new in M1
                        case PartType.Shield:
                            break; // read off the definition below (cover over the walls, the dose inside)
                        case PartType.Sensor:
                            if (part.Law != "hatch") throw new DataException($"{def.Id}: a building's sensor is a 'hatch' (a room's leak trip), not '{part.Law}'");
                            break; // read off the definition below (BHatch)
                        case PartType.WorkSeat:
                            if (part.Serves == "operate" && data.Carry.RunsItself(def.Id)) break;   // skeleton: it needs nobody (carry.json self_run)
                            if (part.Serves == "operate")
                            {
                                // a plant: its converters run as far as crew sit here (seats at it / seats)
                                if (bOp[b] >= 0) throw new DataException($"{def.Id}: one operate seat part per building");
                                bOp[b] = oB.Count; opOf = part.Of != null ? part.OfAll : null;
                                double empty = part.Get("empty_run", 0);
                                if (empty is < 0 or >= 1) throw new DataException($"{def.Id}: empty_run is the share it runs at with nobody there: 0 up to 1");
                                oAlone.Add(part);
                                oEmpty.Add(empty); oCurve.Add(part.Get("curve", data.Spine.Work.Curve));
                                oB.Add(b); oSeats.Add(Math.Max(1, (int)part.Need("seats")));
                                int wk = Array.IndexOf(WorkKind.Names, part.Work ?? "operate");
                                if (wk is not (WorkKind.Operate or WorkKind.Dig)) throw new DataException($"{def.Id}: operate seat work '{part.Work}': operate or dig");
                                oWork.Add(wk);
                                break;
                            }
                            if (part.Serves != "tend") throw new DataException($"{def.Id}: work seat serves '{part.Serves}': tend or operate (a site's seat comes from its header)");
                            bTend[b] = tB.Count;
                            tB.Add(b); tSeats.Add((int)part.Need("seats"));
                            break;
                        default:
                            throw new DataException($"{def.Id}: part {part.Type} is not in M1 yet");
                    }
                }
                if (!anyPart) throw new DataException($"{def.Id} has no parts");
                // the seat runs the converter it names ("of"), or every converter of the building
                while (cOp.Count < cB.Count) cOp.Add(bOp[b] >= 0 && (opOf == null || opOf.Contains(cName[cOp.Count])) ? bOp[b] : -1);
                if (bOp[b] >= 0 && !cOp.Skip(c0).Any(x => x >= 0) && !gB.Contains(b)) throw new DataException($"{def.Id}: its operate seat runs '{(opOf == null ? "its converters" : string.Join(", ", opOf))}': no such converter");
                if (bOp[b] >= 0) { oC0.Add(c0); oC1.Add(cB.Count); }
                while (cUse.Count < cB.Count) cUse.Add(bUse[b] >= 0 && cName[cUse.Count] == useOf ? bUse[b] : -1);
                if (bUse[b] >= 0) uC.Add(cUse.FindIndex(c0, x => x >= 0) is var uc && uc >= 0 ? uc : throw new DataException($"{def.Id}: its place runs '{useOf}': no such converter"));
                // heat: an air volume's walls, heater and radiator, or the radiator a machine sheds its waste heat by
                bVol.Add(-1);
                if (hasVolume)
                {
                    var h = heatPart ?? throw new DataException($"{def.Id}: an air volume needs a heat part (its walls and heater)");
                    bVol[b] = vB.Count;
                    vB.Add(b); vS.Add(s);
                    vUA.Add(Rates.WallUA(data, def, h)); vDamp.Add(Rates.CoverDamping(data, Rates.CoverM(def)));
                    vCap.Add(h.Need("heat_capacity_mj_k") * 1e6); vHeat.Add(h.Need("heater_kw") * 1000);
                    vRad.Add(h.Get("radiator_m2", 0)); vEps.Add(h.Get("emissivity", 0.9)); vApp.Add(h.Get("loop_approach_k", 0)); vPump.Add(h.Get("pump_kw", 0) * 1000);
                }
                else if (heatPart is { Serves: { } serves } panel) panels.Add((b, serves, panel.Need("reach_m"), Rates.MachineRadiatorW(data, panel)));   // sheds for the plant it stands by (below)
                else if (heatPart is { } h)
                {
                    double ratio = h.Need("thermal_ratio");
                    if (ratio <= 1) throw new DataException($"{def.Id}: thermal_ratio is heat out per W of power, so above 1");
                    double shed = Rates.MachineRadiatorW(data, h);
                    if (gB.Count == g0) throw new DataException($"{def.Id}: a machine radiator sheds a generator's waste heat; it has none");
                    for (int g = g0; g < gB.Count; g++) { gTr[g] = ratio - 1; gRadW[g] = shed; if (ResHeat >= 0) gPipe[g] = h.Get("pipe_w_m", 0); }
                }
                // wear: a part named by "of" (a converter), else every machine of the building; named ones win
                foreach (var wp in wearParts.OrderBy(w => w.Of != null))
                {
                    int k = wpB.Count;
                    wpB.Add(b); wpKey.Add($"{pb.Id}#w{wearParts.IndexOf(wp)}"); // its place among the building's wear parts, as written
                    wpName.Add(wp.Of ?? def.Name);
                    wpLife.Add(wp.Need("life_run_h") * 3600); wpSp.Add(wp.Get("spares_kg", 0)); wpRep.Add(Math.Max(Dt, wp.Need("repair_h") * 3600));
                    bool any = false;
                    for (int c = c0; c < cB.Count; c++)
                        if (wp.Of == null || cName[c] == wp.Of) { cWear[c] = k; any = true; }
                    if (wp.Of == null)
                        for (int g = g0; g < gB.Count; g++) { gWear[g] = k; any = true; }
                    if (!any) throw new DataException($"{def.Id}: wear part of '{wp.Of ?? "its machines"}' wears nothing (no such converter, or no machines)");
                }
                if (def.Special is { Kind: "vehicle_dock" } dk)
                {
                    bDock[b] = dkB.Count;
                    dkB.Add(b); dkS.Add(s); dkW.Add(dk.Need("charge_kw") * 1000);
                }
                else if (def.Special is { Kind: not "melt_pool" } sp)
                {
                    if (sp.Kind != "airlock") throw new DataException($"{def.Id}: unknown special '{sp.Kind}'");
                    aB.Add(b); aN.Add(SiteNet[s, ResPower]); aS.Add(s);
                    aW.Add(sp.Need("pump_kw") * 1000); aPorts.Add(Math.Max(1, (int)Math.Round(sp.Need("suitports")))); aC.Add(sp.Need("cycle_min") * 60); aV.Add(sp.Need("vestibule_m3")); aP.Add(sp.Need("pump_down_kpa") * 1000);
                }
            }
        }

        // radiator panels: each sheds for one machine of the kind it serves within reach, the nearest that still has heat to lose, else the
        // nearest. Worked out here, when the layout changes: the tick only reads the sum
        BCools = Enumerable.Repeat(-1, bId.Count).ToArray();
        GPanels = new int[gB.Count];
        var one = Data.Buildings.Values.Where(d => d.NearKind != null).GroupBy(d => d.NearKind!, StringComparer.Ordinal)
            .ToDictionary(k => k.Key, k => k.Min(d => Rates.MachineRadiatorW(Data, d.Parts.First(p => p.Type == PartType.Heat))), StringComparer.Ordinal);
        foreach (var (pb, serves, reach, shed) in panels)
        {
            int best = -1; bool bestFull = true; double bestGap = 0;
            for (int g = 0; g < gB.Count; g++)
            {
                int o = gB[g];
                if (bKind[o] != serves || bSite[o] != bSite[pb] || gTr[g] <= 0) continue;
                double gap = bBox[pb].GapTo(bBox[o]).Gap;
                if (gap > reach + 1e-6) continue;
                bool full = gRadW[g] >= gW[g] * gTr[g];
                if (best >= 0 && (full, gap).CompareTo((bestFull, bestGap)) >= 0) continue;
                best = g; bestFull = full; bestGap = gap;
            }
            if (best < 0) continue;
            gRadW[best] += shed; GPanels[best] += Math.Max(1, (int)Math.Round(shed / one.GetValueOrDefault(serves, shed)));   // a field counts as the panels it stands for
            BCools[pb] = gB[best];
        }

        BId = bId.ToArray(); BKind = bKind.ToArray(); BDef = bDef.ToArray(); BFits = bFits.ToArray(); BName = bName.ToArray(); BSite = bSite.ToArray(); BBand = bBand.ToArray(); BVolume = bVol.ToArray();
        Way = WayOf(data, BId, BKind);
        GThermalRatio = gTr.ToArray(); GRadiatorW = gRadW.ToArray(); GCleanS = gClean.ToArray(); GWear = gWear.ToArray(); CWear = cWear.ToArray(); CHeatShare = cHeat.ToArray(); CLight = cLight.ToArray(); CLightK = cLightK.ToArray(); CLab = cLab.ToArray();
        VBuilding = vB.ToArray(); VSite = vS.ToArray(); VUA = vUA.ToArray(); VCap = vCap.ToArray(); VHeaterW = vHeat.ToArray();
        VDamp = vDamp.ToArray();
        VRadM2 = vRad.ToArray(); VEps = vEps.ToArray(); VApproach = vApp.ToArray(); VPumpW = vPump.ToArray();
        WpBuilding = wpB.ToArray(); WpName = wpName.ToArray(); WpKey = wpKey.ToArray(); WpLifeS = wpLife.ToArray(); WpSparesKg = wpSp.ToArray(); WpRepairS = wpRep.ToArray();
        CommonRepairKg = WpSparesKg.Length > 0 ? WpSparesKg.GroupBy(x => x).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key : 0;
        BX = bX.ToArray(); BY = bY.ToArray(); BRot = bRot.ToArray(); BHalfX = bHx.ToArray(); BHalfY = bHy.ToArray(); BBox = bBox.ToArray();
        BIndoor = bIndoor.ToArray(); BSwitchable = bSwitch.ToArray(); BAirlock = bAirlock.ToArray();
        BState = bState.ToArray(); BWork = bWork.ToArray(); BTend = bTend.ToArray();
        BOpen = new double[BId.Length]; BShutIn = new double[BId.Length];
        var stand = new List<Footprint>(BId.Length);
        for (int b = 0; b < BId.Length; b++) stand.Add(new Footprint(BId[b], BKind[b], BX[b], BY[b], BRot[b]));
        for (int b = 0; b < BId.Length; b++)
        {
            BOpen[b] = double.NaN;
            if (BState[b] == LayoutEntry.Standing && Outlook.HasView(BDef[b])) { BOpen[b] = Outlook.Open(data, stand, b); BShutIn[b] = Outlook.ShutIn(data, BOpen[b]); }
        }
        SKey = sKey.ToArray(); GKey = gKey.ToArray(); CInVent = cInVent.ToArray();
        GRadius = gRad.ToArray(); GHub = gHub.ToArray(); GCp = gCp.ToArray(); GCutIn = gCi.ToArray(); GRated = gRt.ToArray(); GCutOut = gCo.ToArray();
        WBuilding = wB.ToArray(); WSite = wS.ToArray(); WSeats = wSeats.ToArray(); WMatStart = wM0.ToArray(); WMatEnd = wM1.ToArray();
        WNeedS = wNeed.ToArray(); WToolsW = wTools.ToArray(); WDown = wDown.ToArray();
        WSpoilKg = wSpoil.ToArray(); WSpoilNet = wSpoilNet.ToArray();
        MAir = mAir.ToArray(); MWork = mW.ToArray(); MRes = mR.ToArray(); MNet = mN.ToArray(); MCap = mCap.ToArray(); MCrate = mCrate.ToArray(); MIsKit = mKit.ToArray(); MKey = mKey.ToArray();
        TBuilding = tB.ToArray(); TSeats = tSeats.ToArray();
        UBuilding = uB.ToArray(); UServes = uS.ToArray(); USeats = uSeats.ToArray(); UStayS = uStay.ToArray(); UBodyW = uBody.ToArray(); UConv = uC.ToArray(); CUse = cUse.ToArray(); BUse = bUse.ToArray();
        UVolume = UBuilding.Select(b => bVol[b]).ToArray();
        OBuilding = oB.ToArray(); OSeats = oSeats.ToArray(); OEmptyRun = oEmpty.ToArray();
        OAlone = oAlone.Select(p => p.Get("alone_run", 0)).ToArray(); OVisitEveryS = oAlone.Select(p => p.Get("visit_every_h", 0) * 3600).ToArray(); OVisitSlowS = oAlone.Select(p => p.Get("visit_slow_h", 0) * 3600).ToArray();
        OVisitStopS = oAlone.Select(p => p.Get("visit_stop_h", 0) * 3600).ToArray(); OVisitS = oAlone.Select(p => p.Get("visit_min", 0) * 60).ToArray();
        OCurve = oCurve.ToArray();
        (CareGain, CareFadeS, CareCall, CareStay) = (24 / data.Spine.Work.CareShiftH, data.Spine.Work.CareFadeSols * SolS, data.Spine.Work.CareCall, data.Spine.Work.CareStay);
        OWork = oWork.ToArray(); BOperate = bOp.ToArray(); COperate = cOp.ToArray(); OConvStart = oC0.ToArray(); OConvEnd = oC1.ToArray();
        SBuilding = sB.ToArray(); SRes = sR.ToArray(); SNet = sN.ToArray(); SCap = sCap.ToArray(); SChargeW = sCh.ToArray();
        SArrives = new double[sN.Count]; foreach (var (si, share) in sArr) SArrives[si] = share;
        SDischargeW = sDis.ToArray(); SVolume = sVol.ToArray(); SLeakPerS = sLeak.ToArray(); SAir = sAir.ToArray();
        CBuilding = cB.ToArray(); CName = cName.ToArray(); CSaved = cSaved.ToArray(); CMinLoad = cMin.ToArray(); CPastLevel = cPast.ToArray();
        CAge = Ages();
        CGround = cGround.ToArray(); CGroundRate = cGroundRate.ToArray();
        // the finite ground: the scenario's patches, then the map's deposits: icy regolith counts in soil (its water / its water fraction), dug by
        // dig sites; a buried glacier in ice, melted by an ice well (its dust stays down the hole)
        GroundCapKg = plan.Ground.Select(g => data.Ground.TryGetValue(g.Kind, out var gd) && gd.Num.TryGetValue("depth_m", out var dep) && gd.Num.TryGetValue("soil_density_kg_m3", out var rho)
            ? g.W * g.D * dep * rho : double.PositiveInfinity)
            .Concat(plan.World.Scout.Deposits.Select(d => d.Family == MarsColony.World.Scouting.IcyRegolith && d.WaterFraction > 0 ? d.WaterKg / d.WaterFraction : d.Family == MarsColony.World.Scouting.BuriedGlacier ? d.WaterKg : double.PositiveInfinity)).ToArray();
        GroundPatchCount = plan.Ground.Length;
        PlBuilding = plB.ToArray(); PlFullJ = plJ.ToArray(); PlLossW = plW.ToArray(); PlKgPerM = plM.ToArray(); PlScaleM = plS.ToArray();
        SoBuilding = soB.ToArray(); SoAreaM2 = soA.ToArray(); SoStartKg = soK.ToArray(); CSoil = cSoil.ToArray(); CDigsIn = cDigs.ToArray(); CCrop = cCrop.ToArray(); BedsVent = vents.IndexOf(Rates.Beds);
        CPool = cPool.ToArray(); CKeeps = cKeeps.ToArray(); PlConv = Enumerable.Range(0, CPool.Length).Where(c => CPool[c] >= 0).ToArray();
        BField = bField.ToArray(); BFieldOf = bFieldOf.ToArray();
        HsStore = hsS.ToArray(); HsBuilding = hsB.ToArray();
        CInStart = cInS.ToArray(); CInCount = cInC.ToArray(); CInRes = inRes.ToArray(); CInNet = inNet.ToArray(); CInRate = inRate.ToArray();
        COutStart = cOutS.ToArray(); COutCount = cOutC.ToArray(); COutNet = outNet.ToArray(); COutVent = outVent.ToArray(); COutRate = outRate.ToArray();
        // the dishes to Earth: a receiver and the transmitter in the same building (Comms.cs)
        CLink = cLink.ToArray(); CDish = new int[CLink.Length]; Array.Fill(CDish, -1);
        LkBuilding = lkB.ToArray(); LkReceiver = lkC.ToArray(); LkSender = new int[lkB.Count]; LkAsk = new int[lkB.Count];
        LkGbS = lkRate.ToArray(); LkWarnS = lkWarn.ToArray(); LkBlindBelow = lkBlind.ToArray();
        for (int a = 0; a < LkBuilding.Length; a++)
            for (int c = 0; c < CLink.Length; c++)
                if (CLink[c] != 0 && CBuilding[c] == LkBuilding[a]) { CDish[c] = a; if (CLink[c] == 2) LkSender[a] = c; }
        // the science labs: one per building with a bench, its wet bench and fume hood beside it (Tech.cs)
        {
            var lb = new List<int>(); var ld = new List<int>(); var lu = new List<int>(); var lseat = new List<int>();
            for (int c = 0; c < CLab.Length; c++)
            {
                if (CLab[c] != 1) continue;
                int b = CBuilding[c], draw = -1, burn = -1;
                for (int k = 0; k < CLab.Length; k++)
                    if (CBuilding[k] == b) { if (CLab[k] == 2) draw = k; else if (CLab[k] == 3) burn = k; }
                lb.Add(c); ld.Add(draw); lu.Add(burn); lseat.Add(BOperate[b] >= 0 ? OSeats[BOperate[b]] : 1);
            }
            LabBench = lb.ToArray(); LabDraw = ld.ToArray(); LabBurn = lu.ToArray(); LabSeats = lseat.ToArray();
        }
        foreach (var fixedLabel in new[] { "leak", "airlock", "spill", "scrap", "intake_excavation", "spoil", "puncture" }) Vent(fixedLabel);
        VentLabels = vents.ToArray();
        GBuilding = gB.ToArray(); GNet = gN.ToArray(); GLaw = gL.ToArray(); GArea = gA.ToArray(); GEff = gE.ToArray(); GDustPerSol = gD.ToArray();
        GRatedW = gW.ToArray(); GFadePerYear = gF.ToArray(); GRampS = gRa.ToArray(); GLifeYears = gLi.ToArray();
        PBuilding = pB.ToArray(); PNet = pN.ToArray(); PSite = pS.ToArray(); PSeats = pSeats.ToArray(); PPowerW = pW.ToArray(); PBand = pBand.ToArray();
        ABuilding = aB.ToArray(); APowerNet = aN.ToArray(); ASite = aS.ToArray(); APumpW = aW.ToArray(); ACycleS = aC.ToArray(); AVestibuleM3 = aV.ToArray(); APumpDownPa = aP.ToArray();
        DkBuilding = dkB.ToArray(); DkSite = dkS.ToArray(); DkChargeW = dkW.ToArray(); BDock = bDock.ToArray();
        APorts = aPorts.ToArray(); APortStart = new int[APorts.Length + 1];
        for (int a = 0; a < APorts.Length; a++) APortStart[a + 1] = APortStart[a] + APorts[a];
        StartStore.AddRange(startLevels);

        // ---- nets: stores, volumes, capacity, efficiency, targets
        NetVolume = new double[N]; NetCap = new double[N]; NetFinite = new bool[N];
        NetHeap = new int[N]; Array.Fill(NetHeap, -1);
        for (int i = 0; i < SNet.Length; i++)
            if (data.Buildings[BKind[SBuilding[i]]].Marked && data.Resources[ResId[SRes[i]]].NoLimit) NetHeap[SNet[i]] = i;
        NetEffIn = new double[N]; NetEffOut = new double[N]; NetFillKg = new double[N]; NetDrainKg = new double[N]; NetDrainVentsOnly = new bool[N];
        var counts = new int[N + 1];
        for (int i = 0; i < SNet.Length; i++) counts[SNet[i] + 1]++;
        for (int n = 0; n < N; n++) counts[n + 1] += counts[n];
        NetStoreStart = (int[])counts.Clone();
        NetStoreList = new int[SNet.Length];
        var cur = (int[])counts.Clone();
        for (int i = 0; i < SNet.Length; i++) NetStoreList[cur[SNet[i]]++] = i;
        for (int i = 0; i < SNet.Length; i++)
        {
            int n = SNet[i];
            if (SAir[i]) NetVolume[n] += SVolume[i]; // each gas net of a pool sums the pool's volumes once
            else { NetCap[n] += SCap[i]; NetFinite[n] = true; }
        }
        for (int n = 0; n < N; n++)
        {
            NetEffIn[n] = NetEffOut[n] = netEffSet[n] ? netEff[n] : 1.0;
            NetFillKg[n] = NetDrainKg[n] = double.NaN;
            int r = NetRes[n];
            if (!Spine.StoreTargets.TryGetValue(ResId[r], out var t)) continue;
            if (t.WaitsFor is { } first && NetOwner[n] < 0 && SiteNet[NetSite[n], R(first)] is var wn and >= 0 && NetStoreStart[wn + 1] > NetStoreStart[wn])
            {
                NetWaitNet ??= Enumerable.Repeat(-1, N).ToArray(); NetWaitKg ??= new double[N];
                NetWaitNet[n] = wn; NetWaitKg[n] = Math.Min(t.WaitsForKg, NetCap[wn]);
            }
            if (ResKind[r] == ResourceKind.Gas)
            {
                if (t.FillToKpa is { } f) NetFillKg[n] = Gas.MassKg(f * 1000, NetVolume[n], tempK, ResMolar[r], gasR);
                if (t.DrainToKpa is { } d) NetDrainKg[n] = Gas.MassKg(d * 1000, NetVolume[n], tempK, ResMolar[r], gasR);
            }
            else
            {
                if (t.FillToFrac is { } f) NetFillKg[n] = f * NetCap[n];
                if (t.DrainToKg is { } d) NetDrainKg[n] = d;
                if (t.DrainToFrac is { } df) NetDrainKg[n] = df * NetCap[n];
                NetDrainVentsOnly[n] = t.DrainVentsOnly;
                if (t.FillToFracByBand is { } fb)
                {
                    NetFillBand ??= Enumerable.Repeat(double.NaN, N * Bands).ToArray();
                    for (int b = 0; b < Bands; b++) NetFillBand[n * Bands + b] = fb[b] * NetCap[n];
                }
                if (t.KeepPerPersonKg is { } rf && NetOwner[n] < 0) {   // a field building's own tank keeps no reserve: nobody drinks there
                     NetKeepEachKg ??= new double[N * Bands]; for (int b = 0; b < Bands; b++) NetKeepEachKg[n * Bands + b] = rf[b]; }
            }
        }

        // ---- crew body, per person per second
        var body = Rates.CrewBody(data);
        (CrewO2, CrewWater, CrewFood, CrewMetabolicWater, CrewSolids) = (body.O2, body.Water, body.Food, body.DirtyWater - body.Water, body.Solids);
        CrewCo2FromFood = body.Co2 - body.O2;

        // ---- demand template
        var dNet = new List<int>(); var dConv = new List<int>(); var dOwner = new List<int>(); var dBand = new List<int>(); var dKind = new List<int>(); var dIdx = new List<int>(); var dPart = new List<string>();
        for (int c = 0; c < CBuilding.Length; c++)
            for (int k = 0; k < CInCount[c]; k++)
            {
                int i = CInStart[c] + k;
                if (CInNet[i] < 0) continue; // an intake from outside: nobody else asks for Mars air
                dNet.Add(CInNet[i]); dConv.Add(c); dOwner.Add(CBuilding[c]); dBand.Add(ConvBand[c]); dKind.Add(0); dIdx.Add(i); dPart.Add(CName[c]);
            }
        PlaceDemand = new int[PBuilding.Length];
        for (int p = 0; p < PBuilding.Length; p++)
        {
            PlaceDemand[p] = dNet.Count;
            dNet.Add(PNet[p]); dConv.Add(-1); dOwner.Add(PBuilding[p]); dBand.Add(PBand[p]); dKind.Add(1); dIdx.Add(p); dPart.Add("Beds");
        }
        CrewDemandO2 = new int[S]; CrewDemandWater = new int[S]; CrewDemandFood = new int[S];
        int ls = Spine.BandIndex(Spine.BandOf.TryGetValue("breathing", out var bb) ? bb : "life_support");
        int lw = Spine.BandIndex(Spine.BandOf.TryGetValue("drinking", out var bw) ? bw : "life_support");
        int lf = Spine.BandIndex(Spine.BandOf.TryGetValue("eating", out var bf) ? bf : "life_support");
        // a site's home is its oldest room with bunks, by its id: the base with a deck more on it is still the base, wherever it stands in the layout now
        var firstPlace = Enumerable.Repeat(-1, S).ToArray();
        var old = BuildingAge();
        foreach (int p in Enumerable.Range(0, PBuilding.Length).OrderBy(p => old(BId[PBuilding[p]])).ThenBy(p => p))
            if (firstPlace[PSite[p]] < 0) firstPlace[PSite[p]] = PBuilding[p];
        int homeOf(int s) => firstPlace[s];
        for (int s = 0; s < S; s++)
        {
            int owner = homeOf(s);
            CrewDemandO2[s] = CrewDemandWater[s] = CrewDemandFood[s] = -1;
            if (owner < 0) continue;
            CrewDemandO2[s] = dNet.Count; dNet.Add(SiteNet[s, ResO2]); dConv.Add(-1); dOwner.Add(owner); dBand.Add(ls); dKind.Add(2); dIdx.Add(s); dPart.Add("Breathing");
            CrewDemandWater[s] = dNet.Count; dNet.Add(SiteNet[s, ResWaterClean]); dConv.Add(-1); dOwner.Add(owner); dBand.Add(lw); dKind.Add(2); dIdx.Add(s); dPart.Add("Drinking");
            CrewDemandFood[s] = dNet.Count; dNet.Add(SiteNet[s, ResFood]); dConv.Add(-1); dOwner.Add(owner); dBand.Add(lf); dKind.Add(2); dIdx.Add(s); dPart.Add("Eating");
        }
        AirlockDemand = new int[ABuilding.Length];
        int la = Spine.BandIndex(Spine.BandOf.TryGetValue("airlock", out var ba) ? ba : "life_support");
        for (int a = 0; a < ABuilding.Length; a++)
        {
            AirlockDemand[a] = dNet.Count;
            dNet.Add(APowerNet[a]); dConv.Add(-1); dOwner.Add(ABuilding[a]); dBand.Add(la); dKind.Add(3); dIdx.Add(a); dPart.Add("Lock pump");
        }
        // heat: each volume's heaters (life support, then comfort) and its radiator pump
        int bHeat = Spine.BandIndex(Spine.BandOf.TryGetValue("heating", out var bh) ? bh : "life_support");
        int bComfort = Spine.BandIndex(Spine.BandOf.TryGetValue("comfort_heat", out var bcf) ? bcf : "homes");
        int bCool = Spine.BandIndex(Spine.BandOf.TryGetValue("cooling", out var bcl) ? bcl : "life_support");
        int V = VBuilding.Length;
        VDemandComfort = new int[V]; VDemandPump = new int[V];
        for (int v = 0; v < V; v++)
        {
            int b = VBuilding[v], net = SiteNet[VSite[v], ResPower];
            dNet.Add(net); dConv.Add(-1); dOwner.Add(b); dBand.Add(bHeat); dKind.Add(6); dIdx.Add(v); dPart.Add("Heater (life support)");
            VDemandComfort[v] = dNet.Count; dNet.Add(net); dConv.Add(-1); dOwner.Add(b); dBand.Add(bComfort); dKind.Add(7); dIdx.Add(v); dPart.Add("Heater (comfort)");
            VDemandPump[v] = -1;
            if (VRadM2[v] <= 0) continue;
            VDemandPump[v] = dNet.Count; dNet.Add(net); dConv.Add(-1); dOwner.Add(b); dBand.Add(bCool); dKind.Add(8); dIdx.Add(v); dPart.Add("Radiator pump");
        }
        // reactor heat: on a site with a pipe every room asks for it in the bands of its heaters (HeatWear.cs: only what is joined to the main hab asks for anything)
        GPipeM = new double[GBuilding.Length]; GPipeLossW = new double[GBuilding.Length];
        var piped = new bool[S];
        for (int g = 0; g < GBuilding.Length; g++)
        {
            if (gPipe[g] <= 0 || homeOf(BSite[GBuilding[g]]) is not (>= 0 and var hab)) continue;
            int r = GBuilding[g];
            piped[BSite[r]] = true;
            GPipeM[g] = Math.Max(0.1, BBox[r].GapTo(BBox[hab]).Gap); GPipeLossW[g] = GPipeM[g] * gPipe[g];
        }
        VDemandPipe = Enumerable.Repeat(-1, V).ToArray();
        for (int v = 0; v < V; v++)
        {
            if (!piped[VSite[v]]) continue;
            int b = VBuilding[v], net = SiteNet[VSite[v], ResHeat];
            VDemandPipe[v] = dNet.Count;
            dNet.Add(net); dConv.Add(-1); dOwner.Add(b); dBand.Add(bHeat); dKind.Add(17); dIdx.Add(v); dPart.Add("Reactor heat (life support)");
            dNet.Add(net); dConv.Add(-1); dOwner.Add(b); dBand.Add(bComfort); dKind.Add(18); dIdx.Add(v); dPart.Add("Reactor heat (comfort)");
        }
        // the spares pickup: crew waiting at a site's pad for spare parts ask for them in the spares band
        int bSpares = Spine.BandIndex(Spine.BandOf.TryGetValue("spares", out var bsp) ? bsp : "industry");
        var pad0 = Enumerable.Repeat(-1, S).ToArray();
        for (int i = 0; i < SRes.Length; i++)
            if (SRes[i] == ResSpares && pad0[BSite[SBuilding[i]]] < 0) pad0[BSite[SBuilding[i]]] = SBuilding[i];
        SiteSparesPad = pad0;
        SiteSparesDemand = Enumerable.Repeat(-1, S).ToArray();
        for (int s = 0; s < S; s++)
        {
            if (pad0[s] < 0) continue;
            SiteSparesDemand[s] = dNet.Count; dNet.Add(SiteNet[s, ResSpares]); dConv.Add(-1); dOwner.Add(pad0[s]); dBand.Add(bSpares); dKind.Add(9); dIdx.Add(s); dPart.Add("Spares");
        }
        // patch kits: whoever is sent to mend a holed room asks the pad for one, in the breathing band
        ResPatch = data.Events.Strikes is { } strikes ? R(strikes.KitResource) : -1;
        SiteKitPad = Enumerable.Repeat(-1, S).ToArray(); SiteKitDemand = Enumerable.Repeat(-1, S).ToArray();
        for (int i = 0; i < SRes.Length; i++)
            if (SRes[i] == ResPatch && !BIndoor[SBuilding[i]] && SiteKitPad[BSite[SBuilding[i]]] < 0) SiteKitPad[BSite[SBuilding[i]]] = SBuilding[i];
        for (int s = 0; s < S; s++)
        {
            if (SiteKitPad[s] < 0) continue;
            SiteKitDemand[s] = dNet.Count; dNet.Add(SiteNet[s, ResPatch]); dConv.Add(-1); dOwner.Add(SiteKitPad[s]); dBand.Add(ls); dKind.Add(12); dIdx.Add(s); dPart.Add("Patch kit");
        }
        // a shut room's refill, once its hole is patched (Hull.cs): its O2 and buffer gas from the tanks, then from the rooms next door, in the homes band (after breathing)
        int bRefill = Spine.BandIndex("homes");
        var rfB = new List<int>(); var rfS = new List<int>(); var rfT = new List<int>(); var rfC = new List<int>();
        for (int i = 0; i < SRes.Length; i++)
        {
            int b = SBuilding[i];
            if (!SAir[i] || !layout[b].Shut || SRes[i] != ResO2 && SRes[i] != ResN2) continue;
            int k = rfB.Count;
            rfB.Add(b); rfS.Add(i);
            rfT.Add(dNet.Count); dNet.Add(SiteNet[BSite[b], R(SRes[i] == ResO2 ? "o2_bottled" : "n2_bottled")]); dConv.Add(-1); dOwner.Add(b); dBand.Add(bRefill); dKind.Add(13); dIdx.Add(k); dPart.Add("Refill");
            rfC.Add(dNet.Count); dNet.Add(SiteNet[BSite[b], SRes[i]]); dConv.Add(-1); dOwner.Add(b); dBand.Add(bRefill); dKind.Add(14); dIdx.Add(k); dPart.Add("Refill");
        }
        RfBuilding = rfB.ToArray(); RfStore = rfS.ToArray(); RfTankDemand = rfT.ToArray(); RfCabinDemand = rfC.ToArray();
        // each dock's charging: the vehicle on its bay asks the site's power net for its charge, in band_of.rover_charging (spine: life support)
        int bCharge = Spine.BandIndex(Spine.BandOf.TryGetValue("rover_charging", out var brc) ? brc : "life_support");
        DkDemand = new int[DkBuilding.Length];
        for (int k = 0; k < DkBuilding.Length; k++)
        {
            DkDemand[k] = dNet.Count;
            dNet.Add(SiteNet[DkSite[k], ResPower]); dConv.Add(-1); dOwner.Add(DkBuilding[k]); dBand.Add(bCharge); dKind.Add(10); dIdx.Add(k); dPart.Add("Charging");
        }
        // the airtime of each site with a dish (Comms.cs): the lab's results and the crew's calls home
        {
            int bRes = Spine.BandIndex(Spine.BandOf.TryGetValue("lab_results", out var blr) ? blr : "research"), bCall = Spine.BandIndex(Spine.BandOf.TryGetValue("calls_home", out var bch) ? bch : "research");
            var ask = new List<int>(); var call = new List<int>(); var siteAsk = new Dictionary<int, int>();
            for (int a = 0; a < LkBuilding.Length; a++)
            {
                int b = LkBuilding[a];
                if (!siteAsk.TryGetValue(BSite[b], out int k))
                {
                    siteAsk[BSite[b]] = k = ask.Count;
                    int n = COutNet[COutStart[LkSender[a]]];
                    ask.Add(dNet.Count); dNet.Add(n); dConv.Add(-1); dOwner.Add(b); dBand.Add(bRes); dKind.Add(15); dIdx.Add(k); dPart.Add("Lab results");
                    call.Add(dNet.Count); dNet.Add(n); dConv.Add(-1); dOwner.Add(b); dBand.Add(bCall); dKind.Add(16); dIdx.Add(k); dPart.Add("Calls home");
                }
                LkAsk[a] = k;
            }
            LkResults = ask.ToArray(); LkCalls = call.ToArray();
        }
        // each haul pickup's loading: a vehicle standing there asks the pickup's own net for what its cargo has room for, in the pickup's band
        HsDemand = new int[HsStore.Length];
        for (int h = 0; h < HsStore.Length; h++)
        {
            HsDemand[h] = dNet.Count;
            dNet.Add(SNet[HsStore[h]]); dConv.Add(-1); dOwner.Add(HsBuilding[h]); dBand.Add(BBand[HsBuilding[h]]); dKind.Add(11); dIdx.Add(h); dPart.Add("Loading");
        }
        // tools ask in the construction band; those that raise a power source in band_of.power_construction, or an empty battery holds up its own cure
        int powerTools = Spine.BandOf.TryGetValue("power_construction", out var bpc) ? Spine.BandIndex(bpc) : construction;
        WToolDemand = new int[WBuilding.Length];
        for (int w = 0; w < WBuilding.Length; w++)
        {
            int owner = WBuilding[w];
            WToolDemand[w] = dNet.Count;
            dNet.Add(SiteNet[WSite[w], ResPower]); dConv.Add(-1); dOwner.Add(owner); dBand.Add(!WDown[w] && data.Buildings[BKind[owner]].IsPowerSource ? powerTools : construction); dKind.Add(4); dIdx.Add(w); dPart.Add("Tools");
        }
        // each material's pickup: the crew waiting at its source ask for a cart load, in the construction band
        MPickup = new int[MWork.Length];
        for (int k = 0; k < MWork.Length; k++)
        {
            MPickup[k] = dNet.Count;
            dNet.Add(MNet[k]); dConv.Add(-1); dOwner.Add(WBuilding[MWork[k]]); dBand.Add(construction); dKind.Add(5); dIdx.Add(k);
            dPart.Add(MIsKit[k] ? "Kit" : data.Resources[ResId[MRes[k]]].Name);
        }
        DemandCount = dNet.Count;
        ODemand = new int[OBuilding.Length];
        for (int o = 0; o < OBuilding.Length; o++) { ODemand[o] = -1; for (int d = 0; d < dConv.Count && ODemand[o] < 0; d++) if (dConv[d] == OConvStart[o]) ODemand[o] = d; }
        DNet = dNet.ToArray(); DConv = dConv.ToArray(); DOwner = dOwner.ToArray(); DBandBase = dBand.ToArray(); DKind = dKind.ToArray(); DIndex = dIdx.ToArray(); DPart = dPart.ToArray();
        // where the power each demand uses ends as heat: in its building's own air volume (a converter's share, all of a bed, a lock pump, a heater);
        // a radiator pump's heat leaves with the coolant, tools and outdoor machines warm Mars
        DHeatVol = new int[DemandCount]; DHeatShare = new double[DemandCount];
        for (int d = 0; d < DemandCount; d++)
        {
            DHeatVol[d] = -1;
            if (NetRes[DNet[d]] != ResPower) continue;
            int v = BVolume[DOwner[d]];
            if (v < 0) continue;
            double share = DKind[d] switch { 0 => CHeatShare[DConv[d]], 1 or 3 or 6 or 7 => 1, _ => 0 };
            if (share <= 0) continue;
            DHeatVol[d] = v; DHeatShare[d] = share;
        }

        // homes per site, for colonists
        SiteHome = new int[S];
        for (int s = 0; s < S; s++) SiteHome[s] = homeOf(s);
        SiteBeds = new double[S];
        for (int p = 0; p < PBuilding.Length; p++) SiteBeds[PSite[p]] += PSeats[p];
        CrewCount = plan.CrewCount;

        // where colonists can go: each site's airlock and its outdoor buildings (no air volume, not an airlock)
        SiteAirlock = Enumerable.Repeat(-1, S).ToArray();
        for (int a = ABuilding.Length - 1; a >= 0; a--) SiteAirlock[ASite[a]] = a;
        SiteLockStart = new int[S + 1];
        for (int a = 0; a < ABuilding.Length; a++) SiteLockStart[ASite[a] + 1]++;
        for (int s = 0; s < S; s++) SiteLockStart[s + 1] += SiteLockStart[s];
        SiteLockList = new int[ABuilding.Length];
        var lockFill = (int[])SiteLockStart.Clone();
        for (int a = 0; a < ABuilding.Length; a++) SiteLockList[lockFill[ASite[a]]++] = a;
        // each lock's way out: away from the nearest room of its site (the one it docks on), along the footprint's main axis
        AOutX = new double[ABuilding.Length]; AOutY = new double[ABuilding.Length];
        for (int a = 0; a < ABuilding.Length; a++)
        {
            int lb = ABuilding[a], room = -1; double best = double.PositiveInfinity;
            for (int b = 0; b < BId.Length; b++)
            {
                if (b == lb || !BIndoor[b] || BAirlock[b] >= 0 || BSite[b] != ASite[a]) continue;
                double g = BBox[b].GapTo(BBox[lb]).Gap;
                if (g < 1 && Placement.Hatch(BDef[lb], BX[lb], BY[lb], BRot[lb], BDef[b], BX[b], BY[b], BRot[b]) != null) g -= 1;   // the one it docks on, not one that stands beside it
                if (g < best) { best = g; room = b; }
            }
            var at0 = BBox[lb];
            // the side of the room it sits off, in the room's own frame: the direction in which the two footprints do not overlap
            var by = room >= 0 ? BBox[room] : at0;
            var (dx, dy) = room >= 0 ? by.Local(at0.X, at0.Y) : (1, 0);
            var (rx, ry) = by.Reach(at0);
            bool alongX = room < 0 || Math.Abs(dx) - by.Hx - rx > Math.Abs(dy) - by.Hy - ry;
            (AOutX[a], AOutY[a]) = alongX ? by.Out(dx >= 0 ? 1 : -1, 0) : by.Out(0, dy >= 0 ? 1 : -1);
        }
        var outCount = new int[S + 1];
        double ride = data.VehicleRules?.Need("ride_beyond_m") ?? double.PositiveInfinity;
        BRide = new bool[BId.Length];
        for (int b = 0; b < BId.Length; b++)
        {
            int h = SiteHome[BSite[b]];
            double hx = h >= 0 ? BX[h] : SiteX[BSite[b]], hy = h >= 0 ? BY[h] : SiteY[BSite[b]];
            double away2 = (BX[b] - hx) * (BX[b] - hx) + (BY[b] - hy) * (BY[b] - hy);
            BRide[b] = BField[b] && away2 > ride * ride;
            // skeleton 18b, 18p: a site a good walk away is a ride too, with its kit, and its people build there (data/carry.json rover); once it stands people walk to it
            if (data.Carry.On && data.Carry.RideFromM > 0 && BState[b] == LayoutEntry.UnderWay && !BIndoor[b] && BDef[b].Fit == null && away2 > data.Carry.RideFromM * data.Carry.RideFromM
                && Enumerable.Range(0, BId.Length).Any(p => BSite[p] == BSite[b] && BState[p] == LayoutEntry.Standing && BDef[p].Special?.Kind == "vehicle_dock")) BRide[b] = true;
        }
        BLead = new int[BId.Length];
        var at = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int b = 0; b < BId.Length; b++) if (BField[b]) at[BId[b]] = b;
        for (int b = 0; b < BId.Length; b++) BLead[b] = BFieldOf[b].Length > 0 && at.TryGetValue(BFieldOf[b], out int lead) ? lead : b;
        for (int b = 0; b < BId.Length; b++) if (BLead[b] != b) BRide[b] = BRide[BLead[b]];   // one outpost, one way to get there
        BFar = new bool[BId.Length];
        if (data.Carry.On && data.Carry.RideFromM is > 0 and var far)
            for (int b = 0; b < BId.Length; b++)
                BFar[b] = !BRide[b] && !BField[b] && !BIndoor[b] && BState[b] == LayoutEntry.Standing && BAirlock[b] < 0 && Enumerable.Range(0, BId.Length).Any(p => BSite[p] == BSite[b] && BState[p] == LayoutEntry.Standing && BDef[p].Special?.Kind == "vehicle_dock")
                    && !Enumerable.Range(0, BId.Length).Any(r => BIndoor[r] && BState[r] == LayoutEntry.Standing && BSite[r] == BSite[b] && (BX[r] - BX[b]) * (BX[r] - BX[b]) + (BY[r] - BY[b]) * (BY[r] - BY[b]) <= far * far);
        RideList = Enumerable.Range(0, BId.Length).Where(b => BRide[b] || BFar[b]).ToArray();
        bool Chore(int b) => !BRide[b] && !BFar[b] && !BIndoor[b] && BAirlock[b] < 0 && BState[b] == LayoutEntry.Standing;
        for (int b = 0; b < BId.Length; b++) if (Chore(b)) outCount[BSite[b] + 1]++;
        for (int s = 0; s < S; s++) outCount[s + 1] += outCount[s];
        SiteOutStart = (int[])outCount.Clone();
        SiteOutList = new int[outCount[S]];
        var oc = (int[])outCount.Clone();
        for (int b = 0; b < BId.Length; b++) if (Chore(b)) SiteOutList[oc[BSite[b]]++] = b;
        (SiteWorkStart, SiteWorkList) = PerSite(S, WBuilding.Length, w => WSite[w]);
        SitePad = Enumerable.Repeat(-1, S).ToArray();
        for (int i = 0; i < SRes.Length; i++)
            if (ResIsKit[SRes[i]] && SitePad[BSite[SBuilding[i]]] < 0) SitePad[BSite[SBuilding[i]]] = SBuilding[i];
        // where the crew fetch a material: the pad for a kit, else a standing building at the site that stores it, outdoors first
        // (no lock cycle with a load); the net is pooled, so any of them hands out the same stock
        MSource = new int[MWork.Length];
        for (int k = 0; k < MWork.Length; k++)
        {
            int site = WSite[MWork[k]];
            MSource[k] = -1;
            if (MAir[k] >= 0) continue;   // piped, nobody carries it
            if (MIsKit[k]) { MSource[k] = SitePad[site]; continue; }
            for (int i = 0; i < SRes.Length; i++)
            {
                int sb = SBuilding[i];
                if (SRes[i] != MRes[k] || SAir[i] || BSite[sb] != site || BState[sb] != LayoutEntry.Standing) continue;
                if (MSource[k] < 0 || (BIndoor[MSource[k]] && !BIndoor[sb])) MSource[k] = sb;
            }
        }
        (SiteTendStart, SiteTendList) = PerSite(S, TBuilding.Length, t => BSite[TBuilding[t]]);
        (SiteOpStart, SiteOpList) = PerSite(S, OBuilding.Length, o => BSite[OBuilding[o]]);
        Stocks = new StockMap(this);

        // maintenance jobs: a repair per wear part, a cleaning per panel that gathers dust
        SiteHomeVolume = new int[S];
        for (int s = 0; s < S; s++) SiteHomeVolume[s] = SiteHome[s] >= 0 ? BVolume[SiteHome[s]] : -1;
        GroundMeanK = Rates.GroundMeanK(data);
        // homes: each building's place, each place's volume, the places per site (a colonist's bed is in one of them, Homes.cs)
        BPlace = Enumerable.Repeat(-1, BId.Length).ToArray();
        for (int p = 0; p < PBuilding.Length; p++) if (BPlace[PBuilding[p]] < 0) BPlace[PBuilding[p]] = p;
        PVolume = PBuilding.Select(b => BVolume[b]).ToArray();
        (SitePlaceStart, SitePlaceList) = PerSite(S, PBuilding.Length, p => PSite[p]);
        // where a colonist at a building stands, for its air's heat and their warmth: its own room, but an airlock's queue waits in the
        // nearest room that is no airlock (a lock holds a few at a time; the rest stand at its inner hatch)
        BStandVolume = new int[BId.Length];
        for (int b = 0; b < BId.Length; b++)
        {
            BStandVolume[b] = BVolume[b];
            if (BAirlock[b] < 0 || BVolume[b] < 0) continue;
            double best = double.MaxValue;
            for (int o = 0; o < BId.Length; o++)
            {
                if (o == b || BSite[o] != BSite[b] || BVolume[o] < 0 || BAirlock[o] >= 0) continue;
                double d = BBox[o].GapTo(BBox[b]).Gap;
                if (d < best) { best = d; BStandVolume[b] = BVolume[o]; }
            }
        }
        // radiation: the dose under each building's shield; a building with none is rated as the open ground
        OpenDoseMsvYr = Rates.GcrMsvPerYear(data, double.NaN);
        DoseLimitMsv = data.Law("career_dose_limit_msv");
        (RoomO2KgM3, RoomN2KgM3) = (Rates.RoomAirKgM3(data, "o2"), Rates.RoomAirKgM3(data, "n2"));
        FoodBand = Spine.BandIndex("food");
        Covers = data.Upgrades.Values.Where(u => u.Covers != null).SelectMany(u => u.Fits.Select(k => (u, k))).ToDictionary(x => x.u.Id + "/" + x.k, x => Rates.CoverOf(data, x.u, x.k), StringComparer.Ordinal);
        BShieldGcm2 = new double[BId.Length]; BDoseMsvYr = new double[BId.Length]; BFlareShare = new double[BId.Length]; BVolumeM3 = new double[BId.Length]; BRoomM3 = new double[BId.Length];
        BHatch = new bool[BId.Length]; BShut = new bool[BId.Length]; BHullM2 = new double[BId.Length]; BCoverM = new double[BId.Length];
        BAirStore = Enumerable.Repeat(-1, BId.Length).ToArray();
        for (int i = SRes.Length - 1; i >= 0; i--) if (SAir[i]) BAirStore[SBuilding[i]] = i;
        for (int b = 0; b < BId.Length; b++)
        {
            BShieldGcm2[b] = Rates.ShieldGcm2(data, BDef[b]);
            BDoseMsvYr[b] = double.IsNaN(BShieldGcm2[b]) ? OpenDoseMsvYr : Rates.GcrMsvPerYear(data, BShieldGcm2[b]);
            BVolumeM3[b] = BDef[b].Parts.Where(p => p.Type == PartType.AirVolume).Sum(p => p.Get("volume_m3", 0));
            BRoomM3[b] = BVolumeM3[b] + BDef[b].Parts.Where(p => p.Type == PartType.Place).Sum(p => p.Get("room_m3", 0));
            BHatch[b] = BDef[b].Parts.Any(p => p.Type == PartType.Sensor && p.Law == "hatch");
            BShut[b] = layout[b].Shut;
            BHullM2[b] = BVolume[b] >= 0 ? BDef[b].Parts.Where(p => p.Type == PartType.Heat).Sum(p => p.Get("wall_m2", 0)) : 0;
            BCoverM[b] = Rates.CoverM(BDef[b]);
            BFlareShare[b] = BIndoor[b] ? Rates.FlareShare(data, BShieldGcm2[b]) : 1;
        }
        var jB = new List<int>(); var jW = new List<int>(); var jG = new List<int>(); var jSp = new List<double>(); var jWork = new List<double>(); var jKey = new List<string>(); var jBand = new List<int>();
        for (int k = 0; k < WpBuilding.Length; k++)
        {
            if (BState[WpBuilding[k]] != LayoutEntry.Standing) continue;
            int band = famBandOf(WpBuilding[k]);
            for (int c = 0; c < CBuilding.Length; c++) if (CWear[c] == k) band = Math.Min(band, ConvBand[c]);
            jB.Add(WpBuilding[k]); jW.Add(k); jG.Add(-1); jSp.Add(WpSparesKg[k]); jWork.Add(WpRepairS[k]); jKey.Add("repair:" + WpKey[k]); jBand.Add(band);
        }
        for (int g = 0; g < GBuilding.Length; g++)
        {
            if (BState[GBuilding[g]] != LayoutEntry.Standing || GCleanS[g] <= 0 || GDustPerSol[g] <= 0) continue;
            jB.Add(GBuilding[g]); jW.Add(-1); jG.Add(g); jSp.Add(0); jWork.Add(Math.Max(Dt, GCleanS[g])); jKey.Add("clean:" + GKey[g]); jBand.Add(GLaw[g] == 1 ? Spine.BandIndex("homes") : Spine.BandIndex(Spine.Wear.CleanBand));
        }
        JBuilding = jB.ToArray(); JWear = jW.ToArray(); JGen = jG.ToArray(); JSparesKg = jSp.ToArray(); JWorkS = jWork.ToArray(); JKey = jKey.ToArray(); JBand = jBand.ToArray();
        JSite = JBuilding.Select(b => BSite[b]).ToArray();
        (SiteJobStart, SiteJobList) = PerSite(S, JBuilding.Length, j => JSite[j]);
        int famBandOf(int b) => BBand[b];
    }

    /// <summary>Items grouped by site, in their own order: (start per site, list).</summary>
    static (int[] Start, int[] List) PerSite(int sites, int count, Func<int, int> siteOf)
    {
        var start = new int[sites + 1];
        for (int i = 0; i < count; i++) start[siteOf(i) + 1]++;
        for (int s = 0; s < sites; s++) start[s + 1] += start[s];
        var list = new int[count];
        var cur = (int[])start.Clone();
        for (int i = 0; i < count; i++) list[cur[siteOf(i)]++] = i;
        return (start, list);
    }

    NavMap? _nav, _navBefore;
    /// <summary>Where people stand round building b to work on it (Data/StandRing.cs): made the first time somebody goes there. A pure function of the
    /// layout, so it does not matter which thread makes it.</summary>
    public StandRing Ring(int b) => _rings[b] ??= new StandRing(BBox[b], BBox, Data.Crew.Need("stand_out_m"), Data.Crew.Need("stand_clear_m"), Land.WalkBlocked);
    const double HatchReachM = 3;
    /// <summary>Where goods are handed into room b from outside: NaN X for its own open wall (Ring says where), else the open ground nearest to it, for a room with others
    /// docked on every side: the nook at its corner. Null: nothing open within reach, they go in through the airlock. A pure function of the layout, as Ring is.</summary>
    public (double X, double Y)? Hatch(int b)
    {
        var all = LazyInitializer.EnsureInitialized(ref _hatches, () => new HatchAt?[BBox.Length]);
        return (all[b] ??= new HatchAt(FindHatch(b))).At;
    }
    sealed record HatchAt((double X, double Y)? At);   // one reference: the forecast's thread may ask at the same time
    HatchAt?[]? _hatches;

    (double X, double Y)? FindHatch(int b)
    {
        if (!double.IsNaN(Ring(b).OpenNear(0))) return (double.NaN, 0);
        double clear = Data.Crew.Need("stand_clear_m"); var box = BBox[b];
        for (double off = clear; off <= HatchReachM; off += 0.2)
        {
            double hx = box.Hx + off, hy = box.Hy + off; int nx = (int)Math.Ceiling(2 * hx / 0.25), ny = (int)Math.Ceiling(2 * hy / 0.25);
            for (int k = 0; k < 2 * (nx + ny); k++)
            {
                var (lx, ly) = k < nx ? (-hx + 2 * hx * k / nx, -hy) : k < nx + ny ? (hx, -hy + 2 * hy * (k - nx) / ny) : k < 2 * nx + ny ? (hx - 2 * hx * (k - nx - ny) / nx, hy) : (-hx, hy - 2 * hy * (k - 2 * nx - ny) / ny);
                var (x, y) = box.World(lx, ly);
                bool open = !Land.WalkBlocked(x, y);
                for (int o = 0; open && o < BBox.Length; o++) open = !BBox[o].Holds(x, y, clear);
                if (open) return (x, y);
            }
        }
        return null;
    }
    StandRing?[] _rings => LazyInitializer.EnsureInitialized(ref _ringsMade, () => new StandRing?[BBox.Length]);
    StandRing?[]? _ringsMade;

    /// <summary>Walking routes on this layout (made on first use, shared by every copy that shares the model).</summary>
    public NavMap Nav => LazyInitializer.EnsureInitialized(ref _nav, () => { var n = new NavMap(this, _navBefore); _navBefore = null; return n; });
    /// <summary>A relayout: the sites whose footprints did not change keep their walking grids and fields from the model before.</summary>
    public void NavFrom(Model before) { _navBefore = before._nav; _driveBefore = before._drive ?? before._driveBefore; }

    Dictionary<double, DriveMap>? _drive, _driveBefore;
    /// <summary>The driving map for vehicles that climb at most maxSlopeDeg on this layout (made on first use, one per slope limit, shared by
    /// every copy that shares the model; a relayout keeps each one's terrain grid).</summary>
    public DriveMap Drive(double maxSlopeDeg)
    {
        lock (_driveGate)
        {
            _drive ??= new Dictionary<double, DriveMap>();
            if (_drive.TryGetValue(maxSlopeDeg, out var d)) return d;
            DriveMap? before = null;
            _driveBefore?.TryGetValue(maxSlopeDeg, out before);
            var boxes = new List<TurnedBox>();
            for (int b = 0; b < BuildingCount; b++)
                if (BDock[b] < 0) boxes.Add(BBox[b]);
            return _drive[maxSlopeDeg] = new DriveMap(Land, Data.VehicleRules!, maxSlopeDeg, boxes, DriveGrow(Data), before);
        }
    }
    readonly object _driveGate = new();
    /// <summary>A pipe's length (km): from where its pump house stands to its site's landing spot. 0 for anything else.</summary>
    public static double PipeKm(BuildingDef def, double x, double y, double siteX, double siteY)
        => def.PipesHome ? Math.Sqrt((x - siteX) * (x - siteX) + (y - siteY) * (y - siteY)) / 1000 : 0;

    /// <summary>How far a vehicle keeps off a building's footprint (rules.building_clear_m).</summary>
    public static double DriveGrow(GameData data) => data.VehicleRules?.Need("building_clear_m") ?? 0;

    public readonly int[] SiteAirlock;               // per site: its first airlock, -1 if none
    public readonly int[] SitePad;                   // per site: the building that holds its kits (a cargo pad), -1 if none
    public readonly int[] SiteOutStart, SiteOutList; // per site: the outdoor buildings a chore can go to

    public readonly List<int> ConvBand = new();
    public readonly List<(int store, double kg)> StartStore;
    public readonly int[] SiteHome;
    public readonly double[] SiteBeds;
    public readonly int CrewCount;
}

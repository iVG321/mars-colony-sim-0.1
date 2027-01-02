using MarsColony.Data;

namespace MarsColony.Snapshot;

/// <summary>Why a demand got less than it asked. Mirrors the solver's reasons, plus states that are not cuts.</summary>
public enum CutWhy { None, Short, BatteryFloor, StoreRate, MinLoad, InputShort }

/// <summary>One cut this tick. Rates are per second (W or kg/s).</summary>
public sealed record CutSnap(
    string BuildingId, string Part, string Resource, string Band,
    double AskedPerS, double GotPerS, CutWhy Reason, CutWhy Cause, string? LimitResource)
{
    /// <summary>An extra its building does not count on: a crop's fill lights sit in a lower band than the building, for power nobody else wants. Going
    /// without that power is their ordinary night, no shortage. Nor is a bench without its material while nobody waits for what it makes (LimitResource is not power).</summary>
    public bool Spare { get; init; }
    /// <summary>The base's battery is at this cut's step: the share of it that is kept from the band, and whether it is back over it (then the band waits a little more, up to BackAt). NaN: some other cut.</summary>
    public double StepAt { get; init; } = double.NaN;
    public double BackAt { get; init; } = double.NaN;
    /// <summary>What is being made goes into the battery first, till it is at this share (spine battery.charge_first). NaN: it does not.</summary>
    public double ChargesTo { get; init; } = double.NaN;
    /// <summary>Not power: what stays in the stores for the crew, out of this band's reach (kg); 0: the cut is no such thing.</summary>
    public double KeptKg { get; init; }
}

public sealed record BuildingSnap(
    string Id, string Kind, string Name, string Site, string Band, int Bump,
    /// <summary>Least run share of its converters (1 = all running fully), or 1 with none.
    /// WornOut: every machine it has is broken, so it does nothing (a single broken part is in Wear).</summary>
    double Run, bool WornOut, double PowerW,
    IReadOnlyList<PartRunSnap> Parts)
{
    /// <summary>Centre in world metres (x east, y north), turn in degrees, half sizes of the upright box round it.</summary>
    public double X { get; init; }
    public double Y { get; init; }
    /// <summary>The level its ground was made to (m): 0 on the flat build zone.</summary>
    public double Z { get; init; }
    public double RotDeg { get; init; }
    public double HalfX { get; init; }
    public double HalfY { get; init; }
    /// <summary>Its shape on the ground as it stands, at its angle.</summary>
    public MarsColony.Data.TurnedBox Box { get; init; }
    public bool Indoor { get; init; }
    /// <summary>An airlock: its suitport bank now. Null for anything else.</summary>
    public LockSnap? Lock { get; init; }
    /// <summary>The finite ground patch it digs, or null.</summary>
    public GroundSnap? Ground { get; init; }
    /// <summary>An ice well's pool, or null.</summary>
    public PoolSnap? Pool { get; init; }
    /// <summary>A greenhouse's beds; null for anything without soil.</summary>
    public SoilSnap? Soil { get; init; }
    /// <summary>Switched off in the plan (the player's intent, not a cut).</summary>
    public bool Off { get; init; }
    /// <summary>It runs on its own panels and battery, off the colony's grid (a dig site, an ice well): slow or still in the dark is its day.</summary>
    public bool OwnGrid { get; init; }
    /// <summary>A pump house: its pipe's length (km, 0 for anything else) and where it ends at the base.</summary>
    public double PipeKm { get; init; }
    public double PipeX { get; init; }
    public double PipeY { get; init; }
    /// <summary>The field building whose grid it feeds (its id): a panel or a battery out at an ice well. Null for the rest.</summary>
    public string? FieldOf { get; init; }
    public bool Switchable { get; init; }
    /// <summary>The band its bumpable parts sit in after the bump, or null if all of it is life support (locked on top).</summary>
    public string? BumpedBand { get; init; }
    /// <summary>What went in and out last tick, per part and resource. PerS: + made, - used (W or kg/s).</summary>
    public IReadOnlyList<FlowSnap> Flows { get; init; } = Array.Empty<FlowSnap>();
    /// <summary>Its own stores (not cabin air).</summary>
    public IReadOnlyList<StoreSnap> Stores { get; init; } = Array.Empty<StoreSnap>();
    /// <summary>The upgrades fitted to it (data/upgrades.json ids).</summary>
    public IReadOnlyList<string> Fits { get; init; } = Array.Empty<string>();
    /// <summary>Set while it is a site or coming down: the work on it. Null for a standing building.</summary>
    public WorkSnap? Work { get; init; }
    /// <summary>A standing building with a work seat (the grow module): its seats.</summary>
    public int TendSeats { get; init; }
    /// <summary>A plant (an operate seat): seats, crew at them now, and crew on their way. Its converters run as far as the seats are filled.</summary>
    public int OperateSeats { get; init; }
    public int Operating { get; init; }
    public int OperateComing { get; init; }
    /// <summary>The worker number the player set (for its site while it is one), -1 on auto; and how many of the crew are kept for it (named by the player, or posted by the colony).</summary>
    public int Staff { get; init; } = -1;
    public int Staffed { get; init; }
    /// <summary>An open place here has something to do for whoever stands in it: the machine can run, or the site has a load to bring or a stretch worth building.</summary>
    public bool PlaceCalls { get; init; } = true;
    /// <summary>It has stood without power, so nobody is called to its open places till it can run again (Sim Dark.cs).</summary>
    public bool NoPower { get; init; }
    /// <summary>A plant's night shift: how many it wants (0: none), and how many keep it.</summary>
    public int NightStaff { get; init; }
    public int NightStaffed { get; init; }
    /// <summary>For a room that can be closed up: where it stands. Null for everything else.</summary>
    public RoomStoreSnap? Room { get; init; }
    /// <summary>A building that runs on without crew, slower: how well it has been looked after lately (1 to 0), the share it runs at for that,
    /// and the share it never falls under. Null for a plant, which runs only while crew stand at it.</summary>
    public (double Level, double Run, double Empty)? Care { get; init; }
    /// <summary>A plant with a robotics kit on it: it runs alone and somebody drops by. Null for a plant that is manned.</summary>
    public RoundsSnap? Rounds { get; init; }
    /// <summary>The hands it wants kept at it: none with a robotics kit, its seats without.</summary>
    public int SeatsToMan => Rounds != null ? 0 : OperateSeats;
    /// <summary>Its wear parts, one per worn machine part (a building with no wear part: empty).</summary>
    public IReadOnlyList<WearSnap> Wear { get; init; } = Array.Empty<WearSnap>();
    /// <summary>May it be taken apart, and for a home how many of its people would find no bunk elsewhere.</summary>
    public DismantleWhy Dismantle { get; init; }
    public int HomeBunksLacking { get; init; }
    /// <summary>A pressurised room: its air volume's heat. Null for anything else.</summary>
    public VolumeSnap? Heat { get; init; }
    /// <summary>A home (habitats): its bunks and how many colonists have a bed in it. 0 for the rest.</summary>
    public int Beds { get; init; }
    /// <summary>A room people use in their own time (a wash station, a gym): what for, its spots and how many are taken now.</summary>
    public PlaceUse UseKind { get; init; }
    public int UseSpots { get; init; }
    public int Using { get; init; }
    public PlaceHold UseHeld { get; init; }
    public IReadOnlyList<TraySnap> Trays { get; init; } = Array.Empty<TraySnap>();
    /// <summary>Who lives here: those whose bunk it is and, in the base's first home, those who have none. It can be more than Beds.</summary>
    public int BedsTaken { get; init; }
    /// <summary>A home switched off with nobody in it: no heat, no bunks, no repairs till it is switched on.</summary>
    public bool ShutDown { get; init; }
    /// <summary>The hole in this room's hull and how far its mending is; null with none.</summary>
    public HolePhase? Hole { get; init; }
    /// <summary>Radiation: soil over it (m), mass over the crew inside (g/cm2, NaN with no shield part) and the cosmic ray dose inside
    /// (mSv a year; the open ground's with no shield part), with the open ground's beside it.</summary>
    /// <summary>A home's view from its windows: the share of it open (NaN: no windows, or not a home).</summary>
    public double ViewOpen { get; init; } = double.NaN;
    public double CoverM { get; init; }
    public double ShieldGcm2 { get; init; } = double.NaN;
    /// <summary>Bagged regolith over its walls and roof (m), 0 with none.</summary>
    public double BagsM { get; init; }
    /// <summary>The share of a solar flare's dose that gets into the room; NaN for what is no room.</summary>
    public double FlareShare { get; init; } = double.NaN;
    /// <summary>The crew's work there goes on while a solar flare is on; null where no crew work.</summary>
    public bool? WorkInFlare { get; init; }
    /// <summary>The crew's work there is stopped right now: a solar flare is warned or on and its walls are too thin to work behind.</summary>
    public bool FlareStopped { get; init; }
    public double DoseMsvYr { get; init; }
    public double OpenDoseMsvYr { get; init; }
    /// <summary>A machine that sheds waste heat (the Kilopower): its radiator. Null for anything else.</summary>
    public RadiatorSnap? Radiator { get; init; }
    /// <summary>A reactor that comes up from cold: hours to full power, 0 when it is there.</summary>
    public double RampLeftH { get; init; }
    /// <summary>A reactor's very first start, step by step (Sim/WarmUp.cs). Null: it has had it, or just ramps.</summary>
    public WarmSnap? Warm { get; init; }
    /// <summary>A radiator panel: the building it sheds heat for ("" when no plant stands in reach); null for anything else.</summary>
    public string? Cools { get; init; }
    /// <summary>A panel: the share of its output dust leaves it (1 clean), and its cleaning job while it wants one.</summary>
    public double Dust { get; init; } = 1;
    public JobSnap? Cleaning { get; init; }
    /// <summary>Every resource's words (the colony's one shared map): what the why lines call a resource and its store.</summary>
    public IReadOnlyDictionary<string, ResourceLabel> Labels { get; init; } = new Dictionary<string, ResourceLabel>();
}

/// <summary>
/// One wear part: Part is the converter it wears (or the building's name for all its machines). Condition 1 new to 0 broken; Output the
/// share it still gives; Worn under the spine's worn_below (a repair is posted); SolsToBreak at the run of the
/// last tick (null while it stands idle); SparesKg a repair takes. Repair: its job while it is worn.
/// </summary>
/// <summary>A plant that runs alone (a robotics kit): the share of its full rate at best and now, the hours since somebody was there, when the next visit is due, when it slows and
/// when it stops without one, and whether it has anything to do (the clock stands still without).</summary>
public sealed record RoundsSnap(double Best, double Run, double SinceH, double EveryH, double SlowH, double StopH, bool Busy);

public sealed record WearSnap(string Part, double Condition, double Output, bool Worn, bool Broken, double? SolsToBreak, double SparesKg, JobSnap? Repair);

/// <summary>A maintenance job (a repair or a cleaning): spares at it and needed (kg), on the site's pad now, work done and needed
/// (crew-seconds), crew on it (walking, fetching or at the seat) and at the seat now.</summary>
public sealed record JobSnap(double SparesHereKg, double SparesNeedKg, double PadSparesKg, double DoneS, double NeedS, int Crew, int Working, int Fetching)
{
    public double Done => NeedS > 0 ? Math.Clamp(DoneS / NeedS, 0, 1) : 1;
    /// <summary>At a machine far out, which a rover takes people to, and why none does now (LoadSnap.OnFoot); 0: it is near, or a ride.</summary>
    public byte OnFoot { get; init; }
    /// <summary>A dust storm or a flare holds this job outdoors: nobody goes out to it until it is over.</summary>
    public bool StormHeld { get; init; }
}

/// <summary>
/// One air volume's heat last tick (W): what came in (its machines' power, its crew's bodies, its heaters) and what went out (its walls to
/// the outside air, its radiator). Heaters and the radiator: asked (what lands the room on its setpoints) and got (what the solver gave).
/// </summary>
public sealed record VolumeSnap(string BuildingId, string Name, string Site, double TempK, double OutsideK,
    double MachinesW, double CrewW, int Crew, double HeaterLsW, double HeaterLsAskW, double HeaterComfortW, double HeaterComfortAskW, double HeaterRatedW,
    double WallsW, double RadiatorW, double RadiatorWantW, double RadiatorCapW, double UaWPerK, bool CrewHome, // CrewHome: somebody's bunk is in it
    double LifeSupportFloorK, double ComfortFloorK, double CoolAboveK)
{
    /// <summary>What its walls lose heat to (K): the outside air on the surface; under soil, the ground near the year's mean (OutsideK
    /// damped by its cover, habitats).</summary>
    public double WallsSeeK { get; init; } = double.NaN;
    /// <summary>What the reactor's heat gives it (W). Piped: it is joined to the main hab on a base with a heat pipe; else it has its electric heaters only.</summary>
    public double PipeW { get; init; }
    public bool Piped { get; init; }
    /// <summary>What it takes to warm it by a kelvin (J/K).</summary>
    public double HeatCapJPerK { get; init; }
    /// <summary>Kept cool on purpose (its floors above are lower then): empty till morning, when it is WarmK again by WarmByH (local clock), or switched off and only kept free of frost.</summary>
    public LowHeat KeptLow { get; init; }
    public double WarmByH { get; init; }
    public double WarmK { get; init; }
    /// <summary>Hours till it is warm enough to move into (the life support floor) at the heat it gets now, or null if it will not get there.</summary>
    public double? WarmInH
    {
        get
        {
            double gain = HeaterLsW + HeaterComfortW + PipeW + MachinesW + CrewW, ends = WallsSeeK + gain / UaWPerK;   // where it settles at this heat
            if (TempK >= LifeSupportFloorK) return 0;
            return ends > LifeSupportFloorK ? HeatCapJPerK / UaWPerK * Math.Log((ends - TempK) / (ends - LifeSupportFloorK)) / 3600 : null;
        }
    }
}

public enum LowHeat : byte { No, Night, Off }

/// <summary>A machine radiator: the waste heat it shed last tick and the most it can (W). Capped: its machine was held under its output by it.
/// A plant cooled by panels: how many stand for it and how many its rated output takes (PanelsFull 0: a radiator of its own), and the
/// electric output its rating gives and the panels allow (W).</summary>
public sealed record RadiatorSnap(double ShedW, double CapacityW, bool Capped)
{
    /// <summary>Its heat pipe to the main hab: how long (m, 0: none), what it loses on the way, what reaches the base and what the rooms take of that (W).</summary>
    public double PipeM { get; init; }
    public double PipeLossW { get; init; }
    public double PipeW { get; init; }
    public double ToBaseW { get; init; }
    public int Panels { get; init; }
    public int PanelsFull { get; init; }
    public double RatedW { get; init; }
    public double AllowedW { get; init; }
}

/// <summary>
/// The work on a site (or a building coming down). Kit: its store, filled crate by crate from the pad. DoneS/NeedS: crew-seconds of
/// work. The work goes only as far as the kit delivered lets it. Crew: at the seat now; Seats: how many it takes; Haulers: on their way
/// to the pad or back with a crate; Waiting: at the pad for a crate. Tools: asked and got (W), in Band.
/// </summary>
public sealed record WorkSnap(
    bool Down, double KitKg, double KitNeedKg, double CrateKg, double DoneS, double NeedS,
    int Crew, int Seats, int Haulers, int Waiting, int Builders, double ToolsAskedW, double ToolsGotW, string Band)
{
    public double Done => NeedS > 0 ? Math.Clamp(DoneS / NeedS, 0, 1) : 1;
    /// <summary>Each thing the site takes in: the Earth kit and the Mars materials. KitKg and KitNeedKg above are their sums.</summary>
    public IReadOnlyList<MaterialSnap> Materials { get; init; } = Array.Empty<MaterialSnap>();
    /// <summary>Coming down: cut up for material and spares (else its kit is kept), and what it gives back when the crew are done.</summary>
    public bool Strip { get; init; }
    /// <summary>The two halves of a move: the machine packed up for this site, the site this one is packed up for; and whether the site's crates are not there yet, so it can go elsewhere.</summary>
    public string? MoveFrom { get; init; }
    public string? MoveTo { get; init; }
    public bool CanResite { get; init; }
    /// <summary>Its place in the building queue, from 1 (0: too far to walk to, a driver's), of how many, and whether the player said to build it first.</summary>
    public int Place { get; init; }
    public int Queue { get; init; }
    public bool First { get; init; }
    public Dismantled? Back { get; init; }
    /// <summary>An underground site (habitats): ground it moves (m3) and the spoil it leaves over its whole work and so far (kg); 0 for the rest.
    /// The digging is part of NeedS (DigS of it).</summary>
    public double DigM3 { get; init; }
    /// <summary>Too far from the base to walk to (rules.ride_beyond_m): a driver takes a vehicle with a trailer, its kit and themselves out to it.</summary>
    public bool Ride { get; init; }
    /// <summary>A far site people walk to all the same, and why no rover takes them (LoadSnap.OnFoot); 0: it is near, or a ride.</summary>
    public byte OnFoot { get; init; }
    public double DigS { get; init; }
    public double SpoilKg { get; init; }
    public double SpoilDoneKg { get; init; }
    /// <summary>Levelling the ground it stands on, the first of its work (s, part of NeedS); 0 on flat ground.</summary>
    public double LevelS { get; init; }
    /// <summary>How many can be put on it; past Seats each one more helps by CrowdShare only.</summary>
    public int Places { get; init; }
    public double CrowdShare { get; init; }
    /// <summary>What carrying the rest here takes one pair of hands (s), and how long a sol somebody is at it, meals, washing and sleep off (h).</summary>
    public double HaulS { get; init; }
    public double SolWorkH { get; init; }
    /// <summary>The hours it still takes this many people, with everything it needs at hand.</summary>
    public double HoursWith(int people) => people <= 0 ? double.PositiveInfinity
        : (Math.Max(0, NeedS - DoneS) / (Math.Min(people, Seats) + CrowdShare * Math.Max(0, people - Seats)) + HaulS / people) / 3600;
    /// <summary>The levelling is under way (nothing stands yet; it needs no materials).</summary>
    public bool Levelling => !Down && DoneS < LevelS - 1e-6;
    /// <summary>How far the levelling is, 0 to 1 (1 with none to do).</summary>
    public double Level => LevelS > 0 ? Math.Clamp(DoneS / LevelS, 0, 1) : 1;
    /// <summary>How far the building itself is, 0 to 1: the work past the levelling, which the materials let go only as far as they are in.</summary>
    public double Built => NeedS > LevelS ? Math.Clamp((DoneS - LevelS) / (NeedS - LevelS), 0, 1) : Done;
}

/// <summary>One thing a site takes in: here and needed (kg), at its source now (kg; HasSource false when no building at the site stores it),
/// the source's name, crew walking for it and waiting at the source. IsKit: the Earth kit from the cargo pad.</summary>
public sealed record MaterialSnap(string Resource, string Name, bool IsKit, double HaveKg, double NeedKg, double SourceKg, bool HasSource, string? SourceName,
    int Haulers, int Waiting, double CarriedKg)
{
    /// <summary>It in the middle of a sentence about its building: "kit", "solar cell pack" (a kit with a name of its own), "bricks".</summary>
    public string Word => IsKit && Name.EndsWith(" kit", StringComparison.Ordinal) ? "kit" : Name.ToLowerInvariant();
    /// <summary>A trip's load (kg): a full cart, or what the site still lacks. The crew walk for it only once the source holds that much.</summary>
    public double LoadKg { get; init; }
    /// <summary>An upgraded room's extra air: piped in, nobody carries it; it holds up the opening, not the work. SourceKg is what it may draw on.</summary>
    public bool Piped { get; init; }
    /// <summary>A kit on the pad that a site of the same kind before it in the queue claims: this site waits for the next one.</summary>
    public bool KitClaimed { get; init; }
}

/// <summary>One flow of a building last tick. Vent: it left the colony under that label.</summary>
/// <summary>Where a room that can be closed up stands: in use, everyone leaving, its air going back to the tanks, closed (cold, drawing nothing), or being filled and warmed again.</summary>
public enum RoomStage : byte { InUse, Leaving, Pumping, Closed, Opening }

/// <summary>Taken apart after it is emptied: its kit kept, or stripped.</summary>
public enum ComingApart : byte { No, Keep, Strip }

/// <summary>Why a building cannot be taken apart: nothing was built (the pad, a site), an airlock, the last safe room, the only way to another room.</summary>
public enum DismantleWhy : byte { Ok, NotBuilt, Airlock, LastRoom, WayThrough }

/// <summary>AirShare: its pressure against the rooms next door. LeftKg: air still to pump out. BunksLacking: people who sleep here and would find no bunk
/// elsewhere, so it cannot close. TanksFull: the rest of its air stays in, the gas tanks have no room.</summary>
public sealed record RoomStoreSnap(RoomStage Stage, double AirShare, double LeftKg, int BunksLacking, bool TanksFull)
{
    /// <summary>What the crew do with it once it is shut and pumped out: nothing, or take it apart.</summary>
    public ComingApart Then { get; init; }
    /// <summary>A new building that has never been open: it fills for the first time.</summary>
    public bool New { get; init; }
    /// <summary>The air going back in, while it is being opened.</summary>
    public RefillSnap? Fill { get; init; }
}

/// <summary>A shut room taking air again (a mended hole, a closed room opened): its pressure and the rooms' next door (kPa), each gas it still lacks (kg)
/// with what the tanks hold of that, how fast air goes in now (kg an hour), and the O2 next door with the floor the refill never takes it under (kPa).</summary>
public sealed record RefillSnap(double RoomKpa, double SiteKpa, double O2Kg, double O2TankKg, double BufferKg, double BufferTankKg, double KgH, double SiteO2Kpa, double FloorO2Kpa)
{
    /// <summary>A new room, filling for the first time: its buffer gas comes from the tanks alone, what they hold past their reserve. Queued: an older one fills first.</summary>
    public bool New { get; init; }
    public bool Queued { get; init; }
    /// <summary>Its hatches open at this share of the pressure next door.</summary>
    public double OpenShare { get; init; } = 1;
    /// <summary>How far its air is on the way to that (1: enough to open), and the hours it still takes at the rate it goes in now (null: none goes in).</summary>
    public double AirDone => SiteKpa > 0 ? Math.Clamp(RoomKpa / (SiteKpa * OpenShare), 0, 1) : 1;
    public double? OpenInH => AirDone >= 1 ? 0 : KgH > 0 ? Kg * (SiteKpa * OpenShare - RoomKpa) / (SiteKpa - RoomKpa) / KgH : null;
    public double Kg => O2Kg + BufferKg;
    public double TankKg => O2TankKg + BufferTankKg;
}

public sealed record FlowSnap(string Part, string Resource, double PerS, bool Vent);

/// <summary>What pulls a colonist's mood up or down. Comfort only lifts; what lacks of it is told apart: no bunk, a crowded home, a cold one.</summary>
public enum MoodTerm : byte { Food, Water, Rest, Comfort, NoBunk, Crowded, ColdHome, Company, Clean, FreshFood, Storm, Grief, Danger, Goal, Nature, Exercise, Birth, ShutIn, Ration, Home, Nice, Count }

/// <summary>What a room people use in their own time is for.</summary>
public enum PlaceUse : byte { None, Wash, Exercise, Meet }

/// <summary>Why nobody uses such a room now: clean water runs low, the dirty tank is full, the air is stale.</summary>
public enum PlaceHold : byte { None, Water, Dirty, Air }

/// <summary>Why nobody has a child now: the crew are not content, too many are young, no bunk to spare, a forecast with one more ran out of something.</summary>
public enum BirthHold : byte { None, Off, Mood, Share, Bunk, Room }

/// <summary>A mood in a word.</summary>
public enum MoodWord : byte { FedUp, Low, GettingBy, Content, Happy }

/// <summary>The job a colonist is on (what they do it for, whether at it yet or on the way): Go is a player's "go there" with nothing to do there.</summary>
public enum CrewJob : byte { None, Haul, Build, Tend, Spares, Repair, Operate, Eat, Go, Rest, Drive = 10, Shelter, Patch, Use, Carry }

/// <summary>Why the player's last order to a colonist ended: done, stopped by the player, or why it could not go on.</summary>
public enum OrderEndWhy : byte { None, Done, Stopped, NoKit, NothingToCarry, PlantIdle, Gone, Holed, TooYoung, ClosedUp }

/// <summary>The player's last order to a colonist that has ended: why, the name of the building it was for, when,
/// and what kind of job it was.</summary>
public sealed record OrderEndSnap(OrderEndWhy Why, string BuildingName, double Sol, CrewJob Job)
{
    public string? BuildingId { get; init; }
}

/// <summary>What a colonist died of: the need that ran out, and for air and warmth which side of the line.</summary>
/// <summary>What a colonist died of: the need that ran out, and for air and warmth which side of the line.</summary>
/// <summary>What a line of the colony's log is about (the words are Advice/DeckLog.cs).</summary>
public enum LogKind : byte { Founded, Landed, Cargo, Death, Birth, Built, Goal, Researched, Experiment, Hole, Mended, StormOn, StormOver, FlareWarned, FlareOver, Broke, ResultSent, RoomOpen, Repaired, Patched, SiteHome, Found, Tended, Cleaned, Drove, Collapsed }

/// <summary>One line of the colony's log: when (sols), what, whose or which (a name; empty if none), and its number (crew landed, a DeathCause, what a goal paid;
/// for what somebody did, who: their index + 1, 0 if nobody knows).</summary>
public sealed record LogSnap(double Sol, LogKind Kind, string What, int N);

/// <summary>What the last dust storm cost: from and to (sols), the battery's share before, at its lowest and after, a few stores before and after, and who died in it.</summary>
public sealed record StormReportSnap(double FromSol, double ToSol, double BatteryBefore, double BatteryLowest, double BatteryAfter, IReadOnlyList<StormStoreSnap> Stores, int Deaths);
public sealed record StormStoreSnap(string Resource, double Before, double After);

public enum DeathCause : byte { None, Hypoxia, Co2, Thirst, Hunger, Cold, Heat, Exhaustion }

/// <summary>A colonist's death: what of, when (sol), where (the building's name), the reading at the time and the harm line it crossed
/// (Pa for air, K for warmth; 0 for thirst and hunger).</summary>
public sealed record DeathSnap(DeathCause Cause, double Sol, string Place, double Value, double Line);

public enum CrewDoing : byte { Sleeping, Indoors, Chore, Walking, WaitingLock, Dead, Hauling, Building, Tending, FetchingSpares, Repairing, Cleaning, Operating, Eating, Resting, Driving, Sheltering, Patching, Washing, Exercising, Meeting }

/// <summary>
/// One colonist. Where they are: on a leg from (X0, Y0) at T0 to (X1, Y1) at T1 (sim seconds), a straight line,
/// so the view can place them at any moment between snapshots.
/// </summary>
public sealed record CrewMemberSnap(
    int Index, string Name, bool Alive, string HomeId, string AtId, string GoalId, CrewDoing Doing, bool Outside,
    double X0, double Y0, double T0, double X1, double Y1, double T1,
    double O2, double Water, double Food, double Sleep, string? AirlockId)
{
    /// <summary>Kit in their hands (kg), and the building their job is for (a site, or what they tend).</summary>
    public double CarryKg { get; init; }
    /// <summary>Skeleton: the load they are on (what, kg on the cart or 0 on the way to it, from where, to where), and their hours outside today.</summary>
    public LoadSnap? Load { get; init; }
    public double OutsideH { get; init; }
    public double OutsideCapH { get; init; }
    public bool OutsidePushed { get; init; }
    public double OutsidePay { get; init; }
    /// <summary>They have collapsed and not slept it off; and how near death their orders outside have brought them since (1).</summary>
    public bool Collapsed { get; init; }
    public double Ruin { get; init; }
    /// <summary>The one number for it: 1 fresh, 0 worn out.</summary>
    public double Rested { get; init; } = 1;
    /// <summary>Till when the player gave them off, NaN: not off.</summary>
    public double OffTillS { get; init; } = double.NaN;
    public bool HasShower { get; init; }
    public bool OwnBed { get; init; }
    /// <summary>How much rest a whole night gives them back as things stand, 0 to 1: the bed, the shower, the small things, and less in a cold room.</summary>
    /// <summary>Their suit: hours of air left and full (0: no suits here), hours outside till its service, whether they are in for air, and what they do at the bench (1 their suit, 2 the airlock's seals).</summary>
    public double SuitH { get; init; }
    public double SuitFullH { get; init; }
    public double SuitDueH { get; init; }
    public bool SuitLow { get; init; }
    public byte AtBench { get; init; }
    public double NightGives { get; init; }
    public string? JobFor { get; init; }
    /// <summary>Their hands are on a load where they stand: 1 picking it up (it still lies there), 2 putting it down (they still have it), 0 neither.</summary>
    public byte Hands { get; init; }
    /// <summary>Warmth: 1 fine, drains past the cold or hot harm line of their home's air, 0 dead.</summary>
    public double Warm { get; init; } = 1;
    /// <summary>The temperature of their home's air (K), or NaN with no home volume.</summary>
    public double HomeK { get; init; } = double.NaN;
    /// <summary>Their bunk: in their home (HomeId) or none (a crowded landing: they live in the site's first home with no bed of their own).</summary>
    public bool HasBed { get; init; } = true;
    /// <summary>How fast they work on the rest they have (1 rested), and whether they went to bed tired out by day.</summary>
    public double WorkSpeed { get; init; } = 1;
    public bool Napping { get; init; }
    /// <summary>How many hours later than everyone else's their day runs: over 0 they work nights.</summary>
    public double ShiftH { get; init; }
    /// <summary>How they feel (0 to 1), where that is heading, the word for it, and what pulls it: one number per MoodTerm.</summary>
    public double Mood { get; init; } = 0.5;
    public double MoodTo { get; init; } = 0.5;
    public MoodWord Feeling { get; init; } = MoodWord.GettingBy;
    public IReadOnlyList<float> Pulls { get; init; } = Array.Empty<float>();
    /// <summary>The sol they landed.</summary>
    public double LandedSol { get; init; }
    /// <summary>Born on Mars: the sol, and the sol they are grown and start to work; NaN for who came from Earth. DueSol: the baby they expect; NaN none.</summary>
    public double BornSol { get; init; } = double.NaN;
    public double GrownSol { get; init; } = double.NaN;
    public double DueSol { get; init; } = double.NaN;
    /// <summary>Still a child: no work, no orders to work.</summary>
    public bool Child { get; init; }
    /// <summary>A bad day: when it ends (sim s), NaN if they have none. BadDayInSols: fed up, and this long until one comes; NaN if none is coming.</summary>
    public double BadDayEndS { get; init; } = double.NaN;
    public double BadDayInSols { get; init; } = double.NaN;
    /// <summary>Company, comfort and cleanness (0 to 1), the needs beside food, water and rest.</summary>
    public double Company { get; init; } = 1;
    public double Comfort { get; init; } = 1;
    public double Clean { get; init; } = 1;
    /// <summary>How fast they build and research: their mood on top of their rest.</summary>
    public double BuildSpeed { get; init; } = 1;
    /// <summary>Who they are: one or two traits, each its name and what it means.</summary>
    public IReadOnlyList<(string Label, string Says)> Traits { get; init; } = Array.Empty<(string, string)>();
    /// <summary>The cosmic ray dose they have taken since they landed (mSv), and the rate where they are now (mSv a year).</summary>
    public double DoseMsv { get; init; }
    public double DoseRateMsvYr { get; init; }
    /// <summary>What the last solar flare gave them so far (mSv), and whether it made them sick (in bed till it passes).</summary>
    public double FlareMsv { get; init; }
    public bool Sick { get; init; }
    /// <summary>The job they are on was the player's order ("do this now", "go inside and rest"), or one is waiting for their next think.</summary>
    public bool ByYou { get; init; }
    public CrewJob Job { get; init; }
    public bool OrderWaiting { get; init; }
    /// <summary>Their next meal (local hour) and bedtime (local hour), for the card's "next" line.</summary>
    public double NextMealH { get; init; } = double.NaN;
    public double BedH { get; init; } = double.NaN;
    /// <summary>The rest of the day is theirs, by their own clock: from dinner on, the night, and till they are up. With nothing to do then they are off duty, not idle.</summary>
    public bool OwnTime { get; init; }
    /// <summary>Their level for each kind of work (Data.WorkKind.Names order): 1 first, 2 normal, 3 last, 0 never.</summary>
    public IReadOnlyList<byte> Priorities { get; init; } = Array.Empty<byte>();
    /// <summary>Where the player's order points (the building's centre, or the ground spot of a "go here"), while it is live or waiting; else null.</summary>
    public (double X, double Y)? OrderAt { get; init; }
    /// <summary>Their job is a "go here" to a spot on the ground (OrderAt), not to the building AtId names.</summary>
    public bool ToSpot { get; init; }
    /// <summary>Their EVA survey of the spot they stand on outside: -1 none, 0 to 1 under way, 1 mapped for ice.</summary>
    public double SurveyShare { get; init; } = -1;
    /// <summary>What they were sent to check, on the player's order and not checked yet ("the water", data/steps.json stops); null: no check-up.</summary>
    public string? Checks { get; init; }
    /// <summary>They kneel over the lab's sample (Sim Fetch.cs).</summary>
    public bool Scoops { get; init; }
    /// <summary>A build, haul or repair order still stands (they may be at a meal or in bed: they go back to it after), and its building.</summary>
    public string? OrderForId { get; init; }
    /// <summary>The player's last order that ended, and why; null if none yet.</summary>
    public OrderEndSnap? LastOrder { get; init; }
    /// <summary>Set once they are dead: what of, when, where.</summary>
    public DeathSnap? Death { get; init; }
    /// <summary>Anything of the player's still on them: a job they were given, one waiting for them, or a standing order paused for a meal or bed.</summary>
    public bool HasOrder => ByYou || OrderWaiting || OrderForId != null || SeatId != null || SiteSeatId != null;
    /// <summary>There is something for the player's Stop to end: an order, a place, or work they picked themselves. Aboard a vehicle nobody stops: that is the vehicle's trip.</summary>
    /// <summary>They came on a rover and are out of it, at work beside it (Sim/Rides.cs). Riding: in it or beside it, one of its crew.</summary>
    public bool Afoot { get; init; }
    public bool Riding => Afoot || Doing == CrewDoing.Driving;
    public bool CanStop => Alive && !Riding && (HasOrder || Job is not (CrewJob.None or CrewJob.Eat or CrewJob.Shelter));
    /// <summary>The plant whose seat the player gave them (they work it every day, breaking for meals and bed); null if none.</summary>
    public string? SeatId { get; init; }
    /// <summary>The building whose site the player gave them a place on (they carry for it and build on it until it is done); null if none.</summary>
    public string? SiteSeatId { get; init; }
    /// <summary>At the site of their place, or on the way there, with nothing to put together yet: the next load is still coming.</summary>
    public bool WaitsForLoad => Job == CrewJob.Go && Checks != null && SiteSeatId != null && SiteSeatId == JobFor;
    /// <summary>The building whose worker number keeps them (Staff), picked by the colony; null for a free hand.</summary>
    public string? PostId { get; init; }
    /// <summary>The corners of their leg between (X0, Y0) and (X1, Y1), as x, y pairs (round buildings outside, through doors inside); null
    /// for a straight leg. The leg's time is its whole length at walking speed.</summary>
    public double[]? Via { get; init; }

    public (double X, double Y) At(double timeS)
    {
        var (x, y, _, _) = Walked(X0, Y0, X1, Y1, Via, Fraction(timeS));
        return (x, y);
    }

    /// <summary>Which way they face at timeS: the stretch of the leg they are on (zero when standing).</summary>
    public (double Dx, double Dy) Heading(double timeS)
    {
        var (_, _, dx, dy) = Walked(X0, Y0, X1, Y1, Via, Fraction(timeS));
        return (dx, dy);
    }

    /// <summary>The first corner of Via they have not reached yet at timeS (Via.Length / 2 once past the last).</summary>
    public int NextCorner(double timeS)
    {
        if (Via is not { Length: > 0 } via) return 0;
        double left = Fraction(timeS) * Length(X0, Y0, X1, Y1, via), px = X0, py = Y0;
        for (int k = 0; k < via.Length / 2; k++)
        {
            double len = Math.Sqrt((via[2 * k] - px) * (via[2 * k] - px) + (via[2 * k + 1] - py) * (via[2 * k + 1] - py));
            if (left < len) return k;
            left -= len;
            (px, py) = (via[2 * k], via[2 * k + 1]);
        }
        return via.Length / 2;
    }

    /// <summary>How far along the leg at timeS, 0 to 1.</summary>
    public double Fraction(double timeS)
    {
        double span = T1 - T0;
        return span > 0 ? Math.Clamp((timeS - T0) / span, 0, 1) : 1;
    }

    /// <summary>A point a fraction f of the way along a leg from (x0, y0) through the corners in via to (x1, y1), by length, and the
    /// direction of the stretch it is on. The one formula the sim and the view share for where a walker is.</summary>
    public static (double X, double Y, double Dx, double Dy) Walked(double x0, double y0, double x1, double y1, ReadOnlySpan<double> via, double f)
    {
        int n = via.Length / 2;
        if (n == 0) return (x0 + (x1 - x0) * f, y0 + (y1 - y0) * f, x1 - x0, y1 - y0);
        double left = f * Length(x0, y0, x1, y1, via), px = x0, py = y0;
        for (int k = 0; k <= n; k++)
        {
            double qx = k < n ? via[2 * k] : x1, qy = k < n ? via[2 * k + 1] : y1;
            double len = Math.Sqrt((qx - px) * (qx - px) + (qy - py) * (qy - py));
            if (left <= len || k == n)
            {
                double g = len > 0 ? Math.Clamp(left / len, 0, 1) : 1;
                return (px + (qx - px) * g, py + (qy - py) * g, qx - px, qy - py);
            }
            left -= len;
            (px, py) = (qx, qy);
        }
        return (x1, y1, 0, 0);
    }

    /// <summary>A leg's length through its corners (m).</summary>
    public static double Length(double x0, double y0, double x1, double y1, ReadOnlySpan<double> via)
    {
        int n = via.Length / 2;
        double total = 0, px = x0, py = y0;
        for (int k = 0; k <= n; k++)
        {
            double qx = k < n ? via[2 * k] : x1, qy = k < n ? via[2 * k + 1] : y1;
            total += Math.Sqrt((qx - px) * (qx - px) + (qy - py) * (qy - py));
            (px, py) = (qx, qy);
        }
        return total;
    }
}

/// <summary>Why a converter wanted less than full: its output store is full (Resource names it), there is no store for its output, a store
/// is at its target, a part is worn, it is switched off, there are too few crew at its seat, or another resource (Resource names it) is made first.</summary>
/// <summary>Skeleton: a load on its way.</summary>
public sealed record LoadSnap(string Word, double Kg, string FromId, string ToId, byte OnFoot = 0);   // OnFoot: a far load no rover can take: 1 storm, 2 dark, 3 flat, 4 none here, 5 could not get there
/// <summary>Skeleton: a tray of solids at a building: in front of it (In) or what it made; ComingKg is on its way to it. Loose: lies here in no tray.</summary>
public sealed record TraySnap(string Resource, string Word, bool In, double Kg, double CapKg, int ComingKg) { public bool Loose { get; init; } public double LeastKg { get; init; } }

public enum HeldWhy : byte { None, Off, NoStore, Full, Target, Worn, Crew, DugOut, Dark, Sunlit, Idle, Waits, Use, Frozen, Sky, Soil, Kept, Tray, Jam }

/// <summary>The finite ground patch a building digs (the icy patch): its name, what digging it yields (resource id), and how much of that
/// is left in it and was there at the start (kg of the yield, at the digger's own yield per kg dug).</summary>
/// <summary>A clocked stock running out: its words (resources.json runs_out, runs_out_then), in how many sols, whether inside the forecast
/// run (else the run's trend carried on), and its kg now.</summary>
/// <summary>Which way a clocked stock goes over the run ahead (kg a sol, + fills), and when it is empty at that rate (sols; null: not within twice the horizon).</summary>
public sealed record StockTrendSnap(string Resource, double KgSol, double? OutSols);
/// <summary>What the sol ahead makes and uses of a resource (kg).</summary>
public sealed record SolFlowSnap(double MadeKg, double UsedKg);

public sealed record StockOutSnap(string What, string Then, string Cell, double Sols, bool InHorizon, double NowKg)
{
    public string Resource { get; init; } = "";
}

/// <summary>An airlock's suitport bank: ports, cycles running and waiting behind them, cycles done since the start, one cycle's length (s), colonist-seconds waited for a free port since the start.</summary>
public sealed record LockSnap(int Ports, int Cycling, int Waiting, long Done, double CycleS, double WaitedS);

/// <summary>The soil in a greenhouse's beds: the share of black soil's harvest it gives now, the organic matter in it and what makes it black soil (kg), and what it gained last sol.</summary>
public sealed record SoilSnap(double Share, double Kg, double FullKg, double GainKgSol);

/// <summary>An ice well's pool: how much of its heat it has, whether it is frozen (First: it was never melted yet), how deep it has sunk (m) and what
/// share of its full water a kilowatt brings up there; how long it stays liquid with no heat (h), what melting it through takes (kWh), the heat going in now and lost (W).</summary>
public sealed record PoolSnap(double HeatFrac, bool Frozen, bool First, double DepthM, double Share, double HoldsH, double ThawKwh, double HeatW, double LossW)
{
    /// <summary>Water it gives, averaged over about a sol.</summary>
    public double KgPerSol { get; init; }
}

public sealed record GroundSnap(string Name, string Yield, double LeftKg, double CapKg);

/// <summary>One converter of a building: how hard it ran (share of rated) and how hard it wanted to, and what held its want down
/// (HeldResource: the store's resource for Full, NoStore and Target).</summary>
public sealed record PartRunSnap(string Name, double Run, double Want)
{
    public HeldWhy Held { get; init; }
    /// <summary>Run by its building's operate seat (a plant's recipe), not a valve that runs on its own.</summary>
    public bool Operated { get; init; }
    /// <summary>It grows a crop (data law "crop"): beds under the sun or racks under lamps.</summary>
    public bool Crop { get; init; }
    public string? HeldResource { get; init; }
    /// <summary>Its inputs and outputs at full run (per second; power in W), by resource id; vents and intakes carry their label.</summary>
    public IReadOnlyList<(string Resource, double PerS)> In { get; init; } = Array.Empty<(string, double)>();
    public IReadOnlyList<(string Resource, double PerS)> Out { get; init; } = Array.Empty<(string, double)>();
}

/// <summary>Capacity is infinite for what has no limit (a slag heap).</summary>
public sealed record StoreSnap(string Resource, string Name, double Level, double Capacity);

/// <summary>
/// An item people make, against its level for the whole colony. Level: in every store together; Keep: made up to this much (kg); Set: by the player, else the colony's own;
/// ForSites: what the building sites still want of it, made on top.
/// </summary>
public sealed record StockSnap(string Resource, double Level, double Keep, bool Set, double Capacity, double ForSites)
{
    /// <summary>The player wants it made before the others.</summary>
    public bool First { get; init; }
    /// <summary>Some of it was made here since the landing.</summary>
    public bool EverMade { get; init; }
    /// <summary>The level one press of + and of − sets, and the lowest there is.</summary>
    public double Up { get; init; }
    public double Down { get; init; }
    public double Least { get; init; }
    /// <summary>It is counted in pieces of this mass (0: weighed).</summary>
    public double PieceKg { get; init; }
    /// <summary>The sites want more than there is.</summary>
    public bool SitesShort => ForSites > Level + 1e-6;
}

/// <summary>A resource as the player reads it (data/resources.json): its name ("Clean water"), the word mid-sentence ("clean water"),
/// what its store is called ("clean water tank"), and its hover in the Mars chain ("" when it is not in it).</summary>
public sealed record ResourceLabel(string Id, string Name, string Word, string Store, string Tip, string Cell = "", int Order = 0)
{
    /// <summary>It comes in whole pieces of this mass (kg; 0: it is weighed), and what more than one are called.</summary>
    public double PieceKg { get; init; }
    public string Pieces { get; init; } = "";
    /// <summary>The short everyday word for it where there is no room ("dirt"); "": Word.</summary>
    public string Plain { get; init; } = "";
    /// <summary>What people do to get it here: "make", "dig".</summary>
    public string Won { get; init; } = "make";
}

public sealed record AirSnap(string Site, double O2Kpa, double Co2Kpa, double N2Kpa, double VolumeM3);

public sealed record CrewSnap(int Alive, int Dead, double MinO2, double MinWater, double MinFood, double MinSleep, double MeanSleep)
{
    /// <summary>The lowest warmth (1 fine, 0 dead of cold or heat).</summary>
    public double MinWarm { get; init; } = 1;
    /// <summary>The colony's mood as of the last hour: the mean, its word, how many are low or fed up, and what pulls everyone down most
    /// (MoodTerm.Count: nothing worth a word) with how many feel it.</summary>
    public double Mood { get; init; } = 0.5;
    public MoodWord Feeling { get; init; } = MoodWord.GettingBy;
    public int LowMoods { get; init; }
    public MoodTerm MoodCause { get; init; } = MoodTerm.Count;
    public int MoodCauseN { get; init; }
    /// <summary>Bad days had in this colony so far.</summary>
    public int BadDays { get; init; }
    /// <summary>Of those alive, how many are too young to work; and how many babies due soon have no bunk to come to.</summary>
    public int Children { get; init; }
    public int BabyBunksShort { get; init; }
    /// <summary>What keeps anyone from having a child now, and the forecast's word if it was that (Room).</summary>
    public BirthHold BirthHold { get; init; }
    public string BirthWhy { get; init; } = "";
}

/// <summary>The ledgers. Mass: what the colony let out (vents, leaks, spills), took in from Mars through
/// intakes (dug regolith, Mars CO2) and had land from Earth. Mission Support: earned (goals, refunds), spent (manifest lines), held.</summary>
public sealed record LedgerSnap(
    double MassVentedKg, double MassErrorKg, double EnergyGeneratedJ, double EnergyErrorJ)
{
    public double MassTakenInKg { get; init; }
    public double MassLandedKg { get; init; }
    public double MsEarned { get; init; }
    public double MsSpent { get; init; }
    public double MsHeld { get; init; }
    public double MsError { get; init; }
}

public enum ShipState : byte { Flying, Parked, Down }
public enum GoalState : byte { Open, Met, Missed }

/// <summary>A goal Earth pays for: how far along (Have of Need, in Unit: "", "kg", "sol", "crew").</summary>
public sealed record GoalSnap(string Id, string Label, double Pays, GoalState State, double Sol, double Have, double Need, string Unit);
public sealed record CargoLineSnap(string Item, string Label, int Count, double Kg, string? Resource);
/// <summary>A ship of a launch window: flying (lands at LandSol), parked in orbit (since ParkedSol, its crew on supplies for SuppliesLeftSols more,
/// and why it waits), or down at (X, Y).</summary>
public sealed record ShipSnap(int Index, string Label, int Window, ShipState State, double LandSol, double ParkedSol, double SuppliesLeftSols,
    int Seats, IReadOnlyList<CargoLineSnap> Cargo, double X, double Y, string Why)
{
    /// <summary>Its cargo is down (on schedule, even while its crew wait in orbit): the lander stands at X, Y.</summary>
    public bool CargoDown { get; init; }
    /// <summary>On its way down now, in sight of the base: X, Y is where it is heading.</summary>
    public bool ComingDown { get; init; }
    /// <summary>The sol its crew landed crowded (supplies out, no room), or -1.</summary>
    public double CrowdedSol { get; init; } = -1;
    /// <summary>Earth's last word on landing its crew ("lands: 8 crew housed and fed past sol 160"), "" if never asked.</summary>
    public string LandWord { get; init; } = "";
}
public sealed record ManifestLineSnap(string Item, string Label, int Count, double Price, bool Seat, double Kg);
public sealed record CatalogueSnap(string Item, string Label, double Price, bool Seat, double Kg);
/// <summary>Where a dust storm stands: not seen yet, warned (orbiters see it build), rising, at its peak, clearing, over.</summary>
public enum StormPhase : byte { Unseen, Warned, Rising, Peak, Clearing, Over }
/// <summary>A hole's way to mended: air going out with the hatches open, the room shut, the patch curing, air bleeding back in.</summary>
public enum HolePhase : byte { Open, Shut, Curing, Filling }

/// <summary>A hole in a room's hull: its width (mm), when it was struck (sol), the air gone through it and the buffer gas in that (kg), how
/// fast it goes now (kg an hour), the pressure in the room and in the rooms next to it (kPa).</summary>
public sealed record HoleSnap(string BuildingId, string Name, HolePhase Phase, double Mm, double StruckSol, double LostKg, double LostN2Kg, double KgH, double RoomKpa, double SiteKpa)
{
    /// <summary>People still in the room, before its hatches shut.</summary>
    public int Inside { get; init; }
    /// <summary>Where on the ground someone stands to patch it.</summary>
    public double X { get; init; }
    public double Y { get; init; }
    public double PatchShare { get; init; }
    public int PatcherIndex { get; init; } = -1;
    public string Patcher { get; init; } = "";
    public bool KitInHand { get; init; }
    public bool AtWall { get; init; }
    public int Kits { get; init; }
    public double CureLeftS { get; init; }
    /// <summary>The air the shut room lacks, and how it goes back in once the patch holds.</summary>
    public required RefillSnap Fill { get; init; }
    /// <summary>Nobody goes out to it till the solar flare is over (the player can still send someone).</summary>
    public bool FlareHeld { get; init; }
}

/// <summary>The last hole mended: the room, when it opened again (sol), the air and buffer gas lost (kg), hours from strike to open.</summary>
public sealed record MendedSnap(string Name, double Sol, double LostKg, double LostN2Kg, double Hours);

/// <summary>Early: hours off yet, told by Earth (Sim/Comms.cs); Warned: its first light has got here, everyone in.</summary>
public enum FlarePhase : byte { Warned, Rising, Peak, Fading, Over, Early }

/// <summary>A room to sit a flare out in: the share of the flare that gets in, and the people it has space for.</summary>
public sealed record ShelterSnap(string Name, double Share, int Seats);

/// <summary>A solar flare: which one (1 the first), its strength against an ordinary one, its clock (sols), the dose rate on the open ground
/// now (mSv an hour) and the whole of it out there (mSv), and the colony's rooms.</summary>
public sealed record FlareSnap(FlarePhase Phase, int Number, double Power, double StartSol, double EndSol, double NowMsvH, double OpenMsv,
    IReadOnlyList<ShelterSnap> Rooms)
{
    public bool Active => Phase != FlarePhase.Over;
    /// <summary>One to run from (events.json big_power); any other is a day or a few more of Mars.</summary>
    public bool Big { get; init; }
}

/// <summary>A dust storm of the event table: its clock in sols (warning, start, peak from and to, end), its peak and present insolation
/// (the share of clear-sky sunlight that reaches the ground), and whether rovers and long trips wait for it now (OutsideHold; near the base work goes on at WorkPace).</summary>
public sealed record StormSnap(string Label, StormPhase Phase, double WarnSol, double StartSol, double PeakSol, double PeakEndSol, double EndSol,
    double PeakInsolation, double Insolation, bool OutsideHold)
{
    /// <summary>It brings more wind than clear air has.</summary>
    public bool MoreWind { get; init; }
    /// <summary>How fast people work outdoors in it now, against clear air (1: as ever).</summary>
    public double WorkPace { get; init; } = 1;
}
/// <summary>A line of the orbital supply depot: what is left, the price of one drop, what one drop carries, and the next ship that
/// leaves more of it there (its sol, how many; -1 when none on its way does).</summary>
public sealed record DepotSnap(string Item, string Label, int Left, double Price, double Kg, string? Resource)
{
    public double NextSol { get; init; } = -1;
    public int NextCount { get; init; }
}
/// <summary>A drop capsule bought off the depot: its line, when it lands (or landed) and where, beside the cargo pad.</summary>
public sealed record DropSnap(string Item, string Label, double LandSol, bool Down, double X, double Y)
{
    /// <summary>Until when the order can still be taken back; -1: too late.</summary>
    public double BackUntilSol { get; init; } = -1;
}

/// <summary>Earth: the Mission Support account, its goals, the fleet, the next window's manifest and Earth's word on its seats.</summary>
public sealed class EarthSnap
{
    /// <summary>How an amount of it is written: "$#M", with the number for the # (data/resources.json).</summary>
    public required string Unit { get; init; }
    /// <summary>An amount of it in words, as money: "$12M".</summary>
    public string Money(double ms) => Written(Unit, ms);
    public static string Written(string unit, double ms) => unit.Replace("#", ms.ToString("0", System.Globalization.CultureInfo.InvariantCulture));
    public required double MsHeld { get; init; }
    /// <summary>If nothing ever came from Earth again: the sols the food and the clean water would last at today's pace (infinity: what is made here keeps up), and the resource that goes first.</summary>
    public double QuietSols { get; init; } = double.PositiveInfinity;
    public string? QuietFirst { get; init; }
    /// <summary>No order gets to Earth now: the line is down (LinkSnap says why).</summary>
    public bool CutOff { get; init; }
    public required IReadOnlyList<GoalSnap> Goals { get; init; }
    public required IReadOnlyList<ShipSnap> Ships { get; init; }
    public required IReadOnlyList<ManifestLineSnap> Manifest { get; init; }
    public required IReadOnlyList<CatalogueSnap> Catalogue { get; init; }
    public required int NextWindow { get; init; }
    public required double LaunchSol { get; init; }
    /// <summary>A ship waits in orbit: Earth launches nothing at the next window.</summary>
    public required bool LaunchHeld { get; init; }
    public required string Note { get; init; }
    public required int ManifestSeats { get; init; }
    /// <summary>Earth's last word on the seats: for how many, yes or no, and why. SeatFor -1: none yet.</summary>
    public required int SeatFor { get; init; }
    public required bool SeatOk { get; init; }
    public required string SeatWhy { get; init; }
    /// <summary>The orbital supply depot and the drop capsules bought off it; the last buy's words; a drop's time from buy to pad (sols) and
    /// how long before touchdown a capsule shows in the sky (sols).</summary>
    public IReadOnlyList<DepotSnap> Depot { get; init; } = Array.Empty<DepotSnap>();
    public IReadOnlyList<DropSnap> Drops { get; init; } = Array.Empty<DropSnap>();
    public string DepotNote { get; init; } = "";
    /// <summary>Built bunks nobody sleeps in yet (the first site): what a landing crew needs.</summary>
    public int BunksFree { get; init; }
    public double DropSols { get; init; }
    public double DescentSols { get; init; }
    /// <summary>How long before touchdown a ship shows in the sky (sols).</summary>
    public double ShipDescentSols { get; init; }
}

/// <summary>A test hole in the ice: where, and what it counts for the drill (3 clean ice, 2 frost all through, 1 a little frost, 0 dust).</summary>
public sealed record BoreSnap(double X, double Y, int Worth);

/// <summary>A water deposit the crew have found by surveying: its family ("icy regolith" or "buried glacier"), middle and bounding radius
/// (world metres), the water share of the material, the cover over it, and the water it holds.</summary>
public sealed record FoundDepositSnap(int Index, string Family, double X, double Y, double RadiusM, double WaterFraction, double DepthM, double WaterKg)
{
    /// <summary>Ice to prove by holes: the rover that would take people there now (null: they walk), and whether it is too far to walk with pleasure.</summary>
    public string? RidesBy { get; init; }
    /// <summary>The rover people wait for: away or charging now, and the day is young. Null: none, they walk.</summary>
    public string? RidesSoon { get; init; }
    public bool FarIce { get; init; } public int Holes { get; init; } public int HolesWanted { get; init; }
    /// <summary>The holes drilled so far, the oldest first.</summary>
    public IReadOnlyList<BoreSnap> Bores { get; init; } = Array.Empty<BoreSnap>();
    /// <summary>Found by a vehicle's ground radar, not surveyed on foot: Confidence sure (rules.radar_confidence), WaterKg a guess.</summary>
    public bool ByRadar { get; init; }
    /// <summary>Proven ice: what the lab found in it ("": nothing to say), and how much ice a drill there gets against ordinary ice.</summary>
    public string IceWords { get; init; } = "";
    public double IceX { get; init; } = 1;
    public double Confidence { get; init; } = 1;
    /// <summary>The first ice, hidden near the base: a core pulled on foot proves it, and a drill can stand there.</summary>
    public bool Near { get; init; }
    /// <summary>How far across it is, by the line the map draws round it (m).</summary>
    public double AcrossM { get; init; }
    /// <summary>A dark patch orbit saw: black sand once it is proved (ByRadar false), a maybe before that.</summary>
    public bool Sand { get; init; }
    /// <summary>The first core near the base, on its way to the lab's check, and who pulled it.</summary>
    public IceCoreStage Core { get; init; }
    public int CoreWho { get; init; } = -1;
}

/// <summary>Where a core is that the lab has not cleared yet: none pulled, in somebody's hands, in the base.</summary>
public enum IceCoreStage : byte { None, Carried, Home }

/// <summary>The scouting fog (vehicles step 2): the explored and surveyed bit grids (the map's Scouting geometry says what a bit means)
/// and the deposits found. Version grows on every change, so a reader redraws only then.</summary>
public sealed record ScoutSnap(int Version, ulong[] Explored, ulong[] Surveyed, IReadOnlyList<FoundDepositSnap> Found)
{
    /// <summary>Cells under a vehicle's ground radar strip (the surveyed grid's geometry).</summary>
    public ulong[] Radar { get; init; } = Array.Empty<ulong>();
    /// <summary>The circles near the base that may hold the first ice: how many orbit marked (0: this colony had its ice from the start), and how many nobody has looked at yet.</summary>
    public int NearHints { get; init; }
    public int NearLeft { get; init; }
    /// <summary>A core pulled this close to the middle of a find proves it (m).</summary>
    public double CoreReachM { get; init; }
    /// <summary>Dark patches that turned out to be only rock.</summary>
    public int DarkRocks { get; init; }
}

public sealed class ColonySnapshot
{
    /// <summary>Skeleton: the way the player builds along (industry, people, lab), read from what stands and what is laid out; "" while nothing of any way is.</summary>
    public string Way { get; init; } = "";
    /// <summary>What the battery pays for in a storm (skeleton 18), "" not chosen yet.</summary>
    /// <summary>The standing word to drill holes in the ice of this deposit: once (Keep false: at first light or when somebody is free), or going on by itself. And where the player aimed.</summary>
    public (int Deposit, bool Keep)? IceHunt { get; init; }
    public (int Deposit, double X, double Y)? IceAim { get; init; }
    /// <summary>The same for the black sand hunt.</summary>
    public (int Deposit, bool Keep)? SandHunt { get; init; }
    /// <summary>The standing word that goes for this spot.</summary>
    public (int Deposit, bool Keep)? HuntFor(FoundDepositSnap f) => f.Sand ? SandHunt : IceHunt;
    /// <summary>Where the power switch stands (spine.json battery.modes ids).</summary>
    public string PowerMode { get; init; } = "";
    /// <summary>The items with a stock level (spine.json store_targets keep), one level each for the whole colony.</summary>
    public IReadOnlyList<StockSnap> Stocks { get; init; } = Array.Empty<StockSnap>();
    /// <summary>What happened to this colony, oldest first.</summary>
    public IReadOnlyList<LogSnap> Log { get; init; } = Array.Empty<LogSnap>();
    /// <summary>The upgrades every building of their kinds has (data/upgrades.json ids).</summary>
    public IReadOnlyList<string> Upgrades { get; init; } = Array.Empty<string>();
    /// <summary>What a covering would do for a kind of building, by "UPGRADE/KIND".</summary>
    public IReadOnlyDictionary<string, CoverSnap> Covers { get; init; } = new Dictionary<string, CoverSnap>();
    /// <summary>The last storm that has cleared (null: none yet).</summary>
    public StormReportSnap? LastStorm { get; init; }
    /// <summary>How generously the colony lives: washing and meals, 0 sparing, 1 normal, 2 generous.</summary>
    /// <summary>What each kind of wind turbine makes on this spot, by its kind.</summary>
    public IReadOnlyDictionary<string, WindSnap> WindKinds { get; init; } = new Dictionary<string, WindSnap>();
    public int WaterStandard { get; init; } = 1;
    public int FoodStandard { get; init; } = 1;
    /// <summary>The career dose limit the cards show the crew's dose against (mSv, laws career_dose_limit_msv; habitats).</summary>
    public double DoseLimitMsv { get; init; } = double.NaN;
    public required double TimeS { get; init; }
    public required double Sol { get; init; }
    public required double LocalHour { get; init; }
    public required string[] Bands { get; init; }
    /// <summary>What the player reads for each band ("Critical" to "Low"), and the share of the battery it leaves alone where the power switch stands; both by its place in <see cref="Bands"/>.</summary>
    public required string[] BandNames { get; init; }
    public required double[] BandFloors { get; init; }
    /// <summary>Per band, under what share the battery charges before it gets any of what is being made (0: never).</summary>
    public required double[] BandCharges { get; init; }
    public required IReadOnlyList<BuildingSnap> Buildings { get; init; }
    /// <summary>The map's ground patches (icy fields) in world metres: drawn under the buildings, and the ground the placement rule reads.</summary>
    /// <summary>Ground levelled for buildings since taken down: it stays level.</summary>
    public IReadOnlyList<MarsColony.Data.LevelPad> OldPads { get; init; } = Array.Empty<MarsColony.Data.LevelPad>();
    public IReadOnlyList<MarsColony.Data.GroundPatch> Ground { get; init; } = Array.Empty<MarsColony.Data.GroundPatch>();
    /// <summary>The scouting fog and the deposits found.</summary>
    public ScoutSnap? Scout { get; init; }
    /// <summary>The vehicles, and the tracks they left.</summary>
    public IReadOnlyList<VehicleSnap> Vehicles { get; init; } = Array.Empty<VehicleSnap>();
    public TracksSnap? Tracks { get; init; }
    /// <summary>The known sites round the base a crewed vehicle can be sent to.</summary>
    public IReadOnlyList<ExpeditionSnap> Sites { get; init; } = Array.Empty<ExpeditionSnap>();
    /// <summary>Ground worn by wheels as graded last (null: none yet).</summary>
    public RoadsSnap? Roads { get; init; }
    /// <summary>Ground trodden by boots round the base (null: nobody has been out yet).</summary>
    public FootSnap? Feet { get; init; }
    /// <summary>How the ground looks where wheels and boots went (null: before the first tick).</summary>
    public WornSnap? Worn { get; init; }
    public required IReadOnlyList<CutSnap> Cuts { get; init; }
    public required IReadOnlyList<StoreSnap> Stores { get; init; }
    public required IReadOnlyList<AirSnap> Air { get; init; }
    public required CrewSnap Crew { get; init; }
    public required LedgerSnap Ledger { get; init; }
    public required double BatteryFrac { get; init; }
    public required double GenerationW { get; init; }
    public required double LoadW { get; init; }
    public required double TickS { get; init; }
    public required IReadOnlyList<CrewMemberSnap> Colonists { get; init; }
    /// <summary>The sun: elevation (deg, negative at night), azimuth (deg from north, clockwise), sunlight on flat ground (W/m2).</summary>
    public required double SunElevationDeg { get; init; }
    public required double SunAzimuthDeg { get; init; }
    public required double SunlightWm2 { get; init; }
    public required double BatteryCapacityJ { get; init; }
    /// <summary>Counts layout changes (a site placed, finished, torn down): the view redraws the buildings when it moves.</summary>
    public int LayoutVersion { get; init; }
    /// <summary>Every air volume's own heat, in building order. Never averaged: each room has its own temperature.</summary>
    public IReadOnlyList<VolumeSnap> Volumes { get; init; } = Array.Empty<VolumeSnap>();
    /// <summary>The outside air now (K).</summary>
    public double OutsideK { get; init; }
    public double SolS { get; init; }   // a sol (s): for per-sol rates in the view
    /// <summary>By home kind: what one more of it draws through a night, empty (W): its heat through the walls at the comfort floor against the
    /// night's mean cold. What the home hints weigh against the battery's spare.</summary>
    public IReadOnlyDictionary<string, double> HomeNightW { get; init; } = new Dictionary<string, double>();
    /// <summary>By kind with a room: what its walls lose through a night kept warm (W), a home or not; and by kind of generator, what a new one makes
    /// through a night on average (W; panels are not in it). Both less what the heat pipe still has to spare: a room joined to the base takes that first. What the card says before a building is placed.</summary>
    public IReadOnlyDictionary<string, double> NightWallW { get; init; } = new Dictionary<string, double>();
    public IReadOnlyDictionary<string, double> NightMadeW { get; init; } = new Dictionary<string, double>();
    /// <summary>What the rooms on the reactor's heat pipe need on average over a sol (W): the electric heaters' share of it is all of it when the reactor is cold.</summary>
    public double PipedMeanW { get; init; }
    /// <summary>Who wanted how much power this tick, on the base's own net, and got how much: machines and heaters apart.</summary>
    public IReadOnlyList<PowerDrawSnap> PowerDraws { get; init; } = Array.Empty<PowerDrawSnap>();
    /// <summary>By band without power now for the battery's floor: the sol that began, minus infinity if nobody saw it.</summary>
    public IReadOnlyDictionary<string, double> PowerCutSince { get; init; } = new Dictionary<string, double>();
    /// <summary>How long the sun is down (h): what a battery has to carry.</summary>
    public double NightH { get; init; }
    /// <summary>Spare parts on every pad (kg), and what one repair takes most often (kg), to count repairs left.</summary>
    public double SparesKg { get; init; }
    public double SparesPerRepairKg { get; init; }
    /// <summary>Open maintenance jobs: worn parts waiting for repair, dusty panels waiting for cleaning; and broken parts.</summary>
    public int RepairsOpen { get; init; }
    public int CleaningsOpen { get; init; }
    public int PartsBroken { get; init; }
    /// <summary>The heat ledger: what came in and the error (J).</summary>
    public double HeatInJ { get; init; }
    public double HeatErrorJ { get; init; }
    /// <summary>Earth: Mission Support, goals, ships and the manifest.</summary>
    public EarthSnap? Earth { get; init; }
    /// <summary>The event table's dust storms (data/events.json), each with its clock and the sky now.</summary>
    public IReadOnlyList<StormSnap> Storms { get; init; } = Array.Empty<StormSnap>();
    /// <summary>The solar flare on its way or on, else the last one that is over; null before the first.</summary>
    public FlareSnap? Flare { get; init; }
    /// <summary>The line to Earth; null when the data has none.</summary>
    public LinkSnap? Link { get; init; }
    /// <summary>Holes in the hull not mended and refilled yet, the last one that was, and the patch kits on the pads (-1: none are kept).</summary>
    public IReadOnlyList<HoleSnap> Holes { get; init; } = Array.Empty<HoleSnap>();
    public MendedSnap? Mended { get; init; }
    public int PatchKits { get; init; } = -1;
    /// <summary>What a new room's air takes from the tanks, kg a m3 of it, and the buffer gas the tanks keep back from it (kg).</summary>
    public double RoomO2KgM3 { get; init; }
    public double RoomN2KgM3 { get; init; }
    public double RoomKeepN2Kg { get; init; }
    /// <summary>Every resource's words, in data order (shared, never changes).</summary>
    public IReadOnlyDictionary<string, ResourceLabel> Labels { get; init; } = new Dictionary<string, ResourceLabel>();
    /// <summary>The tech map and the science lab (null: no tech map in the data).</summary>
    public TechSnap? Tech { get; init; }
}

/// <summary>The first time ahead the battery stands at a band's reserve floor and the solver cuts that band's power: the band, when (sols from
/// the forecast's start), and the buildings it cut then, by id.</summary>
public sealed record FloorHitSnap(string Band, double Sols, IReadOnlyList<string> Cut);

/// <summary>One building's power, its machines' or (Heating) its heaters': what it wanted and what it got (W).</summary>
public readonly record struct PowerDrawSnap(string BuildingId, bool Heating, double WantW, double GotW);

/// <summary>The night ahead, or what is left of the one that is on: from when to when (forecast clocks, sols), what everyone wants and what the generators
/// make on average (W, by building too), and the battery's share when it begins and when the sun is back.</summary>
public sealed record NightSnap(double FromSols, double ToSols, double WantW, double MadeW, double StartFrac, double EndFrac,
    IReadOnlyList<PowerDrawSnap> Draws, IReadOnlyList<(string Id, double W)> Makers)
{
    /// <summary>The battery's share when the sun next goes down: what a whole night starts with, also when the run began in the middle of one.</summary>
    public double DuskFrac { get; init; } = 1;
}

/// <summary>Clocks from running the same solver ahead on a copy. Null = not within the horizon.</summary>
public sealed class ForecastSnapshot
{
    /// <summary>Where the power switch stood in the run.</summary>
    public string PowerMode { get; init; } = "";
    /// <summary>A short run from after this one began, with the switch where it was put since: the quick answer to a flip. Null: none.</summary>
    public ForecastSnapshot? Look { get; private set; }
    /// <summary>When the battery is at its lowest within the first sols, and how low, by sol ahead (each the lowest so far).</summary>
    public IReadOnlyList<(double Sols, double Frac)> LowestBy { get; init; } = Array.Empty<(double, double)>();
    /// <summary>The first night of the run, or null where none came.</summary>
    public NightSnap? Night { get; init; }
    /// <summary>Through a dust storm ahead (the copy's sky dark): whether it ran into one, and its worst: the battery's lowest share and when
    /// (sols from now), the bands cut at their battery floor, the lowest cabin O2, the highest CO2, the coldest home, deaths inside it.</summary>
    public bool StormSeen { get; init; }
    public double StormMinBatteryFrac { get; init; } = 1;
    public double StormMinBatterySols { get; init; }
    public IReadOnlyList<string> StormFloorBands { get; init; } = Array.Empty<string>();
    public double StormMinO2Kpa { get; init; } = double.NaN;
    public double StormMaxCo2Kpa { get; init; } = double.NaN;
    public double StormMinHomeK { get; init; } = double.NaN;
    public int StormDeaths { get; init; }
    /// <summary>What life support and the homes go without in it (J), at the rate they took while there was enough: what the battery is too small for.</summary>
    public double StormLackJ { get; init; }
    /// <summary>Per band, top first, the first floor hit ahead (bands that never hit theirs are left out).</summary>
    public IReadOnlyList<FloorHitSnap> FloorHits { get; init; } = Array.Empty<FloorHitSnap>();
    /// <summary>The local hour the forecast started at, to name a clock by the time of day ("02:10").</summary>
    public double StartLocalHour { get; init; }
    /// <summary>A crew ship that lands crowded ahead (its supplies out, no room): its name, in how many sols, how crowded ("12 crew on 8
    /// bunks"), and the first harm clock at or after it.</summary>
    public string? CrowdedShip { get; init; }
    public double? CrowdedSols { get; init; }
    public string? CrowdedNote { get; init; }
    public double? CrowdedThenSols { get; init; }
    public string? CrowdedThenWhat { get; init; }
    public required double HorizonSols { get; init; }
    public double? AirSols { get; init; }
    public string? AirWhat { get; init; }
    /// <summary>The strip cell the air clock belongs to ("o2" or "co2"): what tripped it, so no view guesses from the words.</summary>
    public string? AirCell { get; init; }
    public double? WaterSols { get; init; }
    /// <summary>The clean water and the food left at the end of the run (kg), and what each lost a sol through it (under 0: it grew).</summary>
    public double WaterEndKg { get; init; }
    public double WaterFallKgSol { get; init; }
    public double FoodEndKg { get; init; }
    public double FoodFallKgSol { get; init; }
    public double? FoodSols { get; init; }
    public double? BatteryEmptySols { get; init; }
    public required double BatteryMinFrac { get; init; }
    /// <summary>The lowest the battery falls in the coming night (or what is left of this one), up to sunrise; null when no sunrise is inside the run.</summary>
    public double? NightMinBatteryFrac { get; init; }
    /// <summary>What the sol ahead makes and uses, by resource (spare parts: a mean sol of the whole run); and the O₂ the crew breathe in it (kg).</summary>
    public IReadOnlyDictionary<string, SolFlowSnap> SolFlows { get; init; } = new Dictionary<string, SolFlowSnap>();
    public double BreathedKgSol { get; init; }
    public required int DeathsAhead { get; init; }
    /// <summary>When the first of them dies (sols from the forecast's start), null when nobody does.</summary>
    public double? DeathSols { get; init; }
    /// <summary>What most of the deaths ahead die of (None when nobody does).</summary>
    public DeathCause DeathCause { get; init; }
    /// <summary>The nights up to the first death ahead (or the whole run when nobody dies), and how many of them ran short: the battery at the
    /// homes floor or under it, so homes (or life support itself) were cut. The share says whether power is the root of it.</summary>
    public int NightsAhead { get; init; } = 1;
    public int ShortNights { get; init; }
    /// <summary>The same over the next few nights (hints.json near_nights_sols), and the lowest the battery falls in them: what is spare now.</summary>
    public int NearNights { get; init; } = 1;
    public int NearShortNights { get; init; }
    public double NearMinBatteryFrac { get; init; } = 1;
    /// <summary>The mean power the bands under the homes (industry, research) get over the same time (W): what the homes could take from them.</summary>
    public double NearLowBandsW { get; init; }
    /// <summary>When a home's air first passes a harm line (cold or heat), and what.</summary>
    public double? TempSols { get; init; }
    public string? TempWhat { get; init; }
    /// <summary>The first part to break within the horizon (a worn part the crew did not repair in time), its building, and whether its
    /// site's pad had the spares for it when it broke.</summary>
    public double? BreakSols { get; init; }
    public string? BreakPart { get; init; }
    public string? BreakBuildingId { get; init; }
    public bool BreakNoSpares { get; init; }
    /// <summary>What the break leads to: the first harm clock at or after it (from now, sols) and what, or null within the horizon.</summary>
    public double? BreakThenSols { get; init; }
    public string? BreakThenWhat { get; init; }
    /// <summary>Spares: when the stores fall under one repair's worth in the run ahead (null: not within the horizon), and the
    /// stock at the start and the end of the run ahead (kg). The trend between them says whether the chain keeps up.</summary>
    public double? SparesOutSols { get; init; }
    /// <summary>When the run ahead makes no spares at all: sols until a repair finds too few, every part wearing on as it does in the run. Null: some are made, or nothing takes any.</summary>
    public double? SparesLastSols { get; init; }
    /// <summary>A dug patch (near ice) running out: the patch's name, and sols until it is dug out (inside the horizon if it empties there,
    /// else the run's dig rate carried on: an extrapolation, said as such). Null: nothing digs a finite patch.</summary>
    /// <summary>Stocks data keeps a clock on (resources.json runs_out) that empty within twice the horizon: inside the run, or the run's
    /// trend carried on. Soonest first.</summary>
    public IReadOnlyList<StockOutSnap> StockOuts { get; init; } = Array.Empty<StockOutSnap>();
    /// <summary>Every clocked stock's trend, running out or not.</summary>
    public IReadOnlyList<StockTrendSnap> StockTrends { get; init; } = Array.Empty<StockTrendSnap>();
    public string? GroundName { get; init; }
    public double? GroundOutSols { get; init; }
    public bool GroundOutInHorizon { get; init; }
    public double SparesStartKg { get; init; }
    public double SparesEndKg { get; init; }
    public double SparesRepairKg { get; init; }
    /// <summary>Sols until no spares at the run ahead's own rate: the clock if it falls inside the horizon, else the run's net change carried on
    /// (an extrapolation, said as such); null when the stock holds or grows: never at this rate.</summary>
    /// <summary>The run ahead ends with more spares than it started with: the chain makes more than the wear takes.</summary>
    public bool SparesGrowing => SparesEndKg > SparesStartKg + 1e-6;
    public double? SparesOutAtRateSols => SparesOutSols ?? (SparesEndKg < SparesStartKg - 1e-6 && HorizonSols > 0
        ? HorizonSols + Math.Max(0, SparesEndKg - SparesRepairKg) / ((SparesStartKg - SparesEndKg) / HorizonSols) : null);
    /// <summary>Earth's word on the manifest's crew seats, from a second copy with them landed now: for how many (0: none on the
    /// manifest, no check), yes or no, and the why line ("seat held: food runs out sol 210 with 8 crew").</summary>
    public int SeatsFor { get; private set; }
    public bool SeatsOk { get; private set; }
    public string SeatsWhy { get; private set; } = "";
    /// <summary>The sol the forecast started from, to name clocks by sol ("CO2 harm sol 41").</summary>
    public double StartSol { get; init; }
    /// <summary>The lowest and highest home temperature ahead (K).</summary>
    public double MinHomeK { get; init; } = double.NaN;
    public double MaxHomeK { get; init; } = double.NaN;

    public ForecastSnapshot WithLook(ForecastSnapshot? look)
    {
        var c = (ForecastSnapshot)MemberwiseClone();
        c.Look = look;
        return c;
    }

    public ForecastSnapshot WithSeats(int seats, bool ok, string why)
    {
        var c = (ForecastSnapshot)MemberwiseClone();
        c.SeatsFor = seats; c.SeatsOk = ok; c.SeatsWhy = why;
        return c;
    }
}

/// <summary>What a covering of bagged regolith (upgrades.json covers) does for a room: the share of a solar flare that gets in and the cosmic ray dose (mSv a year), as it is and with it on;
/// the share of the heat through its walls that stays in; how thick it lies (m).</summary>
public sealed record CoverSnap(double FlareNow, double FlareThen, double DoseNow, double DoseThen, double HeatKept, double ThickM);

/// <summary>How far a reactor's first start has come: the step it is at or on its way to, of how many; its share of full power now; hours till that step is reached, till a look at it
/// starts the next (0: now; NaN: the last step), till it starts that by itself, and till full power if nobody is late with a look.</summary>
public sealed record WarmSnap(int Step, int Steps, double Share, double StepInH, double CheckInH, double AloneInH, double FullInH)
{
    /// <summary>It has settled and waits for somebody to look at it.</summary>
    public bool CheckDue => CheckInH <= 0;
}

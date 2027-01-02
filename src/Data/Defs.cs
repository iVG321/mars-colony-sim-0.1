namespace MarsColony.Data;

/// <summary>The 12 parts of ARCHITECTURE.md section 2.</summary>
public enum PartType { Converter, Generator, Store, Conduit, AirVolume, Heat, Shield, Place, WorkSeat, Wear, Sensor, Drive }

/// <summary>Data: gigabytes the dishes can send (comms). It weighs nothing and is in no ledger.</summary>
public enum ResourceKind { Energy, Mass, Gas, Points, Data, Heat }

public sealed class ResourceDef
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required ResourceKind Kind { get; init; }
    /// <summary>kg/mol, gases only.</summary>
    public double MolarMass { get; init; }
    /// <summary>The name of its picture, game/art/items/NAME.png; its id when data gives none. The view draws a plain crate where there is no such file.</summary>
    public string Picture { get; init; } = "";
    /// <summary>A building's kit (made by the loader, one per kind with a kit in its header).</summary>
    public bool IsKit { get; init; }
    /// <summary>Its store as the words say it ("steel rack", "clean water tank"); "&lt;name&gt; store" when data gives none.</summary>
    public string Store { get; init; } = "";
    /// <summary>data "from": whose it is, as the build card says it ("your digger"); "" when data gives none.</summary>
    public string From { get; init; } = "";
    /// <summary>data "no_limit": heaped on open ground, so no store of it is ever full (slag).</summary>
    public bool NoLimit { get; init; }
    /// <summary>How an amount in a point store is written, # for the number ("$#M"); "kg" for the rest.</summary>
    public string Unit { get; init; } = "kg";
    /// <summary>Its row's hover in the Colony tab's Mars chain; a resource with one is in that list.</summary>
    public string Tip { get; init; } = "";
    /// <summary>The top strip cell that shows it ("water", "food", "spares", "industry"), "stores" for a Colony tab row only, or "".</summary>
    public string Cell { get; init; } = "";
    /// <summary>data "runs_out": the forecast keeps a clock on this stock (the lowest site's) and Needs you names it in these words ("buffer
    /// gas runs out"), with "runs_out_then" after it (what follows). Empty: no clock.</summary>
    public string RunsOut { get; init; } = "";
    public string RunsOutThen { get; init; } = "";
    /// <summary>data "runs_out_cell": the strip cell its run-out row points at ("o2"); else its own cell.</summary>
    public string RunsOutCell { get; init; } = "";
    /// <summary>data "piece_kg": it comes in whole pieces of this mass and is told by the piece ("2 robotics kits"), Name being one of them and Pieces more; 0 for all that is weighed.</summary>
    public double PieceKg { get; init; }
    /// <summary>The short everyday word for it ("dirt"); "": its name.</summary>
    public string Plain { get; init; } = "";
    /// <summary>What people do to get it here: "make", "dig".</summary>
    public string Won { get; init; } = "make";
    public string Pieces { get; init; } = "";
    /// <summary>data "joined": it came into the game after saves were out there; read as a part's (FORMAT.md, "joined").</summary>
    public int Joined { get; init; }
    /// <summary>data "was": the id it had in saves from before round WasTill ("parts" is "beams" since round 3): what those hold of it is this now, kilo for kilo. Null: always this one.</summary>
    public string? Was { get; init; }
    public int WasTill { get; init; }
    /// <summary>The id a save knows it by that has the rounds up to this one.</summary>
    public string IdAsOf(int joined) => Was != null && joined < WasTill ? Was : Id;
}

/// <summary>A rate of one resource: per second in SI (W for energy, kg/s for mass). A vent output names its label in Vent and has Resource null;
/// an intake input (taken from the outside, Mars air) names its label in Vent too, on the input side.</summary>
public readonly record struct Flow(string? Resource, string? Vent, double PerSecond);

public sealed class PartDef
{
    public required PartType Type { get; init; }
    public string? Name { get; init; }
    public string? Law { get; init; }
    /// <summary>Band name given by the part itself, or null for the family band.</summary>
    public string? Band { get; init; }
    public string? Resource { get; init; }
    public string? Serves { get; init; }
    /// <summary>A work seat's kind of work for the crew's priorities (Work.Names), or null for the seat's own (operate).</summary>
    public string? Work { get; init; }
    /// <summary>A wear part: the name of the part it wears (a converter's name), or null for the building's machines as a whole.</summary>
    public string? Of { get; init; }
    /// <summary>Every name in "of" when it is a list (a work seat that runs several converters); Of is the first.</summary>
    public IReadOnlyList<string> OfAll { get; init; } = Array.Empty<string>();
    /// <summary>Plain numbers of the part, by key, as written (units in the key).</summary>
    public required IReadOnlyDictionary<string, double> Num { get; init; }
    public IReadOnlyList<Flow> In { get; init; } = Array.Empty<Flow>();
    public IReadOnlyList<Flow> Out { get; init; } = Array.Empty<Flow>();

    /// <summary>Which round of later parts this one came with, 0 for one that was always there: an older save is read without it, then gets it (FORMAT.md).</summary>
    public int Joined => (int)Get("joined", 0);
    /// <summary>data "was" and "was_till": its name in saves from before that round (FORMAT.md, "joined").</summary>
    public string? Was { get; init; }
    public string? NameAsOf(int joined) => Was != null && joined < Get("was_till", 0) ? Was : Name;

    public double Get(string key, double fallback) => Num.TryGetValue(key, out var v) ? v : fallback;
    public double Need(string key) => Num.TryGetValue(key, out var v) ? v : throw new DataException($"part {Type} {Name} is missing '{key}'");
}

public sealed class SpecialDef
{
    public required string Kind { get; init; }
    public required IReadOnlyDictionary<string, double> Num { get; init; }
    public double Need(string key) => Num.TryGetValue(key, out var v) ? v : throw new DataException($"special {Kind} is missing '{key}'");
    /// <summary>A vehicle_dock that comes with a vehicle of this kind (data/vehicles.json): it stands on the pad when the pad is built, and goes with it.</summary>
    public string? Brings { get; init; }
}

/// <summary>Header: the ring (m) no other footprint may enter. All: against anything; Rooms: against any pressurised room it does not dock to
/// (the strip people and a rover pass along its wall); Homes: against a building people sleep in; Same: against another of the same kind
/// (a rotor's wake). The gap two buildings need is the larger of their rings; two pressurised rooms need none (they are joined to one base, and only may not overlap).</summary>
public sealed record Clearance(double All, double Homes, double Same)
{
    public double Rooms { get; init; }
    /// <summary>Panels that stand in rows: what two of one group turned the same way keep between them, in place of the rings.</summary>
    public RowGap? Row { get; init; }
    /// <summary>The kinds it works with may stand this near (m), whatever the rings of either say: a slag heap by its smelter.</summary>
    public IReadOnlyList<string> NearKinds { get; init; } = Array.Empty<string>();
    public double NearM { get; init; }
    /// <summary>What two buildings keep between them.</summary>
    public static double Between(BuildingDef a, BuildingDef b, bool sameKind)
        => a.Pressurised && b.Pressurised ? 0 : a.Clearance.NearKinds.Contains(b.Id) ? a.Clearance.NearM : b.Clearance.NearKinds.Contains(a.Id) ? b.Clearance.NearM
            : Math.Max(a.Clearance.Against(b, sameKind), b.Clearance.Against(a, sameKind));
    public double Largest => Math.Max(Math.Max(All, Rooms), Math.Max(Homes, Same));
    public double Against(BuildingDef other, bool sameKind)
        => Math.Max(Math.Max(All, other.Pressurised ? Rooms : 0), Math.Max(other.IsHome ? Homes : 0, sameKind ? Same : 0));
}

/// <summary>Header clearance.row: two kinds of one group, turned the same way, stand SideM apart along the row (their widths) or EndM apart
/// between rows (their depths, the cleaning path). Where the two are the same the turn does not matter.</summary>
public sealed record RowGap(string Group, double SideM, double EndM);

/// <summary>Header waits: Say on its build menu card until one of Until (a resource in store, or a kind that stands) is here. Works: it is of use at once
/// and the line says where it comes in the chain, so it does not warn.</summary>
public sealed record WaitsDef(string Say, IReadOnlyList<string> Until, bool Works);

/// <summary>Header pile: the resource heaped, where (m from the middle, before turning; x east, y north), the widest it is drawn and its loose density.</summary>
public sealed record PileDef(string Resource, double X, double Y, double MaxRadiusM, double DensityKgM3);

/// <summary>Header stacks: a resource laid out in pieces of so many kilos, how many across (east), deep (north) and high, and how far apart (m), round a spot (m from the middle, before turning).</summary>
public sealed record StackDef(string Resource, double X, double Y, double PieceKg, int Across, int Deep, int High, double StepX, double StepY, double StepZ);

/// <summary>Header: what building it takes. KitKg: the Earth kit's mass (it arrives in Crates crates on the cargo pad, one carry each);
/// Local: Mars materials by resource (kg), carried from the store that holds them (steel from the steel rack, bricks from the stack);
/// CrewHours of work at the site by up to Crew colonists at once, each drawing PowerKw of tools while they work.</summary>
public sealed record BuildCost(double KitKg, int Crates, double CrewHours, int Crew, double PowerKw)
{
    public IReadOnlyDictionary<string, double> Local { get; init; } = new Dictionary<string, double>();
    /// <summary>data "earth_part": what Earth sells of a building the crew finish with Mars materials ("Solar cell pack"); null: a whole kit.</summary>
    public string? EarthPart { get; init; }
    /// <summary>Ground dug at the site (m3): crew time at crew.json dig_m3_per_crew_h on top of CrewHours (underground kinds).</summary>
    public double DigM3 { get; init; }
    /// <summary>What is left of the dug ground once the cover is back on (m3): it goes to the site's SpoilTo store as the work goes
    /// (laws regolith_bulk_density), and what that store cannot hold is tipped on the spoil heap beside the site (the "spoil" vent).</summary>
    public double SpoilM3 { get; init; }
    public string? SpoilTo { get; init; }
    /// <summary>Mars materials for each km from the site it serves (a pipe), on top of Local (build_cost per_km).</summary>
    public IReadOnlyDictionary<string, double> PerKm { get; init; } = new Dictionary<string, double>();
    /// <summary>The cost of one that stands this far (km) from its site.</summary>
    public BuildCost At(double km) => PerKm.Count == 0 ? this : this with { Local = Local.Keys.Union(PerKm.Keys).ToDictionary(r => r, r => Local.GetValueOrDefault(r) + PerKm.GetValueOrDefault(r) * km, StringComparer.Ordinal), PerKm = new Dictionary<string, double>() };
    /// <summary>data "before": the Mars materials it took in saves from before a round, for a site that was going up then: only where one of them went.</summary>
    public (int Round, IReadOnlyDictionary<string, double> Local)? Before { get; init; }
    /// <summary>What it took in a save that has the rounds up to this one: nothing that joined later.</summary>
    public BuildCost AsOf(int joined, IReadOnlyDictionary<string, ResourceDef> res)
        => (Before is { } b && joined < b.Round ? b.Local : Local) is var was && (!ReferenceEquals(was, Local) || was.Keys.Any(k => res[k].Joined > joined))
            ? this with { Local = was.Where(x => res[x.Key].Joined <= joined).ToDictionary(x => x.Key, x => x.Value, StringComparer.Ordinal) } : this;
    /// <summary>Everything the site takes in, kit and Mars materials (kg): the mass that stands as the building.</summary>
    public double TotalKg => KitKg + Local.Values.Sum();
}

/// <summary>Where a building's hatch is, in its own frame before the turn: the point on its edge and the way it looks (a unit vector, y north).</summary>
public readonly record struct DockPoint(double X, double Y, double Nx, double Ny);

public sealed class BuildingDef
{
    public required string Id { get; init; }
    public required string Family { get; init; }
    /// <summary>Header: for placing, building and drawing. The solver never reads it.</summary>
    public required string Name { get; init; }
    /// <summary>Header: footprint in metres (width along x, depth along y before turning) and the 3D model's name.</summary>
    public double FootprintW { get; init; } = 1;
    public double FootprintD { get; init; } = 1;
    public string Model { get; init; } = "";
    public Clearance Clearance { get; init; } = new(0, 0, 0);
    /// <summary>Header: dock ports, before turning: the middle of a face (n, e, s, w), or a hatch at an angle just off one (a bent passage).
    /// Another building's dock may meet one here.</summary>
    public IReadOnlyList<DockPoint> Docks { get; init; } = Array.Empty<DockPoint>();
    /// <summary>Header bend_of: this is that passage with a bend in it, from the same kit. The build menu shows only the straight one. Null: a kind of its own.</summary>
    public string? BendOf { get; init; }
    /// <summary>The bent piece of this passage (the kind whose bend_of names it), or null.</summary>
    public string? Bend { get; internal set; }
    public BuildCost Cost { get; init; } = new(0, 1, 0, 1, 0);
    /// <summary>Header: the build menu group it sits in, or null when the player cannot build it.</summary>
    public string? Menu { get; init; }
    public string Unlock { get; init; } = "";
    /// <summary>Header: the one line the build menu shows.</summary>
    public string Blurb { get; init; } = "";
    /// <summary>Header for_what: what a building on a far deposit is for and what it takes, for that deposit's card while there is no kit for one.</summary>
    public string ForWhat { get; init; } = "";
    /// <summary>Header waits: what it needs from the rest of the colony before it is any use, for its build menu card. Null: nothing worth a word.</summary>
    public WaitsDef? Waits { get; init; }
    /// <summary>Header marked: a spot the player marks on the ground, not a building raised: it stands at once, costs nothing and is cleared at once.
    /// Its build_cost only finishes a site an older save left half built. A heap of what has no limit goes to the newest one first.</summary>
    public bool Marked { get; init; }
    /// <summary>Header pile: where the heap of what it stores is drawn, growing with the amount; null for none.</summary>
    public PileDef? Pile { get; init; }
    public IReadOnlyList<StackDef> Stacks { get; init; } = Array.Empty<StackDef>();
    /// <summary>Header card_note: a line its card always says, standing or going up ("stands on its own"), or empty.</summary>
    public string CardNote { get; init; } = "";
    /// <summary>Header: the ground kind (data/ground.json) its whole footprint must stand on (an ice drill on icy ground), or null for anywhere.</summary>
    public string? SitsOn { get; init; }
    /// <summary>Header work_side: the side (n, e, s or w, before turning) people work on it from outside: a solar tile's low edge, where they reach the glass
    /// and are not hidden behind it. As a step out of the middle; (0, 0): whichever side is nearest the airlock.</summary>
    public (int X, int Y) WorkSide { get; init; }
    /// <summary>Header own_grid: its parts are on nets of its own (its solar mat, battery and piles), never on the site's: a field building out on
    /// the map, past any cable. What it makes leaves only by a vehicle's haul (a store part with haul_out).</summary>
    public bool OwnGrid { get; init; }
    /// <summary>Header power_reach_m: how far (m, edge to edge) an own-grid building's cables reach: panels, a battery, a turbine or a reactor placed
    /// that near it out in the field feed its grid. 0: it takes none.</summary>
    public double PowerReachM { get; init; }
    /// <summary>It only makes or keeps power, so it can stand out in the field on another building's own grid.</summary>
    public bool FitsFieldGrid => PipesHome || IsPowerSource && !OwnGrid && !Pressurised && Special == null && Parts.All(p => p.Type is PartType.Generator or PartType.Wear || p.Type == PartType.Store && p.Resource == "power");
    /// <summary>Header digs: the deposit family (World layer, "icy regolith") it must stand over, found by the crew or a radar; null for none.
    /// It may stand off the flat build zone on gentle ground (world.json terrain.slopes.dig_max), and its intake digs that deposit down.</summary>
    public string? Digs { get; init; }
    /// <summary>Header deposit_split: the two outputs of its digging converter that the deposit's own water fraction splits (water, rest); the
    /// data's rates are the nominal grade, the model re-splits their sum per deposit.</summary>
    public string? SplitWater { get; init; }
    public string? SplitRest { get; init; }
    /// <summary>The deposit family it digs as the World layer names it ("buried glacier"), or null.</summary>
    public string? DigsFamily => Digs?.Replace('_', ' ');
    public required IReadOnlyList<PartDef> Parts { get; init; }
    public SpecialDef? Special { get; init; }

    /// <summary>It must stand within NearM (edge to edge) of a building of this kind, or null for anywhere: a radiator panel by the plant it
    /// cools (its heat part's serves and reach_m).</summary>
    public string? NearKind { get; init; }
    public double NearM { get; init; }

    /// <summary>Header upgrades: the kind this one is the next step of. It is built over a standing one of that kind, on its very spot, while that
    /// one runs on; finished, it takes its place, its name and all it holds (Build.cs). Null: an ordinary building.</summary>
    public string? Upgrades { get; init; }
    /// <summary>Header slots: how many upgrades of its own it takes (data/upgrades.json).</summary>
    public int Slots { get; init; }
    /// <summary>The upgrade this is the fitting job of: a site over a standing building of kind Upgrades that never stands itself. Null: a real building.</summary>
    public UpgradeDef? Fit { get; init; }
    /// <summary>Header street: a drag lays a chain of them (Host/Street.cs).</summary>
    public bool Street { get; init; }
    /// <summary>Header low: too low to stand in anybody's view (a panel, a pad, a heap). See Outlook.</summary>
    public bool Low { get; init; }

    /// <summary>The same building with other parts (its upgrades, Upgrades.cs).</summary>
    internal BuildingDef WithParts(IReadOnlyList<PartDef> parts, SpecialDef? special, BuildCost? cost = null) => new()
    {
        Id = Id, Family = Family, Name = Name, FootprintW = FootprintW, FootprintD = FootprintD, Model = Model, Clearance = Clearance, Docks = Docks, Cost = cost ?? Cost, Menu = Menu, Unlock = Unlock,
        Blurb = Blurb, ForWhat = ForWhat, Waits = Waits, CardNote = CardNote, Marked = Marked, Pile = Pile, Stacks = Stacks, SitsOn = SitsOn, WorkSide = WorkSide, OwnGrid = OwnGrid, PowerReachM = PowerReachM, Digs = Digs, SplitWater = SplitWater, SplitRest = SplitRest, Parts = parts, Special = special,
        NearKind = NearKind, NearM = NearM, BendOf = BendOf, Bend = Bend, KitOf = KitOf, Moves = Moves, RichOn = RichOn, Upgrades = Upgrades, Slots = Slots, Fit = Fit, Street = Street, Low = Low, IsHome = IsHome, Pressurised = Pressurised,
    };

    /// <summary>The building as saves made before its later parts know it: without the parts whose "joined" number is over this one, and at the price it had (FORMAT.md, "joined").</summary>
    public BuildingDef AsOf(int joined, IReadOnlyDictionary<string, ResourceDef> res)
        => joined == int.MaxValue ? this : WithParts(Parts.Where(p => p.Joined <= joined).ToList(), Special, Cost.AsOf(joined, res));

    /// <summary>People sleep in it (it has a place that serves sleep).</summary>
    public bool IsHome { get; init; }
    /// <summary>It holds cabin air: it has to dock to another pressurised building, or be the first.</summary>
    public bool Pressurised { get; init; }
    /// <summary>A room's walls and roof (m2): all its heat part's walls but the floor it stands on.</summary>
    public double OutsideM2 => Math.Max(0, Parts.Where(p => p.Type == PartType.Heat).Sum(p => p.Get("wall_m2", 0)) - FootprintW * FootprintD);
    /// <summary>The air it holds (m3), 0 for one without a room.</summary>
    public double AirM3 => Parts.Where(p => p.Type == PartType.AirVolume).Sum(p => p.Get("volume_m3", 0));
    /// <summary>Header kit_of: it is raised from that kind's kit (an ice drill is a digger with a drill on), or null for its own.</summary>
    public string? KitOf { get; init; }
    /// <summary>Header moves: its card offers to pack it up and set it up on another spot.</summary>
    public bool Moves { get; init; }
    /// <summary>Header rich_on: the ground kind on which its converter's rich_ rate holds (a digger on black sand).</summary>
    public string? RichOn { get; init; }
    /// <summary>The resource its kit is, or null if it has no kit.</summary>
    public string? KitResource => Cost.KitKg > 0 ? "kit_" + (KitOf ?? BendOf ?? Id) : null;
    /// <summary>What Earth sells for it, by name: "Ice drill kit", or its own Earth part ("Solar cell pack").</summary>
    public string KitName => Cost.EarthPart ?? Name + " kit";
    /// <summary>The same where the building is named already: "kit", or "solar cell pack".</summary>
    public string KitWord => Cost.EarthPart?.ToLowerInvariant() ?? "kit";
    /// <summary>It can be built (and taken down): it has an Earth kit, Mars materials, or both.</summary>
    public bool Buildable => Cost.KitKg > 0 || Cost.Local.Count > 0;
    /// <summary>What it takes from an own-grid building it stands by it sends home to its site (a converter with to_site): a pipe.</summary>
    public bool PipesHome => Parts.Any(p => p.Get("to_site", 0) > 0);
    /// <summary>It takes power to run: a machine, a heater, a powered seat, or a law that works out the power itself (lamps over a crop, splitting water or CO₂).</summary>
    public bool DrawsPower => Parts.Any(p => p.In.Any(f => f.Resource == "power") || p.Get("heater_kw", 0) > 0 || p.Get("power_kw", 0) > 0 || p.Get("led_efficacy_umol_j", 0) > 0 || p.Law is "electrolysis" or "co2_electrolysis");
    /// <summary>It is there to feed the power net: a generator part, or a store of power (a battery). Taking it down or switching it off asks first.
    /// A home with a panel and a pack on its roof is a home, not a power source.</summary>
    /// <summary>It makes power. A battery only keeps what others make: HALE-9 never puts one forward for the nights, how many there are is the player's choice (skeleton 18j).</summary>
    public bool MakesPower => !IsHome && Parts.Any(p => p.Type == PartType.Generator);
    public bool IsPowerSource => !IsHome && Parts.Any(p => p.Type == PartType.Generator || (p.Type == PartType.Store && p.Resource == "power"));
}

/// <summary>How much of something people make the colony keeps (spine.json store_targets keep): the level until the player sets their own.</summary>
public sealed record KeepRule(double Kg, double PerPersonKg, double MostKg, double StepKg, double LeastKg, double PieceKg)
{
    /// <summary>The level for so many people, in whole steps.</summary>
    public double For(int people) => Math.Max(LeastKg, Math.Clamp(Math.Round(PerPersonKg * people / StepKg) * StepKg, Kg, MostKg));

    /// <summary>One press of + or − from here: a step, five from ten steps up, always onto a round number.</summary>
    public double Step(double from, bool up)
    {
        double big = 10 * StepKg, by = (up ? from >= big - 1e-9 : from > big + 1e-9) ? 5 * StepKg : StepKg;
        double to = up ? (Math.Floor(from / by + 1e-6) + 1) * by : (Math.Ceiling(from / by - 1e-6) - 1) * by;
        return Math.Max(LeastKg, to);
    }
}

public sealed class StoreTarget
{
    public double? FillToKpa, DrainToKpa, FillToFrac, DrainToKg, DrainToFrac;
    /// <summary>A level for the whole colony that the player can set; null: not one of those.</summary>
    public KeepRule? Keep;
    /// <summary>The drain target holds back only converters that vent (a relief valve); one that carries the resource on into another net runs at any level.</summary>
    public bool DrainVentsOnly;
    /// <summary>Per band index: what stays in the net's stores for each person who lives there, out of that band's reach (kg); null: nothing.</summary>
    public double[]? KeepPerPersonKg;
    /// <summary>Fill target per band index (share of the net's capacity), NaN where the band keeps fill_to: makers in a lower band stop
    /// short, so the life support makers (the water recycler) always have room. Null if none.</summary>
    public double[]? FillToFracByBand;
    /// <summary>The band a maker with a fill target of its own band asks for power in while the net holds plenty (-1: none): from SpareOverSols of the whole crew's use of it, until it falls under SpareAgainSols.</summary>
    public int SpareBand = -1;
    public double SpareOverSols, SpareAgainSols;
    /// <summary>Makers of this resource wait while the site holds under WaitsForKg of that one (parts wait for spares: the steel goes to the lathe first). Null if they never wait.</summary>
    public string? WaitsFor;
    public double WaitsForKg;
    /// <summary>Building sites and upgrades leave this much of it in store (kg): the spares the next repairs need.</summary>
    public double SitesLeaveKg;
    /// <summary>How many hours' work of it must lie there before crew are sent to a plant for it.</summary>
    public double BatchH;
    /// <summary>It is worked off as it comes and nobody waits for it: a machine with none of it is no shortage.</summary>
    public bool SideLine;
}

/// <summary>spine.json heat: the setpoints every air volume is held to, and the bands that pay for them.</summary>
public sealed class HeatRules
{
    /// <summary>The life support heater holds the volume at or above this (K).</summary>
    public required double LifeSupportFloorK { get; init; }
    /// <summary>The comfort heater (homes band) holds it at or above this (K).</summary>
    public required double ComfortFloorK { get; init; }
    /// <summary>The radiator sheds heat above this (K).</summary>
    public required double CoolAboveK { get; init; }
    /// <summary>How long the comfort heater takes to make up a room's last bit under the comfort floor (s).</summary>
    public required double CatchUpS { get; init; }
    /// <summary>A room nobody is in, sleeps in or works in at night cools to this (K), and is at ReadyK again when the crew get up, reckoned with this share of its heater.</summary>
    public required double EmptyNightK { get; init; }
    public required double EmptyNightHeaterShare { get; init; }
    public required double EmptyNightReadyK { get; init; }
    /// <summary>So long after that (h) it may still be a degree under ReadyK before anything calls it cool.</summary>
    public required double EmptyNightCatchUpH { get; init; }
    /// <summary>A room switched off is only kept free of frost (K).</summary>
    public required double OffFloorK { get; init; }
}

/// <summary>spine.json wear: when a part counts as worn, what it gives then, and when a panel wants cleaning.</summary>
public sealed class WearRules
{
    /// <summary>Under this condition a part is worn: a repair is posted and its output falls.</summary>
    public required double WornBelow { get; init; }
    /// <summary>Output share just before it breaks (condition 0+); it falls linearly to this from full at WornBelow.</summary>
    public required double WornOutputAtZero { get; init; }
    /// <summary>A panel whose dust leaves less than this share of its output posts a cleaning job.</summary>
    public required double CleanBelow { get; init; }
    /// <summary>The band wiping a panel ranks in, whatever band its power serves.</summary>
    public required string CleanBand { get; init; }
    /// <summary>How long the crew leave the dust they landed to until the player sends somebody.</summary>
    public double CleanFirstOrderSols { get; init; }
}

/// <summary>Work seats (data/spine.json work). Curve: the crew share's power at a plant unless its seat says its own. Care*: buildings that run on
/// without crew (empty_run): hours a day a full crew has to be there, how fast care follows (sols), the care auto crew are called at and stay to.</summary>
public sealed record WorkRules(double Curve, double CareShiftH, double CareFadeSols, double CareCall, double CareStay);

public sealed class Spine
{
    public required WorkRules Work { get; init; }
    public required HeatRules Heat { get; init; }
    public required WearRules Wear { get; init; }
    /// <summary>Coming down takes this share of the crew hours that putting it up took.</summary>
    public double TeardownShare { get; init; } = 0.5;
    /// <summary>How far ahead (sols) the what-if runs before a power source is taken down or switched off (spine confirm).</summary>
    public double ConfirmCheckSols { get; init; } = 2;
    /// <summary>The live forecast: how far it looks at most and at least (sols), the crew x sols one run may cost, and the most of one core its routine runs take.</summary>
    public double ForecastMaxSols { get; init; }
    public double ForecastMinSols { get; init; }
    public double ForecastCrewSols { get; init; }
    public double ForecastBusyShare { get; init; }
    /// <summary>The forecast calls the food or the clean water out under this many days of everyone's need.</summary>
    public double ForecastOutDays { get; init; }
    /// <summary>How far a forecast of so many people looks (whole sols).</summary>
    public double ForecastSols(int crew) => Math.Clamp(Math.Floor(ForecastCrewSols / Math.Max(1, crew)), ForecastMinSols, ForecastMaxSols);
    public required string[] Bands { get; init; }
    /// <summary>What the player reads for each band, by band index (spine band_names).</summary>
    public required string[] BandNames { get; init; }
    public required int BumpBands { get; init; }
    /// <summary>Battery reserve floor per band index, as a share of capacity.</summary>
    public required double[] ReserveFloor { get; init; }
    /// <summary>A band resting at its floor draws on the battery again this share over it (spine battery.resume_over); the most any band keeps in a field building's own battery (battery.alone_floor).</summary>
    public double ResumeOver { get; init; }
    public double AloneFloor { get; init; }
    /// <summary>Per band: under this share of its capacity the battery charges before the band gets any of what is being made (spine battery.charge_first; 0: never).</summary>
    public required double[] ChargeFirst { get; init; }
    /// <summary>The places of the power switch (spine battery.modes), from left to right; the one it stands in until somebody turns it; and how far the quick look ahead goes (sols).</summary>
    public required IReadOnlyList<PowerMode> Modes { get; init; }
    public required int FirstMode { get; init; }
    public double ModeLookSols { get; init; }
    /// <summary>A mode by its id; the first one for a word nobody knows.</summary>
    public PowerMode Mode(string id) => Modes.FirstOrDefault(m => m.Id == id) ?? Modes[FirstMode];
    /// <summary>A machine that went dark at its step starts again once there is power for this share of what it wants (battery.start_share).</summary>
    public double StartShare { get; init; }
    /// <summary>A machine so long without power is left by its open places' people, and they come back once it could have run so long (battery.dark_leave_h, dark_back_h; s).</summary>
    public double DarkLeaveS { get; init; }
    public double DarkBackS { get; init; }
    /// <summary>Share of its capacity a battery built during play holds when it stands up (spine battery.arrival_charge).</summary>
    public double BatteryArrivalCharge { get; init; }
    public required double MinLoadDefault { get; init; }
    public required IReadOnlyDictionary<string, string> FamilyBand { get; init; }
    public required IReadOnlyDictionary<string, string> BandOf { get; init; }
    public required IReadOnlyDictionary<string, StoreTarget> StoreTargets { get; init; }
    /// <summary>What one person makes, while a site waits for it or its stock is low, before others start on more building work (make_first).</summary>
    public IReadOnlyList<string> MakeFirst { get; init; } = Array.Empty<string>();
    /// <summary>Under this share of its level a stock counts as low.</summary>
    public double CallBelow { get; init; } = 1;
    /// <summary>A mark on an item's stock (waits_for and the like) never stands above this share of the level the player keeps of it.</summary>
    public double WaitsNear { get; init; } = 1;
    /// <summary>At most one such maker for every so many people at a site, at least one.</summary>
    public double MakeCrewEach { get; init; } = 1;

    public int BandIndex(string band)
    {
        int i = Array.IndexOf(Bands, band);
        return i >= 0 ? i : throw new DataException($"unknown band '{band}'");
    }
}

public sealed class CrewDef
{
    public required IReadOnlyDictionary<string, double> Num { get; init; }
    public required string[] FirstNames { get; init; }
    public required string[] LastNames { get; init; }
    public double Need(string key) => Num.TryGetValue(key, out var v) ? v : throw new DataException($"crew.json is missing '{key}'");
}

/// <summary>Who the colonists are and how they feel (data/people.json): its numbers, and the traits a person can have.</summary>
public sealed class PeopleDef
{
    /// <summary>What a trait can weigh, in this order (a trait's Weights).</summary>
    public static readonly string[] Weighs = { "food", "water", "rest", "comfort", "company", "clean", "storm" };
    public static int WeightCount => Weighs.Length;
    public required IReadOnlyDictionary<string, double> Values { get; init; }
    public required IReadOnlyList<TraitDef> Traits { get; init; }
    /// <summary>First names for the Mars-born, in order.</summary>
    public required IReadOnlyList<string> BornNames { get; init; }
    public double Num(string key) => Values.TryGetValue(key, out var v) ? v : throw new DataException($"people.json is missing '{key}'");

    IReadOnlyList<(string, string)>[]? _pairs;
    /// <summary>Two trait numbers (index + 1, 0 none) as the card reads them; every pair is made once.</summary>
    public IReadOnlyList<(string Label, string Says)> Of(int a, int b)
    {
        int n = Traits.Count + 1;
        var pairs = _pairs ??= Enumerable.Range(0, n * n).Select(k => (IReadOnlyList<(string, string)>)new[] { k / n, k % n }.Where(x => x > 0).Select(x => (Traits[x - 1].Label, Traits[x - 1].Says)).ToArray()).ToArray();
        return pairs[a * n + b];
    }
}

/// <summary>A trait: its name, what it means, a standing shift of the mood, how much each pull counts (PeopleDef.Weighs order; DownOnly: only what pulls them down) and which traits
/// it never goes with.</summary>
public sealed record TraitDef(string Id, string Label, string Says, double Mood, double[] Weights, bool DownOnly, IReadOnlyList<string> Clash, bool FromEarth = false);

public sealed class PlacedBuilding
{
    public required string Kind { get; init; }
    public required string Id { get; init; }
    public required IReadOnlyDictionary<string, double> Start { get; init; }
    /// <summary>Where it stands: its centre in metres from the site's origin, and its turn in degrees (0, 90, 180, 270).</summary>
    public double X { get; init; }
    public double Y { get; init; }
    public double Rot { get; init; }
    /// <summary>"built" in the scenario: a site under way, this share of it delivered and worked. Null: it stands.</summary>
    public double? Built { get; init; }
    /// <summary>"condition": how far its parts are from worn out (1 new, 0 broken), in place of the start's own spread.</summary>
    public double? Condition { get; init; }
    /// <summary>"fits": the upgrades fitted to it (data/upgrades.json ids).</summary>
    public IReadOnlyList<string> Fits { get; init; } = Array.Empty<string>();
    /// <summary>"joined": the round it was added to a scenario that saves already exist of (0: always there). The land is drawn round the starting
    /// buildings, so an older colony's land is drawn without it: the ground must not move under what stands.</summary>
    public int Joined { get; init; }
}

/// <summary>"underway" in the scenario: the colony opens part way through (Sim/Underway.cs, data/FORMAT.md). Everything here is written into the
/// state once, when the colony is made.</summary>
public sealed class UnderwayDef
{
    /// <summary>The sol it opens on.</summary>
    public double Sol { get; init; }
    public IReadOnlyList<string> Researched { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> Experiments { get; init; } = Array.Empty<string>();
    public int Samples { get; init; }
    /// <summary>Kilograms made on Mars so far, by resource (the goals that count what was made).</summary>
    public IReadOnlyDictionary<string, double> Made { get; init; } = new Dictionary<string, double>();
    /// <summary>Goals met that cannot be read off the colony as it stands; those that can are met by themselves.</summary>
    public IReadOnlyList<string> GoalsMet { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> SitesDone { get; init; } = Array.Empty<string>();
    /// <summary>Per need (food, water, rest, comfort, company, clean, fit, mood): everyone somewhere between the two.</summary>
    public IReadOnlyList<(string Need, (double From, double To) Range)> People { get; init; } = Array.Empty<(string, (double, double))>();
    public (double From, double To)? Worn { get; init; }
    public (double From, double To)? Dust { get; init; }
    /// <summary>The crew landed over the sols before: the last of them at this share of the way, and 1 for evenly, over 1 for few at first and most of them late.</summary>
    public double LandedUntil { get; init; } = 0.95;
    public double LandedCurve { get; init; } = 1;
    /// <summary>How often each way from a lock to a building outside has been walked.</summary>
    public int Walked { get; init; }
    /// <summary>The player's standing orders by now: "night" (a night shift at that building), "survey" (that vehicle goes on surveying).</summary>
    public IReadOnlyList<(string What, string Id)> Orders { get; init; } = Array.Empty<(string, string)>();
}

public sealed class SiteDef
{
    public required string Id { get; init; }
    public double X { get; init; }
    public double Y { get; init; }
    public required IReadOnlyList<PlacedBuilding> Buildings { get; init; }
    /// <summary>Ground patches of the site (an icy field), in metres from the site's origin.</summary>
    public IReadOnlyList<GroundPatch> Ground { get; init; } = Array.Empty<GroundPatch>();
}

/// <summary>A kind of ground (data/ground.json): what it is called and its numbers (ice share of the dug soil...), as written.</summary>
public sealed class GroundDef
{
    public required string Name { get; init; }
    public required IReadOnlyDictionary<string, double> Num { get; init; }
}

/// <summary>A patch of ground on the map: a rectangle (centre x, y and size w along x, d along y, metres) of one ground kind.
/// Never changes during a run; a building whose header says sits_on must stand wholly inside a patch of that kind.</summary>
public readonly record struct GroundPatch(string Id, string Kind, double X, double Y, double W, double D)
{
    /// <summary>A patch with a shape of its own (black sand): closed lines round it, the very ones the map draws, and W and D are how far they reach. What counts there is where
    /// the middle of a building stands. Null: a rectangle the whole building has to lie in.</summary>
    public IReadOnlyList<(double X, double Y)[]>? Edge { get; init; }

    /// <summary>Is this point inside one of the lines?</summary>
    public bool Inside(double x, double y)
    {
        bool inside = false;
        foreach (var line in Edge ?? Array.Empty<(double, double)[]>())
            for (int i = 0, j = line.Length - 1; i < line.Length; j = i++)
                if (line[i].Y > y != line[j].Y > y && x < (line[j].X - line[i].X) * (y - line[i].Y) / (line[j].Y - line[i].Y) + line[i].X) inside = !inside;
        return inside;
    }
}


/// <summary>
/// A kind of vehicle (data/vehicles.json): a building on wheels. A header (name, model, footprint, where the numbers came from) and the same
/// PARTS a building has; what a vehicle can do is the parts it carries, never its kind's name: a <c>drive</c> moves it, a power <c>store</c>
/// is its battery, a <c>work_seat</c> that serves <c>drive</c> is the driver's seat (none: it waits for no one), a <c>sensor</c> with
/// <c>law ground_radar</c> maps a strip either side of its tracks. A new vehicle is a new entry here and nothing else.
/// </summary>
public sealed class VehicleDef
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public string Model { get; init; } = "";
    /// <summary>Header: footprint in metres (width across, length along its heading).</summary>
    public double FootprintW { get; init; } = 2;
    public double FootprintD { get; init; } = 4;
    public required IReadOnlyList<PartDef> Parts { get; init; }

    /// <summary>The drive part: speeds, turn radius, slope limit, mass and rolling numbers (required).</summary>
    public PartDef Drive => Parts.First(p => p.Type == PartType.Drive);
    /// <summary>Its battery: the store of power, or null (it runs on nothing it carries).</summary>
    public PartDef? Battery => Parts.FirstOrDefault(p => p.Type == PartType.Store && p.Resource == "power");
    /// <summary>The driver's seat: a work seat that serves drive, or null (driverless).</summary>
    public PartDef? Seat => Parts.FirstOrDefault(p => p.Type == PartType.WorkSeat && p.Serves == "drive");
    /// <summary>How many ride in it, the driver counted.</summary>
    public int Seats => (int)(Seat?.Get("seats", 1) ?? 0);
    /// <summary>A blade that levels a building site's ground: a work seat that serves level (people: how many it is worth; draw_kw), or null.</summary>
    public PartDef? Blade => Parts.FirstOrDefault(p => p.Type == PartType.WorkSeat && p.Serves == "level");
    /// <summary>Its people sit in a closed cabin (drive part cabin): a look, and words on its card.</summary>
    public double CabinGcm2 => Drive.Get("cabin_g_cm2", 0);
    public bool HasCabin => CabinGcm2 > 0;
    /// <summary>It needs no daylight on its own hauls (drive part at_night).</summary>
    public bool DrivesAtNight => Drive.Get("at_night", 0) > 0;
    /// <summary>Its drive says needs_track: on its own hauls it goes only where wheels have worn a track (a driverless hauler).</summary>
    public bool KeepsToTracks => Drive.Get("needs_track", 0) > 0;
    /// <summary>A sensor part by its law (ground_radar...), or null.</summary>
    public PartDef? Sensor(string law) => Parts.FirstOrDefault(p => p.Type == PartType.Sensor && p.Law == law);
    /// <summary>Its cargo (a trailer or a bed): a store of "cargo", or null. It carries what a haul pickup's haul_out stores hold, up to capacity_kg.</summary>
    public PartDef? Cargo => Parts.FirstOrDefault(p => p.Type == PartType.Store && p.Resource == "cargo");
}

/// <summary>data/vehicles.json rules: the numbers every vehicle shares (driving grids, look-ahead, the route card's lines, the radar's odds),
/// by key, in SI as written.</summary>
public sealed class VehicleRules
{
    public required IReadOnlyDictionary<string, double> Num { get; init; }
    public double Need(string key) => Num.TryGetValue(key, out var v) ? v : throw new DataException($"vehicles.json rules is missing '{key}'");
}

/// <summary>A vehicle a scenario starts with: its kind, its id, the pad (a building with a vehicle_dock special) it stands on, and its site.</summary>
public sealed record ScenarioVehicle(string Kind, string Id, string Pad, string Site);

public sealed record LinkDef(string Kind, string From, string To);

public sealed record ScriptLine(string Order, string Target, double EverySols);

public sealed class ScaleDef
{
    public required string[] ExtraPerSite { get; init; }
    public required string Link { get; init; }
    public double SpacingM { get; init; }
    /// <summary>Where each extra building stands at its copy, as (x, y) metres from the site's origin, in ExtraPerSite order.</summary>
    public IReadOnlyList<(double X, double Y)> ExtraAt { get; init; } = Array.Empty<(double, double)>();
}

public sealed class ScenarioDef
{
    public required string Name { get; init; }
    public required int CrewPerSite { get; init; }
    public required IReadOnlyList<SiteDef> Sites { get; init; }
    public required IReadOnlyList<LinkDef> Links { get; init; }
    public required IReadOnlyList<ScriptLine> Script { get; init; }
    public ScaleDef? Scale { get; init; }
    /// <summary>"rooms": "old": laid out for the rooms as they were before their footprints went onto steps of 3 m (data/old_rooms.json).</summary>
    public bool OldRooms { get; init; }
    /// <summary>The machines are those from before one kit was both digger and ice drill (data/old_diggers.json): a colony from then, or a start laid out for it.</summary>
    public bool OldDiggers { get; init; }
    /// <summary>The vehicles at the start (data/vehicles.json kinds), each on its pad.</summary>
    public IReadOnlyList<ScenarioVehicle> Vehicles { get; init; } = Array.Empty<ScenarioVehicle>();
    /// <summary>How long the colony has been running when the game opens (s): every generator standing at the start is this far into its
    /// life, so a reactor past its ramp gives full power at the first tick. 0: everything just switched on.</summary>
    public double RunningS { get; init; }
    /// <summary>"reactor_first_start": true: a reactor comes up over sols the first time, a step after each look at it (data/buildings/power.json first_*).</summary>
    public bool ReactorFirstStart { get; init; }
    /// <summary>"found" in the scenario: deposit families mapped before sol 0 (the dev looks).</summary>
    public IReadOnlyList<string> Found { get; init; } = Array.Empty<string>();
    /// <summary>"ice_hunt": true: a new colony's first ice lies hidden near the base (data/world.json deposits.near_*) and the sites' own ground patches are not there. Colonies
    /// from before it keep their patch.</summary>
    public bool IceHunt { get; init; }
    /// <summary>"panel_dust": the share of its output each starting panel gives when the crew land (1: clean).</summary>
    public double PanelDust { get; init; } = 1;
    /// <summary>"goal_counts" in the scenario: how many of its building a goal of data/earth.json asks for here, by goal id, in place of its own count.</summary>
    public IReadOnlyDictionary<string, double> GoalCounts { get; init; } = new Dictionary<string, double>();
    /// <summary>"tech": "open" in the scenario: every tech map node open and researched from the start (the dev colonies).</summary>
    public bool TechOpen { get; set; }
    /// <summary>"underway" in the scenario: it opens part way through. Null: at the landing.</summary>
    public UnderwayDef? Underway { get; init; }
    /// <summary>"seed" in the scenario: the map it is laid out for (its dig sites stand on that map's deposits), whatever seed a new game draws. Null: any map.</summary>
    public ulong? Seed { get; init; }
}

/// <summary>Everything loaded from data/.</summary>
public sealed class GameData
{
    public CarryDef Carry { get; init; } = new();
    /// <summary>The rooms are those from before their footprints went onto steps of 3 m (data/old_rooms.json).</summary>
    public bool OldRooms { get; init; }
    /// <summary>The machines are those from before one kit was both digger and ice drill (data/old_diggers.json): a colony from then, or a start laid out for it.</summary>
    public bool OldDiggers { get; init; }
    public required Spine Spine { get; init; }
    public required IReadOnlyDictionary<string, ResourceDef> Resources { get; init; }
    public required IReadOnlyDictionary<string, double> Laws { get; init; }
    public required CrewDef Crew { get; init; }
    public required PeopleDef People { get; init; }
    public required IReadOnlyDictionary<string, BuildingDef> Buildings { get; init; }
    public required EarthDef Earth { get; init; }
    /// <summary>The known sites round the base (data/expeditions.json).</summary>
    public ExpeditionsDef Expeditions { get; init; } = new();
    /// <summary>HALE-9's first lessons, in order (data/lessons.json), and the sol they stop at.</summary>
    public IReadOnlyList<LessonDef> Lessons { get; init; } = Array.Empty<LessonDef>();
    public double LessonsUntilSol { get; init; }
    /// <summary>The game's clock beside the player's (data/clock.json).</summary>
    public ClockDef Clock { get; init; } = new();
    /// <summary>HALE-9's photo album: the moments and how their pictures are taken (data/album.json). View only.</summary>
    public AlbumDef Album { get; init; } = AlbumDef.None;
    /// <summary>The event table (data/events.json): scheduled from data, drawn once at the start from the events' own stream.</summary>
    public EventsDef Events { get; init; } = new();
    /// <summary>HALE-9's hint levers (data/hints.json): when a hint fires and what its button offers. Advice reads them; the sim never does.</summary>
    public HintsDef Hints { get; init; } = new();
    /// <summary>HALE-9's voice on his one card (data/hale.json): words, and when he speaks of what.</summary>
    public HaleDef Hale { get; init; } = new();
    /// <summary>His evening report (data/evening.json): when, about what, and its words.</summary>
    public EveningDef Evening { get; init; } = new();
    /// <summary>Ground kinds (data/ground.json) by id.</summary>
    public IReadOnlyDictionary<string, GroundDef> Ground { get; init; } = new Dictionary<string, GroundDef>();
    /// <summary>The map's data (data/world.json) as text: the World layer reads it (its generators keep the old game's dotted-path reader);
    /// the Data layer only carries it, so a colony made from this GameData draws its map from the same numbers.</summary>
    public string WorldJson { get; init; } = "";
    /// <summary>The loose stones' data (data/stones.json) as text: the World layer reads where they lie from it, the view what they look like.</summary>
    public string StonesJson { get; init; } = "";
    /// <summary>Vehicle kinds (data/vehicles.json) by id, and the rules they share.</summary>
    public IReadOnlyDictionary<string, VehicleDef> Vehicles { get; init; } = new Dictionary<string, VehicleDef>();
    public VehicleRules? VehicleRules { get; init; }
    /// <summary>The tech map and the science lab's rules (data/tech.json).</summary>
    public TechDef Tech { get; init; } = new();
    public StepsDef Steps { get; init; } = new();
    /// <summary>What comes back from a building taken apart, and when one is outgrown (data/salvage.json).</summary>
    public SalvageDef Salvage { get; init; } = new();

    /// <summary>The upgrades (data/upgrades.json) by id, in the file's order.</summary>
    public IReadOnlyDictionary<string, UpgradeDef> Upgrades { get; init; } = new Dictionary<string, UpgradeDef>();
    readonly System.Collections.Concurrent.ConcurrentDictionary<string, BuildingDef> _fitted = new(StringComparer.Ordinal);

    /// <summary>A building of this kind as it is with its own upgrades (fits) and the ones every one of its kind has (globals). Each mix is worked out once.</summary>
    public BuildingDef Building(string kind, IReadOnlyList<string> fits, IReadOnlyList<string> globals)
    {
        var def = Buildings.TryGetValue(kind, out var d) ? d : throw new DataException($"unknown building kind '{kind}'");
        if (fits.Count == 0 && globals.Count == 0) return def;
        var ups = Upgrades.Values.Where(u => u.Fits.Contains(kind) && (u.Global ? globals : fits).Contains(u.Id)).ToList();
        return ups.Count == 0 ? def : _fitted.GetOrAdd(kind + "+" + string.Join("+", ups.Select(u => u.Id)), _ => Upgrading.Apply(def, ups));
    }

    public double Law(string key) => Laws.TryGetValue(key, out var v) ? v : throw new DataException($"laws.json is missing '{key}'");

    /// <summary>A curve in laws.json (a value that is a list of numbers), in order.</summary>
    public double[] LawList(string key)
    {
        var list = new List<double>();
        while (Laws.TryGetValue($"{key}#{list.Count}", out var v)) list.Add(v);
        return list.Count > 0 ? list.ToArray() : throw new DataException($"laws.json is missing the list '{key}'");
    }
}

public sealed class DataException(string message) : Exception(message);

/// <summary>A goal Earth pays Mission Support for, once (data/earth.json goals). One check per goal: the first field set.</summary>
public sealed record GoalDef(string Id, string Label, double Pays, string? Built, int Count, string? Made, double Kg, double AliveAtSol, int CrewAtLeast)
{
    /// <summary>alive_through: an event's id (a dust storm of data/events.json): met when it is over and nobody has died.</summary>
    public string? AliveThrough { get; init; }
    /// <summary>fresh: how many of its building it asks for besides those that stand at the start: the card counts these ("0 of 4"). 0: all of them.</summary>
    public int Fresh { get; init; }
    /// <summary>place: the building HALE-9's hint for this goal puts in the hand (a made goal's maker); a built goal's own kind if unset.</summary>
    public string? Place { get; init; }
    /// <summary>found: a deposit family or type ("buried glacier", "ice sheet"): met when a radar or a survey has found one.</summary>
    public string? Found { get; init; }
    /// <summary>sites: this many of the known sites (data/expeditions.json) worked and brought home.</summary>
    public int Sites { get; init; }
    /// <summary>soil: the best greenhouse's soil gives this share of black soil's harvest.</summary>
    public double Soil { get; init; }
    /// <summary>quiet_sols: the colony would last this long if Earth sent nothing more.</summary>
    public double QuietSols { get; init; }
    /// <summary>born: this many children born on Mars.</summary>
    public int Born { get; init; }
    /// <summary>fitted: this many upgrades on buildings, the ones for a whole kind counted once each.</summary>
    public int Fitted { get; init; }
}

/// <summary>A known site a crewed vehicle can be sent to (data/expeditions.json): where it lies from the pad, the suited work there (s), and what comes home.</summary>
public sealed record ExpeditionDef(string Id, string Label, string Words, double BearingDeg, double DistanceM, double WorkS, double Pays, int Samples,
    IReadOnlyList<(string Resource, double Kg)> Gives, string Model)
{
    /// <summary>Earth's orbiter shows it from this sol on.</summary>
    public double FromSol { get; init; }
}

/// <summary>One of HALE-9's first lessons: what it says, and what ends it (any of the atoms; none: Next only).</summary>
public sealed record LessonDef(string Id, string Title, string Text, IReadOnlyList<string> Done)
{
    /// <summary>The moment it waits for ("suitport"), told once.</summary>
    public string When { get; init; } = "";
    /// <summary>One of the first lessons: only in the first sols (lessons.json until_sol), and Skip all ends them.</summary>
    public bool First { get; init; }
    /// <summary>A button on its card: the word on it and the console key it presses ("tech"). Null: none.</summary>
    public string? Verb { get; init; }
    public string? Press { get; init; }
}

/// <summary>The known sites and their rules. Empty: none.</summary>
public sealed class ExpeditionsDef
{
    public IReadOnlyList<ExpeditionDef> Sites { get; init; } = Array.Empty<ExpeditionDef>();
    /// <summary>A vehicle standing this near a site has its driver at work there (m).</summary>
    public double ReachM { get; init; } = 20;
    /// <summary>It stops this far short of the site's middle (m).</summary>
    public double StandOffM { get; init; } = 9;
    /// <summary>A "drive there" this near a site means the site (m).</summary>
    public double SnapM { get; init; } = 30;
}

/// <summary>A line Mission Support buys: a crew seat, or kg of a resource (a kit is its building's kit_kg of kit_&lt;kind&gt;).</summary>
public sealed record CatalogueItem(string Label, double Price, bool Seat, string? Resource, double Kg);

/// <summary>A dust storm from the event table: its start is drawn uniform in [StartMinS, StartMaxS]; then it ramps, holds and decays.
/// Insolation is the share of clear-sky sunlight that reaches the ground (the one scalar the sim multiplies into sunlight);
/// PeakWind is the wind at the peak against the same hour in clear air. SI: seconds.</summary>
public sealed record StormDef(string Id, string Label, double StartMinS, double StartMaxS, double WarnS, double RampS, double HoldS, double DecayS,
    double PeakInsolation, double OutsideHoldBelow, double PanelDustGain, double PeakWind, double OutsideWorkShare);

/// <summary>HALE-9's voice (data/hale.json). Words by key, with {} filled in; and the levers of when something is worth his card.</summary>
public sealed class HaleDef
{
    static readonly IReadOnlyDictionary<string, string> None = new Dictionary<string, string>();
    /// <summary>The building sites hold this many sols of work (WorkHPerSol a head): he asks for nothing new.</summary>
    public double BusySols { get; init; } = 1.5;
    public double WorkHPerSol { get; init; } = 6;
    /// <summary>Beds for a crew ship come up this long before they would have to be started, and this much sooner when the nights cannot carry them.</summary>
    public double BedsMarginSols { get; init; } = 8;
    public double BedsPowerSols { get; init; } = 25;
    /// <summary>A kit still on its way to the depot is worth a row from this near on.</summary>
    public double RowAheadSols { get; init; } = 15;
    /// <summary>Warmth (0 to 1) worth a word, and warmth that is red whatever else is true.</summary>
    public double UnwellLevel { get; init; } = 0.75;
    public double ChillRedLevel { get; init; } = 0.35;
    /// <summary>How long a death stands in what needs you.</summary>
    public double DeadSaySols { get; init; } = 1;
    /// <summary>How far down Earth's list of open goals the current one may stand.</summary>
    public int GoalsAhead { get; init; } = 14;
    /// <summary>A goal's building is spoken of once what is made here for it can be ready within so many sols.</summary>
    public double GoalReachSols { get; init; }
    public double RestingPaceShare { get; init; }
    /// <summary>How long a goal just paid has the card.</summary>
    public double NewsSols { get; init; } = 0.06;
    public IReadOnlyDictionary<string, string> Card { get; init; } = None;
    public IReadOnlyList<string> Calm { get; init; } = new[] { "All quiet." };
    /// <summary>By what a trouble is about: the card's title, what stands at the end of its clock, and his aside.</summary>
    public IReadOnlyDictionary<string, string> Heads { get; init; } = None;
    public IReadOnlyDictionary<string, string> Ends { get; init; } = None;
    public IReadOnlyDictionary<string, string> Remarks { get; init; } = None;
    public IReadOnlyDictionary<string, string> People { get; init; } = None;
    /// <summary>By the id of a goal of data/earth.json.</summary>
    public IReadOnlyDictionary<string, string> Goals { get; init; } = None;
}

/// <summary>One thing HALE-9 suggests in a new colony (data/steps.json): a building to place (Count of them; CountGoal: as many as that goal of Earth's asks for),
/// or something to do: "check" (its Stops), "clean", "survey", "robot", "make" (the first of Make) or "test" (the experiment Exp).</summary>
public sealed record StepDef(string Id, string Label, string Why, string? Place, int Count, string? CountGoal, string? Do, string? Exp, string? Verb)
{
    /// <summary>The step that has to be done first: till then this one waits, and the next ones speak.</summary>
    public string? After { get; init; }
    /// <summary>With the lab first: only once this step's building is laid out, so it stands before it in the queue (skeleton).</summary>
    public string? LabAfter { get; init; }
    /// <summary>Not offered while an ice core is on its way through the lab: the drill comes first.</summary>
    public bool AfterCore { get; init; }
    /// <summary>Do "make": the item the workshop makes the first of.</summary>
    public string? Make { get; init; }
    /// <summary>Skeleton: do "research": the node; and which of the three ways to begin this step belongs to (industry, people, lab).</summary>
    public string? Node { get; init; }
    public string? Path { get; init; }
    /// <summary>Not offered before this sol.</summary>
    public double FromSol { get; init; }
    /// <summary>Beds with a date, or null.</summary>
    public StepDue? Due { get; init; }
    /// <summary>A check-up's stops: the kind of building somebody looks over, and what they read there.</summary>
    public IReadOnlyList<(string Kind, string What, string Said)> Stops { get; init; } = Array.Empty<(string, string, string)>();
}

/// <summary>A step for the people of the next crew ship: so many sols before it lands it goes before the other steps (Push), and so many before, still not up, it is a warning (Late).</summary>
public sealed record StepDue(double PushSols, double LateSols, string Push, string LateTitle, string Late, string LateGoing);

/// <summary>What to build next, in order (data/steps.json). Never a lock.</summary>
public sealed class StepsDef
{
    public IReadOnlyList<StepDef> Steps { get; init; } = Array.Empty<StepDef>();
    /// <summary>Past this sol the list is over.</summary>
    public double UntilSol { get; init; }
    /// <summary>With this many later steps done, a step was passed over: it goes to the end.</summary>
    public int PassedAfter { get; init; } = 2;
    /// <summary>Skeleton 18: he asks for no new building while so many of the list are going up, nor for more than so many of one kind at once.</summary>
    public int OpenSites { get; init; } = 2;
    public int RowOf { get; init; } = 4;
    /// <summary>The kinds of building the check-ups stop at.</summary>
    public IReadOnlyDictionary<string, string> CheckKinds { get; init; } = new Dictionary<string, string>();
    /// <summary>The core sample: how many people go, and between which hours they set out.</summary>
    public int CorePeople { get; init; } = 2;
    public (double From, double To) CoreHours { get; init; } = (7, 14);
    /// <summary>Farther from the base than this nobody walks out for a core (m).</summary>
    public double CoreWalkM { get; init; } = 300;
    public IReadOnlyDictionary<string, string> Words { get; init; } = new Dictionary<string, string>();
}

/// <summary>HALE-9's hint levers (data/hints.json).</summary>
public sealed class HintsDef
{
    public double StormBatteryFrac { get; init; } = 0.5;
    /// <summary>The heat pipe's row (DeckPipe.cs): from how many watts of electric heat on it is said, and under which battery share with a cold reactor it is a warning.</summary>
    public double PipeHeatersW { get; init; } = 300;
    public double PipeBatteryFrac { get; init; } = 0.4;
    public double SparesShortSols { get; init; } = 30;
    public double BunksLeadSols { get; init; } = 40;
    public double SpendFromMs { get; init; } = 5;
    /// <summary>Money to spend is said once, for this long (h), and again only at so many times as much. A cleared row is new again after so long away (h).</summary>
    public double SpareSayH { get; init; } = 3;
    public double SpareAgainTimes { get; init; } = 2;
    public double ClearedForgetH { get; init; } = 12;
    /// <summary>By what is on the crew's minds (a MoodTerm, lower case): the kinds that ease it. People per spot, and the money left alone.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Comfort { get; init; } = new Dictionary<string, IReadOnlyList<string>>();
    public double ComfortPerSpot { get; init; } = 10;
    public double ComfortKeepMs { get; init; } = 7;
    public double SaveAheadSols { get; init; } = 60;
    /// <summary>What Mission Support is for, first things first (Advice/DeckNeeds.cs), and where a purpose stands in it.</summary>
    public IReadOnlyList<string> SaveOrder { get; init; } = Purposes;
    public int SaveRank(string purpose) { for (int i = 0; i < SaveOrder.Count; i++) if (SaveOrder[i] == purpose) return i; return SaveOrder.Count; }
    /// <summary>Upgrades (data/upgrades.json): when HALE-9 starts on them, what counts as a machine that wears out often, as short of hands and as a queue at a lock.</summary>
    public double UpgradeFromSol { get; init; } = 100;
    public double OftenWornSols { get; init; } = 40;
    /// <summary>A site that waits this long (sols, its maker running flat out) on what a plant here makes is held up by that plant.</summary>
    public double SlowSols { get; init; } = 15;
    public double HandsShare { get; init; } = 0.75;
    public double QueueWaitMin { get; init; } = 4;
    /// <summary>The troubles an upgrade can say it helps with, or makes worse.</summary>
    public static readonly string[] Troubles = { "power", "steel", "slow", "water", "food", "bunks", "wear", "spares", "hands", "dust", "queue" };
    /// <summary>The purposes HALE-9 knows.</summary>
    public static readonly string[] Purposes = { "air", "water", "power", "food", "gas", "bunks", "shelter", "leads", "steel", "link", "comfort", "glacier", "upgrade", "spare" };
    /// <summary>Dishes HALE-9 offers when the line to Earth is too thin, the sols a result may take to get home, and the share of its calls home a crew should get.</summary>
    public IReadOnlyList<string> LinkKinds { get; init; } = Array.Empty<string>();
    public double LinkWaitSols { get; init; } = 4;
    public double LinkCallsShare { get; init; } = 0.7;
    /// <summary>Under this many sols without Earth HALE-9 says so.</summary>
    public double QuietLowSols { get; init; } = 8;
    /// <summary>How often one person washes, a sol, with a wash station here.</summary>
    public double WashesPerSol { get; init; } = 1;
    public IReadOnlyList<string> DepotPickStorm { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> DepotPick { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> StormPlace { get; init; } = Array.Empty<string>();
    /// <summary>The homes HALE-9 offers for bunks, in order: the first with its kit (and materials) here, then the first the depot sells.</summary>
    public IReadOnlyList<string> HomeKinds { get; init; } = Array.Empty<string>();
    /// <summary>The power sources HALE-9 offers first when the nights run short; any other power source with its kit here (or at the depot) comes after them.</summary>
    public IReadOnlyList<string> PowerKinds { get; init; } = Array.Empty<string>();
    /// <summary>The nights ahead that count as near, and the share of nights with the homes cut that makes power the cause (of a death ahead, or
    /// of not building a home now).</summary>
    public double NearNightsSols { get; init; } = 10;
    public double PowerShortShare { get; init; } = 0.5;
    /// <summary>A death ahead nobody lands into (no crowded ship): a warning inside this many sols, a notice past it, never silent; critical inside its own lead.</summary>
    public double DoomWarningWithinSols { get; init; } = 60;
    public double DoomCriticalWithinSols { get; init; } = 10;
    /// <summary>By resource: the kinds offered when a machine's by-product fills its stores past FullStoreShare, in order.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> FullStore { get; init; } = new Dictionary<string, IReadOnlyList<string>>();
    public double FullStoreShare { get; init; } = 0.6;
    /// <summary>From this share on the store counts as full (a warning).</summary>
    public double FullStoreFullShare { get; init; } = 0.97;
    /// <summary>The top strip cells the full store row never sits above in what needs you.</summary>
    public IReadOnlyList<string> FullStoreUnder { get; init; } = Array.Empty<string>();
    /// <summary>The full store row's words, by key; {store}, {maker}, {pct}, {kind} and {what} are filled in.</summary>
    public IReadOnlyDictionary<string, string> FullStoreWords { get; init; } = new Dictionary<string, string>();
    /// <summary>Bands whose plants may wait for a material or a worker without a row in what needs you.</summary>
    public IReadOnlyList<string> QuietBands { get; init; } = Array.Empty<string>();
    /// <summary>Resources the next deck waits on: the card of a plant that makes one says in how many sols the deck has all of it.</summary>
    public IReadOnlyList<string> DeckWaitsOn { get; init; } = Array.Empty<string>();
    /// <summary>One trouble, one row (Advice/DeckFold.cs): its words by trouble and key; the words that count what follows from it, one and many;
    /// and the words of a death too far off to be counted as one.</summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> CauseWords { get; init; } = new Dictionary<string, IReadOnlyDictionary<string, string>>();
    public IReadOnlyDictionary<string, (string One, string Many)> Follows { get; init; } = new Dictionary<string, (string, string)>();
    public IReadOnlyDictionary<string, string> DoomFar { get; init; } = new Dictionary<string, string>();
    /// <summary>The way to spares made here, in order: a kind and what it does for them. Shown when they run out within SparesPlanSols.</summary>
    public IReadOnlyList<(string Kind, string Does, IReadOnlyList<string> Or)> SparesRoute { get; init; } = Array.Empty<(string, string, IReadOnlyList<string>)>();
    public double SparesPlanSols { get; init; }
    /// <summary>From this many buildings with the same trouble on, one tag over the base speaks for all of them.</summary>
    public int TagCrowd { get; init; } = 3;
    /// <summary>Waiting sites of one kind this near to each other (m, side to side) are one field, with one tag.</summary>
    public double FieldGapM { get; init; } = 12;
    /// <summary>The dial over a room that is opening: the cold its heat slice starts to count from, and from how many hours to go a slice stands still.</summary>
    public double DialFromK { get; init; }
    public double DialStillH { get; init; }
    public IReadOnlyDictionary<string, string> TagWords { get; init; } = new Dictionary<string, string>();
    /// <summary>Forecast harms further ahead than this are notices, inside it warnings; inside the critical lead, critical (sols).</summary>
    public double AlarmWarningWithinSols { get; init; } = 20;
    public double AlarmCriticalWithinSols { get; init; } = 5;
    /// <summary>Kinds HALE-9 leads the player towards through the tech map, in order: while one is locked, a hint steps down its chain
    /// (place the parent's kit, research the node, fetch samples). LeadBuilds: those it also puts in the hand (or buys) once open.</summary>
    public IReadOnlyList<string> UnlockLeads { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> LeadBuilds { get; init; } = Array.Empty<string>();
    /// <summary>What a lead is good for, by kind; by trouble (Troubles) the tech map nodes whose research answers it, and the reason in words; and the sol from which
    /// HALE-9 brings up a science lab where there is none.</summary>
    public IReadOnlyDictionary<string, string> LeadWhy { get; init; } = new Dictionary<string, string>();
    public IReadOnlyDictionary<string, IReadOnlyList<string>> ResearchFor { get; init; } = new Dictionary<string, IReadOnlyList<string>>();
    public IReadOnlyDictionary<string, string> ResearchWhy { get; init; } = new Dictionary<string, string>();
    public double LabFromSol { get; init; }
    /// <summary>A lead built from Mars materials is offered once this share of them lies ready.</summary>
    public double LeadReadyShare { get; init; }
    public double LeadReachSols { get; init; }
    public double HomeSavingSols { get; init; }
    /// <summary>A home nobody needs is offered to be closed up only while no crew ship that needs its bunks lands within the first many sols; the second
    /// many before such a ship, HALE-9 asks to open it again.</summary>
    public double CloseHomeSols { get; init; }
    /// <summary>Not a word about closing up a home for so many sols after one of its kind was built.</summary>
    public double CloseHomeNewSols { get; init; }
    public double OpenHomeSols { get; init; }
    /// <summary>What is short of a Mars material counts as ready now while the rest is made within so many sols.</summary>
    public double ReadyWithinSols { get; init; }
    /// <summary>The Power card (DeckNight.cs): lines a side shows before the small ones are added up, the least shortage worth a word (W), its words.</summary>
    public int PowerCardRows { get; init; } = 7;
    public double PowerCardLeastW { get; init; } = 50;
    /// <summary>Less than this share left at dawn: the battery lasts the night only just.</summary>
    public double PowerCardJustFrac { get; init; }
    public IReadOnlyDictionary<string, string> PowerCardWords { get; init; } = new Dictionary<string, string>();
    public double AirSpareShare { get; init; }
    /// <summary>How far ahead (sols) a crew ship's heads are counted against the air machines.</summary>
    public double AirLeadSols { get; init; }
    /// <summary>One more metal maker is offered when the sites want more of these materials than the ones standing make in this many sols.</summary>
    public double MetalMoreSols { get; init; }
    public IReadOnlyList<string> MetalKinds { get; init; } = Array.Empty<string>();
    /// <summary>What a shop's benches make of steel (beams, panels), and what it offers when a bench, not the steel, sets the pace.</summary>
    public IReadOnlyList<string> BenchGoods { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> PartsKinds { get; init; } = Array.Empty<string>();
    /// <summary>The most of the reactors' power a plant HALE-9 leads to may take.</summary>
    public double LeadPowerShare { get; init; } = 1;
    /// <summary>A plant under this draw never waits for that.</summary>
    public double LeadPowerFreeKw { get; init; }
    public IReadOnlyList<string> LeadPowerAny { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> MetalWants { get; init; } = Array.Empty<string>();
    /// <summary>By what the machines must keep pace with the crew on (o2, co2, water_dirty): the kinds offered when they do not.</summary>
    /// <summary>The makers of buffer gas offered when a room needs more than the tanks can spare, and the wait for one that is worth a word.</summary>
    public IReadOnlyList<string> GasKinds { get; init; } = Array.Empty<string>();
    public double GasWaitSols { get; init; } = 6;
    public IReadOnlyDictionary<string, IReadOnlyList<string>> AirKinds { get; init; } = new Dictionary<string, IReadOnlyList<string>>();
    /// <summary>By crew store (food, water_clean): the buildings that make it, offered when it runs out ahead, in order.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> StockKinds { get; init; } = new Dictionary<string, IReadOnlyList<string>>();
    /// <summary>A food or water store that runs out within this many sols at the forecast's own rate is said, even past the forecast's end.</summary>
    public double StockLeadSols { get; init; }
    /// <summary>A feed into the cabin that finds its bottle empty is no harm while the cabin holds this share of the gas's target (spine fill_to_kpa).</summary>
    public double CabinTopShare { get; init; }
    /// <summary>The survey hint: a radar vehicle at home with at least this much daylight left (h) is offered a loop round the nearest
    /// orbital hint not yet settled, within this share of its reach; a hint is settled when its deposit is found, this share of its circle
    /// is surveyed on foot, or this share is under a radar strip.</summary>
    public double SurveyMinDaylightH { get; init; } = 3;
    public double SurveyReachShare { get; init; } = 0.8;
    public double SurveyDoneShare { get; init; } = 0.6;
    public double SurveyRadarDoneShare { get; init; } = 0.05;
    /// <summary>The known sites (expeditions.json) are offered from this sol, to a rover that gets this much work done there in the day.</summary>
    public double SiteFromSol { get; init; } = 6;
    public double SiteMinWorkH { get; init; } = 1;
    /// <summary>Clean water worth a drive: with the tanks under this share, a found glacier is named.</summary>
    public double GlacierWaterFrac { get; init; } = 0.5;
    public double GlacierMinCrew { get; init; } = 8;
}

/// <summary>The event table (data/events.json).</summary>
public sealed class EventsDef
{
    public ulong Seed { get; init; }
    public IReadOnlyList<StormDef> Storms { get; init; } = Array.Empty<StormDef>();
    /// <summary>The storms after the table's last one, drawn one at a time; null: none come.</summary>
    public StormRepeatDef? StormRepeat { get; init; }
    /// <summary>Solar flares; null: none come.</summary>
    public FlareDef? Flares { get; init; }
    /// <summary>Hull punctures; null: none come.</summary>
    public StrikeDef? Strikes { get; init; }
    /// <summary>Is id a storm that comes: one of the table's, or a repeat ("storm_2" is the colony's second)?</summary>
    public bool HasEvent(string id) => HasStorm(id) || Flares != null && id == "flare_1" || Strikes != null && id == "puncture_1";
    public bool HasStorm(string id) => Storms.Any(x => x.Id == id)
        || StormRepeat != null && id.StartsWith("storm_", StringComparison.Ordinal) && int.TryParse(id.AsSpan(6), out int n) && n > Storms.Count;
}

/// <summary>Solar flares (events.json solar_flares), drawn one at a time. The first comes in [FirstMinS, FirstMaxS] at FirstPower; each later one
/// an exponential gap (GapMeanS, at least GapMinS) after the last all clear, at 1, or by LargeChance at LargePower. The open ground's cosmic ray
/// rate times RateGain is an ordinary one's height. SI: seconds, mSv, m3.</summary>
public sealed record FlareDef(double FirstMinS, double FirstMaxS, double FirstPower, double GapMeanS, double GapMinS, double WarnS, double RampS, double HoldS, double DecayS,
    double RateGain, double LargePower, double LargeChance)
{
    /// <summary>From this power on it is a big one: the alarm, and people run for the best covered room.</summary>
    public double BigPower { get; init; }
    /// <summary>A room is a colonist's shelter only if it lets in under this share of what their home does.</summary>
    public double WorthShare { get; init; }
    /// <summary>Room a person takes in a shelter (m3).</summary>
    public double RoomM3 { get; init; }
    /// <summary>One flare's dose from which a colonist is sick, and how long they stay in bed.</summary>
    public double SickMsv { get; init; }
    public double SickS { get; init; }
    /// <summary>A crewed room works on through a flare if it lets in this share of it at most; above it the crew leave their work and take cover.</summary>
    public double WorkShare { get; init; }
    /// <summary>HALE-9 suggests a shelter while the crew's cover lets in more than this share; the kinds it offers, in order.</summary>
    public double GoodShare { get; init; }
    public IReadOnlyList<string> ShelterKinds { get; init; } = Array.Empty<string>();
}

/// <summary>Hull punctures (events.json hull_strikes): from FirstS on, a mean gap of GapS for RefM2 of hull that can be hit, shorter in proportion
/// to more of it, never under GapMinS; each gap is even within GapSpread of the mean. Holes MinMm to MaxMmAtRef wide, up to MaxMm as the hull
/// grows. SI: seconds, m2, kg, Pa; holes in mm.</summary>
public sealed record StrikeDef(double FirstS, double GapS, double RefM2, double GapMinS, double GapSpread, double MinMm, double MaxMmAtRef, double MaxMm)
{
    /// <summary>The hatch sensor's time from the strike to the hatches closing, once nobody is inside.</summary>
    public double TripS { get; init; }
    public string KitResource { get; init; } = "";
    public double KitKg { get; init; }
    public double WorkS { get; init; }
    public double CureS { get; init; }
    /// <summary>How long an empty room takes to fill at the valve's full flow, the O2 the refill never takes the rooms people are in under, and
    /// the share of their pressure at which the hatches open.</summary>
    public double RefillS { get; init; }
    public double RefillFloorPa { get; init; }
    public double OpenShare { get; init; }
    /// <summary>HALE-9 asks for more kits under this many.</summary>
    public int WantKits { get; init; }
}

/// <summary>Storms that keep coming: each like the table's storm Like, but its gap after the last one cleared, its depth and its time at the
/// peak drawn from these ranges (uniform; the depth on a log scale, as optical depth is). SI: seconds.</summary>
public sealed record StormRepeatDef(StormDef Like, double GapMinS, double GapMaxS, double PeakMin, double PeakMax, double HoldMinS, double HoldMaxS);

/// <summary>A line of the orbital supply depot (data/earth.json depot): a catalogue item, how many the depot holds at the start, its price in MS.
/// PerShip: how many more each ship of a window leaves there, by the ship's place in the window (empty: never restocked).</summary>
public sealed record DepotLine(string Item, int Count, double Price)
{
    public IReadOnlyList<int> PerShip { get; init; } = Array.Empty<int>();
}

/// <summary>One ship of a window's split fleet: who and what it can carry.</summary>
public sealed record ShipDef(string Label, int Seats, double CargoKg);

/// <summary>A founding wave: what the window before sol 0 sent on each ship.</summary>
public sealed record FoundingWave(int Seats, IReadOnlyList<(string Item, int Count)> Cargo);

/// <summary>The line to Earth (data/earth.json link): the middle of the first blackout (the Sun between the planets), how long one lasts, when
/// HALE-9 speaks of it and when it warns, a person's calls home (GB a sol), how fast people get used to more or fewer, how long no dish may
/// hear Earth before the line counts as down, the two orbits (AU) and light's time over one AU. Seconds, but for the calls.</summary>
public sealed record EarthLinkDef(double FirstSunS, double SunS, double SunWarnS, double SunLoudS, double CallGbSol, double CallsSettleS, double DownAfterS,
    double EarthAu, double MarsAu, double LightSPerAu);

/// <summary>Earth: Mission Support, its goals, the launch windows and the fleet (data/earth.json). SI: seconds.</summary>
public sealed class EarthDef
{
    public required string MsResource { get; init; }
    public double MsStart { get; init; }
    public required IReadOnlyList<GoalDef> Goals { get; init; }
    /// <summary>What each new colonist brings down with them: catalogue item and count.</summary>
    public IReadOnlyList<(string Item, int Count)> SeatBrings { get; init; } = Array.Empty<(string, int)>();
    /// <summary>How the "if Earth went quiet" number is measured: averaged over about so many sols, and past how many it counts as for good.</summary>
    public double QuietSettleSols { get; init; } = 10;
    public double QuietMostSols { get; init; } = 2000;
    /// <summary>Per wave of a window: sols after the window's start its ship lands.</summary>
    public required double[] LandsSol { get; init; }
    public double PeriodS { get; init; }
    /// <summary>Null: no line to Earth in the data, every order gets through.</summary>
    public EarthLinkDef? Link { get; init; }
    public double CrewTransitS { get; init; }
    public double OrbitSuppliesS { get; init; }
    public double SeatCheckSols { get; init; }
    public double LandingCheckSols { get; init; }
    public double LandingRecheckS { get; init; }
    public double CheckCrewSols { get; init; }
    public double CheckAheadS { get; init; }
    public bool NoLaunchWhileParked { get; init; }
    public double ZoneX { get; init; }
    public double ZoneY { get; init; }
    /// <summary>From a lander's centre south to the foot of its stair, where its crew step down.</summary>
    public double RampFootM { get; init; }
    public double SpacingM { get; init; }
    public required IReadOnlyList<ShipDef> Ships { get; init; }
    public required IReadOnlyList<FoundingWave> Founding { get; init; }
    public required IReadOnlyDictionary<string, CatalogueItem> Catalogue { get; init; }
    /// <summary>The catalogue in data order, for the manifest.</summary>
    public required IReadOnlyList<string> CatalogueOrder { get; init; }
    /// <summary>The orbital supply depot: what it holds at the start (in data order), and how long a drop capsule takes from the buy to the pad (s).</summary>
    public IReadOnlyList<DepotLine> Depot { get; init; } = Array.Empty<DepotLine>();
    public double DepotDropS { get; init; }
    /// <summary>How long after the buy a drop can be taken back (s).</summary>
    public double TakeBackS { get; init; }
    /// <summary>For the view: how long before touchdown a drop capsule shows in the sky (s).</summary>
    public double DepotDescentS { get; init; }
    /// <summary>For the view: how long the empty capsule stands by the pad (sols), and the words on its card.</summary>
    public double DropStaySols { get; init; } = 1;
    public IReadOnlyDictionary<string, string> Capsule { get; init; } = new Dictionary<string, string>();
    /// <summary>For the view: how long before touchdown a ship shows in the sky (s).</summary>
    public double ShipDescentS { get; init; }
}

/// <summary>The kinds of colony work a colonist can be set to do first, normally, last or never (Plan's PriorityOrder). A plant's
/// operate seat is "operate" unless its work_seat says "work": "dig" (the regolith digger).</summary>
public static class WorkKind
{
    public static readonly string[] Names = { "build", "haul", "operate", "repair", "dig", "drive" };
    public const int Build = 0, Haul = 1, Operate = 2, Repair = 3, Dig = 4, Drive = 5;
    /// <summary>Levels: 0 never, 1 first, 2 normal (the default), 3 last.</summary>
    public const int Never = 0, First = 1, Normal = 2, Last = 3;
}

/// <summary>A tech map node's research (data/tech.json nodes.&lt;id&gt;.research): bench time at the science lab (s) and the rover samples it
/// uses up when it starts. ForKits: Earth sends this node's kits only once it is done (the reactors); without it only Mars-made kinds wait.</summary>
public sealed record TechResearchDef(double LabS, int Samples, bool ForKits = false)
{
    /// <summary>What the lab works on, in words ("Taller wind turbines"; the node's label when the data names none), and what the work is ("" for none).</summary>
    public string Name { get; init; } = "";
    public string Does { get; init; } = "";
}

/// <summary>One node of the tech map (data/tech.json): a capability, its parents, the kinds that light it (Kinds from the building headers'
/// unlock, LitBy from the node), its research, and where it sits on the map (Row 1 at the bottom, Slot 0 to 8 across).</summary>
public sealed class TechNodeDef
{
    public required string Id { get; init; }
    public required string Label { get; init; }
    public required IReadOnlyList<string> Parents { get; init; }
    public required IReadOnlyList<string> LitBy { get; init; }
    public required string Words { get; init; }
    public TechResearchDef? Research { get; init; }
    /// <summary>The building kinds whose header unlock names this node, in data order.</summary>
    public IReadOnlyList<string> Kinds { get; set; } = Array.Empty<string>();
    /// <summary>Nothing builds it and nothing lights it: a node the game does not have yet (old rule: drawn dark, "not in the game yet").</summary>
    public bool Future => Kinds.Count == 0 && LitBy.Count == 0 && Research == null;
}

/// <summary>A lab experiment (data/tech.json experiments): bench time (s), clean water it draws over its run and the part of it lost (kg),
/// points paid once its result is home, the kinds or nodes that must stand. Hidden while RequiresKind names a kind not in the data.</summary>
public sealed record ExperimentDef(string Id, string Label, double LabS, double WaterKg, double LostKg, double Points, IReadOnlyList<string> Requires, bool Hidden)
{
    /// <summary>The size of its result: it pays once that is home (comms). Samples: rover samples it uses up. Repeat: it can be done again.</summary>
    public double ResultGb { get; init; }
    public int Samples { get; init; }
    public bool Repeat { get; init; }
    /// <summary>After its hours at the bench (if any) it runs by itself this long, no hands (sols); 0: it is done when the bench is.</summary>
    public double Sols { get; init; }
    /// <summary>What somebody brings in from outside before the bench can start (kg); 0: nothing.</summary>
    public double FetchKg { get; init; }
    /// <summary>The check of the first ice core: it starts by itself when the core is in, and clears the ice for a drill (Sim IceCore.cs).</summary>
    public bool Core { get; init; }
}

/// <summary>One way an experiment can turn out (data/tech.json luck): how likely (the shares of a job add up to 1), what the lab says then, and what it does. Ice: a drill gets
/// IceX times the ice, less a share lost between two bounds. Dust, wind: times the dust on the panels, times a turbine's power. More: it has to be done again, so many bench
/// seconds and so much water, said in Again. Thirst: another experiment asks for so many times the water.</summary>
public sealed record LuckDef(string Id, double Share, string Found, string Note)
{
    public string Again { get; init; } = "";
    /// <summary>What can be done about it, in a sentence; "": nothing has to be.</summary>
    public string Way { get; init; } = "";
    public double IceX { get; init; } = 1;
    public double LostFrom { get; init; }
    public double LostTo { get; init; }
    public double DustX { get; init; } = 1;
    public double WindX { get; init; } = 1;
    public double MoreS { get; init; }
    public double MoreWaterKg { get; init; }
    public string ThirstOf { get; init; } = "";
    public double ThirstX { get; init; } = 1;
}

/// <summary>A box of the tech tree the player sees (data/tech.json tree): one thing the lab can find out. Job: "node:ID" or "exp:ID". After: the jobs that have to be
/// done first (until then the lab cannot take it). Lane: its subject (LaneDef). Col, Row: where it sits, from the left over the whole page and from the bottom. Picture: a file under game/art; Sketch: the sign that stands there while there is no such file. Line: a plain sentence or two; Found: what is known once it is done; Note: the lab notebook's line about it.</summary>
public sealed record TechStepDef(string Job, string Label, double Col, double Row, IReadOnlyList<string> After, string Line, string Found, string Note)
{
    public string Lane { get; init; } = "";
    public string Picture { get; init; } = "";
    public string Sketch { get; init; } = "";
}

/// <summary>A lane of the research page (data/tech.json lanes): a subject with its sign, its colour and the darker one (hex), and its columns, both ends counted.</summary>
public sealed record LaneDef(string Id, string Label, string Sign, string Colour, string Dark, int From, int To);

/// <summary>One tier of a group of the build menu (data/tech.json tiers): its kinds, and what opens it. The first tier of a group has no rule and is always open.
/// From: one of these has to stand (Ran: and have run); Made: of each entry ("parts|spares": either) something has been made here; BySol: open from then on whatever stands.</summary>
public sealed record TierDef(string Group, int Tier, IReadOnlyList<string> Kinds, IReadOnlyList<string> From, IReadOnlyList<string> Made, bool Ran, double BySol)
{
    /// <summary>How the colony remembers that it opened.</summary>
    public string Key => "tier:" + Group + ":" + Tier;
}

/// <summary>What one kind asks for besides its tier: one of these stands, and something of each of these was made here.</summary>
public sealed record KindNeedsDef(IReadOnlyList<string> From, IReadOnlyList<string> Made)
{
    /// <summary>Skeleton: the node the lab has to have researched, kit or no kit. Null: none.</summary>
    public string? Research { get; init; }
}

/// <summary>The tech map and the lab's rules (data/tech.json). Empty (no nodes): nothing is gated.</summary>
public sealed class TechDef
{
    /// <summary>The nodes, every parent before its children.</summary>
    public IReadOnlyList<TechNodeDef> Nodes { get; init; } = Array.Empty<TechNodeDef>();
    public IReadOnlyDictionary<string, int> Index { get; init; } = new Dictionary<string, int>();
    /// <summary>Each building kind's node index, -1 for a kind on no node (unlock "none").</summary>
    public IReadOnlyDictionary<string, int> KindNode { get; init; } = new Dictionary<string, int>();
    /// <summary>Build materials made on Mars: a kind that takes any needs its node researched.</summary>
    public IReadOnlySet<string> MarsMade { get; init; } = new HashSet<string>();
    public IReadOnlyList<ExperimentDef> Experiments { get; init; } = Array.Empty<ExperimentDef>();
    public int SamplesStart { get; init; }
    public int SamplesPerRadarFind { get; init; }
    public int SamplesPerSurveyFind { get; init; }
    public int SamplesPerSurveyStop { get; init; }
    public int SamplesPerDigTrip { get; init; }
    public double FloorSols { get; init; }
    public double PointsToMs { get; init; }
    /// <summary>How many experiments may run by themselves at a time.</summary>
    public int SelfMost { get; init; } = 2;
    /// <summary>Per job the ways it can turn out; the job of the ice core's test, which is drawn for every spot of ice.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<LuckDef>> Luck { get; init; } = new Dictionary<string, IReadOnlyList<LuckDef>>();
    public string CoreJob => Experiments.FirstOrDefault(e => e.Core) is { } e ? "exp:" + e.Id : "";
    /// <summary>The tree the player sees, every box after the ones it follows; and each box by its job.</summary>
    public IReadOnlyList<TechStepDef> Tree { get; init; } = Array.Empty<TechStepDef>();
    public IReadOnlyList<LaneDef> Lanes { get; init; } = Array.Empty<LaneDef>();
    public IReadOnlyDictionary<string, TechStepDef> StepOf { get; init; } = new Dictionary<string, TechStepDef>();
    /// <summary>An experiment that starts outside: how far from the lab they scoop, how far from every wall, and between which hours they set out.</summary>
    public double FetchWalkM { get; init; }
    public double FetchClearM { get; init; }
    public (double From, double To) FetchHours { get; init; }

    public bool On => Nodes.Count > 0;

    /// <summary>The tiers, group by group, the lowest first; each kind's own (null: on no tier, its node's parents hold it back); and what single kinds ask for on top.</summary>
    public IReadOnlyList<TierDef> Tiers { get; init; } = Array.Empty<TierDef>();
    public IReadOnlyDictionary<string, TierDef> KindTier { get; init; } = new Dictionary<string, TierDef>();
    public IReadOnlyDictionary<string, KindNeedsDef> KindNeeds { get; init; } = new Dictionary<string, KindNeedsDef>();
    public TierDef? TierOf(string kind) => KindTier.GetValueOrDefault(kind);

    public int NodeOf(string kind) => KindNode.TryGetValue(kind, out var n) ? n : -1;

    /// <summary>The kind is built from Mars-made material (so its node must be researched first).</summary>
    public bool MadeOnMars(BuildingDef def) => def.Cost.Local.Keys.Any(MarsMade.Contains);

    /// <summary>Earth sends the kind's kit only once its node is researched (the node's research says for_kits: the reactors).</summary>
    public bool KitNeedsResearch(BuildingDef def) => def.KitResource != null && NodeOf(def.Id) is var n and >= 0 && Nodes[n].Research is { ForKits: true };

    /// <summary>The kind waits for its node's research before it can be placed.</summary>
    public bool NeedsResearch(BuildingDef def) => MadeOnMars(def) || KitNeedsResearch(def);
}

/// <summary>One place of the power switch: per band how far the battery may be drawn down and under what share it charges first; the kinds that stand with industry in it; whether the workshop goes on through a storm.</summary>
public sealed record PowerMode(string Id, string Name, double[] Floor, double[] ChargeFirst, IReadOnlyList<string> Waits, bool More);

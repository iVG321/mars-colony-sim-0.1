using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>What an ice tag on the map says: a few letters on the tag, and the small card under the pointer.</summary>
public sealed record IceWords(string Tag, string Title, IReadOnlyList<string> Lines, string Next, Tone NextTone);

/// <summary>A place on the map with ice under it, or maybe: what the player picked. Find: what the radar or the crew saw there; null: only orbit has, or nothing was there (Dry).</summary>
public sealed record IceSpot(string Id, double X, double Y, double RadiusM)
{
    public FoundDepositSnap? Find { get; init; }
    /// <summary>The one great deposit's name.</summary>
    public string? Rich { get; init; }
    /// <summary>The orbital hint's number, how likely it is, and how much of its circle has been looked at.</summary>
    public int Hint { get; init; }
    public double Odds { get; init; }
    public double Mapped { get; init; }
    public bool Dry { get; init; }
}

/// <summary>The one next thing to do about a picked spot: the key's word, what it presses (null: not now) and why.</summary>
/// <param name="Auto">What a right click on the key does (it goes on by itself, or stops doing so); null: nothing.</param>
public sealed record IceMove(string Verb, string? Press, string Why, string? Auto = null, bool AutoOn = false);

public static partial class Deck
{
    static double BaseFar(ColonySnapshot s, double x, double y)
        => s.Buildings.FirstOrDefault(b => b.Indoor) is { } home ? Math.Sqrt((x - home.X) * (x - home.X) + (y - home.Y) * (y - home.Y)) : 0;

    static string FarWords(double m) => m < 1000 ? string.Format(Inv, "{0:0} m", Math.Round(m / 10) * 10) : string.Format(Inv, "{0:0.0} km", m / 1000);

    /// <summary>The kind of building that brings a find's ice up.</summary>
    static BuildingDef? IceTaker(FoundDepositSnap f, GameData data) => data.Buildings.Values.FirstOrDefault(d => f.Sand ? d.RichOn != null : f.Near ? d.SitsOn != null : d.DigsFamily == f.Family);

    /// <summary>Who has the player's order to this spot: on their way, or at work on it.</summary>
    public static IReadOnlyList<CrewMemberSnap> IceGoers(ColonySnapshot s, IceSpot at) => IceGoers(s, at.X, at.Y, at.Find is { } f ? FindReach(s, f) : at.RadiusM);

    /// <summary>What a right click on a spot's tag would do with the picked colonists; null: nothing more than going there.</summary>
    public static OrderIntent? IceIntent(IceSpot at, OrderIntent go) => !go.Ok || at.Dry || at.Find is { ByRadar: false } ? null
        : go with { Words = at.Find != null ? "Take an ice core here" + go.Words["Go here".Length..] : "Look for ice here" + go.Words["Go here".Length..] };

    /// <summary>A walk's end in words, for somebody on the leg that ends at the spot: "there in 40 min".</summary>
    static string ThereIn(ColonySnapshot s, CrewMemberSnap c) => c.SurveyShare >= 0 ? string.Format(Inv, "{0:0}% done", c.SurveyShare * 100)
        : c.OrderAt is { } o && c.Doing == CrewDoing.Walking && Math.Abs(c.X1 - o.X) + Math.Abs(c.Y1 - o.Y) < 1 && c.T1 > s.TimeS ? "there in " + Hours(c.T1 - s.TimeS) : "on the way";

    /// <summary>The news when a core is up, when a circle turns out empty, and when somebody comes back without one.</summary>
    public static string IceProved(FoundDepositSnap f, GameData data) => f.Sand ? "Black sand, heavy with iron. A digger here gives twice as much" : string.Format(Inv, f.IceWords.Length > 0 ? f.IceWords + " {1}" : "The ice core is clean: about {0:#,0} t of water, no space worms. {1}", Math.Max(1, f.WaterKg / 1000), IceTaker(f, data) is { } d ? $"The {Low(d.Name)} can go there now" : "").TrimEnd();
    public static string IceCoreUp(ColonySnapshot s, GameData data, FoundDepositSnap f) => $"The ice core is up. {(CoreAt(s, data, f) is { Press: not null } ? "It needs a lab before anybody drills" : $"{NameOf(s, f.CoreWho)} takes it to the lab first")}";
    public const string OnlyRock = "Only dark rock. The next dark patch is on the map";
    public const string IceRock = "Nothing but rock there. One spot less to look at";
    public static string IceEmptyHanded(string name) => $"{name} came away before the ice core was up. Send somebody again";

    /// <summary>What stands on a find and digs it.</summary>
    static BuildingSnap? IceDigger(ColonySnapshot s, GameData data, IceSpot at) => at.Find is not { } f ? null
        : s.Buildings.FirstOrDefault(b => data.Buildings.TryGetValue(b.Kind, out var d) && (f.Sand ? d.RichOn is { } rich && (f.ByRadar || Placement.Under(d, rich, b.X, b.Y, b.RotDeg, s.Ground) >= 0) : f.Near ? d.SitsOn != null : d.DigsFamily == f.Family) && (b.X - at.X) * (b.X - at.X) + (b.Y - at.Y) * (b.Y - at.Y) <= at.RadiusM * at.RadiusM);

    /// <summary>The vehicle out on a trip with a stop inside the spot.</summary>
    static VehicleSnap? IceRover(ColonySnapshot s, IceSpot at)
    {
        foreach (var v in s.Vehicles)
        {
            if (v.Trip is not (VehicleTrip.Survey or VehicleTrip.Go)) continue;
            for (int i = 0; i + 1 < v.Route.Length; i += 2)
                if ((v.Route[i] - at.X) * (v.Route[i] - at.X) + (v.Route[i + 1] - at.Y) * (v.Route[i + 1] - at.Y) <= at.RadiusM * at.RadiusM) return v;
        }
        return null;
    }

    static string DownWords(FoundDepositSnap f) => f.DepthM < 0.05 ? "right under the dust" : string.Format(Inv, "{0:0.#} m", f.DepthM);

    static double SpotReach(VehicleSnap v, IceSpot at) => Math.Sqrt((at.X - v.X) * (at.X - v.X) + (at.Y - v.Y) * (at.Y - v.Y)) + at.RadiusM;

    /// <summary>Why no rover can go round this spot now (SurveyVehicle has none for it).</summary>
    static string RoverNo(ColonySnapshot s, GameData data, IceSpot at)
    {
        var able = s.Vehicles.Where(v => v.Radar > 0 && !v.KeepsToTracks).ToList();
        if (able.Count == 0) return "It takes a rover with a ground radar";
        if (able.FirstOrDefault(v => v.KeepSurvey) is { } self) return $"The {Low(self.Name)} looks at the spots by itself, one after the other. This one's turn comes";
        if (able.FirstOrDefault(v => v.Docked && !v.Moving && v.Trip == VehicleTrip.None) is not { } v) return $"The {Low(able[0].Name)} is out. It can go when it is home";
        double far = SpotReach(v, at), share = data.Hints.SurveyReachShare;
        return far > Math.Min(v.DawnBatteryM, v.DawnDarkM) * share ? "Too far to drive there and back in a day"
            : v.ToDarkS < data.Hints.SurveyMinDaylightH * 3600 || far > v.ReachDarkM * share ? "Too late today. It can go tomorrow"
            : string.Format(Inv, "The {0} has to charge first: it is at {1:0}%", Low(v.Name), v.CapacityJ > 0 ? 100 * v.ChargeJ / v.CapacityJ : 0);
    }

    /// <summary>What to do next about a spot: the rover, a core, then the drill. The same rules HALE-9's button goes by. Null: nothing is left to do there.</summary>
    public static IceMove? NextOnIce(ColonySnapshot s, GameData data, IceSpot at)
    {
        if (at.Dry) return null;
        if (at.Find is not { } f)
        {
            const string send = "Send rover";
            return IceRover(s, at) is { } on ? new(send, null, $"The {Low(on.Name)} is on its way round this spot. {RightAuto}", on.Radar > 0 && !on.KeepsToTracks ? "auto:survey:" + on.Id : null, on.KeepSurvey)
                : IceGoers(s, at).Count > 0 ? new(send, null, "Somebody is on it already")
                : SurveyVehicle(s, data, v => SpotReach(v, at)) is { } go ? new(send, $"survey:{go.Id}@{at.Hint.ToString(Inv)}", $"The {Low(go.Name)} drives round it with its radar, and home again. {RightAuto}", "auto:survey:" + go.Id, go.KeepSurvey)
                : s.Vehicles.FirstOrDefault(v => v.Radar > 0 && !v.KeepsToTracks && v.KeepSurvey) is { } self ? new(send, null, RoverNo(s, data, at) + ". Right click: stop that", "auto:survey:" + self.Id, true)
                : LaterVehicle(s, data, at) is { } dawn ? new(send, $"survey:{dawn.Id}@{at.Hint.ToString(Inv)}", $"Too late today. The {Low(dawn.Name)} leaves at first light. {RightAuto}", "auto:survey:" + dawn.Id)
                : new(send, null, RoverNo(s, data, at));
        }
        if (f.Core != IceCoreStage.None) return CoreAt(s, data, f) is var held ? held.Press is { } help ? new(held.Verb!, Lock(s, help["place:".Length..]) == null ? help : null, held.Why) : new("Wait for the lab", null, held.Why) : null;
        var taker = IceTaker(f, data);
        if (f.ByRadar && (f.Near || f.Sand || taker == null || BaseFar(s, f.X, f.Y) <= data.Steps.CoreWalkM))
        {
            string core = f.HolesWanted > 0 ? "Drill holes" : "Take ice core", auto = "auto:" + CorePress(f), so = f.HolesWanted > 0 ? $"{HolesSo(f)}. " : "";
            if (s.HuntFor(f) is { Keep: true } h && h.Deposit == f.Index) return new(core, null, $"{so}They go by themselves, by daylight. Right click stops it", auto, true);
            if (s.Vehicles.FirstOrDefault(v => v.HolesAt == f.Index) is { } out2) return new(core, null, $"{so}They are out with the {Low(out2.Name)}. {RightAuto}", auto);
            if (IceGoers(s, at).Count > 0) return new(core, null, $"{so}Somebody is on it already. {RightAuto}", auto);
            if (s.HuntFor(f) is { } once && once.Deposit == f.Index) return new(core, null, $"{so}{HuntWaits(s, data, f)}. {RightAuto}", auto);
            return CoreNo(s, data, f) is { } no ? new(core, null, so + no, auto) : new(core, CorePress(f), $"{so}{(CoreLater(s, data) ?? HoleWay(f, data))}. {RightAuto}", auto);
        }
        if (taker == null) return null;
        if (f.Sand) return IceDigger(s, data, at) != null ? null : SandMove(s, data, f) is { } dig ? new(dig.Verb, dig.Press, $"One digger here feeds a whole smelter. {dig.Why}") : new("Place a digger", null, NoDigger(s, data));
        string kind = KindWord(data, taker.Id);
        // no kit for it here: never a button that lays out a site nobody can build (Ivo, 1 Jan 2027, the dig site)
        if (taker.Cost.KitKg > 0 && KitsWaiting(s, data, Stores(s), taker.Id) <= 0)
        {
            if (!f.Near) return IceDigger(s, data, at) != null ? null : new("", null, $"{taker.ForWhat} {KitLacks(s, data, taker)}");
            if (IceDigger(s, data, at) != null) return null;
            return MovableDigger(s, data) is { } digs ? new("Move a digger there", "move:" + digs.Id + ":" + taker.Id, "It takes the drill there. Packing it up, hauling and setting up: about a sol") : new("", null, NoDigger(s, data));
        }
        return s.Tech is { } t && Lock(s, taker.Id) is { } lk ? new($"Place {kind}", "place:" + taker.Id, LockWords(t, lk, data))
            : new(IceDigger(s, data, at) != null ? $"Place another {kind}" : $"Place {kind}", "place:" + taker.Id, $"Pick the exact place for the {kind} on this ice");
    }

    /// <summary>What is missing for a building on a far deposit, in plain words: its kit, the machine that works up what it digs, and whether Earth sells them.</summary>
    static string KitLacks(ColonySnapshot s, GameData data, BuildingDef d)
    {
        var lacks = new List<BuildingDef> { d };
        if (d.SplitWater is { } dug && data.Buildings.Values.FirstOrDefault(x => x.Waits is { } w && w.Until.Contains(dug)) is { } oven && !s.Buildings.Any(b => b.Kind == oven.Id) && KitsWaiting(s, data, Stores(s), oven.Id) <= 0) lacks.Add(oven);
        bool Sold(BuildingDef x) => data.Earth.Catalogue.ContainsKey("kit:" + x.Id) || data.Earth.Depot.Any(l => l.Item == "kit:" + x.Id);
        string have = "You have no " + string.Join(" and no ", lacks.Select(x => Low(x.Name)));
        if (lacks.All(x => !Sold(x))) return have + (lacks.Count > 1 ? ", and Earth sells neither yet" : ", and Earth does not sell one yet");
        if (Lock(s, d.Id) is { } lk && s.Tech is { } t) return $"{have}. {LockWords(t, lk, data)}";
        return have + (data.Earth.Catalogue.TryGetValue("kit:" + d.Id, out var c) ? string.Format(Inv, ". Earth sends one for ${0:0}M: the Earth tab", c.Price) : ". Earth can drop one: the Earth tab");
    }

    /// <summary>The black sand card's button now, for the runner's check.</summary>
    public static IceMove? SandCardMove(ColonySnapshot s, GameData data)
        => s.Scout?.Found.FirstOrDefault(f => f.Sand && !f.ByRadar) is { } f ? NextOnIce(s, data, new IceSpot("", f.X, f.Y, f.RadiusM) { Find = f }) : null;

    /// <summary>How a digger gets to the black sand: out of its crate, or packed up where it stands. Null: there is none.</summary>
    static (string Verb, string Press, string Why)? SandMove(ColonySnapshot s, GameData data, FoundDepositSnap f)
    {
        string at = string.Format(Inv, ":{0:0.0}:{1:0.0}", f.X, f.Y);
        if (data.Buildings.Values.FirstOrDefault(d => d.RichOn != null) is not { } digger) return null;
        if (KitsWaiting(s, data, Stores(s), digger.Id) > 0) return ("Place a digger", "place:" + digger.Id + at, "One still lies in its crate.");
        // one on its way back into its crate, or in it on a trailer: nobody waits for it, so it can go here
        string here = "place:" + digger.Id + at;
        if (s.Buildings.FirstOrDefault(b => Is(b) && b.Work is { Down: true, Strip: false, MoveTo: null }) is { Work: { } down })
            return ("Place a digger", here, string.Format(Inv, "One is being packed up, {0:0}% done. Its crates go there next.", down.Done * 100));
        if (KitsLeft(s, digger) is { Left: > 0 } && s.Vehicles.FirstOrDefault(v => v.CargoRes == digger.KitResource) is { } rover)
            return ("Place a digger", here, $"One lies in its crates on the {Low(rover.Name)}. They go there next.");
        bool Is(BuildingSnap b) => data.Buildings[b.Kind].KitResource == digger.KitResource;
        if ((MovableDigger(s, data) is not { } any || OnRich(s, data, any)) && s.Buildings.FirstOrDefault(b => Is(b) && b.Work is { MoveFrom: not null, CanResite: true }) is { } site)
            return ("Bring it here instead", "resite:" + site.Id + ":" + digger.Id + at, "A digger is on its way to another spot. Its crates are not there yet.");
        return MovableDigger(s, data) is { } b && !OnRich(s, data, b) ? ("Move a digger there", "move:" + b.Id + ":" + digger.Id + at, "Packing it up, hauling and setting up: about a sol.") : null;
    }

    /// <summary>Why no digger can come: what every one of them is at.</summary>
    static string NoDigger(ColonySnapshot s, GameData data)
    {
        var all = s.Buildings.Where(b => data.Buildings[b.Kind].Moves).ToList();
        if (all.Count == 0) return "You have no digger";
        int ice = all.Count(b => b.Work == null && data.Buildings[b.Kind].KitOf != null), sand = all.Count(b => b.Work == null && OnRich(s, data, b)), up = all.Count(b => b.Work is { Down: false }), strip = all.Count(b => b.Work is { Strip: true });
        var where = new List<string>();
        if (ice > 0) where.Add($"{ice} on the ice"); if (sand > 0) where.Add($"{sand} on black sand"); if (up > 0) where.Add($"{up} being set up"); if (strip > 0) where.Add($"{strip} being cut up");
        return "No digger to spare" + (where.Count > 0 ? ": " + string.Join(", ", where) : "");
    }

    /// <summary>The dark patch orbit saw, and the black sand in it: mentioned, never on top. After the ice is proved, so the two hunts stay apart.</summary>
    static Need? SandRow(ColonySnapshot s, GameData data)
    {
        if (s.Scout is not { } sc || sc.Found.FirstOrDefault(f => f.Sand) is not { } f || !IceKnown(s, data) && CorePending(s) == null) return null;
        string far = FarWords(BaseFar(s, f.X, f.Y));
        if (!f.ByRadar && !s.Buildings.Any(b => data.Buildings[b.Kind].KitOf != null)) return null;   // the drill first: no digger goes to the sand while none is on the ice
        if (!f.ByRadar)
            return s.Buildings.Any(b => data.Buildings[b.Kind].RichOn is { } rich && Placement.Under(data.Buildings[b.Kind], rich, b.X, b.Y, b.RotDeg, s.Ground) >= 0) || SandMove(s, data, f) is not { } go ? null
                : new Need("Black sand, " + far + " out", "A digger there gives twice the iron sand. " + go.Why, Tone.Calm, "industry", null) { Verb = go.Verb, Press = go.Press };
        string title = sc.DarkRocks > 0 ? "Another dark patch, " + far + " out" : "Orbit shows a dark patch, " + far + " out";
        if (s.SandHunt is { } h && h.Deposit == f.Index || s.Vehicles.Any(v => v.HolesAt == f.Index)) return new Need(title, $"{HolesSo(f)}. " + (f.Bores.Count > 0 ? "The last one: " + Low1(BoreWord(f.Bores[^1].Worth, true)) + "." : "They go by daylight."), Tone.Calm, "industry", null);
        return new Need(title, f.Bores.Count > 0 ? $"{HolesSo(f)}. The last one: {Low1(BoreWord(f.Bores[^1].Worth, true))}." : "Black sand, or just dark rock. A few test holes will tell.", Tone.Calm, "industry", null) { Verb = CoreNo(s, data, f) == null ? "Send 2 people" : null, Press = CoreNo(s, data, f) == null ? CorePress(f) : null };
    }

    const string RightAuto = "Right click: it goes on by itself";

    /// <summary>A rover at home that could go round this spot, only not today.</summary>
    static VehicleSnap? LaterVehicle(ColonySnapshot s, GameData data, IceSpot at)
        => s.Vehicles.FirstOrDefault(v => v.Radar > 0 && !v.KeepsToTracks && v.Docked && !v.Moving && v.Trip == VehicleTrip.None && SpotReach(v, at) <= Math.Min(v.DawnBatteryM, v.DawnDarkM) * data.Hints.SurveyReachShare);

    static string CoreClock(GameData data) => $"{Cards.Clock(data.Steps.CoreHours.From)} to {Cards.Clock(data.Steps.CoreHours.To)}";

    /// <summary>"4 of 14 holes": how far the ice is proved.</summary>
    public static string HolesSo(FoundDepositSnap f) => string.Format(Inv, "{0} of {1} holes", Math.Min(f.Holes, f.HolesWanted), f.HolesWanted);

    /// <summary>On the map, on ice that is still being proved: how far along, how far away, and whether people ride there.</summary>
    public static string IceWay(FoundDepositSnap f, double m) => string.Format(Inv, " · {0} · {1:0} m, {2}", HolesSo(f), m, f.FarIce ? "by rover" : "on foot");

    /// <summary>What a hole said, in a few words, and what it counts.</summary>
    public static string BoreWord(int worth, bool sand = false) => sand ? worth switch { 3 => "Black sand, a whole handful", 2 => "Dark grains all through it", 1 => "A few dark grains", _ => "Dark rock, no sand" } : worth switch { 3 => "Clean ice, thick as a wall", 2 => "Frost all through it", 1 => "A little frost", _ => "Dry dust" };

    /// <summary>The news of the last hole: what came up, and whether that is warmer or colder than the one before.</summary>
    public static string BoreToast(FoundDepositSnap f)
    {
        var b = f.Bores;
        int now = b[^1].Worth, was = b.Count > 1 ? b[^2].Worth : now;
        return $"{BoreWord(now, f.Sand)}{(now > was ? f.Sand ? ", warmer than the last one" : ", better than the last one" : now < was ? f.Sand ? ", colder than the last one" : ", worse than the last one" : "")}. {(now == 3 ? "Counts for three. " : now == 2 ? "Counts for two. " : now == 0 ? "Counts for nothing. " : "")}{HolesSo(f)}";
    }

    /// <summary>The player's word stands and nobody has gone yet: when they do.</summary>
    /// <summary>Do they ride or walk, and why.</summary>
    static string HoleWay(FoundDepositSnap f, GameData data)
        => f.RidesBy is { } by ? $"{data.Steps.CorePeople} people drive out in the {Low(by)}, up to {data.Carry.HolesEach} holes each"
            : f.RidesSoon is { } soon ? $"The {Low(soon)} is out or charging. They wait for it till {Cards.Clock(data.Carry.HolesWaitH)}, then they walk"
            : f.FarIce ? $"No rover can go now: {data.Steps.CorePeople} people walk, a hole each"
            : $"{data.Steps.CorePeople} people walk out, three hours a hole";

    static string HuntWaits(ColonySnapshot s, GameData data, FoundDepositSnap f)
        => CoreLater(s, data) is { } later ? $"{data.Steps.CorePeople} people go at first light ({Cards.Clock(data.Steps.CoreHours.From)})" : f.RidesSoon != null ? HoleWay(f, data) : f.RidesBy is { } by ? $"The next two who are free and rested go, in the {Low(by)}" : "The next two who are free and rested go";

    /// <summary>Too late or too early to set out now: they go at first light. Null: they can go now.</summary>
    static string? CoreLater(ColonySnapshot s, GameData data)
        => s.LocalHour > data.Steps.CoreHours.To || s.LocalHour < data.Steps.CoreHours.From ? $"Too late today: they go at first light ({Cards.Clock(data.Steps.CoreHours.From)})".Replace("Too late today", s.LocalHour < data.Steps.CoreHours.From ? "Still dark" : "Too late today", StringComparison.Ordinal) : null;

    public static string HuntToast(ColonySnapshot s, GameData data, bool on, bool keep, int ice)
        => !on ? "Called off. Nobody goes there by themselves" : keep ? $"They keep drilling by themselves, {CoreClock(data)}. Worn-out people stay home" : (CoreLater(s, data) ?? (s.Scout?.Found.FirstOrDefault(f => f.Index == ice) is { } f ? HoleWay(f, data) : "Two people get their suits on")) + ". Click the ground there to pick where";

    /// <summary>The card of a picked spot.</summary>
    public static DeckCard Ice(ColonySnapshot s, GameData data, IceSpot at)
    {
        var next = NextOnIce(s, data, at);
        if (at.Find is { Sand: true } sand) return SandCard(s, data, at, sand, next);
        var goers = IceGoers(s, at);
        var rover = IceRover(s, at);
        var digger = IceDigger(s, data, at);
        var f = at.Find;
        var spot = new List<DeckRow> { new("From the base", FarWords(BaseFar(s, at.X, at.Y))), new("Across", "about " + FarWords(at.Find is { AcrossM: > 0 } seen ? seen.AcrossM : 2 * at.RadiusM)) };
        if (f != null)
        {
            bool ours = f.Core != IceCoreStage.None;
            spot.Add(at.Rich != null ? new DeckRow("Water", "more than we can use") : new DeckRow("Water", string.Format(Inv, "about {0:#,0} t", Math.Max(1, f.WaterKg / 1000)), Tone.Calm, ours ? "The radar's guess. The lab gives the real number" : f.ByRadar ? "The radar's guess. An ice core gives the real number" : ""));
            if (!f.ByRadar) { spot.Add(new("Ice in the ground", string.Format(Inv, "{0:0}%", f.WaterFraction * 100))); spot.Add(new("Down", DownWords(f))); }
        }
        var core = f is { Core: not IceCoreStage.None } ? CoreAt(s, data, f) : null;
        double sure = at.Dry ? 0 : f == null ? at.Odds : f.ByRadar ? f.Confidence : 1;
        var know = new List<DeckRow> { new("Sure it is ice", string.Format(Inv, "{0:0}%", sure * 100), Tone.Calm, "Orbit guesses, a radar sees, an ice core proves") { Bar = sure } };
        if (f == null && !at.Dry && at.Mapped >= 0.02) know.Add(new("Searched", string.Format(Inv, "{0:0}%", at.Mapped * 100)) { Bar = at.Mapped });
        if (f is { ByRadar: true, HolesWanted: > 0 })
        {
            know.Add(new("Holes", string.Format(Inv, "{0} of {1}", Math.Min(f.Holes, f.HolesWanted), f.HolesWanted), Tone.Calm, "At all of them the ice drill can stand here. The ice is thickest in one place: a hole in clean ice counts for three, frost for two, dust for nothing") { Bar = Math.Clamp(f.Holes / (double)f.HolesWanted, 0, 1) });
            for (int i = f.Bores.Count - 1; i >= 0 && i >= f.Bores.Count - 3; i--)
                know.Add(new(i == f.Bores.Count - 1 ? "Last hole" : "Before that", BoreWord(f.Bores[i].Worth, f.Sand).Split(',')[0], f.Bores[i].Worth >= 2 ? Tone.Good : Tone.Calm, "Every hole is a dot on the ground: the brighter, the more ice. Right click the ground in the circle and the next ones go there"));
        }
        if (core != null) know.Add(new("Ice core", core.Share is { } tested ? string.Format(Inv, "{0:0}% tested", tested * 100) : f!.Core == IceCoreStage.Carried ? "on its way in" : "in the base", Tone.Calm, "The lab looks at the first one before anybody drills") { Bar = core.Share });
        var there = goers.Select(c => new DeckRow(c.Name, ThereIn(s, c), Tone.Good, $"{c.Name}: click for their card. They stand there for an hour; then we know", $"crew:{c.Index}") { Bar = c.SurveyShare >= 0 ? c.SurveyShare : null }).ToList();
        if (rover != null) there.Add(new DeckRow(rover.Name, rover.Moving ? "on its way" : "waits for its driver", Tone.Good, $"{rover.Name}: click for its card", "veh:" + rover.Id));
        if (digger != null) there.Add(new DeckRow(digger.Name, digger.Work != null ? "going up" : "stands here", Tone.Good, $"{digger.Name}: click for its card", digger.Id));
        if (there.Count == 0) there.Add(new DeckRow("Nobody", ""));
        var (status, tone) = at.Dry ? ("nothing but rock", Tone.Calm)
            : goers.Count > 0 ? (goers.Max(c => c.SurveyShare) is >= 0 and var share ? string.Format(Inv, f != null ? "drilling the core: {0:0}%" : "looking for ice: {0:0}%", share * 100) : $"{(goers.Count == 1 ? "1 person" : $"{goers.Count} people")} on the way", Tone.Good)
            : rover != null && f == null ? ("the rover is on it", Tone.Good)
            : core != null ? (core.Short, core.Press != null ? Tone.Warning : Tone.Good)
            : digger != null ? (digger.Work != null ? $"the {Low(digger.Name)} goes up here" : $"the {Low(digger.Name)} stands here", Tone.Good)
            : f == null ? ("not looked at", Tone.Warning) : f.ByRadar ? ("not proved yet", Tone.Warning) : ("real ice, ready to dig", Tone.Notice);
        string why = at.Dry ? "We looked. No ice here. Good to know, and on to the next one"
            : goers.Count > 0 || rover != null && f == null || digger != null ? "" : next?.Why ?? "";
        return new DeckCard(at.Dry ? "Rock" : f == null ? "Maybe ice" : at.Rich ?? Cap(f.Family), f == null ? "Seen from orbit" : core != null ? "Ice core pulled" : f.ByRadar ? "Seen by radar" : f.Near ? "Proved by an ice core" : "Surveyed on foot",
            Sentence(status), tone, why, "ice", new List<DeckColumn> { new("THE SPOT", spot), new("WHAT WE KNOW", know), new("WHO IS ON IT", there) });
    }

    /// <summary>The card of a dark patch.</summary>
    static DeckCard SandCard(ColonySnapshot s, GameData data, IceSpot at, FoundDepositSnap f, IceMove? next)
    {
        var goers = IceGoers(s, at); var digger = IceDigger(s, data, at);
        var spot = new List<DeckRow> { new("From the base", FarWords(BaseFar(s, at.X, at.Y))), new("Across", "about " + FarWords(at.Find is { AcrossM: > 0 } seen ? seen.AcrossM : 2 * at.RadiusM)) };
        var know = new List<DeckRow>();
        if (f.ByRadar)
        {
            know.Add(new("Black sand", string.Format(Inv, "{0:0}%", f.Confidence * 100), Tone.Calm, "Or only dark rock. Orbit cannot tell them apart. Then orbit has another patch") { Bar = f.Confidence });
            know.Add(new("Holes", string.Format(Inv, "{0} of {1}", Math.Min(f.Holes, f.HolesWanted), f.HolesWanted), Tone.Calm, "A handful of black sand counts for three, dark grains for two, a few grains for one. A few holes with nothing in them, and it is only rock") { Bar = Math.Clamp(f.Holes / (double)f.HolesWanted, 0, 1) });
            for (int i = f.Bores.Count - 1; i >= 0 && i >= f.Bores.Count - 3; i--)
                know.Add(new(i == f.Bores.Count - 1 ? "Last hole" : "Before that", BoreWord(f.Bores[i].Worth, true), f.Bores[i].Worth >= 2 ? Tone.Good : Tone.Calm, "Every hole is a dot on the ground. Right click the ground in the patch and the next ones go there"));
        }
        else know.Add(new("A digger here", "4.8 kg of iron sand an hour", Tone.Good, "Ordinary dirt gives half of that. A smelter eats 4.5"));
        var there = goers.Select(c => new DeckRow(c.Name, ThereIn(s, c), Tone.Good, $"{c.Name}: click for their card", $"crew:{c.Index}") { Bar = c.SurveyShare >= 0 ? c.SurveyShare : null }).ToList();
        if (digger != null) there.Add(new DeckRow(digger.Name, digger.Work != null ? "going up" : "stands here", Tone.Good, $"{digger.Name}: click for its card", digger.Id));
        if (there.Count == 0) there.Add(new DeckRow("Nobody", ""));
        var (status, tone) = digger != null ? (digger.Work != null ? "the digger goes up here" : "a digger stands here", Tone.Good) : goers.Count > 0 ? ("people are on it", Tone.Good) : f.ByRadar ? ("not tried yet", Tone.Warning) : ("real, ready to dig", Tone.Notice);
        return new DeckCard(f.ByRadar ? "Dark patch" : "Black sand", f.ByRadar ? "Seen from orbit" : "Proved by test holes", Sentence(status), tone, goers.Count > 0 || digger != null ? "" : next?.Why ?? "", "regolith", new List<DeckColumn> { new("THE SPOT", spot), new("WHAT WE KNOW", know), new("WHO IS ON IT", there) });
    }

    /// <summary>A find. By radar alone the water is a guess and says so; the one great deposit (<paramref name="rich"/>: its name) never says how much there is.</summary>
    public static IceWords IceFound(FoundDepositSnap f, string? rich, GameData data)
    {
        if (f.Sand) return f.ByRadar ? new IceWords("dark patch", "A dark patch", new List<string> { string.Format(Inv, "Black sand {0:0}%, just dark rock {1:0}%", f.Confidence * 100, 100 - f.Confidence * 100), HolesSo(f) }, "Click it: a few test holes will tell", Tone.Warning)
            : new IceWords("black sand", "Black sand", new List<string> { "Twice the iron of ordinary dirt" }, "Place or move a digger here", Tone.Notice);
        string water = string.Format(Inv, "{0:#,0} t", Math.Max(1, f.WaterKg / 1000));
        var lines = new List<string> { f.ByRadar ? string.Format(Inv, "Radar is {0:0}% sure", f.Confidence * 100) : f.Near ? "An ice core proved it" : "Surveyed on foot" };
        lines.Add(rich != null ? "More water than the colony can use" : $"About {water} of water");
        if (!f.ByRadar) lines.Add(string.Format(Inv, "{0:0}% ice, ", f.WaterFraction * 100) + (f.DepthM < 0.05 ? DownWords(f) : DownWords(f) + " down"));
        string? taker = IceTaker(f, data)?.Name;
        return new IceWords(rich ?? (f.ByRadar ? water + " ?" : water), rich ?? Cap(f.Family), lines,
            f.Core != IceCoreStage.None ? "Its ice core goes to the lab first" : f.ByRadar ? f.Near ? "Click it: an ice core makes sure" : "Right click here with somebody picked, to be sure" : taker != null ? $"Place the {Low(taker)} here" : "", f.ByRadar ? Tone.Warning : Tone.Notice);
    }

    /// <summary>A spot seen from orbit that nobody has looked at yet.</summary>
    public static IceWords IceMaybe(double odds, double mapped)
    {
        var lines = new List<string> { string.Format(Inv, "Seen from orbit, {0:0}% likely", odds * 100) };
        if (mapped >= 0.02) lines.Add(string.Format(Inv, "{0:0}% of it searched", mapped * 100));
        return new IceWords(string.Format(Inv, "ice? {0:0}%", odds * 100), "Maybe ice", lines, "Send a rover, or right click here with somebody picked", Tone.Warning);
    }

    /// <summary>The line of news when ice is found.</summary>
    public static string IceNews(FoundDepositSnap f, string? rich) => f.Sand ? "Orbit shows a dark patch out there. Black sand, or only rock" : rich != null ? string.Format(Inv, "Ice found: {0}, {1:0}% ice {2:0.#} m down", Low(rich), f.WaterFraction * 100, f.DepthM)
        : string.Format(Inv, "Ice found: {0}, {1:0}% ice {2:0.#} m down, about {3:#,0} t of water", f.Family, f.WaterFraction * 100, f.DepthM, f.WaterKg / 1000);
}

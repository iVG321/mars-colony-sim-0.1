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
public sealed record IceMove(string Verb, string? Press, string Why);

public static partial class Deck
{
    static double BaseFar(ColonySnapshot s, double x, double y)
        => s.Buildings.FirstOrDefault(b => b.Indoor) is { } home ? Math.Sqrt((x - home.X) * (x - home.X) + (y - home.Y) * (y - home.Y)) : 0;

    static string FarWords(double m) => m < 1000 ? string.Format(Inv, "{0:0} m", Math.Round(m / 10) * 10) : string.Format(Inv, "{0:0.0} km", m / 1000);

    /// <summary>The kind of building that brings a find's ice up.</summary>
    static BuildingDef? IceTaker(FoundDepositSnap f, GameData data) => data.Buildings.Values.FirstOrDefault(d => f.Near ? d.SitsOn != null : d.DigsFamily == f.Family);

    /// <summary>Who has the player's order to this spot: on their way, or at work on it.</summary>
    public static IReadOnlyList<CrewMemberSnap> IceGoers(ColonySnapshot s, IceSpot at) => IceGoers(s, at.X, at.Y, at.Find is { } f ? FindReach(s, f) : at.RadiusM);

    /// <summary>What a right click on a spot's tag would do with the picked colonists; null: nothing more than going there.</summary>
    public static OrderIntent? IceIntent(IceSpot at, OrderIntent go) => !go.Ok || at.Dry || at.Find is { ByRadar: false } ? null
        : go with { Words = at.Find != null ? "Take an ice core here" + go.Words["Go here".Length..] : "Look for ice here" + go.Words["Go here".Length..] };

    /// <summary>A walk's end in words, for somebody on the leg that ends at the spot: "there in 40 min".</summary>
    static string ThereIn(ColonySnapshot s, CrewMemberSnap c) => c.SurveyShare >= 0 ? string.Format(Inv, "{0:0}% done", c.SurveyShare * 100)
        : c.OrderAt is { } o && c.Doing == CrewDoing.Walking && Math.Abs(c.X1 - o.X) + Math.Abs(c.Y1 - o.Y) < 1 && c.T1 > s.TimeS ? "there in " + Hours(c.T1 - s.TimeS) : "on the way";

    /// <summary>The news when a core is up, when a circle turns out empty, and when somebody comes back without one.</summary>
    public static string IceProved(FoundDepositSnap f, GameData data) => string.Format(Inv, "The ice core is clean: about {0:#,0} t of water, no space worms. {1}", Math.Max(1, f.WaterKg / 1000), IceTaker(f, data) is { } d ? $"The {Low(d.Name)} can go there now" : "").TrimEnd();
    public static string IceCoreUp(ColonySnapshot s, GameData data, FoundDepositSnap f) => $"The ice core is up. {(CoreAt(s, data, f) is { Press: not null } ? "It needs a lab before anybody drills" : $"{NameOf(s, f.CoreWho)} takes it to the lab first")}";
    public const string IceRock = "Nothing but rock there. One spot less to look at";
    public static string IceEmptyHanded(string name) => $"{name} came away before the ice core was up. Send somebody again";

    /// <summary>What stands on a find and digs it.</summary>
    static BuildingSnap? IceDigger(ColonySnapshot s, GameData data, IceSpot at) => at.Find is not { } f ? null
        : s.Buildings.FirstOrDefault(b => data.Buildings.TryGetValue(b.Kind, out var d) && (f.Near ? d.SitsOn != null : d.DigsFamily == f.Family) && (b.X - at.X) * (b.X - at.X) + (b.Y - at.Y) * (b.Y - at.Y) <= at.RadiusM * at.RadiusM);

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
            return IceRover(s, at) is { } on ? new(send, null, $"The {Low(on.Name)} is on its way round this spot")
                : IceGoers(s, at).Count > 0 ? new(send, null, "Somebody is on it already")
                : SurveyVehicle(s, data, v => SpotReach(v, at)) is { } go ? new(send, $"survey:{go.Id}@{at.Hint.ToString(Inv)}", $"The {Low(go.Name)} drives round it with its radar, and home again")
                : new(send, null, RoverNo(s, data, at));
        }
        if (f.Core != IceCoreStage.None) return CoreAt(s, data, f) is var held ? held.Press is { } help ? new(held.Verb!, Lock(s, help["place:".Length..]) == null ? help : null, held.Why) : new("Wait for the lab", null, held.Why) : null;
        var taker = IceTaker(f, data);
        if (f.ByRadar && (f.Near || taker == null || BaseFar(s, f.X, f.Y) <= data.Steps.CoreWalkM))
        {
            const string core = "Take ice core";
            if (IceGoers(s, at).Count > 0) return new(core, null, "Somebody is on it already");
            return CoreNo(s, data, f) is { } no ? new(core, null, no) : new(core, CorePress(f), $"{SendWord(data, CoreHands(s, data).Count)} for an ice core: the walk, then an hour there");
        }
        if (taker == null) return null;
        string kind = KindWord(data, taker.Id);
        return s.Tech is { } t && Lock(s, taker.Id) is { } lk ? new($"Place {kind}", "place:" + taker.Id, LockWords(t, lk, data))
            : new(IceDigger(s, data, at) != null ? $"Place another {kind}" : $"Place {kind}", "place:" + taker.Id, $"Pick the exact place for the {kind} on this ice");
    }

    /// <summary>The card of a picked spot.</summary>
    public static DeckCard Ice(ColonySnapshot s, GameData data, IceSpot at)
    {
        var next = NextOnIce(s, data, at);
        var goers = IceGoers(s, at);
        var rover = IceRover(s, at);
        var digger = IceDigger(s, data, at);
        var f = at.Find;
        var spot = new List<DeckRow> { new("From the base", FarWords(BaseFar(s, at.X, at.Y))), new("Across", "about " + FarWords(2 * at.RadiusM)) };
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

    /// <summary>A find. By radar alone the water is a guess and says so; the one great deposit (<paramref name="rich"/>: its name) never says how much there is.</summary>
    public static IceWords IceFound(FoundDepositSnap f, string? rich, GameData data)
    {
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
    public static string IceNews(FoundDepositSnap f, string? rich) => rich != null ? string.Format(Inv, "Ice found: {0}, {1:0}% ice {2:0.#} m down", Low(rich), f.WaterFraction * 100, f.DepthM)
        : string.Format(Inv, "Ice found: {0}, {1:0}% ice {2:0.#} m down, about {3:#,0} t of water", f.Family, f.WaterFraction * 100, f.DepthM, f.WaterKg / 1000);
}

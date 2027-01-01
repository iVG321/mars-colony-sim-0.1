using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>What can be wrong with somebody, the worst first. A thing is on the list only where the sim itself keeps it.</summary>
public enum Ailment : byte { None, Air, Thirst, Hunger, Cold, Heat, Sick, Tired, Mood, BadDay }

/// <summary>One thing that is wrong: Red, they need help now. Left: what they still have of it, 0 to 1.</summary>
public readonly record struct Ill(Ailment What, bool Red, float Left);

/// <summary>How somebody is doing, the worst first: in danger, unhappy or short of something, getting by, content.</summary>
public enum CrewMark : byte { Danger, Unhappy, GettingBy, Content }

/// <summary>Where a trouble starts (data/console.json "crew"): under Low somebody wants watching, under Red they need help now. Need: water and food. Rest: how rested they are, as their card says it.</summary>
public sealed record TroubleLines(double AirLow, double AirRed, double NeedLow, double NeedRed, double Rest);

/// <summary>One living colonist on the Crew tab, in numbers only: a thousand of these cost nothing, the words are made for those on the screen.
/// Worst: what is most wrong with them. Digs: they run a machine that digs.</summary>
public readonly record struct Soul(int Index, CrewMark Mark, float Mood, Ill Worst, CrewDoing Doing, CrewJob Job, bool Digs);

/// <summary>The words of one of them. Where: the place and how long. Why: what is wrong, the worst of it. Ills: all of it, the worst first, red or not.</summary>
public sealed record SoulWords(string Name, string Doing, string Where, string Mood, string Why, Tone Tone, IReadOnlyList<(string Text, bool Red)> Ills);

/// <summary>The Crew tab's people: who is worst off, what each is at, in the sim's own states and no others.</summary>
public static partial class Deck
{
    /// <summary>Everyone alive, the worst off first.</summary>
    public static List<Soul> People(ColonySnapshot s, GameData data, TroubleLines at)
    {
        var all = Souls(s, data, at);
        all.Sort((a, b) => a.Mark != b.Mark ? a.Mark.CompareTo(b.Mark) : a.Worst.What != b.Worst.What ? a.Worst.What.CompareTo(b.Worst.What) : a.Worst.Left != b.Worst.Left ? a.Worst.Left.CompareTo(b.Worst.Left)
            : a.Mood != b.Mood ? a.Mood.CompareTo(b.Mood) : a.Index.CompareTo(b.Index));
        return all;
    }

    /// <summary>Whoever is worst off, and never an average: help now before watching, then in the order of the list of troubles. Null when all are well.</summary>
    public static Soul? WorstOff(IReadOnlyList<Soul> all)
    {
        Soul? worst = null;
        foreach (var p in all) if (p.Worst.What != Ailment.None && (worst is not { } w || Worse(p.Worst, w.Worst))) worst = p;
        return worst;
    }

    static bool Worse(in Ill a, in Ill b) => a.Red != b.Red ? a.Red : a.What != b.What ? a.What < b.What : a.Left < b.Left;

    /// <summary>The crew display with a line about whoever is worst off, for its hover.</summary>
    public static StripCell WithWorst(StripCell cell, ColonySnapshot s, Soul? worst)
        => cell with { Tip = cell.Tip.Append(worst is { } p ? new DeckRow("Worst off", $"{FirstName(s.Colonists[p.Index].Name)}: {Low1(Said(s, s.Colonists[p.Index], p.Worst))}", MarkTone(p.Mark)) : new DeckRow("Worst off", "nobody in trouble", Tone.Good)).ToList() };

    /// <summary>Everyone alive, as they come.</summary>
    public static List<Soul> Souls(ColonySnapshot s, GameData data, TroubleLines at)
    {
        var all = new List<Soul>(s.Colonists.Count);
        var digs = new HashSet<string>(StringComparer.Ordinal);
        foreach (var b in s.Buildings)
            if (b.OperateSeats > 0 && data.Buildings.TryGetValue(b.Kind, out var def) && def.Parts.Any(p => p.Work == WorkKind.Names[WorkKind.Dig])) digs.Add(b.Id);
        foreach (var c in s.Colonists)
        {
            if (!c.Alive) continue;
            Ill worst = default;
            foreach (var x in Ills(data, c, at)) if (worst.What == Ailment.None || x.Red && !worst.Red) worst = x;
            var mark = worst.Red ? CrewMark.Danger : worst.What != Ailment.None ? CrewMark.Unhappy : c.Feeling == MoodWord.GettingBy ? CrewMark.GettingBy : CrewMark.Content;
            string? machine = c.Doing == CrewDoing.Operating ? c.AtId : c.Job == CrewJob.Operate ? c.JobFor ?? c.GoalId : null;
            all.Add(new Soul(c.Index, mark, (float)c.Mood, worst, c.Doing, c.Job, machine != null && digs.Contains(machine)));
        }
        return all;
    }

    /// <summary>All that is wrong with somebody, in the order of the list of troubles.</summary>
    static IEnumerable<Ill> Ills(GameData data, CrewMemberSnap c, TroubleLines at)
    {
        if (c.O2 < at.AirLow) yield return new Ill(Ailment.Air, c.O2 < at.AirRed, (float)c.O2);
        if (c.Water < at.NeedLow) yield return new Ill(Ailment.Thirst, c.Water < at.NeedRed, (float)c.Water);
        if (c.Food < at.NeedLow) yield return new Ill(Ailment.Hunger, c.Food < at.NeedRed, (float)c.Food);
        if (c.Warm < data.Hale.UnwellLevel) yield return new Ill(!double.IsNaN(c.HomeK) && c.HomeK > data.Crew.Need("hot_harm_k") ? Ailment.Heat : Ailment.Cold, c.Warm < data.Hale.ChillRedLevel, (float)c.Warm);
        // sick and lying down: it passes. Sick and out in a suit: they need help
        if (c.Sick) yield return new Ill(Ailment.Sick, c.Outside, 0.5f);
        if (c.Rested < at.Rest) yield return new Ill(Ailment.Tired, false, (float)c.Rested);
        if (!double.IsNaN(c.BadDayEndS)) yield return new Ill(Ailment.BadDay, false, (float)c.Mood);
        else if (c.Feeling <= MoodWord.Low) yield return new Ill(Ailment.Mood, false, (float)c.Mood);
    }

    public static Tone MarkTone(CrewMark m) => m switch { CrewMark.Danger => Tone.Critical, CrewMark.Unhappy => Tone.Notice, CrewMark.GettingBy => Tone.Calm, _ => Tone.Good };

    /// <summary>Out in a suit: the air they have left, said in the crew list so nobody has to open a card for it.</summary>
    static string AirWords(CrewMemberSnap c) => c.Outside && c.SuitFullH > 0 ? string.Format(Inv, "{0:0} h air · ", Math.Floor(c.SuitH)) : "";

    /// <summary>One of them in words.</summary>
    public static SoulWords Words(ColonySnapshot s, GameData data, TroubleLines at, Soul p, IReadOnlyDictionary<string, BuildingSnap> byId)
    {
        var c = s.Colonists[p.Index];
        var ills = Ills(data, c, at).OrderByDescending(x => x.Red).Select(x => (Said(s, c, x), x.Red)).ToList();
        return new SoulWords(c.Name, AirWords(c) + DoingWords(s, c, byId), WhereWords(s, c, byId), MoodName(c.Feeling), ills.Count > 0 ? ills[0].Item1 : "", MarkTone(p.Mark), ills);
    }

    static string Said(ColonySnapshot s, CrewMemberSnap c, Ill x)
    {
        string Mind() => Cap(MoodReasons(s, c, 1));
        return x.What switch
        {
            Ailment.Air => x.Red ? "Running out of air" : "Short of air",
            Ailment.Thirst => x.Red ? "Dying of thirst" : "Thirsty",
            Ailment.Hunger => x.Red ? "Starving" : "Hungry",
            Ailment.Cold => x.Red ? "Freezing" : "Cold",
            Ailment.Heat => x.Red ? "Overheating" : "Too hot",
            Ailment.Sick => "Radiation sickness",
            Ailment.Tired => string.Format(Inv, "Tired, works at {0:0}% speed", c.WorkSpeed * 100),
            Ailment.BadDay => Mind() is { Length: > 0 } m ? "Bad day: " + Low1(m) : "Having a bad day",
            _ => Mind() is { Length: > 0 } m ? m : MoodName(c.Feeling),
        };
    }

    static string Low1(string s) => s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s[1..];

    static string DoingWords(ColonySnapshot s, CrewMemberSnap c, IReadOnlyDictionary<string, BuildingSnap> byId)
    {
        string The(string? id) => id != null && byId.TryGetValue(id, out var b) ? "the " + Low(b.Name) : "it";
        string at = The(c.AtId), job = The(c.JobFor ?? c.GoalId);
        return LoadWords(s, c) is { } load && c.Doing is CrewDoing.Hauling or CrewDoing.Walking ? load : ErrandDoing(s, c) is { } errand ? errand : c.Doing switch
        {
            CrewDoing.Sleeping => c.Napping ? "Catching up on sleep" : "Asleep",
            CrewDoing.Building => byId.TryGetValue(c.AtId, out var site) && site.Work is { Down: true } ? $"Taking down {at}" : $"Building {at}",
            CrewDoing.Operating => $"Running {at}",
            CrewDoing.Repairing => $"Repairing {at}{MendOnFoot(s, c)}",
            CrewDoing.Tending => $"Tending {at}",
            CrewDoing.Cleaning => $"Cleaning {at}",
            CrewDoing.Patching => $"Patching {at}",
            CrewDoing.Hauling => c.Hands == 1 ? $"Picking up a load for {job}" : c.Hands == 2 ? $"Putting a load down at {job}" : c.CarryKg > 0 ? $"Hauling a load to {job}" : $"Fetching a load for {job}",
            CrewDoing.FetchingSpares => $"Fetching spares for {job}{MendOnFoot(s, c)}",
            CrewDoing.Eating => "Eating",
            CrewDoing.Washing => "Having a wash",
            CrewDoing.Exercising => "Working out",
            CrewDoing.Meeting => "With the others",
            CrewDoing.Sheltering => "Sheltering from the flare",
            CrewDoing.Resting => c.AtBench == 1 ? "Servicing the suit" : c.AtBench == 2 ? "Cleaning seals" : "Lying down, tired",
            CrewDoing.Driving => VehicleOf(s, c) is { } ride ? $"Aboard the {Low(ride.Name)}" : "Aboard a rover",
            CrewDoing.WaitingLock => c.Outside ? "Coming in through the airlock" : "Going out through the airlock",
            CrewDoing.Chore => c.SurveyShare >= 0 ? "Surveying for ice" : c.Job == CrewJob.Patch ? "Fetching a patch kit" : c.Job == CrewJob.Go ? "Where you sent them" : $"Checking {at}",
            CrewDoing.Walking => c.ToSpot && c.Outside ? "Walking to your spot" : c.Job switch
            {
                CrewJob.Eat => "Off to a meal", CrewJob.Rest => "Off to rest", CrewJob.Use => "Off for some time of their own", CrewJob.Shelter => "Off to shelter",
                CrewJob.Build => $"Off to build {job}", CrewJob.Operate => $"Off to run {job}", CrewJob.Repair => $"Off to repair {job}", CrewJob.Tend => $"Off to tend {job}", CrewJob.Patch => $"Off to patch {job}",
                _ => $"Walking to {at}",
            },
            _ => c.Sick ? "In bed, sick" : !double.IsNaN(c.BadDayEndS) ? "Downed tools for the day" : c.Child ? "Playing" : Idle(c) ? "Nothing to do" : "Taking a break",
        };
    }

    /// <summary>"Outside, until lunch 12:00", "Main Hab, 64% done".</summary>
    static string WhereWords(ColonySnapshot s, CrewMemberSnap c, IReadOnlyDictionary<string, BuildingSnap> byId)
    {
        string place = c.Outside || c.Riding ? "Outside" : byId.TryGetValue(c.AtId, out var b) ? b.Name : "Indoors";
        if (c.Doing == CrewDoing.Building && byId.TryGetValue(c.AtId, out var site) && site.Work is { } w) return string.Format(Inv, "{0}, {1:0}% done", place, Math.Floor(w.Done * 100));
        if (!double.IsNaN(c.BadDayEndS)) return $"{place}, until {SolClock(s, c.BadDayEndS / s.SolS)}";
        double In(double h) => double.IsNaN(h) ? 99 : ((h - s.LocalHour) % 24 + 24) % 24;
        double meal = In(c.NextMealH), bed = In(c.BedH);
        if (meal > 24 && bed > 24) return place;
        double h2 = meal <= bed || c.Doing == CrewDoing.Sleeping ? c.NextMealH : c.BedH;
        if (double.IsNaN(h2)) return place;
        string next = (h2 == c.NextMealH ? Cards.MealName((c.NextMealH - c.ShiftH + 24) % 24) : "bed") + " " + Cards.Clock(h2);
        return $"{place}, {(c.Job is CrewJob.None or CrewJob.Use or CrewJob.Eat || c.Doing == CrewDoing.Sleeping ? "" : "until ")}{next}";
    }
}

using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>What somebody is at, for the Crew tab: everyone is in exactly one of these.</summary>
public enum CrewGroup : byte { Working, Outside, Eating, FreeTime, Asleep, Children }

/// <summary>How somebody is doing, the worst first: in danger, unhappy or short of something, getting by, content.</summary>
public enum CrewMark : byte { Danger, Unhappy, GettingBy, Content }

/// <summary>One living colonist on the Crew tab, in numbers only: a thousand of these cost nothing, the words are made for those on the screen.</summary>
public readonly record struct Soul(int Index, CrewGroup Group, CrewMark Mark, float Mood, float Worst, bool Outside, bool Free);

/// <summary>The words of one of them. Where: the place and how long, or what is wrong when something is.</summary>
public sealed record SoulWords(string Name, string Doing, string Where, string Mood, string Why, Tone Tone);

/// <summary>The Crew tab's people: who is worst off, what each is at, in the sim's own states and no others.</summary>
public static partial class Deck
{
    /// <summary>Everyone alive, the worst off first.</summary>
    public static List<Soul> People(ColonySnapshot s, GameData data)
    {
        var all = new List<Soul>(s.Colonists.Count);
        foreach (var c in s.Colonists)
        {
            if (!c.Alive) continue;
            double worst = Math.Min(Math.Min(c.O2, c.Warm), Math.Min(c.Water, c.Food));
            var mark = c.O2 < 0.5 || c.Water < 0.25 || c.Food < 0.25 || c.Warm < data.Hale.ChillRedLevel || c.Sick ? CrewMark.Danger
                : c.Water < 0.5 || c.Food < 0.5 || c.Warm < data.Hale.UnwellLevel || c.Feeling <= MoodWord.Low || !double.IsNaN(c.BadDayEndS) ? CrewMark.Unhappy
                : c.Feeling == MoodWord.GettingBy ? CrewMark.GettingBy : CrewMark.Content;
            bool idle = c.Job is CrewJob.None or CrewJob.Use && c.Doing != CrewDoing.Sleeping;
            var group = c.Child ? CrewGroup.Children : c.Outside || c.Doing == CrewDoing.Driving ? CrewGroup.Outside
                : c.Doing == CrewDoing.Sleeping ? CrewGroup.Asleep : c.Job == CrewJob.Eat || c.Doing == CrewDoing.Eating ? CrewGroup.Eating
                : idle || c.Job is CrewJob.Rest or CrewJob.Shelter ? CrewGroup.FreeTime : CrewGroup.Working;
            all.Add(new Soul(c.Index, group, mark, (float)c.Mood, (float)worst, c.Outside, c.Job == CrewJob.None && c.Doing == CrewDoing.Indoors && !c.Child && !c.Sick && double.IsNaN(c.BadDayEndS)));
        }
        all.Sort((a, b) => a.Mark != b.Mark ? a.Mark.CompareTo(b.Mark) : a.Mark == CrewMark.Danger && a.Worst != b.Worst ? a.Worst.CompareTo(b.Worst)
            : a.Mood != b.Mood ? a.Mood.CompareTo(b.Mood) : a.Index.CompareTo(b.Index));
        return all;
    }

    public static string GroupName(CrewGroup g) => g switch { CrewGroup.FreeTime => "Free time", _ => g.ToString() };

    public static Tone MarkTone(CrewMark m) => m switch { CrewMark.Danger => Tone.Critical, CrewMark.Unhappy => Tone.Notice, CrewMark.GettingBy => Tone.Calm, _ => Tone.Good };

    /// <summary>One of them in words.</summary>
    public static SoulWords Words(ColonySnapshot s, GameData data, Soul p, IReadOnlyDictionary<string, BuildingSnap> byId)
    {
        var c = s.Colonists[p.Index];
        string why = p.Mark > CrewMark.Unhappy ? "" : Wrong(s, data, c);
        string mood = MoodName(c.Feeling);
        return new SoulWords(c.Name, DoingWords(s, c, byId), WhereWords(s, c, byId), mood, why, MarkTone(p.Mark));
    }

    /// <summary>What is wrong with them, the worst of it: what they go short of, a bad day, else what pulls their mood down.</summary>
    static string Wrong(ColonySnapshot s, GameData data, CrewMemberSnap c)
    {
        if (c.O2 < 0.5) return "Short of air";
        if (c.Water < 0.5) return c.Water < 0.25 ? "Dying of thirst" : "Thirsty";
        if (c.Food < 0.5) return c.Food < 0.25 ? "Starving" : "Hungry";
        if (c.Warm < data.Hale.UnwellLevel) return !double.IsNaN(c.HomeK) && c.HomeK > data.Crew.Need("hot_harm_k") ? "Too hot" : "Freezing";
        if (c.Sick) return "Radiation sickness";
        string mind = Cap(MoodReasons(s, c, 1));
        if (!double.IsNaN(c.BadDayEndS)) return mind.Length > 0 ? "Bad day: " + Low1(mind) : "Having a bad day";
        return mind;
    }

    static string Low1(string s) => s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s[1..];

    static string DoingWords(ColonySnapshot s, CrewMemberSnap c, IReadOnlyDictionary<string, BuildingSnap> byId)
    {
        string The(string? id) => id != null && byId.TryGetValue(id, out var b) ? "the " + Low(b.Name) : "it";
        string at = The(c.AtId), job = The(c.JobFor ?? c.GoalId);
        return c.Doing switch
        {
            CrewDoing.Sleeping => c.Napping ? "Catching up on sleep" : "Asleep",
            CrewDoing.Building => byId.TryGetValue(c.AtId, out var site) && site.Work is { Down: true } ? $"Taking down {at}" : $"Building {at}",
            CrewDoing.Operating => $"Running {at}",
            CrewDoing.Repairing => $"Repairing {at}",
            CrewDoing.Tending => $"Tending {at}",
            CrewDoing.Cleaning => $"Cleaning {at}",
            CrewDoing.Patching => $"Patching {at}",
            CrewDoing.Hauling => c.CarryKg > 0 ? $"Hauling a load to {job}" : $"Fetching a load for {job}",
            CrewDoing.FetchingSpares => $"Fetching spares for {job}",
            CrewDoing.Eating => "Eating",
            CrewDoing.Washing => "Having a wash",
            CrewDoing.Exercising => "Working out",
            CrewDoing.Meeting => "With the others",
            CrewDoing.Sheltering => "Sheltering from the flare",
            CrewDoing.Resting => "Resting",
            CrewDoing.Driving => VehicleOf(s, c) is { } ride ? $"Aboard the {Low(ride.Name)}" : "Aboard a rover",
            CrewDoing.WaitingLock => c.Outside ? "Coming in through the airlock" : "Going out through the airlock",
            CrewDoing.Chore => c.SurveyShare >= 0 ? "Surveying for ice" : c.Job == CrewJob.Patch ? "Fetching a patch kit" : c.Job == CrewJob.Go ? "Where you sent them" : $"Checking {at}",
            CrewDoing.Walking => c.ToSpot && c.Outside ? "Walking to your spot" : c.Job switch
            {
                CrewJob.Eat => "Off to a meal", CrewJob.Rest => "Off to rest", CrewJob.Use => "Off for some time of their own", CrewJob.Shelter => "Off to shelter",
                CrewJob.Build => $"Off to build {job}", CrewJob.Operate => $"Off to run {job}", CrewJob.Repair => $"Off to repair {job}", CrewJob.Tend => $"Off to tend {job}", CrewJob.Patch => $"Off to patch {job}",
                _ => $"Walking to {at}",
            },
            _ => c.Sick ? "In bed, sick" : !double.IsNaN(c.BadDayEndS) ? "Downed tools for the day" : c.Child ? "Playing" : "Taking a break",
        };
    }

    /// <summary>"Outside, until lunch 12:00", "Main Hab, 64% done".</summary>
    static string WhereWords(ColonySnapshot s, CrewMemberSnap c, IReadOnlyDictionary<string, BuildingSnap> byId)
    {
        string place = c.Outside || c.Doing == CrewDoing.Driving ? "Outside" : byId.TryGetValue(c.AtId, out var b) ? b.Name : "Indoors";
        if (c.Doing == CrewDoing.Building && byId.TryGetValue(c.AtId, out var site) && site.Work is { } w) return string.Format(Inv, "{0}, {1:0}% done", place, Math.Floor((w.Down ? w.Done : w.Built) * 100));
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

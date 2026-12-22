using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>How the crew feel, in plain words: a colonist's mood and what is behind it, the colony's mood and its biggest cause. An unhappy
/// colonist is a notice at most, never an alarm.</summary>
public static partial class Deck
{
    /// <summary>A pull smaller than this gets no word (people.json say_from: the sim counts by the same line).</summary>
    const double SayFrom = 0.015;

    public static string MoodName(MoodWord w) => w switch
    {
        MoodWord.Happy => "In high spirits", MoodWord.Content => "Content", MoodWord.GettingBy => "Getting by", MoodWord.Low => "Low", _ => "Fed up",
    };

    static Tone MoodTone(MoodWord w) => w switch { MoodWord.Happy or MoodWord.Content => Tone.Good, MoodWord.GettingBy => Tone.Calm, _ => Tone.Notice };

    /// <summary>What pulls somebody down, as they would say it.</summary>
    static string Grumble(ColonySnapshot s, MoodTerm t) => t switch
    {
        MoodTerm.Food => "hungry", MoodTerm.Water => "thirsty", MoodTerm.Rest => "short of sleep", MoodTerm.NoBunk => "no bunk of their own", MoodTerm.Crowded or MoodTerm.Comfort => "a cramped home",
        MoodTerm.ColdHome => "a cold home", MoodTerm.Company => "nobody to talk to", MoodTerm.Clean => "nothing but wipes to wash with",
        MoodTerm.Storm => "shut in by the dust storm", MoodTerm.Danger => "afraid: the air or the cold is getting to them", MoodTerm.Nature => "misses Earth",
        MoodTerm.Grief => s.Colonists.Where(c => c.Death != null).MaxBy(c => c.Death!.Sol) is { } lost ? $"grieving for {lost.Name}" : "grieving",
        _ => "",
    };

    /// <summary>What lifts them.</summary>
    static string Cheer(MoodTerm t) => t switch
    {
        MoodTerm.Food => "well fed", MoodTerm.Water => "water to spare", MoodTerm.Rest => "well rested", MoodTerm.Comfort => "a comfortable home", MoodTerm.Company => "good company", MoodTerm.Clean => "clean",
        MoodTerm.FreshFood => "fresh food", MoodTerm.Goal => "a goal met", MoodTerm.Nature => "a sunny nature", _ => "",
    };

    /// <summary>The top reasons for a mood, the way it leans first: a low one names what is wrong, a good one what is right.</summary>
    static string MoodReasons(ColonySnapshot s, CrewMemberSnap c, int most)
    {
        var pulls = c.Pulls.Select((x, k) => (X: (double)x, Term: (MoodTerm)k)).ToList();
        var down = pulls.Where(p => p.X <= -SayFrom).OrderBy(p => p.X).Select(p => Grumble(s, p.Term));
        var up = pulls.Where(p => p.X >= SayFrom).OrderByDescending(p => p.X).Select(p => Cheer(p.Term));
        var say = (c.Feeling >= MoodWord.Content ? up : down).Where(w => w.Length > 0).Take(most).ToList();
        return string.Join(", ", say);
    }

    /// <summary>"Fed up: no bunk of their own, nobody to talk to".</summary>
    public static string MoodLine(ColonySnapshot s, CrewMemberSnap c) => MoodReasons(s, c, 3) is { Length: > 0 } why ? $"{MoodName(c.Feeling)}: {why}" : MoodName(c.Feeling);

    /// <summary>The colonist card's column: the mood, where it is heading, who they are, and every pull on it worth a word.</summary>
    static DeckColumn MoodColumn(ColonySnapshot s, CrewMemberSnap c)
    {
        double gap = c.MoodTo - c.Mood;
        string way = gap > 0.03 ? ", picking up" : gap < -0.03 ? ", sinking" : "";
        string speed = string.Format(Inv, "They build and research at {0:0}% speed. ", c.BuildSpeed * 100)
            + (c.WorkSpeed < 1 - 1e-9 ? "Tired as well: the slower of the two counts, not both. " : "") + "Repairs and life support never slow down for a mood";
        var rows = new List<DeckRow>
        {
            new(MoodLine(s, c), "", MoodTone(c.Feeling), speed),
            new("Mood", string.Format(Inv, "{0:0}%{1}", c.Mood * 100, way), MoodTone(c.Feeling), string.Format(Inv, "Heading for {0:0}% as things stand: a mood takes about a week to follow. ", c.MoodTo * 100) + speed),
            new("Builds, researches", string.Format(Inv, "{0:0}% speed", c.BuildSpeed * 100), c.BuildSpeed < 0.9 ? Tone.Notice : Tone.Calm, speed),
        };
        foreach (var (label, says) in c.Traits) rows.Add(new DeckRow(label, "", Tone.Calm, says));
        foreach (var (x, k) in c.Pulls.Select((x, k) => ((double)x, k)).Where(p => Math.Abs(p.Item1) >= SayFrom).OrderByDescending(p => Math.Abs(p.Item1)).Take(5))
            rows.Add(new DeckRow(Cap(x < 0 ? Grumble(s, (MoodTerm)k) : Cheer((MoodTerm)k)), string.Format(Inv, "{0}{1:0}", x < 0 ? "−" : "+", Math.Abs(x) * 100), x < 0 ? Tone.Notice : Tone.Calm, "What it adds to where their mood is heading, in points of a hundred"));
        return new DeckColumn("MOOD", rows);
    }

    /// <summary>The colony's biggest grumble, with how many share it.</summary>
    static string ColonyCause(ColonySnapshot s) => s.Crew.MoodCause == MoodTerm.Count || s.Crew.MoodCauseN == 0 ? ""
        : $"{Grumble(s, s.Crew.MoodCause)} ({(s.Crew.MoodCauseN == s.Crew.Alive ? "everyone" : $"{s.Crew.MoodCauseN} of {s.Crew.Alive}")})";

    /// <summary>The colony's one mood line: "Content; on their minds: a cramped home (5 of 8)".</summary>
    static DeckRow ColonyMoodRow(ColonySnapshot s) => new("Mood", ColonyCause(s) is { Length: > 0 } why ? $"{MoodName(s.Crew.Feeling)}: {why}" : MoodName(s.Crew.Feeling), MoodTone(s.Crew.Feeling),
        string.Format(Inv, "The mean of everyone's mood, {0:0}%, and what pulls most of them down. {1} low or fed up. A mood changes how fast they build and research, nothing else", s.Crew.Mood * 100, s.Crew.LowMoods));

    /// <summary>The colony's mood in what needs you: only once a good share of the crew is low, and a notice at most.</summary>
    static IEnumerable<Need> MoodNeeds(ColonySnapshot s, GameData data)
    {
        if (s.Crew.Alive == 0 || s.Crew.LowMoods < Math.Max(1, data.People.Num("colony_low_share") * s.Crew.Alive)) yield break;
        string why = ColonyCause(s);
        yield return new Need($"{Plural(s.Crew.LowMoods, "colonist")} low", (why.Length > 0 ? why + ". " : "") + "They build and research slower; repairs and life support go on as ever", Tone.Notice, "crew", null);
    }
}

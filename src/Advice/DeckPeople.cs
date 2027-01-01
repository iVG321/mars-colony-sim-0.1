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
    static string Grumble(ColonySnapshot s, MoodTerm t, double landed = 0) => t switch
    {
        MoodTerm.Food => "hungry", MoodTerm.Water => "thirsty", MoodTerm.Rest => "tired", MoodTerm.NoBunk => "no bunk of their own", MoodTerm.Crowded or MoodTerm.Comfort => "a cramped home",
        MoodTerm.ColdHome => "a cold home", MoodTerm.ShutIn => "walls outside every window", MoodTerm.Company => "nobody to talk to", MoodTerm.Clean => "nothing but wipes to wash with",
        MoodTerm.Storm => "shut in by the dust storm", MoodTerm.Ration => "small meals", MoodTerm.Danger => "afraid: the air or the cold is getting to them", MoodTerm.Nature => "misses Earth", MoodTerm.Home => s.Link is { TextsOnly: true } ? "only text messages from home" : "no word from home",
        MoodTerm.Grief => s.Colonists.Where(c => c.Death != null && c.Death.Sol >= landed).MaxBy(c => c.Death!.Sol) is { } lost ? $"grieving for {lost.Name}" : "grieving",
        _ => "",
    };

    /// <summary>What lifts them.</summary>
    static string Cheer(MoodTerm t) => t switch
    {
        MoodTerm.Home => "video letters from home",
        MoodTerm.Food => "well fed", MoodTerm.Water => "water to spare", MoodTerm.Rest => "well rested", MoodTerm.Comfort => "a comfortable home", MoodTerm.Company => "good company", MoodTerm.Clean => "clean",
        MoodTerm.FreshFood => "fresh food", MoodTerm.Goal => "a goal met", MoodTerm.Exercise => "a good workout", MoodTerm.Nature => "a sunny nature", MoodTerm.Birth => "a baby born", MoodTerm.Ration => "big meals", MoodTerm.Nice => "nice things in the rooms", _ => "",
    };

    /// <summary>The top reasons for a mood, the way it leans first: a low one names what is wrong, a good one what is right.</summary>
    internal static string MoodReasons(ColonySnapshot s, CrewMemberSnap c, int most)
    {
        var pulls = c.Pulls.Select((x, k) => (X: (double)x, Term: (MoodTerm)k)).ToList();
        var down = pulls.Where(p => p.X <= -SayFrom).OrderBy(p => p.X).Select(p => Grumble(s, p.Term, c.LandedSol));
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
            new(MoodName(c.Feeling) + way, string.Format(Inv, "{0:0}%", c.Mood * 100), MoodTone(c.Feeling), string.Format(Inv, "Heading for {0:0}% as things stand: a mood takes a few sols to follow. ", c.MoodTo * 100) + speed) { Bar = Math.Clamp(c.Mood, 0, 1), Meter = Meter.Level },
        };
        rows.InsertRange(1, BadDayRows(s, c));
        if (!double.IsNaN(c.DueSol)) rows.Insert(1, new DeckRow("Expecting", "due " + SolClock(s, c.DueSol), Tone.Good, "They work as before. The colony keeps a bunk for the baby from some sols ahead"));
        foreach (var (x, k) in c.Pulls.Select((x, k) => ((double)x, k)).Where(p => Math.Abs(p.Item1) >= SayFrom).OrderByDescending(p => Math.Abs(p.Item1)).Take(4))
            rows.Add(new DeckRow(Cap(x < 0 ? Grumble(s, (MoodTerm)k, c.LandedSol) : Cheer((MoodTerm)k)), string.Format(Inv, "{0}{1:0}", x < 0 ? "−" : "+", Math.Abs(x) * 100), x < 0 ? Tone.Notice : Tone.Calm, "What it adds to where their mood is heading, in points of a hundred"));
        return new DeckColumn("MOOD", rows);
    }

    /// <summary>The colony's biggest grumble, with how many share it.</summary>
    static string ColonyCause(ColonySnapshot s) => s.Crew.MoodCause == MoodTerm.Count || s.Crew.MoodCauseN == 0 ? ""
        : $"{Grumble(s, s.Crew.MoodCause)} ({(s.Crew.MoodCauseN == s.Crew.Alive ? "everyone" : $"{s.Crew.MoodCauseN} of {s.Crew.Alive}")})";

    /// <summary>The colony's one mood line: "Content; on their minds: a cramped home (5 of 8)".</summary>
    static DeckRow ColonyMoodRow(ColonySnapshot s) => new("Mood", ColonyCause(s) is { Length: > 0 } why ? $"{MoodName(s.Crew.Feeling)}: {why}" : MoodName(s.Crew.Feeling), MoodTone(s.Crew.Feeling),
        string.Format(Inv, "The mean of everyone's mood, {0:0}%, and what pulls most of them down. {1} low or fed up, {2} near a bad day, {3} bad days so far. A mood changes how fast they build and research, nothing else", s.Crew.Mood * 100, s.Crew.LowMoods, s.Colonists.Count(c => c.Alive && !double.IsNaN(c.BadDayInSols)), s.Crew.BadDays));

    /// <summary>Somebody's bad day on the card: on now, or coming.</summary>
    static IEnumerable<DeckRow> BadDayRows(ColonySnapshot s, CrewMemberSnap c)
    {
        if (!double.IsNaN(c.BadDayEndS))
            yield return new DeckRow("A bad day", "until " + SolClock(s, c.BadDayEndS / s.SolS), Tone.Notice, "They downed tools and went home. They eat, sleep and see people, and go back to work a little better for it. Life support repairs and your orders still come first");
        else if (!double.IsNaN(c.BadDayInSols))
            yield return new DeckRow("A bad day is coming", c.BadDayInSols < 0.1 ? "any hour" : $"in {Sols(c.BadDayInSols)}", Tone.Notice, "Fed up too long, they will down tools for a sol. What lifts their mood back over the line stops it");
    }

    static string AliveWords(CrewSnap c) => c.Alive.ToString(Inv) + (c.Children > 0 ? $" ({c.Children} {(c.Children == 1 ? "child" : "children")})" : "");

    /// <summary>Whether anyone would have a child now, and what is missing if not. Not a word of it before a second crew has landed: the first few
    /// people on Mars have other things to read about. The words fit beside the label in the narrowest console.</summary>
    static DeckRow? BabyRow(ColonySnapshot s) => s.Crew.Alive == 0 || s.Crew.BirthHold == BirthHold.Off || !s.Colonists.Any(c => c.LandedSol > 0) ? null : new DeckRow("Babies", s.Crew.BirthHold switch
        {
            BirthHold.Mood => "crew too low", BirthHold.Share => "enough for now", BirthHold.Bunk => "no spare bunk", BirthHold.Room => "not yet", _ => "room for one",
        }, Tone.Calm, "A couple may have a child while the crew are content, a bunk is spare (crew ships on the way have theirs kept) and the air, food and water would carry one more. " + (s.Crew.BirthWhy.Length > 0 ? Cap(s.Crew.BirthWhy) + ". " : "") + "A child eats, drinks and breathes, and starts to work when grown");

    /// <summary>Babies, in what needs you: somebody expecting, a birth, a child grown up (a few sols each), and a baby due soon with no bunk to come to.</summary>
    static IEnumerable<Need> BirthNeeds(ColonySnapshot s, ForecastSnapshot? f, GameData data, Dictionary<string, StoreSnap> st)
    {
        double say = data.People.Num("birth_say_sols"), ahead = data.People.Num("gestation_days") * 86400 / s.SolS;
        if (s.Crew.BabyBunksShort > 0 && s.Colonists.Where(c => c.Alive && !double.IsNaN(c.DueSol)).MinBy(c => c.DueSol) is { } next)
            yield return HomeOffer(s, f, data, st, livesHang: false).On(new Need(string.Format(Inv, "{0} expects a baby sol {1:0}", next.Name, next.DueSol),
                "no free bunk for it: born without one, it lives crowded and low", Tone.Notice, "crew", null));
        foreach (var c in s.Colonists.Where(c => c.Alive))
        {
            if (!double.IsNaN(c.DueSol) && s.Sol - (c.DueSol - ahead) <= say)
                yield return new Need($"{c.Name} is expecting", string.Format(Inv, "a baby due sol {0:0}: one more to house, feed and breathe for", c.DueSol), Tone.Good, "crew", null);
            else if (!double.IsNaN(c.BornSol) && s.Sol - c.BornSol <= say)
                yield return new Need($"{c.Name} was born", string.Format(Inv, "a child of Mars. They eat, drink and breathe like the rest, and join the work sol {0:0}", c.GrownSol), Tone.Good, "crew", null);
            else if (!double.IsNaN(c.GrownSol) && !c.Child && s.Sol - c.GrownSol <= say)
                yield return new Need($"{c.Name} has grown up", "they work with the rest from now on", Tone.Good, "crew", null);
        }
    }

    /// <summary>The colony's mood in what needs you, a notice at most: a bad day on or coming, by name and why; else once a good share of the crew
    /// is low.</summary>
    static IEnumerable<Need> MoodNeeds(ColonySnapshot s, GameData data)
    {
        var bad = s.Colonists.Where(c => c.Alive && !double.IsNaN(c.BadDayEndS)).ToList();
        var near = s.Colonists.Where(c => c.Alive && !double.IsNaN(c.BadDayInSols)).OrderBy(c => c.BadDayInSols).ToList();
        if (near.Count > 0)
            yield return new Need(near.Count == 1 ? $"{near[0].Name} is close to a bad day" : $"{near.Count} are close to a bad day",
                MoodReasons(s, near[0], 2) + ". Fed up too long, they down tools for a sol", Tone.Notice, "crew", null);
        else if (bad.Count > 0)
            yield return new Need(bad.Count == 1 ? $"{bad[0].Name} is having a bad day" : $"{bad.Count} are having a bad day",
                MoodReasons(s, bad[0], 2) + $". Back at work {SolClock(s, bad[0].BadDayEndS / s.SolS)}; life support repairs still come first", Tone.Notice, "crew", null);
        else if (s.Crew.Alive > 0 && !(s.Crew.MoodCause == MoodTerm.Rest && s.Colonists.Any(c => c.Alive && HoursUp(c))) && s.Crew.LowMoods >= Math.Max(1, data.People.Num("colony_low_share") * s.Crew.Alive))
            yield return new Need($"{Plural(s.Crew.LowMoods, "colonist")} low", (ColonyCause(s) is { Length: > 0 } why ? why + ". " : "") + "They build and research slower; repairs and life support go on as ever", Tone.Notice, "crew", null);
    }
}

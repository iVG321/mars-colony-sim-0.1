using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>HALE-9's report of one sol, made at 22:00 and then left as it is. Lines: four at most, a dull sol one. Worry: which of them is the worry, or -1,
/// and Row the row of what needs you it speaks for, whose button it carries.</summary>
public sealed record EveningReport(int Day, string Note, string Title, IReadOnlyList<string> Lines, int Worry, Need? Row)
{
    /// <summary>It is about somebody who died.</summary>
    public bool Lost { get; init; }
}

/// <summary>What the report compares with: the stores and the mood as they were the evening before.</summary>
public sealed record EveningMarks(double Sol, IReadOnlyDictionary<string, double> Kg, double Mood);

/// <summary>
/// The evening report (words and levers: data/evening.json). What happened comes from the colony's own log, so a game loaded at noon still knows its
/// morning and nothing is watched or kept during the sol. The sol's number picks the line out of a list longer than a week: no line comes back
/// within one, and nobody has to remember which were said. Made once a sol, so what it costs does not matter at any size.
/// </summary>
public static partial class Deck
{
    /// <summary>It is evening: from the report's hour until the morning it leaves at.</summary>
    public static bool IsEvening(ColonySnapshot s, GameData data) => HoursSinceReport(s, data) < Hour24(data.Evening.TillHour - data.Evening.Hour);
    /// <summary>Later than any report may stand.</summary>
    public static bool EveningOver(ColonySnapshot s, GameData data) => HoursSinceReport(s, data) >= Hour24(data.Evening.LateHour - data.Evening.Hour);
    static double HoursSinceReport(ColonySnapshot s, GameData data) => Hour24(s.LocalHour - data.Evening.Hour);

    /// <summary>The sol whose evening this is (past midnight still the one before).</summary>
    public static int EveningDay(ColonySnapshot s, GameData data) => SolDay(s, s.Sol - HoursSinceReport(s, data) / 24.0);

    public static EveningMarks EveningNow(ColonySnapshot s, GameData data)
        => new(s.Sol, data.Evening.Up.ToDictionary(r => r, r => s.Stores.Where(x => x.Resource == r).Sum(x => x.Level), StringComparer.Ordinal), s.Crew.Mood);

    /// <summary>What a row is about, where the report has to know: somebody who died, and something in the sky that is over.</summary>
    const string LostKey = "lost", OverKey = "over";

    /// <summary>There is something that cannot wait for a report: it is happening this minute, or it is red. That somebody died is red too, but nothing
    /// can be done about it any more: the report is where he says so.</summary>
    public static bool Urgent(Voice v) => v.Needs.Any(n => (n.Tone >= Tone.Critical || n.Now) && n.Key != LostKey);

    /// <summary>The same row of what needs you, a moment later (its words move with its clock).</summary>
    public static bool SameRow(Need a, Need b) => a.Cell == b.Cell && a.Key == b.Key && a.Of == b.Of && (a.Of != null || a.Key.Length > 0 || a.Title == b.Title);

    /// <summary>May the report have the card, with this on it? Not over real trouble; over the one trouble it speaks of itself, with the same button, it may.</summary>
    public static bool EveningFits(EveningReport r, Voice v)
        => v.Card.Kind != CardKind.Trouble || !Urgent(v) && v.Card.From is { } on && (on.Key == LostKey ? r.Lost : r.Row != null && SameRow(r.Row, on));

    public static EveningReport Evening(ColonySnapshot s, GameData data, Voice voice, EveningMarks? was)
    {
        var e = data.Evening; var w = e.Words;
        double at = s.Sol - HoursSinceReport(s, data) / 24.0;
        int day = SolDay(s, at);
        string Pick(IReadOnlyList<string> lines) => lines[(day % lines.Count + lines.Count) % lines.Count];

        // this sol's part of the log, newest last
        int from = s.Log.Count;
        while (from > 0 && s.Log[from - 1].Sol > at - 1) from--;
        var today = s.Log.Skip(from).Where(x => x.Sol <= at).ToList();
        bool mourning = s.Colonists.Any(c => c.Death is { } d && at - d.Sol < e.MournSols);

        var lines = new List<string>(4);
        Need? row = null;   // the worry
        var sky = Flat(voice.Needs).FirstOrDefault(n => n.Event && n.Key != OverKey);   // a storm or a flare, coming or on: no quiet sol
        void Say(string line, params (string Key, string Value)[] fill)
        {
            foreach (var (k, v) in fill) if (v.Length > 0) line = line.Replace("{" + char.ToUpperInvariant(k[0]) + k[1..] + "}", char.ToUpperInvariant(v[0]) + v[1..]);
            line = Said(line, fill);
            lines.Add(char.ToUpperInvariant(line[0]) + line[1..]);   // a building's name may stand first
        }
        string People(int n) => n == 1 ? w["person"] : Said(w["people"], ("n", n.ToString(Inv)));

        // somebody, and what they did
        bool plain = false, small = false;
        foreach (var k in e.Events)
        {
            if (Happened(k) is not { } fill) continue;
            Say(Pick(k.Lines), fill);
            (plain, small) = (k.Plain, k.Small);
            break;
        }

        // the worry: what the card speaks of if that is trouble, else the first thing on the list that is more than an offer
        row = voice.Card.Kind == CardKind.Trouble && voice.Card.From?.Key != LostKey ? voice.Card.From : voice.Needs.FirstOrDefault(n => n.Key != LostKey && n.Tone >= Tone.Warning && !n.Event && (Pressable(n) || n.Who.Count > 0 || n.BuildingId != null));

        bool dull = sky == null && (lines.Count == 0 || small) && row == null && !today.Any(x => x.Kind is not (LogKind.Cargo or LogKind.Founded or LogKind.FlareWarned or LogKind.Tended or LogKind.Cleaned or LogKind.Drove));
        if (dull) lines.Clear();
        if (dull && mourning) Say(Pick(e.After));
        if (!plain && !mourning)
        {
            // one good thing: something that happened, else a different one each time of what is true tonight
            var good = e.Good.Select(k => (K: k, Fill: Happened(k))).Where(x => x.Fill != null).ToList();
            if (dull && good.All(x => !IsNews(x.K))) Say(Pick(e.Dull));
            else if (good.Count > 0)
            {
                dull = false;
                var one = good.FirstOrDefault(x => x.K.When.Any(a => a.StartsWith("log:", StringComparison.Ordinal)));
                if (one.K == null) one = good[(day % good.Count + good.Count) % good.Count];
                Say(Pick(one.K.Lines), one.Fill!);
            }
        }

        int worry = -1;
        if (row != null) { worry = lines.Count; Say(Pick(row.Who.Count > 0 || row.Doom || mourning ? e.WorryPeople : e.Worry), ("row", row.Title.TrimEnd('.'))); }

        if (!dull && !plain)
            foreach (var k in e.Next)
                if (Happened(k) is { } fill) { Say(Pick(k.Lines), fill); break; }

        string title = Said(w["title"], ("sol", day.ToString(Inv)), ("time", string.Format(Inv, "{0:00}:{1:00}", Math.Floor(e.Hour), Math.Floor(e.Hour % 1 * 60))));
        return new EveningReport(day, w["note"], title, lines, worry, row) { Lost = today.Any(x => x.Kind == LogKind.Death) };

        // the store that rose, or a log line: not merely a state of things
        static bool IsNews(EveningLines k) => k.When.Any(a => a.StartsWith("log:", StringComparison.Ordinal) || a == "up_two");

        // is it true tonight? then with what the line is filled in
        (string, string)[]? Happened(EveningLines k)
        {
            foreach (var a in k.When)
                if ((a.StartsWith("log:", StringComparison.Ordinal) ? FromLog(a[4..]) : Fact(a)) is { } fill) return fill;
            return null;
        }

        (string, string)[]? FromLog(string kind)
        {
            for (int i = today.Count - 1; i >= 0; i--)
            {
                var x = today[i];
                if (x.Kind.ToString() != kind) continue;
                switch (x.Kind)
                {
                    case LogKind.Death:
                        var gone = today.Where(d => d.Kind == LogKind.Death).Select(d => d.What).ToList();
                        return new[] { ("who", gone.Count <= 3 ? And(gone) : People(gone.Count)) };
                    case LogKind.Birth: return new[] { ("what", FirstName(x.What)) };
                    case LogKind.Landed:
                        var new1 = s.Colonists.FirstOrDefault(c => c.Alive && Math.Abs(c.LandedSol - x.Sol) < 0.05);
                        if (new1 == null) continue;
                        return new[] { ("who", Called(s, new1)), ("people", People(x.N)) };
                    case LogKind.Goal: return new[] { ("what", x.What), ("pay", s.Earth?.Money(x.N) ?? "") };
                    case LogKind.Built or LogKind.Repaired or LogKind.Patched or LogKind.Tended or LogKind.Cleaned or LogKind.Drove or LogKind.Found or LogKind.SiteHome or LogKind.Researched or LogKind.Experiment:
                        // somebody did it: their name or nothing (an older save's log does not know them)
                        if (x.N < 1 || x.N > s.Colonists.Count || !s.Colonists[x.N - 1].Alive) continue;
                        int nth = x.Kind == LogKind.Built ? s.Buildings.Count(b => b.Work == null && b.Name.StartsWith(x.What, StringComparison.Ordinal)) : 1;
                        return new[] { ("who", Called(s, s.Colonists[x.N - 1])), ("what", x.What), ("the", e.Things.TryGetValue(x.What, out var called) ? called
                            : x.Kind != LogKind.Built && s.Buildings.Count(b => b.Work == null && b.Name == x.What) > 1 ? Said(w["one_of"], ("what", Low(x.What))) : nth > 1 ? Said(w["number"], ("what", Low(x.What)), ("n", nth.ToString(Inv))) : "the " + Low(x.What)) };
                    default: return new[] { ("what", x.What) };
                }
            }
            return null;
        }

        (string, string)[]? Fact(string a)
        {
            switch (a)
            {
                case "bad_day": return s.Colonists.FirstOrDefault(c => c.Alive && !double.IsNaN(c.BadDayEndS)) is { } low ? new[] { ("who", Called(s, low)) } : null;
                case "up_two" or "up_one":
                    var up = Risen();
                    return a == "up_two" ? up.Count > 1 ? new[] { ("a", up[0]), ("b", up[1]) } : null : up.Count > 0 ? new[] { ("a", up[0]) } : null;
                case "battery": return row is not { Of: "power" } && row is not { Cell: "battery" } && s.BatteryCapacityJ > 0 && s.BatteryFrac >= e.BatteryFull ? new[] { ("n", Math.Floor(s.BatteryFrac * 100).ToString("0", Inv)) } : null;
                case "content": return s.Crew.Feeling >= MoodWord.Content && s.Crew.LowMoods == 0 ? new[] { ("n", s.Crew.Alive.ToString(Inv)) } : null;
                case "all_in": return s.Colonists.All(c => !c.Alive || !c.Outside) && s.Crew.Alive > 1 ? new[] { ("n", s.Crew.Alive.ToString(Inv)) } : null;
                case "all_runs": return s.PartsBroken == 0 && s.RepairsOpen == 0 ? new[] { ("n", s.Crew.Alive.ToString(Inv)) } : null;
                case "ship":
                    var ship = s.Earth?.Ships.Where(x => x.State == ShipState.Flying && x.Seats > 0 && x.LandSol - s.Sol <= e.ShipWithinSols).MinBy(x => x.LandSol);
                    if (ship == null) return null;
                    int off = SolDay(s, ship.LandSol) - day;
                    return new[] { ("ship", "the " + Low(ship.Label)), ("people", People(ship.Seats)), ("when", w[off <= 0 ? "today" : off == 1 ? "tomorrow" : "later"]) };
                case "sky": return sky == null || row != null && (row.Event || row.Under.Any(u => u.Event)) ? null : new[] { ("row", sky.Title) };
                case "goal": return today.All(x => x.Kind != LogKind.Goal) && day % e.GoalEverySols != 0 ? null : (voice.Goals.FirstOrDefault(g => g.Goal.Id == voice.Card.GoalId) ?? voice.Goals.Where(g => g.Step != GoalStep.Later).MinBy(g => g.Step)) is { } goal ? new[] { ("goal", goal.Goal.Label) } : null;
                default: return null;
            }
        }

        // what there is more of than the evening before (nothing to compare with in the first hours after a load)
        List<string> Risen()
        {
            var up = new List<string>();
            if (was == null || at - was.Sol < 0.5) return up;
            foreach (var r in e.Up)
            {
                double then = was.Kg.GetValueOrDefault(r), now = s.Stores.Where(x => x.Resource == r).Sum(x => x.Level);
                if (now - then >= Math.Max(e.UpLeastKg, e.UpLeastShare * then)) up.Add(s.Labels.TryGetValue(r, out var l) ? l.Word : r);
            }
            if (s.Crew.Mood - was.Mood >= e.UpLeastMood) up.Insert(Math.Min(1, up.Count), w["morale"]);
            return up;
        }
    }
}

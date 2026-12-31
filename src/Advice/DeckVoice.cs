using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>All of HALE-9 from one look at the colony: the rows of what needs you, his one card, and every open goal as it stands (the first of
/// Now is what the card and the first row speak of, when nothing is wrong).</summary>
public sealed record Voice(IReadOnlyList<Need> Needs, OneCard Card, IReadOnlyList<GoalNow> Goals)
{
    /// <summary>The rows with those in them the player cleared or has heard: the alarms on the strip go on.</summary>
    public IReadOnlyList<Need> All { get; init; } = Needs;
    /// <summary>Orders that can still be taken back: rows of his list, nothing that needs the player.</summary>
    public IReadOnlyList<Need> Bought { get; init; } = Array.Empty<Need>();
}

/// <summary>What the card is about: real trouble, a goal just paid, the current goal, some other thing to do, or nothing at all.</summary>
public enum CardKind : byte { Trouble, News, Goal, Todo, Calm }

/// <summary>
/// The one card. State: a word over it ("Now", "Trouble", "Next"). Title: the thing. Left and Right: its measure in words with a Bar (0 to 1) under
/// them. Why: a line or two. Aside: what he cannot keep to himself. Verb and Press: the one button. Who: the people it is about, a click goes to the
/// next. After: the quiet line under it. More: how many smaller things wait in the list. Folded: nothing to say and nothing to press, one line.
/// </summary>
public sealed record OneCard(CardKind Kind, Tone Tone, string State, string Title)
{
    public string Left { get; init; } = "";
    public string Right { get; init; } = "";
    public double? Bar { get; init; }
    public string Why { get; init; } = "";
    public string Aside { get; init; } = "";
    public string? Verb { get; init; }
    public string? Press { get; init; }
    public string? BuildingId { get; init; }
    public IReadOnlyList<string> Who { get; init; } = Array.Empty<string>();
    public string? ShowVerb { get; init; }
    public string After { get; init; } = "";
    public int More { get; init; }
    public string MoreWords { get; init; } = "";
    public bool Folded { get; init; }
    /// <summary>The row of what needs you it speaks for (null: a goal nobody has to do a thing about, news, or calm), and the goal it is about.</summary>
    public Need? From { get; init; }
    public string? GoalId { get; init; }
}

/// <summary>What the card says (words: data/hale.json). One thing at a time, the most pressing one: real trouble, then a goal just paid, then the
/// first thing to do (the current goal, when nothing is wrong), then a storm or a flare, then the goal that is under way or only wants time, else one calm line.</summary>
public static partial class Deck
{
    static OneCard CardOf(ColonySnapshot s, ForecastSnapshot? f, GameData data, IReadOnlyList<Need> needs, GoalBoard board)
    {
        var w = data.Hale.Card;
        string after = board.Then is { } then ? Said(w["then"], ("goal", then.Goal.Label)) : "";
        OneCard Rest(OneCard c)
        {
            int more = needs.Count(n => n.Tone >= Tone.Good && !ReferenceEquals(n, c.From));
            bool small = c.Kind == CardKind.Trouble && !needs.Any(n => n.Tone >= c.Tone && !ReferenceEquals(n, c.From));
            return c with { More = more, MoreWords = more == 0 ? "" : more == 1 ? w[small ? "smaller_one" : "more_one"] : Said(w[small ? "smaller_many" : "more_many"], ("n", more.ToString(Inv))) };
        }

        // of the loudest rows, the first with a button: he speaks of the one the player can act on
        var top = needs.Count > 0 && needs[0].Tone >= Tone.Warning
            ? needs.TakeWhile(n => n.Tone == needs[0].Tone).FirstOrDefault(n => n.Now) ?? needs.TakeWhile(n => n.Tone == needs[0].Tone).FirstOrDefault(n => n.Doom || (n.Press != null || n.Who.Count > 0) && !n.Lift) ?? needs[0] : null;
        if (top != null) return Rest(Trouble(s, f, data, top));

        if (GoalNews(s, data.Hale.NewsSols) is { } met)
            return Rest(new OneCard(CardKind.News, Tone.Good, w["news"], met.Label)
            {
                Left = "+" + s.Earth!.Money(met.Pays), Right = Said(w["to_spend"], ("money", s.Earth.Money(s.Earth.MsHeld))), Bar = 1,
                After = board.Now is { } next ? Said(w["then"], ("goal", next.Goal.Label)) : "", GoalId = board.Now?.Goal.Id,
            });

        // the sky: a storm or a flare is what the player sees out of the window. It has the card when there is nothing to press, and the line under the button when there is
        var sky = needs.FirstOrDefault(n => n.Event || n.Under.Any(u => u.Event));
        if (sky != null) after = sky.Event ? sky.Title : sky.Under.First(u => u.Event).Title;

        // the goal first in what needs you, or another thing to do
        if (needs.FirstOrDefault(n => n.Goal != null && (n.Press != null || sky == null) || Pressable(n)) is { } row)
        {
            if (row.Goal is { } g && board.Now is { } now && now.Goal.Id == g.Id) return Rest(GoalCard(s, data, now, row, after, StepAside(s, data, board, now)));
            return Rest(new OneCard(CardKind.Todo, row.Tone, row.Tone == Tone.Calm && row.Press == "storm:" ? w["going"] : w["notice"], row.Title)
            {
                Why = Brief(row.Detail), Verb = row.Verb, Press = row.Press, BuildingId = row.BuildingId, Who = row.Who, From = row,
                After = sky != null ? after : board.Now is { } cur ? Said(w["goal_is"], ("goal", cur.Goal.Label)) : "", GoalId = board.Now?.Goal.Id,
            });
        }
        if (sky != null)
            return Rest(new OneCard(CardKind.Todo, sky.Tone, w["sky"], sky.Title) { Why = Brief(sky.Detail), BuildingId = sky.BuildingId, Who = sky.Who, From = sky,
                After = board.Now is { } back ? Said(w["goal_is"], ("goal", back.Goal.Label)) : "", GoalId = board.Now?.Goal.Id });
        // a quiet stretch: the goal that time or the machines bring, and how far it is
        // (the goal in front may have been pressed already, a kit on its way down: then what the crew are building, never "nothing going on")
        if ((board.Now is { Step: GoalStep.Going or GoalStep.Wait } at0 ? at0 : board.Open.FirstOrDefault(g => g.Step == GoalStep.Going) ?? board.Open.FirstOrDefault(g => g.Step == GoalStep.Wait)) is { } slow) return Rest(GoalCard(s, data, slow, null, after, ""));

        var calm = data.Hale.Calm;
        return Rest(new OneCard(CardKind.Calm, Tone.Calm, w["calm"], calm[(int)Math.Max(0, Math.Floor(s.Sol)) % calm.Count]) { Folded = true, GoalId = board.Now?.Goal.Id });
    }

    static OneCard GoalCard(ColonySnapshot s, GameData data, GoalNow now, Need? row, string after, string aside)
    {
        var g = now.Goal; var w = data.Hale.Card;
        string voice = Of(g, data);
        // the last of it is a site: how far that is says more than "0 of 1"
        var (have, need) = GoalCount(g, data);
        var site = need - have <= 1 ? s.Buildings.FirstOrDefault(b => b.Id == now.BuildingId)?.Work : null;
        if (site is { Down: true }) site = null;
        return new OneCard(CardKind.Goal, Tone.Good, w[now.Step switch { GoalStep.Going => "going", GoalStep.Wait => "wait", _ => "goal" }], g.Label)
        {
            Left = site != null ? Said(w["built"], ("pct", Math.Floor(site.Done * 100).ToString("0", Inv))) : GoalMeasure(g, data), Right = IsStep(g) ? StepAt(now, data) : "+" + s.Earth!.Money(g.Pays), Bar = site?.Done ?? GoalShare(g, data),
            Why = now.Why.Length > 0 ? Brief(now.Why) : voice, Aside = aside.Length > 0 ? aside : now.Why.Length > 0 && !IsStep(g) ? voice : "",
            Verb = row?.Verb, Press = row?.Press, BuildingId = row?.Press == null ? now.BuildingId : null, After = after, From = row, GoalId = g.Id,
        };
    }

    static OneCard Trouble(ColonySnapshot s, ForecastSnapshot? f, GameData data, Need n)
    {
        var hale = data.Hale; var w = hale.Card;
        bool red = n.Tone == Tone.Critical;
        string left = "", right = ""; double? bar = null;
        string title = n.Title;
        if (n.Of == "power" && s.BatteryCapacityJ > 0)
        {
            (left, bar) = (Said(w["battery"], ("pct", (s.BatteryFrac * 100).ToString("0", Inv))), s.BatteryFrac);
            if (n.Left is { } dead && n.Doom) right = Said(w["left"], ("sols", LeftWords(dead)));
        }
        else if (n.Left is { } sols)
        {
            int day = SolDay(s, s.Sol + sols);
            left = Said(w["left"], ("sols", LeftWords(sols)));
            right = day == CalendarSol(s.Sol, s.LocalHour) ? w["today"] : Said(hale.Ends.GetValueOrDefault(n.Key, w[n.Key == "ship" ? "lands" : "by"]), ("sol", day.ToString(Inv)));
            bar = Math.Clamp(sols / Math.Max(1, data.Hints.AlarmWarningWithinSols), 0, 1);
            if (!n.Doom && hale.Heads.TryGetValue(n.Key, out var head)) title = head;   // the clock under it says when
        }
        if (n.Goal is { } g && !IsStep(g)) right = right.Length > 0 ? right : "+" + s.Earth!.Money(g.Pays);
        string cell = n.Key.Length > 0 && hale.Remarks.ContainsKey(n.Key) ? n.Key : n.Cell;
        return new OneCard(CardKind.Trouble, n.Tone, w[red ? "critical" : "warning"], title)
        {
            Left = left, Right = right, Bar = bar, Why = Brief(n.Detail), Aside = red ? "" : hale.Remarks.GetValueOrDefault(cell, ""),
            Verb = n.Press != null ? n.Verb : null, Press = n.Press, BuildingId = n.BuildingId, Who = n.Who,
            ShowVerb = n.Who.Count == 0 ? null : n.Press == null && n.Verb != null ? n.Verb : ShowWord(s, data, n.Who[0]), From = n, GoalId = n.Goal?.Id,
        };
    }

    /// <summary>A clock as the card says it: sols, and hours on its last one.</summary>
    static string LeftWords(double sols) => sols >= 1 ? Sols(sols) : HoursWords(Math.Max(0, sols) * 24.66);

    static string ShowWord(ColonySnapshot s, GameData data, string who)
        => int.TryParse(who.AsSpan(5), out int i) && s.Colonists.FirstOrDefault(c => c.Index == i) is { } c ? Said(data.Hale.People["show"], ("who", Called(s, c))) : "";

    const int BriefChars = 190;   // two or three lines on the card (display only); the whole of it is in the list and on the hover

    /// <summary>The first sentences of it that fit on the card.</summary>
    static string Brief(string text)
    {
        text = Sentence(text).TrimEnd();
        if (text.Length > 0 && text[^1] is not ('.' or '!' or '?')) text += ".";
        if (text.Length <= BriefChars) return text;
        int cut = -1;
        for (int i = 0; i + 1 < text.Length && i < BriefChars; i++) if (text[i] is '.' && text[i + 1] == ' ' || text[i] == ';') cut = i;
        if (cut < 0) for (int i = 0; i < BriefChars; i++) if (text[i] is ',' or ' ') cut = i;
        return text[..cut].TrimEnd('.', ',', ';', ' ') + ".";
    }

    // ---- how far along a goal is ---------------------------------------------------------------------------------------

    /// <summary>What the player counts: a goal that asks for some more of a kind that stands here already counts the new ones ("0 of 4", earth.json fresh).</summary>
    static (double Have, double Need) GoalCount(GoalSnap g, GameData data)
    {
        int fresh = data.Earth.Goals.FirstOrDefault(d => d.Id == g.Id)?.Fresh ?? 0;
        return fresh > 0 && fresh < g.Need ? (Math.Clamp(g.Have - (g.Need - fresh), 0, fresh), fresh) : (Math.Min(g.Have, g.Need), g.Need);
    }

    public static double GoalShare(GoalSnap g, GameData data) { var (have, need) = GoalCount(g, data); return need > 0 ? Math.Clamp(have / need, 0, 1) : 0; }

    /// <summary>"0 of 4", "12 of 25 kg", "sol 14 of 60".</summary>
    public static string GoalMeasure(GoalSnap g, GameData data)
    {
        var (have, need) = GoalCount(g, data);
        return g.Unit switch
        {
            "sol" when need <= 0 => "none in sight",
            "sol" => string.Format(Inv, "sol {0:0} of {1:0}", Math.Floor(have), need),
            "found" => have > 0 ? "found" : "not found yet",
            "kg" => string.Format(Inv, "{0:#,0} of {1:#,0} kg", Math.Floor(have), need),
            "site" => string.Format(Inv, "{0:0} of {1:0} brought home", have, need),
            "born" => string.Format(Inv, "{0:0} of {1:0} born", have, need),
            "%" => string.Format(Inv, "{0:0}% of {1:0}%", have, need),
            "quiet" => InSols("{0:0} of {1:0} sols", have, need),
            "crew" => string.Format(Inv, "{0:0} of {1:0} people", have, need),
            _ => string.Format(Inv, "{0:0} of {1:0}", have, need),
        };
    }

    /// <summary>One line of it all for a log or a headless run: the title, the measure, the why, the button.</summary>
    public static string CardLine(OneCard c)
        => $"[{c.State}] {c.Title}" + (c.Left.Length > 0 ? $" | {c.Left}" : "") + (c.Right.Length > 0 ? $" | {c.Right}" : "") + (c.Why.Length > 0 ? $" | {c.Why}" : "") + (c.Aside.Length > 0 ? $" ({c.Aside})" : "")
            + (c.Verb != null ? $" => {c.Verb} [{c.Press}]" : "") + (c.ShowVerb != null ? $" => {c.ShowVerb}" : "") + (c.After.Length > 0 ? $" | {c.After}" : "") + (c.MoreWords.Length > 0 ? $" | {c.MoreWords}" : "");
}

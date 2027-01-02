using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>
/// One trouble, one row. The rows of what needs you say where they come from as they are made (Need.Of, by the reason the solver gave, never by
/// their words); here the rows of one trouble become one: what it is, what to do about it with its button, the rest of the plan as steps under it,
/// and what follows from it counted on one line that opens. No power and no spares have words of their own (hints.json cause_words); any other
/// trouble speaks through its first row.
/// </summary>
public static partial class Deck
{
    /// <summary>A cut whose root is the power: short itself, or an input that lacks because the power does.</summary>
    static bool OfPower(CutSnap c) => c.Resource == "power" || c.Reason == CutWhy.InputShort && c.LimitResource == "power";

    /// <summary>A part that waits for spares nobody has.</summary>
    static bool Unmended(WearSnap w) => (w.Broken || w.Worn) && w.Repair is { } j && j.SparesHereKg + j.PadSparesKg < j.SparesNeedKg - 1e-6 && j.Fetching == 0;

    static bool RepairWaits(ColonySnapshot s) => s.Buildings.Any(b => b.Wear.Any(Unmended));

    /// <summary>Every row, step and folded row, each press once: what the quick bot can press, and what lights the strip.</summary>
    public static IEnumerable<Need> Flat(IReadOnlyList<Need> needs)
    {
        foreach (var n in needs)
        {
            yield return n;
            foreach (var x in n.Steps) yield return x;
            foreach (var x in n.Under) yield return x;
        }
    }

    static List<Need> Fold(List<Need> needs, ColonySnapshot s, ForecastSnapshot? f, GameData data)
    {
        var by = new Dictionary<string, List<Need>>(StringComparer.Ordinal);
        foreach (var n in needs)
            if (n.Of != null)
            {
                if (!by.TryGetValue(n.Of, out var l)) by[n.Of] = l = new List<Need>();
                l.Add(n);
            }
        if (by.Count == 0) return needs;
        // a step louder than the trouble it would go under (a full slag heap now, spares short in a hundred sols) speaks for itself
        var alone = new HashSet<Need>(ReferenceEqualityComparer.Instance);
        foreach (var l in by.Values)
        {
            if (l.All(n => n.Joins)) continue;
            var top = l.Where(n => !n.Joins).Max(n => n.Tone);
            foreach (var n in l) if (n.Joins && n.As == "step" && n.Tone > top) alone.Add(n);
            l.RemoveAll(alone.Contains);
        }
        var rows = new List<Need>(needs.Count);
        foreach (var n in needs)
        {
            if (n.Of == null || alone.Contains(n)) { rows.Add(n); continue; }
            if (!by.TryGetValue(n.Of, out var g)) continue;
            if (g.All(x => x.Joins)) { if (n.As != "plan") rows.Add(n); continue; }   // nothing for it to join: it stands as it is (a plan with nothing left to do has nothing to say)
            by.Remove(n.Of);   // the row stands where its first one stood
            rows.Add((n.Of switch { "power" => PowerRow(g, s, f, data), "spares" => SparesRow(g, s, f, data), _ => Together(g, data) }) with { Of = n.Of });
        }
        return rows;
    }

    /// <summary>One row for all of these: as loud as the loudest, with the first button there is, the other buttons as steps, the rest folded under it.</summary>
    static Need Bind(Need head, List<Need> all, GameData data)
    {
        var steps = head.Steps.ToList();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (head.Press != null) seen.Add(head.Press);
        foreach (var n in all)
        {
            if (n.Press == null || n.Verb == null || n.Press.StartsWith("tab:", StringComparison.Ordinal) || n.Title.Length == 0) continue;
            if (head.Press == null) { head = head with { Press = n.Press, Verb = n.Verb }; seen.Add(n.Press); continue; }
            if (!seen.Add(n.Press)) continue;
            steps.RemoveAll(x => x.Press == n.Press);   // a plan's own step for it: the row that says why now is the better one
            steps.Add(n);
        }
        // a step of the plan that is the head's own button is said there
        steps.RemoveAll(x => x.Press != null && x.Press == head.Press);
        foreach (var n in all) if (n.As == "step" && n.Press == null) steps.Add(n);
        var under = all.Where(n => n.Title.Length > 0 && n.Title != head.Title && !steps.Contains(n)).Select(n => n.Press != null ? n with { Press = null, Verb = null } : n).OrderByDescending(n => n.Tone).ToList();
        return head with
        {
            Tone = all.Count > 0 ? all.Max(n => n.Tone) : head.Tone, Steps = steps, Under = under, Follows = Counted(under, data),
            Who = head.Who.Count > 0 ? head.Who : under.Where(n => n.Tone >= Tone.Warning).SelectMany(n => n.Who).Distinct().ToList(),
            Left = head.Left ?? all.FirstOrDefault(n => n.Left != null)?.Left, Key = head.Key.Length > 0 ? head.Key : all.FirstOrDefault(n => n.Left != null)?.Key ?? "",
        };
    }

    /// <summary>What follows from it, on one line: "3 cold rooms, 8 buildings waiting, no line to Earth" (hints.json follows).</summary>
    static string Counted(List<Need> under, GameData data)
    {
        var words = new List<string>();
        foreach (var (key, (one, many)) in data.Hints.Follows)
            if (under.Where(n => n.As == key).Sum(n => n.N) is > 0 and var count)
                words.Add(count <= 2 && under.FirstOrDefault(n => n.As == key) is { Who.Count: > 0 } who ? who.Title : count == 1 ? one : string.Format(Inv, many, count));   // one or two people: by name
        // nothing to count: its titles, while they are few enough to read
        if (words.Count == 0) words.AddRange(under.Take(2).Select(n => n.Title));
        return string.Join(", ", words);
    }

    static string Said(string words, params (string Key, string Value)[] fill)
    {
        foreach (var (key, value) in fill) words = words.Replace("{" + key + "}", value);
        return words;
    }

    /// <summary>A name inside a sentence: small letters, but for its codes ("O2 generator" stays "O2 generator", "Main Hab" is "main hab").</summary>
    internal static string Low(string name) => string.Join(' ', name.Split(' ').Select(x => x.Length > 1 && (char.IsDigit(x[1]) || char.IsUpper(x[1])) ? x : x.ToLowerInvariant()));

    /// <summary>"everything of Normal and Low priority".</summary>
    static string OfPriority(ColonySnapshot s, IEnumerable<string> bands)
        => $"everything of {And(bands.Distinct(StringComparer.Ordinal).OrderBy(b => Array.IndexOf(s.Bands, b)).Select(b => Why.Band(s, b)).ToList())} priority";

    /// <summary>"homes, industry and research".</summary>
    static string And(IReadOnlyList<string> x) => x.Count switch { 0 => "", 1 => x[0], _ => string.Join(", ", x.Take(x.Count - 1)) + " and " + x[^1] };

    /// <summary>A trouble with no words of its own: its first row that does something speaks for it.</summary>
    static Need Together(List<Need> g, GameData data)
        => g.Count == 1 ? g[0] : Bind(g.FirstOrDefault(n => !n.Joins && n.Press != null) ?? g.First(n => !n.Joins), g, data);

    // ---- no power ---------------------------------------------------------------------------------------------------

    static Need PowerRow(List<Need> g, ColonySnapshot s, ForecastSnapshot? f, GameData data)
    {
        var w = data.Hints.CauseWords["power"];
        var doom = g.FirstOrDefault(n => n.Doom);
        var storm = StormNow(s);
        bool stormOn = storm is { Phase: not StormPhase.Warned };
        // loud: somebody is cold, or a home or life support waits in the dark, now
        bool loud = g.Any(n => n.Tone >= Tone.Warning && n.As is ("cold" or "chilled" or "dark"));
        var cut = s.Cuts.Where(OfPower).Select(c => c.Band).ToHashSet(StringComparer.Ordinal);
        bool empty = s.Cuts.Any(c => c.Resource == "power" && c.Band == "life_support" && c.Reason == CutWhy.Short);
        IEnumerable<string> waits = f == null || cut.Count > 0 && (loud || stormOn) ? cut : storm != null && f.StormFloorBands.Count > 0 ? f.StormFloorBands : f.FloorHits.Where(x => HoursFromNow(s, f, x.Sols) <= 24).Select(x => x.Band).Concat(cut);
        var bands = waits.Distinct(StringComparer.Ordinal).Where(b => b != "life_support").OrderBy(b => Array.IndexOf(s.Bands, b)).ToList();
        string who = bands.Count > 0 ? OfPriority(s, bands) : w["all"], when = storm != null ? SolClock(s, storm.StartSol) : "";

        Need Head(string key, params (string, string)[] fill) => new(Said(w[key], fill), Said(w[key + "_do"], fill), Tone.Notice, "power", null);
        Need head; bool quiet = false;
        if (Lost(s, data) is { } lost)
            head = Head(lost.Off ? "off" : "broken", ("building", lost.Name)) with { Verb = lost.Off ? "Switch it on" : null, Press = lost.Off ? "switch:" + lost.Id : null };
        else if (doom != null && !stormOn && (doom.Tone >= Tone.Warning || !loud)) head = doom with { Of = null, Cell = "power" };
        else if (stormOn) head = Head("storm", ("storm", storm!.Label), ("clear", SolClock(s, storm.EndSol)));
        else if (empty) head = Head("empty");
        else if (!loud && storm != null && f != null && StormBites(f, data))
            head = f.StormMinBatteryFrac < 0.005 && f.BatteryEmptySols is { } be   // SKELETON 18d: the hour moves with every battery, panel and wall of dirt: that is what building before the storm is for
                ? StormLackKwh(s, f, data) is >= 1 and var lack
                    ? new Need(string.Format(Inv, "The {0} is {1:0} kWh short", storm.Label.ToLowerInvariant(), lack), $"That is air and warm rooms. The battery is empty {ClockAt(s, f, be)}, the sky clears {SolClock(s, storm.EndSol)}." + (BatterySites(s, data).N > 0 ? " The battery you are building is counted in." : ""), Tone.Notice, "power", null)
                    : new Need($"The {storm.Label.ToLowerInvariant()} empties the battery {ClockAt(s, f, be)}", $"The sky clears {SolClock(s, storm.EndSol)}. " + (BatterySites(s, data).Kwh > 0 ? "The battery you are building covers it, once it is full. " : "") + Said(w["ahead_do"]), Tone.Notice, "power", null)
                : Head("ahead", ("storm", storm.Label), ("when", when), ("pct", (f.StormMinBatteryFrac * 100).ToString("0", Inv)), ("bands", who));
        else { quiet = !loud; head = Head(loud ? "short" : "quiet", ("bands", who)); }
        // the storm comes and the battery will not carry it: what is missing, and the ways to get it side by side. He counts no batteries (18i: a battery always being the answer is no choice)
        if (storm is { Phase: StormPhase.Warned } && doom == null && head.Press == null && f != null && StormBites(f, data) && StormLackKwh(s, f, data) >= 1 && StormReadyOffer(s, f, data).Choices.Count > 0)
            head = head with { Press = "hands:storm", Verb = "What helps?" };
        if (doom != null && doom.Tone >= Tone.Warning) head = head with { Doom = true };

        // what to do: the first row with a button; with none and trouble now, whatever more power there is to be had
        bool trouble = loud || stormOn || g.Any(n => n.Tone >= Tone.Warning);
        if (doom == null && head.Press == null && !g.Any(n => n.Press != null && n.Verb != null) && trouble)
        {
            var offer = s.Sol < data.Carry.ShopFromSol ? new Offer(null, null, stormOn ? "the switch on the Power tab says what it pays for" : "framed solar panels carry the nights") : PowerOffer(s, data, Stores(s));   // skeleton 18: the way out is the opening's own goal
            // the way out first: the card has room for two or three lines, and why it is dark is the lesser half
            head = head with { Detail = offer.Words.Length > 0 ? Cap(offer.Words) + ". " + Cap(head.Detail) : head.Detail, Press = offer.Press, Verb = offer.Verb };
        }
        if (storm is { Phase: StormPhase.Warned } && loud) head = head with { Detail = head.Detail + ". " + Said(w["storm_too"], ("storm", storm.Label.ToLowerInvariant()), ("when", when)) };
        var row = Bind(head, g, data);
        // the button came from a row under it: what it is about is said with it
        if (row.Press?.StartsWith("crewto:", StringComparison.Ordinal) == true && PowerSite(s, data) is { } half && SiteHands(s, data, half).Words is var words && !row.Detail.Contains(words, StringComparison.OrdinalIgnoreCase))
            row = row with { Detail = $"{Cap(words)}. {Cap(row.Detail)}" };
        // nothing to press: the site it all waits for to look at, or the Power tab, which lists what can go without
        if (row.Press == null && trouble)
            row = PowerSite(s, data) is { } up ? row with { BuildingId = up.Id } : row with { Press = "tab:power", Verb = w["look"] };
        // the plants wait for the sun most nights, and there is nothing to press: it is there to read, under everything that is there to do
        if (s.Sol < data.Carry.ShopFromSol && doom == null && row.Tone > Tone.Notice) row = row with { Tone = Tone.Notice };   // the reactor carries life support by itself: a dark workshop is what the opening is about, no trouble
        return quiet && row.Press == null && !bands.Contains("homes") ? row with { Tone = Tone.Calm } : row;
    }

    /// <summary>The base's biggest kind of power source, one of them switched off or broken: the shortest way back to light.</summary>
    static (string Id, string Name, bool Off)? Lost(ColonySnapshot s, GameData data)
    {
        BuildingSnap? worst = null; double kg = 0;
        foreach (var b in s.Buildings)
        {
            if (b.Work != null || b.OwnGrid || b.FieldOf != null || !data.Buildings.TryGetValue(b.Kind, out var d) || !d.IsPowerSource) continue;
            if (d.Cost.KitKg > kg) (kg, worst) = (d.Cost.KitKg, null);
            if (d.Cost.KitKg >= kg && worst == null && (b.Off || b.WornOut)) worst = b;
        }
        return worst == null ? null : (worst.Id, worst.Name, worst.Off);
    }

    // ---- no spares --------------------------------------------------------------------------------------------------

    /// <summary>In how many sols the spares are gone, and whether that is because nobody makes any. A shop that only rests at its stock level makes them when they are wanted.</summary>
    static (double? Sols, bool NoneMade) SparesOut(ColonySnapshot s, ForecastSnapshot? f, GameData data)
        => f?.SparesLastSols is { } last && RestingKg(s, data, Stores(s), "spares") <= 0 ? (f.SparesOutSols ?? last, true) : (f?.SparesOutAtRateSols, false);

    static Need SparesRow(List<Need> g, ColonySnapshot s, ForecastSnapshot? f, GameData data)
    {
        var w = data.Hints.CauseWords["spares"];
        var doom = g.FirstOrDefault(n => n.Doom);
        var plan = g.FirstOrDefault(n => n.Cell == "spares" && n.As == "plan");
        var crate = g.FirstOrDefault(n => n.Press?.StartsWith("depot:", StringComparison.Ordinal) == true);
        string then = f is { BreakNoSpares: true, BreakSols: { } b } ? Said(w["then"], ("part", (f.BreakPart ?? "part").ToLowerInvariant()), ("sol", SolDay(s, f.StartSol + b).ToString(Inv)), ("end", BreakThen(f))) : "";
        string title = doom is { Tone: >= Tone.Warning } ? doom.Title : RepairWaits(s) ? w["out"]
            : f is { BreakNoSpares: true, BreakSols: { } at } ? Said(w["soon"], ("sol", SolDay(s, f.StartSol + at).ToString(Inv)))
            : SparesOut(s, f, data).NoneMade && plan != null ? plan.Title
            : g.FirstOrDefault(n => n != plan && !n.Joins)?.Title ?? plan!.Title;
        var detail = new[] { then, crate == null || s.Earth is not { } e ? "" : Said(w["crate"], ("sols", e.DropSols.ToString("0.0", Inv))), plan?.Detail ?? "" }.Where(x => x.Length > 0);
        var head = new Need(title, string.Join(". ", detail.Select(Sentence)), plan?.Tone ?? Tone.Notice, "spares", null)
            { Steps = plan?.Steps ?? Array.Empty<Need>(), Doom = doom is { Tone: >= Tone.Warning }, Press = crate?.Press, Verb = crate?.Verb };
        return Bind(head, g.Where(n => (n != plan || n.Tone >= Tone.Warning) && (n != doom || n.Tone >= Tone.Warning)).ToList(), data);   // deaths far off are this same row in other words
    }

    /// <summary>The way to spares made here, as one plan (hints.json spares_route): what still lacks, in order, each with its button. Said when they
    /// run out within spares_plan_sols; with all of it standing, a word for the row that says they are short.</summary>
    static Want? SparesNeed(Look at)
    {
        var (s, f, data) = (at.S, at.F, at.Data);
        var (atRate, none) = SparesOut(s, f, data);
        double? outIn = RepairWaits(s) ? 0 : f is { BreakNoSpares: true, BreakSols: { } b } ? Math.Min(b, atRate ?? b) : atRate;
        if (outIn is not { } sols || sols > data.Hints.SparesPlanSols) return null;
        if (none && FarYet(s, data, sols)) return null;   // the first evenings: forty sols off is no news
        var w = data.Hints.CauseWords["spares"];
        // while the list of a first evening lasts, that list leads to the workshop: here only how long they last
        if (none && StepsOn(s, data) && StepsLeft(at).Any(d => d.Place is { } p && data.Hints.SparesRoute.Any(r => r.Kind == p)))
            return new Want("steel", null, s.Sol) { Row = "spares", Say = _ => new[] { NoneMade(Array.Empty<Need>()) } };
        Need NoneMade(IReadOnlyList<Need> steps) => new(sols < 1 ? w["none_out"] : Said(w[sols < 2 ? "none_one" : "none_title"], ("n", Math.Floor(sols).ToString(Inv))), w["none"], sols <= data.Hints.SparesShortSols ? Tone.Warning : Tone.Notice, "spares", null)
            { Of = "spares", As = "plan", Steps = steps };
        return new Want("steel", null, s.Sol)
        {
            Row = "spares",
            Say = purse =>
            {
                var steps = new List<Need>();
                foreach (var (kind, does, or) in data.Hints.SparesRoute)
                {
                    string name = at.Name(kind);
                    Need Step(string title, string detail) => new(title, detail, Tone.Notice, "industry", null) { Of = "spares", As = "step" };
                    var up = s.Buildings.Where(x => (x.Kind == kind || or.Contains(x.Kind)) && x.Work is not { Down: true }).OrderBy(x => x.Work != null).ThenBy(x => x.Off || x.WornOut).FirstOrDefault();
                    if (up is { Work: null, Off: false, WornOut: false }) continue;
                    if (up != null) { steps.Add(Step(Said(w[up.Work != null ? "building" : up.Off ? "off" : "broken"], ("kind", up.Name)), does) with { BuildingId = up.Id, Press = up is { Work: null, Off: true } ? "switch:" + up.Id : null, Verb = up is { Work: null, Off: true } ? "Switch it on" : null }); continue; }
                    var row = Step(name, does);
                    if (Unlock(at, row with { Press = "place:" + kind }) is { } step) { steps.Add(step); continue; }
                    var offer = KindOffer(s, data, at.Stock, new[] { kind });
                    if (offer?.Press is { } p && (at.ShortNights || p.StartsWith("depot:", StringComparison.Ordinal) && !purse.MayBuy("steel", s.Earth!.Depot.First(d => d.Item == p[6..]).Price)))
                        offer = new Offer(null, null, at.ShortNights ? w["dark"] : offer.Words);
                    steps.Add(offer != null ? offer.On(row) : row);
                }
                // a step that waits for another of the route: that one first, and one button for both
                for (int i = 0; i < steps.Count; i++)
                    if (steps[i] is { Press: { } p, Verb: not null } x && p.StartsWith("place:", StringComparison.Ordinal) && data.Hints.SparesRoute.Any(r => p == "place:" + r.Kind && x.Title != at.Name(r.Kind)))
                        steps[i] = x with { Press = null, Verb = null, Detail = x.Detail + ". " + Said(w["after"], ("kind", KindWord(data, p[6..]))) };
                steps = steps.OrderBy(x => x.Press == null).ToList();
                if (none) return new[] { NoneMade(steps) };
                return new[] { new Need(Said(w["title"], ("sol", SolDay(s, (f?.StartSol ?? s.Sol) + sols).ToString(Inv))), w[steps.Count > 0 ? "way" : "made"], Tone.Notice, "spares", null) { Of = "spares", As = "plan", Steps = steps, Joins = steps.Count == 0 } };
            },
        };
    }

    /// <summary>A tier that is not open yet: the building of the tier below that would open it, or the maker of what it waits for, whose kit is here; if that one waits
    /// too, what opens it. Null: nothing to press, it is on its way (it stands, and has yet to make something) or its kit has to come first.</summary>
    static Need? TierStep(Look at, Need n, TechSnap tm, KindLockSnap lk, int deep)
    {
        if (deep > 4) return null;
        bool Up(string k) => at.Placed.GetValueOrDefault(k) > 0;
        // what has to stand; else, for each thing still to be made, its makers when none is here yet
        var asked = lk.Wants.Length > 0 ? new List<string[]> { lk.Wants }
            : lk.Makes.Select(m => at.Data.Buildings.Values.Where(d => d.Buildable && d.Menu != null && m.Split('|').Any(r => Makes(d, r))).Select(d => d.Id).ToArray()).ToList();
        foreach (var k in asked.Where(a => !a.Any(Up)).SelectMany(a => a).Where(at.KitWaits))
            if (!tm.Locks.TryGetValue(k, out var under)) return n with { Verb = "Place " + Low(at.Name(k)), Press = "place:" + k };
            else if (under.ByTier && TierStep(at, n, tm, under, deep + 1) is { } first) return first;
        return null;
    }

    /// <summary>A row whose button places a kind the tech map still locks, with one step down its chain instead: a dark parent that is open, with a kit of its own on the
    /// pad, lights it (one already placed lights when that stands: no second one for it); an open node starts its research or fetches the
    /// samples it waits for; else the map on the node (Tech.cs, DeckTech.cs). Nothing locks it but it stands on ice nobody has found: the way to that (DeckSteps.cs). Null: free to place.</summary>
    static Need? Unlock(Look at, Need n)
    {
        var (s, data) = (at.S, at.Data);
        if (n.Press is not { } pr || !pr.StartsWith("place:", StringComparison.Ordinal) || s.Tech is not { } tm) return null;
        if (!tm.Locks.TryGetValue(pr[6..], out var lk)) return NeedsIce(at, n);
        if (lk.ByTier) return TierStep(at, n, tm, lk, 0) ?? n with { Verb = "Tech map: " + LockShort(tm, lk, data), Press = "tech:" + lk.Node };
        string? step = lk.NeedsResearch ? null : lk.DarkParents.Select(tm.Node).Where(p => p is { Stage: TechStage.Open } && !p.Kinds.Any(k => s.Buildings.Any(b => b.Kind == k.Kind && b.Work is not { Down: true })))
            .SelectMany(p => p!.Kinds).Select(k => k.Kind).FirstOrDefault(k => !tm.Locks.ContainsKey(k) && at.KitWaits(k));
        var rn = lk.NeedsResearch ? Toward(Tree(tm, data), "node:" + lk.Node) : null;   // the box itself, or the first the lab can take on the way to it
        var rover = rn is { Why: LabWhy.Samples } ? SurveyVehicle(s, data) : null;
        return step != null
            ? n with { Verb = $"Place {Low(at.Name(step))} (lights {tm.Node(data.Tech.Nodes[data.Tech.NodeOf(step)].Id)?.Label})", Press = "place:" + step }
            : rn != null && TreePress(s, data, rn) is { } go
            ? n with { Verb = LabVerb(rn), Press = go }
            : rover != null
            ? n with { Verb = $"Send the {Low(rover.Name)} to survey (samples for {rn!.Def.Label})", Press = "survey:" + rover.Id }
            : n with { Verb = "Tech map: " + LockShort(tm, lk, data), Press = "tech:" + lk.Node };
    }
}

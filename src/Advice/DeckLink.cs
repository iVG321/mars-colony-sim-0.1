using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>The line to Earth in words (Sim/Comms.cs): one number (gigabytes a sol) in the strip, one column on a dish's card, one row on the Earth tab,
/// and HALE-9's rows: the Sun in the way weeks ahead, the line down and what to do, results or calls that wait for a better dish.</summary>
public static partial class Deck
{
    const double ANight = 0.6; // sols (display only)

    static string Gb(double gb) => gb >= 9.95 ? gb.ToString("0", Inv) : gb >= 0.95 ? gb.ToString("0.#", Inv) : gb.ToString("0.0#", Inv);

    static string Results(LinkSnap l) => l.Results.Count == 1 ? l.Results[0].Label : Plural(l.Results.Count, "lab result");

    static string SunDays(ColonySnapshot s, LinkSnap l) => $"sol {SolDay(s, l.SunFromSol)} to {SolDay(s, l.SunToSol)}";

    /// <summary>The strip's cell: what the dishes that hear Earth send in a sol, and the one thing to know about it. Null with no line in the data.</summary>
    static StripCell? LinkCell(ColonySnapshot s)
    {
        if (s.Link is not { } l) return null;
        var (aux, tone) = l.SunBetween ? ($"Sun in the way till sol {SolDay(s, l.SunToSol)}", Tone.Notice)
            : l.Down ? ("no line to Earth", Tone.Warning)
            : l.GbSol < 0.05 ? ("listening only", Tone.Notice)
            : l.SunFromSol - s.Sol <= l.SunWarnSols ? (string.Format(Inv, "silent in {0}", Sols(l.SunFromSol - s.Sol)), l.SunFromSol - s.Sol <= l.SunLoudSols ? Tone.Warning : Tone.Notice)
            : l.Results.Count > 0 ? ($"{Plural(l.Results.Count, "result")} going home", Tone.Calm)
            : (string.Format(Inv, "calls home {0:0}%", l.CallsShare * 100), Tone.Calm);
        return new StripCell("link", "EARTH LINK", l.Down ? "0" : Gb(l.GbSol), "GB a sol", "", "", aux, tone, LinkRows(s, l));
    }

    /// <summary>The line's numbers, one a row: the dish card's column, and the hover of the strip cell and of the Earth tab's row.</summary>
    static List<DeckRow> LinkRows(ColonySnapshot s, LinkSnap l)
    {
        var rows = new List<DeckRow>
        {
            new(l.Dishes.Count > 1 ? "All dishes send" : "Sends", l.Down ? "nothing" : string.Format(Inv, "{0} GB a sol", Gb(l.GbSol)), l.Down ? Tone.Warning : Tone.Good, string.Join("\n", l.Dishes.Take(6).Select(DishLine))
                + "\nTime that is not used is gone: nothing saves it up"),
        };
        if (l.Results.Count > 0)
            rows.Add(new("Lab results waiting", string.Format(Inv, "{0} GB, pays {1:0}", Gb(l.WaitingGb), l.WaitingMs), Tone.Notice,
                string.Join("\n", l.Results.Select(r => string.Format(Inv, "{0}: {1} of {2} GB left, pays {3:0}", r.Label, Gb(r.LeftGb), Gb(r.SizeGb), r.PaysMs)))
                + (!double.IsFinite(l.WaitSols) ? "" : string.Format(Inv, "\nAll home in about {0}", Sols(l.WaitSols)))) { Bar = 1 - Math.Clamp(l.WaitingGb / Math.Max(1e-9, l.Results.Sum(r => r.SizeGb)), 0, 1) });
        else rows.Add(new("Lab results waiting", "none", Tone.Calm, "The lab's experiments pay when their results are home. None waits now"));
        rows.Add(new("Calls home", string.Format(Inv, "{0:0}%", l.CallsShare * 100), l.CallsShare < 0.5 ? Tone.Notice : Tone.Calm,
            string.Format(Inv, "The share of their calls the crew have been getting. Everybody calling every sol takes {0} GB. Few calls pull moods down, the homesick most", Gb(l.CallsAskGbSol))) { Bar = l.CallsShare });
        rows.Add(new("A message takes", string.Format(Inv, "{0:0} min", l.DelayMin), Tone.Calm, "One way, at the speed of light. It is 4 to 21 minutes as the planets go round, and no dish makes it shorter"));
        if (l.FlareNoticeH > 0)
            rows.Add(new("Flare warning", string.Format(Inv, "{0:0.#} h ahead", l.FlareNoticeH), l.FlareNoticeH > 1.01 ? Tone.Good : Tone.Calm,
                "Earth watches the whole Sun. A good dish gets its word hours before the base's own detector sees anything, in time for a rover to turn round"));
        rows.Add(new(l.SunBetween ? "The Sun is in the way" : "Next silence", l.SunBetween ? $"till sol {SolDay(s, l.SunToSol)}" : SunDays(s, l), l.SunBetween || l.SunFromSol - s.Sol <= l.SunWarnSols ? Tone.Notice : Tone.Calm,
            "Every 26 months the Sun stands between the planets, and for two weeks nothing gets through: no orders, no results, no calls. Ships on their way still land"));
        return rows;
    }

    /// <summary>The Earth tab's one row on the line: what it sends, or that no order gets out; the rest is its hover.</summary>
    static IEnumerable<DeckRow> LinkLine(ColonySnapshot s)
    {
        if (s.Link is not { } l) yield break;
        string all = string.Join("\n", LinkRows(s, l).Select(r => $"{r.Left}: {r.Right}"));
        yield return CutOff(s) is { } cut
            ? new DeckRow(l.SunBetween ? "No orders" : "No line to Earth", l.SunBetween ? $"till sol {SolDay(s, l.SunToSol)}" : "", Tone.Warning, cut + "\n" + all)
            : new DeckRow("Earth link", string.Format(Inv, "{0} GB a sol", Gb(l.GbSol)), Tone.Calm, all);
    }

    static string DishLine(DishSnap d) => string.Format(Inv, "{0}: {1} GB a sol{2}", d.Name, Gb(d.GbSol), d.Why == DishWhy.Up ? "" : ", " + DishWords(d.Why));

    static string DishWords(DishWhy why) => why switch
    {
        DishWhy.Off => "switched off", DishWhy.Broken => "broken", DishWhy.NoPower => "no power", DishWhy.Dust => "blind in the dust", DishWhy.Sun => "the Sun is in the way", DishWhy.Quiet => "too little power to send", _ => "hears Earth",
    };

    /// <summary>The words that say no order gets out now, or null.</summary>
    public static string? CutOff(ColonySnapshot s) => s.Link is not { Down: true } l ? null
        : l.SunBetween ? $"The Sun is between us and Earth till sol {SolDay(s, l.SunToSol)}. Nobody there hears an order" : "No dish hears Earth now, so no order gets out";

    /// <summary>A card of a building that is a dish and little else: its status and why line, in place of the machine's.</summary>
    static (string Status, Tone Tone, string Why)? DishCard(ColonySnapshot s, BuildingSnap b, GameData? data)
    {
        if (s.Link is not { } l || b.Indoor || l.Dishes.FirstOrDefault(d => d.Id == b.Id) is not { } dish) return null;
        return dish.Why switch
        {
            DishWhy.Up => ("Hears Earth", Tone.Good, string.Format(Inv, "Can send {0} GB a sol. It draws full power only while there is something to send.", Gb(dish.GbSol))),
            DishWhy.Sun => ("Silent", Tone.Notice, $"The Sun is between us and Earth till sol {SolDay(s, l.SunToSol)}. There is nothing to fix."),
            DishWhy.Dust => ("Blind", Tone.Warning, "The dust is too thick for its light. A radio mast goes straight through."),
            DishWhy.NoPower => ("No power", Tone.Warning, "Its receiver is without power, so it hears nothing. The battery keeps its last for life support. More power brings it back."),
            DishWhy.Quiet => ("Listening", Tone.Notice, "It hears Earth, and orders get out. Results and calls wait for power."),
            _ => null,   // off and broken: the card says so already
        };
    }

    /// <summary>HALE-9 on the line: the Sun ahead or in the way, a line that is down (never silent), a dish out while others carry on.</summary>
    static IEnumerable<Need> LinkNeeds(ColonySnapshot s)
    {
        if (s.Link is not { } l) yield break;
        double ahead = l.SunFromSol - s.Sol;
        string waiting = l.Results.Count > 0 ? string.Format(Inv, "{0} ({1} GB, pays {2:0}) {3}", Results(l), Gb(l.WaitingGb), l.WaitingMs, l.Results.Count == 1 ? "waits" : "wait") : "";
        if (l.SunBetween)
        {
            yield return new Need("The Sun is between us and Earth", $"silent till sol {SolDay(s, l.SunToSol)}: no orders, no depot, no calls. {(waiting.Length > 0 ? waiting + ". " : "")}Ships on their way still land. Nobody is ignoring us: there is a star in the way",
                Tone.Notice, "link", null);
            yield break;
        }
        if (l.Down)
        {
            var best = l.Dishes.OrderByDescending(d => d.GbSol).FirstOrDefault();
            string why = best == null ? "nothing here can hear it" : best.Why switch
            {
                DishWhy.Off => $"the {best.Name.ToLowerInvariant()} is switched off", DishWhy.Broken => $"the {best.Name.ToLowerInvariant()} is broken, a repair brings it back",
                DishWhy.Dust => "the dust blinds the laser, a radio mast would get through", _ => $"the {best.Name.ToLowerInvariant()} has no power: the battery keeps its last for life support",
            };
            var row = new Need("No line to Earth", $"{why}. No orders and no depot till it is back{(waiting.Length > 0 ? ", and " + waiting : "")}",
                l.DownSols > ANight || best?.Why != DishWhy.NoPower ? Tone.Warning : Tone.Notice, "link", best?.Id) { Of = best?.Why == DishWhy.NoPower ? "power" : null, As = "link" };   // out for one night is a thin battery, longer is trouble
            yield return best is { Why: DishWhy.Off } ? row with { Verb = "Switch it on", Press = "switch:" + best.Id } : row;
            yield break;
        }
        if (ahead <= l.SunWarnSols)
            yield return new Need(string.Format(Inv, "Earth goes silent in {0}", Sols(ahead)), $"the Sun stands in the way {SunDays(s, l)}, and no order gets through. Buy what you need from the depot before that",
                ahead <= l.SunLoudSols ? Tone.Warning : Tone.Notice, "link", null) { Verb = "See the depot", Press = "tab:earth" };
        // the big dish out while a small one still hears Earth: slower, not cut off (off and broken have rows of their own)
        if (l.Dishes.OrderByDescending(d => d.GbSol).FirstOrDefault() is { Why: DishWhy.NoPower or DishWhy.Dust or DishWhy.Quiet } big)
            yield return new Need($"{big.Name}: {DishWords(big.Why)}", string.Format(Inv, "{0} of {1} GB a sol left. Orders still get out", Gb(l.GbSol), Gb(l.Dishes.Sum(d => d.GbSol))), Tone.Notice, "link", big.Id);
    }

    /// <summary>The line too thin for what waits to go home (hints.json link_*): the words, or null when it does.</summary>
    static (string Title, string Detail)? LinkThin(ColonySnapshot s, GameData data)
    {
        if (s.Link is not { Down: false } l || l.Dishes.Any(d => d.Why == DishWhy.Quiet) || s.Buildings.Any(b => b.Work is { Down: false } && data.Hints.LinkKinds.Contains(b.Kind))) return null;   // a better one is going up, or it is power that lacks
        if (l.Results.Count > 0 && l.WaitSols > data.Hints.LinkWaitSols)
            return (string.Format(Inv, l.Results.Count == 1 ? "{0} takes {1:0} sols to get home" : "{0} take {1:0} sols to get home", Results(l), l.WaitSols), string.Format(Inv, "{0} GB at {1} GB a sol, and it pays {2:0} when it is there", Gb(l.WaitingGb), Gb(l.GbSol), l.WaitingMs));
        if (l.CallsShare < data.Hints.LinkCallsShare && l.CallsAskGbSol > l.GbSol * data.Hints.LinkCallsShare)
            return (string.Format(Inv, "The crew get {0:0}% of their calls home", l.CallsShare * 100), string.Format(Inv, "everybody calling takes {0} GB a sol and we send {1}", Gb(l.CallsAskGbSol), Gb(l.GbSol)));
        return null;
    }

    /// <summary>The dish to offer: the first of hints.json link_kinds none of which stands or is being raised, with its node open (or only its research to do).</summary>
    static string? LinkKind(ColonySnapshot s, GameData data) => data.Hints.LinkKinds.FirstOrDefault(k => !s.Buildings.Any(b => b.Kind == k && b.Work is not { Down: true })) is { } kind
        && (s.Tech?.Locks.TryGetValue(kind, out var lk) != true || lk!.NeedsResearch) ? kind : null;

    /// <summary>The dish's line of the savings list, while the one here is too thin and its kit is neither here nor in the air.</summary>
    static Want? LinkWant(ColonySnapshot s, GameData data, Dictionary<string, StoreSnap> st)
        => LinkThin(s, data) != null && LinkKind(s, data) is { } kind && KitsWaiting(s, data, st, kind) <= 0 && s.Earth is { } e && !e.Drops.Any(x => !x.Down && x.Item == "kit:" + kind)
            && s.Tech?.Locks.ContainsKey(kind) != true && e.Depot.FirstOrDefault(d => d.Item == "kit:" + kind && d.Left > 0) is { } line ? new Want("link", line, s.Sol) : null;

    /// <summary>HALE-9's offer of a better dish: place it, research it, or buy it once what comes first is paid for.</summary>
    static Need? LinkHint(ColonySnapshot s, GameData data, Dictionary<string, StoreSnap> st, Purse purse)
    {
        if (LinkThin(s, data) is not { } thin || LinkKind(s, data) is not { } kind) return null;
        var row = new Need(thin.Title, thin.Detail, Tone.Notice, "link", null);
        if (s.Tech?.Locks.ContainsKey(kind) == true) return row with { Verb = "", Press = "place:" + kind };   // Hints' Add turns it into the research
        if (KindOffer(s, data, st, new[] { kind }) is not { Press: { } pr } offer) return null;
        return pr.StartsWith("depot:", StringComparison.Ordinal) && !purse.MayBuy("link", s.Earth!.Depot.First(d => d.Item == pr[6..]).Price) ? null : offer.On(row);
    }

    /// <summary>While no order gets out, no button buys: the row keeps its words and says why.</summary>
    static Need Unheard(Need n, bool cut) => cut && n.Press?.StartsWith("depot:", StringComparison.Ordinal) == true
        ? n with { Press = null, Verb = null, Detail = (n.Detail.Length > 0 ? n.Detail + ". " : "") + "Earth cannot hear an order now" } : n;
}

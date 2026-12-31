using System.Globalization;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>One colonist on the end screen: who, when (sol and time), where, and what killed them, with the reading.</summary>
public sealed record EndRow(string Name, string When, string Where, string Why);

/// <summary>The end screen's words: a title, a line under it, a one-line summary of the deaths, a row per colonist, first to die first.</summary>
public sealed record EndCard(string Title, string Sub, string Summary, IReadOnlyList<EndRow> Rows);

public static partial class Deck
{
    static readonly CultureInfo EndInv = CultureInfo.InvariantCulture;

    /// <summary>Is the colony gone: crew there were, and none is alive?</summary>
    public static bool ColonyLost(ColonySnapshot s) => s.Colonists.Count > 0 && s.Colonists.All(c => !c.Alive);

    /// <summary>The end screen, HALE-9's words: who died, of what, when and where, the reading against the line it crossed.</summary>
    public static EndCard End(ColonySnapshot s)
    {
        var dead = s.Colonists.Where(c => !c.Alive).OrderBy(c => c.Death?.Sol ?? double.MaxValue).ThenBy(c => c.Index).ToList();
        double last = dead.Select(c => c.Death?.Sol ?? s.Sol).DefaultIfEmpty(s.Sol).Max();
        int lastDay = CalendarSol(last, ((s.LocalHour - (s.Sol - last) * 24) % 24 + 24) % 24);
        var rows = dead.Select(c => c.Death is { } d
            ? new EndRow(c.Name, When(s, d.Sol), d.Place.Length > 0 ? "in " + d.Place : "outside", Cause(d))
            : new EndRow(c.Name, "", "", "died")).ToList();
        var counts = dead.Where(c => c.Death != null).GroupBy(c => c.Death!.Cause).OrderByDescending(g => g.Count())
            .Select(g => string.Format(EndInv, "{0} {1}", g.Count(), CauseShort(g.Key)));
        string first = dead.FirstOrDefault(c => c.Death != null) is { } f ? $" First to go: {f.Name}, {When(s, f.Death!.Sol)}." : "";
        string summary = string.Format(EndInv, "{0} of {0} colonists dead by sol {1}: {2}.{3}", dead.Count, lastDay, string.Join(", ", counts), first);
        return new EndCard(string.Format(EndInv, "EVERYONE IS DEAD, SOL {0}", lastDay), "The run is over", summary, rows);
    }

    /// <summary>"sol 12 · 03:10": the sol and the local time of a moment in the past (the clock runs at the colony's local hour).</summary>
    static string When(ColonySnapshot s, double sol)
    {
        double hour = ((s.LocalHour - (s.Sol - sol) * 24) % 24 + 24) % 24;
        return string.Format(EndInv, "sol {0} · {1}", CalendarSol(sol, hour), Cards.Clock(hour));
    }

    static string CauseShort(DeathCause c) => c switch
    {
        DeathCause.Hypoxia => "no oxygen", DeathCause.Co2 => "CO₂ poisoning", DeathCause.Thirst => "thirst", DeathCause.Hunger => "starvation",
        DeathCause.Cold => "cold", DeathCause.Heat => "heat", DeathCause.Exhaustion => "exhaustion", _ => "unknown",
    };

    /// <summary>What killed them in a line, with the reading against its line.</summary>
    public static string Cause(DeathSnap d) => d.Cause switch
    {
        DeathCause.Hypoxia => string.Format(EndInv, "No oxygen: cabin O₂ at {0:0.0} kPa, under the {1:0.0} kPa line", d.Value / 1000, d.Line / 1000),
        DeathCause.Co2 => string.Format(EndInv, "CO₂ poisoning: cabin CO₂ at {0:0.00} kPa, over the {1:0.00} kPa line", d.Value / 1000, d.Line / 1000),
        DeathCause.Thirst => "Thirst: no clean water reached them for days",
        DeathCause.Hunger => "Starvation: no food reached them for days",
        DeathCause.Cold => $"Cold: their home's air at {Why.C(d.Value)}, under the {Why.C(d.Line)} line",
        DeathCause.Heat => $"Heat: their home's air at {Why.C(d.Value)}, over the {Why.C(d.Line)} line",
        DeathCause.Exhaustion => "Exhaustion: sent outside again and again after they collapsed",
        _ => "Died",
    };
}

using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>A dust storm in the console: its row in what needs you (a notice: it has no verb of its own; the hints carry the doable
/// steps), the sun cell's word, and the Power tab's outlook through it. Every number from the snapshot's storm and the forecast's copy.</summary>
public static partial class Deck
{
    /// <summary>The storm that matters now: one on, else the next one warned. Null when none is.</summary>
    public static StormSnap? StormNow(ColonySnapshot s) =>
        s.Storms.FirstOrDefault(x => x.Phase is StormPhase.Rising or StormPhase.Peak or StormPhase.Clearing)
        ?? s.Storms.FirstOrDefault(x => x.Phase == StormPhase.Warned);

    /// <summary>The forecast's outlook through the storm, in a few words: the battery's lowest, the bands cut at their floor, the air and
    /// the cold, deaths. "battery lowest 64% (sol 14, 03:00); industry cut at its floor; air and warmth hold".</summary>
    public static string StormOutlook(ColonySnapshot s, ForecastSnapshot? f)
    {
        if (f == null) return "the forecast is running";
        if (!f.StormSeen) return "beyond the forecast's horizon";
        var parts = new List<string>
        {
            f.StormMinBatteryFrac >= 0.995 ? "the battery stays full" : string.Format(Inv, "battery lowest {0:0}% ({1})", f.StormMinBatteryFrac * 100, ClockAt(s, f, f.StormMinBatterySols)),
        };
        if (f.StormFloorBands.Count > 0) parts.Add($"{string.Join(", ", f.StormFloorBands.Select(Why.Band))} cut at {(f.StormFloorBands.Count == 1 ? "its" : "their")} floor");
        parts.Add(f.StormDeaths > 0 ? $"{Plural(f.StormDeaths, "death")} in it" : "life support holds, nobody harmed");
        return string.Join("; ", parts);
    }

    /// <summary>What needs you: the storm, from its warning to its end. A notice: its doable steps are the hints'.</summary>
    static IEnumerable<Need> StormNeeds(ColonySnapshot s, ForecastSnapshot? f)
    {
        if (StormNow(s) is not { } st) yield break;
        string title = st.Phase switch
        {
            StormPhase.Warned => string.Format(Inv, "{0} in {1:0.0} sols", st.Label, st.StartSol - s.Sol),
            StormPhase.Rising => $"{st.Label} rising",
            StormPhase.Peak => string.Format(Inv, "{0}: sunlight {1:0}%", st.Label, st.Insolation * 100),
            _ => string.Format(Inv, "{0} clearing, clear sol {1:0.0}", st.Label, st.EndSol),
        };
        string what = string.Format(Inv, "sols {0:0.0}-{1:0.0}, sunlight down to {2:0}%, outside work holds{3}. Forecast: {4}",
            st.StartSol, st.EndSol, st.PeakInsolation * 100, st.OutsideHold ? " now" : "", StormOutlook(s, f));
        yield return new Need(title, what, f is { StormDeaths: > 0 } ? Tone.Critical : Tone.Notice, "sun", null);
    }

    /// <summary>The sun cell's small word during a storm or its warning.</summary>
    static (string Aux, Tone Tone) StormAux(ColonySnapshot s) => StormNow(s) is { } st
        ? (st.Phase == StormPhase.Warned ? string.Format(Inv, "storm sol {0:0.0}", st.StartSol) : string.Format(Inv, "storm {0:0}%", st.Insolation * 100), Tone.Notice)
        : ("", Tone.Calm);

    /// <summary>The sun cell's hover rows for a storm.</summary>
    static IEnumerable<DeckRow> StormTip(ColonySnapshot s, ForecastSnapshot? f)
    {
        if (StormNow(s) is not { } st) yield break;
        yield return new DeckRow(st.Label, string.Format(Inv, "sol {0:0.0} to {1:0.0}", st.StartSol, st.EndSol), Tone.Notice);
        yield return new DeckRow("Sunlight at its peak", string.Format(Inv, "{0:0}% of clear sky", st.PeakInsolation * 100));
        yield return new DeckRow("Sunlight now", string.Format(Inv, "{0:0}% of clear sky", st.Insolation * 100));
        yield return new DeckRow("Through it", StormOutlook(s, f));
    }

    /// <summary>The Power tab's life support column: the storm's outlook on the battery, at its top.</summary>
    static DeckRow? StormPowerRow(ColonySnapshot s, ForecastSnapshot? f) => StormNow(s) is { } st
        ? new DeckRow(string.Format(Inv, "{0} sol {1:0.0}-{2:0.0}", st.Label, st.StartSol, st.EndSol),
            f is { StormSeen: true } ? (f.StormMinBatteryFrac >= 0.995 ? "battery full" : string.Format(Inv, "lowest {0:0}%", f.StormMinBatteryFrac * 100)) : "",
            Tone.Notice, "Through the storm: " + StormOutlook(s, f))
        : null;
}

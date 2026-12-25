using MarsColony.Data;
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
    static IEnumerable<Need> StormNeeds(ColonySnapshot s, ForecastSnapshot? f, GameData data)
    {
        if (StormNow(s) is not { } st) yield break;
        string title = st.Phase switch
        {
            StormPhase.Warned => string.Format(Inv, "{0} in {1:0.0} sols", st.Label, st.StartSol - s.Sol),
            StormPhase.Rising => $"{st.Label} rising",
            StormPhase.Peak => string.Format(Inv, "{0}: sunlight {1:0}%", st.Label, st.Insolation * 100),
            _ => $"{st.Label} clearing, clear {SolClock(s, st.EndSol)}",
        };
        string what = string.Format(Inv, "{0} to {1}, sunlight down to {2:0}%, outside work holds{3}. Forecast: {4}",
            SolClock(s, st.StartSol), SolClock(s, st.EndSol), st.PeakInsolation * 100, st.OutsideHold ? " now" : "", StormOutlook(s, f));
        yield return new Need(title, what, f is { StormDeaths: > 0 } ? Tone.Critical : Tone.Notice, "sun", null)
            { Event = true, Of = f != null && StormBites(f, data) ? "power" : null, Joins = f is not { StormDeaths: > 0 } };
    }

    /// <summary>A storm ahead or on that the battery will not carry (hints.json storm_battery_frac).</summary>
    static bool StormBites(ForecastSnapshot f, GameData data) => f.StormSeen && (f.StormMinBatteryFrac < data.Hints.StormBatteryFrac || f.StormFloorBands.Count > 0 || f.StormDeaths > 0);

    /// <summary>The storm a moment of the forecast falls in (or in the night after it), if it is still to come: null when now's own trouble gets there first.</summary>
    static StormSnap? InStorm(ColonySnapshot s, ForecastSnapshot f, double sols)
        => StormNow(s) is { Phase: StormPhase.Warned } st && f.StartSol + sols >= st.StartSol && f.StartSol + sols <= st.EndSol + 1 ? st : null;

    /// <summary>What stands over the sun display while a storm or a flare is on or warned, in place of its name: "STORM 43%", "STORM SOL 14".</summary>
    static string? SunHead(ColonySnapshot s) => FlareAux(s) is { } fa ? fa.Aux.ToUpperInvariant() : StormNow(s) is { } st
        ? st.Phase == StormPhase.Warned ? $"STORM SOL {SolDay(s, st.StartSol)}" : string.Format(Inv, "STORM {0:0}%", st.Insolation * 100) : null;

    /// <summary>The sun cell's hover rows for a storm.</summary>
    static IEnumerable<DeckRow> StormTip(ColonySnapshot s, ForecastSnapshot? f)
    {
        if (StormNow(s) is not { } st) yield break;
        yield return new DeckRow(st.Label, $"{SolClock(s, st.StartSol)} to {SolClock(s, st.EndSol)}", Tone.Notice);
        yield return new DeckRow("Sunlight at its peak", string.Format(Inv, "{0:0}% of clear sky", st.PeakInsolation * 100));
        yield return new DeckRow("Sunlight now", string.Format(Inv, "{0:0}% of clear sky", st.Insolation * 100));
        yield return new DeckRow("Through it", StormOutlook(s, f));
    }

    /// <summary>The Power tab's life support column: the storm's outlook on the battery, at its top.</summary>
    static DeckRow? StormPowerRow(ColonySnapshot s, ForecastSnapshot? f) => StormNow(s) is { } st
        ? new DeckRow($"{st.Label} sol {SolDay(s, st.StartSol)}-{SolDay(s, st.EndSol)}",
            f is { StormSeen: true } ? (f.StormMinBatteryFrac >= 0.995 ? "battery full" : string.Format(Inv, "lowest {0:0}%", f.StormMinBatteryFrac * 100)) : "",
            Tone.Notice, "Through the storm: " + StormOutlook(s, f))
        : null;

    const double ReportSols = 3;   // how long the report stands on the Colony tab after the sky clears (old events aftermath)

    /// <summary>The Colony tab's last column round a storm: what is ready before it, or what it cost for a few sols after. Null: no storm near.</summary>
    static DeckColumn? StormColumn(ColonySnapshot s, ForecastSnapshot? f) => StormNow(s) is { Phase: StormPhase.Warned } st ? StormReady(s, f, st)
        : StormNow(s) == null && s.LastStorm is { } r && s.Sol - r.ToSol < ReportSols ? StormReport(r) : null;

    static DeckColumn StormReady(ColonySnapshot s, ForecastSnapshot? f, StormSnap st)
    {
        DeckRow Row(string name, bool ready, string now, string tip) => new(name, ready ? "ready" : now, ready ? Tone.Good : Tone.Notice, tip);
        var rows = new List<DeckRow>
        {
            Row("Battery full", s.BatteryFrac >= 0.95, string.Format(Inv, "{0:0}%", s.BatteryFrac * 100), "The panels make little in a storm: what the battery holds carries the nights. Switch off what can wait"),
            Row("Panels clean", s.CleaningsOpen == 0, $"{s.CleaningsOpen} dusty", "Nobody cleans panels in a storm, and it lays more dust on them"),
        };
        int out1 = s.Vehicles.Count(v => v.Trip is not (VehicleTrip.None or VehicleTrip.Park));
        if (s.Vehicles.Count > 0) rows.Add(Row("Rovers home", out1 == 0, $"{out1} out", "Outside work stops when the storm is thick"));
        int broken = s.Buildings.Count(b => b.Work == null && !b.Indoor && b.Wear.Any(w => w.Broken));
        rows.Add(Row("Outside repairs", broken == 0, $"{broken} open", "Nobody repairs outside in a storm, unless lives depend on it"));
        if (f is { StormSeen: true }) rows.Add(Row("Forecast", f.StormDeaths == 0 && f.StormFloorBands.Count == 0, string.Format(Inv, "battery to {0:0}%", f.StormMinBatteryFrac * 100), StormOutlook(s, f)));
        return new DeckColumn($"READY FOR THE STORM? SOL {SolDay(s, st.StartSol)}", rows);
    }

    static DeckColumn StormReport(StormReportSnap r)
    {
        var rows = new List<DeckRow>
        {
            new("Battery at its lowest", string.Format(Inv, "{0:0}%", r.BatteryLowest * 100), r.BatteryLowest < 0.2 ? Tone.Warning : Tone.Good, string.Format(Inv, "{0:0}% as it began, {1:0}% as it cleared", r.BatteryBefore * 100, r.BatteryAfter * 100)),
        };
        if (r.Deaths > 0) rows.Insert(0, new DeckRow("Died in it", r.Deaths.ToString(Inv), Tone.Critical));
        foreach (var x in r.Stores)
        {
            double by = x.After - x.Before;
            if (Math.Abs(by) < 0.5) continue;
            string name = x.Resource switch { "o2_bottled" => "O₂ in tanks", "water_clean" => "Clean water", "n2_bottled" => "Buffer gas", "food" => "Food", _ => "Spare parts" };
            rows.Add(new DeckRow(name, (by > 0 ? "+" : "−") + Mass(Math.Abs(by)), Tone.Calm, $"{Mass(x.Before)} as it began, {Mass(x.After)} as it cleared"));
        }
        return new DeckColumn(string.Format(Inv, "THE STORM: {0:0.0} SOLS", r.ToSol - r.FromSol), rows);
    }
}

using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>A dust storm in the console: its row in what needs you (a notice: it has no verb of its own; the hints carry the doable
/// steps), the weather display, and the Power tab's outlook through it. Every number from the snapshot's storm and the forecast's copy.</summary>
public static partial class Deck
{
    /// <summary>The storm that matters now: one on, else the next one warned. Null when none is.</summary>
    public static StormSnap? StormNow(ColonySnapshot s) =>
        s.Storms.FirstOrDefault(x => x.Phase is StormPhase.Rising or StormPhase.Peak or StormPhase.Clearing)
        ?? s.Storms.FirstOrDefault(x => x.Phase == StormPhase.Warned);

    /// <summary>The forecast's outlook through the storm, in a few words: the battery's lowest, the bands cut at their floor, the air and
    /// the cold, deaths. "battery lowest 64% (sol 14, 03:00); everything of Normal priority rests through the dark of it; life support holds".</summary>
    public static string StormOutlook(ColonySnapshot s, ForecastSnapshot? f)
    {
        if (f == null) return "the forecast is running";
        if (!f.StormSeen) return "beyond the forecast's horizon";
        var parts = new List<string>
        {
            f.StormMinBatteryFrac >= 0.995 ? "the battery stays full" : string.Format(Inv, "battery lowest {0:0}% ({1})", f.StormMinBatteryFrac * 100, ClockAt(s, f, f.StormMinBatterySols)),
        };
        if (f.StormFloorBands.Count > 0) parts.Add($"{OfPriority(s, f.StormFloorBands)} rests through the dark of it");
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
        string what = string.Format(Inv, "{0} to {1}, sunlight down to {2:0}%, rovers wait and work outside goes slower{3}. Forecast: {4}",
            SolClock(s, st.StartSol), SolClock(s, st.EndSol), st.PeakInsolation * 100, st.OutsideHold ? " now" : "", StormOutlook(s, f));
        yield return new Need(title, what, f is { StormDeaths: > 0 } ? Tone.Critical : StormNear(s) ? Tone.Notice : Tone.Calm, "weather", null)
            { Event = StormNear(s), Of = f != null && StormBites(f, data) ? "power" : null, Joins = f is not { StormDeaths: > 0 } };
    }

    /// <summary>A storm ahead or on that the battery will not carry (hints.json storm_battery_frac).</summary>
    static bool StormBites(ForecastSnapshot f, GameData data) => f.StormSeen && (f.StormMinBatteryFrac < data.Hints.StormBatteryFrac || f.StormFloorBands.Any(b => BandTone(b) >= Tone.Warning) || f.StormDeaths > 0);

    /// <summary>The storm a moment of the forecast falls in (or in the night after it), if it is still to come: null when now's own trouble gets there first.</summary>
    static StormSnap? InStorm(ColonySnapshot s, ForecastSnapshot f, double sols)
        => StormNow(s) is { Phase: StormPhase.Warned } st && f.StartSol + sols >= st.StartSol && f.StartSol + sols <= st.EndSol + 1 ? st : null;

    /// <summary>The sky now, for the weather display. A flare first (it is the one people run from), then the storm that is on or warned, then the hour.</summary>
    static SkyWords Sky(ColonySnapshot s)
    {
        if (s.Flare is { Active: true } fl)
            return new SkyWords(fl.Big ? "flare" : "flare_small", fl.Phase is FlarePhase.Early or FlarePhase.Warned ? "in " + Lead(s, fl.StartSol) : Lead(s, fl.EndSol) + " left");
        if (StormNow(s) is { } st)
            return st.Phase == StormPhase.Warned ? new SkyWords("storm_coming", "in " + Lead(s, st.StartSol)) : new SkyWords("storm", Lead(s, st.EndSol) + " left");
        return new SkyWords(s.SunElevationDeg > 0 ? "clear_day" : "clear_night", "");
    }

    /// <summary>How long until a sol, as short as it can be said: "2.8 sols", "12 sols", "6 h", "40 min".</summary>
    static string Lead(ColonySnapshot s, double sol)
    {
        double sols = Math.Max(0, sol - s.Sol), h = sols * s.SolS / 3600;
        return sols >= 9.95 ? InSols("{0:0} sols", sols) : sols >= 1 ? string.Format(Inv, "{0:0.#} sol{1}", sols, sols < 1.05 ? "" : "s")
            : h >= 1 ? string.Format(Inv, "{0:0} h", h) : string.Format(Inv, "{0:0} min", Math.Max(1, h * 60));
    }

    /// <summary>A whole number with a real minus, never "−0".</summary>
    static string Whole(double v) => Math.Round(v) is var r && r < 0 ? "−" + (-r).ToString("0", Inv) : Math.Abs(Math.Round(v)).ToString("0", Inv);

    /// <summary>The weather display's hover: what is coming or on, from when to when, the light now and at its worst, whether the battery carries it.</summary>
    static List<DeckRow> WeatherTip(ColonySnapshot s, ForecastSnapshot? f)
    {
        var rows = new List<DeckRow>();
        if (s.Flare is { Active: true } fl)
        {
            rows.Add(new DeckRow("Solar flare", $"{SolClock(s, fl.StartSol)} to {SolClock(s, fl.EndSol)}", fl.Big ? Tone.Critical : Tone.Notice));
            if (fl.NowMsvH > 0) rows.Add(new DeckRow("Radiation outside now", string.Format(Inv, "{0:0.#} mSv an hour", fl.NowMsvH), fl.Big ? Tone.Critical : Tone.Notice));
        }
        if (StormNow(s) is { } st)
        {
            rows.Add(new DeckRow(st.Label, $"{SolClock(s, st.StartSol)} to {SolClock(s, st.EndSol)}", st.Phase == StormPhase.Warned ? Tone.Notice : Tone.Warning));
            rows.Add(new DeckRow("Sunlight at its worst", string.Format(Inv, "{0:0}% of a clear sky", st.PeakInsolation * 100)));
            rows.Add(new DeckRow("Sunlight now", string.Format(Inv, "{0:0}% of a clear sky, {1:0} W/m²", st.Insolation * 100, s.SunlightWm2)));
            bool seen = f is { StormSeen: true };
            rows.Add(new DeckRow("Will the battery last?", !seen ? StormOutlook(s, f) : f!.StormMinBatteryFrac < 0.005 ? $"no, empty {ClockAt(s, f, f.StormMinBatterySols)}"
                : f.StormMinBatteryFrac >= 0.995 ? "yes, it stays full" : string.Format(Inv, "yes, {0:0}% at its lowest ({1})", f.StormMinBatteryFrac * 100, ClockAt(s, f, f.StormMinBatterySols)),
                !seen ? Tone.Calm : f!.StormMinBatteryFrac < 0.005 ? Tone.Critical : Tone.Good));
            if (f is { StormSeen: true } && f.StormFloorBands.Count > 0) rows.Add(new DeckRow("Rests to save power", Cap(OfPriority(s, f.StormFloorBands)), f.StormFloorBands.Any(b => BandTone(b) >= Tone.Warning) ? Tone.Warning : Tone.Calm));
            if (f is { StormSeen: true, StormDeaths: > 0 }) rows.Add(new DeckRow("Deaths in it", f.StormDeaths.ToString(Inv), Tone.Critical));
        }
        else rows.Add(new DeckRow("Sunlight now", string.Format(Inv, "{0:0} W/m²", s.SunlightWm2)));
        rows.Add(new DeckRow("Sun", s.SunElevationDeg > 0 ? string.Format(Inv, "{0:0}° up", s.SunElevationDeg) : "below the horizon"));
        rows.Add(new DeckRow("Outside", Cdeg(s.OutsideK)));
        return rows;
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
            Row("Panels clean", s.CleaningsOpen == 0, $"{s.CleaningsOpen} dusty", "The storm lays dust on them every sol. Somebody can go out and wipe them, storm or not"),
        };
        int out1 = s.Vehicles.Count(v => v.Trip is not (VehicleTrip.None or VehicleTrip.Park));
        if (s.Vehicles.Count > 0) rows.Add(Row("Rovers home", out1 == 0, $"{out1} out", "Nobody drives when the storm is thick. Near the base people work on, slower"));
        int broken = s.Buildings.Count(b => b.Work == null && !b.Indoor && b.Wear.Any(w => w.Broken));
        rows.Add(Row("Outside repairs", broken == 0, $"{broken} open", "Mending goes on near the base in a storm, but a machine that stands now is one less when it counts"));
        if (f is { StormSeen: true }) rows.Add(Row("Forecast", f.StormDeaths == 0 && !f.StormFloorBands.Any(b => BandTone(b) >= Tone.Warning), string.Format(Inv, "battery to {0:0}%", f.StormMinBatteryFrac * 100), StormOutlook(s, f)));
        return new DeckColumn($"READY FOR THE STORM? SOL {SolDay(s, st.StartSol)}", rows) { Key = "storm" };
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

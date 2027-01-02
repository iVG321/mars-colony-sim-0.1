using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>
/// The night power lever, in words: the bands top first with their battery floors (spine.json), who stands in each and who is cut now,
/// the forecast's first floor hit per band and whom it cuts, and the confirm before a power source goes. Nothing here decides: the solver
/// cuts, the forecast runs the same solver ahead, the player bumps a building one band on its card.
/// </summary>
public static partial class Deck
{
    /// <summary>The sol number the clock shows: it turns over at local midnight (the run starts at the laws' start hour on sol 0).</summary>
    public static int CalendarSol(double sol, double localHour) => (int)Math.Ceiling((sol * 24.0 - localHour) / 24.0 - 1e-6);

    /// <summary>A moment in sim sols (the snapshot's Sol: time / sol length, 0 at the run's start) as the top strip's clock reads it:
    /// "sol 4 01:16", or "01:16" when it falls today. The strip's day turns at local midnight, not at the run's start hour.</summary>
    public static string SolClock(ColonySnapshot s, double sol)
        => ClockText(s, sol, Hour24(s.LocalHour + (sol - s.Sol) * 24.0));

    static double Hour24(double h) => (h % 24.0 + 24.0) % 24.0;

    static string ClockText(ColonySnapshot s, double sol, double hour)
    {
        int h = (int)Math.Floor(hour), m = (int)Math.Floor((hour - h) * 60);
        int day = CalendarSol(sol, hour), today = CalendarSol(s.Sol, s.LocalHour);
        string time = string.Format(Inv, "{0:00}:{1:00}", h, m);
        return day == today ? time : $"sol {day} {time}";
    }

    /// <summary>The strip's day number of a moment in sim sols.</summary>
    public static int SolDay(ColonySnapshot s, double sol) => CalendarSol(sol, Hour24(s.LocalHour + (sol - s.Sol) * 24.0));

    /// <summary>A forecast clock as the time of day it falls at: "02:10", or "sol 7 02:10" when that is not today.</summary>
    public static string ClockAt(ColonySnapshot s, ForecastSnapshot f, double sols)
        => ClockText(s, f.StartSol + sols, Hour24(f.StartLocalHour + sols * 24.0));

    /// <summary>Hours (the clock's) from now to a forecast clock; negative when the forecast's start already passed it.</summary>
    public static double HoursFromNow(ColonySnapshot s, ForecastSnapshot f, double sols) => (f.StartSol + sols - s.Sol) * 24.0;

    static string Names(ColonySnapshot s, IReadOnlyList<string> ids, int most)
    {
        var names = ids.Take(most).Select(id => Name(s, id)).ToList();
        if (ids.Count > most) names.Add($"{ids.Count - most} more");
        return string.Join(", ", names);
    }

    /// <summary>The forecast's floor hits within the next sol, for Needs you: "Battery down to 33% at 02:10: Crew quarters, Main Hab wait then".
    /// A hit that is already happening is left out (the cut rows say it). The row opens the first building it cuts: Band up / down is on its card.</summary>
    static IEnumerable<Need> FloorNeeds(ColonySnapshot s, ForecastSnapshot f)
    {
        foreach (var hit in f.FloorHits)
        {
            double h = HoursFromNow(s, f, hit.Sols);
            if (h <= 0.25 || h > 24 || hit.Cut.Count == 0) continue;
            yield return new Need(string.Format(Inv, "Battery down to {0:0}% {1}", s.BandFloors[Array.IndexOf(s.Bands, hit.Band)] * 100, ClockAt(s, f, hit.Sols)),
                $"{OfPriority(s, new[] { hit.Band })} waits then: {Names(s, hit.Cut, 3)}; move a building down (PgDn) or switch one off (X)", BandTone(hit.Band), "battery", hit.Cut[0]) { Of = "power" };
        }
    }

    // ---- the Power tab --------------------------------------------------------------------------------------------

    /// <summary>One column per band, top first: how much battery it leaves, the forecast's first hit of it and whom that cuts, then the buildings that
    /// draw power in it (cut ones first). A row with a building opens its card, where Band up / Band down move it one band.</summary>
    public static IReadOnlyList<DeckColumn> Power(ColonySnapshot s, ForecastSnapshot? f, GameData data)
    {
        double capKwh = s.BatteryCapacityJ / 3.6e6;
        var cutPower = new Dictionary<string, CutSnap>(StringComparer.Ordinal);
        foreach (var c in s.Cuts)
            if (c.Resource == "power" && !c.Spare && !cutPower.ContainsKey(c.BuildingId)) cutPower[c.BuildingId] = c;
        var byId = new Dictionary<string, BuildingSnap>(StringComparer.Ordinal);
        foreach (var b in s.Buildings) byId[b.Id] = b;
        var rests = Resting(s);
        double most = Math.Max(1, s.Buildings.Max(b => b.PowerW));   // the bars are against the hungriest building
        var cols = new List<DeckColumn>();
        for (int i = 0; i < s.Bands.Length; i++)
        {
            string band = s.Bands[i];
            double floor = s.BandFloors[i];
            var rows = new List<DeckRow>();
            if (i == 0 && StormPowerRow(s, f) is { } stormRow) rows.Add(stormRow);
            // how much of the battery it leaves alone, and when that will next leave it dark
            rows.Add(floor >= 1 ? new DeckRow("Uses no battery", "", Tone.Calm, "The power switch stands on Saving: these run while the sun, the wind and the reactors have some over")
                : floor > 0 ? new DeckRow("Stops with the battery at", string.Format(Inv, "{0:0}%", floor * 100), s.BatteryFrac <= floor + 1e-3 ? BandTone(band) : Tone.Calm,
                    string.Format(Inv, "Under this they run on what the sun, the wind and the reactors have over: the last {0:0} kWh are kept for what matters more. The battery holds {1:0}% now", floor * capKwh, s.BatteryFrac * 100))
                : new DeckRow("Uses the battery to the end", "", Tone.Calm, "Nothing is kept back from it"));
            if (s.BandCharges[i] is > 0 and var under && floor < 1)
                rows.Add(new DeckRow("Battery charges first", string.Format(Inv, "under {0:0}%", under * 100), s.BatteryFrac < under ? BandTone(band) : Tone.Calm,
                    string.Format(Inv, "Under {0:0}% what the sun, the wind and the reactors have over goes into the battery first. These get what it can't take", under * 100)));
            var hit = f?.FloorHits.FirstOrDefault(x => x.Band == band);
            var shown = new HashSet<string>(StringComparer.Ordinal);
            if (f == null) rows.Add(new DeckRow("Looking ahead…", ""));
            else if (hit == null)
            {
                if (i == 0 && f.BatteryEmptySols is { } be) rows.Add(new DeckRow("Battery empty", ClockAt(s, f, be), Tone.Critical, "Life support may empty the battery; then it is short"));
                else rows.Add(new DeckRow(InSols("No cuts in {0:0} sols", f.HorizonSols), "", Tone.Good, "The forecast has enough power for all of these"));
            }
            else
            {
                double h = HoursFromNow(s, f, hit.Sols);
                rows.Add(new DeckRow(BandTone(band) < Tone.Warning ? "Next rest" : "Next cut", h <= 0.25 ? "now" : ClockAt(s, f, hit.Sols), BandTone(band), $"The battery is too low for these then: {Names(s, hit.Cut, 8)}"));
                foreach (var id in hit.Cut)
                    if (shown.Count < 40 && shown.Add(id) && byId.TryGetValue(id, out var hb))
                        rows.Add(new DeckRow(hb.Name + BumpMark(hb), rests.Contains(id) ? RestLow(s, hb) : cutPower.ContainsKey(id) ? "dark now" : (BandTone(band) < Tone.Warning ? "rests " : "dark ") + (h <= 0.25 ? "now" : ClockAt(s, f, hit.Sols)),
                            BandTone(band), CutTip(s, hb, cutPower), hb.Id));
            }
            // the buildings drawing in this band (where a bump left them), cut ones first, then by draw
            foreach (var b in s.Buildings.Where(b => (b.BumpedBand ?? b.Band) == band && (b.PowerW > 1 || cutPower.ContainsKey(b.Id) || b.Off))
                         .OrderByDescending(b => cutPower.ContainsKey(b.Id)).ThenByDescending(b => b.PowerW))
            {
                if (!shown.Add(b.Id)) continue;
                bool cut = cutPower.ContainsKey(b.Id);
                rows.Add(new DeckRow(b.Name + BumpMark(b), b.Off ? "off" : rests.Contains(b.Id) ? RestLow(s, b) : cut ? "short" : Kw1(b.PowerW), b.Off ? Tone.Notice : cut ? BandTone(band) : Tone.Calm,
                    CutTip(s, b, cutPower), b.Id) { Bar = b.PowerW > 1 ? Math.Clamp(b.PowerW / most, 0, 1) : null });
            }
            cols.Add(new DeckColumn($"{i + 1}. {Why.Band(s, band).ToUpperInvariant()}", rows));
        }
        return cols;
    }

    /// <summary>Why Band up is greyed out on a building's card.</summary>
    public static string NoBandUp(ColonySnapshot s, BuildingSnap b) => b.BumpedBand == null ? $"{s.BandNames[0]} is the top: nothing goes above life support"
        : b.Bump < 0 ? "Already moved up: that is as far as a building goes"
        : $"{Why.Band(s, b.BumpedBand)} comes right under {s.BandNames[0]}, and that is for life support alone. To leave more for this one, move something else down, switch it off, or build more power";

    static string RestLow(ColonySnapshot s, BuildingSnap b) => Low(Why.RestWord(b, s.Cuts.Where(c => c.BuildingId == b.Id)));

    /// <summary>"▲" bumped up a band, "▼" down, nothing in its own band.</summary>
    static string BumpMark(BuildingSnap b) => b.Bump < 0 ? "  ▲" : b.Bump > 0 ? "  ▼" : "";

    static string CutTip(ColonySnapshot s, BuildingSnap b, Dictionary<string, CutSnap> cutPower)
    {
        string where = b.Bump == 0 ? $"{Why.Band(s, b.BumpedBand ?? b.Band)} priority" : $"Moved {(b.Bump < 0 ? "up" : "down")} to {Why.Band(s, b.BumpedBand ?? b.Band)} priority";
        string now = b.Off ? "switched off by you" : cutPower.TryGetValue(b.Id, out var c)
            ? string.Format(Inv, "short now: gets {0:0.00} of {1:0.00} kW ({2})", c.GotPerS / 1000, c.AskedPerS / 1000, Reason(s.Labels, c.Reason == CutWhy.MinLoad || c.Reason == CutWhy.InputShort ? c.Cause : c.Reason, c.Band, "power"))
            : string.Format(Inv, "drawing {0:0.00} kW", b.PowerW / 1000);
        string lifeSupport = b.Band == "life_support" && b.BumpedBand != null ? "; its life support parts stay on top" : "";
        return $"{where}{lifeSupport}: {now}. Click for its card: Priority up and down (PgUp, PgDn) move it.";
    }

    // ---- the confirm before a power source goes -------------------------------------------------------------------

    /// <summary>The words of the confirm before taking down or switching off a power source, from the what-if forecast (the colony without
    /// it) against the forecast as it stands: what it gives now, when the battery empties, which band floors it brings and whom they cut,
    /// deaths. Null what-if: still running.</summary>
    public static (string Title, string Body, Tone Tone) PowerLoss(ColonySnapshot s, BuildingSnap b, bool takeDown, ForecastSnapshot? now, ForecastSnapshot? without) => PowerLoss(s, new[] { b }, takeDown, now, without);

    /// <summary>The same for many at once.</summary>
    public static (string Title, string Body, Tone Tone) PowerLoss(ColonySnapshot s, IReadOnlyList<BuildingSnap> all, bool takeDown, ForecastSnapshot? now, ForecastSnapshot? without)
    {
        var (it, holds, stops, starts) = all.Count > 1 ? ("them", "They hold", "They stop", "taking them") : ("it", "It holds", "It stops", "taking it");
        string verb = takeDown ? "Take down" : "Switch off";
        string title = $"{verb} {ManyNames(all)}?";
        double makes = all.SelectMany(b => b.Flows).Where(x => x.Resource == "power" && x.PerS > 0).Sum(x => x.PerS);
        var lines = new List<string>();
        if (makes > 1) lines.Add(string.Format(Inv, "{1} {0:0.00} kW now.", makes / 1000, all.Count > 1 ? "They make" : "It makes"));
        else if (all.SelectMany(b => b.Stores).Where(x => x.Resource == "power").ToList() is { Count: > 0 } bats) lines.Add(string.Format(Inv, "{2} {0:0.0} of {1:0.0} kWh.", bats.Sum(x => x.Level) / 3.6e6, bats.Sum(x => x.Capacity) / 3.6e6, holds));
        if (takeDown) lines.Add($"{stops} the moment the crew start {starts} apart.");
        if (without == null) return (title, string.Join("\n", lines.Append($"Running the forecast without {it}…")), Tone.Notice);
        string horizon = InSols("the next {0:0} sols", without.HorizonSols);
        var harm = new List<string>();
        if (without.BatteryEmptySols is { } be && (now?.BatteryEmptySols is not { } nb || be < nb - 1e-3))
            harm.Add(string.Format(Inv, "battery empty in {0:0.0} h ({1})", Math.Max(0, HoursFromNow(s, without, be)), ClockAt(s, without, be)));
        foreach (var hit in without.FloorHits)
        {
            var was = now?.FloorHits.FirstOrDefault(x => x.Band == hit.Band);
            if (was != null && was.Sols <= hit.Sols + 1e-3) continue;   // it came as soon (or sooner) with it standing
            if (hit.Cut.Count == 0) continue;
            harm.Add($"{OfPriority(s, new[] { hit.Band })} waits from {ClockAt(s, without, hit.Sols)}: {Names(s, hit.Cut, 4)}");
        }
        // the cold (or heat) line: new, or more than an hour sooner than the colony as it stands crosses it
        if (without.TempSols is { } ts && (now?.TempSols is not { } nts || ts < nts - 1.0 / 24))
            harm.Add(now?.TempSols is { } was
                ? $"{without.TempWhat} {ClockAt(s, without, ts)} (with it: {ClockAt(s, now, was)})"
                : $"{without.TempWhat} {ClockAt(s, without, ts)}");
        // deaths inside the what-if's own window, even when the long forecast already had them further off: the what-if runs only
        // a couple of sols, so "the same count as before" can mean "they now die tonight"
        if (without.DeathsAhead > 0)
            harm.Add($"{Plural(without.DeathsAhead, "death")} within {horizon}" + (now?.DeathsAhead > 0 && without.DeathsAhead <= now.DeathsAhead
                ? InSols(" (the forecast had them within {0:0} sols)", now.HorizonSols) : ""));
        if (harm.Count == 0) lines.Add($"Without {it} the forecast sees no new harm in {horizon}: no cut, no cold, no deaths.");
        else lines.Add($"Without {it}, in {horizon}:\n• " + string.Join("\n• ", harm));
        return (title, string.Join("\n", lines), without.DeathsAhead > 0 ? Tone.Critical : harm.Count > 0 ? Tone.Warning : Tone.Calm);
    }
}

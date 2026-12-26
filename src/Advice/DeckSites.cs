using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>The known sites round the base (data/expeditions.json): a site's card, its list on the Goals tab, and HALE-9's offer to send a
/// vehicle to the next one. A trip there is the ordinary "drive there"; every number is the snapshot's.</summary>
public static partial class Deck
{
    /// <summary>What a site brings, in words: "80 kg of spare parts, 3 samples for the lab, +6 MS".</summary>
    public static string SiteBrings(ColonySnapshot s, ExpeditionSnap x)
    {
        var parts = x.Gives.Select(g => g.Resource == "patch_kit" ? "hull patch kits" : string.Format(Inv, "{0:0.#} kg of {1}", g.Kg, Why.Res(s.Labels, g.Resource))).ToList();
        if (x.Samples > 0) parts.Add($"{Plural(x.Samples, "sample")} for the lab");
        if (x.Pays > 0) parts.Add(string.Format(Inv, "+{0:0} {1} from Earth", x.Pays, s.Earth?.Unit ?? "MS"));
        return string.Join(", ", parts);
    }

    static string SiteStatus(ExpeditionSnap x) => x.State switch
    {
        SiteState.Home => string.Format(Inv, "brought home, sol {0:0}", x.HomeSol),
        SiteState.Aboard => "on its way home",
        SiteState.Working => string.Format(Inv, "at work, {0} left", Hours(x.WorkS - x.DoneS)),
        SiteState.OnTheWay => "a crew is on its way",
        _ => x.DoneS > 0 ? string.Format(Inv, "half done, {0} left", Hours(x.WorkS - x.DoneS)) : "not visited",
    };

    static double SiteFar(ColonySnapshot s, ExpeditionSnap x)
        => s.Vehicles.Count == 0 ? 0 : Math.Sqrt((x.X - s.Vehicles[0].HomeX) * (x.X - s.Vehicles[0].HomeX) + (x.Y - s.Vehicles[0].HomeY) * (x.Y - s.Vehicles[0].HomeY));

    /// <summary>The vehicle that could go to a site now, with the suited work it would get done there before it has to turn back for the
    /// dark (s): idle at home, a seat for a driver, the charge for there and back. Null: none, or no time left today. An offer leaves out one that
    /// could not get through on its last trip: sending it again every morning helps nobody (the player still can).
    /// morning: the one that could go from first light, with tomorrow's daylight and off its pad a full battery.</summary>
    public static (VehicleSnap Vehicle, double WorkS)? SiteVehicle(ColonySnapshot s, GameData data, ExpeditionSnap x, bool offer = false, bool morning = false)
    {
        if (data.VehicleRules is not { } r || x.State != SiteState.Open) return null;
        double drive = SiteFar(s, x) * r.Need("home_detour");
        (VehicleSnap, double)? best = null;
        foreach (var v in s.Vehicles)
        {
            if (offer && v.Last == VehicleWord.Blocked) continue;
            if (!v.HasSeat || v.Moving || v.Aboard || v.Trip != VehicleTrip.None || drive > (morning ? v.DawnBatteryM : v.ReachBatteryM) || !data.Vehicles.TryGetValue(v.Kind, out var def)) continue;
            double left = (morning ? v.DayS : v.ToDarkS) - r.Need("dark_margin_h") * 3600 - 2 * drive * r.Need("gameplay_slowdown") / def.Drive.Need("speed_m_s");
            double work = Math.Min(left, x.WorkS - x.DoneS);
            if (work >= Math.Min(data.Hints.SiteMinWorkH * 3600, x.WorkS - x.DoneS) && (best == null || work > best.Value.Item2)) best = (v, work);
        }
        return best;
    }

    /// <summary>Why nobody can be sent to a site now, or null when somebody can.</summary>
    public static string? SiteRefusal(ColonySnapshot s, GameData data, ExpeditionSnap x)
        => x.State != SiteState.Open ? $"{x.Label}: {SiteStatus(x)}"
            : SiteVehicle(s, data, x) != null || SiteVehicle(s, data, x, morning: true) != null ? null
            : !s.Vehicles.Any(v => v.HasSeat) ? $"{x.Label}: it takes a rover with a seat"
            : s.Vehicles.All(v => !v.HasSeat || v.Moving || v.Aboard || v.Trip != VehicleTrip.None) ? $"{x.Label}: every rover is out"
            : $"{x.Label}: too far to drive there, work and be back in a day";

    /// <summary>A site's card.</summary>
    public static DeckCard Site(ColonySnapshot s, GameData data, ExpeditionSnap x)
    {
        double far = SiteFar(s, x);
        var tone = x.State is SiteState.Home ? Tone.Calm : x.State is SiteState.Open ? Tone.Notice : Tone.Good;
        var site = new List<DeckRow>
        {
            new("Work there", Hours(x.WorkS), Tone.Calm, "On foot, in their suit, beside the rover. It may take more than one trip") { Bar = x.WorkS > 0 ? x.DoneS / x.WorkS : 0 },
            new("From the base", string.Format(Inv, "{0:0.0} km", far / 1000)),
        };
        var brings = x.Gives.Select(g => new DeckRow(Cap(Why.Res(s.Labels, g.Resource)), string.Format(Inv, "{0:0.#} kg", g.Kg))).ToList();
        if (x.Samples > 0) brings.Add(new DeckRow("Samples", x.Samples.ToString(Inv), Tone.Calm, "For research in the science lab"));
        if (x.Pays > 0) brings.Add(new DeckRow("Earth pays", string.Format(Inv, "+{0:0} {1}", x.Pays, s.Earth?.Unit ?? "MS")));
        return new DeckCard(x.Label, "Known from orbit", Sentence(SiteStatus(x)), tone, x.Words, "Site", new List<DeckColumn> { new("THE SITE", site), new("WHAT COMES HOME", brings) });
    }

    /// <summary>The Goals tab's list of places to go: nearest first, those done last.</summary>
    static DeckColumn? Places(ColonySnapshot s)
    {
        if (s.Sites.Count == 0) return null;
        var rows = s.Sites.OrderBy(x => x.State == SiteState.Home).ThenBy(x => SiteFar(s, x)).Select(x => new DeckRow(x.Label, x.State == SiteState.Home ? "done" : string.Format(Inv, "{0:0.0} km", SiteFar(s, x) / 1000),
            x.State == SiteState.Home ? Tone.Calm : x.State == SiteState.Open ? Tone.Notice : Tone.Good, $"{x.Label}: {SiteStatus(x)}. {x.Words} Brings {SiteBrings(s, x)}. Click to go there", "site:" + x.Id)
            { Bar = x.State == SiteState.Home ? 1 : x.WorkS > 0 ? x.DoneS / x.WorkS : 0 }).ToList();
        return new DeckColumn($"PLACES TO GO: {s.Sites.Count(x => x.State == SiteState.Home)} OF {s.Sites.Count}", rows);
    }

    /// <summary>HALE-9's offer: the nearest open site a rover could work today. Not while a storm is on its way or somebody's life hangs on the crew's time.</summary>
    static Need? SiteOffer(ColonySnapshot s, ForecastSnapshot? f, GameData data)
    {
        if (s.Sol < data.Hints.SiteFromSol || f == null || DoomAhead(f) || StormNow(s) != null || s.Flare is { Active: true }) return null;
        foreach (var x in s.Sites.Where(x => x.State == SiteState.Open).OrderByDescending(x => x.DoneS > 0).ThenBy(x => SiteFar(s, x)))
            if (SiteVehicle(s, data, x, offer: true) is { } go)
                return new Need(x.DoneS > 0 ? $"{x.Label}: half done" : $"{x.Label}, {SiteFar(s, x) / 1000:0.0} km out", $"brings {SiteBrings(s, x)}; {Hours(go.WorkS)} of work today", Tone.Notice, "goals", null)
                { Verb = $"Send the {Low(go.Vehicle.Name)}", Press = "site:" + x.Id };
        return null;
    }
}

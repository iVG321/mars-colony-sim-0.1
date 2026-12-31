using System.Globalization;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>The vehicle card (vehicles step 3): what it is doing, its battery and reach, its driver; while a route is drawn, the route card
/// (distance, hours, battery left, back before dark in red when not).</summary>
public static partial class Deck
{
    /// <summary>How fast somebody in a suit gets home when the rover does not (km/h): only for what its card says about their air.</summary>
    const double WalkHomeKmH = 2.5;

    public static DeckCard Vehicle(ColonySnapshot s, VehicleSnap v, RouteCostSnap? route, int routePoints)
    {
        var tone = v.Status.Contains("could not", StringComparison.Ordinal) || v.Status.Contains("battery low", StringComparison.Ordinal) ? Tone.Warning
            : v.Moving ? Tone.Good : v.Status.StartsWith("waiting", StringComparison.Ordinal) ? Tone.Notice : Tone.Calm;
        string status = v.Moving ? "driving" : v.Docked ? "on its pad" : v.HaulTo != null && !v.Status.Contains("waiting", StringComparison.Ordinal) ? "working" : v.Trip != VehicleTrip.None ? "trip waiting" : "parked";
        string why = Capital(v.Status) + (v.Moving && !double.IsNaN(v.ArriveS) ? string.Format(Inv, "; there in {0}", Hours(v.ArriveS - s.TimeS)) : "")
            + (v.WaitsForLight ? "; a driver walks out then. Stay home (H) calls it off" : "")
            + (v.Last == VehicleWord.TurnedBackBattery && !v.Moving ? "; it turned back last time to keep its battery reserve" : "")
            + (v.Last == VehicleWord.Blocked && !v.Moving ? "; it could not get through last time" : "")
            + (v.Last == VehicleWord.PointsMissed && !v.Moving ? "; it left out points it could not reach last time" : "");
        // who came with it: aboard, or at the holes beside it. Their suits are what counts, the tank is only what they fill up from on the way
        var with = s.Colonists.Where(c => c.Alive && (c.Index == v.DriverIndex || v.Riders.Contains(c.Index) || v.HolesAt >= 0 && c.ToSpot && c.Outside)).ToList();
        double airH = with.Count > 0 ? with.Min(c => c.SuitH) : 0, homeH = Math.Sqrt((v.X - v.HomeX) * (v.X - v.HomeX) + (v.Y - v.HomeY) * (v.Y - v.HomeY)) / 1000 / WalkHomeKmH;
        bool tight = with.Count > 0 && airH < homeH + 1;   // an hour in hand, and that on foot
        var state = new List<DeckRow>
        {
            new("Battery", string.Format(Inv, "{0:0}% · {1:0.0} kWh", v.ChargeFrac * 100, v.ChargeJ / 3.6e6), v.ChargeFrac < 0.3 ? Tone.Warning : Tone.Calm, "Charges on its pad. The charger gets power first, like the air and the water"),
            new("Oxygen", v.O2CapKg <= 0 ? "none" : string.Format(Inv, "{0:0}% · {1:0.00} kg", 100 * v.O2Kg / v.O2CapKg, v.O2Kg), Tone.Calm, "A small tank. Suits fill up from it while they ride. On its pad it fills again from the base's oxygen. Low is no danger while the suits have enough to get home") { Bar = v.O2CapKg > 0 ? v.O2Kg / v.O2CapKg : null, Meter = tight ? Meter.Level : Meter.Progress },
            new("Driver", v.DriverName ?? (v.HasSeat ? "none" : "drives itself"), Tone.Calm, "A colonist who does drive work climbs in by themselves when it has a trip"),
            new("Seats", v.Seats > 1 ? v.RiderNames.Length > 0 ? "with " + string.Join(", ", v.RiderNames) : $"{v.Seats}" : v.HasSeat ? "1" : "none", Tone.Calm, v.Seats > 1 ? $"{(v.Seats == 2 ? "One more comes" : "Up to " + (v.Seats - 1).ToString(Inv) + " more come")} along when there is work at the other end, and everybody aboard works there. Never more than half the people here" : "Only the driver rides in it"),
            new("Driven", string.Format(Inv, "{0:0.0} km", v.OdometerM / 1000)),
        };
        if (with.Count > 0)
            state.Insert(2, new DeckRow("Air in their suits", string.Format(Inv, with.Count > 1 ? "{0:0.0} h at least" : "{0:0.0} h", airH), tight ? Tone.Warning : Tone.Good,
                string.Join(", ", with.Select(c => string.Format(Inv, "{0} {1:0.0} h", FirstName(c.Name), c.SuitH))) + string.Format(Inv, ". On foot it is {0:0.0} h home from here", homeH)));
        if (v.CargoCapKg > 0)
        {
            string to = v.HaulTo != null ? s.Buildings.FirstOrDefault(b => b.Id == v.HaulTo)?.Name ?? v.HaulTo : null!;
            state.Add(new DeckRow("Trailer", string.Format(Inv, "{0:0} of {1:0} kg", v.CargoKg, v.CargoCapKg) + (v.CargoName != null ? " · " + v.CargoName.ToLowerInvariant() : ""), Tone.Calm,
                v.HasSeat ? "Takes heavy kits and spares out to sites too far to walk with a cart. Once there is an ice well or a dig site it fetches from there too. Each trip takes a driver's day time"
                    : "Fetches water from an ice well and spoil from a dig site by itself, when half a load waits there and the base has room"));
            if (v.HaulFrom != null || v.HaulTo != null)
                state.Add(new DeckRow("Haul", (v.HaulFrom != null ? (s.Buildings.FirstOrDefault(b => b.Id == v.HaulFrom)?.Name ?? v.HaulFrom) + " → " : "→ ") + (to ?? "base")));
        }
        if (v.Blade) state.Add(new DeckRow("Blade", v.Status.StartsWith("levelling", StringComparison.Ordinal) ? "at work" : "ready", Tone.Good, "It goes to a new building's site by itself and levels the ground, as fast as twelve people"));
        if (v.Waits != null) state.Add(new DeckRow("Not out", v.Waits, Tone.Notice, "Something out there waits for it, and this is what holds it"));
        if (v.KeepsToTracks)
            state.Add(new DeckRow("Follows tracks", !double.IsNaN(v.TrackShare) ? string.Format(Inv, "{0:0}% of this leg", v.TrackShare * 100) : s.Roads is { } rd && rd.LengthM[2] > 0 ? string.Format(Inv, "{0:0.0} km worn", rd.LengthM[2] / 1000) : "none worn yet",
                s.Roads is { } rw && rw.LengthM[2] > 0 ? Tone.Good : Tone.Notice, "It goes only where wheels have worn the ground into a track. Rovers with a driver wear one by going the same way; a track nobody uses blows over again"));
        else if (!double.IsNaN(v.TrackShare) && v.TrackShare > 0.01)
            state.Add(new DeckRow("On a track", string.Format(Inv, "{0:0}% of this leg", v.TrackShare * 100), Tone.Good, "Worn ground rolls easier: faster, and less battery a metre"));
        if (v.KeepsToTracks) { }   // it takes no survey routes: no row about radar
        else if (v.Radar > 0) state.Add(new DeckRow("Surveys", string.Format(Inv, "ice, {0:0} m each side", v.Radar), Tone.Good, "Its ground radar maps ice as it drives: just drive it over the ground. A find is likely, not sure, until a colonist surveys it on foot"));
        else
        {
            var other = s.Vehicles.FirstOrDefault(x => x.Radar > 0);
            state.Add(new DeckRow("Surveys", other != null ? $"no, take the {other.Name}" : "no, no radar", Tone.Notice, "It has no ground radar, so driving it maps nothing"));
        }
        if (v.KeepSurvey)
            state.Add(new DeckRow("By itself", v.Trip == VehicleTrip.Survey ? "surveying" : double.IsInfinity(v.OpenHintM) && v.Docked ? "every hint scanned" : v.ToDarkS <= 0 ? "goes on at first light" : "goes on when it can",
                v.Trip != VehicleTrip.Survey && double.IsInfinity(v.OpenHintM) && v.Docked ? Tone.Notice : Tone.Good, "It looks for ice by itself: by day it goes round the orbital hints one after the other, whenever it has the charge and the daylight to be back in time"));
        if (v.Cabin) state.Add(new DeckRow("In a flare", string.Format(Inv, "{0:0}% gets in", v.CabinFlareShare * 100), Tone.Calm, "The share of a solar flare's dose that reaches the people inside while it drives. The hull is thin: it still heads home"));
        bool night = v.DrivesAtNight;   // the dark does not stop it
        bool battLimit = night || v.ReachBatteryM <= v.ReachDarkM;
        var reach = new List<DeckRow>
        {
            new("Reach", string.Format(Inv, "{0:0.0} km", (night ? v.ReachBatteryM : Math.Min(v.ReachBatteryM, v.ReachDarkM)) / 1000), Tone.Calm, battLimit ? "Its battery is the limit (keeping the reserve): the dashed ring" : "Daylight is the limit (back before dark): the dashed ring"),
            new("On one charge", double.IsInfinity(v.ReachBatteryM) ? "no battery" : string.Format(Inv, "{0:0.0} km out", v.ReachBatteryM / 1000)),
            night ? new("At night", "drives on", Tone.Good, "It needs no driver and no daylight") : new("Before dark", v.ToDarkS > 0 ? string.Format(Inv, "{0:0.0} km out · dark in {1}", v.ReachDarkM / 1000, Hours(v.ToDarkS)) : "dark now", v.ToDarkS > 0 ? Tone.Calm : Tone.Notice),
        };
        var cols = new List<DeckColumn> { new("VEHICLE", state), new("REACH", reach) };
        if (route is { } r && routePoints > 0)
        {
            var rows = new List<DeckRow>
            {
                new("Points", routePoints.ToString(Inv) + (r.Ok && r.Reached < routePoints ? string.Format(Inv, " · reaches {0}", r.Reached) : ""), r.Ok && r.Reached < routePoints ? Tone.Warning : Tone.Calm, "It follows the line you draw in curves it can drive. A point in the rocks or over a crater rim is left out"),
            };
            if (r.Ok)
            {
                rows.Add(new DeckRow("Distance", string.Format(Inv, "{0:0.0} km", r.LengthM / 1000), Tone.Calm, "Out along the route, then home to a pad"));
                rows.Add(new DeckRow("Time", Hours(r.DurationS)));
                rows.Add(new DeckRow("Battery left", string.Format(Inv, "{0:0}%", r.BatteryLeftFrac * 100), r.KeepsReserve ? Tone.Good : Tone.Critical, r.KeepsReserve ? "Keeps its reserve" : "Under its reserve: it would turn back early"));
                rows.Add(new DeckRow(r.BeforeDark ? "Back by dark" : "NOT back by dark", r.BeforeDark ? Hours(r.ToDarkS - r.DurationS) + " spare" : Hours(r.DurationS - r.ToDarkS) + " late", r.BeforeDark ? Tone.Good : Tone.Critical, r.Morning ? "It leaves at first light: worked out for tomorrow's daylight" : "Crew drive by day; after dark the driver heads home"));
                if (r.Morning) rows.Add(new DeckRow("Leaves", "at first light", Tone.Notice, "It is dark, or too late to be back today: sent now, it waits on its pad for the morning"));
                if (r.TrackShare > 0.01) rows.Add(new DeckRow("On worn ground", string.Format(Inv, "{0:0}%", r.TrackShare * 100), Tone.Good, "The share of the way on a compacted track or a road: faster and cheaper there"));
                if (!r.Through) rows.Add(new DeckRow("Gets through", "no", Tone.Critical, "It cannot find a way: draw round the rocks"));
            }
            else rows.Add(new DeckRow("Working it out", "…"));
            cols.Add(new DeckColumn("ROUTE", rows));
        }
        return new DeckCard(v.Name, v.Radar > 0 ? "Looks for ice as it drives" : v.CargoCapKg > 0 ? "Carries heavy loads" : "Vehicle", Sentence(status), tone, why, "Vehicle", cols);
    }

    /// <summary>What goes by the pointer while a route is drawn: what the line so far costs, and what a click there does.</summary>
    public static OrderIntent RouteWords(VehicleSnap v, RouteCostSnap? route, int points, bool overBase, bool open)
    {
        if (points == 0) return overBase ? new(OrderVerb.Route, "Drag out from here, or click where it should go", true)
            : open ? new(OrderVerb.Route, "Click: drive here", true) : new(OrderVerb.Route, "Rough ground: it keeps beside it", true) { Warns = true };
        bool warns = route is { Ok: true } && !(route.BeforeDark && route.KeepsReserve && route.Through);
        string cost = route is { Ok: true } ? RouteCostWords(route) : "";
        string does = overBase ? "Click: send it" : !open ? "Rough ground: it keeps beside it" : points <= 2 ? "Double click, or click the base: send it" : "";
        if (route is { Ok: true, Morning: true }) cost += " · leaves at first light";
        return new(OrderVerb.Route, cost.Length > 0 && does.Length > 0 ? cost + "\n" + does : cost + does, true) { Warns = warns || !open && !overBase };
    }

    static string RouteCostWords(RouteCostSnap r)
        => string.Format(Inv, "{0:0.0} km · {1} · {2:0}% battery left", r.LengthM / 1000, Hours(r.DurationS), Math.Max(0, r.BatteryLeftFrac) * 100)
            + (!r.Through ? " · NO WAY THROUGH" : !r.KeepsReserve ? " · too far for one charge" : !r.BeforeDark ? " · NOT back by dark" : "");

    /// <summary>The toast when a route or a survey is sent.</summary>
    public static string RouteSent(VehicleSnap v, RouteCostSnap? route, bool survey)
        => route is { Morning: true } ? $"{v.Name}: {(survey ? "the nearest orbital hint is planned" : "route planned")} · leaves at first light" + (route.Ok ? " · " + RouteCostWords(route) : "")
            : $"{v.Name}: {(survey ? "off to survey the nearest orbital hint" : v.Radar > 0 ? "survey route sent" : "route sent")}"
            + (route is { Ok: true } ? " · " + RouteCostWords(route) : "") + (v.HasSeat && !v.Aboard ? " · a driver walks out" : "");

    static string Hours(double seconds)
    {
        double h = Math.Max(0, seconds) / 3600;
        return h < 1 ? string.Format(Inv, "{0:0} min", h * 60) : string.Format(Inv, "{0:0.0} h", h);
    }

    static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}

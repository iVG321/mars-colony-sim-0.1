using System.Globalization;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>The vehicle card (vehicles step 3): what it is doing, its battery and reach, its driver; while a route is drawn, the route card
/// (distance, hours, battery left, back before dark in red when not).</summary>
public static partial class Deck
{
    public static DeckCard Vehicle(ColonySnapshot s, VehicleSnap v, RouteCostSnap? route, int routePoints)
    {
        var tone = v.Status.Contains("could not", StringComparison.Ordinal) || v.Status.Contains("battery low", StringComparison.Ordinal) ? Tone.Warning
            : v.Moving ? Tone.Good : v.Status.StartsWith("waiting", StringComparison.Ordinal) ? Tone.Notice : Tone.Calm;
        string status = v.Moving ? "driving" : v.Docked ? "on its pad" : v.Trip != VehicleTrip.None ? "trip waiting" : "parked";
        string why = Capital(v.Status) + (v.Moving && !double.IsNaN(v.ArriveS) ? string.Format(Inv, "; there in {0}", Hours(v.ArriveS - s.TimeS)) : "")
            + (v.Last == VehicleWord.TurnedBackBattery && !v.Moving ? "; it turned back last time to keep its battery reserve" : "")
            + (v.Last == VehicleWord.Blocked && !v.Moving ? "; it could not get through last time" : "");
        var state = new List<DeckRow>
        {
            new("Battery", string.Format(Inv, "{0:0}% · {1:0.0} kWh", v.ChargeFrac * 100, v.ChargeJ / 3.6e6), v.ChargeFrac < 0.3 ? Tone.Warning : Tone.Calm, "Charges on a pad (the pad's charger is a demand in the life support band)"),
            new("Driver", v.DriverName ?? (v.HasSeat ? "none" : "drives itself"), Tone.Calm, "A colonist who does drive work takes the seat when it has a trip, like a plant seat"),
            new("Driven", string.Format(Inv, "{0:0.0} km", v.OdometerM / 1000)),
        };
        if (v.CargoCapKg > 0)
        {
            string to = v.HaulTo != null ? s.Buildings.FirstOrDefault(b => b.Id == v.HaulTo)?.Name ?? v.HaulTo : null!;
            state.Add(new DeckRow("Trailer", string.Format(Inv, "{0:0} of {1:0} kg", v.CargoKg, v.CargoCapKg), Tone.Calm,
                "Hauls a dig site's spoil to the soil oven when a bin holds half a load and the base has room. Each haul takes a driver's day time"));
            if (v.HaulFrom != null || v.HaulTo != null)
                state.Add(new DeckRow("Haul", (v.HaulFrom != null ? (s.Buildings.FirstOrDefault(b => b.Id == v.HaulFrom)?.Name ?? v.HaulFrom) + " → " : "→ ") + (to ?? "base")));
        }
        if (v.Radar > 0) state.Add(new DeckRow("Surveys", string.Format(Inv, "ice, {0:0} m each side", v.Radar), Tone.Good, "Its ground radar maps ice as it drives: just drive it over the ground. A find is likely, not sure, until a colonist surveys it on foot"));
        else
        {
            var other = s.Vehicles.FirstOrDefault(x => x.Radar > 0);
            state.Add(new DeckRow("Surveys", other != null ? $"no, take the {other.Name}" : "no, no radar", Tone.Notice, "It has no ground radar, so driving it maps nothing"));
        }
        bool battLimit = v.ReachBatteryM <= v.ReachDarkM;
        var reach = new List<DeckRow>
        {
            new("Reach", string.Format(Inv, "{0:0.0} km", Math.Min(v.ReachBatteryM, v.ReachDarkM) / 1000), Tone.Calm, battLimit ? "Its battery is the limit (keeping the reserve): the dashed ring" : "Daylight is the limit (back before dark): the dashed ring"),
            new("On one charge", double.IsInfinity(v.ReachBatteryM) ? "no battery" : string.Format(Inv, "{0:0.0} km out", v.ReachBatteryM / 1000)),
            new("Before dark", v.ToDarkS > 0 ? string.Format(Inv, "{0:0.0} km out · dark in {1}", v.ReachDarkM / 1000, Hours(v.ToDarkS)) : "dark now", v.ToDarkS > 0 ? Tone.Calm : Tone.Notice),
        };
        var cols = new List<DeckColumn> { new("VEHICLE", state), new("REACH", reach) };
        if (route is { } r && routePoints > 0)
        {
            var rows = new List<DeckRow>
            {
                new("Points", routePoints.ToString(Inv) + (r.Ok && r.Reached < routePoints ? string.Format(Inv, " · reaches {0}", r.Reached) : ""), r.Ok && r.Reached < routePoints ? Tone.Warning : Tone.Calm, "A point inside a boulder field or over a crater rim is passed by"),
            };
            if (r.Ok)
            {
                rows.Add(new DeckRow("Distance", string.Format(Inv, "{0:0.0} km", r.LengthM / 1000), Tone.Calm, "Out along the route, then home to a pad"));
                rows.Add(new DeckRow("Time", Hours(r.DurationS)));
                rows.Add(new DeckRow("Battery left", string.Format(Inv, "{0:0}%", r.BatteryLeftFrac * 100), r.KeepsReserve ? Tone.Good : Tone.Critical, r.KeepsReserve ? "Keeps its reserve" : "Under its reserve: it would turn back early"));
                rows.Add(new DeckRow(r.BeforeDark ? "Back by dark" : "NOT back by dark", r.BeforeDark ? Hours(r.ToDarkS - r.DurationS) + " spare" : Hours(r.DurationS - r.ToDarkS) + " late", r.BeforeDark ? Tone.Good : Tone.Critical, "Crew drive by day; after dark the driver heads home"));
                if (!r.Through) rows.Add(new DeckRow("Gets through", "no", Tone.Critical, "It cannot find a way: draw round the rocks"));
            }
            else rows.Add(new DeckRow("Working it out", "…"));
            cols.Add(new DeckColumn("ROUTE", rows));
        }
        return new DeckCard(v.Name, v.Radar > 0 ? "Looks for ice as it drives" : v.CargoCapKg > 0 ? "Carries loads to the base" : "Vehicle", Sentence(status), tone, why, "Vehicle", cols);
    }

    static string Hours(double seconds)
    {
        double h = Math.Max(0, seconds) / 3600;
        return h < 1 ? string.Format(Inv, "{0:0} min", h * 60) : string.Format(Inv, "{0:0.0} h", h);
    }

    static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}

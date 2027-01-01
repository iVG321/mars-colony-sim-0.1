using System.Globalization;
using MarsColony.Host;
using MarsColony.Plan;
using MarsColony.Snapshot;
using MarsColony.World;

namespace MarsColony.Runner;

/// <summary>
/// A player who sends the vehicles out (vehicles step 3's check, --drive): every morning each vehicle at home gets a drawn survey route, a
/// loop of three points round the nearest orbital hint it has not driven yet (as the route tool would send it); a crew member picks up the
/// drive job and goes. Prints every change of a vehicle's status and every radar find. --drive-check SOL: at that sol, the colony is saved and
/// loaded in memory and both run on an hour; they must stay equal (routes are rebuilt on load). Not a test: a way to watch it headless.
/// </summary>
public sealed class DriveBot
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    readonly Dictionary<string, string> _status = new(StringComparer.Ordinal);
    readonly Dictionary<string, int> _sent = new(StringComparer.Ordinal);
    readonly HashSet<int> _hintsTaken = new();
    readonly HashSet<int> _foundSeen = new();
    public int Trips, Finds;

    public void Hour(ColonyHost host, ColonySnapshot s)
    {
        var sc = host.World.Scout;
        foreach (var v in s.Vehicles)
        {
            if (!_status.TryGetValue(v.Id, out var was) || was != v.Status)
            {
                _status[v.Id] = v.Status;
                Console.WriteLine(string.Format(Inv, "  sol {0:0.00} {1:00.0}h  {2} ({3}): {4}  at {5:0},{6:0}  battery {7:0}%  odometer {8:0.0} km{9}",
                    s.Sol, s.LocalHour, v.Id, v.Kind, v.Status, v.X, v.Y, v.ChargeFrac * 100, v.OdometerM / 1000, v.DriverName != null ? "  driver " + v.DriverName : ""));
            }
        }
        if (s.Scout is { } fog)
            foreach (var f in fog.Found)
                if (_foundSeen.Add(f.Index))
                {
                    if (f.ByRadar) Finds++;
                    Console.WriteLine(string.Format(Inv, "  sol {0:0.00}: {1} {2} at {3:0},{4:0}: {5:0}% sure, ~{6:0} t", s.Sol, f.ByRadar ? "RADAR found" : "found", f.Family, f.X, f.Y, f.Confidence * 100, f.WaterKg / 1000));
                }
        if (s.LocalHour < 7 || s.LocalHour > 8) return;
        foreach (var v in s.Vehicles)
        {
            if (v.Trip != VehicleTrip.None || v.Moving || !(v.Docked || v.Status.StartsWith("parked", StringComparison.Ordinal))) continue;
            if (_sent.TryGetValue(v.Id, out int sol) && sol == (int)s.Sol) continue;
            // the nearest hint nobody drove to yet, within half the vehicle's one-charge reach and its daylight reach
            double reach = Math.Min(v.ReachBatteryM, v.ReachDarkM) * 0.8;
            HintSpot? best = null; double bd = double.MaxValue;
            foreach (var h in sc.Hints)
            {
                if (_hintsTaken.Contains(h.Id)) continue;
                double d = Math.Sqrt((h.X - v.X) * (h.X - v.X) + (h.Y - v.Y) * (h.Y - v.Y));
                if (d + h.RadiusM > reach || d >= bd) continue;
                bd = d; best = h;
            }
            if (best is not { } hint) continue;
            _hintsTaken.Add(hint.Id);
            var pts = new List<(double X, double Y)>();
            for (int k = 0; k < 3; k++)
            {
                double a = Math.Atan2(v.Y - hint.Y, v.X - hint.X) + Math.PI * (0.5 + k * 0.5);
                pts.Add((hint.X + Math.Cos(a) * hint.RadiusM * 0.6, hint.Y + Math.Sin(a) * hint.RadiusM * 0.6));
            }
            var cost = host.RouteCost(v.Id, pts);
            Console.WriteLine(string.Format(Inv, "  sol {0:0.00}: {1} route to hint {2} ({3:0} m out): card says {4:0.0} km, {5:0.0} h, battery left {6:0}%, {7}, {8}",
                s.Sol, v.Id, hint.Id, bd, cost.LengthM / 1000, cost.DurationS / 3600, cost.BatteryLeftFrac * 100, cost.BeforeDark ? "back before dark" : "NOT back before dark", cost.Through ? "gets through" : "blocked"));
            host.Order(new VehicleRouteOrder(v.Id, VehicleRouteOrder.Encode(pts)));
            _sent[v.Id] = (int)s.Sol;
            Trips++;
        }
    }

    /// <summary>The save check mid-trip: a copy through a save and a load runs on an hour beside the original; both must stay equal.</summary>
    public static bool Check(ColonyHost host)
    {
        var s = host.Snapshot();
        int moving = s.Vehicles.Count(v => v.Moving);
        var b = host.SaveAndReload();
        bool same0 = host.StateBytes().AsSpan().SequenceEqual(b.StateBytes());
        int ticks = (int)Math.Round(3600 / host.TickS);
        var a = host.SaveAndReload();   // run a copy, not the run itself (its bot orders stay its own)
        a.Step(ticks); b.Step(ticks);
        bool same1 = a.StateBytes().AsSpan().SequenceEqual(b.StateBytes());
        var va = a.Snapshot().Vehicles; var vb = b.Snapshot().Vehicles;
        Console.WriteLine(string.Format(Inv, "  DRIVE SAVE CHECK sol {0:0.00}: {1} vehicles moving; loads back equal: {2}; an hour on, still equal: {3}; first vehicle at {4:0.0},{5:0.0} vs {6:0.0},{7:0.0}",
            s.Sol, moving, same0 ? "yes" : "NO", same1 ? "yes" : "NO", va.Count > 0 ? va[0].X : 0, va.Count > 0 ? va[0].Y : 0, vb.Count > 0 ? vb[0].X : 0, vb.Count > 0 ? vb[0].Y : 0));
        foreach (var v in s.Vehicles)
            if (v.Path is { Count: > 2 } p)
            {
                // the drive a second at a time, as the picture places it: how quick it gets, how long that takes, the hardest jolt
                double top = 0, jolt = 0, was = 0, full = double.NaN; int stops = 0;
                for (double t = 1; t <= p.Duration + 1; t++)
                {
                    var (q, r) = (p.PoseAt(t - 1), p.PoseAt(t));
                    double now = Math.Sqrt((r.X - q.X) * (r.X - q.X) + (r.Y - q.Y) * (r.Y - q.Y));
                    if (now < 0.01 && was >= 0.01) stops++;
                    (top, jolt, was) = (Math.Max(top, now), Math.Max(jolt, Math.Abs(now - was)), now);
                }
                for (double t = 1; t < p.Duration && double.IsNaN(full); t++) { var (q, r) = (p.PoseAt(t - 1), p.PoseAt(t)); if (Math.Sqrt((r.X - q.X) * (r.X - q.X) + (r.Y - q.Y) * (r.Y - q.Y)) > 0.9 * top) full = t; }
                Console.WriteLine(string.Format(Inv, "  DRIVE PACE {0}: {1:0} m in {2:0} s, top {3:0.000} m/s, {4:0} s till nearly that, stands still {5} times, hardest jolt in a second {6:0.0000} m/s ({7:0}% of its top)", v.Id, p.Length, p.Duration, top, full, stops, jolt, 100 * jolt / top));
            }
        return same0 && same1;
    }
}

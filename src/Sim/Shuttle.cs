using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

public sealed partial class Colony
{
    /// <summary>A probe (runner --shuttle): the vehicles of a picture drive in turn from their pads to these places and home again, on nobody's tracks at first, each on the marks of those before.
    /// Every trip's path, out and home, and the marks they leave.</summary>
    public static (List<DrivePath> Legs, List<TrackMark> Marks, List<double> PlanMs) Shuttle(GameData data, MarsColony.World.Land land, ColonySnapshot s, IReadOnlyList<(double X, double Y)> goals, bool followed)
    {
        var legs = new List<DrivePath>(); var marks = new List<TrackMark>(); var ms = new List<double>();
        var rules = data.VehicleRules!; double sol = 1, every = rules.Need("track_spacing_m");
        var cars = s.Vehicles.Where(v => v.PadId != null && s.Buildings.Any(b => b.Id == v.PadId)).ToList();
        for (int k = 0; k < goals.Count; k++)
        {
            int q = k % cars.Count; var vs = cars[q]; var def = data.Vehicles[vs.Kind];
            var car = new RoutePlanner.Car(def, rules, data.Law("mars_gravity"));
            var map = DriveMapFor(data, land, s, def.Drive.Need("max_slope_deg"));
            var pad = s.Buildings.First(b => b.Id == vs.PadId); var pd = data.Buildings[pad.Kind];
            var dock = RoutePlanner.DockOf(pd, pad.X, pad.Y, pad.RotDeg);
            double rev = pd.FootprintD - (pd.Special?.Need("bay_m") ?? 0) / 2 + car.R * 0.25;
            DrivePath Go(Pose at, double back, (double, double)[] to, DockTarget? home)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var path = RoutePlanner.Plan(map, car, at, back, to, home, null, followed ? marks.ToArray() : null);
                ms.Add(clock.Elapsed.TotalMilliseconds);
                double gone = every;
                for (int i = 1; i < path.Count; i++)
                {
                    gone += Math.Sqrt((path.X[i] - path.X[i - 1]) * (path.X[i] - path.X[i - 1]) + (path.Y[i] - path.Y[i - 1]) * (path.Y[i] - path.Y[i - 1]));
                    if (gone < every) continue;
                    gone = 0; marks.Add(new TrackMark { X = (float)path.X[i], Y = (float)path.Y[i], H = (float)path.H[i], Sol = (float)(sol + path.T[i] / s.SolS), WideM = 2, Veh = q });
                }
                sol += path.Duration / s.SolS + 0.05;
                legs.Add(path);
                return path;
            }
            var far = Go(dock.Bay, rev, new[] { goals[k] }, null);
            Go(new Pose(far.X[^1], far.Y[^1], far.H[^1]), 0, Array.Empty<(double, double)>(), dock);
        }
        return (legs, marks, ms);
    }
}

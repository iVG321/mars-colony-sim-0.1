using System.Globalization;
using MarsColony.Host;
using MarsColony.Plan;
using MarsColony.Snapshot;
using MarsColony.World;

namespace MarsColony.Runner;

/// <summary>
/// A player who digs and hauls (vehicles step 5's check, --dig): once the crew (or a rover's radar) have found an icy regolith deposit, it
/// places a dig site on the nearest one where the ground lets it (the same check as the build menu's ghost) and a soil oven by the base,
/// then leaves the colony alone: the robot digs, the haul rover's driver hauls on their own. Prints a line a sol: the pile, the trailer,
/// the hopper, the ice bin, the tailings heap, loads hauled. Not a test: a way to watch the chain run without the game.
/// </summary>
public sealed class HaulBot
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    bool _placedDig, _placedOven;
    public int Hauls { get; private set; }
    /// <summary>Saves mid-haul (loading, then on the way back loaded) load back equal and run on equal (DriveBot.Check).</summary>
    public bool SavesOk { get; private set; } = true;
    readonly HashSet<string> _checked = new();
    readonly Dictionary<string, string> _lastStatus = new();

    public void Hour(ColonyHost host, ColonySnapshot s)
    {
        foreach (var v in s.Vehicles)
        {
            if (_lastStatus.TryGetValue(v.Id, out var was) && was != v.Status)
            {
                if (was.StartsWith("haul: tipping", StringComparison.Ordinal) && !v.Status.StartsWith("haul: tipping", StringComparison.Ordinal)) Hauls++;
                if (v.CargoCapKg > 0 || v.Status.Contains("pad") || was.Contains("parked"))
                    Console.WriteLine(string.Format(Inv, "  sol {0:0.00}: {1}: {2} (battery {3:0}%, cargo {4:0} kg)", s.Sol, v.Id, v.Status, v.ChargeFrac * 100, v.CargoKg));
            }
            _lastStatus[v.Id] = v.Status;
            foreach (var stage in new[] { "haul: loading", "haul: bringing" })
                if (v.Status.StartsWith(stage, StringComparison.Ordinal) && _checked.Add(stage)) { Console.WriteLine($"  mid-haul save check ({stage}):"); SavesOk &= DriveBot.Check(host); }
        }
        if (!_placedOven)
        {
            if (Spots.Find(host.Data, s, "soil_oven", host.World) is { } sp)
            {
                host.Order(new PlaceOrder("soil_oven", sp.X, sp.Y, sp.Rot)); _placedOven = true;
                Console.WriteLine(string.Format(Inv, "  sol {0:0.00}: soil oven placed at {1:0},{2:0}", s.Sol, sp.X, sp.Y));
            }
        }
        if (_placedDig || s.Scout is not { } fog) return;
        var sc = host.World.Scout;
        foreach (var f in fog.Found.Where(f => f.Family == Scouting.IcyRegolith).OrderBy(f => (f.X - sc.HubX) * (f.X - sc.HubX) + (f.Y - sc.HubY) * (f.Y - sc.HubY)))
        {
            for (double r = 0; r <= f.RadiusM && !_placedDig; r += 8)
            {
                int n = r == 0 ? 1 : (int)Math.Ceiling(2 * Math.PI * r / 8);
                for (int k = 0; k < n && !_placedDig; k++)
                {
                    double a = 2 * Math.PI * k / n, x = f.X + r * Math.Cos(a), y = f.Y + r * Math.Sin(a);
                    if (!host.CheckPlace("dig_site", x, y, 0).Ok) continue;
                    host.Order(new PlaceOrder("dig_site", x, y, 0)); _placedDig = true;
                    Console.WriteLine(string.Format(Inv, "  sol {0:0.00}: dig site placed at {1:0},{2:0} on icy regolith ({3:0}% water, {4:0} m out)",
                        s.Sol, x, y, f.WaterFraction * 100, Math.Sqrt((x - sc.HubX) * (x - sc.HubX) + (y - sc.HubY) * (y - sc.HubY))));
                }
            }
            if (_placedDig) break;
        }
    }

    public void Sol(ColonyHost host, ColonySnapshot s)
    {
        string Store(string kind, string res)
        {
            var b = s.Buildings.FirstOrDefault(x => x.Kind == kind);
            if (b == null) return "-";
            if (b.Work != null) return "site";
            var st = b.Stores?.Where(x => x.Resource == res).ToList();
            return st == null || st.Count == 0 ? "-" : st.Sum(x => x.Level).ToString("0", Inv);
        }
        var hauler = s.Vehicles.FirstOrDefault(v => v.CargoCapKg > 0);
        Console.WriteLine(string.Format(Inv, "  dig sol {0:0}: pile ice {1} rock {2} kg | trailer {3:0} kg | hopper ice {4} rock {5} | oven ice bin {6} | tailings {7} | hauls {8} | alive {9}",
            s.Sol, Store("dig_site", "soil_ice"), Store("dig_site", "soil_rock"), hauler?.CargoKg ?? 0, Store("soil_oven", "soil_ice"), Store("soil_oven", "soil_rock"),
            Store("soil_oven", "ice"), Store("soil_oven", "regolith"), Hauls, s.Crew.Alive));
    }
}

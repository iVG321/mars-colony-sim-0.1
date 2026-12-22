using System.Globalization;
using MarsColony.Advice;
using MarsColony.Host;
using MarsColony.Plan;
using MarsColony.Snapshot;
using MarsColony.World;

namespace MarsColony.Runner;

/// <summary>
/// A player who opens the ice outpost (--outpost): places an ice well on the first found glacier the haul rover can get to and every solar tile and
/// battery kit on the pad beside it, leaves the colony alone while a driver builds them and hauls the water, and builds the driverless hauler's pad on the first morning. Prints every change of a
/// hauler's words, a line a sol, and checks a save at each stage (load back equal and run on equal). A way to watch the chain, not a test.
/// </summary>
public sealed class OutpostBot
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    bool _well, _pad;
    readonly HashSet<string> _checked = new();
    readonly Dictionary<string, string> _last = new();
    readonly Dictionary<string, (int Trips, double Kg)> _tipped = new();
    double _stood = double.NaN;
    public bool SavesOk { get; private set; } = true;

    static readonly string[] Stages = { "field work: loading", "field work: bringing", "field work: unloading", "works on", "haul: loading", "haul: bringing" };

    // what it costs and brings, sampled once an hour: driver hours building and looking after it, driver hours hauling, water tipped at home, power it used
    double _buildH, _haulH, _homeKg, _drivenKg, _kwh;
    readonly Dictionary<string, double> _held = new();

    void Count(ColonySnapshot s)
    {
        foreach (var v in s.Vehicles.Where(v => v.CargoCapKg > 0))
        {
            if (v.DriverName != null) { if (v.Status.StartsWith("field work", StringComparison.Ordinal)) _buildH++; else if (v.Trip != VehicleTrip.None) _haulH++; }
            double kg = v.CargoRes == "water_clean" ? v.CargoKg : 0, was = _held.GetValueOrDefault(v.Id);
            if (kg < was) { _homeKg += was - kg; if (v.HasSeat) _drivenKg += was - kg; }
            _held[v.Id] = kg;
        }
        if (s.Buildings.FirstOrDefault(b => b.Kind == "ice_well") is { } w) _kwh += w.Flows.Where(f => f.Resource == "power" && f.PerS < 0).Sum(f => -f.PerS) / 1000;
    }

    public void Total(double sol)
        => Console.WriteLine(string.Format(Inv, "outpost total to sol {0:0}: {1:0} kg of water home ({2:0} kg by the driverless hauler), {3:0} driver-hours building and tending, {4:0} hauling, {5:0} kWh from its own panels ({6:0.00} kWh a kg home)",
            sol, _homeKg, _homeKg - _drivenKg, _buildH, _haulH, _kwh, _homeKg > 0 ? _kwh / _homeKg : 0));

    public void Hour(ColonyHost host, ColonySnapshot s)
    {
        Count(s);
        foreach (var v in s.Vehicles.Where(v => v.CargoCapKg > 0))
        {
            string words = v.Status + (v.Waits != null ? " | " + v.Waits : "");
            if (_last.TryGetValue(v.Id, out var was) && was != words && s.Sol < 45)
                Console.WriteLine(string.Format(Inv, "  sol {0:0.00}: {1}: {2} (battery {3:0}%, {4:0} kg {5}{6})", s.Sol, v.Id, words, v.ChargeFrac * 100, v.CargoKg, v.CargoName ?? "-",
                    double.IsNaN(v.TrackShare) ? "" : string.Format(Inv, ", {0:0}% on a track, leg {1:0.0} h", v.TrackShare * 100, v.Path!.Duration / 3600)));
            var t = _tipped.GetValueOrDefault(v.Id);
            if (t.Kg > 100 && v.CargoKg < 1) t.Trips++;
            _tipped[v.Id] = (t.Trips, v.CargoRes == "water_clean" ? v.CargoKg : 0);
            _last[v.Id] = words;
            foreach (var stage in Stages)
                if (words.Contains(stage, StringComparison.Ordinal) && _checked.Add((v.HasSeat ? "" : "driverless ") + stage))
                { Console.WriteLine($"  save check ({(v.HasSeat ? "" : "driverless ")}{stage}):"); SavesOk &= DriveBot.Check(host); }
        }
        if (!_pad && Spots.Find(host.Data, s, "auto_hauler_pad", host.World) is { } sp)
        {
            host.Order(new PlaceOrder("auto_hauler_pad", sp.X, sp.Y, sp.Rot)); _pad = true;
            Console.WriteLine(string.Format(Inv, "  sol {0:0.00}: driverless hauler's pad placed at {1:0},{2:0}", s.Sol, sp.X, sp.Y));
        }
        if (_well) { Power(host, s); return; }
        if (s.Scout is not { } fog) return;
        var sc = host.World.Scout;
        foreach (var f in fog.Found.Where(f => f.Family == Scouting.BuriedGlacier).OrderByDescending(f => sc.Deposits[f.Index].WaterKg))
            for (double r = 0; r <= f.RadiusM && !_well; r += 8)
                for (int k = 0, n = r == 0 ? 1 : (int)Math.Ceiling(2 * Math.PI * r / 8); k < n && !_well; k++)
                {
                    double a = 2 * Math.PI * k / n, x = f.X + r * Math.Cos(a), y = f.Y + r * Math.Sin(a);
                    var c = host.CheckPlace("ice_well", x, y, 0);
                    if (!c.Ok) continue;
                    host.Order(new PlaceOrder("ice_well", x, y, 0)); _well = true;
                    Console.WriteLine(string.Format(Inv, "  sol {0:0.00}: ice well placed at {1:0},{2:0} ({3:0} m out, {4:0.0} crew-hours of levelling)", s.Sol, x, y,
                        Math.Sqrt((x - sc.HubX) * (x - sc.HubX) + (y - sc.HubY) * (y - sc.HubY)), c.Level.WorkS / 3600));
                }
    }

    int _tiles = -1, _banks;

    /// <summary>The kits on the pad when the well is placed go beside it: batteries first, then rows of tiles.</summary>
    void Power(ColonyHost host, ColonySnapshot s)
    {
        if (_tiles == 0 && _banks == 0 || s.Buildings.FirstOrDefault(b => b.Kind == "ice_well") is not { } w) return;
        if (_tiles < 0)
        {
            int Kits(string kind) => (int)Math.Round(s.Stores.Where(x => x.Resource == "kit_" + kind).Sum(x => x.Level) / host.Data.Buildings[kind].Cost.KitKg);
            _tiles = Kits("solar_tile"); _banks = Kits("battery_bank");
            Console.WriteLine($"  beside the well: {_tiles} solar tiles, {_banks} batteries");
        }
        for (double y = -22; y <= 22; y += 1)
            for (double x = -22; x <= 22; x += 1)
            {
                string? kind = _banks > 0 ? "battery_bank" : _tiles > 0 ? "solar_tile" : null;
                if (kind == null) return;
                var c = host.CheckPlace(kind, w.X + x, w.Y + y, 0);
                if (!c.Ok || c.Field != w.Id) continue;
                host.Order(new PlaceOrder(kind, w.X + x, w.Y + y, 0)); host.ApplyOrders();
                if (_banks > 0) _banks--; else _tiles--;
            }
        _tiles = _banks = 0;
    }

    public void Sol(ColonyHost host, ColonySnapshot s)
    {
        var w = s.Buildings.FirstOrDefault(b => b.Kind == "ice_well");
        if (w is { Work: null } && double.IsNaN(_stood)) { _stood = s.Sol; Console.WriteLine($"  sol {s.Sol:0.0}: THE WELL STANDS"); }
        var field = s.Buildings.Where(b => w != null && b.FieldOf == w.Id).ToList();
        string site = w == null ? "no well" : w.Work is { } k ? string.Format(Inv, "well site {0:0}/{1:0} kg, {2:0.0}/{3:0.0} h", k.KitKg, k.KitNeedKg, k.DoneS / 3600, k.NeedS / 3600)
            : string.Format(Inv, "well tank {0:0} kg, battery {1:0}%, pool {3:0}% {4}{5:0.0} m down, {6} of its power built, dust {2:0}%", w.Stores?.Where(x => x.Resource == "water_clean").Sum(x => x.Level) ?? 0,
                100 * (field.SelectMany(b => b.Stores).Where(x => x.Resource == "power").Sum(x => x.Level / x.Capacity)), (field.Count > 0 ? field.Min(b => b.Dust) : 1) * 100,
                w.Pool!.HeatFrac * 100, w.Pool.Frozen ? "FROZEN " : "", w.Pool.DepthM, $"{field.Count(b => b.Work == null)}/{field.Count}");
        double tank = s.Stores.Where(x => x.Resource == "water_clean").Sum(x => x.Level);
        var len = s.Roads?.LengthM ?? new double[4];
        Console.WriteLine(string.Format(Inv, "  outpost sol {0:0}: {1} | base clean water {2:0} kg | prints {3:0} m, track {4:0} m, road {5:0} m | loads {6} | alive {7}", s.Sol, site, tank, len[1], len[2], len[3],
            string.Join(", ", _tipped.Select(t => $"{t.Key} {t.Value.Trips}")), s.Crew.Alive));
    }
}

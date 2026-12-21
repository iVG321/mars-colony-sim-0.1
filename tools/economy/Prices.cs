namespace MarsColony.Economy;

/// <summary>What one unit of a converter's main output costs, all in, in Mission Support (Earth's only price list): its kit spread over the
/// horizon, the power, crew time, inputs and spares it eats. Mars materials and power are priced by the cheapest way the colony has to make them,
/// crew time by what a colonist costs to keep alive per working hour. One fixed point, no made-up prices.</summary>
public sealed class Prices
{
    public sealed record Row(string Kind, string Conv, string Res, double PerBuilding, double Price, double Earth, double Power, double Work, double Materials, double Spares,
        double KitKgPerUnit, double KwPerUnit, double HoursPerUnit, double M2PerUnit, bool Orderable, bool Estimated);

    readonly Catalog c;
    public Dictionary<string, double> Of { get; } = new(StringComparer.Ordinal);   // MS per kg (per kWh for power, per bunk-sol for bunks)
    public double HourMs { get; private set; }
    public double BatteryMsPerKwh { get; private set; }
    public List<Row> Rows { get; } = new();

    readonly double _digM3PerH;

    public Prices(Catalog c)
    {
        this.c = c;
        _digM3PerH = c.Data.Crew.Need("dig_m3_per_crew_h");
        foreach (var (r, e) in c.EarthSells) Of[r] = e.MsPerKg;
        for (int round = 0; round < 60; round++) Round(final: false);
        Round(final: true);
    }

    public double P(string r) => Of.TryGetValue(r, out var v) ? v : double.PositiveInfinity;

    /// <summary>What a building costs to stand up: its Earth kit, its Mars materials, and the crew's hours to build it (its digging
    /// included, at crew.json dig_m3_per_crew_h: habitats, 12-21), at a working hour's keep.</summary>
    public double Capex(Unit u) => (u.Ms ?? u.MsEstimate) + u.Def.Cost.Local.Sum(l => l.Value * Fin(P(l.Key))) + BuildHours(u) * Fin(HourMs);
    public double BuildHours(Unit u) => u.Def.Cost.CrewHours + (u.Def.Cost.DigM3 > 0 ? u.Def.Cost.DigM3 / _digM3PerH : 0);
    static double Fin(double v) => double.IsFinite(v) ? v : 0;

    /// <summary>Spares a building of this kind wears through a sol with its converters at these duties (kg).</summary>
    public static double SparesPerSol(Catalog c, Unit u, Func<Conv, double> duty, double genShare)
    {
        double kg = 0;
        foreach (var w in u.Wear)
        {
            double run = w.Of != null ? u.Convs.Where(x => x.Name == w.Of).Select(duty).DefaultIfEmpty(0).Max()
                : u.Convs.Count > 0 ? u.Convs.Select(duty).Max() : genShare;
            kg += w.SparesKg * run * c.HoursPerSol / w.LifeH;
        }
        return kg;
    }

    public static double RepairHoursPerSol(Catalog c, Unit u, Func<Conv, double> duty, double genShare)
    {
        double h = 0;
        foreach (var w in u.Wear)
        {
            double run = w.Of != null ? u.Convs.Where(x => x.Name == w.Of).Select(duty).DefaultIfEmpty(0).Max()
                : u.Convs.Count > 0 ? u.Convs.Select(duty).Max() : genShare;
            h += w.RepairH * run * c.HoursPerSol / w.LifeH;
        }
        return h;
    }

    void Round(bool final)
    {
        var next = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var (r, e) in c.EarthSells) next[r] = e.MsPerKg;
        double spareMs = Fin(P("spares"));
        // a colonist's keep a sol, per working hour: what they eat, drink and breathe, and a share of a bunk
        var body = c.Body;
        double keep = (body.Food * Fin(P("food")) + body.Water * Fin(P("water_clean")) + body.O2 * Fin(P("o2"))) * c.SolS + Fin(P("bunks"));
        HourMs = keep / (c.DayShare * c.HoursPerSol);
        var battery = c.Units.Values.Where(u => u.StorageKwh > 0 && u.Orderable).OrderBy(u => Capex(u) / u.StorageKwh).FirstOrDefault();
        BatteryMsPerKwh = battery != null ? Capex(battery) / battery.StorageKwh : 0;
        if (final) Rows.Clear();

        foreach (var u in c.Units.Values)
        {
            double capexSol = Capex(u) / c.HorizonSols;
            // power: a steady kWh a sol through the worst sol, its batteries included
            if (u.FirmKw > 0)
            {
                double firmKwh = u.FirmKw * c.HoursPerSol;
                double genShare = u.GenAvgKwh / Math.Max(1e-9, u.GenPeakKw * c.HoursPerSol);
                double spares = SparesPerSol(c, u, _ => 0, genShare) * spareMs, hours = RepairHoursPerSol(c, u, _ => 0, genShare) * HourMs;
                double batt = u.BattKwhPerUnit * BatteryMsPerKwh / c.HorizonSols;
                double price = (capexSol + batt + spares + hours) / firmKwh;
                if (u.Orderable && price < next.GetValueOrDefault("power", double.PositiveInfinity)) next["power"] = price;
                if (final) Rows.Add(new Row(u.Kind, u.Def.Name, "power", firmKwh, price, (capexSol + batt) / firmKwh, 0, hours / firmKwh, 0, spares / firmKwh,
                    (u.Def.Cost.KitKg + u.BattKwhPerUnit / Math.Max(1e-9, battery?.StorageKwh ?? 1) * (battery?.Def.Cost.KitKg ?? 0)) / (firmKwh * c.HorizonSols), 0,
                    RepairHoursPerSol(c, u, _ => 0, genShare) / firmKwh, u.AreaM2 / firmKwh, u.Orderable, u.Ms == null));
            }
            if (u.Bunks > 0)
            {
                double loads = (u.PlaceKwh + u.Convs.Where(x => x.Role == "load").Sum(x => x.PowerKwh)) * Fin(P("power"));
                double price = (capexSol + loads) / u.Bunks;
                if (u.Orderable && price < next.GetValueOrDefault("bunks", double.PositiveInfinity)) next["bunks"] = price;
                if (final) Rows.Add(new Row(u.Kind, u.Def.Name, "bunks", u.Bunks, price, capexSol / u.Bunks, loads / u.Bunks, 0, 0, 0, u.Def.Cost.KitKg / c.HorizonSols / u.Bunks,
                    (u.PlaceKwh + u.Convs.Where(x => x.Role == "load").Sum(x => x.PowerKwh)) / c.HoursPerSol / u.Bunks, 0, u.AreaM2 / u.Bunks, u.Orderable, u.Ms == null));
            }
            foreach (var cv in u.Convs)
            {
                string? res = cv.Role == "make" ? cv.Main : cv.Role == "drain" ? cv.In.Keys.FirstOrDefault(k => k != "power") is { } d ? "removed:" + d : null : null;
                if (res == null) continue;
                double outSol = (cv.Role == "make" ? cv.Out[cv.Main!] : cv.In[res[8..]]) * cv.MaxDuty;
                if (outSol <= 0) continue;
                double power = cv.PowerKwh * cv.MaxDuty * Fin(P("power"));
                double mats = cv.In.Where(x => x.Key != "power" && (cv.Role != "drain" || "removed:" + x.Key != res)).Sum(x => x.Value * cv.MaxDuty * Fin(P(x.Key)));
                double seatH = cv.Operated ? u.OperateSeats * cv.MaxDuty * 24 * (c.HoursPerSol / 24) : 0;
                double hours = (seatH + RepairHoursPerSol(c, u, x => x == cv ? cv.MaxDuty : 0, 0)) * HourMs;
                double spares = SparesPerSol(c, u, x => x == cv ? cv.MaxDuty : 0, 0) * spareMs;
                // a home's converters come with its bunks: the kit is paid for by the bunks
                double earth = u.Bunks > 0 ? 0 : capexSol;
                double price = (earth + power + mats + hours + spares) / outSol;
                if (u.Orderable && cv.Role == "make" && price < next.GetValueOrDefault(res, double.PositiveInfinity)) next[res] = price;
                if (final) Rows.Add(new Row(u.Kind, cv.Name, res, outSol, price, earth / outSol, power / outSol, hours / outSol, mats / outSol, spares / outSol,
                    (u.Bunks > 0 ? 0 : u.Def.Cost.KitKg / c.HorizonSols) / outSol, cv.PowerKwh * cv.MaxDuty / c.HoursPerSol / outSol,
                    (seatH + RepairHoursPerSol(c, u, x => x == cv ? cv.MaxDuty : 0, 0)) / outSol, (u.Bunks > 0 ? 0 : u.AreaM2) / outSol, u.Orderable, u.Ms == null));
            }
        }
        foreach (var (r, v) in next) Of[r] = v;
    }
}

using System.Globalization;
using System.Text.Json;

namespace MarsColony.Economy;

/// <summary>The numbers the page draws, rounded for the eye only (the solve keeps full precision).</summary>
public static class Json
{
    static double R(double v) => v == 0 || !double.IsFinite(v) ? 0 : double.Parse(v.ToString("G5", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
    static Dictionary<string, double> D(IEnumerable<KeyValuePair<string, double>> d) => d.Where(x => Math.Abs(x.Value) > 1e-9).ToDictionary(x => x.Key, x => R(x.Value));

    public static string Build(Catalog c, Prices p, List<Bom> runs, string dataHash)
    {
        var d = c.Data;
        var resIds = c.Units.Values.SelectMany(u => u.Convs.SelectMany(cv => cv.In.Keys.Concat(cv.Out.Keys))).Concat(d.Resources.Keys.Where(k => !d.Resources[k].IsKit))
            .Concat(new[] { "bunks" }).Distinct().ToList();
        // the tree: every resource some building makes, its ways side by side (smallest output per building first), and Earth when it sells it
        var ladders = p.Rows.GroupBy(r => r.Res).Select(g =>
        {
            var rows = g.OrderBy(r => r.PerBuilding).ToList();
            double prev = double.NaN;
            var outRows = rows.Select(r =>
            {
                double step = double.IsFinite(prev) && prev > 0 && r.Orderable ? r.Price / prev - 1 : double.NaN;
                if (r.Orderable) prev = r.Price;
                return new
                {
                    kind = r.Kind, conv = r.Conv, perBuilding = R(r.PerBuilding), price = R(r.Price), earth = R(r.Earth), power = R(r.Power), work = R(r.Work), materials = R(r.Materials),
                    spares = R(r.Spares), kitKg = R(r.KitKgPerUnit), kw = R(r.KwPerUnit), hours = R(r.HoursPerUnit), m2 = R(r.M2PerUnit), orderable = r.Orderable, estimated = r.Estimated,
                    step = double.IsFinite(step) ? Math.Round(step, 3) : (double?)null,
                };
            }).ToList();
            return new { res = g.Key, earth = c.EarthSells.TryGetValue(g.Key, out var e) ? R(e.MsPerKg) : (double?)null, earthLabel = c.EarthSells.TryGetValue(g.Key, out var e2) ? e2.Label : null, rows = outRows };
        }).ToList();
        // what only Earth sells: a row with no Mars way at all (a dead end in the tree)
        foreach (var (r, e) in c.EarthSells.Where(x => ladders.All(l => l.res != x.Key)))
            ladders.Add(new { res = r, earth = (double?)R(e.MsPerKg), earthLabel = (string?)e.Label, rows = ladders.Take(0).SelectMany(l => l.rows).ToList() });

        var data = new
        {
            meta = new
            {
                when = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), dataHash, solHours = R(c.HoursPerSol), dayShare = R(c.DayShare), horizonSols = R(c.HorizonSols),
                windowSols = R(c.WindowSols), cargoKg = R(c.CargoPerWindowKg), o2PerCrew = R(c.Body.O2 * c.SolS), hourMs = R(p.HourMs), batteryMsPerKwh = R(p.BatteryMsPerKwh),
                coldestK = R(c.WorstOutsideMeanK), sizes = c.CrewSizes,
            },
            res = resIds.ToDictionary(r => r, r => new
            {
                name = r == "bunks" ? "Bunks" : r.StartsWith("removed:", StringComparison.Ordinal) ? Name(d, r[8..]) + " removed" : Name(d, r),
                unit = r == "power" ? "kWh" : r == "bunks" ? "bunk" : "kg", price = R(p.P(r)),
            }),
            removed = p.Rows.Where(r => r.Res.StartsWith("removed:", StringComparison.Ordinal)).Select(r => r.Res).Distinct().ToDictionary(r => r, r => Name(d, r[8..]) + " removed"),
            units = c.Units.Values.ToDictionary(u => u.Kind, u => new
            {
                name = u.Def.Name, family = u.Def.Family, blurb = u.Def.Blurb, given = u.Given, freeKits = u.GivenKits, orderable = u.Orderable, ms = u.Ms, msEst = R(u.MsEstimate),
                kitKg = R(u.Def.Cost.KitKg), local = D(u.Def.Cost.Local), buildH = R(u.Def.Cost.CrewHours), m2 = R(u.AreaM2), bunks = u.Bunks, room = u.Room,
                seats = u.OperateSeats, tend = u.TendSeats, storage = R(u.StorageKwh),
                gen = u.FirmKw > 0 ? new { worst = R(u.GenWorstKwh), avg = R(u.GenAvgKwh), peak = R(u.GenPeakKw), firm = R(u.FirmKw), battery = R(u.BattKwhPerUnit) } : null,
                convs = u.Convs.Select(cv => new { name = cv.Name, role = cv.Role, main = cv.Main, @in = D(cv.In), @out = D(cv.Out), vent = D(cv.Vent), intake = D(cv.Intake), operated = cv.Operated, maxDuty = R(cv.MaxDuty) }),
                wear = R(Prices.SparesPerSol(c, u, cv => cv.MaxDuty, u.GenPeakKw > 0 ? u.GenAvgKwh / (u.GenPeakKw * c.HoursPerSol) : 0)),
            }),
            ladders,
            runs = runs.Select(b => new
            {
                crew = b.Crew, marsFirst = b.MarsFirst, asLanded = b.AsLanded, load = R(b.LoadKw), firm = R(b.FirmKw), battNeed = R(b.BatteryNeedKwh), battHave = R(b.BatteryHaveKwh), crewAvail = R(b.CrewAvailH),
                crewHours = D(b.CrewHours), power = D(b.PowerByFamily), heaters = D(b.HeaterKw), earthKg = R(b.EarthKgWindow), earthMs = R(b.EarthMsWindow),
                kitKg = R(b.KitKgNew), kitMs = R(b.KitMsNew), ground = R(b.GroundM2), spares = R(b.SparesKgSol), locks = R(b.LocksNeeded), lockCycles = R(b.LockCycles),
                lines = b.Lines().Select(l => new { kind = l.Kind, n = l.Count, given = l.Given, freeKits = l.FreeKits, duty = R(l.Duty), job = l.For }),
                duty = c.Units.Values.Where(u => b.Count.GetValueOrDefault(u.Kind) > 0).ToDictionary(u => u.Kind, u => u.Convs.Select(cv => R(b.Duty(cv)))),
                made = D(b.Made), used = D(b.Used), import = D(b.Import), vented = D(b.Vented), piles = D(b.Piles), shortOf = D(b.Short),
                o2 = b.O2.Select(o => new { source = o.Source, kind = o.Kind, kg = R(o.KgSol), full = R(o.FullKgSol) }),
                issues = b.Issues.Select(i => new { level = i.Level, text = i.Text, kind = i.Kind, res = i.Res }),
            }),
        };
        return JsonSerializer.Serialize(data);
    }

    static string Name(MarsColony.Data.GameData d, string r) => d.Resources.TryGetValue(r, out var x) ? x.Name : r == "bunks" ? "Bunks" : r;
}

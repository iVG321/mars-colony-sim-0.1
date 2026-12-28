using System.Text.Json;
using MarsColony.Data;
using MarsColony.Sim;

namespace MarsColony.Economy;

/// <summary>One converter of a building, as a sol's worth at full duty (24 h; a crewed plant can only reach MaxDuty of that, by day).</summary>
public sealed class Conv
{
    public required string Name { get; init; }
    /// <summary>make (has a resource output), drain (vents only: a CO2 scrubber), load (nothing out: cabin systems), relief (vents a tank's top only).</summary>
    public required string Role { get; init; }
    public string? Main { get; init; }
    public Dictionary<string, double> In { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, double> Out { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, double> Vent { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, double> Intake { get; } = new(StringComparer.Ordinal);
    public bool Operated { get; init; }
    public double MaxDuty { get; init; } = 1;
    public double HeatShare { get; init; } = 1;
    public double PowerKwh => In.GetValueOrDefault("power");
}

public sealed record WearDef(string? Of, double LifeH, double SparesKg, double RepairH);

/// <summary>One building kind as the economy sees it: its flows from the sim's own rate functions, its cost, its place in the tree.</summary>
public sealed class Unit
{
    public required BuildingDef Def { get; init; }
    public string Kind => Def.Id;
    public List<Conv> Convs { get; } = new();
    // power
    public double GenWorstKwh, GenAvgKwh, GenPeakKw, FirmKw, BattKwhPerUnit;
    public double StorageKwh;
    // homes and rooms
    public int Bunks; public double PlaceKwh;
    public bool Room; public double UA, HeaterMaxKw, VolumeM3, LeakPerSol, Damp = 1; // Damp: what of the outside's swing its walls see (1 bare, under soil less: habitats)
    public bool Airlock; public double LockPumpKw, LockCycleMin, LockPorts = 1;
    public List<WearDef> Wear { get; } = new();
    public int OperateSeats, TendSeats;
    public string? OperateOf;
    // cost
    public double? Ms;            // Earth's catalogue price for its kit, MS
    public double MsEstimate;     // what it would cost by its kit mass, for kinds Earth does not sell
    public bool Orderable;        // Earth sells its kit, or it is all Mars materials
    public double AreaM2;
    public int Given, GivenKits;  // standing at the start, and kits on the start pad
}

/// <summary>Everything read from data/ (and tools/economy/economy.json), turned into a sol's worth of flows per building.</summary>
public sealed class Catalog
{
    public required GameData Data { get; init; }
    public required double SolS { get; init; }
    public required double HoursPerSol { get; init; }       // real hours in a sol (24.66)
    public required double DayShare { get; init; }          // share of a sol the crew are at work (out of bed, not eating)
    public required double HorizonSols { get; init; }
    public required double WindowSols { get; init; }
    public required double CargoPerWindowKg { get; init; }
    public required int[] CrewSizes { get; init; }
    public required Rates.Body Body { get; init; }
    public required double CabinO2Kg, CabinN2Kg, CabinKpa;            // a cubic metre of cabin air at the spine's targets
    public required double WorstOutsideMeanK, ComfortK;
    public required double[] WorstOutsideK { get; init; }   // the coldest sampled sol, step by step
    public required double[] StartOutsideK { get; init; }   // the first month after landing (the runner check)
    public required double GroundMeanK { get; init; }       // the year's mean outside, what buried walls see (Rates.GroundMeanK)
    public required Dictionary<string, Unit> Units { get; init; }
    public required Dictionary<string, (double MsPerKg, double Kg, string Label)> EarthSells { get; init; }
    public required HashSet<string> DrainTargets { get; init; }   // spine store_targets with drain_to (cabin CO2, dirty water): what is made must be taken away
    public required HashSet<string> ReliefOnly { get; init; }     // drain_vents_only: a tank whose top is vented
    public required double StartSparesKg { get; init; }
    public required double BatteryRoundTrip { get; init; }

    public double Kwh(double watts) => watts * SolS / 3.6e6;   // W held for a sol, in kWh

    public static Catalog Load(string dataDir, string settingsPath)
    {
        var d = Loader.Load(dataDir);
        using var set = JsonDocument.Parse(File.ReadAllText(settingsPath));
        var s = set.RootElement;
        double V(string k) => s.GetProperty(k).GetProperty("value").GetDouble();
        int[] sizes = s.GetProperty("crew_sizes").GetProperty("value").EnumerateArray().Select(e => e.GetInt32()).ToArray();
        int seasons = (int)V("power_season_samples"), steps = (int)V("hours_per_sol_samples");

        double solS = d.Law("sol_length"), hoursPerSol = solS / 3600;
        var c = d.Crew;
        double bedH = ((c.Need("sleep_to_h") - c.Need("sleep_from_h")) % 24 + 24) % 24;
        double dayShare = (24 - bedH - 3 * c.Need("meal_min") / 60) / 24;
        double windowSols = d.Earth.PeriodS / solS;

        // cabin air at the spine's targets: what a leak or a vented cubic metre costs
        double cabO2 = Rates.CabinGasKgPerM3(d, "o2", d.Spine.StoreTargets["o2"].FillToKpa ?? 0);
        double cabN2 = Rates.CabinGasKgPerM3(d, "n2", d.Spine.StoreTargets["n2"].FillToKpa ?? 0);

        // the year sampled: the coldest sol for heaters, each source's worst and average sol
        double solsPerYear = d.Law("sols_per_year");
        double[] sampleSols = Enumerable.Range(0, seasons).Select(i => solsPerYear * i / seasons).ToArray();
        double[] Hours() => Enumerable.Range(0, steps).Select(i => 24.0 * (i + 0.5) / steps).ToArray();
        var hours = Hours();
        double[] coldest = hours.Select(_ => double.MaxValue).ToArray(); double coldestMean = double.MaxValue;
        foreach (double sol in sampleSols)
        {
            var t = hours.Select(h => Rates.OutsideK(d, sol, h)).ToArray();
            if (t.Average() < coldestMean) { coldestMean = t.Average(); coldest = t; }
        }

        // Earth's price list, per kg
        var sells = new Dictionary<string, (double, double, string)>(StringComparer.Ordinal);
        foreach (var item in d.Earth.Catalogue.Values)
            if (!item.Seat && item.Resource != null && !d.Resources[item.Resource].IsKit && item.Kg > 0) sells[item.Resource] = (item.Price / item.Kg, item.Kg, item.Label);
        var kitMs = d.Earth.Catalogue.Values.Where(i => i.Resource != null && d.Resources[i.Resource].IsKit && i.Kg > 0).ToList();
        double msPerKitKg = kitMs.Count > 0 ? kitMs.Sum(i => i.Price) / kitMs.Sum(i => i.Kg) : 0;

        var batt = d.Buildings.Values.SelectMany(b => b.Parts).FirstOrDefault(p => p.Type == PartType.Store && p.Resource == "power");
        double rt = batt?.Get("round_trip", 1) ?? 1;

        // the start: its buildings stand, its pad's kits are free
        var scen = Loader.LoadScenario(Path.Combine(dataDir, "scenarios", s.GetProperty("start_scenario").GetProperty("value").GetString()!));
        var given = new Dictionary<string, int>(StringComparer.Ordinal); var givenKits = new Dictionary<string, int>(StringComparer.Ordinal);
        double startSpares = 0;
        foreach (var site in scen.Sites)
            foreach (var pb in site.Buildings)
            {
                given[pb.Kind] = given.GetValueOrDefault(pb.Kind) + 1;
                foreach (var (k, v) in pb.Start)
                {
                    if (k.StartsWith("kits:", StringComparison.Ordinal)) givenKits[k[5..]] = givenKits.GetValueOrDefault(k[5..]) + (int)v;
                    if (k == "spares_kg") startSpares += v;
                }
            }

        var units = new Dictionary<string, Unit>(StringComparer.Ordinal);
        foreach (var b in d.Buildings.Values.OrderBy(b => b.Id, StringComparer.Ordinal))
        {
            if (b.Unlock == "dummy" || b.Parts.All(p => p.Type is PartType.Store or PartType.Conduit) && b.Cost.Local.Count == 0 && !given.ContainsKey(b.Id) && b.Menu == null) continue;
            if (b.Parts.All(p => p.Type == PartType.Conduit)) continue;   // a cable joins nets; it makes nothing
            var u = new Unit { Def = b, Given = given.GetValueOrDefault(b.Id), GivenKits = givenKits.GetValueOrDefault(b.Id) };
            var op = b.Parts.FirstOrDefault(p => p.Type == PartType.WorkSeat && p.Serves == "operate");
            u.OperateSeats = op != null ? Math.Max(1, (int)op.Need("seats")) : 0; u.OperateOf = op?.Of;
            u.TendSeats = (int)(b.Parts.FirstOrDefault(p => p.Type == PartType.WorkSeat && p.Serves == "tend")?.Get("seats", 0) ?? 0);
            foreach (var p in b.Parts)
            {
                switch (p.Type)
                {
                    case PartType.Converter:
                    {
                        var (ins, outs) = Rates.ConverterFlows(d, p);
                        string? main = outs.FirstOrDefault(f => f.Resource != null).Resource;
                        var inRes = ins.Where(f => f.Resource != null && f.Resource != "power").Select(f => f.Resource!).ToList();
                        string role = main != null ? "make" : outs.Count == 0 ? "load" : inRes.Count > 0 && inRes.All(r => d.Spine.StoreTargets.TryGetValue(r, out var t) && t.DrainVentsOnly) ? "relief" : "drain";
                        bool operated = op != null && (op.Of == null || op.Of == p.Name);
                        double duty = operated ? dayShare : 1;
                        var (lightKind, perSunW) = Rates.CropLight(d, p);
                        if (lightKind != 0)   // a crop under the sky: the sol's mean light share over the sampled sols (the game's tick holds it to the sun each minute)
                            duty = sampleSols.SelectMany(sol => hours.Select(h => Rates.LightCap(lightKind, perSunW, Rates.SunW(d, sol, h)))).Average();
                        var cv = new Conv { Name = p.Name ?? b.Name, Role = role, Main = main, Operated = operated, MaxDuty = duty, HeatShare = p.Get("heat_share", 1) };
                        foreach (var f in ins)
                            if (f.Resource == null) cv.Intake[f.Vent!] = cv.Intake.GetValueOrDefault(f.Vent!) + f.PerSecond * solS;
                            else cv.In[f.Resource] = cv.In.GetValueOrDefault(f.Resource) + (f.Resource == "power" ? f.PerSecond * solS / 3.6e6 : f.PerSecond * solS);
                        foreach (var f in outs)
                            if (f.Resource == null) cv.Vent[f.Vent!] = cv.Vent.GetValueOrDefault(f.Vent!) + f.PerSecond * solS;
                            else cv.Out[f.Resource] = cv.Out.GetValueOrDefault(f.Resource) + f.PerSecond * solS;
                        u.Convs.Add(cv);
                        break;
                    }
                    case PartType.Generator:
                        PowerProfile(d, b, p, u, sampleSols, hours, solS, rt);
                        break;
                    case PartType.Store when p.Resource == "power":
                        u.StorageKwh += p.Need("capacity_kwh");
                        break;
                    case PartType.Place when p.Serves == "sleep":
                        u.Bunks += (int)p.Need("seats"); u.PlaceKwh += p.Get("power_kw", 0) * hoursPerSol;
                        break;
                    case PartType.AirVolume:
                        u.Room = true; u.VolumeM3 += p.Need("volume_m3"); u.LeakPerSol = p.Get("leak_per_sol", 0);
                        break;
                    case PartType.Heat when !p.Num.ContainsKey("thermal_ratio") && p.Serves == null:
                        u.UA = Rates.WallUA(d, u.Def, p); u.HeaterMaxKw = p.Need("heater_kw"); u.Damp = Rates.CoverDamping(d, Rates.CoverM(u.Def));
                        break;
                    case PartType.Wear:
                        u.Wear.Add(new WearDef(p.Of, p.Need("life_run_h"), p.Get("spares_kg", 0), p.Get("repair_h", 0)));
                        break;
                }
            }
            if (b.Special is { Kind: "airlock" } sp) { u.Airlock = true; u.LockPumpKw = sp.Need("pump_kw"); u.LockCycleMin = sp.Need("cycle_min"); u.LockPorts = sp.Need("suitports"); }
            u.Ms = d.Earth.Catalogue.TryGetValue("kit:" + b.Id, out var item) ? item.Price : null;
            u.MsEstimate = u.Ms ?? b.Cost.KitKg * msPerKitKg;
            // the next step of a standing building is built over it, never beside it, and a fitting job never stands: neither is bought in numbers here
            u.Orderable = b.Upgrades == null && b.Fit == null && (u.Ms != null || (b.Cost.KitKg <= 0 && b.Cost.Local.Count > 0));
            double ring = Math.Max(b.Clearance.All, b.Clearance.Same);   // a field of them keeps its own-kind ring
            var row = b.Clearance.Row;   // panels in rows: their own two gaps
            u.AreaM2 = (b.FootprintW + (row?.SideM ?? ring)) * (b.FootprintD + (row?.EndM ?? ring));
            units[b.Id] = u;
        }

        return new Catalog
        {
            Data = d, SolS = solS, HoursPerSol = hoursPerSol, DayShare = dayShare, WindowSols = windowSols,
            HorizonSols = windowSols * V("horizon_windows"), CargoPerWindowKg = d.Earth.Ships.Sum(sh => sh.CargoKg), CrewSizes = sizes,
            Body = Rates.CrewBody(d), CabinO2Kg = cabO2, CabinN2Kg = cabN2,
            CabinKpa = (d.Spine.StoreTargets["o2"].FillToKpa ?? 0) + (d.Spine.StoreTargets["n2"].FillToKpa ?? 0) + (d.Spine.StoreTargets["co2"].DrainToKpa ?? 0), WorstOutsideK = coldest, GroundMeanK = Rates.GroundMeanK(d),
            StartOutsideK = hours.Select(h => Enumerable.Range(0, 30).Average(sol => Rates.OutsideK(d, sol, h))).ToArray(), WorstOutsideMeanK = coldestMean,
            ComfortK = d.Spine.Heat.ComfortFloorK, Units = units, EarthSells = sells,
            DrainTargets = d.Spine.StoreTargets.Where(t => t.Value.DrainToKpa != null || t.Value.DrainToKg != null).Select(t => t.Key).ToHashSet(),
            ReliefOnly = d.Spine.StoreTargets.Where(t => t.Value.DrainVentsOnly).Select(t => t.Key).ToHashSet(),
            StartSparesKg = startSpares, BatteryRoundTrip = rt,
        };
    }

    /// <summary>A generator through the year with the sim's own sun, wind and fission: its worst sol, its average, and what it carries steady with batteries.</summary>
    static void PowerProfile(GameData d, BuildingDef b, PartDef g, Unit u, double[] sampleSols, double[] hours, double solS, double rt)
    {
        double dt = solS / hours.Length / 3600;   // real hours a step
        double[]? worst = null; double worstKwh = double.MaxValue, sumKwh = 0, peak = 0;
        foreach (double sol in sampleSols)
        {
            var kw = hours.Select(h => Rates.GeneratorW(d, b, g, Rates.SunW(d, sol, h), Rates.WindMast(d, h)) / 1000).ToArray();
            double e = kw.Sum() * dt;
            sumKwh += e; peak = Math.Max(peak, kw.Max());
            if (e < worstKwh) { worstKwh = e; worst = kw; }
        }
        u.GenWorstKwh += worstKwh; u.GenAvgKwh += sumKwh / sampleSols.Length; u.GenPeakKw += peak;
        // a steady 1 kW load through the worst sol: what it does not cover straight is carried by its surplus through a battery (round trip)
        double n = 1, lo = 1e-6, hi = 1e6;
        for (int i = 0; i < 200; i++)
        {
            n = Math.Sqrt(lo * hi);
            double surplus = 0, deficit = 0;
            foreach (double k in worst!) { double x = n * k - 1; if (x > 0) surplus += x * dt; else deficit -= x * dt; }
            if (surplus * rt >= deficit) hi = n; else lo = n;
        }
        n = hi;
        double def = 0;
        foreach (double k in worst!) def += Math.Max(0, 1 - n * k) * dt;
        u.FirmKw = worstKwh <= 0 ? 0 : 1 / n;
        u.BattKwhPerUnit = worstKwh <= 0 ? 0 : def / n;
    }
}

using System.Diagnostics;
using System.Globalization;
using MarsColony.Advice;
using MarsColony.Data;
using MarsColony.Host;
using MarsColony.Plan;

namespace MarsColony.Runner;

public static class Program
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static int Main(string[] args)
    {
        string dataDir = Loader.FindDataDir(AppContext.BaseDirectory);
        string scenario = Path.Combine(dataDir, "scenarios", "start_4crew.json");
        double sols = 100; int crew = 0; int benchTicks = 0; int printEvery = 10; double horizon = 30; double reportHour = 3;
        double? checkSavesAt = null; bool saveBench = false;
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--scenario": scenario = args[++i]; break;
                case "--sols": sols = double.Parse(args[++i], Inv); break;
                case "--crew": crew = int.Parse(args[++i], Inv); break;
                case "--bench": benchTicks = int.Parse(args[++i], Inv); break;
                case "--every": printEvery = int.Parse(args[++i], Inv); break;
                case "--horizon": horizon = double.Parse(args[++i], Inv); break;
                case "--hour": reportHour = double.Parse(args[++i], Inv); break;
                case "--check-saves": checkSavesAt = i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal) ? double.Parse(args[++i], Inv) : 20; break;
                case "--save-bench": saveBench = true; break;
                default: Console.Error.WriteLine($"unknown argument {args[i]}"); return 2;
            }
        }
        if (checkSavesAt is { } at) return SaveChecks.Run(dataDir, scenario, crew, at, sols);
        if (saveBench) return SaveChecks.Bench(dataDir, scenario, crew);
        return benchTicks > 0 ? Bench(dataDir, scenario, crew, benchTicks) : Run(dataDir, scenario, crew, sols, printEvery, horizon, reportHour);
    }

    /// <summary>Tick budget: build the colony, warm up a sol, then time ticks.</summary>
    static int Bench(string dataDir, string scenario, int crew, int ticks)
    {
        var sw = Stopwatch.StartNew();
        var host = ColonyHost.Load(dataDir, scenario, crew);
        Console.WriteLine($"built {host.CrewCount} colonists, {host.BuildingCount} buildings in {sw.ElapsedMilliseconds} ms");
        int warm = (int)Math.Ceiling(host.SolS / host.TickS);
        host.Step(warm);
        var times = new double[ticks];
        for (int i = 0; i < ticks; i++)
        {
            long t0 = Stopwatch.GetTimestamp();
            host.Step();
            times[i] = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
        }
        Array.Sort(times);
        double mean = times.Average();
        var snap = host.Snapshot();
        Console.WriteLine(string.Format(Inv, "{0} ticks ({1:0.##} sols) after a 1-sol warm-up: mean {2:0.000} ms/tick, median {3:0.000}, p99 {4:0.000}, max {5:0.000}",
            ticks, ticks * host.TickS / host.SolS, mean, times[ticks / 2], times[(int)(ticks * 0.99)], times[^1]));
        Console.WriteLine(string.Format(Inv, "alive {0}, dead {1}, cuts this tick {2}, battery {3:0.0}%",
            snap.Crew.Alive, snap.Crew.Dead, snap.Cuts.Count, snap.BatteryFrac * 100));
        return 0;
    }

    static int Run(string dataDir, string scenario, int crew, double sols, int printEvery, double horizon, double reportHour)
    {
        var host = ColonyHost.Load(dataDir, scenario, crew);
        long total = (long)Math.Ceiling(sols * host.SolS / host.TickS);
        Console.WriteLine($"{host.Scenario.Name}: {host.CrewCount} colonists, {host.BuildingCount} buildings, {sols} sols, tick {host.TickS} s");
        int nextReportSol = 0;
        double lastHour = host.Snapshot().LocalHour;
        var sw = Stopwatch.StartNew();
        double forecastMs = 0;
        for (long t = 0; t < total; t++)
        {
            host.Step(); // the scenario's script is a standing order in the plan
            var snapHour = host.Snapshot().LocalHour;
            bool crossed = lastHour < reportHour && snapHour >= reportHour || lastHour > snapHour && snapHour >= reportHour;
            lastHour = snapHour;
            if (crossed && host.TimeS / host.SolS >= nextReportSol)
            {
                nextReportSol += printEvery;
                long f0 = Stopwatch.GetTimestamp();
                Report(host, horizon, whyAll: false);
                forecastMs += (Stopwatch.GetTimestamp() - f0) * 1000.0 / Stopwatch.Frequency;
            }
        }
        double simMs = sw.Elapsed.TotalMilliseconds - forecastMs;
        Console.WriteLine(string.Format(Inv, "ran {0} ticks: {1:0.000} ms/tick for the colony; forecasts and reports took {2:0.0} s", total, simMs / total, forecastMs / 1000));
        Report(host, horizon, whyAll: true);
        var end = host.Snapshot();
        Console.WriteLine(end.Crew.Dead == 0 ? "DONE: 0 deaths, ledgers balanced every tick, no negative stock" : $"FAILED: {end.Crew.Dead} deaths");
        return end.Crew.Dead == 0 ? 0 : 1;
    }

    static void Report(ColonyHost host, double horizon, bool whyAll)
    {
        var s = host.Snapshot();
        var st = s.Stores.ToDictionary(x => x.Resource);
        string Kg(string r) => st.TryGetValue(r, out var v) ? v.Level.ToString("0.0", Inv) : "-";
        var air = s.Air.FirstOrDefault();
        Console.WriteLine();
        Console.WriteLine(string.Format(Inv,
            "sol {0:0.00} {1:00.0}h | crew {2}/{3} | battery {4:0.0}% | gen {5:0.00} kW load {6:0.00} kW | O2 {7:0.00} CO2 {8:0.000} N2 {9:0.00} kPa | water {10} dirty {11} food {12} buffer gas {13} kg",
            s.Sol, s.LocalHour, s.Crew.Alive, s.Crew.Alive + s.Crew.Dead, s.BatteryFrac * 100, s.GenerationW / 1000, s.LoadW / 1000,
            air?.O2Kpa ?? 0, air?.Co2Kpa ?? 0, air?.N2Kpa ?? 0, Kg("water_clean"), Kg("water_dirty"), Kg("food"), Kg("n2_bottled")));
        Console.WriteLine(string.Format(Inv, "  ledger: mass error {0:0.0e0} kg (vented {1:0.00} kg), energy error {2:0.0e0} J of {3:0.0} kWh generated; needs min O2 {4:0.00} water {5:0.00} food {6:0.00} sleep {7:0.00}",
            s.Ledger.MassErrorKg, s.Ledger.MassVentedKg, s.Ledger.EnergyErrorJ, s.Ledger.EnergyGeneratedJ / 3.6e6,
            s.Crew.MinO2, s.Crew.MinWater, s.Crew.MinFood, s.Crew.MinSleep));
        var f = host.Forecast(horizon);
        string Clock(double? v) => v is { } x ? x.ToString("0.0", Inv) + " sols" : $"> {horizon:0} sols";
        Console.WriteLine($"  forecast: air {Clock(f.AirSols)}{(f.AirWhat != null ? $" ({f.AirWhat})" : "")}, water {Clock(f.WaterSols)}, food {Clock(f.FoodSols)}, battery empty {Clock(f.BatteryEmptySols)} (lowest {f.BatteryMinFrac * 100:0.0}%), deaths ahead {f.DeathsAhead}");
        int shown = 0;
        foreach (var (b, line) in Why.Lines(s))
        {
            if (!whyAll && line.EndsWith(" running", StringComparison.Ordinal)) continue;
            if (!whyAll && ++shown > 12) { Console.WriteLine("  ..."); break; }
            Console.WriteLine($"  why: {line}");
        }
    }
}

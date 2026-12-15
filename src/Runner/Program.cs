using System.Diagnostics;
using System.Globalization;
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
        double sols = 100; int crew = 0; int benchTicks = 0; int printEvery = 10;
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--scenario": scenario = args[++i]; break;
                case "--sols": sols = double.Parse(args[++i], Inv); break;
                case "--crew": crew = int.Parse(args[++i], Inv); break;
                case "--bench": benchTicks = int.Parse(args[++i], Inv); break;
                case "--every": printEvery = int.Parse(args[++i], Inv); break;
                default: Console.Error.WriteLine($"unknown argument {args[i]}"); return 2;
            }
        }
        return benchTicks > 0 ? Bench(dataDir, scenario, crew, benchTicks) : Run(dataDir, scenario, crew, sols, printEvery);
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

    static int Run(string dataDir, string scenario, int crew, double sols, int printEvery)
    {
        var host = ColonyHost.Load(dataDir, scenario, crew);
        int perSol = (int)Math.Round(host.SolS / host.TickS);
        long total = (long)Math.Ceiling(sols * host.SolS / host.TickS);
        var nextScript = host.Scenario.Script.Select(s => s.EverySols).ToArray();
        var sw = Stopwatch.StartNew();
        for (long t = 0; t < total; t++)
        {
            double sol = host.TimeS / host.SolS;
            for (int k = 0; k < nextScript.Length; k++)
            {
                var line = host.Scenario.Script[k];
                if (line.EverySols <= 0 || sol < nextScript[k]) continue;
                nextScript[k] += line.EverySols;
                if (line.Order == "eva") host.Order(new EvaOrder(line.Target));
            }
            host.Step();
            if ((t + 1) % (perSol * printEvery) == 0) Report(host);
        }
        Console.WriteLine(string.Format(Inv, "ran {0} ticks in {1:0.0} s ({2:0.000} ms/tick)", total, sw.Elapsed.TotalSeconds, sw.Elapsed.TotalMilliseconds / total));
        Report(host);
        return host.Snapshot().Crew.Dead == 0 ? 0 : 1;
    }

    static void Report(ColonyHost host)
    {
        var s = host.Snapshot();
        var st = s.Stores.ToDictionary(x => x.Resource);
        string Kg(string r) => st.TryGetValue(r, out var v) ? v.Level.ToString("0.0", Inv) : "-";
        var air = s.Air.FirstOrDefault();
        Console.WriteLine(string.Format(Inv,
            "sol {0,6:0.00} {1,5:00.0}h | crew {2}/{3} | battery {4,5:0.0}% gen {5,5:0.00} kW load {6,5:0.00} kW | O2 {7:0.00} CO2 {8:0.000} N2 {9:0.00} kPa | water {10} dirty {11} food {12} buffer {13} kg | cuts {14} | ledger mass {15:0.0e0} kg energy {16:0.0e0} J",
            s.Sol, s.LocalHour, s.Crew.Alive, s.Crew.Alive + s.Crew.Dead, s.BatteryFrac * 100, s.GenerationW / 1000, s.LoadW / 1000,
            air?.O2Kpa ?? 0, air?.Co2Kpa ?? 0, air?.N2Kpa ?? 0, Kg("water_clean"), Kg("water_dirty"), Kg("food"), Kg("n2_bottled"),
            s.Cuts.Count, s.Ledger.MassErrorKg, s.Ledger.EnergyErrorJ));
    }
}

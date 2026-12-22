using System.Diagnostics;
using System.Globalization;
using MarsColony.Host;

namespace MarsColony.Runner;

/// <summary>
/// Breakage checks for saves (no test project yet: these run from the Runner and exit non-zero on a failure).
/// --check-saves [SOL]: save at SOL, load, run both to --sols; the loaded colony must equal the one that never saved, every
/// ledger balanced (a broken ledger throws in the tick). Then files the game must refuse with words, not a crash.
/// --save-bench: what a save and a load cost (bytes, ms) for the colony --crew builds.
/// </summary>
static class SaveChecks
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static int Run(string dataDir, string scenario, int crew, double saveAt, double sols, IReadOnlyList<MarsColony.Plan.Order> places,
        IReadOnlyList<(double Sol, MarsColony.Plan.Order Order)> troubles)
    {
        int failed = 0;
        void Check(bool ok, string what) { Console.WriteLine((ok ? "  ok    " : "  FAIL  ") + what); if (!ok) failed++; }
        string dir = Path.Combine(Path.GetTempPath(), "mcs-save-check-" + Environment.ProcessId);
        Directory.CreateDirectory(dir);
        try
        {
            var a = ColonyHost.Load(dataDir, scenario, crew, Program.MapSeed);
            foreach (var o in places) a.Order(o);
            Console.WriteLine($"{a.Scenario.Name}: {a.CrewCount} colonists, {places.Count} sites placed, save at sol {saveAt}, run to sol {sols}");
            foreach (var (sol, o) in troubles) { a.Step(TicksTo(a, sol)); a.Order(o); }   // a storm, flare or puncture under way at the save
            a.Step(TicksTo(a, saveAt));
            if (troubles.Count > 0) { var s0 = a.Snapshot(); Console.WriteLine($"  at the save: {(s0.Flare is { Active: true } fl ? $"flare {fl.Phase}" : "no flare")}, holes: {string.Join(", ", s0.Holes.Select(h => $"{h.Name} {h.Phase}, {(h.PatcherIndex >= 0 ? "someone on it" : "nobody on it")}"))}"); }
            int sites = a.Snapshot().Buildings.Count(x => x.Work != null);
            if (places.Count > 0) Console.WriteLine($"  {sites} sites under way at the save");
            Check(a.StateBytes().AsSpan().SequenceEqual(a.SaveAndReload().StateBytes()), "a save in memory loads back equal");
            string file = Path.Combine(dir, "slot1.mcsave");
            var cost = a.Save(file);
            Console.WriteLine(string.Format(Inv, "  saved {0:0.0} KB (copy {1:0.00} ms, write {2:0.0} ms)", cost.Bytes / 1024.0, cost.CopyMs, cost.WriteMs));
            var info = ColonyHost.ReadInfo(file);
            Check(info.CanLoad && Math.Abs(info.Sol - a.TimeS / a.SolS) < 1e-9 && info.Crew == a.CrewCount, $"the head reads back: sol {info.Sol:0.00}, {info.Alive}/{info.Crew} crew, {info.ScenarioName}");
            var b = ColonyHost.LoadSave(dataDir, file);
            Check(a.StateBytes().AsSpan().SequenceEqual(b.StateBytes()), "the loaded colony equals the saved one, field for field");
            var sa = a.Snapshot(); var sb = b.Snapshot();
            Check(sa.GenerationW == sb.GenerationW && sa.LoadW == sb.LoadW && sa.Cuts.Count == sb.Cuts.Count && sa.BatteryFrac == sb.BatteryFrac,
                "the first picture after the load is the last one before the save (generation, load, cuts, battery)");

            int ticks = TicksTo(a, sols);
            a.Step(ticks); b.Step(ticks);
            Check(a.StateBytes().AsSpan().SequenceEqual(b.StateBytes()), $"at sol {sols}: the loaded run equals the run that never saved, field for field");
            sa = a.Snapshot(); sb = b.Snapshot();
            Console.WriteLine(string.Format(Inv, "        mass error {0:0.0e0} kg, energy error {1:0.0e0} J, crew {2}/{3}, battery {4:0.0}%",
                sb.Ledger.MassErrorKg, sb.Ledger.EnergyErrorJ, sb.Crew.Alive, sb.Crew.Alive + sb.Crew.Dead, sb.BatteryFrac * 100));
            Check(sb.Ledger.MassErrorKg == sa.Ledger.MassErrorKg && sb.Ledger.EnergyErrorJ == sa.Ledger.EnergyErrorJ, "ledgers after the load balance as they do without it (the tick throws on a broken one)");

            // Ivo tunes the rules mid-test: a save loads after spine.json's numbers change, and is refused only when a building's parts do
            string tuned = Path.Combine(dir, "data-tuned");
            CopyDir(dataDir, tuned);
            string spinePath = Path.Combine(tuned, "spine.json");
            string spine = File.ReadAllText(spinePath);
            string spineTuned = System.Text.RegularExpressions.Regex.Replace(spine, @"(""teardown_share""\s*:\s*\{\s*""value""\s*:\s*)[0-9.]+", "${1}0.75");
            spineTuned = System.Text.RegularExpressions.Regex.Replace(spineTuned, @"(""value""\s*:\s*)0\.([0-9]+)", m => m.Groups[1].Value + "0." + m.Groups[2].Value + "1", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(1));
            File.WriteAllText(spinePath, spineTuned);
            string? tunedErr = null;
            try { ColonyHost.LoadSave(tuned, file).Step(10); } catch (Exception e) { tunedErr = e.Message; }
            Check(spineTuned != spine && tunedErr == null, $"loads after spine.json numbers change{(tunedErr != null ? ": " + tunedErr : "")}");
            File.WriteAllText(spinePath, spine);
            string lsPath = Path.Combine(tuned, "buildings", "power.json");
            string ls = File.ReadAllText(lsPath);
            // the kilopower unit: it stands in this save and is no rung of an upgrade ladder, whose own rule (Loader) would refuse the data first
            File.WriteAllText(lsPath, ls.Replace("\"rated_kw\": 6.7, \"fade_per_year\": 0.03, \"ramp_h\": 6, \"life_years\": 10 },", "\"rated_kw\": 6.7, \"fade_per_year\": 0.03, \"ramp_h\": 6, \"life_years\": 10 }, { \"part\": \"store\", \"resource\": \"water_clean\", \"capacity_kg\": 10 },"));
            string? partsErr = null;
            try { ColonyHost.LoadSave(tuned, file); } catch (InvalidDataException e) { partsErr = e.Message; } catch (Exception e) { partsErr = "CRASH " + e.Message; }
            Check(File.ReadAllText(lsPath) != ls && partsErr != null && !partsErr.StartsWith("CRASH", StringComparison.Ordinal), $"refused when a building's parts change: \"{partsErr}\"");

            // files the game must refuse with words
            var bytes = File.ReadAllBytes(file);
            void Refused(string name, byte[] content, string expect)
            {
                string p = Path.Combine(dir, name);
                File.WriteAllBytes(p, content);
                var i = ColonyHost.ReadInfo(p);
                string? loadError = null;
                try { ColonyHost.LoadSave(dataDir, p); }
                catch (InvalidDataException e) { loadError = e.Message; }
                catch (Exception e) { loadError = "CRASH " + e.GetType().Name + ": " + e.Message; }
                Check(!i.CanLoad && loadError != null && !loadError.StartsWith("CRASH", StringComparison.Ordinal) && i.Problem!.Contains(expect, StringComparison.Ordinal),
                    $"{name}: \"{i.Problem}\"");
            }
            Refused("newer.mcsave", WithFormat(bytes, 99), "newer version");
            Refused("older.mcsave", WithFormat(bytes, 0), "older version");
            Refused("cut.mcsave", bytes[..(bytes.Length / 2)], "cut short");
            Refused("other.mcsave", "{ \"not\": \"a save\" }"u8.ToArray(), "Not a Mars Colony");
            string cutBody = Path.Combine(dir, "cutbody.mcsave");
            File.WriteAllBytes(cutBody, bytes[..(bytes.Length - 20)]);
            string? err = null;
            try { ColonyHost.LoadSave(dataDir, cutBody); } catch (InvalidDataException e) { err = e.Message; } catch (Exception e) { err = "CRASH " + e.Message; }
            Check(err != null && !err.StartsWith("CRASH", StringComparison.Ordinal), $"cutbody.mcsave (head fine, tail cut): \"{err}\"");
        }
        finally { Directory.Delete(dir, recursive: true); }
        Console.WriteLine(failed == 0 ? "DONE: saves load, the loaded run equals the unsaved one, ledgers balance, bad files are refused" : $"FAILED: {failed} save checks");
        return failed == 0 ? 0 : 1;
    }

    static void CopyDir(string from, string to)
    {
        foreach (var d in Directory.GetDirectories(from, "*", SearchOption.AllDirectories)) Directory.CreateDirectory(Path.Combine(to, Path.GetRelativePath(from, d)));
        Directory.CreateDirectory(to);
        foreach (var f in Directory.GetFiles(from, "*", SearchOption.AllDirectories)) File.Copy(f, Path.Combine(to, Path.GetRelativePath(from, f)), true);
    }

    public static int Bench(string dataDir, string scenario, int crew)
    {
        var sw = Stopwatch.StartNew();
        var host = ColonyHost.Load(dataDir, scenario, crew, Program.MapSeed);
        Console.WriteLine($"built {host.CrewCount} colonists, {host.BuildingCount} buildings in {sw.ElapsedMilliseconds} ms");
        host.Step(TicksTo(host, 1));
        string dir = Path.Combine(Path.GetTempPath(), "mcs-save-bench-" + Environment.ProcessId);
        string file = Path.Combine(dir, "autosave.mcsave");
        try
        {
            var copies = new List<double>(); var writes = new List<double>(); var loads = new List<double>(); long bytes = 0;
            for (int i = 0; i < 6; i++)
            {
                var c = host.Save(file);
                bytes = c.Bytes;
                var t0 = Stopwatch.GetTimestamp();
                var loaded = ColonyHost.LoadSave(dataDir, file);
                double loadMs = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
                if (i > 0) { copies.Add(c.CopyMs); writes.Add(c.WriteMs); loads.Add(loadMs); } // the first is warm-up (reflection, JIT)
                if (i == 0) loaded.Step(60); // the loaded colony runs, its ledgers balance
                host.Step(10);
            }
            Console.WriteLine(string.Format(Inv, "save file {0:0.0} KB; on the sim thread (copy) median {1:0.00} ms, max {2:0.00}; write (pool thread) median {3:0.0} ms; load (main thread) median {4:0.0} ms",
                bytes / 1024.0, Median(copies), copies.Max(), Median(writes), Median(loads)));
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true); }
        return 0;
    }

    static double Median(List<double> v) { var s = v.Order().ToList(); return s[s.Count / 2]; }

    static int TicksTo(ColonyHost h, double sol) => (int)Math.Max(0, Math.Ceiling(sol * h.SolS / h.TickS) - h.Tick);

    static byte[] WithFormat(byte[] bytes, int format)
    {
        var copy = (byte[])bytes.Clone();
        BitConverter.GetBytes(format).CopyTo(copy, 8);
        return copy;
    }
}

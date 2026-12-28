using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MarsColony.Data;

namespace MarsColony.Economy;

/// <summary>
/// The economy view: reads data/ (and nothing else), runs the sim's own rate functions over it, and writes one offline HTML page with the
/// colony's bill of materials at every crew size, the price of every way to make each thing, and what moved since the last data change.
/// A dev tool: nothing in the game depends on it. economy-view.bat at the repo root runs it and opens the page.
/// </summary>
public static class Program
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static int Main(string[] args)
    {
        string dataDir = Loader.FindDataDir(AppContext.BaseDirectory);
        string? outPath = null; bool quiet = false, timeline = false;
        for (int i = 0; i < args.Length; i++)
            switch (args[i])
            {
                case "--out": outPath = args[++i]; break;
                case "--data": dataDir = args[++i]; break;
                case "--quiet": quiet = true; break;
                case "--timeline": timeline = true; break;   // the colony timeline instead of the sizes (Timeline.cs)
                default: Console.Error.WriteLine($"unknown argument {args[i]} (--out page.html, --data dir, --quiet, --timeline)"); return 2;
            }
        if (timeline)
        {
            string here = AppContext.BaseDirectory, data;
            try { data = Timeline.Json(dataDir, Path.Combine(here, "timeline-plan.json")); }
            catch (Exception e) when (e is DataException or JsonException or IOException) { Console.Error.WriteLine("The data did not load: " + e.Message); return 1; }
            string to = outPath ?? "timeline.html";
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(to))!);
            File.WriteAllText(to, File.ReadAllText(Path.Combine(here, "timeline.html")).Replace("/*MODEL*/", File.ReadAllText(Path.Combine(here, "timeline.js"))).Replace("/*DATA*/null", data.Replace("</", "<\\/")));
            Console.WriteLine($"wrote {to}");
            return 0;
        }
        string settings = Path.Combine(AppContext.BaseDirectory, "economy.json");
        Catalog cat;
        try { cat = Catalog.Load(dataDir, settings); }
        catch (Exception e) when (e is DataException or JsonException or IOException) { Console.Error.WriteLine("The data did not load: " + e.Message); return 1; }
        var prices = new Prices(cat);
        var runs = cat.CrewSizes.SelectMany(n => new[] { new Bom(cat, prices, n, false), new Bom(cat, prices, n, true) })
            .Prepend(new Bom(cat, prices, cat.Units.Values.Sum(u => u.Bunks * u.Given), false, asLanded: true)).ToList();
        if (!quiet) Print(cat, prices, runs);

        string json = Json.Build(cat, prices, runs, DataHash(dataDir));
        if (outPath == null) return 0;
        // what moved: keep the numbers from before the last data change beside the page
        string dir = Path.GetDirectoryName(Path.GetFullPath(outPath))!;
        Directory.CreateDirectory(dir);
        string nowFile = Path.Combine(dir, "now.json"), beforeFile = Path.Combine(dir, "before.json");
        string? before = File.Exists(beforeFile) ? File.ReadAllText(beforeFile) : null;
        if (File.Exists(nowFile))
        {
            string old = File.ReadAllText(nowFile);
            if (HashOf(old) != HashOf(json)) { before = old; File.WriteAllText(beforeFile, old); }
        }
        File.WriteAllText(nowFile, json);
        string page = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "page.html"))
            .Replace("/*DATA*/null", json).Replace("/*BEFORE*/null", before ?? "null");
        File.WriteAllText(outPath, page);
        Console.WriteLine($"wrote {outPath}");
        return 0;
    }

    static string? HashOf(string json)
    {
        using var d = JsonDocument.Parse(json);
        return d.RootElement.GetProperty("meta").TryGetProperty("dataHash", out var h) ? h.GetString() : null;
    }

    static string DataHash(string dataDir)
    {
        using var sha = SHA256.Create();
        var sb = new StringBuilder();
        foreach (var f in Directory.GetFiles(dataDir, "*.json", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
            sb.Append(Path.GetRelativePath(dataDir, f)).Append(File.ReadAllText(f));
        return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString())))[..12];
    }

    static void Print(Catalog c, Prices p, List<Bom> runs)
    {
        Console.WriteLine($"economy: {c.Units.Count} kinds, a sol {c.HoursPerSol:0.00} h, crew at work {c.DayShare:P0} of it, prices over {c.HorizonSols:0} sols");
        if (Environment.GetEnvironmentVariable("ECON_DEBUG") != null)
        foreach (var r in p.Rows.OrderBy(r => r.Res).ThenBy(r => r.PerBuilding))
            Console.WriteLine($"   price {r.Res,-22} {r.Kind,-16} {r.Conv,-20} {r.PerBuilding,9:0.###}/bldg  {r.Price,9:0.#####} MS  (earth {r.Earth:0.#####} power {r.Power:0.#####} work {r.Work:0.#####} mats {r.Materials:0.#####} spares {r.Spares:0.#####}){(r.Orderable ? "" : " not sold")}");
        foreach (var b in runs)
        {
            Console.WriteLine();
            Console.WriteLine($"== {b.Crew} crew{(b.AsLanded ? ", as landed (runner check)" : b.MarsFirst ? ", Mars first" : "")}: load {b.LoadKw:0.00} kW (firm {b.FirmKw:0.00}), battery {b.BatteryHaveKwh:0}/{b.BatteryNeedKwh:0} kWh, crew time {b.CrewHours.Values.Sum():0.0}/{b.CrewAvailH:0} h, Earth {b.EarthKgWindow / 1000:0.0} t ({b.EarthMsWindow:0} MS) a window");
            Console.WriteLine("   " + string.Join(", ", b.Lines().Select(l => $"{l.Count} {l.Kind}{(l.Duty < 0.999 ? $" @{l.Duty:P0}" : "")} [{l.For}]")));
            Console.WriteLine("   power: " + string.Join(", ", b.PowerByFamily.Select(x => $"{x.Key} {x.Value:0.00}")));
            Console.WriteLine("   flows: " + string.Join(", ", b.Made.Keys.Union(b.Used.Keys).OrderBy(k => k).Select(k => $"{k} +{b.Made.GetValueOrDefault(k):0.###}/-{b.Used.GetValueOrDefault(k):0.###}")) + " | import " + string.Join(", ", b.Import.Select(x => $"{x.Key} {x.Value:0.###}")) + " | vented " + string.Join(", ", b.Vented.Select(x => $"{x.Key} {x.Value:0.###}")));
            Console.WriteLine("   o2: " + string.Join(", ", b.O2.Where(o => o.KgSol > 1e-6).Select(o => $"{o.Source} ({o.Kind}) {o.KgSol:0.00} kg/sol")) + $" | crew {c.Body.O2 * c.SolS * b.Crew:0.00} kg/sol");
            if (Environment.GetEnvironmentVariable("ECON_DEBUG") != null)
                foreach (var u in c.Units.Values) if (b.Count.GetValueOrDefault(u.Kind) > 0) foreach (var cv in u.Convs) Console.WriteLine($"     {u.Kind}/{cv.Name}: duty {b.Duty(cv):0.####} power {cv.PowerKwh * b.Duty(cv) / c.HoursPerSol:0.###} kW");
            if (Environment.GetEnvironmentVariable("ECON_DEBUG") != null) Console.WriteLine("     heaters " + string.Join(", ", b.HeaterKw.Select(x => $"{x.Key} {x.Value:0.###}")));
            foreach (var i in b.Issues) Console.WriteLine($"   [{i.Level}] {i.Text}");
        }
    }
}

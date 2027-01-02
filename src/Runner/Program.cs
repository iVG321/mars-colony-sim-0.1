using System.Diagnostics;
using System.Globalization;
using MarsColony.Advice;
using MarsColony.Data;
using MarsColony.Host;
using MarsColony.Snapshot;
using MarsColony.Plan;

namespace MarsColony.Runner;

public static class Program
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>--seed N or random: the map's seed (World layer). Unset: data/world.json's default_seed, so runs and benches repeat.</summary>
    internal static int Scouts;
    internal static bool Dig, Outpost;
    internal static bool Drive, Workers;
    internal static double DriveCheckSol = double.NaN;
    internal static string? TracksTo;
    internal static double PaceMs;
    internal static string? SaveTo, SaveMoments;
    internal static ulong? MapSeed;

    /// <summary>One line on the map a run stands on: its seed, the bake's cost and how rough it is.</summary>
    internal static void PrintMap(ColonyHost host)
    {
        var w = host.World;
        var (boulders, craters, blocked) = w.Stats();
        Console.WriteLine(string.Format(Inv, "map seed {0}: {1} x {2} cells of {3} m baked in {4:0} ms, {5:0.0} MB; {6} boulders, {7} craters, {8:0.0}% of cells blocked for walking",
            host.WorldSeed, w.W, w.D, w.CellM, w.BakeMs, w.Bytes / 1048576.0, boulders, craters, blocked * 100));
        if (w.Scout is { } sc) Console.WriteLine("  first ice, m from the middle of the base: " + string.Join(", ", sc.Hints.Where(h => h.Near).Select(h => h.DepositIndex >= 0 && sc.Deposits[h.DepositIndex] is var d ? string.Format(Inv, "ICE {0:0.0} at {1:0.0},{2:0.0}", Math.Sqrt((d.X - sc.HubX) * (d.X - sc.HubX) + (d.Y - sc.HubY) * (d.Y - sc.HubY)), d.X, d.Y) : string.Format(Inv, "nothing {0:0}", Math.Sqrt((h.X - sc.HubX) * (h.X - sc.HubX) + (h.Y - sc.HubY) * (h.Y - sc.HubY))))));
    }

    public static int Main(string[] args)
    {
        string dataDir = Loader.FindDataDir(AppContext.BaseDirectory);
        string scenario = Path.Combine(dataDir, "scenarios", "start_4crew.json");
        double sols = 100; int crew = 0; int benchTicks = 0; int printEvery = 10; double horizon = 30; double reportHour = 3;
        double? checkSavesAt = null; int solverCases = 0; bool saveBench = false; double? flowsFrom = null;
        var places = new List<Order>(); bool traceSites = false, buildRun = false, play = false; int? wild = null;
        var manifest = new List<(double Sol, Order Order)>();
        var needsAt = new List<double>();
        int doorPort = 0; string? doorLoad = null; string doorDir = "door";
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--scenario": scenario = args[++i]; break;
                case "--sols": sols = double.Parse(args[++i], Inv); break;
                case "--crew": crew = int.Parse(args[++i], Inv); break;
                case "--seed": { string v = args[++i]; MapSeed = v == "random" ? (ulong)Random.Shared.NextInt64(1, long.MaxValue) : ulong.Parse(v, Inv); break; }
                case "--bench": benchTicks = int.Parse(args[++i], Inv); break;
                case "--power": QuickBot.PowerMode = args[++i]; break; // where the bot turns the power switch as soon as a storm is warned (spine battery.modes): saving, auto or push; "push@15" turns it on sol 15
                case "--lift": QuickBot.LiftKind = args[++i]; break; // the bot moves the first building of this kind one priority up before the storm
                case "--way": QuickBot.Way = args[++i]; break; // skeleton: industry, people or lab: what the bot picks when HALE-9 asks
                case "--trays": QuickBot.Skel = true; break; // skeleton: twice a sol, what lies in every tray, who carries, hours outside
                case "--every": printEvery = int.Parse(args[++i], Inv); break;
                case "--horizon": horizon = double.Parse(args[++i], Inv); break;
                case "--hour": reportHour = double.Parse(args[++i], Inv); break;
                case "--check-saves": checkSavesAt = i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal) ? double.Parse(args[++i], Inv) : 20; break;
                case "--save-bench": saveBench = true; break;
                case "--flows": flowsFrom = double.Parse(args[++i], Inv); break; // from that sol on: every building's flows, averaged a sol (the economy view's check)
                case "--check-solver": solverCases = i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal) ? int.Parse(args[++i], Inv) : 30000; break; // [N]: the solver's rules on N random problems, from --seed on (1 when not given)
                case "--open": // SAVE: loads it, says whose rooms it has, plays half a sol, saves and loads again
                {
                    var h = ColonyHost.LoadSave(dataDir, args[++i]); double from = h.TimeS;
                    while (h.TimeS < from + h.SolS / 2) h.Step(1);
                    var again = h.SaveAndReload();
                    { var fs = h.Snapshot(); foreach (var f in fs.Scout?.Found ?? []) if (Deck.NextOnIce(fs, h.Data, new IceSpot("", f.X, f.Y, f.RadiusM) { Find = f }) is { } go) Console.WriteLine($"  {f.Family}{(f.ByRadar ? " (radar)" : "")}: [{(go.Verb.Length == 0 ? "no button" : go.Verb)}{(go.Press == null && go.Verb.Length > 0 ? ", dead" : "")}] {go.Why}"); }
                    foreach (var g in h.Snapshot().Ground.Where(g => g.Edge != null))   // black sand: its line, and every digger on it or just past it
                        Console.WriteLine(string.Format(Inv, "  {0} {1:0.0},{2:0.0} {3:0} x {4:0} m: {5}", g.Id, g.X, g.Y, g.W, g.D, string.Join(", ", h.Snapshot().Buildings.Where(b => h.Data.Buildings[b.Kind].RichOn == g.Kind).Select(b => $"{b.Id} {(g.Inside(b.X, b.Y) ? "on it" : "off it")}"))));
                    Console.WriteLine($"{Path.GetFileName(args[i])}: opens at sol {from / h.SolS:0.00}, {(h.Data.OldRooms ? "its old rooms" : "rooms on the 3 m steps")}, plays on; saved and loaded again {(h.StateBytes().AsSpan().SequenceEqual(again.StateBytes()) ? "the same" : "DIFFERENT")}");
                    return 0;
                }
                case "--shuttle": // SAVE X,Y OUT: 12 round trips from the pads to spots round there, each on the marks of those before: the marks to a file, metres and planning time
                {
                    CultureInfo.CurrentCulture = Inv;
                    var h = ColonyHost.LoadSave(dataDir, args[++i]); var s = h.Snapshot(); var mid = args[++i].Split(',').Select(x => double.Parse(x, Inv)).ToArray(); string outTo = args[++i];
                    var spots = Enumerable.Range(0, 12).Select(k => (mid[0] + 14 * Math.Cos(k * 2.4) * (k % 4) / 3, mid[1] + 14 * Math.Sin(k * 2.4) * (k % 4) / 3)).ToList();
                    foreach (var v in s.Vehicles)   // and a survey from here stays a loop round its hint
                        if (ColonyHost.Survey(h.Data, h.World, s, v.Id) is { } sv && sv.Cost.Path is { } sp)
                            Console.WriteLine(string.Format(Inv, "survey by {0}: {1} points, {2} gone by, {3:0} m, {4:0.0} h; planned through {5}", v.Id, sv.Loop.Count, sp.Reached, sp.Length, sp.Duration / 3600, sp.Through));
                    foreach (bool followed in new[] { false, true })
                    {
                        var (legs, marks, ms) = h.Shuttle(s, spots, followed);
                        File.WriteAllLines(outTo + (followed ? "1" : "0") + ".txt", marks.Select(q => string.Format(Inv, "{0:0.00} {1:0.00} {2:0.00000} {3} {4:0.000}", q.X, q.Y, q.Sol, q.Veh, q.H)));
                        Console.WriteLine(string.Format(Inv, "{0}: {1:0} m in {2} legs, {3:0.0} h of driving, got there {4}; planning {5:0.0} ms on average, {6:0.0} at most", followed ? "on the tracks" : "without", legs.Sum(p => p.Length), legs.Count, legs.Sum(p => p.Duration) / 3600, legs.Count(p => p.Through), ms.Average(), ms.Max()));
                    }
                    return 0;
                }
                case "--move": { string from = args[++i]; var xy = args[++i].Split(',').Select(x => double.Parse(x, Inv)).ToArray(); return MoveCheck.Run(dataDir, from, xy[0], xy[1], args.Contains("old")); } // SAVE X,Y [old]: MoveCheck.cs
                case "--plates": // SAVE: what every upgrade's plate says at each kind of building in it, in numbers
                {
                    CultureInfo.CurrentCulture = Inv;
                    var h = ColonyHost.LoadSave(dataDir, args[++i]); var s = h.Snapshot();
                    foreach (var (kind, w) in s.WindKinds)
                        Console.WriteLine(string.Format(Inv, "wind {0}: night {1:0.00} kW, day {2:0.00}, {3:0} kWh a sol; storm {4:0.00}, {5:0.00}, {6:0} kWh", kind, w.NightW / 1000, w.DayW / 1000, w.SolWh / 1000, w.StormNightW / 1000, w.StormDayW / 1000, w.StormSolWh / 1000));
                    foreach (var b in s.Buildings.Where(x => x.Work == null).GroupBy(x => x.Kind).Select(g => g.First()))
                        foreach (var t in Deck.Tiles(s, null, h.Data, b)?.Tiles ?? Array.Empty<UpgradeTile>())
                        {
                            Console.WriteLine($"{b.Name}: {t.Label} ({t.State}); {string.Join(", ", t.Price.Select(p => p.Amount + " " + p.Name))}, {t.Hours:0.#} h{(t.OffH > 0 ? $", off {t.OffH:0.#} h" : "")}");
                            foreach (var e in t.Effects) Console.WriteLine($"    {(e.Better ? "+" : "-")} {e.Sign,-18}{e.Delta,14}  {e.Name,-20}{e.Was,8}{(e.Is.Length > 0 ? " > " : "")}{e.Is}");
                        }
                    return 0;
                }
                case "--rest-run": CultureInfo.CurrentCulture = Inv; RestRun.Run(dataDir, args[(i + 1)..]); return 0;
                case "--check-build": return BuildChecks.Run(dataDir, scenario);
                case "--door": doorPort = int.Parse(args[++i], Inv); break; // PORT: the text door, a player who reads and types (Door.cs); --door-load SAVE starts from a save, --door-dir DIR takes its notes
                case "--door-load": doorLoad = args[++i]; break;
                case "--door-dir": doorDir = args[++i]; break;
                case "--build-run": buildRun = true; break; // the --place sites tick by tick: when each stands, pad waits, plant seats (BuildRun.cs)
                case "--trace-sites": traceSites = true; break; // every sim hour while a site stands: kit, work, crew, the why
                case "--needs-at": needsAt.AddRange(args[++i].Split(',').Select(x => double.Parse(x, Inv))); break; // sol[,sol...]: HALE-9's line and what needs you, on the game's own forecast (spine.json forecast)
                case "--tracks": TracksTo = args[++i]; break; // every wheel mark to this file at the run's end: x y sol vehicle heading
                case "--save-to": SaveTo = args[++i]; break; // write the colony to this file at the run's end (the game loads it with --saves DIR --load NAME)
                case "--save-moments": SaveMoments = args[++i]; break; // write the colony to this folder every time its log gets a new line (the photo album is tried out on these: the game's --album-check DIR)
                case "--pace-ms": PaceMs = double.Parse(args[++i], Inv); break; // after the drive bot sends routes, run 2 h of ticks at this wall pace (100 = 10x) and report the worst tick
                case "--drive": Drive = true; break; // vehicles get a survey route every morning (DriveBot.cs)
                case "--drive-check": DriveCheckSol = double.Parse(args[++i], Inv); Drive = true; break; // at that sol: save, load, run both an hour, compare
                case "--dig": Dig = true; break; // a player who places a dig site on the first found icy regolith and a soil oven, then watches the hauls (HaulBot.cs)
                case "--outpost": Outpost = true; break; // a player who opens the ice outpost: well, hauls, worn track, driverless hauler (OutpostBot.cs; scenario dev_outpost)
                case "--scout": Scouts = int.Parse(args[++i], Inv); break; // N colonists survey the orbital hints on foot by day (ScoutBot.cs)
                case "--evenings": Evenings = true; break; // HALE-9's evening report of every sol, and at the end which line came back within a week
                case "--play": play = true; break; // the quick bot takes HALE-9's advice (QuickBot.cs)
                case "--wild": wild = int.Parse(args[++i], Inv); break; // SEED: the quick bot presses anything, puts buildings anywhere; people may die, the game may not break
                case "--place-auto": // kind[,kind...]: sites placed at the start where Spots.Find puts them (a free dock, else rings round the base)
                    foreach (var k in args[++i].Split(',')) places.Add(new PlaceOrder(k, double.NaN, double.NaN, 0));
                    break;
                case "--place": // kind,x,y[,rot]: a site placed at the start, as the build menu would
                {
                    var a = args[++i].Split(',');
                    places.Add(new PlaceOrder(a[0], double.Parse(a[1], Inv), double.Parse(a[2], Inv), a.Length > 3 ? double.Parse(a[3], Inv) : 0));
                    break;
                }
                case "--manifest": // sol,item,count: put a catalogue line on the next window's manifest at that sol (Mission Support pays)
                {
                    var a = args[++i].Split(',');
                    manifest.Add((double.Parse(a[0], Inv), new ManifestOrder(a[1], int.Parse(a[2], Inv))));
                    break;
                }
                case "--depot": // sol,item: buy one drop capsule of a depot line at that sol (Mission Support pays)
                {
                    var a = args[++i].Split(',');
                    manifest.Add((double.Parse(a[0], Inv), new DepotOrder(a[1])));
                    break;
                }
                case "--trouble": // kind,sol: the next storm, flare or puncture comes at that sol (its warning a storm's or flare's own before it)
                {
                    var a = args[++i].Split(',');
                    double due = double.Parse(a[1], Inv);
                    manifest.Add((a[0] == "storm" ? Math.Max(0, due - 3.1) : a[0] == "flare" ? Math.Max(0, due - 0.1) : due, new TroubleOrder(a[0], a[0] == "storm" ? Math.Min(due, 3.1) : a[0] == "flare" ? Math.Min(due, 0.1) : 0)));
                    break;
                }
                case "--place-at": // sol,kind[,x,y[,rot]]: at that sol a site there, or where Spots.Find puts it (a second home the hints did not ask for)
                {
                    var a = args[++i].Split(',');
                    manifest.Add((double.Parse(a[0], Inv), new PlaceOrder(a[1], a.Length > 3 ? double.Parse(a[2], Inv) : double.NaN, a.Length > 3 ? double.Parse(a[3], Inv) : double.NaN, a.Length > 4 ? double.Parse(a[4], Inv) : 0)));
                    break;
                }
                case "--off": // sol,building id or kind (its first one standing): switch a building off at that sol (a reactor lost: what the colony does without it)
                {
                    var a = args[++i].Split(',');
                    manifest.Add((double.Parse(a[0], Inv), new SwitchOrder(a[1], false)));
                    break;
                }
                case "--first": // sol,building id or kind (its first site): "Build first" on that site at that sol
                {
                    var a = args[++i].Split(',');
                    manifest.Add((double.Parse(a[0], Inv), new BuildFirstOrder(a[1], true)));
                    break;
                }
                case "--dismantle": // sol,building id or kind (its first one standing)[,keep]: strip a building at that sol, or keep its kit; prints the card first
                {
                    var a = args[++i].Split(',');
                    manifest.Add((double.Parse(a[0], Inv), new DismantleOrder(a[1], a.Length < 3 || a[2] != "keep")));
                    break;
                }
                case "--workers": Workers = true; break; // with every report: each workplace's workers by day, its care, the free hands (StaffReport.cs)
                case "--staff": // sol,building id or kind (its first one standing),count: the player's worker number for it at that sol (-1: auto)
                {
                    var a = args[++i].Split(',');
                    manifest.Add((double.Parse(a[0], Inv), new StaffOrder(a[1], int.Parse(a[2], Inv))));
                    break;
                }
                case "--keep": // sol,item,kg: the player's stock level for it at that sol (-1: the colony's own)
                {
                    var a = args[++i].Split(',');
                    manifest.Add((double.Parse(a[0], Inv), new KeepOrder(a[1], double.Parse(a[2], Inv))));
                    break;
                }
                case "--make-first": // sol,item: the player wants it made before the others from that sol
                {
                    var a = args[++i].Split(',');
                    manifest.Add((double.Parse(a[0], Inv), new MakeFirstOrder(a[1], true)));
                    break;
                }
                case "--night": // sol,building id or kind[,off]: a night shift there from that sol, or none
                {
                    var a = args[++i].Split(',');
                    manifest.Add((double.Parse(a[0], Inv), new NightOrder(a[1], a.Length < 3 || a[2] != "off")));
                    break;
                }
                case "--fit": // sol,building id or kind (its first one standing),upgrade[,off]: fit an upgrade there at that sol, or take it out
                {
                    var a = args[++i].Split(',');
                    manifest.Add((double.Parse(a[0], Inv), new FitOrder(a[1], a[2], a.Length < 4 || a[3] != "off")));
                    break;
                }
                case "--keep-survey": // sol,vehicle id: that vehicle goes on surveying by itself from that sol
                {
                    var a = args[++i].Split(',');
                    manifest.Add((double.Parse(a[0], Inv), new KeepSurveyOrder(a[1], true, double.NaN)));
                    break;
                }
                case "--lab": // sol,job: give the science lab a job at that sol (node:<id> researches a tech map node, exp:<id> runs an experiment, "" cancels)
                {
                    var a = args[++i].Split(',');
                    manifest.Add((double.Parse(a[0], Inv), new LabOrder(a.Length > 1 ? a[1] : "")));
                    break;
                }
                default: Console.Error.WriteLine($"unknown argument {args[i]}"); return 2;
            }
        }
        if (doorPort > 0) { var game = doorLoad != null ? ColonyHost.LoadSave(dataDir, doorLoad) : ColonyHost.Load(dataDir, scenario, crew, MapSeed); PrintMap(game); return Door.Run(game, doorPort, doorDir); }
        if (solverCases > 0) return ColonyHost.CheckSolver(MapSeed ?? 1, solverCases, Console.WriteLine) ? 0 : 1;
        if (buildRun) return BuildRun.Run(dataDir, scenario, sols, places);
        if (checkSavesAt is { } at) return SaveChecks.Run(dataDir, scenario, crew, at, sols, places, manifest.Where(x => x.Order is TroubleOrder or FitOrder or DismantleOrder && x.Sol < at).OrderBy(x => x.Sol).ToList());
        if (saveBench) return SaveChecks.Bench(dataDir, scenario, crew);
        return benchTicks > 0 ? Bench(dataDir, scenario, crew, benchTicks, places) : Run(dataDir, scenario, crew, sols, printEvery, horizon, reportHour, places, traceSites, manifest, flowsFrom, play, wild, needsAt);
    }


    /// <summary>The card before a building is taken apart, as the player reads it (without the forecast).</summary>
    static void PrintDismantle(ColonySnapshot s, GameData data, BuildingSnap b)
    {
        if (Deck.DismantleNo(s, b) is { } no) { Console.WriteLine($"  dismantle {b.Name} ({b.Id}): no. {no}"); return; }
        var card = Deck.Dismantle(s, data, b, null, null);
        Console.WriteLine($"  {card.Title} {card.Lead}");
        foreach (var c in card.Choices) Console.WriteLine($"    {c.Head}: " + string.Join("; ", c.Rows.Select(r => $"{r.Left} {r.Right}")));
    }

    /// <summary>What the player reads at this moment: HALE-9's line and every row of what needs you, with its tone and button, on the
    /// game's own forecast, as far as it looks at this size (spine.json forecast).</summary>
    static void PrintNeeds(ColonyHost host)
    {
        var s = host.Snapshot();
        long f0 = Stopwatch.GetTimestamp();
        var f = host.Forecast(host.Data.Spine.ForecastSols(s.Crew.Alive));
        Console.WriteLine(string.Format(Inv, "  forecast: {0:0} sols ahead for {1} crew in {2:0.0} s", f.HorizonSols, s.Crew.Alive, Stopwatch.GetElapsedTime(f0).TotalSeconds));
        var voice = Deck.Speak(s, f, host.Data, everyGoal: true);
        var needs = voice.Needs;
        Console.WriteLine($"  needs sol {s.Sol:0.00}: HALE-9 ({voice.Card.Tone}) {Deck.CardLine(voice.Card)}");
        Console.WriteLine("    goals: " + string.Join("; ", voice.Goals.Where(g => g.Step != GoalStep.Later || g.Goal.Id == voice.Card.GoalId).Take(8).Select(g => $"{(g.Goal.Id == voice.Card.GoalId ? "*" : "")}{g.Goal.Id} {g.Step} {Deck.GoalMeasure(g.Goal, host.Data)}")));
        if (f.DeathsAhead > 0) Console.WriteLine(string.Format(Inv, "    doom: {0} by sol {1:0} of {2}; short nights {3}/{4}; crowded {5} at {6:0}; break {7} no spares {8} at {9:0}", f.DeathsAhead, f.StartSol + f.DeathSols, f.DeathCause,
            f.ShortNights, f.NightsAhead, f.CrowdedShip ?? "-", f.StartSol + (f.CrowdedSols ?? 0), f.BreakPart ?? "-", f.BreakNoSpares, f.StartSol + (f.BreakSols ?? 0)));
        foreach (var n in needs)
        {
            Print("", n);
            foreach (var x in n.Steps) Print("   then: ", x);
            if (n.Under.Count > 0) Console.WriteLine($"       + {n.Follows}");
            foreach (var x in n.Under) Print("     . ", x);
        }

        static void Print(string mark, Need n) => Console.WriteLine($"    {mark}[{n.Tone}] {n.Title} | {n.Detail}{(n.Goal != null ? $" (+{n.Goal.Pays:0})" : "")}{(n.Verb != null ? $"  -> {n.Verb}" : "")}");
    }

    static bool Evenings;

    /// <summary>What HALE-9 says of this sol at 22:00, as the card shows it.</summary>
    static EveningMarks PrintEvening(ColonyHost host, EveningMarks? was)
    {
        var s = host.Snapshot();
        var voice = Deck.Speak(s, host.Forecast(host.Data.Spine.ForecastSols(s.Crew.Alive)), host.Data);
        long t0 = Stopwatch.GetTimestamp();
        var r = Deck.Evening(s, host.Data, voice, was);
        double ms = Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
        Console.WriteLine(string.Format(Inv, "  EVENING {0} ({1:0.00} ms){2}: ", r.Title, ms, Deck.EveningFits(r, voice) ? "" : ", waits: " + voice.Card.Title) + string.Join(" / ", r.Lines) + (r.Row is { } n ? $" => {voice.Card.Verb ?? n.Verb ?? "Show"} [{n.Tone}]" : ""));
        return Deck.EveningNow(s, host.Data);
    }

    /// <summary>Tick budget: build the colony, warm up a sol, then time ticks.</summary>
    static int Bench(string dataDir, string scenario, int crew, int ticks, List<Order> places)
    {
        var sw = Stopwatch.StartNew();
        var host = ColonyHost.Load(dataDir, scenario, crew, MapSeed);
        PrintMap(host);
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
        if (places.Count > 0)
        {
            // a layout change compiles the model again and carries the state across: what that costs at this size
            foreach (var o in places) host.Order(o);
            long p0 = Stopwatch.GetTimestamp();
            host.Step();
            Console.WriteLine(string.Format(Inv, "relayout tick ({0} sites placed): {1:0.0} ms", places.Count, (Stopwatch.GetTimestamp() - p0) * 1000.0 / Stopwatch.Frequency));
        }
        var snap = host.Snapshot();
        Console.WriteLine(string.Format(Inv, "{0} ticks ({1:0.##} sols) after a 1-sol warm-up: mean {2:0.000} ms/tick, median {3:0.000}, p99 {4:0.000}, max {5:0.000}",
            ticks, ticks * host.TickS / host.SolS, mean, times[ticks / 2], times[(int)(ticks * 0.99)], times[^1]));
        Console.WriteLine(string.Format(Inv, "alive {0}, dead {1}, cuts this tick {2}, battery {3:0.0}%",
            snap.Crew.Alive, snap.Crew.Dead, snap.Cuts.Count, snap.BatteryFrac * 100));
        return 0;
    }

    static int Run(string dataDir, string scenario, int crew, double sols, int printEvery, double horizon, double reportHour, List<Order> places, bool traceSites,
        List<(double Sol, Order Order)> manifest, double? flowsFrom = null, bool play = false, int? wild = null, List<double>? needsAt = null)
    {
        needsAt = needsAt?.OrderBy(x => x).ToList() ?? new List<double>();
        var stormCheck = new StormCheck();   // HALE-9's storm check: the worst inside every storm (StormCheck.cs)
        var flareCheck = new FlareCheck();   // what each solar flare cost
        var hullCheck = new HullCheck();     // and each hull puncture
        var scoutBot = Scouts > 0 ? new ScoutBot(Scouts) : null;
        var driveBot = Drive ? new DriveBot() : null;
        var haulBot = Dig ? new HaulBot() : null;
        var outpostBot = Outpost ? new OutpostBot() : null;
        double haulSol = -1;
        bool driveOk = true;
        double scoutSol = 0;
        var host = ColonyHost.Load(dataDir, scenario, crew, MapSeed);
        PrintMap(host);
        foreach (var o0 in places)
        {
            var o = (PlaceOrder)o0;
            if (double.IsNaN(o.X))
            {
                var spot = Spots.Find(host.Data, host.Snapshot(), o.Kind, host.World);
                if (spot is not { } sp) { Console.WriteLine($"place {o.Kind}: no spot found"); continue; }
                o = new PlaceOrder(o.Kind, sp.X, sp.Y, sp.Rot);
            }
            var c = host.CheckPlace(o.Kind, o.X, o.Y, o.Rot);
            Console.WriteLine($"place {o}: {(c.Ok ? "ok" : Why.Placement(c, host.Data))}");
            host.Order(o);
            host.ApplyOrders();
        }
        var bot = play || wild != null ? new QuickBot(host, wild) : null;
        bool glance = bot != null && flowsFrom == null && SaveMoments == null && scoutBot == null && driveBot == null && haulBot == null && outpostBot == null;
        long total = (long)Math.Ceiling(sols * host.SolS / host.TickS);
        Console.WriteLine($"{host.Scenario.Name}: {host.CrewCount} colonists, {host.BuildingCount} buildings, {sols} sols, tick {host.TickS} s");
        int nextReportSol = (int)(host.TimeS / host.SolS), evening = int.MinValue; EveningMarks? marks = null;
        double lastHour = host.Snapshot().LocalHour;
        LogSnap? lastLine = null;
        var sw = Stopwatch.StartNew();
        double forecastMs = 0;
        int nextLine = 0;
        long flowTicks = 0; var flowSum = new Dictionary<string, double>(StringComparer.Ordinal);
        manifest.Sort((a, b) => a.Sol.CompareTo(b.Sol));
        double worstPaced = 0, worstUnpaced = 0; int paceLeft = 0, pacedTicks = 0;
        for (long t = 0; t < total; t++)
        {
            while (nextLine < manifest.Count && host.TimeS / host.SolS >= manifest[nextLine].Sol)
            {
                Console.WriteLine($"  sol {host.TimeS / host.SolS:0.0}: {manifest[nextLine].Order}");
                var due = manifest[nextLine++].Order;
                if (due is KeepSurveyOrder ks) due = KeepSurveyOrder.For(host.Data, ks.VehicleId, ks.On, host.SolS);
                if (due is PlaceOrder { X: double.NaN } at)
                {
                    if (Spots.Find(host.Data, host.Snapshot(), at.Kind, host.World) is not { } spot) { Console.WriteLine($"  place {at.Kind}: no spot found"); continue; }
                    due = new PlaceOrder(at.Kind, spot.X, spot.Y, spot.Rot);
                }
                // --off names a kind as well: ids of what the bot placed are not known beforehand
                if (due is SwitchOrder lost && host.Snapshot().Buildings is var all && !all.Any(b => b.Id == lost.BuildingId) && all.FirstOrDefault(b => b.Kind == lost.BuildingId && b.Work == null) is { } first)
                    due = lost with { BuildingId = first.Id };
                if (due is StaffOrder ask && host.Snapshot().Buildings is var some && !some.Any(b => b.Id == ask.BuildingId) && some.FirstOrDefault(b => b.Kind == ask.BuildingId && b.Work == null) is { } works)
                    due = ask with { BuildingId = works.Id };
                if (due is NightOrder late && host.Snapshot().Buildings.FirstOrDefault(b => b.Id == late.BuildingId || b.Kind == late.BuildingId && b.Work == null) is { } lateAt) due = late with { BuildingId = lateAt.Id };
                if (due is BuildFirstOrder mark && host.Snapshot().Buildings.FirstOrDefault(b => b.Work != null && (b.Id == mark.BuildingId || b.Kind == mark.BuildingId)) is { } site) due = mark with { BuildingId = site.Id };
                if (due is DismantleOrder gone && host.Snapshot() is var then && (then.Buildings.FirstOrDefault(b => b.Id == gone.BuildingId) ?? then.Buildings.FirstOrDefault(b => b.Kind == gone.BuildingId && b.Work == null)) is { } old)
                {
                    due = gone with { BuildingId = old.Id };
                    PrintDismantle(then, host.Data, old);
                }
                if (due is FitOrder put && host.Snapshot().Buildings is var those && !those.Any(b => b.Id == put.BuildingId) && those.FirstOrDefault(b => b.Kind == put.BuildingId && b.Work == null) is { } fitTo)
                    due = put with { BuildingId = fitTo.Id };
                host.Order(due);
            }
            long stepT0 = Stopwatch.GetTimestamp();
            try { host.Step(); } // the scenario's script is a standing order in the plan
            catch (Exception e) when (bot != null) { Console.WriteLine($"FAILED: sol {host.TimeS / host.SolS:0.00}, the game crashed. {bot.Last}\n{e}"); return 1; }
            double stepMs = Stopwatch.GetElapsedTime(stepT0).TotalMilliseconds;
            if (driveBot != null && t > 0) { if (paceLeft > 0) { worstPaced = Math.Max(worstPaced, stepMs); pacedTicks++; } else worstUnpaced = Math.Max(worstUnpaced, stepMs); }
            if (paceLeft > 0) { paceLeft--; double rest = PaceMs - Stopwatch.GetElapsedTime(stepT0).TotalMilliseconds; if (rest > 0) Thread.Sleep(TimeSpan.FromMilliseconds(rest)); }
            if (glance && t % 10 != 0 && t != total - 1) continue;   // the quick bot looks up every ten minutes; a picture of the colony after every tick took longer than the colony
            var tickSnap = host.Snapshot();
            var snapHour = tickSnap.LocalHour;
            if (SaveMoments != null && tickSnap.Log.Count > 0 && !ReferenceEquals(tickSnap.Log[^1], lastLine))
            {
                lastLine = tickSnap.Log[^1];
                Directory.CreateDirectory(SaveMoments);
                host.Save(Path.Combine(SaveMoments, string.Format(Inv, "{0:000.000}-{1}.mcsave", tickSnap.Sol, lastLine.Kind)));
            }
            if (Math.Floor(snapHour) != Math.Floor(lastHour) || t == total - 1)
            {
                stormCheck.Sample(tickSnap, t == total - 1);   // the tick's own snapshot: a second one an hour cost 0.25 ms/tick at 1000 crew
                flareCheck.Sample(tickSnap, t == total - 1);
            }
            hullCheck.Sample(tickSnap, t == total - 1);
            if (scoutBot != null && Math.Floor(snapHour) != Math.Floor(lastHour))
            {
                scoutBot.Hour(host, tickSnap);
                if (Math.Floor(tickSnap.Sol) != scoutSol) { scoutSol = Math.Floor(tickSnap.Sol); scoutBot.Sol(host, tickSnap); }
            }
            if (driveBot != null && Math.Floor(snapHour * 4) != Math.Floor(lastHour * 4)) { int sent = driveBot.Trips; driveBot.Hour(host, tickSnap); if (PaceMs > 0 && driveBot.Trips - sent >= 2) { paceLeft = 120; Console.WriteLine($"  pacing 120 ticks at {PaceMs:0} ms after {driveBot.Trips - sent} routes sent together"); } }
            if (outpostBot != null && Math.Floor(snapHour) != Math.Floor(lastHour))
            {
                outpostBot.Hour(host, tickSnap);
                if (Math.Floor(tickSnap.Sol) != haulSol) { haulSol = Math.Floor(tickSnap.Sol); outpostBot.Sol(tickSnap); }
            }
            if (haulBot != null && Math.Floor(snapHour) != Math.Floor(lastHour))
            {
                haulBot.Hour(host, tickSnap);
                if (Math.Floor(tickSnap.Sol) != haulSol) { haulSol = Math.Floor(tickSnap.Sol); haulBot.Sol(tickSnap); }
            }
            if (!double.IsNaN(DriveCheckSol) && host.TimeS / host.SolS >= DriveCheckSol) { DriveCheckSol = double.NaN; driveOk = DriveBot.Check(host); }
            while (needsAt.Count > 0 && host.TimeS / host.SolS >= needsAt[0])
            {
                needsAt.RemoveAt(0);
                long nT0 = Stopwatch.GetTimestamp();
                PrintNeeds(host);
                forecastMs += Stopwatch.GetElapsedTime(nT0).TotalMilliseconds;
            }
            if (bot != null)
            {
                long botT0 = Stopwatch.GetTimestamp();
                try { bot.Tick(tickSnap); } catch (Exception e) { Console.WriteLine($"FAILED: sol {tickSnap.Sol:0.00}, the game crashed. {bot.Last}\n{e}"); return 1; }
                forecastMs += Stopwatch.GetElapsedTime(botT0).TotalMilliseconds;
            }
            if (flowsFrom is { } ff && host.TimeS / host.SolS >= ff)
            {
                // per part and resource, what it made (+) and used (-) this tick, summed for a per-sol average at the end
                flowTicks++;
                foreach (var b in host.Snapshot().Buildings)
                    foreach (var f in b.Flows)
                    {
                        string key = $"{f.Resource}{(f.Vent ? " (vented)" : "")}\t{(f.PerS >= 0 ? "made" : "used")}\t{b.Kind}/{f.Part}";
                        flowSum[key] = flowSum.GetValueOrDefault(key) + f.PerS;
                    }
            }
            if (Workers && Math.Floor(snapHour) != Math.Floor(lastHour)) StaffReport.Look(tickSnap);
            if (traceSites && Math.Floor(snapHour) != Math.Floor(lastHour))
            {
                var ts = host.Snapshot();
                foreach (var b in ts.Buildings)
                    if (b.Work is { } w)
                        Console.WriteLine(string.Format(Inv, "  sol {0:0.00} {1:00}h {2}: kit {3:0}/{4:0} kg, work {5:0}%, seat {6}/{7}, haulers {8}, at pad {9}, tools {10:0}/{11:0} W | {12}",
                            ts.Sol, Math.Floor(ts.LocalHour), b.Id, w.KitKg, w.KitNeedKg, w.Done * 100, w.Crew, w.Seats, w.Haulers, w.Waiting, w.ToolsGotW, w.ToolsAskedW, Why.Site(b, ts)));
                string doing = string.Join(" ", ts.Colonists.Select(c => $"{c.Doing}{(c.CarryKg > 0 ? $"[{c.CarryKg:0}kg]" : "")}"));
                if (ts.Buildings.Any(b => b.Work != null) || ts.Colonists.Any(c => c.Doing == Snapshot.CrewDoing.Tending)) Console.WriteLine($"    crew: {doing}");
            }
            if (Evenings && Deck.IsEvening(tickSnap, host.Data) && Deck.EveningDay(tickSnap, host.Data) != evening) { evening = Deck.EveningDay(tickSnap, host.Data); marks = PrintEvening(host, marks); }
            bool crossed = lastHour < reportHour && snapHour >= reportHour || lastHour > snapHour && snapHour >= reportHour;
            lastHour = snapHour;
            if (crossed && host.TimeS / host.SolS >= nextReportSol)
            {
                nextReportSol += printEvery;
                long f0 = Stopwatch.GetTimestamp();
                Report(host, horizon, whyAll: false);
                if (Workers) StaffReport.Say();
                forecastMs += (Stopwatch.GetTimestamp() - f0) * 1000.0 / Stopwatch.Frequency;
            }
        }
        if (flowTicks > 0)
        {
            Console.WriteLine($"flows, a sol's average over {flowTicks * host.TickS / host.SolS:0.0} sols (power in kW, the rest in kg a sol):");
            foreach (var (k, v) in flowSum.OrderBy(x => x.Key, StringComparer.Ordinal))
            {
                double avg = v / flowTicks, shown = k.StartsWith("power", StringComparison.Ordinal) ? avg / 1000 : avg * host.SolS;
                if (Math.Abs(shown) > 1e-6) Console.WriteLine(string.Format(Inv, "  {0,-80} {1,10:0.000}", k.Replace("\t", "  "), shown));
            }
        }
        bot?.Total();
        double simMs = sw.Elapsed.TotalMilliseconds - forecastMs;
        Console.WriteLine(string.Format(Inv, "ran {0} ticks: {1:0.000} ms/tick for the colony; forecasts and reports took {2:0.0} s", total, simMs / total, forecastMs / 1000));
        Report(host, horizon, whyAll: true);
        var end = host.Snapshot();
        if (TracksTo != null && host.Snapshot().Tracks is { } tr) File.WriteAllLines(TracksTo, tr.Marks.Select(q => string.Format(Inv, "{0:0.00} {1:0.00} {2:0.00000} {3} {4:0.000}", q.X, q.Y, q.Sol, q.Veh, q.H)));
        if (SaveTo != null) { host.Save(SaveTo); Console.WriteLine($"saved to {SaveTo}"); }
        bool dead = end.Crew.Dead > 0 && wild == null;   // the wild one is meant to get people killed: that it can is no bug
        Console.WriteLine(!dead ? $"DONE: {end.Crew.Dead} deaths, ledgers balanced every tick, no negative stock" : $"FAILED: {end.Crew.Dead} deaths");
        if (host.OddAmounts > 0) Console.WriteLine($"FAILED: the solver was handed {host.OddAmounts} numbers that are no amounts");
        if (driveBot != null)
        {
            Console.WriteLine(string.Format(Inv, "drive bot: worst tick {0:0.0} ms over {1} paced ticks after routes were sent; {2:0.0} ms worst elsewhere", worstPaced, pacedTicks, worstUnpaced));
            Console.WriteLine($"drive bot: {driveBot.Trips} routes sent, {driveBot.Finds} radar finds, tracks {(end.Tracks?.Points.Length ?? 0) / 2} points");
            foreach (var v in end.Vehicles) Console.WriteLine(string.Format(Inv, "  {0} ({1}): {2}, battery {3:0}%, odometer {4:0.0} km", v.Id, v.Kind, v.Status, v.ChargeFrac * 100, v.OdometerM / 1000));
        }
        outpostBot?.Total(end.Sol);
        if (outpostBot != null) Console.WriteLine($"outpost bot: saves {(outpostBot.SavesOk ? "load back equal" : "FAILED")}");
        if (haulBot != null) Console.WriteLine($"haul bot: {haulBot.Hauls} loads tipped; mid-haul saves {(haulBot.SavesOk ? "load back equal" : "FAILED")}");
        return !dead && (bot?.SavesOk ?? true) && host.OddAmounts == 0 && driveOk && (haulBot?.SavesOk ?? true) && (outpostBot?.SavesOk ?? true) ? 0 : 1;
    }

    static void Report(ColonyHost host, double horizon, bool whyAll)
    {
        var s = host.Snapshot();
        var st = s.Stores.ToDictionary(x => x.Resource);
        string Kg(string r) => st.TryGetValue(r, out var v) ? v.Level.ToString("0.0", Inv) : "-";
        var air = s.Air.FirstOrDefault();
        Console.WriteLine();
        if (s.Tech is { } tech)
            Console.WriteLine(string.Format(Inv, "  tech: {0} | samples {1} (+{2} aboard, {3} used) | points {4:0} | lit {5}; open {6}; researched {7}, made here {8} | locked kinds {9} | labs {10}, clean water {11:0} kg (floor {12:0} kg) | lab note {13}",
                tech.Job is { } j ? $"{j.Label} {j.DoneS / 3600:0.0}/{j.NeedS / 3600:0.0} lab-h at {j.RatePerS:0.00}, water {j.DrawnKg:0.0}/{j.WaterKg:0} kg ({j.BurnedKg:0.0} burned)" : "lab idle",
                tech.Samples, tech.SamplesAboard, tech.SamplesUsed, tech.Points, string.Join(",", tech.Nodes.Where(n => n.Lit).Select(n => n.Id)), string.Join(",", tech.Nodes.Where(n => n.Stage == TechStage.Open).Select(n => n.Id)),
                string.Join(",", tech.Nodes.Where(n => n.Stage >= TechStage.Researched).Select(n => n.Id)), string.Join(",", tech.Nodes.Where(n => n.Stage == TechStage.MadeOnMars).Select(n => n.Id)),
                tech.Locks.Count, tech.Labs, tech.CleanWaterKg, tech.FloorKg, tech.Note));
        Console.WriteLine(string.Format(Inv,
            "sol {0:0.00} {1:00.0}h | crew {2}/{3} | battery {4:0.0}% | gen {5:0.00} kW load {6:0.00} kW | O2 {7:0.00} CO2 {8:0.000} N2 {9:0.00} kPa | water {10} dirty {11} food {12} buffer gas {13} kg",
            s.Sol, s.LocalHour, s.Crew.Alive, s.Crew.Alive + s.Crew.Dead, s.BatteryFrac * 100, s.GenerationW / 1000, s.LoadW / 1000,
            air?.O2Kpa ?? 0, air?.Co2Kpa ?? 0, air?.N2Kpa ?? 0, Kg("water_clean"), Kg("water_dirty"), Kg("food"), Kg("n2_bottled")));
        Console.WriteLine(string.Format(Inv, "  ledger: mass error {0:0.0e0} kg (vented {1:0.00} kg, taken in from Mars {8:0.00} kg, landed from Earth {9:0} kg), energy error {2:0.0e0} J of {3:0.0} kWh generated; MS held {10:0} (earned {11:0}, spent {12:0}, error {13:0.0e0}); needs min O2 {4:0.00} water {5:0.00} food {6:0.00} sleep {7:0.00}",
            s.Ledger.MassErrorKg, s.Ledger.MassVentedKg, s.Ledger.EnergyErrorJ, s.Ledger.EnergyGeneratedJ / 3.6e6,
            s.Crew.MinO2, s.Crew.MinWater, s.Crew.MinFood, s.Crew.MinSleep, s.Ledger.MassTakenInKg, s.Ledger.MassLandedKg,
            s.Ledger.MsHeld, s.Ledger.MsEarned, s.Ledger.MsSpent, s.Ledger.MsError));
        if (Environment.GetEnvironmentVariable("MCS_LEGS") is { Length: > 0 } legs)   // a debug aid: the legs of colonists from index N on
            foreach (var c in s.Colonists.Skip(int.Parse(legs, Inv)))
                Console.WriteLine(string.Format(Inv, "  leg {0} {1}: ({2:0.0},{3:0.0}) t{4:0} -> ({5:0.0},{6:0.0}) t{7:0} now t{8:0} {9} out={10}",
                    c.Index, c.Name, c.X0, c.Y0, c.T0, c.X1, c.Y1, c.T1, s.TimeS, c.Doing, c.Outside));
        foreach (var b in s.Buildings.Where(b => b.Lock != null))
            Console.WriteLine(string.Format(Inv, "  lock {0}: {1} ports, {2} cycles done, waited {3:0.0} crew-hours for a free port ({4:0.0} min a cycle on average){5}", b.Id, b.Lock!.Ports, b.Lock.Done,
                b.Lock.WaitedS / 3600, b.Lock.Done > 0 ? b.Lock.WaitedS / 60 / b.Lock.Done : 0, b.Heat is { } v ? string.Format(Inv, ", room {0:0.0} C", v.TempK - 273.15) : ""));
        if (s.Crew.BirthHold is not (BirthHold.Off or BirthHold.None)) Console.WriteLine($"  babies: {s.Crew.BirthHold} {s.Crew.BirthWhy}");
        if (s.Crew.Children > 0 || s.Colonists.Any(c => c.Alive && !double.IsNaN(c.DueSol)))
            Console.WriteLine($"  children: {s.Crew.Children} of {s.Crew.Alive}; expecting: {string.Join(", ", s.Colonists.Where(c => c.Alive && !double.IsNaN(c.DueSol)).Select(c => $"{c.Name} sol {c.DueSol:0}"))}; Mars-born: {string.Join(", ", s.Colonists.Where(c => !double.IsNaN(c.BornSol)).Select(c => $"{c.Name} sol {c.BornSol:0} {(c.Alive ? Deck.Status(c, s.TimeS) : "dead")}"))}");
        Console.WriteLine(string.Format(Inv, "  mood: mean {0:0.00} ({1}), {2:0.00} to {3:0.00}, {4} low; most on their minds: {5} ({6}); company {7:0.00} comfort {8:0.00} clean {9:0.00}; {10} bad days so far, {11} on now", s.Crew.Mood, s.Crew.Feeling,
            s.Colonists.Where(c => c.Alive).Select(c => c.Mood).DefaultIfEmpty(0).Min(), s.Colonists.Where(c => c.Alive).Select(c => c.Mood).DefaultIfEmpty(0).Max(), s.Crew.LowMoods, s.Crew.MoodCause, s.Crew.MoodCauseN,
            s.Colonists.Where(c => c.Alive).Select(c => c.Company).DefaultIfEmpty(0).Average(), s.Colonists.Where(c => c.Alive).Select(c => c.Comfort).DefaultIfEmpty(0).Average(), s.Colonists.Where(c => c.Alive).Select(c => c.Clean).DefaultIfEmpty(0).Average(), s.Crew.BadDays, s.Colonists.Count(c => c.Alive && !double.IsNaN(c.BadDayEndS))));
        if (whyAll)
            foreach (var g in s.Colonists.Where(c => c.Alive).SelectMany(c => c.Traits.Select(t => (t.Label, c.Mood, c.MoodTo))).GroupBy(x => x.Label).OrderBy(g => g.Key, StringComparer.Ordinal))
                Console.WriteLine(string.Format(Inv, "    {0}: {1} people, mood {2:0.00}, heading for {3:0.00}", g.Key, g.Count(), g.Average(x => x.Mood), g.Average(x => x.MoodTo)));
        if (whyAll)
            foreach (var c in s.Colonists.Where(c => c.Alive).OrderBy(c => c.Mood).Where((c, k) => k < 4 || k == s.Crew.Alive - 1 || c.Job == CrewJob.Use || !double.IsNaN(c.BadDayEndS)))
                Console.WriteLine($"    #{c.Index} {c.Name}, {Deck.Status(c, s.TimeS)} ({string.Join(", ", c.Traits.Select(t => t.Label))}): {Deck.MoodLine(s, c)}");
        Console.WriteLine("  crew doing: " + string.Join(", ", s.Colonists.Where(c => c.Doing != CrewDoing.Dead).GroupBy(c => c.Doing).OrderByDescending(g => g.Count()).Select(g => $"{g.Count()} {g.Key}")));
        if (s.Earth is { } e)
        {
            foreach (var ds in s.Storms)
                Console.WriteLine(string.Format(Inv, "  storm: {0} {1}, warned sol {2:0.00}, starts {3:0.00}, peak {4:0.00}-{5:0.00}, clear {6:0.00}; sunlight now {7:P0}{8}",
                    ds.Label, ds.Phase, ds.WarnSol, ds.StartSol, ds.PeakSol, ds.PeakEndSol, ds.EndSol, ds.Insolation, ds.OutsideHold ? ", rovers wait" : ""));
            foreach (var g in e.Goals.Where(g => g.State != GoalState.Open)) Console.WriteLine(string.Format(Inv, "  goal {0} sol {1:0.00}: {2} (+{3:0})", g.State, g.Sol, g.Label, g.Pays));
            Console.WriteLine(string.Format(Inv, "  earth: goals met {0}/{1} | next window {2} launches sol {3:0}{4} | manifest {5} | {6}",
                e.Goals.Count(g => g.State == GoalState.Met), e.Goals.Count, e.NextWindow, e.LaunchSol, e.LaunchHeld ? " (held: a ship waits in orbit)" : "",
                e.Manifest.Count == 0 ? "empty" : string.Join(", ", e.Manifest.Select(l => $"{l.Count} {l.Label}")),
                e.SeatFor >= 0 ? $"seats {e.SeatFor}: {(e.SeatOk ? "booked" : "held")} {e.SeatWhy}" : ""));
            if (s.Buildings.Where(b => b.Fits.Count > 0).Select(b => $"{b.Id} [{string.Join(" ", b.Fits)}]").Concat(s.Upgrades.Select(u => $"all [{u}]")).ToList() is { Count: > 0 } upgraded) Console.WriteLine("  upgrades: " + string.Join(", ", upgraded));
            if (s.Link is { } lk)
                Console.WriteLine(string.Format(Inv, "  link: {0}{1:0.0} GB/sol ({2}), calls {3:P0} of {4:0.0} GB/sol, {5} results waiting ({6:0.0} GB, {7:0} MS), {8:0.0} GB sent, delay {9:0} min, flare word {10:0.0} h, silence sol {11:0}-{12:0}",
                    lk.Down ? "DOWN, " : "", lk.GbSol, string.Join(", ", lk.Dishes.Select(d => $"{d.Id} {d.Why}")), lk.CallsShare, lk.CallsAskGbSol, lk.Results.Count, lk.WaitingGb, lk.WaitingMs, lk.SentGb, lk.DelayMin, lk.FlareNoticeH, lk.SunFromSol, lk.SunToSol));
            if (e.Depot.Count > 0)
                Console.WriteLine(string.Format(Inv, "  depot: {0} | drops {1} | {2}", string.Join(", ", e.Depot.Select(d => $"{d.Left} {d.Label} {d.Price:0}")),
                    e.Drops.Count == 0 ? "none" : string.Join(", ", e.Drops.Select(d => $"{d.Label} {(d.Down ? "down" : "lands")} sol {d.LandSol:0.0}")), e.DepotNote));
            foreach (var sh in e.Ships.Where(x => x.State != ShipState.Down || x.LandSol > s.Sol - 10))
                Console.WriteLine(string.Format(Inv, "  ship: {0} (window {1}) {2}, {3} seats, {4}{5}", sh.Label, sh.Window,
                    sh.State switch { ShipState.Flying => $"arrives sol {sh.LandSol:0}", ShipState.Parked => $"parked in orbit since sol {sh.ParkedSol:0.0}, supplies {sh.SuppliesLeftSols:0.0} sols: {sh.Why}", _ => $"down at {sh.X:0},{sh.Y:0}" },
                    sh.Seats, string.Join(", ", sh.Cargo.Select(c => $"{c.Count} {c.Label}")),
                    (sh.CargoDown && sh.State != ShipState.Down ? " (cargo down)" : "") + (sh.CrowdedSol >= 0 ? string.Format(Inv, " (crew landed crowded sol {0:0.0})", sh.CrowdedSol) : "")
                    + (sh.LandWord.Length > 0 ? $" | earth: {sh.LandWord}" : "")));
        }
        Console.WriteLine(string.Format(Inv, "  heat: outside {0:0.0} C | {1} | heat ledger error {2:0.0e0} J of {3:0.0} kWh in",
            s.OutsideK - 273.15, string.Join(" | ", s.Volumes.Take(6).Select(v => string.Format(Inv, "{0} {1:0.0} C (heaters {2:0.00}+{3:0.00} kW, radiator {4:0.00} kW)",
                v.Name, v.TempK - 273.15, v.HeaterLsW / 1000, v.HeaterComfortW / 1000, v.RadiatorW / 1000))), s.HeatErrorJ, s.HeatInJ / 3.6e6));
        // homes (habitats): bunks taken per home, its air now, what its walls see, the dose inside; the crew's doses
        var homes = s.Buildings.Where(b => b.Beds > 0).ToList();
        if (homes.Count > 0)
        {
            var byKind = homes.GroupBy(b => b.Name).Select(g => string.Format(Inv, "{0} x{1}: {2}/{3} bunks, {4:0.0}-{5:0.0} C (walls see {6:0} C), {7:0.#} mSv/yr",
                g.Key, g.Count(), g.Sum(b => b.BedsTaken), g.Sum(b => b.Beds), g.Min(b => (b.Heat?.TempK ?? double.NaN) - 273.15), g.Max(b => (b.Heat?.TempK ?? double.NaN) - 273.15),
                g.Average(b => (b.Heat?.WallsSeeK ?? double.NaN) - 273.15), g.First().DoseMsvYr));
            var alive = s.Colonists.Where(c => c.Alive).ToList();
            Console.WriteLine(string.Format(Inv, "  homes: {0} | crew without a bunk {1} | dose so far {2:0.0}-{3:0.0} mSv (open ground {4:0} mSv/yr)", string.Join(" | ", byKind),
                alive.Count(c => !c.HasBed), alive.Select(c => c.DoseMsv).DefaultIfEmpty(0).Min(), alive.Select(c => c.DoseMsv).DefaultIfEmpty(0).Max(), homes[0].OpenDoseMsvYr));
        }
        foreach (var g in s.Colonists.Where(c => c.Death != null).GroupBy(c => (c.Death!.Cause, c.Death.Place)).Take(6))
            Console.WriteLine(string.Format(Inv, "  deaths: {0} of {1} at {2}, first sol {3:0.00}", g.Count(), g.Key.Cause, g.Key.Place, g.Min(c => c.Death!.Sol)));
        foreach (var w in s.Buildings.Where(b => b.Work is { DigM3: > 0 }))
            Console.WriteLine(string.Format(Inv, "  dig: {0} {1:0}% ({2:0} of {3:0} m3 dug; spoil {4:0.0} of {5:0.0} t)", w.Name, w.Work!.Done * 100,
                w.Work.DigM3 * Math.Clamp((w.Work.DoneS - w.Work.LevelS) / Math.Max(1, w.Work.DigS), 0, 1), w.Work.DigM3, w.Work.SpoilDoneKg / 1000, w.Work.SpoilKg / 1000));
        Console.WriteLine(string.Format(Inv, "  wear: spares {0:0} kg, repairs open {1}, cleanings open {2}, broken {3}, dustiest panel {5:0.0}% | {4}", s.SparesKg, s.RepairsOpen, s.CleaningsOpen, s.PartsBroken,
            string.Join(", ", s.Buildings.SelectMany(b => b.Wear.Select(w => (b, w))).OrderBy(x => x.w.Condition).Take(4)
                .Select(x => string.Format(Inv, "{0} {1:0}%{2}", x.w.Part, x.w.Condition * 100, x.w.SolsToBreak is { } t ? string.Format(Inv, " (breaks in {0:0} sols)", t) : ""))),
            s.Buildings.Select(b => b.Dust).DefaultIfEmpty(1).Min() * 100));
        Console.WriteLine(string.Format(Inv, "  soil: without Earth {0:0} sols ({1} first) | {2}", s.Earth?.QuietSols, s.Earth?.QuietFirst ?? "none",
            string.Join(", ", s.Buildings.Where(b => b.Soil != null).Select(b => string.Format(Inv, "{0} {1:0}% ({2:0} of {3:0} kg, +{4:0.00} a sol)", b.Id, b.Soil!.Share * 100, b.Soil.Kg, b.Soil.FullKg, b.Soil.GainKgSol)))));
        string[] chain = { "food", "waste", "compost", "regolith", "steel", "slag", "scrap", "spares", "polymer", "bricks", "beams", "panels", "glass", "o2_bottled" };
        var have = chain.Where(st.ContainsKey).Select(r => string.Format(Inv, "{0} {1:0.0}/{2:0} kg", r, st[r].Level, st[r].Capacity)).ToList();
        if (have.Count > 0) Console.WriteLine("  industry: " + string.Join(", ", have));
        var f = host.Forecast(horizon);
        string Clock(double? v) => v is { } x ? x.ToString("0.0", Inv) + " sols" : $"> {horizon:0} sols";
        Console.WriteLine($"  forecast: air {Clock(f.AirSols)}{(f.AirWhat != null ? $" ({f.AirWhat})" : "")}, water {Clock(f.WaterSols)}, food {Clock(f.FoodSols)}, battery empty {Clock(f.BatteryEmptySols)} (lowest {f.BatteryMinFrac * 100:0.0}%), deaths ahead {f.DeathsAhead}, " +
            $"no spares {(f.SparesOutAtRateSols is { } so ? (f.SparesOutSols != null ? $"in {so:0.0} sols" : $"in ~{so:0} sols at this rate") : f.SparesGrowing ? "never at this rate" : $"> {horizon:0} sols (none used)")} ({f.SparesStartKg:0} -> {f.SparesEndKg:0} kg)");
        if (f.StormSeen) Console.WriteLine(string.Format(Inv, "  forecast through the storm: {0}; O2 lowest {1:0.00} kPa, CO2 highest {2:0.000} kPa, coldest home {3:0.0} C",
            MarsColony.Advice.Deck.StormOutlook(s, f), f.StormMinO2Kpa, f.StormMaxCo2Kpa, f.StormMinHomeK - 273.15));
        foreach (var stk in f.StockOuts) Console.WriteLine(string.Format(Inv, "  stock: {0} in {1}{2:0.0} sols (sol {3:0}), {4:0.0} kg now", stk.What, stk.InHorizon ? "" : "~", stk.Sols, Math.Floor(f.StartSol + stk.Sols), stk.NowKg));
        if (f.GroundName != null) Console.WriteLine(string.Format(Inv, "  ground: {0} dug out {1}", f.GroundName,
            f.GroundOutSols is { } gs ? string.Format(Inv, "{0}{1:0} sols (sol {2:0}){3}", f.GroundOutInHorizon ? "in " : "in ~", gs, f.StartSol + gs, f.GroundOutInHorizon ? "" : " at this rate") : "never at this rate"));
        if (f.SeatsFor > 0) Console.WriteLine($"  earth's word on {f.SeatsFor} seats: {f.SeatsWhy}");
        if (f.CrowdedSols is { } cs) Console.WriteLine(string.Format(Inv, "  crowded landing ahead: {0} sol {1:0} ({2}){3}", f.CrowdedShip, Math.Floor(f.StartSol + cs), f.CrowdedNote,
            f.CrowdedThenSols is { } ct ? string.Format(Inv, ", {0} sol {1:0}", f.CrowdedThenWhat, Math.Floor(f.StartSol + ct)) : ""));
        Console.WriteLine(string.Format(Inv, "  forecast heat and wear: homes {0:0.0} to {1:0.0} C, harm {2}{3}, first break {4}{5}",
            f.MinHomeK - 273.15, f.MaxHomeK - 273.15, Clock(f.TempSols), f.TempWhat != null ? $" ({f.TempWhat})" : "", Clock(f.BreakSols),
            f.BreakPart != null ? $" ({f.BreakPart} at {f.BreakBuildingId}{(f.BreakNoSpares ? ", no spares" : "")}){Deck.BreakThen(f)}" : ""));
        int shown = 0;
        foreach (var b in s.Buildings)
            if (b.Work is { } w)
                Console.WriteLine(string.Format(Inv, "  site: {0} ({1}) kit {2:0}/{3:0} kg, work {4:0}%, at seat {5}/{6}, haulers {7}, at pad {8}, tools {9:0}/{10:0} W | {11}",
                    b.Name, b.Id, w.KitKg, w.KitNeedKg, w.Done * 100, w.Crew, w.Seats, w.Haulers, w.Waiting, w.ToolsGotW, w.ToolsAskedW, Why.Site(b, s)));
        foreach (var (_, line) in Why.Lines(s))
        {
            if (!whyAll && line.EndsWith(" running", StringComparison.Ordinal)) continue;
            if (!whyAll && ++shown > 12) { Console.WriteLine("  ..."); break; }
            Console.WriteLine($"  why: {line}");
        }
    }
}

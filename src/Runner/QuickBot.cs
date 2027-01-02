using System.Globalization;
using System.Text.RegularExpressions;
using MarsColony.Advice;
using MarsColony.Host;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.Runner;

/// <summary>
/// The quick bot: plays fast and without a thought, so it can run on every merge (Ivo, 2026-12-28: "check only things quickly, as a bot ... minimal amount of time").
/// It has no hands of its own: it presses the keys of the text door (Door.cs), the same presses the game sends. Two ways to play:
///   careful (--play)     takes HALE-9's advice a few times a sol in the opening and once a sol after it: if his advice kills people, this is where it shows
///   wild (--wild SEED)   presses whatever key it finds on a screen, puts buildings anywhere, sends people anywhere, calls half of it off: looks for what breaks the game
/// DoorChecks looks on. What it sees is counted and listed at the end, but fails nothing; deaths, crashes, a broken ledger and a save that loads back different do.
/// </summary>
sealed class QuickBot
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    const double OpeningSols = 20, HorizonSols = 10, CheckEveryH = 0.5, SaveEverySols = 10, WildEveryH = 1, BackOnH = 6;
    const double ThinkH = 2;   // he looks ahead once a sol, on another thread as in the game; the answer is there by the first look
    static readonly double[] OpeningHours = { 6, 8, 10, 12, 14, 16, 18, 20 }, LaterHours = { 6 };
    const int LaterEvery = 2;   // sols
    const int MostPresses = 8, MostOfOne = 3;

    readonly ColonyHost _host;
    readonly Door _door;
    readonly DoorChecks _checks;
    readonly Random? _wild;
    readonly SortedDictionary<string, (int Times, string First)> _seen = new(StringComparer.Ordinal);
    readonly Queue<string> _last = new();
    public static bool Skel;
    /// <summary>What a bot that plays badly on purpose never presses: bad has no showers and no spare battery, worse has no beds and no water either.</summary>
    /// <summary>Ivo's own pace of 30 December, by what stood when: each is laid out about as long before as it took him, and nothing else of HALE-9's list goes ahead of it.</summary>
    static readonly (string Kind, double Sol)[] IvoPace = { ("regolith_digger", 0.05), ("smelter", 0.9), ("science_lab", 1.3), ("workshop", 2.2), ("wash_station", 2.6), ("wind_turbine", 3.6), ("crew_quarters", 6.2), ("battery_bank", 7.2), ("ice_drill", 7.6), ("ice_melter", 7.7), ("common_room", 10) };
    static double _sol;
    static bool Skips(string p) => _noBrush && p.Contains("brush:") || Way switch
    {
        "ivo" => p.StartsWith("dayoff:", StringComparison.Ordinal) || p.StartsWith("place:", StringComparison.Ordinal) && (_sol < 8.5 && IvoPace.Any(x => "place:" + x.Kind == p && _sol < x.Sol) || _sol < 8.5 && !IvoPace.Any(x => "place:" + x.Kind == p) && p != "place:regolith_panel" || _sol < 14 && p is "place:smelter" && _sol > 2),
        "rooms" => p is "place:regolith_digger" or "place:smelter" or "place:workshop",
        "bad" => p.EndsWith(":dirt_bank", StringComparison.Ordinal) || p is "place:wash_station" or "place:battery_bank",
        "dry" => p is "place:ice_drill" or "place:ice_melter" or "depot:" || p.StartsWith("core:", StringComparison.Ordinal) || p.StartsWith("survey:", StringComparison.Ordinal),
        "worse" => p is "place:wash_station" or "place:battery_bank" or "place:crew_quarters" or "place:ice_drill" or "place:ice_melter" || p.StartsWith("core:", StringComparison.Ordinal) || p.StartsWith("survey:", StringComparison.Ordinal),
        _ => false,
    };
    static string? FirstOf => Way switch { "industry" => "smelter", "people" or "rooms" => "wash_station", "lab" => "science_lab", _ => null };
    readonly Dictionary<string, double> _waits = new(); double _idleH, _workH;
    /// <summary>Skeleton check: hands with nothing to do against jobs nobody is at, by day.</summary>
    void Hands(ColonySnapshot s, double dtH)
    {
        if (s.LocalHour is < 8 or > 20) return;
        foreach (var c in s.Colonists) if (c.Doing is CrewDoing.Indoors or CrewDoing.Resting && c.Job == CrewJob.None) { if (double.IsNaN(c.OffTillS)) _idleH += dtH; else _offH += dtH; } else if (c.Doing is not (CrewDoing.Sleeping or CrewDoing.Eating)) _workH += dtH;
        if (s.Sol >= 14 && s.Sol < 19 && (int)(s.Sol * 12) != _half2)
        {
            _half2 = (int)(s.Sol * 12);
            string Room(string k) => s.Buildings.FirstOrDefault(b => b.Kind == k && b.Work == null) is { } b ? $"{k.Split('_')[0]} {(s.Volumes.FirstOrDefault(v => v.BuildingId == b.Id)?.TempK ?? 0) - 273.15:0.0}C {string.Join("/", b.Parts.Where(q => q.Held != HeldWhy.None).Select(q => q.Name + ":" + q.Held))}" : k + " -";
            Console.WriteLine(string.Format(Inv, "  ROOM {0:0.00} {1:00}h switch {2} bat {3:0}% idle {4} | {5} | {6}", s.Sol, s.LocalHour, s.PowerMode, s.BatteryFrac * 100, s.Colonists.Count(c => c.Doing is CrewDoing.Indoors or CrewDoing.Resting && c.Job == CrewJob.None), Room("workshop"), Room("science_lab")));
        }
        void W(string k, double n) { if (n > 0) _waits[k] = _waits.GetValueOrDefault(k) + n * dtH; }
        W("hands", s.Colonists.Count(c => c.Hands != 0));
        W("far-on-foot", s.Colonists.Count(c => c.Load is { OnFoot: > 0 }));
        W("under40", s.Colonists.Count(c => c.Alive && c.Rested < 0.4) / 2.0);
        W("sites", s.Buildings.Count(b => b.Work is { Down: false } && s.Colonists.All(c => c.JobFor != b.Id)));
        W("bench", s.Buildings.Count(b => b.Work == null && b.Kind is "workshop" && b.Parts.Any(q => q.Name is "Beam bench" or "Spares lathe" && q.Held == HeldWhy.Crew)));
        W("lab", s.Buildings.Count(b => b.Work == null && b.Kind is "science_lab" && b.Parts.Any(q => q.Held == HeldWhy.Crew)));
        W("carry", s.Buildings.Count(b => b.Work == null && b.Trays.Any(t => t.In ? t.CapKg > 0 && t.Kg < t.CapKg * 0.5 && t.ComingKg == 0 && s.Buildings.Any(o => o.Id != b.Id && o.Trays.Any(u => !u.In && u.Resource == t.Resource && u.Kg >= t.LeastKg)) : false)));
        W("ice", s.Scout is { } sc && sc.Found.Any(f => f.Near && f.ByRadar && f.Holes < f.HolesWanted) && s.Colonists.All(c => !c.ToSpot) ? 1 : 0);
        W("dust", s.CleaningsOpen); W("repair", s.RepairsOpen);
        W("tired", s.Colonists.Count(c => c.OutsidePay > 0.5));
    } public static string Way = "industry", PowerMode = "", LiftKind = ""; int _half = -1, _half2 = -1; double _offH;
    readonly HashSet<string> _stood = new(StringComparer.Ordinal);
    Task<ForecastSnapshot>? _ahead;
    double _checkAt, _wildAt, _saveAt, _lastHour = double.NaN;
    public int Presses { get; private set; }
    public bool SavesOk { get; private set; } = true;

    public QuickBot(ColonyHost host, int? wildSeed)
    {
        _host = host;
        _wild = wildSeed is { } n ? new Random(n) : null;
        _door = new Door(host, null) { ForecastEveryS = double.PositiveInfinity, HorizonSols = _wild != null ? 1 : HorizonSols };   // it looks ahead when it looks, not after every press
        _checks = new DoorChecks(host.Data, line =>
        {
            var m = Regex.Match(line, @"^sol \S+ \S+ ([^:]+):");
            string kind = m.Success ? m.Groups[1].Value : line;
            _seen[kind] = _seen.TryGetValue(kind, out var had) ? (had.Times + 1, had.First) : (1, line);
        });
        _saveAt = host.TimeS / host.SolS + SaveEverySols;
    }

    double _eAt = double.NaN; int _eDay; readonly Dictionary<string, double> _kwh = new(), _jamH = new();
    readonly Dictionary<int, (bool Out, double At, double H, string Jobs)> _tripAt = new(); int _trips;
    double _low = 1, _high; int _loads; readonly HashSet<int> _laden = new(); readonly Dictionary<string, double> _still = new();
    int _twoH; readonly HashSet<string> _carried = new();

    readonly HashSet<string> _suitSaid = new();
    double _steelKg, _steelAt;
    readonly Dictionary<int, string> _footOf = new();
    readonly HashSet<string> _darkNow = new(StringComparer.Ordinal);
    readonly HashSet<string> _heardOf = new(StringComparer.Ordinal);
    /// <summary>Every few ticks.</summary>
    public void Tick(ColonySnapshot s)
    {
        foreach (var b in s.Buildings) foreach (string f in b.Fits) if (_stood.Add(b.Id + "+" + f)) Console.WriteLine(string.Format(Inv, "  STANDS sol {0:0.0}: +{1}", s.Sol, f));
        foreach (var b in s.Buildings) if (b.Work == null && _stood.Add(b.Id) && s.Sol > 0.05) Console.WriteLine(string.Format(Inv, "  STANDS sol {0:0.0}: {1}", s.Sol, b.Kind));
        double hours = s.Sol * 24, was = double.IsNaN(_lastHour) ? s.LocalHour - 1e-9 : _lastHour;
        _lastHour = s.LocalHour;
        if (Skel) foreach (var c in s.Colonists) if (c.Load is { Kg: > 0 } l2 && _carried.Add(c.Name + (int)(s.Sol * 12))) Console.WriteLine(string.Format(Inv, "  CARRY sol {0:0.000} {1:00.0}h {2} {3} {4:0}", s.Sol, s.LocalHour, c.Name, l2.Word, l2.Kg));
        // every trip through the airlock: how long outside, and what for
        if (Skel) foreach (var c in s.Colonists)
        {
            if (!_tripAt.TryGetValue(c.Index, out var tr)) tr = (false, 0, 0, "");
            if (c.Outside && !tr.Out) tr = (true, s.Sol, c.OutsideH, "");
            if (c.Outside && c.Job != CrewJob.None && !tr.Jobs.Contains(c.Job.ToString())) tr.Jobs += c.Job + "@" + c.JobFor + " ";
            if (!c.Outside && tr.Out) { double h = (s.Sol - tr.At) * 24.66; if (h < 0.75) Console.WriteLine(string.Format(Inv, "  SHORT sol {0:0.00} {1:00.0}h {2} out for {3:0} min, had {4:0.0}/{5:0}h: {6}", s.Sol, s.LocalHour, c.Name, h * 60, c.OutsideH, c.OutsideCapH, tr.Jobs)); tr.Out = false; _trips++; }
            _tripAt[c.Index] = tr;
        }
        if (Skel)
        {
            foreach (var c in s.Colonists)
            {
                void Once(string what, bool on) { if (on ? !_suitSaid.Add(c.Name + what) : !_suitSaid.Remove(c.Name + what)) return; if (on) Console.WriteLine(string.Format(Inv, "  SUIT sol {0:0.00} {1:00.0}h {2} {3}: air {4:0.0} h", s.Sol, s.LocalHour, c.Name, what, c.SuitH)); }
                Once("low", c.SuitLow); Once("empty", c.SuitH <= 0.01); Once("bench", c.AtBench == 1); Once("seals", c.AtBench == 2);
            }
            if (s.Scout is { } sco) foreach (var f in sco.Found) if (f.Bores.Count > 0 && _suitSaid.Add("bore" + f.Index + ":" + f.Bores.Count)) Console.WriteLine(string.Format(Inv, "  HOLE sol {0:0.00} {1:00.0}h number {2}, {3} of {4}", s.Sol, s.LocalHour, f.Bores.Count, f.Holes, f.HolesWanted));
            if (Environment.GetEnvironmentVariable("BORES") != null && s.Vehicles.FirstOrDefault(v => v.Status.Contains("the ice")) is { } bv && _suitSaid.Add("bt" + (int)(s.Sol * 72))) Console.WriteLine(string.Format(Inv, "  BORE sol {0:0.00} {1:00.0}h {2} | ", s.Sol, s.LocalHour, bv.Status) + string.Join(" | ", s.Colonists.Select(c => string.Format(Inv, "{0} {1} {2} air {3:0.0} at {4:0}", c.Name[..3], c.Job, c.Doing, c.SuitH, Math.Sqrt((c.X1 - bv.X) * (c.X1 - bv.X) + (c.Y1 - bv.Y) * (c.Y1 - bv.Y))))));
            foreach (var v in s.Vehicles) if (v.Aboard != _suitSaid.Contains(v.Id)) { if (v.Aboard) _suitSaid.Add(v.Id); else _suitSaid.Remove(v.Id); Console.WriteLine(string.Format(Inv, "  DRIVE sol {0:0.00} {1:00.0}h {2} {3} {4} o2 {5:0.00}: {6} @{7:0},{8:0}", s.Sol, s.LocalHour, v.Kind, v.Aboard ? "off" : "back", v.DriverName, v.O2Kg, v.Status, v.X, v.Y)); }
            double dtH = double.IsNaN(_eAt) ? 0 : (s.Sol - _eAt) * 24.66; _eAt = s.Sol;
            foreach (var d in s.PowerDraws) { string k = s.Buildings.FirstOrDefault(b => b.Id == d.BuildingId)?.Kind + (d.Heating ? "+heat" : ""); _kwh[k] = _kwh.GetValueOrDefault(k) + d.GotW * dtH / 1000; }
            // jams: hours a finished tray stood full, and why each person is where they are when they come in early
            foreach (var b in s.Buildings) if (b.Kind != "regolith_digger" && b.Parts.Any(q => q.Held == HeldWhy.Jam)) _jamH[b.Kind] = _jamH.GetValueOrDefault(b.Kind) + dtH;
            Hands(s, dtH);
            _low = Math.Min(_low, s.BatteryFrac); _high = Math.Max(_high, s.BatteryFrac);
            foreach (var c in s.Colonists) { bool has = c.Load is { Kg: > 0 }; if (has && !_laden.Contains(c.Index)) { _loads++; _laden.Add(c.Index); } else if (!has) _laden.Remove(c.Index); }
            foreach (var b in s.Buildings) if (b.Work == null && b.Kind is "regolith_digger" or "smelter" or "workshop" or "science_lab" && !b.Parts.Any(q => q.Run > 0 && q.Out.Count + q.In.Count > 0 && q.Name is not ("Backfill" or "O2 relief valve" or "Keep-alive")))
            {
                string why = b.Parts.FirstOrDefault(q => q.Name is "Furnace" or "Drag bucket" or "Beam bench" or "Bench") is { } q2 ? q2.Held.ToString() + (q2.HeldResource is { Length: > 0 } hr ? ":" + hr : "") : "?";
                string k = b.Kind.Split('_')[^1] + "/" + why; _still[k] = _still.GetValueOrDefault(k) + dtH;
            }
            if ((int)s.Sol != _eDay)
            {
                _eDay = (int)s.Sol;
                Console.WriteLine(string.Format(Inv, "  KWH to sol {0}: {1:0} kWh: ", _eDay, _kwh.Values.Sum()) + string.Join(" ", _kwh.OrderByDescending(x => x.Value).Where(x => x.Value > 1).Select(x => x.Key + " " + x.Value.ToString("0", Inv))) + " | trips " + _trips + " | jam h: " + string.Join(" ", _jamH.Select(x => x.Key + " " + x.Value.ToString("0.0", Inv))));
                double Kg(string r) => s.Stores.Where(x => x.Resource == r).Sum(x => x.Level);
                Console.WriteLine(string.Format(Inv, "  DAY {0}: bat {1:0}-{11:0}% o2 " + Kg("o2_bottled").ToString("0", Inv) + " | steel {2:0} frames {3:0} sand {4:0} dirt {5:0} | tired {6} | trips {7} loads {8} | {9} | mood {10:0.00}", _eDay, _low * 100, Kg("steel"), Kg("beams"), Kg("iron_sand"), Kg("regolith"),
                    string.Join(" ", s.Colonists.Select(c => (c.OutsidePay * 100).ToString("0", Inv) + (c.OutsidePushed ? "!" : ""))), _trips, _loads, string.Join(" ", _still.OrderByDescending(x => x.Value).Where(x => x.Value >= 1).Select(x => x.Key + " " + x.Value.ToString("0", Inv) + "h")), s.Colonists.Average(c => c.Mood), _high * 100));
                Console.WriteLine(string.Format(Inv, "  HANDS {0}: idle {1:0.0} h (day off {4:0.0}), at work {2:0.0} h | jobs waiting, by day {3:0.0}: ", _eDay, _idleH, _workH, _waits.Values.Sum() / 12, _offH) + string.Join(" ", _waits.OrderByDescending(x => x.Value).Select(x => x.Key + " " + (x.Value / 12).ToString("0.0", Inv))));
                _idleH = _offH = _workH = 0; _waits.Clear();
                _low = 1; _high = 0; _loads = 0; _still.Clear();
                _kwh.Clear(); _jamH.Clear();
            }
        }
        if (Skel && (int)(s.Sol * 12) != _twoH)
        {
            _twoH = (int)(s.Sol * 12);
            if (s.Buildings.FirstOrDefault(b => b.Kind == "smelter" && b.Work == null) is { } sm)
                Console.WriteLine(string.Format(Inv, "  SMELT sol {0:0.00} {1:00}h bat {2:0}% steel {3:0.0} {4}", s.Sol, s.LocalHour, s.BatteryFrac * 100, s.Stores.FirstOrDefault(x => x.Resource == "steel")?.Level, sm.Parts.Count > 0 ? sm.Parts[0].Held : ""));
        }
        if (Skel && (int)(s.Sol * 2) != _half)
        {
            _half = (int)(s.Sol * 2);
            Console.WriteLine(string.Format(Inv, "  TRAYS sol {0:0.0} {1:00}h bat {2:0}% water {3:0}: ", s.Sol, s.LocalHour, s.BatteryFrac * 100, s.Stores.FirstOrDefault(x => x.Resource == "water_clean")?.Level) + string.Join("; ", s.Buildings.Where(b => b.Trays.Count > 0).Select(b => b.Kind + "[" + string.Join(" ", b.Trays.Select(t => (t.Loose ? "loose " : t.In ? ">" : "<") + t.Word + " " + t.Kg.ToString("0", Inv))) + (b.Parts.FirstOrDefault(q => q.Held is HeldWhy.Tray or HeldWhy.Jam) is { } h ? " " + h.Held : "") + "]"))
                + " | " + string.Join(" ", s.Colonists.Select(c => c.Name[..3] + ":" + c.Doing + (c.Load is { } l ? $"({l.Word} {l.Kg:0})" : "") + $" {c.OutsideH:0.0}/{c.OutsideCapH:0}h" + (c.OutsidePay > 0 ? $" pays {c.OutsidePay:0.0}" : ""))));
        }
        if (hours >= _checkAt) { _checkAt = hours + CheckEveryH; _checks.Look(s, _door.LastForecast); }
        // FOOT=1: who is out past 90 m from the main hab, on foot, at work beside their rover or in it, and at what; once per change
        if (Environment.GetEnvironmentVariable("FOOT") != null && s is var fs && fs.Buildings.FirstOrDefault(b => b.Kind.StartsWith("base_", StringComparison.Ordinal)) is { } hub)
            foreach (var c in fs.Colonists.Where(c => c.Alive))
            {
                double away = Math.Sqrt((c.X1 - hub.X) * (c.X1 - hub.X) + (c.Y1 - hub.Y) * (c.Y1 - hub.Y));
                string how = !c.Outside || away < 90 ? "" : (c.Afoot ? "BESIDE " : c.Riding ? "IN " : "FOOT ") + (c.Riding ? Deck.VehicleOf(fs, c)?.Status : c.Job + " " + c.JobFor + (c.ToSpot ? " spot" : ""));
                how = System.Text.RegularExpressions.Regex.Replace(how, @"\(.*", "");
                if (_footOf.GetValueOrDefault(c.Index, "") == how) continue;
                _footOf[c.Index] = how;
                if (how.Length > 0) Console.WriteLine(string.Format(Inv, "  FAR sol {0:0.00} {1:0.0}h {2} {3:0} m {4} {5} air {6:0.0} tired {7:0}%", fs.Sol, fs.LocalHour, c.Name.Split(' ')[0], away, how, c.Doing, c.SuitH, c.OutsidePay * 100));
            }
        if (s.Sol >= _saveAt)
        {
            _saveAt += SaveEverySols;
            if (!_host.StateBytes().AsSpan().SequenceEqual(_host.SaveAndReload().StateBytes())) { SavesOk = false; Console.WriteLine(string.Format(Inv, "FAILED: the save of sol {0:0.00} loads back different", s.Sol)); }
        }
        if (_wild != null) { if (hours >= _wildAt) { _wildAt = hours + WildEveryH; Fool(s); } }
        else if (s.Sol > OpeningSols && (int)s.Sol % LaterEvery != 0) { }
        else if (was < ThinkH && s.LocalHour >= ThinkH) { var job = _host.PrepareForecast(HorizonSols); _ahead = Task.Run(job); }
        else if ((s.Sol <= OpeningSols ? OpeningHours : LaterHours).Any(h => was < h && s.LocalHour >= h)) Advice();
    }

    /// <summary>Presses down HALE-9's list, from the top, till nothing on it can be pressed or bought.</summary>
    void Advice()
    {
        if (_ahead != null) { _door.LastForecast = _ahead.GetAwaiter().GetResult(); _ahead = null; }   // waited for: the run never depends on how fast this machine is
        _sol = _host.Snapshot().Sol;
        if (Way == "ivo")
            foreach (var (kind, sol) in IvoPace)
                if (_sol >= sol && _host.Snapshot().Buildings.Count(b => b.Kind == kind) < (kind == "battery_bank" ? 2 : 1)) Press("place:" + kind);
        if (Environment.GetEnvironmentVariable("OWNDIG") != null && _sol >= 6 && _host.Snapshot() is var own0 && own0.Buildings.All(b => b.Kind != "digger_own"))   // does the digger built here work out?
        {
            string said = own0.Tech!.Node("digger") is { Known: true } ? Press("place:digger_own") : Press("lab:node:digger");
            Console.WriteLine(string.Format(Inv, "  OWNDIG sol {0:0.00}: {1}", _sol, said.Split('\n')[0]));
        }
        if (Environment.GetEnvironmentVariable("WANTLAB") is { } want && _host.Snapshot().Tech is { } lab0)   // these jobs first, one after the other, each as soon as the lab takes it
            foreach (var j in want.Split(','))
                if ((j.StartsWith("exp:") ? lab0.Experiments.First(x => x.Id == j[4..]).Why : lab0.Node(j[5..])!.Research) == LabWhy.Ok) Console.WriteLine(string.Format(Inv, "  WANTLAB sol {0:0.00}: {1}; {2}", _sol, Press("lab:" + j).Split('\n')[0], string.Join(" / ", lab0.Luck.Select(x => x.Job + (x.Again ? " AGAIN " : " ") + x.Words))));
        if (Environment.GetEnvironmentVariable("TWODIRT") != null && _sol >= 0.5 && _sol < 3 && _host.Snapshot().Buildings.Count(b => b.Kind == "regolith_digger") < 2) Press("place:regolith_digger");   // both on dirt first: does the move to the ice work out?
        if (Way == "ivo" && _sol > 4 && _host.Snapshot() is { IceHunt: null } hs && hs.Scout?.Found.FirstOrDefault(f => f.Near && f.ByRadar) is { } ice) Press("auto:core:" + ice.Index.ToString(Inv));
        if (Way is "bad" or "worse" or "dry")   // goes round what it will not build: the next step it does like, two sites at a time
            foreach (var d in _host.Data.Steps.Steps.Where(d => d.Place != null && d.FromSol <= 0 && !Skips("place:" + d.Place)))
            {
                var now = _host.Snapshot();
                if (now.Sol < 0.5 || now.Buildings.Count(b => b.Work != null) >= 2) break;
                if (now.Buildings.Count(b => b.Kind == d.Place) < Math.Max(1, d.Count)) Press("place:" + d.Place);
            }
        var done = new Dictionary<string, int>(StringComparer.Ordinal);
        bool broke = false;
        if (Environment.GetEnvironmentVariable("WARM") != null && _host.Snapshot() is var ws && ws.Buildings.FirstOrDefault(b => b.Warm != null) is { Warm: { } wu }) Console.WriteLine(string.Format(Inv, "  WARM sol {0:0.00} step {1} share {2:0.00} check in {3:0.0} h battery {4:0.00} coldest room {5:0} C", _sol, wu.Step, wu.Share, wu.CheckInH, ws.BatteryFrac, ws.Volumes.Min(v => v.TempK) - 273.15));   // the reactor's first start
        // DARK=1: the battery every time he looks, and every building that lost its power or has it again
        if (Environment.GetEnvironmentVariable("DARK") != null && _host.Snapshot() is var ds)
        {
            _steelKg += ds.Buildings.Sum(b => b.Flows.Where(x => x.Resource == "steel" && x.PerS > 0).Sum(x => x.PerS)) * (_sol - _steelAt) * ds.SolS;
            _steelAt = _sol;
            Console.WriteLine(string.Format(Inv, "  BAT sol {0:0.00} {1:0.000} made {2:0}", _sol, ds.BatteryFrac, _steelKg));
            if (ds.Buildings.FirstOrDefault(x => x.Kind == "kilopower" && x.Dust < 0.999) is { } rx) Console.WriteLine(string.Format(Inv, "  RDUST sol {0:0.00} {1:0.000}", _sol, rx.Dust));
            foreach (var b in ds.Buildings.Where(b => b.Work == null)) if (b.NoPower ? _darkNow.Add(b.Id) : _darkNow.Remove(b.Id)) Console.WriteLine(string.Format(Inv, "  DARK sol {0:0.00} {1} {2}", _sol, b.Id, b.NoPower ? "off" : "on"));
        }
        // a result of the lab's: read, printed and cleared, as a player would
        while (_host.Snapshot() is var rs && Deck.ResultNow(rs, _host.Data, _heardOf) is { } res)
        {
            _heardOf.Add(res.Key);
            _host.Order(new HeardOrder(res.Key));
            Console.WriteLine(string.Format(Inv, "  RESULT sol {0:0.00} {1}{2} | {3} | {4} | {5} | {6} [{7}]", _sol, res.Bad ? "! " : "", res.Title, res.Found, res.Cost, res.Way, res.Verb, res.Press));
        }
        Turn();
        for (int i = 0; i < MostPresses; i++)
        {
            // its opening: right after the digger it places the first building of its way by itself, and HALE-9's list follows
            if (FirstOf is { } own && _host.Snapshot().Buildings is var stand && stand.Any(b => b.Kind == "regolith_digger") && stand.All(b => b.Kind != own) && done.TryAdd("own", 1))
                Console.WriteLine(string.Format(Inv, "  bot sol {0:0.00}: its own first: {1}", _sol, Press("place:" + own).Split('\n')[0]));
            var row = Deck.Flat(_door.Rows()).FirstOrDefault(n => n.Press is { } p && !p.StartsWith("push:", StringComparison.Ordinal) && done.GetValueOrDefault(p) < (p.StartsWith("place:", StringComparison.Ordinal) ? MostOfOne : 1) && !Skips(p) && !(n.Title.StartsWith("Goal: beams", StringComparison.Ordinal) && p != "place:regolith_panel")  && p != "tab:power" && !(broke && p.StartsWith("depot:", StringComparison.Ordinal)));
            if (row?.Press is not { } press) return;
            done[press] = done.GetValueOrDefault(press) + 1;
            var before = _host.Snapshot();
            string said = Press(press == "hands:" ? (Way is "bad" or "worse" or "ivo" ? "hands:" : Deck.HandsOffer(before, _host.Data).Choices.Select(x => x.Press).FirstOrDefault(x => !x.StartsWith("hands:brush", StringComparison.Ordinal)) ?? "hands:") : press == "hands:storm" ? StormPick(before) : press == "robots:" && Deck.RobotOffer(before, _host.Data) is { Choices: { Count: > 0 } who } ? who[0].Press : press);
            if (press.StartsWith("place:", StringComparison.Ordinal) && _host.Snapshot().Buildings.Count <= before.Buildings.Count) done[press] = MostOfOne;
            if (press.StartsWith("depot:", StringComparison.Ordinal) && _host.Snapshot().Earth?.MsHeld >= before.Earth?.MsHeld) broke = true;   // too dear: it saves up for it and buys nothing below it
            Console.WriteLine(string.Format(Inv, "  bot sol {0:0.00}: {1} -> {2}: {3}", before.Sol, row.Title, row.Verb, said.Split('\n')[0]));
        }
    }

    static readonly bool _noBrush = Environment.GetEnvironmentVariable("NOBRUSH") != null;   // NOBRUSH=1: a player who never sends anybody to the reactor

    /// <summary>--power MODE[@SOL]: the power switch, turned once a storm is warned or on that sol; --lift KIND[@SOL]: that building one priority up, the same.</summary>
    void Turn()
    {
        var s = _host.Snapshot();
        bool Due(string word, out string what)
        {
            what = word.Split('@')[0];
            return what.Length > 0 && (word.Contains('@', StringComparison.Ordinal) ? s.Sol >= double.Parse(word.Split('@')[1], Inv) : s.Storms.Any(x => x.Phase != StormPhase.Clearing && s.Sol >= x.StartSol - 0.5));
        }
        if (Due(PowerMode, out var mode)) { Console.WriteLine(string.Format(Inv, "  bot sol {0:0.00}: the power switch to {1}", s.Sol, mode)); _host.Order(new PowerModeOrder(mode)); PowerMode = ""; }
        if (Due(LiftKind, out var kind) && s.Buildings.FirstOrDefault(b => b.Kind == kind && b.Work == null) is { } up) { Console.WriteLine(string.Format(Inv, "  bot sol {0:0.00}: {1} one priority up", s.Sol, up.Id)); _host.Order(new BumpOrder(up.Id, -1)); LiftKind = ""; }
    }

    /// <summary>What it takes of the ways to get ready for the storm: people first and Ivo's way pile up dirt while there is some, the others take a battery first.</summary>
    string StormPick(ColonySnapshot s)
    {
        var can = Deck.StormReadyOffer(s, null, _host.Data).Choices.Select(x => x.Press).Where(x => !x.EndsWith("regolith_panel", StringComparison.Ordinal) && !Skips(x[6..])).ToList();
        string first = Way is "people" or "ivo" ? "hands:fit:" : "hands:place:";
        return can.FirstOrDefault(x => x.StartsWith(first, StringComparison.Ordinal)) ?? can.FirstOrDefault() ?? "hands:storm";
    }

    string Press(string press)
    {
        Presses++;
        string said = _door.Press(_host.Snapshot(), press);
        if (said == Door.NoKey) _seen["A KEY THAT DOES NOTHING"] = (_seen.GetValueOrDefault("A KEY THAT DOES NOTHING").Times + 1, $"[{press}]");
        return said;
    }

    // ---- wild
    readonly Queue<(double AtH, string Id)> _off = new();
    static readonly string[] Plain = { "up", "down", "first", "switch", "stop", "rest", "survey", "keepsurvey" };

    T Any<T>(IReadOnlyList<T> of) => of[_wild!.Next(of.Count)];

    void Fool(ColonySnapshot s)
    {
        string cmd = _wild!.Next(10) switch
        {
            < 4 => AnyKey(s),
            < 7 => string.Format(Inv, "place {0}{1}", Any(_door.Kinds().ToList()), _wild.Next(3) == 0 ? "" : string.Format(Inv, " {0} {1} {2}", _wild.Next(-60, 61), _wild.Next(-60, 61), 90 * _wild.Next(4))),
            7 => $"send {_wild.Next(s.Colonists.Count)} {(_wild.Next(4) == 0 ? $"{_wild.Next(-150, 151)} {_wild.Next(-150, 151)}" : Any(s.Buildings).Id)}",
            8 => "press " + (Any(s.Buildings) is { Work: { Down: false } } site ? "cancel:" + site.Id : "switch:" + Off(s, Any(s.Buildings).Id)),
            _ => _wild.Next(5) > 0 ? "clear 1" : $"press {(_wild.Next(2) == 0 ? "strip" : "keep")}:{Any(s.Buildings).Id}",
        };
        Do(cmd);
        // what it switched off comes back on after a while, or nobody lives long enough to break anything else
        while (_off.Count > 0 && _off.Peek().AtH <= s.Sol * 24 && _off.Dequeue() is var (_, id)) if (_host.Snapshot().Buildings.Any(b => b.Id == id && b.Off)) Do("press switch:" + id);
    }

    string Off(ColonySnapshot s, string id) { _off.Enqueue((s.Sol * 24 + BackOnH, id)); return id; }

    /// <summary>Opens a card or a tab and gives back one of the keys written on it.</summary>
    string AnyKey(ColonySnapshot s)
    {
        string page = _wild!.Next(8) switch
        {
            < 3 => "card " + Any(s.Buildings).Id,
            3 => $"card crew:{_wild.Next(s.Colonists.Count)}",
            4 => s.Vehicles.Count > 0 ? "card veh:" + Any(s.Vehicles).Id : "look",
            5 => "tab " + Any(new[] { "earth", "power", "workers", "jobs", "goals", "colony" }),
            6 => "tech",
            _ => "look",
        };
        var keys = Regex.Matches(Do(page), @"\[([a-z]+(?::[^\]\s]*)?)\](?!""[^""]*""(?: LIT)? greyed out)").Select(m => m.Groups[1].Value).Where(k => k.Contains(':') || Plain.Contains(k)).ToList();
        return keys.Count > 0 ? "press " + Any(keys) : "look";
    }

    string Do(string cmd)
    {
        _last.Enqueue(cmd); if (_last.Count > 6) _last.Dequeue();
        if (cmd.StartsWith("press", StringComparison.Ordinal)) Presses++;
        string said = _door.Do(cmd);
        if (said == Door.NoKey) _seen["A KEY THAT DOES NOTHING"] = (_seen.GetValueOrDefault("A KEY THAT DOES NOTHING").Times + 1, $"[{cmd}]");
        return said;
    }

    /// <summary>What was pressed last, for a crash report.</summary>
    public string Last => _wild != null ? "last presses: " + string.Join(" | ", _last) : "";

    public void Total()
    {
        Console.WriteLine($"quick bot: {Presses} presses; what no player should see, by kind (counted, fails nothing):");
        foreach (var (kind, (times, first)) in _seen) Console.WriteLine($"  {times,4} x {kind}   first: {(first.Length > 260 ? first[..260] + "..." : first)}");
        if (_seen.Count == 0) Console.WriteLine("  nothing");
    }
}

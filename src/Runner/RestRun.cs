using System.Globalization;
using MarsColony.Host;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.Runner;

/// <summary>SKELETON: what days outside do to people, measured. "--rest-run save FILE..." six mornings of a save; "--rest-run hold HOURS PEOPLE SOLS": that many are sent out till they
/// have had their hours, every day.</summary>
static class RestRun
{
    public static void Run(string data, string[] args)
    {
        if (args[0] == "moments")   // FILE DIR: plays on from a save, or a new game, and saves the first time somebody lies down by day, and the first time a suit is on a bench
        {
            var h = args[1] == "new" ? ColonyHost.Load(data, Path.Combine(data, "scenarios", "start_4crew.json")) : ColonyHost.LoadSave(data, args[1]);
            bool lay = false, bench = false, fill = false; double till = h.TimeS + 8 * h.SolS;
            if (args[1] == "new") { }
            while (h.TimeS < till && !(lay && bench && fill))
            {
                h.Step(1); var s = h.Snapshot();
                void Keep(ref bool had, string name, bool now) { if (had || !now) return; had = true; h.Step(3); h.Save(Path.Combine(args[2], name + ".mcsave")); Console.WriteLine($"{name}: sol {s.Sol:0.00} {s.LocalHour:0.0}h " + string.Join(" ", s.Colonists.Select(c => $"{c.Name[..4]} {c.Rested * 100:0}% {c.Doing}/{c.AtBench}"))); }
                Keep(ref lay, "lies", s.LocalHour is > 8 and < 20 && s.Colonists.Any(c => c.Doing == CrewDoing.Resting && c.AtBench == 0));
                Keep(ref bench, "bench", s.LocalHour is > 7 and < 21 && s.Colonists.Any(c => c.Doing == CrewDoing.Resting && c.AtBench == 1));
                Keep(ref fill, "fill", s.Buildings.Any(b => b.Kind == "crew_quarters" && b.Work == null && b.ShutDown));
            }
            return;
        }
        if (args[0] == "hands")   // FILE DIR: saves the first time a cart is loaded, a cart is emptied, a crate is picked up and one is put down, each two minutes into it
        {
            var h = args[1] == "new" ? ColonyHost.Load(data, Path.Combine(data, "scenarios", "start_4crew.json")) : ColonyHost.LoadSave(data, args[1]); var had = new HashSet<string>(); double till = h.TimeS + 6 * h.SolS;
            while (h.TimeS < till && had.Count < 4)
            {
                h.Step(1); var s = h.Snapshot();
                foreach (var c in s.Colonists)
                    if (c.Hands != 0 && c.Outside && s.LocalHour is > 8 and < 17 && had.Add((c.Load != null ? "cart" : "crate") + c.Hands))
                    { h.Step(1); h.Save(Path.Combine(args[2], had.Last() + ".mcsave")); Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0}: sol {1:0.00} {2:0.0}h {3} at {4} {5:0},{6:0}: {7}", had.Last(), s.Sol, s.LocalHour, c.Name, c.AtId, c.X1, c.Y1, c.Doing)); break; }
            }
            return;
        }
        if (args[0] == "wings")   // FILE SOLS [save DIR]: the radiator wings: the first morning they can be paid they are ordered; what the reactor and the battery do till it is back at full power
        {
            var h = ColonyHost.LoadSave(data, args[1]); var gd = MarsColony.Data.Loader.Load(data); var u = gd.Upgrades["reactor_wings"]; double till = h.TimeS + double.Parse(args[2], CultureInfo.InvariantCulture) * h.SolS; bool asked = false; int hour = -1; double begun = double.NaN; bool kept = false;
            foreach (var both in new[] { new[] { u }, new[] { u, gd.Upgrades["reactor_watch"] }, new[] { gd.Upgrades["reactor_watch"] } })
            { var d = MarsColony.Data.Upgrading.Apply(gd.Buildings["kilopower"], both); var gen = d.Parts.First(p => p.Num.ContainsKey("rated_kw")); Console.WriteLine($"{string.Join(" + ", both.Select(x => x.Label))}: rated {gen.Num["rated_kw"]:0.00} kW, radiator {d.Parts.First(p => p.Num.ContainsKey("radiator_m2")).Num["radiator_m2"]:0.0} m2"); }
            while (h.TimeS < till)
            {
                h.Step(1); var s = h.Snapshot(); var r = s.Buildings.First(b => b.Kind == "kilopower"); double Has(string x) => s.Stores.Where(y => y.Resource == x).Sum(y => y.Level);
                if (!asked && s.LocalHour is > 7 and < 11 && MarsColony.Advice.Deck.UpgradeRows(s, gd, r).First(x => x.Def == u) is { No: null } row && u.Cost.Local.All(l => Has(l.Key) >= l.Value))
                {
                    asked = true; Console.WriteLine($"sol {s.Sol:0.00} {s.LocalHour:0.0}h ordered. gives {string.Join("; ", row.Gives)} | costs {string.Join("; ", row.Costs)} | takes {row.Takes}");
                    if (args.Length > 3) h.Save(Path.Combine(args[3], "wings0.mcsave"));
                    h.Order(new FitOrder(r.Id, u.Id, true)); h.ApplyOrders(); hour = -1;
                }
                if (asked && double.IsNaN(begun) && r.RampLeftH > 1) { begun = h.TimeS; Console.WriteLine($"  sol {s.Sol:0.00} {s.LocalHour:0.0}h the reactor goes cold"); }
                if (args.Length > 3 && !kept && !double.IsNaN(begun) && h.TimeS > begun + 5400) { kept = true; h.Save(Path.Combine(args[3], "wings1.mcsave")); }
                if ((int)s.LocalHour == hour) continue; hour = (int)s.LocalHour;
                if (!asked && hour != 8) continue;
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "  sol {0:0.00} {1:00}h reactor {2:0.0} kW, up in {3:0.0} h, battery {4:0}% of {5:0} kWh, steel {6:0} beams {7:0}, fitted {8}, site {9:0}%, alive {10}", s.Sol, s.LocalHour, r.Radiator!.ShedW / 3330, r.RampLeftH, s.BatteryFrac * 100, s.BatteryCapacityJ / 3.6e6, Has("steel"), Has("beams"),
                    r.Fits.Contains(u.Id), (s.Buildings.FirstOrDefault(b => b.Work != null && b.Kind == u.JobKind("kilopower"))?.Work!.Done ?? 0) * 100, s.Colonists.Count(c => c.Alive)));
                if (r.Fits.Contains(u.Id) && r.RampLeftH <= 0.05) { if (args.Length > 3) h.Save(Path.Combine(args[3], "wings2.mcsave")); return; }
            }
            return;
        }
        if (args[0] == "souls")   // SCENARIO: what the crew tab's list and the one face cost, in ms
        {
            var h = ColonyHost.Load(data, args[1]); h.Step(60); var s = h.Snapshot(); var at = new MarsColony.Advice.TroubleLines(0.9, 0.5, 0.5, 0.25, 0.4); int hit = 0; var gd = MarsColony.Data.Loader.Load(data);
            for (int k = 0; k < 200; k++) hit += MarsColony.Advice.Deck.WorstOff(MarsColony.Advice.Deck.Souls(s, gd, at)) is null ? 0 : 1;
            var w = System.Diagnostics.Stopwatch.StartNew(); for (int k = 0; k < 500; k++) hit += MarsColony.Advice.Deck.WorstOff(MarsColony.Advice.Deck.Souls(s, gd, at)) is null ? 0 : 1;
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0} people: {1:0.000} ms a look ({2})", s.Colonists.Count, w.Elapsed.TotalMilliseconds / 500, hit)); return;
        }
        if (args[0] == "heat")   // FILE SOLS [MODE]: what warming the rooms takes out of the battery: electric heat by night and in all, the battery's lowest, steel made, the bands left without power, the coldest room; played on by itself, MODE where the power switch stands
        {
            var h = ColonyHost.LoadSave(data, args[1]); double till = h.TimeS + double.Parse(args[2], CultureInfo.InvariantCulture) * h.SolS, night = 0, all = 0, pipe = 0, low = 1, steel = 0, cold = 999, lowStorm = 1, stormNight = 0; int day = (int)(h.TimeS / h.SolS);
            if (args.Length > 3) { h.Order(new PowerModeOrder(args[3])); h.ApplyOrders(); }
            var gone = new Dictionary<string, double>(); double kwh = h.TickS / 3.6e6, hr = h.TickS / 3600;
            while (h.TimeS < till)
            {
                h.Step(1); var s = h.Snapshot(); bool storm = s.Storms.Any(x => x.Phase is StormPhase.Rising or StormPhase.Peak or StormPhase.Clearing); double w = s.Volumes.Sum(v => v.HeaterLsW + v.HeaterComfortW); pipe += s.Volumes.Sum(v => v.PipeW) * kwh;
                all += w * kwh; if (s.SunElevationDeg <= 0) { night += w * kwh; if (storm) stormNight += w * kwh; }
                low = Math.Min(low, s.BatteryFrac); if (storm) lowStorm = Math.Min(lowStorm, s.BatteryFrac); steel += s.Buildings.Sum(b => b.Flows.Where(f => f.Resource == "steel" && f.PerS > 0).Sum(f => f.PerS)) * h.TickS;
                cold = Math.Min(cold, s.Volumes.Where(v => v.CrewHome).Select(v => v.TempK).DefaultIfEmpty(999).Min());
                foreach (var b in s.PowerCutSince.Keys) gone[b] = gone.GetValueOrDefault(b) + hr;
                if ((int)(h.TimeS / h.SolS) == day) continue; day++;
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "  sol {0}: electric heat {1:0.0} kWh by night, {2:0.0} in all{3}; battery lowest {4:0}% of {5:0} kWh; steel {6:0.0} kg; coldest home {7:0.0} C; no power for {8}; rooms {9}; alive {10}{11}", day - 1, night, all, pipe > 0 ? $", reactor heat {pipe:0} kWh" : "", low * 100, s.BatteryCapacityJ / 3.6e6, steel, cold - 273.15, string.Join(" ", gone.Select(g => $"{g.Key} {g.Value:0.0}h")), s.Volumes.Count, s.Colonists.Count(c => c.Alive), storm ? "  STORM" : ""));
                night = all = steel = pipe = 0; low = 1; cold = 999; gone.Clear();
            }
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "storm: battery lowest {0:0}%, electric heat in its nights {1:0.0} kWh", lowStorm * 100, stormNight)); var end = h.Snapshot(); foreach (var b in end.Buildings.Where(b => b.Kind is "smelter" or "regolith_digger")) Console.WriteLine("at the end: " + MarsColony.Advice.Why.Line(b, end.Cuts.Where(c => c.BuildingId == b.Id).ToList())); return;
        }
        if (args[0] == "lift")   // FILE KIND: one priority up, and minute by minute when it counts as having power and when somebody is called to it
        {
            var h = ColonyHost.LoadSave(data, args[1]); var id = h.Snapshot().Buildings.First(b => b.Kind == args[2]).Id; h.Order(new BumpOrder(id, -1)); h.ApplyOrders(); string lastOf = "";
            for (int k = 0; k < 120; k++)
            {
                var s = h.Snapshot(); var b = s.Buildings.First(x => x.Id == id); string now = string.Format(CultureInfo.InvariantCulture, "no power {0}, battery {1:0}%, {2}", b.NoPower, s.BatteryFrac * 100, MarsColony.Advice.Deck.Building(s, b, h.Data).Why);
                if (now != lastOf) Console.WriteLine($"  +{k} ticks: {now}"); lastOf = now; h.Step(1);
            }
            return;
        }
        if (args[0] == "modes")   // FILE SOLS [OFF@H]: the same colony through the storm in each place of the power switch, and on Auto and Push with the workshop one priority up; nobody presses anything else. OFF@H: the reactor breaks off H hours in
        {
            foreach (string way in args.Length > 3 ? new[] { "saving", "auto", "push" } : new[] { "saving", "auto", "push", "auto+workshop", "saving+workshop", "push+workshop" })
            {
                var h = ColonyHost.LoadSave(data, args[1]); h.Order(new PowerModeOrder(way.Split('+')[0]));
                if (way.Contains('+') && h.Snapshot().Buildings.FirstOrDefault(b => b.Kind == way.Split('+')[1]) is { } up) h.Order(new BumpOrder(up.Id, -1));
                h.ApplyOrders(); Console.WriteLine($"== {way}"); var look = new StormCheck(); var told = new HashSet<string>(StringComparer.Ordinal); double till = h.TimeS + double.Parse(args[2], CultureInfo.InvariantCulture) * h.SolS, off = args.Length > 3 ? h.TimeS + double.Parse(args[3], CultureInfo.InvariantCulture) * 3600 : double.PositiveInfinity, off0 = off;
                if (h.Snapshot().Buildings.FirstOrDefault(b => b.Kind == "workshop") is { } w) Console.WriteLine("  its card: " + string.Join(" | ", MarsColony.Advice.Deck.Building(h.Snapshot(), w, h.Data).Columns.SelectMany(c => c.Rows).Where(r => r.Left == "Battery floor").Select(r => r.Right + ": " + r.Tip)));
                while (h.TimeS < till)
                {
                    for (double to = h.TimeS + 3600; h.TimeS < to;) h.Step(1);
                    if (h.TimeS >= off) { off = double.PositiveInfinity; h.Order(new SwitchOrder(h.Snapshot().Buildings.First(b => b.Kind == "kilopower").Id, false)); h.ApplyOrders(); }
                    look.Sample(h.Snapshot(), h.TimeS >= till);
                    if (args.Length <= 3) continue;
                    // what he says, hour by hour, and what the loss of the reactor comes to: hours after it
                    var now = h.Snapshot(); var hale = MarsColony.Advice.Deck.Speak(now, h.Forecast(5), h.Data, everyGoal: true); double since = (h.TimeS - off0) / 3600;
                    void Once(string what, bool on) { if (on && told.Add(what)) Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "  {0:+0;-0} h: {1}; battery {2:0}%, alive {3}", since, what, now.BatteryFrac * 100, now.Colonists.Count(q => q.Alive))); }
                    foreach (var row in hale.Needs.Where(x => x.Tone >= MarsColony.Advice.Tone.Warning)) Once($"HALE-9 [{row.Tone}] {System.Text.RegularExpressions.Regex.Replace(row.Title, "[0-9]+", "N")}", true);
                    Once("life support is cut", now.Cuts.Any(q => q.Band == now.Bands[0] && q.Resource == "power")); Once("somebody is cold (warmth under half)", now.Colonists.Any(q => q.Alive && q.Warm < 0.5)); Once("the first death", now.Crew.Dead > 0);
                }
            }
            return;
        }
        if (args[0] == "cold")   // FILE MODE [DIR]: the reactor switched off at 22:00 of the storm's second night, and left off: the heaters, the battery, the coldest room with people in it, and what HALE-9 says
        {
            var h = ColonyHost.LoadSave(data, args[1]); h.Order(new PowerModeOrder(args[2])); h.ApplyOrders(); var s = h.Snapshot(); int dark = 0; bool was = false;
            while (true) { h.Step(1); s = h.Snapshot(); bool now = s.LocalHour >= 22 && s.Storms.Any(x => x.Phase is StormPhase.Rising or StormPhase.Peak); if (now && !was && ++dark == 2) break; was = now; }
            if (args.Length > 3) h.Save(Path.Combine(args[3], "night.mcsave"));
            string id = s.Buildings.First(b => b.Kind == "kilopower").Id; h.Order(new SwitchOrder(id, false)); h.ApplyOrders(); double t0 = h.TimeS; bool kept = false;
            foreach (double at in new[] { 0.1, 1, 3, 6, 9, 12, 18, 24, 36, 48, 72 })
            {
                while (h.TimeS < t0 + at * 3600) h.Step(1);
                if (!kept && at >= 1 && args.Length > 3) { kept = true; h.Save(Path.Combine(args[3], "cold.mcsave")); }
                s = h.Snapshot(); var f = h.Forecast(3); var v = MarsColony.Advice.Deck.Speak(s, f, h.Data, everyGoal: true);
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "  +{0:0.0} h: heaters {1:0.0} kW, pipe {2:0.0}; battery {3:0}%; coldest home {4:0.0} C, warmth {5:0.00}; alive {6}; cold harm {7}; deaths ahead {8}\n      HALE-9: [{9}] {10}", at, s.Volumes.Sum(x => x.HeaterLsW + x.HeaterComfortW) / 1000, s.Volumes.Sum(x => x.PipeW) / 1000, s.BatteryFrac * 100,
                    s.Volumes.Where(x => x.CrewHome).Min(x => x.TempK) - 273.15, s.Colonists.Where(c => c.Alive).Select(c => c.Warm).DefaultIfEmpty(0).Min(), s.Colonists.Count(c => c.Alive), f.TempSols is { } ts ? $"in {ts * 24.66:0} h" : "none", f.DeathsAhead, v.Card.Tone, MarsColony.Advice.Deck.CardLine(v.Card)));
                foreach (var x in v.Needs.SelectMany(y => y.Under.Append(y)).Where(y => y.Key == "pipe" || y.Title.Contains("old"))) Console.WriteLine($"      - [{x.Tone}] {x.Title} | {x.Detail}");
            }
            return;
        }
        if (args[0] == "ice")   // FILE SOLS: who brings the ice, and what is left of the water
        {
            var h = ColonyHost.LoadSave(data, args[1]); double till = h.TimeS + double.Parse(args[2], CultureInfo.InvariantCulture) * h.SolS; var was = new Dictionary<string, string>(); int day = -1;
            while (h.TimeS < till)
            {
                h.Step(5); var s = h.Snapshot();
                void Say(string who, string now) { if (was.GetValueOrDefault(who) == now) return; was[who] = now; if (now.Length > 0) Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "  sol {0:0.00} {1:00.0}h {2}: {3}", s.Sol, s.LocalHour, who, now)); }
                foreach (var c in s.Colonists) if (c.Load is { } l) Say(c.Name, l.Word == "ice" || l.OnFoot > 0 ? $"{MarsColony.Advice.Deck.LoadWords(s, c)}" : ""); else was.Remove(c.Name);
                foreach (var v in s.Vehicles) if (v.CargoCapKg > 0) Say(v.Name, v.Trip == VehicleTrip.Haul ? v.Status : v.Waits ?? "");
                if ((int)s.Sol == day) continue; day = (int)s.Sol;
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "sol {0:0.0}: clean water {1:0} kg, ice {2}, alive {3}", s.Sol, s.Stores.Where(x => x.Resource == "water_clean").Sum(x => x.Level), string.Join(" ", s.Buildings.SelectMany(b => b.Trays.Where(t => t.Word == "ice").Select(t => $"{b.Kind} {t.Kg:0}"))), s.Colonists.Count(c => c.Alive)));
            }
            return;
        }
        if (args[0] == "save")
        {
            foreach (var f in args[1..])
            {
                var h = ColonyHost.LoadSave(data, f); var s = h.Snapshot();
                Console.WriteLine($"{Path.GetFileName(f)}: sol {s.Sol:0.00} {s.LocalHour:0.0}h " + string.Join(" ", s.Colonists.Select(c => $"{c.Name[..4]} {c.Rested * 100:0}%")));
                for (int d = 0; d < 6; d++) { do { h.Step(10); s = h.Snapshot(); } while (!(s.LocalHour >= 6.5 && s.LocalHour < 6.9)); Console.WriteLine($"  sol {s.Sol:0.0}: " + string.Join(" ", s.Colonists.Select(c => $"{c.Rested * 100:0}% (out {c.OutsideH:0.0})")) + $" alive {s.Crew.Alive}"); h.Step((int)(3600 / h.TickS)); }
            }
            return;
        }
        // hold H [n]: n people are sent out till they have had H hours of it, each day; the rest live as they like
        double H = double.Parse(args[1]); int n = int.Parse(args[2]);
        var host = ColonyHost.Load(data, Path.Combine(data, "scenarios", "start_4crew.json")); string said = "";
        double[] last = new double[4]; double pm = -1; var top = new double[4];
        while (host.TimeS / host.SolS < double.Parse(args[3]))
        {
            var s = host.Snapshot(); double hr = s.LocalHour;
            for (int i = 0; i < 4; i++) top[i] = Math.Max(top[i], s.Colonists[i].OutsideH);
            if (hr >= 6.5 && pm < 6.5) { Console.WriteLine($"sol {s.Sol:0.0} 06:30 rest " + string.Join(" ", s.Colonists.Select(c => c.Alive ? $"{c.Rested * 100:0}%" : "dead")) + "  yesterday out " + string.Join(" ", top.Select(x => $"{x:0.0}")) + $" mood {s.Colonists[0].Mood:0.00}, works at {s.Colonists[0].WorkSpeed * 100:0}%"); Array.Clear(top); }
            pm = hr;
            for (int i = 0; i < n; i++)
            {
                var c = s.Colonists[i]; if (!c.Alive) continue;
                if (hr is > 6.4 and < 21.5) { if (c.OutsideH < H && !c.HasOrder && !c.ByYou && !c.Outside && !c.SuitLow) host.Order(new GoOrder(i, -30 - 3 * i, -20)); else if (c.OutsideH >= H && c.Outside && !(c.ByYou && c.Job == CrewJob.Rest)) host.Order(new RestOrder(i)); else if (c.OutsideH < H && c.Outside && !c.ByYou && !c.HasOrder && !c.SuitLow) host.Order(new GoOrder(i, -30 - 3 * i, -20)); }
                else if (hr >= 21.5 && c.Outside && !(c.ByYou && c.Job == CrewJob.Rest)) host.Order(new RestOrder(i));
            }
            foreach (var l in s.Log.Where(l => l.Kind is LogKind.Collapsed or LogKind.Death)) { string k = $"sol {l.Sol:0.00} {l.Kind} {l.What} {l.N}"; if (!said.Contains(k)) { said += k; Console.WriteLine("   " + k); } }
            host.ApplyOrders(); host.Step((int)Math.Max(1, 600 / host.TickS));
        }
    }
}

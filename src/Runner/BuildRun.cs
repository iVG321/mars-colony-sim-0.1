using System.Globalization;
using MarsColony.Advice;
using MarsColony.Host;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.Runner;

/// <summary>
/// --build-run: the sites placed with --place, tick by tick. Reports when each one stands (sol and hours after placing), every wait at a
/// material's source with empty hands (the pad queue), and how well each plant's seat was kept filled by day once it stood. It reads
/// only the snapshot, so the same file runs on any branch for a before/after.
/// </summary>
static class BuildRun
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static int Run(string dataDir, string scenario, double sols, List<Order> places)
    {
        var h = ColonyHost.Load(dataDir, scenario);
        foreach (var o in places)
        {
            var p = (PlaceOrder)o;
            // a docking kind (the workshop) snaps to a port near the spot given, as the ghost does
            if (ColonyHost.SnapToDock(h.Data, h.Snapshot(), p.Kind, p.X, p.Y, p.Rot, 6.0) is { } at) p = p with { X = at.X, Y = at.Y };
            var c = h.CheckPlace(p.Kind, p.X, p.Y, p.Rot);
            Console.WriteLine($"  place {p.Kind} at {p.X:0.#},{p.Y:0.#}: {(c.Ok ? "ok" : Why.Placement(c, h.Data))}");
            h.Order(p);
            h.Step(); // one at a time: each placement sees the ones before
        }
        var s0 = h.Snapshot();
        var placedAt = s0.TimeS;
        // standing orders as a player would leave them: nothing else; the crew pick the work
        var sites = s0.Buildings.Where(b => b.Work != null).Select(b => (b.Id, b.Name)).ToList();
        Console.WriteLine($"build run: {sites.Count} sites placed at sol {s0.Sol:0.00} {s0.LocalHour:00.0}h, {sols} sols");
        var standing = new Dictionary<string, double>(StringComparer.Ordinal);
        var waitFrom = new double[s0.Colonists.Count];
        var waits = new List<double>();
        var standFrom = new Dictionary<int, double>(); var standKg = new Dictionary<int, double>(); var stands = new List<string>(); var padFrom = new Dictionary<int, double>(); var padWhat = new Dictionary<int, string>(); var padLines = new List<string>(); var standAt = new Dictionary<string, (int N, double S, double Max)>();
        var seatTicks = new Dictionary<string, (double Filled, double Seats, double Ran, int Ticks)>(StringComparer.Ordinal);
        long total = (long)Math.Ceiling(sols * h.SolS / h.TickS);
        for (long t = 0; t < total; t++)
        {
            h.Step();
            var s = h.Snapshot();
            foreach (var (id, name) in sites)
            {
                if (standing.ContainsKey(id)) continue;
                var b = s.Buildings.FirstOrDefault(x => x.Id == id);
                if (b != null && b.Work == null) standing[id] = s.TimeS;
            }
            // a wait at a source: hauling, empty hands, standing (not on a leg)
            if (waitFrom.Length < s.Colonists.Count) Array.Resize(ref waitFrom, s.Colonists.Count);
            for (int i = 0; i < s.Colonists.Count; i++)
            {
                var c = s.Colonists[i];
                bool waiting = c.Alive && c.Doing == CrewDoing.Hauling && c.CarryKg <= 0 && s.TimeS >= c.T1;
                if (waiting && waitFrom[i] <= 0) waitFrom[i] = s.TimeS;
                else if (!waiting && waitFrom[i] > 0) { waits.Add(s.TimeS - waitFrom[i]); waitFrom[i] = 0; }
                // any stand while hauling (hands full or not), longer than 15 min: where, and with what
                bool still = c.Alive && c.Doing == CrewDoing.Hauling && s.TimeS >= c.T1;
                if (still && standFrom.GetValueOrDefault(i) <= 0) standFrom[i] = s.TimeS;
                else if (!still && standFrom.GetValueOrDefault(i) > 0)
                {
                    double d = s.TimeS - standFrom[i];
                    var key = (c.AtId ?? "outside") + (standKg.GetValueOrDefault(i) > 0 ? " with a load" : " empty-handed");
                    var a = standAt.GetValueOrDefault(key); standAt[key] = (a.N + 1, a.S + d, Math.Max(a.Max, d));
                    if (d > 30 * 60 && stands.Count < 12) stands.Add(string.Format(Inv, "    {0} stood {1:0} min at {2} ({3:0} kg in hand) from {4:00.0}h", c.Name, d / 60, c.AtId, standKg.GetValueOrDefault(i), (standFrom[i] / h.SolS % 1) * 24 + 8));
                    standFrom[i] = 0;
                }
                if (still) standKg[i] = c.CarryKg;
            }
            // any stand at the pad, whatever they are doing (what the player sees there)
            for (int i = 0; i < s.Colonists.Count; i++)
            {
                var c = s.Colonists[i];
                bool atPad = c.Alive && s.TimeS >= c.T1 && c.AtId != null && c.AtId.Contains("pad", StringComparison.Ordinal);
                if (atPad && padFrom.GetValueOrDefault(i) <= 0) { padFrom[i] = s.TimeS; padWhat[i] = $"{c.Doing} {c.CarryKg:0} kg"; }
                else if (!atPad && padFrom.GetValueOrDefault(i) > 0)
                {
                    double d = s.TimeS - padFrom[i];
                    if (d > 20 * 60 && padLines.Count < 15) padLines.Add(string.Format(Inv, "    at the pad {0:0} min from {1:0.00} sol: {2} -> left as {3} {4:0} kg", d / 60, padFrom[i] / h.SolS, padWhat[i], c.Doing, c.CarryKg));
                    padFrom[i] = 0;
                }
            }
            bool day = s.LocalHour >= 7 && s.LocalHour < 21;
            foreach (var b in s.Buildings)
            {
                if (b.OperateSeats <= 0 || b.Work != null || !day) continue;
                var v = seatTicks.GetValueOrDefault(b.Id);
                double run = b.Parts.Where(p => p.Operated).Select(p => p.Run).DefaultIfEmpty(b.Care?.Run ?? 0).Max();
                seatTicks[b.Id] = (v.Filled + b.Operating, v.Seats + b.OperateSeats, v.Ran + run, v.Ticks + 1);
            }
        }
        foreach (var (id, name) in sites)
            Console.WriteLine(standing.TryGetValue(id, out var at)
                ? string.Format(Inv, "  {0,-22} stands sol {1:0.00} ({2:0.0} h after placing)", name, at / h.SolS, (at - placedAt) / 3600)
                : string.Format(Inv, "  {0,-22} not standing after {1} sols", name, sols));
        waits.Sort();
        if (waits.Count > 0)
            Console.WriteLine(string.Format(Inv, "  waits at a source with empty hands: {0}, median {1:0} min, p90 {2:0} min, max {3:0} min, total {4:0.0} crew-h",
                waits.Count, waits[waits.Count / 2] / 60, waits[(int)(waits.Count * 0.9)] / 60, waits[^1] / 60, waits.Sum() / 3600));
        foreach (var kv in standAt.OrderByDescending(k => k.Value.S))
            Console.WriteLine(string.Format(Inv, "  hauler stands at {0}: {1}, mean {2:0} min, max {3:0} min", kv.Key, kv.Value.N, kv.Value.S / kv.Value.N / 60, kv.Value.Max / 60));
        foreach (var line in stands) Console.WriteLine(line);
        foreach (var line in padLines) Console.WriteLine(line);
        foreach (var kv in seatTicks.OrderBy(k => k.Key, StringComparer.Ordinal))
            Console.WriteLine(string.Format(Inv, "  {0,-22} seat filled {1:0}% of daytime (07-21h), ran {2:0}% of rated", kv.Key, kv.Value.Filled / Math.Max(1, kv.Value.Seats) * 100, kv.Value.Ran / Math.Max(1, kv.Value.Ticks) * 100));
        var end = h.Snapshot();
        Console.WriteLine($"  crew {end.Crew.Alive}/{end.Crew.Alive + end.Crew.Dead} alive");
        return 0;
    }
}

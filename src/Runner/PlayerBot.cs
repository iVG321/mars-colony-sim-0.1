using MarsColony.Data;
using MarsColony.Host;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.Runner;

/// <summary>The two who press HALE-9's buttons (Ivo, 2026-12-26: "teach the bots the new build order so they don't stumble").
/// Keen (--follow-hints) plays the opening about as Ivo did: always at the keys, marks the next step's site "Build first", and seats somebody at the machine
/// that makes what the next step waits for. The beginner (--beginner) looks four times a sol, touches neither, and every third time presses something else first.</summary>
static class PlayerBot
{
    public static bool Beginner;
    /// <summary>How often a sol they look and press, by hand (--presses); 0: their own pace.</summary>
    public static int Presses;
    const int KeenOpening = 24, Later = 4, WanderEvery = 3;
    const double OpeningSols = 15;   // past it a look costs a ten-sol forecast and gains nothing

    static int _looks;
    static string? _first;
    static (int Who, string At) _seat = (-1, "");

    public static int Pace(double sol) => Presses > 0 ? Presses : Beginner || sol > OpeningSols ? Later : KeenOpening;

    /// <summary>The rows in the order this player tries them.</summary>
    public static IEnumerable<T> Order<T>(IReadOnlyList<T> rows, Func<T, bool> pressable)
    {
        if (!Beginner || ++_looks % WanderEvery != 0) return rows;
        var can = rows.Where(pressable).ToList();
        return can.Skip(1).Concat(can.Take(1));
    }

    /// <summary>The keen one's hands, after every look: the site of the next step first, one person at what that step waits for.</summary>
    public static void Hands(ColonyHost host)
    {
        if (Beginner) return;
        var (s, data) = (host.Snapshot(), host.Data);
        var next = data.Steps.Steps.Where(d => d.Place != null && s.Buildings.Count(b => b.Kind == d.Place && b.Work == null) < d.Count).Select(d => d.Place!).ToList();
        bool opening = s.Sol <= data.Steps.UntilSol;

        var site = !opening ? null : next.Select(k => s.Buildings.FirstOrDefault(b => b.Kind == k && b.Work is { Down: false })).FirstOrDefault(b => b != null);
        if (site != null && site.Id != _first) { host.Order(new BuildFirstOrder(site.Id, true)); _first = site.Id; }

        // the first Mars material a coming step lacks, and the machine that makes it
        string? at = null;
        if (opening)
            foreach (var (res, kg) in next.SelectMany(k => data.Buildings[k].Cost.Local.Select(c => (c.Key, c.Value - AtSite(s, k, c.Key)))))
                if (kg > (s.Stores.FirstOrDefault(x => x.Resource == res)?.Level ?? 0)
                    && s.Buildings.FirstOrDefault(b => b.Work == null && b.Rounds == null && b.OperateSeats > 0 && data.Buildings[b.Kind].Parts.Any(p => p.Type == PartType.Converter && p.Out.Any(q => q.Resource == res))) is { } maker) { at = maker.Id; break; }
        if (_seat.Who >= 0 && (at != _seat.At || !s.Colonists.Any(c => c.Index == _seat.Who && c.Alive && c.SeatId == _seat.At)))
        {
            host.Order(new SeatOrder(_seat.Who, ""));
            _seat = (-1, "");
        }
        if (at != null && _seat.Who < 0 && s.Colonists.FirstOrDefault(c => c.Alive && !c.Child && !c.Sick && c.SeatId == null && !c.HasOrder && c.Doing is not (CrewDoing.Sleeping or CrewDoing.Driving)) is { } who)
        {
            host.Order(new SeatOrder(who.Index, at));
            _seat = (who.Index, at);
        }
        host.ApplyOrders();
    }

    static double AtSite(ColonySnapshot s, string kind, string res)
        => s.Buildings.Where(b => b.Kind == kind && b.Work != null).SelectMany(b => b.Work!.Materials).Where(m => m.Resource == res).Sum(m => m.HaveKg + m.CarriedKg);
}

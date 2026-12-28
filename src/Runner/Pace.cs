using System.Globalization;
using System.Text;
using MarsColony.Advice;
using MarsColony.Data;
using MarsColony.Host;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.Runner;

/// <summary>
/// Where a play session at the door is dense and where it is empty (Ivo, 2026-12-28: "add a count if the player goes afk waiting for resources or something else for
/// more than a sol", and "count time at pause/1x/2x/5x/10x play"). All of it comes from the orders and the clock, none of it from what the player says about it:
///   speeds       game hours at each speed the player picked, and the real minutes they take there (data/clock.json, the quicker small hours included)
///   pauses       how often the player stopped the clock, and the orders given meanwhile. No minutes: a model's thinking time is not a person's
///   boring bits  more than a sol without an order that changes the colony. Sending people about (a wipe, a check-up, a walk) does not break one
/// A boring bit is a real wait when for most of it the screens offered nothing new to start; else the player skipped ahead of things left to do. What had been on offer for
/// three sols before the wait began (Claude's number) does not count: the player has passed it over, as Ivo does with the grow module.
/// </summary>
public sealed class Pace(GameData data, double solS)
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    const double LongSols = 1, SampleH = 2, MostlyFrac = 0.5, PassedOverSols = 3;

    sealed class Day { public int Pauses, Orders, Errands; }
    sealed record Change(double Sol, double From, double To, string Why);
    sealed class Quiet { public double From, To; public string Said = ""; public string Waits = ""; public int Samples, Free; public readonly Dictionary<string, int> Could = new(StringComparer.Ordinal); }

    readonly SortedDictionary<int, Day> _days = new();
    readonly PaceLog _log = new(data.Clock.Speeds.Count + 1);   // the same log the game keeps beside a save: 0 is the pause, which stays empty here
    readonly List<Change> _changes = new();
    readonly List<Quiet> _quiet = new();
    Quiet? _now;
    readonly Dictionary<string, double> _since = new(StringComparer.Ordinal);   // since when each thing could have been started
    double _speed, _sampleAt;
    int _orders, _errands;

    Day At(double sol) => _days.TryGetValue((int)Math.Floor(sol), out var d) ? d : _days[(int)Math.Floor(sol)] = new Day();
    public double Speed => _speed;

    /// <summary>The player gave these orders while the clock stood.</summary>
    public void Ordered(IEnumerable<Order> orders, double sol)
    {
        foreach (var o in orders)
            if (o is CrewOrder or GoOrder or StopOrder or RestOrder) _errands++;
            else { _orders++; End(sol); }
    }

    /// <summary>The clock starts again, at this speed.</summary>
    public void Go(double sol, double speed, string why)
    {
        var d = At(sol);
        d.Pauses++; d.Orders += _orders; d.Errands += _errands; _orders = _errands = 0;
        if (speed != _speed) _changes.Add(new(sol, _speed, speed, why));
        _speed = speed;
        _now ??= new Quiet { From = sol };
        if (why.Length > 0) _now.Said = why;
    }

    /// <summary>The game itself slowed down: an alarm.</summary>
    public void Alarm(double sol, string what) { _changes.Add(new(sol, _speed, data.Clock.Speeds[0], "alarm: " + what)); _speed = data.Clock.Speeds[0]; }

    /// <summary>So much game time went by.</summary>
    public void Ran(ColonySnapshot s, double gameS, Func<IReadOnlyList<string>> toDo)
    {
        At(s.Sol);
        _log.Ran(s.Sol, 1 + Math.Max(0, data.Clock.Speeds.ToList().IndexOf(_speed)), gameS / (data.Clock.GameSPerRealS * _speed * data.Clock.Night(s.LocalHour, solS, _speed)), gameS / solS * 24);
        if (_now != null) _now.To = s.Sol;
        if (_now == null || s.Sol * 24 < _sampleAt) return;
        _sampleAt = s.Sol * 24 + SampleH;
        var open = toDo();
        foreach (var gone in _since.Keys.Except(open).ToList()) _since.Remove(gone);
        foreach (var x in open) _since.TryAdd(x, s.Sol);
        var could = open.Where(x => _now.From - _since[x] < PassedOverSols).ToList();   // on offer for longer than that before the wait began: the player does not want it
        _now.Samples++;
        if (could.Count == 0) _now.Free++;
        foreach (var x in could) _now.Could[x] = _now.Could.GetValueOrDefault(x) + 1;
        if (_now.Waits.Length == 0 || s.Sol - _now.From < 0.5) _now.Waits = Waiting(s);
    }

    void End(double sol)
    {
        if (_now is { } q && sol - q.From > LongSols) { q.To = sol; _quiet.Add(q); }
        _now = null;
    }

    /// <summary>What is under way that a player could be waiting for.</summary>
    static string Waiting(ColonySnapshot s)
    {
        var on = s.Buildings.Where(b => b.Work != null).GroupBy(b => b.Name).Select(g => $"{g.Key}{(g.Count() > 1 ? $" x{g.Count()}" : "")} ({g.Max(b => b.Work!.Done) * 100:0}%, {Why.Site(g.First(), s)})").Take(5).ToList();
        if (s.Tech?.Job is { } j) on.Add(string.Format(Inv, "lab: {0} ({1:0.#} of {2:0.#} h)", j.Label, j.DoneS / 3600, j.NeedS / 3600));
        on.AddRange((s.Earth?.Drops ?? Array.Empty<DropSnap>()).Where(d => !d.Down).Take(3).Select(d => string.Format(Inv, "{0} landing sol {1:0}", d.Label, Math.Floor(d.LandSol))));
        return on.Count > 0 ? string.Join("; ", on) : "nothing under way";
    }

    PaceLog.Line Ran(int day) => _log.Sols.FirstOrDefault(l => l.Sol == day) ?? new PaceLog.Line(day, new double[data.Clock.Speeds.Count + 1], new double[data.Clock.Speeds.Count + 1]);
    string Name(double speed) => speed == 0 ? "pause" : speed.ToString("0.#", Inv) + "x";

    public string Report(double sol)
    {
        var all = _quiet.ToList();
        if (_now is { } open && sol - open.From > LongSols) { open.To = sol; all.Add(open); }
        var speeds = data.Clock.Speeds;
        bool Real(Quiet q) => q.Samples == 0 || q.Free >= q.Samples * MostlyFrac;
        double Sols(IEnumerable<Quiet> x) => x.Sum(q => q.To - q.From);
        var (real, skipped) = (all.Where(Real).ToList(), all.Where(q => !Real(q)).ToList());
        var o = new StringBuilder();
        o.AppendLine(string.Format(Inv, "BORING BITS: {0} real wait(s) of more than a sol, {1:0.0} sols in all. And {2} time(s) the player skipped ahead of things left to do, {3:0.0} sols.", real.Count, Sols(real), skipped.Count, Sols(skipped)));
        foreach (var q in all)
        {
            o.AppendLine(string.Format(Inv, "- sol {0:0.0} to {1:0.0} ({2:0.0} sols), {3}", q.From, q.To, q.To - q.From, Real(q) ? "REAL WAIT" : "SKIPPED AHEAD"));
            o.AppendLine($"    under way: {q.Waits}");
            if (q.Said.Length > 0) o.AppendLine($"    the player said: {q.Said}");
            o.AppendLine($"    could have started: {(q.Could.Count > 0 ? string.Join("; ", q.Could.OrderByDescending(x => x.Value).Take(6).Select(x => $"{x.Key} ({x.Value * 100 / Math.Max(1, q.Samples)}% of the time)")) : "nothing")}");
        }
        o.AppendLine().AppendLine($"SPEEDS, sol by sol: game hours at {string.Join(" / ", speeds.Select(Name))}, the real minutes that takes, pauses, orders, errands for people");
        foreach (var (n, d) in _days) o.AppendLine(string.Format(Inv, "  sol {0,3}: {1} h | {2,5:0.0} min | {3} pauses, {4} orders, {5} errands", n, string.Join(" / ", speeds.Select((_, k) => Ran(n).GameH[k + 1].ToString("0.0", Inv).PadLeft(4))), Ran(n).RealMin.Sum(), d.Pauses, d.Orders, d.Errands));
        double h = Math.Max(1e-9, _log.Sols.Sum(d => d.GameH.Sum()));
        o.AppendLine("  all: " + string.Join(", ", speeds.Select((v, k) => string.Format(Inv, "{0} {1:0}% of the game time ({2:0} real min)", Name(v), _log.Sols.Sum(d => d.GameH[k + 1]) / h * 100, _log.Sols.Sum(d => d.RealMin[k + 1])))));
        o.AppendLine($"  paused {_days.Values.Sum(d => d.Pauses)} times, {_days.Values.Sum(d => d.Orders)} orders in them. No minutes for a pause: a model's thinking time is not a person's.");
        o.AppendLine().AppendLine("WHAT CHANGED THE SPEED");
        foreach (var c in _changes) o.AppendLine(string.Format(Inv, "  sol {0:0.0}: {1} to {2}, {3}", c.Sol, Name(c.From), Name(c.To), c.Why));
        return o.ToString();
    }

    /// <summary>The same as a picture: a column a sol, as high as the real minutes it takes, coloured by speed, the orders as dots above it, the real waits as a bar under it.</summary>
    public string Strip(double sol)
    {
        string[] ink = { "#e4572e", "#f3a712", "#5b8e9f", "#33465a" };
        const double W = 22, Gap = 4, High = 170, Top = 70, Left = 46;
        int n = _days.Count == 0 ? 1 : _days.Keys.Max() - _days.Keys.Min() + 1, first = _days.Count == 0 ? 0 : _days.Keys.Min();
        double most = Math.Max(1, _log.Sols.Select(d => d.RealMin.Sum()).DefaultIfEmpty(1).Max()), width = Math.Max(620, Left + n * (W + Gap) + 20), foot = Top + 40 + High;
        var o = new StringBuilder(string.Format(Inv, "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {0:0} {1:0}\" width=\"{0:0}\" height=\"{1:0}\" font-family=\"sans-serif\" font-size=\"11\"><rect width=\"100%\" height=\"100%\" fill=\"#fbf7f0\"/>", width, foot + 62));
        void Text(double x, double y, string t, string more = "") => o.Append(string.Format(Inv, "<text x=\"{0:0.#}\" y=\"{1:0.#}\" fill=\"#2b2b2b\" {2}>{3}</text>", x, y, more, t));
        void Box(double x, double y, double w, double hi, string c) => o.Append(string.Format(Inv, "<rect x=\"{0:0.#}\" y=\"{1:0.#}\" width=\"{2:0.#}\" height=\"{3:0.##}\" fill=\"{4}\"/>", x, y, w, hi, c));
        Text(Left, 22, "Real minutes per sol, by speed. Tall and red is dense, short and dark is empty.", "font-size=\"14\" font-weight=\"bold\"");
        for (int k = 0; k < data.Clock.Speeds.Count; k++) { Box(Left + k * 62, 34, 11, 11, ink[k]); Text(Left + 16 + k * 62, 44, Name(data.Clock.Speeds[k])); }
        o.Append(string.Format(Inv, "<circle cx=\"{0}\" cy=\"39.5\" r=\"3\" fill=\"#2b2b2b\"/>", Left + 4 * 62 + 5)); Text(Left + 4 * 62 + 14, 44, "an order");
        Box(Left + 5 * 62 + 30, 36, 20, 7, "#b8a9c9"); Text(Left + 5 * 62 + 56, 44, "real wait, more than a sol");
        foreach (var (day, d) in _days)
        {
            var ran = Ran(day);
            double x = Left + (day - first) * (W + Gap), y = foot;
            for (int k = data.Clock.Speeds.Count - 1; k >= 0; k--) { double hi = ran.RealMin[k + 1] / most * High; y -= hi; Box(x, y, W, hi, ink[k]); }
            Text(x + W / 2, y - 4, ran.RealMin.Sum().ToString("0", Inv), "text-anchor=\"middle\" font-size=\"9\"");
            for (int i = 0; i < Math.Min(d.Orders, 12); i++) o.Append(string.Format(Inv, "<circle cx=\"{0:0.#}\" cy=\"{1:0.#}\" r=\"2.2\" fill=\"#2b2b2b\"/>", x + 4 + i % 4 * 5, y - 18 - i / 4 * 6));
            if ((day - first) % 2 == 0 || n < 30) Text(x + W / 2, foot + 26, day.ToString(Inv), "text-anchor=\"middle\"");
        }
        foreach (var q in _quiet.Concat(_now is { } open && sol - open.From > LongSols ? new[] { open } : Array.Empty<Quiet>()).Where(q => q.Samples == 0 || q.Free >= q.Samples * MostlyFrac))
            Box(Left + (q.From - first) * (W + Gap), foot + 4, (q.To - q.From) * (W + Gap), 7, "#b8a9c9");
        Text(Left, foot + 46, "sol");
        return o.Append("</svg>").ToString();
    }
}

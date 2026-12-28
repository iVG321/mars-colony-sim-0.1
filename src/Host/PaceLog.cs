using System.Text.Json;

namespace MarsColony.Host;

/// <summary>
/// How fast somebody played, sol by sol: the real time and the game hours at each speed (0 is the pause, then data/clock.json's), and the orders given. Ivo, 2026-12-28: "I need
/// to know where the 5x and 10x are in general because that will show me where the dense bits are". The game keeps one in a small file beside each save, never in the save; no
/// file, a broken one or another colony's only means the count starts again. The handplay bot keeps one too (Runner's Pace.cs), so the two can be laid side by side.
/// </summary>
public sealed class PaceLog(int speeds)
{
    public sealed record Line(int Sol, double[] RealMin, double[] GameH) { public int Orders { get; set; } }
    sealed record Kept(string About, ulong Seed, double Sol, List<Line> Sols);

    readonly SortedDictionary<int, Line> _sols = new();
    public IReadOnlyCollection<Line> Sols => _sols.Values;

    Line At(double sol)
    {
        int n = (int)Math.Floor(sol);
        return _sols.TryGetValue(n, out var l) ? l : _sols[n] = new Line(n, new double[speeds], new double[speeds]);
    }

    public void Ran(double sol, int speed, double realS, double gameH) { var l = At(sol); l.RealMin[speed] += realS / 60; l.GameH[speed] += gameH; }
    public void Ordered(double sol, int orders) => At(sol).Orders += orders;

    // ---- the file beside a save

    static readonly object Writing = new();
    static readonly JsonSerializerOptions Plain = new() { WriteIndented = false };
    public static string FileOf(string save) => Path.ChangeExtension(save, ".pace.json");

    /// <summary>What to write, taken now: the writing itself can wait for another thread.</summary>
    public Action<string, double> Copy(ulong seed)
    {
        var lines = _sols.Values.Select(l => new Line(l.Sol, l.RealMin.Select(x => Math.Round(x, 3)).ToArray(), l.GameH.Select(x => Math.Round(x, 3)).ToArray()) { Orders = l.Orders }).ToList();
        return (save, sol) =>
        {
            string file = FileOf(save), fresh = file + ".new";
            try
            {
                string text = JsonSerializer.Serialize(new Kept("How fast this colony was played: per sol the real minutes and the game hours at pause and at each speed, and the orders given. The game does not need this file.", seed, sol, lines), Plain);
                lock (Writing) { File.WriteAllText(fresh, text); File.Move(fresh, file, overwrite: true); }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Console.WriteLine("pace: not kept: " + e.Message); }
        };
    }

    /// <summary>The log that goes with this save, up to its moment. Never fails: at worst it is empty.</summary>
    public static PaceLog Read(string save, ulong seed, double sol, int speeds)
    {
        var log = new PaceLog(speeds);
        try
        {
            string file = FileOf(save);
            if (!File.Exists(file) || JsonSerializer.Deserialize<Kept>(File.ReadAllText(file), Plain) is not { Sols: { } lines } kept || kept.Seed != seed) return log;
            foreach (var l in lines)
                if (l is { RealMin: { } r, GameH: { } h } && r.Length == speeds && h.Length == speeds && l.Sol <= sol) log._sols[l.Sol] = l;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or NotSupportedException or ArgumentException) { Console.WriteLine("pace: file not read, the count starts again: " + e.Message); }
        return log;
    }
}

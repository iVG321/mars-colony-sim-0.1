using System.Globalization;
using MarsColony.Host;
using MarsColony.Plan;
using MarsColony.Snapshot;
using MarsColony.World;

namespace MarsColony.Runner;

/// <summary>
/// A player who scouts on foot (vehicles step 2's check, --scout N): by day, N colonists are sent with "go here" orders to the nearest
/// orbital hint not yet settled, one unsurveyed spot after another, until the hint's deposit is found or most of its circle is mapped.
/// Prints a line a sol (explored cells, surveyed cells, deposits found, far routes planned) and every find. Not a test: a way to watch
/// long walks round the rocks without the game.
/// </summary>
public sealed class ScoutBot(int scouts)
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    readonly HashSet<int> _foundSeen = new();
    int _orders, _maxCorners;

    public void Hour(ColonyHost host, ColonySnapshot s)
    {
        var sc = host.World.Scout;
        if (s.Scout is not { } fog) return;
        foreach (var c in s.Colonists) if (c.Via is { } v) _maxCorners = Math.Max(_maxCorners, v.Length / 2);
        foreach (var f in fog.Found)
            if (_foundSeen.Add(f.Index))
                Console.WriteLine(string.Format(Inv, "  sol {0:0.00}: found {1} at {2:0},{3:0} ({4:0} m out): {5:0}% water, {6:0.0} m down, {7:0} t",
                    s.Sol, f.Family, f.X, f.Y, Math.Sqrt((f.X - sc.HubX) * (f.X - sc.HubX) + (f.Y - sc.HubY) * (f.Y - sc.HubY)), f.WaterFraction * 100, f.DepthM, f.WaterKg / 1000));
        if (s.LocalHour < 7 || s.LocalHour > 14) return;   // out by day, back before dark
        var foundIdx = fog.Found.Select(f => f.Index).ToHashSet();
        var open = sc.Hints.Where(h => !(h.DepositIndex >= 0 && foundIdx.Contains(h.DepositIndex)) && sc.HintSurveyed(fog.Surveyed, h) < 0.6)
            .OrderBy(h => (h.X - sc.HubX) * (h.X - sc.HubX) + (h.Y - sc.HubY) * (h.Y - sc.HubY)).ToList();
        if (open.Count == 0) return;
        var taken = new HashSet<int>();
        int sent = 0;
        foreach (var c in s.Colonists)
        {
            if (sent >= scouts) break;
            if (c.Doing == CrewDoing.Dead) continue;
            sent++;
            if (c.OrderAt is { } at) { taken.Add(sc.SurveyedCell(at.X, at.Y)); continue; }   // still on the way or surveying
            foreach (var h in open)
            {
                var spot = NextSpot(sc, fog.Surveyed, h, taken);
                if (spot is not { } p) continue;
                taken.Add(sc.SurveyedCell(p.X, p.Y));
                host.Order(new GoOrder(c.Index, p.X, p.Y));
                _orders++;
                break;
            }
        }
    }

    /// <summary>The unsurveyed spot nearest a hint's middle, on open ground, from rings a survey disc and a half apart.</summary>
    static (double X, double Y)? NextSpot(Scouting sc, ulong[] surveyed, HintSpot h, HashSet<int> taken)
    {
        double step = sc.SurveyRadiusM * 1.5;
        for (double r = 0; r <= h.RadiusM; r += step)
        {
            int n = r == 0 ? 1 : (int)Math.Ceiling(2 * Math.PI * r / step);
            for (int k = 0; k < n; k++)
            {
                double a = 2 * Math.PI * k / n;
                double x = h.X + r * Math.Cos(a), y = h.Y + r * Math.Sin(a);
                int c = sc.SurveyedCell(x, y);
                if (c < 0 || Scouting.Has(surveyed, c) || taken.Contains(c)) continue;
                return (x, y);
            }
        }
        return null;
    }

    public void Sol(ColonyHost host, ColonySnapshot s)
    {
        if (s.Scout is not { } fog) return;
        int Bits(ulong[] b) => b.Sum(x => System.Numerics.BitOperations.PopCount(x));
        Console.WriteLine(string.Format(Inv, "  scout sol {0:0}: explored {1} cells, surveyed {2} cells, found {3} of {4} deposits, {5} orders, most corners on a leg {7}, alive {6}",
            s.Sol, Bits(fog.Explored), Bits(fog.Surveyed), fog.Found.Count, host.World.Scout.Deposits.Count, _orders, s.Crew.Alive, _maxCorners));
    }
}

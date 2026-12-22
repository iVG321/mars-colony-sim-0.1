using System.Globalization;
using MarsColony.Advice;
using MarsColony.Snapshot;

namespace MarsColony.Runner;

/// <summary>What each hull puncture cost, from the snapshot: how long till the room was shut, patched and open again, the air lost, the lowest
/// O2 and pressure where the crew are, deaths. One line when the room opens (or the run ends).</summary>
public sealed class HullCheck
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    sealed class Track { public required HoleSnap H; public double Shut = -1, Patched = -1, O2 = double.MaxValue, Kpa = double.MaxValue, Bat = 1; public int Dead0, Inside; }
    readonly Dictionary<string, Track> _open = new(StringComparer.Ordinal);

    public void Sample(ColonySnapshot s, bool last)
    {
        if (s.Holes.Count == 0 && _open.Count == 0) return;
        foreach (var h in s.Holes)
        {
            if (!_open.TryGetValue(h.BuildingId, out var t))
            {
                _open[h.BuildingId] = t = new Track { H = h, Dead0 = s.Crew.Dead };
                Console.WriteLine(string.Format(Inv, "  hull puncture sol {0:0.00}: {1}, {2:0.0} mm, {3:0} kg/h, {4} inside, {5} kits on the pads", s.Sol, h.Name, h.Mm, h.KgH, h.Inside, h.Kits));
            }
            t.H = h; t.Inside = Math.Max(t.Inside, h.Inside); t.Bat = Math.Min(t.Bat, s.BatteryFrac);
            if (h.Phase >= HolePhase.Shut && t.Shut < 0) t.Shut = s.Sol;
            if (h.Phase >= HolePhase.Curing && t.Patched < 0) t.Patched = s.Sol;
            if (Deck.Air(s).Item1 is { } o2) t.O2 = Math.Min(t.O2, o2);
            t.Kpa = Math.Min(t.Kpa, h.SiteKpa);
        }
        foreach (var (id, t) in _open.ToList())
        {
            if (!last && s.Holes.Any(h => h.BuildingId == id)) continue;
            double H(double sol) => sol < 0 ? double.NaN : (sol - t.H.StruckSol) * s.SolS / 3600;
            Console.WriteLine(string.Format(Inv, "  puncture check {0} sol {1:0.00}: {2:0.0} mm, shut after {3:0.0} min, patched after {4:0.0} h, open after {5:0.0} h; {6:0.0} kg of air lost ({7:0.0} buffer gas); " +
                "outside the room: O2 lowest {8:0.00} kPa, pressure lowest {9:0.0} kPa; battery lowest {10:0}%, deaths in it {11}",
                t.H.Name, t.H.StruckSol, t.H.Mm, H(t.Shut) * 60, H(t.Patched), H(s.Sol), t.H.LostKg, t.H.LostN2Kg, t.O2, t.Kpa, t.Bat * 100, s.Crew.Dead - t.Dead0));
            _open.Remove(id);
        }
    }
}

using System.Globalization;
using MarsColony.Advice;
using MarsColony.Snapshot;

namespace MarsColony.Runner;

/// <summary>
/// HALE-9's storm check (Ivo's item 5): sampled once a sim hour from the snapshot, the worst inside every storm: battery lowest, O2 lowest,
/// CO2 highest, coldest home, bands cut, hours life support was cut, deaths inside it. One line when a storm clears (or the run ends in one).
/// </summary>
public sealed class StormCheck
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    bool _in;
    double _bat, _o2, _co2, _k, _sol0;
    int _dead0, _lsCutHours, _hours;
    readonly SortedSet<string> _bands = new(StringComparer.Ordinal);

    public void Sample(ColonySnapshot s, bool last)
    {
        bool on = s.Storms.Any(x => x.Insolation < 1);
        if (on && !_in)
        {
            _in = true; _sol0 = s.Sol; _dead0 = s.Crew.Dead;
            _bat = 1; _o2 = double.MaxValue; _co2 = 0; _k = double.MaxValue; _lsCutHours = 0; _hours = 0; _bands.Clear();
        }
        if (on)
        {
            _hours++;
            _bat = Math.Min(_bat, s.BatteryFrac);
            var (o2, co2, _, _) = Deck.Air(s);
            if (o2 is { } a) _o2 = Math.Min(_o2, a);
            if (co2 is { } c) _co2 = Math.Max(_co2, c);
            foreach (var v in s.Volumes) if (v.CrewHome) _k = Math.Min(_k, v.TempK);
            bool ls = false;
            foreach (var cut in s.Cuts) { _bands.Add(cut.Band); ls |= cut.Band == s.Bands[0]; }
            if (ls) _lsCutHours++;
        }
        if (_in && (!on || last))
        {
            _in = false;
            Console.WriteLine(string.Format(Inv, "  storm check sol {0:0.00}-{1:0.00}: battery lowest {2:0.0}%, O2 lowest {3:0.00} kPa, CO2 highest {4:0.000} kPa, coldest home {5:0.0} C, " +
                "bands cut {6}, life support cut {7} of {8} h, deaths in it {9}", _sol0, s.Sol, _bat * 100, _o2, _co2, _k - 273.15,
                _bands.Count > 0 ? string.Join("+", _bands) : "none", _lsCutHours, _hours, s.Crew.Dead - _dead0));
        }
    }
}

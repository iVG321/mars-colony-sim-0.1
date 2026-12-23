using System.Globalization;
using MarsColony.Advice;
using MarsColony.Snapshot;

namespace MarsColony.Runner;

/// <summary>What each solar flare cost, sampled once a sim hour from the snapshot: the dose, crew-hours that outside work held in daylight, who
/// was caught outside, the air and the battery at their worst, deaths. One line at the all clear (or the run's end).</summary>
public sealed class FlareCheck
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    int _number = -1, _dead0, _outside, _sheltered; double _idleH, _o2, _co2, _bat;

    public void Sample(ColonySnapshot s, bool last)
    {
        if (s.Flare is not { } fl) return;
        if (fl.Active)
        {
            if (_number != fl.Number) { _number = fl.Number; _dead0 = s.Crew.Dead; _outside = _sheltered = 0; _idleH = 0; _o2 = double.MaxValue; _co2 = 0; _bat = 1; }
            _outside = Math.Max(_outside, fl.Phase is FlarePhase.Warned or FlarePhase.Early ? 0 : s.Colonists.Count(c => c.Alive && (c.Outside || c.Doing == CrewDoing.Driving)));
            _sheltered = Math.Max(_sheltered, s.Colonists.Count(c => c.Doing == CrewDoing.Sheltering));
            _idleH += s.Colonists.Count(c => c.Alive && c.Doing is CrewDoing.Indoors or CrewDoing.Sheltering);
            _bat = Math.Min(_bat, s.BatteryFrac);
            var (o2, co2, _, _) = Deck.Air(s);
            if (o2 is { } a) _o2 = Math.Min(_o2, a);
            if (co2 is { } c2) _co2 = Math.Max(_co2, c2);
        }
        if (_number == fl.Number && (!fl.Active || last))
        {
            var dose = s.Colonists.Where(c => c.Alive).Select(c => c.FlareMsv).DefaultIfEmpty(0).ToList();
            Console.WriteLine(string.Format(Inv, "  flare check {0} sol {1:0.00}-{2:0.00}: strength {3:0.0}, {4:0.0} mSv on the open ground, crew took {5:0.000}-{6:0.000}; {7} outside after it hit, {8} in a shelter; " +
                "{9:0} crew-hours off work indoors; O2 lowest {10:0.00} kPa, CO2 highest {11:0.000} kPa, battery lowest {12:0}%, deaths in it {13}",
                fl.Number, fl.StartSol, fl.EndSol, fl.Power, fl.OpenMsv, dose.Min(), dose.Max(), _outside, _sheltered, _idleH, _o2, _co2, _bat * 100, s.Crew.Dead - _dead0));
            _number = -1;
        }
    }
}

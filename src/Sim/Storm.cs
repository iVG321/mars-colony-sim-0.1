using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// Dust storms from the event table (data/events.json). Each storm's start is drawn once, at the start, from the events' own SplitMix64
/// stream; after that a storm is a pure function of time. It changes inputs only: one global insolation scalar the inputs phase multiplies
/// into sunlight before the solver runs (the solver does all the cutting), one on the wind, an outside-work hold for the crew's own choices,
/// and more dust on the panels. Nothing here is per colonist: one number a tick.
/// </summary>
public sealed partial class Colony
{
    // ---- state (copied by Clone)
    double[] _stStartS = Array.Empty<double>();   // per storm: when it starts (the event table's, drawn at the start; then the repeats, one drawn as the last clears)
    double[] _stPeak = Array.Empty<double>(), _stHoldS = Array.Empty<double>(); // per repeat, in order: its depth and its time at the peak
    [NotSaved] StormDef[] _storms = Array.Empty<StormDef>(); // all of them, the repeats as the table's storm they are like with their own numbers

    // ---- per tick (the inputs phase sets them; saved with the tick's picture, so a loaded game shows the same sky)
    double _insolation = 1;                        // share of clear-sky sunlight reaching the ground now
    [NotSaved] bool StormHold;                     // the dust's part of it: trips and what is too far to walk to (a driverless vehicle drives on through a flare)
    [NotSaved] double _stormPace = 1;              // how fast people work outdoors in the dust; worked out each tick
    [NotSaved] bool _tripsHold;                    // and nobody sets out by rover (a flare Earth told of early, Comms.cs); worked out each tick
    bool _outsideHold;                             // a storm's hold or a flare's is on: what it holds is HeldOutside's to say

    void InitStorm()
    {
        var ev = M.Data.Events;
        ulong rng = ev.Seed;
        _stStartS = new double[ev.Storms.Count];
        for (int k = 0; k < ev.Storms.Count; k++)
        {
            var d = ev.Storms[k];
            _stStartS[k] = d.StartMinS + (d.StartMaxS - d.StartMinS) * Next01(ref rng);
        }
    }

    void CopyStorm(Colony o)
    {
        _stStartS = (double[])o._stStartS.Clone(); _stPeak = (double[])o._stPeak.Clone(); _stHoldS = (double[])o._stHoldS.Clone();
        _storms = o._storms; // replaced whole, never written in place
        _insolation = o._insolation; _outsideHold = o._outsideHold; _tripsHold = o._tripsHold;
    }

    /// <summary>SplitMix64: the events' own stream.</summary>
    static double Next01(ref ulong state)
    {
        ulong z = state += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        z ^= z >> 31;
        return (z >> 11) * (1.0 / 9007199254740992.0);
    }

    /// <summary>Every storm so far: the event table's, then the repeats.</summary>
    StormDef[] Storms()
    {
        if (_storms.Length == _stStartS.Length) return _storms;
        var ev = M.Data.Events;
        var list = new StormDef[_stStartS.Length];
        for (int k = 0; k < list.Length; k++)
            list[k] = k < ev.Storms.Count ? ev.Storms[k]
                : (ev.StormRepeat ?? throw new DataException("this colony has a repeat storm: events.json needs dust_storms_repeat")).Like with
                    { Id = $"storm_{k + 1}", PeakInsolation = _stPeak[k - ev.Storms.Count], HoldS = _stHoldS[k - ev.Storms.Count] };
        return _storms = list;
    }

    /// <summary>Another storm after the last, its depth and length from the repeat's ranges: at startS, or (NaN) a drawn gap after the last cleared.</summary>
    void AddStorm(double startS = double.NaN)
    {
        var d = M.Data.Events.StormRepeat!;
        int n = _stPeak.Length;
        double last = _stStartS.Length > 0 ? StormEndS(_stStartS.Length - 1) : 0;
        double gap = Draw(DrawStorm, n, 0), depth = Draw(DrawStorm, n, 1), hold = Draw(DrawStorm, n, 2);
        if (double.IsNaN(startS)) startS = last + d.GapMinS + (d.GapMaxS - d.GapMinS) * gap;
        _stPeak = [.. _stPeak, d.PeakMin * Math.Pow(d.PeakMax / d.PeakMin, depth)];
        _stHoldS = [.. _stHoldS, d.HoldMinS + (d.HoldMaxS - d.HoldMinS) * hold];
        _stStartS = [.. _stStartS, startS];
    }

    /// <summary>The storm drawn last is a repeat nobody has been told of yet.</summary>
    bool StormSecret => _stPeak.Length > 0 && _time < _stStartS[^1] - Storms()[^1].WarnS;

    /// <summary>How deep a storm is at a time: 0 outside it, up to 1 at its peak and back, linear legs.</summary>
    double StormDepth(int k, double t)
    {
        var d = Storms()[k];
        double x = t - _stStartS[k];
        if (x <= 0) return 0;
        if (x < d.RampS) return x / d.RampS;
        x -= d.RampS + d.HoldS;
        return x < 0 ? 1 : x < d.DecayS ? 1 - x / d.DecayS : 0;
    }

    /// <summary>A storm's insolation scalar at a time: 1 outside it, down to its peak share and back.</summary>
    double StormInsolation(int k, double t) => 1 - (1 - Storms()[k].PeakInsolation) * StormDepth(k, t);

    /// <summary>What the storms make of the wind at a time (1: clear air), of those anybody has been told of.</summary>
    double StormWind(double t)
    {
        var storms = Storms();
        int known = storms.Length - (StormSecret ? 1 : 0);
        double f = 1;
        for (int k = 0; k < known; k++)
            f = Math.Max(f, 1 + (storms[k].PeakWind - 1) * StormDepth(k, t));
        return f;
    }

    /// <summary>Wind at the mast (m/s) at a time: the hour's, and what a storm makes of it. The tick, the forecast's copy and the Power card all ask here.</summary>
    double WindMastAt(double t) => Rates.WindMast(M.Data, LocalHourAt(t)) * StormWind(t);

    double StormEndS(int k)
    {
        var d = Storms()[k];
        return _stStartS[k] + d.RampS + d.HoldS + d.DecayS;
    }

    /// <summary>The inputs phase: the sky now (the lowest insolation of any storm on), and whether outside work holds.</summary>
    void PoseStorm()
    {
        if (!_sealed && M.Data.Events.StormRepeat != null && (_stStartS.Length == 0 || _time >= StormEndS(_stStartS.Length - 1))) AddStorm();
        var storms = Storms();
        double ins = 1, holdBelow = 0;
        for (int k = 0; k < storms.Length; k++)
        {
            double v = StormInsolation(k, _time);
            if (v < ins) ins = v;
            if (v < 1) holdBelow = Math.Max(holdBelow, storms[k].OutsideHoldBelow);
        }
        if (ins < 1 != _insolation < 1) Note(ins < 1 ? LogKind.StormOn : LogKind.StormOver);
        StormReportStep(_insolation < 1, ins < 1);
        _insolation = ins;
        StormHold = ins < holdBelow;
        _stormPace = StormPace(_time);
        _outsideHold = StormHold || FlareHold;
        _tripsHold = _outsideHold || _flTold;
    }

    /// <summary>SKELETON 18d: the worst storm on now is past its peak: less dust comes down each hour, and what is wiped off gives sun the same day.</summary>
    bool Fading { get { bool f = false; for (int k = 0; k < _stStartS.Length; k++) if (StormDepth(k, _time) > 0) { if (_time < StormEndS(k) - Storms()[k].DecayS) return false; f = true; } return f; } }

    /// <summary>How fast people work outdoors at a time: 1 in clear air, down to the storm's outside_work_share at its peak.</summary>
    double StormPace(double t)
    {
        var storms = Storms();
        double f = 1;
        for (int k = 0; k < storms.Length; k++) f = Math.Min(f, 1 - (1 - storms[k].OutsideWorkShare) * StormDepth(k, t));
        return f;
    }

    /// <summary>And at building b: indoors nobody notices the storm.</summary>
    double PaceAt(int b) => M.BIndoor[b] ? 1 : _stormPace;

    /// <summary>How much faster panels gather dust now: 1 in clear air, up to 1 + the storm's gain at its peak.</summary>
    double StormDustFactor()
    {
        var storms = Storms();
        double f = 1;
        for (int k = 0; k < storms.Length; k++)
        {
            f = Math.Max(f, 1 + storms[k].PanelDustGain * StormDepth(k, _time));
        }
        return f;
    }

    /// <summary>Nobody goes out to building b now: a flare keeps everyone in; a dust storm only the trips to what is too far to walk to. Near the base work goes on, slower (Ivo, 2026-12-26).</summary>
    bool TooFarNow(int b) => FlareHold || StormHold && RideNow(b);

    /// <summary>Outside work at building b holds now: nobody goes out there, b stands outdoors, and the work is not in life support (band 0). In a flare a room with thin walls is no better than outdoors (Flare.cs).</summary>
    bool HeldOutside(int b, int band) => _outsideHold && b >= 0 && (!M.BIndoor[b] ? band > 0 && TooFarNow(b) : HeldThin(b, band));

    /// <summary>Building work outdoors holds whatever band its tools ask in: a power source's tools ask with life support, the crew at them are not it.</summary>
    bool SiteHeld(int b) => _outsideHold && b >= 0 && !M.BIndoor[b] && TooFarNow(b);

    /// <summary>A maintenance job holds outside: as any outside work, and a panel cleaning in any band (the storm only lays more dust on), but for the reactor's radiator: that is what keeps the base going.</summary>
    bool JobHeldOutside(int j) => M.JBuilding[j] >= 0 && (ShutDown(M.JBuilding[j]) || Holed(M.JBuilding[j])) || _outsideHold && (M.JWear[j] < 0 ? M.JBuilding[j] >= 0 && !M.BIndoor[M.JBuilding[j]] && (!CD.On || M.GLaw[M.JGen[j]] != 1 && !Fading || TooFarNow(M.JBuilding[j])) : HeldOutside(M.JBuilding[j], M.JBand[j]));

    /// <summary>For the goals: storm id's end (s), or -1 if no such storm has been announced yet.</summary>
    double StormEndOf(string id)
    {
        var storms = Storms();
        for (int k = 0; k < storms.Length; k++) if (storms[k].Id == id) return k == storms.Length - 1 && StormSecret ? -1 : StormEndS(k);
        return -1;
    }

    /// <summary>For the forecast: a storm darkens the sky now.</summary>
    public bool StormOn => _insolation < 1;

    /// <summary>The snapshot's storms: each one's clock (warning, start, peak, end) and the sky now.</summary>
    IReadOnlyList<StormSnap> StormSnapshot()
    {
        var storms = Storms();
        var list = new List<StormSnap>(storms.Length);
        double sol = M.SolS;
        for (int k = 0; k < storms.Length; k++)
        {
            var d = storms[k];
            double s0 = _stStartS[k];
            if (k == storms.Length - 1 && StormSecret) continue; // not announced: not in the picture
            double v = StormInsolation(k, _time);
            var phase = _time < s0 - d.WarnS ? StormPhase.Unseen : _time < s0 ? StormPhase.Warned : _time < s0 + d.RampS ? StormPhase.Rising
                : _time < s0 + d.RampS + d.HoldS ? StormPhase.Peak : _time < StormEndS(k) ? StormPhase.Clearing : StormPhase.Over;
            list.Add(new StormSnap(d.Label, phase, (s0 - d.WarnS) / sol, s0 / sol, (s0 + d.RampS) / sol, (s0 + d.RampS + d.HoldS) / sol, StormEndS(k) / sol,
                d.PeakInsolation, v, v < d.OutsideHoldBelow && v < 1) { MoreWind = d.PeakWind > 1, WorkPace = v < 1 ? StormPace(_time) : 1 });
        }
        return list;
    }
}

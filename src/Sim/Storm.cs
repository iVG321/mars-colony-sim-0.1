using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// Dust storms from the event table (data/events.json). Each storm's start is drawn once, at the start, from the events' own SplitMix64
/// stream; after that a storm is a pure function of time. It changes inputs only: one global insolation scalar the inputs phase multiplies
/// into sunlight before the solver runs (the solver does all the cutting), an outside-work hold for the crew's own choices, and more dust
/// on the panels. Nothing here is per colonist: one number a tick.
/// </summary>
public sealed partial class Colony
{
    // ---- state (copied by Clone)
    double[] _stStartS = Array.Empty<double>();   // per storm of the event table: when it starts (drawn at the start)

    // ---- per tick (the inputs phase sets them; saved with the tick's picture, so a loaded game shows the same sky)
    double _insolation = 1;                        // share of clear-sky sunlight reaching the ground now
    bool _outsideHold;                             // outside work holds now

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
        _stStartS = (double[])o._stStartS.Clone();
        _insolation = o._insolation; _outsideHold = o._outsideHold;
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

    /// <summary>A storm's insolation scalar at a time: 1 outside it, down to its peak share and back, linear legs.</summary>
    double StormInsolation(int k, double t)
    {
        var d = M.Data.Events.Storms[k];
        double x = t - _stStartS[k];
        if (x <= 0) return 1;
        if (x < d.RampS) return 1 - (1 - d.PeakInsolation) * x / d.RampS;
        x -= d.RampS;
        if (x < d.HoldS) return d.PeakInsolation;
        x -= d.HoldS;
        if (x < d.DecayS) return d.PeakInsolation + (1 - d.PeakInsolation) * x / d.DecayS;
        return 1;
    }

    double StormEndS(int k)
    {
        var d = M.Data.Events.Storms[k];
        return _stStartS[k] + d.RampS + d.HoldS + d.DecayS;
    }

    /// <summary>The inputs phase: the sky now (the lowest insolation of any storm on), and whether outside work holds.</summary>
    void PoseStorm()
    {
        var storms = M.Data.Events.Storms;
        double ins = 1, holdBelow = 0;
        for (int k = 0; k < storms.Count && k < _stStartS.Length; k++)
        {
            double v = StormInsolation(k, _time);
            if (v < ins) ins = v;
            if (v < 1) holdBelow = Math.Max(holdBelow, storms[k].OutsideHoldBelow);
        }
        _insolation = ins;
        _outsideHold = ins < holdBelow;
    }

    /// <summary>How much faster panels gather dust now: 1 in clear air, up to 1 + the storm's gain at its peak.</summary>
    double StormDustFactor()
    {
        var storms = M.Data.Events.Storms;
        double f = 1;
        for (int k = 0; k < storms.Count && k < _stStartS.Length; k++)
        {
            var d = storms[k];
            if (d.PeakInsolation >= 1) continue;
            double depth = (1 - StormInsolation(k, _time)) / (1 - d.PeakInsolation);
            f = Math.Max(f, 1 + d.PanelDustGain * depth);
        }
        return f;
    }

    /// <summary>Outside work at building b holds now: a storm's hold is on, b stands outdoors, and the work is not in life support (band 0).</summary>
    bool HeldOutside(int b, int band) => _outsideHold && b >= 0 && !M.BIndoor[b] && band > 0;

    /// <summary>A maintenance job holds outside: as any outside work, and a panel cleaning in any band (the storm only lays more dust on).</summary>
    bool JobHeldOutside(int j) => M.JBuilding[j] >= 0 && ShutDown(M.JBuilding[j]) || _outsideHold && (M.JWear[j] < 0 ? M.JBuilding[j] >= 0 && !M.BIndoor[M.JBuilding[j]] : HeldOutside(M.JBuilding[j], M.JBand[j]));

    /// <summary>For the goals: storm id's end (s), or -1 if the event table has no such storm.</summary>
    double StormEndOf(string id)
    {
        var storms = M.Data.Events.Storms;
        for (int k = 0; k < storms.Count && k < _stStartS.Length; k++) if (storms[k].Id == id) return StormEndS(k);
        return -1;
    }

    /// <summary>For the forecast: a storm darkens the sky now.</summary>
    public bool StormOn => _insolation < 1;
    public double Insolation => _insolation;

    /// <summary>The snapshot's storms: each one's clock (warning, start, peak, end) and the sky now.</summary>
    IReadOnlyList<StormSnap> StormSnapshot()
    {
        var storms = M.Data.Events.Storms;
        var list = new List<StormSnap>(storms.Count);
        double sol = M.SolS;
        for (int k = 0; k < storms.Count && k < _stStartS.Length; k++)
        {
            var d = storms[k];
            double s0 = _stStartS[k];
            double v = StormInsolation(k, _time);
            var phase = _time < s0 - d.WarnS ? StormPhase.Unseen : _time < s0 ? StormPhase.Warned : _time < s0 + d.RampS ? StormPhase.Rising
                : _time < s0 + d.RampS + d.HoldS ? StormPhase.Peak : _time < StormEndS(k) ? StormPhase.Clearing : StormPhase.Over;
            list.Add(new StormSnap(d.Id, d.Label, phase, (s0 - d.WarnS) / sol, s0 / sol, (s0 + d.RampS) / sol, (s0 + d.RampS + d.HoldS) / sol, StormEndS(k) / sol,
                d.PeakInsolation, v, v < d.OutsideHoldBelow && v < 1));
        }
        return list;
    }
}

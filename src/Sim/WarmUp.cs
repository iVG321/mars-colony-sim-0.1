using System.Globalization;
using MarsColony.Data;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// A reactor's very first start (Ivo, 2027-01-01: "we can make the warm up take a few sols"). It comes up in steps (data/buildings/power.json first_*): each step is a ramp and then a
/// wait till the metal has settled, and the next one starts when somebody the player sent has looked at the reactor. Nobody goes: it takes the step by itself a sol later, so
/// a forgotten check costs time and never the power for good. Every later restart (its cooling loop was opened) is the plain ramp_h again, up to the step it had reached.
/// Only colonies whose scenario says "reactor_first_start"; one saved before that has no such word and keeps its power.
/// </summary>
public sealed partial class Colony
{
    const string WarmMark = "warm:";   // "warm:on" once per colony, and "warm:<building>:<step>:<since, s>" while one comes up, in _tMade: the save needs nothing new
    const string WarmOn = WarmMark + "on";

    [NotSaved] string[]? _warmRead;
    [NotSaved] bool _warmOn;
    [NotSaved] readonly List<(string Id, int Step, double SinceS)> _warms = new();

    List<(string Id, int Step, double SinceS)> Warms()
    {
        if (ReferenceEquals(_warmRead, _tMade)) return _warms;
        _warmRead = _tMade; _warms.Clear(); _warmOn = false;
        foreach (var x in _tMade)
        {
            if (!x.StartsWith(WarmMark, StringComparison.Ordinal)) continue;
            if (x == WarmOn) { _warmOn = true; continue; }
            var p = x.Split(':');
            _warms.Add((p[1], int.Parse(p[2], CultureInfo.InvariantCulture), double.Parse(p[3], CultureInfo.InvariantCulture)));
        }
        return _warms;
    }

    /// <summary>The generator part's numbers for a first start; null: this kind just ramps.</summary>
    static (int Steps, double StepS, double SettleS, double WaitS)? FirstStart(BuildingDef d)
    {
        foreach (var p in d.Parts)
            if (p.Type == PartType.Generator && p.Get("first_steps", 1) is var n and > 1) return ((int)n, p.Get("first_step_h", 0) * 3600, p.Get("first_settle_h", 0) * 3600, p.Get("first_wait_h", 0) * 3600);
        return null;
    }

    void WarmSet(string id, int step)
    {
        string head = WarmMark + id + ":";
        _tMade = [.. _tMade.Where(x => !x.StartsWith(head, StringComparison.Ordinal)), $"{head}{step}:{_time.ToString("R", CultureInfo.InvariantCulture)}"];
    }

    /// <summary>What generator g's ramp goes by (s, 0 to ramp_h): how far its first start has come, and never more than the time since its loop was cold.</summary>
    double RampedS(int g)
    {
        if (Warms().Count == 0 || M.GLaw[g] != 1) return UpS(g);
        string id = M.BId[M.GBuilding[g]];
        foreach (var w in _warms)
            if (w.Id == id && FirstStart(M.BDef[M.GBuilding[g]]) is { } f)
            {
                double share = (w.Step - 1 + Math.Clamp((_time - w.SinceS) / Math.Max(1, f.StepS), 0, 1)) / f.Steps * M.GRampS[g];
                return g < _genCold.Length && _genCold[g] > 0 ? Math.Min(share, Math.Max(0, _time - _genCold[g])) : share;
            }
        return UpS(g);
    }

    /// <summary>Once a tick: a reactor that has just been switched on starts its first step; one nobody came to look at takes the next by itself; one that is all the way up needs its word no more.</summary>
    void WarmStep()
    {
        var m = M;
        var warms = Warms();
        if (!_warmOn) return;
        for (int g = 0; g < m.GBuilding.Length; g++)
            if (m.GLaw[g] == 1 && _genAge[g] < 2 * m.Dt && m.BState[m.GBuilding[g]] == LayoutEntry.Standing && FirstStart(m.BDef[m.GBuilding[g]]) != null && !warms.Exists(w => w.Id == m.BId[m.GBuilding[g]])) WarmSet(m.BId[m.GBuilding[g]], 1);
        if (warms.Count == 0) return;
        foreach (var (id, step, since) in warms.ToArray())
        {
            int b = Array.IndexOf(m.BId, id);
            if (b < 0 || FirstStart(m.BDef[b]) is not { } f || step >= f.Steps && _time - since >= f.StepS)
            {
                string head = WarmMark + id + ":";
                _tMade = _tMade.Where(x => !x.StartsWith(head, StringComparison.Ordinal)).ToArray();
            }
            else if (step < f.Steps && _time - since >= f.StepS + f.SettleS + f.WaitS) WarmSet(id, step + 1);
        }
    }

    /// <summary>Somebody the player sent has looked at building b: a reactor that has settled at its step takes the next.</summary>
    void WarmChecked(int b)
    {
        foreach (var (id, step, since) in Warms().ToArray())
            if (id == M.BId[b] && FirstStart(M.BDef[b]) is { } f && step < f.Steps && _time - since >= f.StepS + f.SettleS) WarmSet(id, step + 1);
    }

    /// <summary>The first start of building b for the cards; null: none is on.</summary>
    WarmSnap? WarmOf(int b)
    {
        foreach (var (id, step, since) in Warms())
            if (id == M.BId[b] && FirstStart(M.BDef[b]) is { } f)
            {
                double on = _time - since;
                bool last = step >= f.Steps;
                return new WarmSnap(step, f.Steps, (step - 1 + Math.Clamp(on / Math.Max(1, f.StepS), 0, 1)) / f.Steps, Math.Max(0, f.StepS - on) / 3600,
                    last ? double.NaN : Math.Max(0, f.StepS + f.SettleS - on) / 3600, last ? double.NaN : Math.Max(0, f.StepS + f.SettleS + f.WaitS - on) / 3600,
                    (Math.Max(0, (last ? f.StepS : f.StepS + f.SettleS) - on) + Math.Max(0, f.Steps - step - 1) * (f.StepS + f.SettleS) + (last ? 0 : f.StepS)) / 3600);
            }
        return null;
    }
}

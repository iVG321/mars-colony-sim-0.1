using MarsColony.Plan;

namespace MarsColony.Sim;

/// <summary>
/// What the three kinds of trouble share (Storm.cs, Flare.cs, Hull.cs): their random numbers and what a forecast may know.
/// One seed (events.json seed, stirred with the map's) feeds them all, and each kind reads its own substream by the event's number, so how
/// much hull the player builds never moves a storm: the same seed gives the same storms and flares whatever is built.
/// A forecast runs the same tick on a copy, and a copy knows only what HALE-9 has announced: CloneAhead drops a drawn event nobody has
/// been warned of and draws no more, so no forecast row can spoil one.
/// </summary>
public sealed partial class Colony
{
    const ulong DrawStorm = 1, DrawFlare = 2, DrawStrike = 3, DrawPerson = 4;

    [NotSaved] bool _sealed;   // a forecast's copy: no event comes in it that has not been announced, and it has no host to ask Earth

    /// <summary>Number k of event n of a kind: uniform in [0, 1), the same whenever it is asked.</summary>
    double Draw(ulong kind, int n, ulong k)
    {
        ulong s = WorldSeed ^ kind << 56;
        Next01(ref s);
        s ^= M.Data.Events.Seed + (ulong)n * 0xD1342543DE82EF95UL + k * 0xAF251AF3B0F025B5UL;
        Next01(ref s);
        return Next01(ref s);
    }

    /// <summary>A copy to run ahead: what the forecast may see. Storms of the event table stay (the first one is part of the start's plan).</summary>
    public Colony CloneAhead()
    {
        var c = new Colony(this, ahead: true) { _sealed = true };
        c.Plan.DropVerdicts();
        if (c.StormSecret) { c._stStartS = c._stStartS[..^1]; c._stPeak = c._stPeak[..^1]; c._stHoldS = c._stHoldS[..^1]; }
        if (M.Data.Events.Flares != null && c.FlareSecret) { c._flStartS = c._flStartS[..^1]; c._flPower = c._flPower[..^1]; }
        return c;
    }

    /// <summary>For the goals: when event id is over (s), or -1 while nobody has been told of it (or its hole is not mended yet).</summary>
    double EventEndOf(string id) => id == "puncture_1" ? _hoFirstS : id == "flare_1" ? (_flStartS.Length > 1 || _flStartS.Length == 1 && !FlareSecret ? FlareEndS(0) : -1) : StormEndOf(id);

    void TroubleOrderTaken(TroubleOrder o)
    {
        double at = _time + Math.Max(0, o.InSols) * M.SolS;
        switch (o.Kind)
        {
            case "storm" when M.Data.Events.StormRepeat != null:
                if (StormSecret) _stStartS = [.. _stStartS[..^1], at]; else AddStorm(at);
                break;
            case "puncture" when M.Data.Events.Strikes is { } sd: Strike(sd); break;
            case "flare" when M.Data.Events.Flares != null:
                if (_flPhase != FlareNone || _flTold) break; // one at a time
                if (FlareSecret) _flStartS = [.. _flStartS[..^1], at]; else AddFlare(at);
                break;
        }
    }
}

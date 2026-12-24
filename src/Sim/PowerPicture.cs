using MarsColony.Data;
using MarsColony.Snapshot;
using MarsColony.Solver;

namespace MarsColony.Sim;

/// <summary>
/// What the Power card reads: who wants how much and what they got, since when a band has gone without, and what a kind would make or lose
/// through a night. The solver has cut already; this only looks. One pass over the demands per picture; per tick one pass over this tick's cuts.
/// </summary>
public sealed partial class Colony
{
    /// <summary>A cut that lets go for less than this is the same cut (s): at its floor the battery flickers.</summary>
    const double CutGapS = 1800;

    // ---- state: per band, since when the battery's floor keeps power from it (NaN: it does not; minus infinity: since before we looked) and when it last did
    [SaveMayLack] double[] _cutSince = Array.Empty<double>();
    [SaveMayLack] double[] _cutLast = Array.Empty<double>();

    void CopyPowerPicture(Colony o) { _cutSince = (double[])o._cutSince.Clone(); _cutLast = (double[])o._cutLast.Clone(); }

    /// <summary>A save from before this was kept: whatever is cut now has been for who knows how long.</summary>
    void PowerPictureUnknown()
    {
        _cutSince = Enumerable.Repeat(double.NegativeInfinity, M.Bands).ToArray();
        _cutLast = Enumerable.Repeat(_time, M.Bands).ToArray();
    }

    void WatchCuts()
    {
        var m = M;
        if (_cutSince.Length != m.Bands) { _cutSince = Enumerable.Repeat(double.NaN, m.Bands).ToArray(); _cutLast = Enumerable.Repeat(double.NegativeInfinity, m.Bands).ToArray(); }
        int cut = 0;
        for (int i = 0; i < _r.CutCount; i++)
        {
            ref readonly var c = ref _r.Cuts[i];
            if (m.NetRes[c.Net] == m.ResPower && m.NetOwner[c.Net] < 0 && (c.Reason == CutReason.BatteryFloor || c.Cause == CutReason.BatteryFloor)) cut |= 1 << c.Band;
        }
        for (int b = 0; b < m.Bands; b++)
        {
            if ((cut & (1 << b)) != 0) { if (double.IsNaN(_cutSince[b])) _cutSince[b] = _time; _cutLast[b] = _time; }
            else if (!double.IsNaN(_cutSince[b]) && _time - _cutLast[b] > CutGapS) _cutSince[b] = double.NaN;
        }
    }

    /// <summary>By band name: the sol its power began to stop at the battery's floor, for the bands without it now; minus infinity where nobody saw it begin.</summary>
    Dictionary<string, double> CutSinceSol()
    {
        var by = new Dictionary<string, double>(StringComparer.Ordinal);
        for (int b = 0; b < _cutSince.Length; b++) if (!double.IsNaN(_cutSince[b])) by[M.Spine.Bands[b]] = _cutSince[b] / M.SolS;
        return by;
    }

    /// <summary>The sun is down: the panels give nothing (a storm's dark day is no night).</summary>
    public bool SunDown => Rates.SunW(M.Data, _time / M.SolS, LocalHour) <= 0;
    public double GenerationW => _genW;

    /// <summary>This tick, on the base's own net: per building what it wanted and what it got (W), its heaters on a line of their own. A machine that
    /// waits for something else than power wants none.</summary>
    public List<PowerDrawSnap> PowerDraws()
    {
        var m = M;
        var list = new List<PowerDrawSnap>();
        if (!_posed) return list;
        var got = new double[m.BuildingCount]; var warm = new double[m.BuildingCount]; var lack = new double[m.BuildingCount]; var cold = new double[m.BuildingCount];
        bool Heater(int d) => m.DKind[d] is 6 or 7;
        for (int d = 0; d < m.DemandCount; d++)
            if (m.NetRes[m.DNet[d]] == m.ResPower && m.NetOwner[m.DNet[d]] < 0) (Heater(d) ? warm : got)[m.DOwner[d]] += _r.Grant[d] / m.Dt;
        for (int i = 0; i < _r.CutCount; i++)
        {
            ref readonly var c = ref _r.Cuts[i];
            if (m.NetRes[c.Net] == m.ResPower && m.NetOwner[c.Net] < 0) (Heater(c.Demand) ? cold : lack)[c.Owner] += Math.Max(0, c.Asked - c.Got) / m.Dt;
        }
        for (int b = 0; b < m.BuildingCount; b++)
        {
            if (got[b] + lack[b] > 1) list.Add(new PowerDrawSnap(m.BId[b], false, got[b] + lack[b], got[b]));
            // a room that went cold asks for everything its heaters have, to catch up: what it wants is what keeps it warm
            if (cold[b] > 0 && m.BVolume[b] is var v and >= 0)
                cold[b] = Math.Clamp(m.VUA[v] * (m.Spine.Heat.ComfortFloorK - Rates.WallsSeeK(_outsideK, m.GroundMeanK, m.VDamp[v])) - _volMachW[v] - _volCrewW[v] - warm[b], 0, cold[b]);
            if (warm[b] + cold[b] > 1) list.Add(new PowerDrawSnap(m.BId[b], true, warm[b] + cold[b], warm[b]));
        }
        return list;
    }

    /// <summary>What the base's own generators make this tick (W), by building; one that stands dark is in it with 0.</summary>
    public List<(string Id, double W)> PowerMade()
    {
        var m = M;
        var list = new List<(string, double)>(m.GBuilding.Length);
        for (int g = 0; g < m.GBuilding.Length; g++) if (m.NetOwner[m.GNet[g]] < 0) list.Add((m.BId[m.GBuilding[g]], _genWBy[g]));
        return list;
    }

    /// <summary>What a new one of each kind makes through a night on average (W): a panel nothing, a turbine by the wind of the night the
    /// forecast looks at (this one while the sun is down, else the next), a storm it runs into with it.</summary>
    Dictionary<string, double> NightMadeW(List<int> darkHours)
    {
        var d = M.Data;
        var w = new Dictionary<string, double>(StringComparer.Ordinal);
        if (darkHours.Count == 0) return w;
        double hour = LocalHour, midnight = SunDown && hour < 12 ? -hour : 24 - hour;   // hours from now
        var wind = darkHours.Select(h => WindMastAt(_time + (midnight + h + 0.5 - (h < 12 ? 0 : 24)) / 24 * M.SolS)).ToList();
        foreach (var def in d.Buildings.Values)
            foreach (var p in def.Parts)
                if (p.Type == PartType.Generator && p.Law != "solar")
                    w[def.Id] = w.GetValueOrDefault(def.Id) + (p.Law == "fission" ? p.Get("rated_kw", 0) * 1000 : wind.Average(v =>
                        Laws.Wind.RotorW(Laws.Wind.AtHeight(v, d.Law("wind_reference_height"), p.Need("hub_height_m"), d.Law("wind_roughness_length")),
                            d.Law("air_density"), p.Need("rotor_radius_m"), p.Need("power_coefficient"), p.Need("cut_in_m_s"), p.Need("rated_m_s"), p.Need("cut_out_m_s"))));
        return w;
    }
}

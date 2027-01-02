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

    /// <summary>Where the power switch of the base stands (spine battery.modes): how far each band may draw the battery down. The solver cuts by it, nothing else does.</summary>
    PowerMode Mode { get { if (_mode == null || _modeVersion != Plan.Version) { _mode = M.Spine.Mode(Plan.PowerMode); _modeVersion = Plan.Version; } return _mode; } }
    [NotSaved] PowerMode? _mode;
    [NotSaved] int _modeVersion = -1;
    public string PowerModeId => Mode.Id;
    /// <summary>The switch lets band b draw on the battery at all.</summary>
    public bool MayDraw(int b) => Mode.Floor[b] < 1;

    /// <summary>A building's own band b where the switch stands now: some kinds stand with industry in one of its places.</summary>
    int BandIn(int building, int b) => b > 0 && b < M.IndustryBand && Mode.Waits.Contains(M.BKind[building]) ? M.IndustryBand : b;

    /// <summary>The share of a battery band b may not draw it under now: its step, and a little over it while it rests there, so a machine does not blink at the step.</summary>
    double BatteryFloor(int n, int b)
    {
        double floor = Mode.Floor[b];
        if (M.NetOwner[n] >= 0) return Math.Min(floor, M.Spine.AloneFloor);
        return floor > 0 && Resting(b) ? Math.Min(1, floor + M.Spine.ResumeOver) : floor;
    }

    /// <summary>What the battery of net n takes of this tick's fresh power before band b gets any (J): as much as it can, while it is under the band's mark (spine battery.charge_first).
    /// A band already resting waits till it is a little over the mark, as at its step.</summary>
    double ChargesFirst(int n, int b)
    {
        double to = ChargesTo(n, b) * _p.StoreCap[n];
        return _p.StoreLevel[n] < to ? Math.Min(_p.StoreIn[n], (to - _p.StoreLevel[n]) / Math.Max(1e-6, _p.EffIn[n])) : 0;
    }

    double ChargesTo(int n, int b)
    {
        double under = Mode.ChargeFirst[b];
        return under <= 0 ? 0 : M.NetOwner[n] >= 0 ? Math.Min(under, M.Spine.AloneFloor) : Resting(b) ? Math.Min(1, under + M.Spine.ResumeOver) : under;
    }

    /// <summary>The battery's floor keeps power from band b, or did a moment ago.</summary>
    bool Resting(int b) => b < _cutSince.Length && !double.IsNaN(_cutSince[b]);

    /// <summary>Per converter: the last tick left it dark at its battery's step. It starts again only once there is power for a good share of what it wants (spine battery.start_share): at dawn and dusk the sun
    /// is enough for it one minute and not the next, and it would switch on and off for an hour. Once running it may slow down as far as its min_load.</summary>
    [NotSaved] bool[] _cDark = Array.Empty<bool>();

    /// <summary>The band converter c asks in this tick: its own (own), or the last one while it only tops up a tank that holds plenty for everyone (spine store_targets spare_fill).
    /// was: the band it asked in last tick, so between the two marks it stays where it is.</summary>
    int FillBand(int c, int own, int was)
    {
        var m = M;
        if (m.NetFillBand == null || own == 0) return own;
        for (int k = 0; k < m.COutCount[c]; k++)
        {
            int n = m.COutNet[m.COutStart[c] + k];
            if (n < 0 || m.NetRes[n] != m.ResO2Tank || m.NetOwner[n] >= 0 || m.O2Spare is not { } t || own >= t.SpareBand || double.IsNaN(m.NetFillBand[n * m.Bands + own])) continue;
            double sol = AliveCount * m.CrewO2 * m.SolS;   // what everyone breathes in a sol
            return _netLevel[n] >= (_posed && was == t.SpareBand ? t.SpareAgainSols : t.SpareOverSols) * sol ? t.SpareBand : own;
        }
        return own;
    }

    void WentDark()
    {
        if (_cDark.Length != M.ConvCount) _cDark = new bool[M.ConvCount]; else Array.Clear(_cDark);
        if (!_posed) return;
        for (int i = 0; i < _r.CutCount; i++)
        {
            ref readonly var c = ref _r.Cuts[i];
            if (M.DConv[c.Demand] is var k and >= 0 && _r.ConvRun[k] <= 0 && (c.Reason == CutReason.BatteryFloor || c.Cause == CutReason.BatteryFloor) && M.NetRes[c.Reason == CutReason.InputShort && c.LimitNet >= 0 ? c.LimitNet : c.Net] == M.ResPower) _cDark[k] = true;
        }
    }

    /// <summary>The battery's step this cut comes from (NaN: from something else), and where its band goes on from there: NaN too while the battery is under the step itself. charges: the share it charges to first, while it does.</summary>
    double StepOf(in Cut c, out double back, out double charges)
    {
        back = charges = double.NaN;
        int n = c.Reason == CutReason.InputShort && c.LimitNet >= 0 ? c.LimitNet : c.Net;
        if (M.NetRes[n] != M.ResPower || M.NetOwner[n] >= 0 || (c.Reason == CutReason.BatteryFloor ? c.Reason : c.Cause) != CutReason.BatteryFloor) return double.NaN;
        double step = Mode.Floor[c.Band];
        if (_p.Free[n] > 0 && ChargesFirst(n, c.Band) > 0) charges = ChargesTo(n, c.Band);
        if (_p.StoreCap[n] > 0 && _p.StoreLevel[n] >= step * _p.StoreCap[n]) back = Math.Min(1, step + M.Spine.ResumeOver);
        return step;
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

    [NotSaved] double _windFor = double.NaN;
    [NotSaved] IReadOnlyDictionary<string, WindSnap> _windKinds = new Dictionary<string, WindSnap>();

    /// <summary>What a kind of turbine makes here, by the same wind the tick blows (Rates.WindMast) and a storm's peak (events.json peak_wind): only the spot's own calm changes it.</summary>
    IReadOnlyDictionary<string, WindSnap> WindKinds()
    {
        if (_windFor == LuckWind) return _windKinds;
        _windFor = LuckWind;
        var d = M.Data;
        double gust = d.Events.Storms.Count > 0 ? d.Events.Storms.Max(s => s.PeakWind) : 1, peak = d.Law("wind_peak_hour");
        var all = new Dictionary<string, WindSnap>(StringComparer.Ordinal);
        foreach (var def in d.Buildings.Values)
        {
            var rotors = def.Parts.Where(p => p.Type == PartType.Generator && p.Law == "wind").ToList();
            if (rotors.Count == 0) continue;
            double W(double hour, double x) => rotors.Sum(p => RotorNowW(p, Rates.WindMast(d, hour) * x));
            double Sol(double x) => Enumerable.Range(0, 96).Average(i => W((i + 0.5) / 4, x)) * M.SolS / 3600;
            all[def.Id] = new WindSnap(peak, W(peak, 1), W(peak + 12, 1), Sol(1), W(peak, gust), W(peak + 12, gust), Sol(gust));
        }
        return _windKinds = all;
    }

    /// <summary>A rotor in so much wind at the mast (m/s), on this spot.</summary>
    double RotorNowW(PartDef p, double mast)
    {
        var d = M.Data;
        return Laws.Wind.RotorW(Laws.Wind.AtHeight(mast, d.Law("wind_reference_height"), p.Need("hub_height_m"), d.Law("wind_roughness_length")),
            d.Law("air_density"), p.Need("rotor_radius_m"), p.Need("power_coefficient"), p.Need("cut_in_m_s"), p.Need("rated_m_s"), p.Need("cut_out_m_s")) * LuckWind;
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
                    w[def.Id] = w.GetValueOrDefault(def.Id) + (p.Law == "fission" ? p.Get("rated_kw", 0) * 1000 : wind.Average(v => RotorNowW(p, v)));
        return w;
    }
}

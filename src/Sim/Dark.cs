using MarsColony.World;

namespace MarsColony.Sim;

/// <summary>
/// A machine people stand at, with no power for it: whoever only fills an open place there helps elsewhere or goes in, and nobody is called to it until it can
/// really run again. Each such seat has a gauge: it fills while the machine is without power (spine battery.dark_leave_h) and empties while it runs or could
/// (dark_back_h). Full, the machine has no people; empty, they are called again. In between nothing changes, so power that comes and goes around the battery's
/// step sends nobody to and fro. A machine that runs slowly on what is being made runs. A place the player gave somebody, an order of the player's, life support,
/// what is only looked after and what a robot runs never ask here.
/// </summary>
public sealed partial class Colony
{
    [SaveMayLack] double[] _oDark = Array.Empty<double>();        // per operate seat: the gauge, 0 has power to 1 has gone without
    [SaveMayLack] bool[] _oNoPower = Array.Empty<bool>();         // and whether it counts as without
    [NotSaved] double[] _bandUse = Array.Empty<double>();         // scratch: power granted on each site's own net, by band (J this tick)

    /// <summary>Its open places' people stay away: it has stood without power, and could not run for a while yet.</summary>
    bool NoPower(int o) => o < _oNoPower.Length && _oNoPower[o];

    void CopyDark(Colony o) { _oDark = (double[])o._oDark.Clone(); _oNoPower = (bool[])o._oNoPower.Clone(); }

    void DarkRelayout(Model old, Model m, int[] bMap)
    {
        var dark = new double[m.OBuilding.Length]; var no = new bool[m.OBuilding.Length];
        for (int o = 0; o < Math.Min(old.OBuilding.Length, _oDark.Length); o++)
            if (bMap[old.OBuilding[o]] is var b and >= 0 && m.BOperate[b] is var n and >= 0) (dark[n], no[n]) = (_oDark[o], NoPower(o));
        (_oDark, _oNoPower) = (dark, no);
    }

    const int DarkLookTicks = 5;

    /// <summary>The apply phase, every few ticks: which machines had power, or could have. One pass over the demands, one over the seats a band.</summary>
    void DarkApply(double dt)
    {
        var m = M;
        int seats = m.OBuilding.Length, sites = m.SiteId.Length;
        if (_oDark.Length != seats || _oNoPower.Length != seats) { _oDark = new double[seats]; _oNoPower = new bool[seats]; }
        if (seats == 0 || _tick % DarkLookTicks != 0) return;
        if (_bandUse.Length != sites * m.Bands) _bandUse = new double[sites * m.Bands]; else Array.Clear(_bandUse);
        for (int d = 0; d < m.DemandCount; d++)
        {
            int n = m.DNet[d];
            if (m.NetRes[n] != m.ResPower || m.NetOwner[n] >= 0) continue;
            _bandUse[m.NetSite[n] * m.Bands + _p.DBand[d]] += _r.Grant[d];
        }
        for (int s = 0; s < sites; s++) for (int b = 1; b < m.Bands; b++) _bandUse[s * m.Bands + b] += _bandUse[s * m.Bands + b - 1];   // what a band leaves over it: its own and all that go before
        for (int band = 1; band < m.Bands; band++)
            for (int o = 0; o < seats; o++)
            {
                if (PlantBand(o) != band) continue;
                if (LookedAfter(o) || RunsAlone(o)) { _oDark[o] = 0; _oNoPower[o] = false; continue; }   // a robot fitted while it stood dark: its visitors must not stay away for good
                if (HasPower(o, band) is not { } has) continue;
                _oDark[o] = Math.Clamp(_oDark[o] + (has ? -dt / m.Spine.DarkBackS : dt / m.Spine.DarkLeaveS) * DarkLookTicks, 0, 1);
                if (_oDark[o] >= 1) _oNoPower[o] = true; else if (_oDark[o] <= 0) _oNoPower[o] = false;
            }
    }

    /// <summary>The player moved a lever or the power switch: a machine that may draw on the battery where it stands now is called back to at once, not after the half hour that is there for power that comes and goes.</summary>
    public void PowerTurned()
    {
        var m = M;
        for (int o = 0; o < _oNoPower.Length && o < m.OBuilding.Length; o++)
        {
            int b = m.OBuilding[o], n = m.SiteNet[m.BSite[b], m.ResPower];
            if (!NoPower(o) || n < 0 || m.OConvStart[o] >= m.OConvEnd[o] || BandIn(b, m.ConvBand[m.OConvStart[o]]) is var own && own < 1) continue;
            double floor = Mode.Floor[Math.Clamp(own + Plan.BumpOf(m.BId[b]), 1, m.Bands - 1)];
            double level = 0; for (int i = 0; i < m.StoreCount; i++) if (m.SNet[i] == n) level += _level[i];   // the net's own sum is the last tick's, and a game just loaded has had none
            if (floor < 1 && level > (floor + m.Spine.ResumeOver) * m.NetCap[n]) { _oDark[o] = 0; _oNoPower[o] = false; }
        }
    }

    /// <summary>Seat o's machine runs, or with people at it would: the battery is over its step (well over it once it has gone without), or what is being made leaves enough
    /// for one of its machines after everything that goes before. Null: power is not what it waits for.</summary>
    bool? HasPower(int o, int band)
    {
        var m = M;
        bool asks = false; double least = double.PositiveInfinity; int net = -1;
        for (int c = m.OConvStart[o]; c < m.OConvEnd[o]; c++)
        {
            if (m.COperate[c] != o || _cFree[c] <= 0) continue;
            if (_r.ConvRun[c] > 0) return true;
            if (!Fed(o, c, band, true)) continue;
            double w = 0;
            for (int i = m.CInStart[c]; i < m.CInStart[c] + m.CInCount[c]; i++) if (m.CInNet[i] is var n and >= 0 && m.NetRes[n] == m.ResPower) { w += m.CInRate[i]; net = n; }
            if (w <= 0) return true;   // hands alone
            asks |= _p.ConvWant[c] > 0;
            least = Math.Min(least, w * Math.Min(1, _cFree[c]));
        }
        if (net < 0 || m.NetOwner[net] >= 0) return null;
        if (asks) return false;
        double step = Mode.Floor[band];
        double over = NoPower(o) && step > 0 ? Math.Min(1, step + m.Spine.ResumeOver) : BatteryFloor(net, band);
        if (_p.StoreCap[net] > 0 && _netLevel[net] > over * _p.StoreCap[net]) return true;
        ref double used = ref _bandUse[m.NetSite[net] * m.Bands + band];
        double need = least * m.Spine.StartShare * m.Dt;
        if (_p.Free[net] - used - _p.Charge[net * m.Bands + band] < need) return false;
        used += need;   // spoken for: the next machine looks at what is left
        return true;
    }
}

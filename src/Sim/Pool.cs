using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// The pool of an ice well (special melt_pool): water kept liquid deep in the ice, so it has to be kept warm. It loses heat to the ice round it all
/// the time (loss_kw); the well's "keeps" converter puts it back, first in line on the well's own grid, and fills it again after a night in the dark.
/// With none for long enough it freezes over, and gives nothing until that much heat has gone in again: a new well starts there, with its first
/// pool to melt. As water is taken the pool sinks into the sheet and the same power brings up less (depth_scale_m).
/// Heat here is a picture of the ice's state, not a store of the energy ledger: what the heater draws is spent, as all a converter draws.
/// Cost: a line of sums per well and tick; nothing with no well.
/// </summary>
public sealed partial class Colony
{
    // ---- state (saved, copied by Clone), per pool (Model.PlBuilding)
    double[] _plHeatJ = Array.Empty<double>();  // heat above freezing solid (J)
    double[] _plTakenKg = Array.Empty<double>(); // water taken up so far
    bool[] _plIce = Array.Empty<bool>();        // frozen (or not melted yet)
    double[] _plRate = Array.Empty<double>();   // water it gives, averaged over about a sol (kg/s): when the next load is ready

    void InitPools()
    {
        int n = M.PlBuilding.Length;
        _plHeatJ = new double[n]; _plTakenKg = new double[n]; _plIce = new bool[n]; _plRate = new double[n];
        Array.Fill(_plIce, true);
    }

    void CopyPools(Colony o) { _plHeatJ = (double[])o._plHeatJ.Clone(); _plTakenKg = (double[])o._plTakenKg.Clone(); _plIce = (bool[])o._plIce.Clone(); _plRate = (double[])o._plRate.Clone(); }

    void RelayoutPools(Model old, Model m)
    {
        double[] heat = _plHeatJ, taken = _plTakenKg, rate = _plRate; bool[] ice = _plIce;
        int n = m.PlBuilding.Length;
        _plHeatJ = new double[n]; _plTakenKg = new double[n]; _plIce = new bool[n]; _plRate = new double[n];
        for (int p = 0; p < n; p++)
        {
            int q = Array.FindIndex(old.PlBuilding, b => old.BId[b] == m.BId[m.PlBuilding[p]]);
            if (q >= 0) (_plHeatJ[p], _plTakenKg[p], _plIce[p], _plRate[p]) = (heat[q], taken[q], ice[q], rate[q]); else _plIce[p] = true;
        }
    }

    /// <summary>How far down into the sheet the water taken has let pool p sink (m).</summary>
    double PoolDepthM(int p) => _plTakenKg[p] / M.PlKgPerM[p];

    /// <summary>What converter c brings up of its full rate for the power it draws: 1 but for a well, whose pool sinks.</summary>
    double Yield(int c) => M.CPool[c] is var p and >= 0 && !M.CKeeps[c] ? 1 / (1 + PoolDepthM(p) / M.PlScaleM[p]) : 1;

    /// <summary>How far pool converter c wants to run: the keeper as far as the pool lacks heat, the pump only from a pool that is liquid.</summary>
    double PoolWant(int c, double dt)
    {
        int p = M.CPool[c];
        if (!M.CKeeps[c]) return _plIce[p] ? 0 : 1;
        return Math.Clamp((M.PlFullJ[p] - _plHeatJ[p] + M.PlLossW[p] * dt) / (M.CInRate[M.CInStart[c]] * dt), 0, 1);
    }

    /// <summary>The apply phase: heat out to the ice, heat in from the keeper; water taken.</summary>
    void PoolStep(double dt)
    {
        var m = M;
        for (int p = 0; p < m.PlBuilding.Length; p++) { _plHeatJ[p] -= m.PlLossW[p] * dt; _plRate[p] *= 1 - dt / m.SolS; }
        for (int k = 0; k < m.PlConv.Length; k++)
        {
            int c = m.PlConv[k], p = m.CPool[c];
            if (m.CKeeps[c]) _plHeatJ[p] += _r.ConvRun[c] * m.CInRate[m.CInStart[c]] * dt;
            else for (int o = m.COutStart[c]; o < m.COutStart[c] + m.COutCount[c]; o++)
            { double kg = _r.ConvRun[c] * m.COutRate[o] * dt * Yield(c); _plTakenKg[p] += kg; _plRate[p] += kg / m.SolS; }
        }
        for (int p = 0; p < m.PlBuilding.Length; p++)
        {
            _plHeatJ[p] = Math.Clamp(_plHeatJ[p], 0, m.PlFullJ[p]);
            if (_plHeatJ[p] <= 0) _plIce[p] = true;
            else if (_plHeatJ[p] >= m.PlFullJ[p] * (1 - 1e-6)) _plIce[p] = false;   // liquid through again
        }
    }

    PoolSnap PoolOf(int p)
    {
        double keep = 0;
        foreach (int c in M.PlConv) if (M.CPool[c] == p && M.CKeeps[c] && _posed) keep = _r.ConvRun[c] * M.CInRate[M.CInStart[c]];
        return new PoolSnap(_plHeatJ[p] / M.PlFullJ[p], _plIce[p], _plTakenKg[p] <= 0, PoolDepthM(p), 1 / (1 + PoolDepthM(p) / M.PlScaleM[p]),
            _plHeatJ[p] / M.PlLossW[p] / 3600, (M.PlFullJ[p] - _plHeatJ[p]) / 3.6e6, keep, M.PlLossW[p]) { KgPerSol = _plRate[p] * M.SolS };
    }
}

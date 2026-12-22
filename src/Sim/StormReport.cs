using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// The storm report (moving day; the old game's siege report): what the colony held as the last dust storm began, what it held as the sky
/// cleared, and the lowest the battery stood between. Two readings and one minimum; nothing in the sim reads them.
/// </summary>
public sealed partial class Colony
{
    static readonly string[] ReportOf = { "o2_bottled", "water_clean", "n2_bottled", "food", "spares" };

    // ---- state (saved)
    double _srFromS = double.NaN, _srToS = double.NaN;   // the storm it is about; no end yet: that storm is on
    double _srLowest = 1;
    double[] _srBefore = Array.Empty<double>(), _srAfter = Array.Empty<double>();   // the battery's share, then the stores of ReportOf (kg)

    void CopyStormReport(Colony o) { _srFromS = o._srFromS; _srToS = o._srToS; _srLowest = o._srLowest; _srBefore = o._srBefore; _srAfter = o._srAfter; } // replaced whole, never written in place

    void StormReportStep(bool was, bool now)
    {
        if (now && !was) { _srFromS = _time; _srToS = double.NaN; _srBefore = ReportNow(); _srAfter = Array.Empty<double>(); _srLowest = _srBefore[0]; }
        else if (now) _srLowest = Math.Min(_srLowest, BatteryFrac());
        else if (was && _srBefore.Length > 0) { _srToS = _time; _srAfter = ReportNow(); }
    }

    double[] ReportNow()
    {
        var x = new double[ReportOf.Length + 1];
        x[0] = BatteryFrac();
        for (int k = 0; k < ReportOf.Length; k++)
            for (int i = 0; i < M.StoreCount; i++) if (M.ResId[M.SRes[i]] == ReportOf[k]) x[k + 1] += _level[i];
        return x;
    }

    StormReportSnap? StormReportSnapshot()
    {
        if (_srAfter.Length == 0) return null;
        var rows = new StormStoreSnap[ReportOf.Length];
        for (int k = 0; k < rows.Length; k++) rows[k] = new StormStoreSnap(ReportOf[k], _srBefore[k + 1], _srAfter[k + 1]);
        int lost = 0;
        for (int i = 0; i < _alive.Length; i++) if (!_alive[i] && _cDiedT[i] >= _srFromS && _cDiedT[i] <= _srToS) lost++;
        return new StormReportSnap(_srFromS / M.SolS, _srToS / M.SolS, _srBefore[0], _srLowest, _srAfter[0], rows, lost);
    }
}

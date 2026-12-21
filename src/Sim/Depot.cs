using MarsColony.Data;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// The orbital supply depot (data/earth.json depot): a small stock Earth parked in orbit before sol 0, never restocked. Mission Support buys
/// one drop capsule of a line at a time (DepotOrder): the price leaves the account at once, the stock falls by one, and the capsule lands on
/// the cargo pad drop_sols later, its crates into the pad's stores through the colony's mass door (Earth.cs LandItem). No allocator: a buy
/// is one order, one capsule, one landing time.
/// </summary>
public sealed partial class Colony
{
    // ---- state (copied by Clone)
    int[] _dpLeft = Array.Empty<int>();          // per depot line (data order): what the depot still holds
    string[] _drItem = Array.Empty<string>();    // drop capsules bought: the catalogue line, when it lands, landed yet, where
    double[] _drLandS = Array.Empty<double>();
    bool[] _drDown = Array.Empty<bool>();
    double[] _drX = Array.Empty<double>(), _drY = Array.Empty<double>();
    string _dpNote = "";                         // the last buy's words, or why it was refused

    void InitDepot()
    {
        _dpLeft = _e.Depot.Select(l => l.Count).ToArray();
    }

    void CopyDepot(Colony o)
    {
        _dpLeft = (int[])o._dpLeft.Clone();
        _drItem = (string[])o._drItem.Clone(); _drLandS = (double[])o._drLandS.Clone(); _drDown = (bool[])o._drDown.Clone();
        _drX = (double[])o._drX.Clone(); _drY = (double[])o._drY.Clone();
        _dpNote = o._dpNote;
    }

    void DepotBuy(DepotOrder o)
    {
        var lines = _e.Depot;
        int at = -1;
        for (int k = 0; k < lines.Count; k++) if (lines[k].Item == o.Item) { at = k; break; }
        if (at < 0) return;
        var line = lines[at];
        var item = _e.Catalogue[line.Item];
        if (line.Item.StartsWith("kit:", StringComparison.Ordinal) && KindLock(line.Item[4..], placing: false) is { } lk)
        { _dpNote = $"{item.Label}: waits for the tech map"; return; }
        if (_dpLeft.Length != lines.Count) _dpLeft = Grow(_dpLeft, lines.Count - _dpLeft.Length, 0); // data grew since the save
        if (_dpLeft[at] <= 0) { _dpNote = $"The depot has no {item.Label.ToLowerInvariant()} left"; return; }
        int n = MsNet;
        if (n < 0 || NetLevelNow(n) < line.Price - 1e-9) { _dpNote = $"{item.Label}: {line.Price:0} MS, the account holds {(n < 0 ? 0 : NetLevelNow(n)):0}"; return; }
        TakeFromNet(n, line.Price); _msOut += line.Price;
        _dpLeft[at]--;
        // the capsule comes down beside the pad, a few metres apart from the last ones
        var m = M;
        int pad = m.SitePad[0] >= 0 ? m.SitePad[0] : m.SiteHome[0];
        int k0 = _drItem.Length;
        double px = pad >= 0 ? m.BX[pad] : 0, py = pad >= 0 ? m.BY[pad] : 0;
        _drItem = Grow(_drItem, 1, line.Item); _drLandS = Grow(_drLandS, 1, _time + _e.DepotDropS); _drDown = Grow(_drDown, 1, false);
        _drX = Grow(_drX, 1, px - 6 - (k0 % 3) * 2.5); _drY = Grow(_drY, 1, py + 3 + (k0 / 3 % 3) * 2.5);
        _dpNote = $"{item.Label} bought for {line.Price:0} MS: its capsule lands on the pad sol {(_time + _e.DepotDropS) / m.SolS:0.0}";
    }

    /// <summary>The apply phase: capsules whose time has come land their crates on the pad.</summary>
    void DepotStep(double t)
    {
        for (int k = 0; k < _drItem.Length; k++)
        {
            if (_drDown[k] || t < _drLandS[k]) continue;
            _drDown[k] = true;
            LandItem(_drItem[k], 1, 0);
        }
    }

    /// <summary>The snapshot's depot: each line with what is left and its price, and every capsule bought (in flight or down).</summary>
    (IReadOnlyList<DepotSnap> Lines, IReadOnlyList<DropSnap> Drops) DepotSnapshot()
    {
        var e = _e;
        var lines = new List<DepotSnap>(e.Depot.Count);
        for (int k = 0; k < e.Depot.Count; k++)
        {
            var l = e.Depot[k];
            var it = e.Catalogue[l.Item];
            lines.Add(new DepotSnap(l.Item, it.Label, k < _dpLeft.Length ? _dpLeft[k] : l.Count, l.Count, l.Price, it.Kg, it.Resource));
        }
        var drops = new List<DropSnap>(_drItem.Length);
        for (int k = 0; k < _drItem.Length; k++)
            drops.Add(new DropSnap(_drItem[k], e.Catalogue[_drItem[k]].Label, _drLandS[k] / M.SolS, _drDown[k], _drX[k], _drY[k]));
        return (lines, drops);
    }
}

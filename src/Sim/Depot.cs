using MarsColony.Data;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// The orbital supply depot (data/earth.json depot): a small stock Earth parked in orbit before sol 0, topped up by each ship
/// that comes (DepotRestock). Mission Support buys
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
        { _dpNote = $"{item.Label}: {(lk.NeedsResearch ? "Earth sends it only once it is researched" : "waits for the tech map")}"; return; }
        if (LinkDown) { _dpNote = $"{item.Label}: Earth cannot hear us, no order gets through"; return; }
        DepotFit();
        if (_dpLeft[at] <= 0) { _dpNote = $"The depot has no {item.Label.ToLowerInvariant()} left"; return; }
        int n = MsNet;
        if (n < 0 || NetLevelNow(n) < line.Price - 1e-9) { _dpNote = $"{item.Label}: {Money(line.Price)}, the account holds {Money(n < 0 ? 0 : NetLevelNow(n))}"; return; }
        TakeFromNet(n, line.Price); _msOut += line.Price;
        _dpLeft[at]--;
        // the capsule comes down beside the pad, a few metres apart from the last ones
        var m = M;
        int pad = m.SitePad[0] >= 0 ? m.SitePad[0] : m.SiteHome[0];
        int k0 = _drItem.Length;
        double px = pad >= 0 ? m.BX[pad] : 0, py = pad >= 0 ? m.BY[pad] : 0;
        _drItem = Grow(_drItem, 1, line.Item); _drLandS = Grow(_drLandS, 1, _time + _e.DepotDropS); _drDown = Grow(_drDown, 1, false);
        _drX = Grow(_drX, 1, px - 6 - (k0 % 3) * 2.5); _drY = Grow(_drY, 1, py + 3 + (k0 / 3 % 3) * 2.5);
        _dpNote = $"{item.Label} bought for {Money(line.Price)}: its capsule lands on the pad sol {(_time + _e.DepotDropS) / m.SolS:0.0}";
    }

    /// <summary>Until when (s) drop k can be taken back: it was bought its whole way before it lands.</summary>
    double BackUntilS(int k) => _drLandS[k] - _e.DepotDropS + _e.TakeBackS;

    /// <summary>Its capsule never left the depot. Those bought after it land later, so nothing already falling changes its place in the list.</summary>
    void DepotBack(DepotBackOrder o)
    {
        int k = Array.LastIndexOf(_drItem, o.Item), at = -1;
        for (int l = 0; l < _e.Depot.Count; l++) if (_e.Depot[l].Item == o.Item) at = l;
        if (k < 0 || at < 0 || _drDown[k] || _time > BackUntilS(k) || LinkDown) return;
        PayIn(_e.Depot[at].Price);
        DepotFit();
        _dpLeft[at]++;
        _drItem = Without(_drItem, k); _drLandS = Without(_drLandS, k); _drDown = Without(_drDown, k); _drX = Without(_drX, k); _drY = Without(_drY, k);
        _dpNote = "";
        static T[] Without<T>(T[] a, int k) => a.Where((_, i) => i != k).ToArray();
    }

    /// <summary>Data grew since the save: the new lines start empty.</summary>
    void DepotFit() { if (_dpLeft.Length < _e.Depot.Count) _dpLeft = Grow(_dpLeft, _e.Depot.Count - _dpLeft.Length, 0); }

    string Money(double ms) => EarthSnap.Written(M.Data.Resources[_e.MsResource].Unit, ms);

    /// <summary>A ship came by (its place in its window): what it leaves at the depot (earth.json depot.restock).</summary>
    void DepotRestock(int wave)
    {
        DepotFit();
        for (int k = 0; k < _e.Depot.Count; k++) if (wave < _e.Depot[k].PerShip.Count) _dpLeft[k] += _e.Depot[k].PerShip[wave];
    }

    /// <summary>The next ship on its way that leaves some of this line at the depot: when (sols) and how many, or (-1, 0).</summary>
    (double Sol, int Count) DepotNext(DepotLine l)
    {
        int best = -1;
        for (int s = 0; s < _shState.Length; s++)
            if (_shState[s] != ShipDown && !_shCargoDown[s] && _shWave[s] < l.PerShip.Count && l.PerShip[_shWave[s]] > 0 && (best < 0 || _shLandS[s] < _shLandS[best])) best = s;
        return best < 0 ? (-1, 0) : (_shLandS[best] / M.SolS, l.PerShip[_shWave[best]]);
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
            var next = DepotNext(l);
            lines.Add(new DepotSnap(l.Item, it.Label, k < _dpLeft.Length ? _dpLeft[k] : 0, l.Price, it.Kg, it.Resource) { NextSol = next.Sol, NextCount = next.Count });
        }
        var drops = new List<DropSnap>(_drItem.Length);
        for (int k = 0; k < _drItem.Length; k++)
            drops.Add(new DropSnap(_drItem[k], e.Catalogue[_drItem[k]].Label, _drLandS[k] / M.SolS, _drDown[k], _drX[k], _drY[k]) { BackUntilSol = !_drDown[k] && _time <= BackUntilS(k) ? BackUntilS(k) / M.SolS : -1 });
        return (lines, drops);
    }
}

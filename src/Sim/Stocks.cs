using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>The items with a stock level on one layout: which stores hold them, who makes them and what goes into them. A pure function of the layout.</summary>
internal sealed class StockMap
{
    public readonly int[] Res;            // the items (resource ids), in spine.json's make_first order, any others after them
    public readonly KeepRule[] Rule;
    public readonly int First;            // the first so many of them are in make_first: somebody goes and makes them when they run low
    public readonly int[] OfNet;          // [net] which item a base's own store net holds, -1 none
    public readonly int[,] Net;           // [item, site] its net there, -1 where nothing holds it
    public readonly int[,][] Makers;      // [item, site] the operate seats that make it, the fastest first
    /// <summary>What sites are built of that has no stock level but is dug or made here (regolith): its net, and the operate seats that make it, the fastest first.</summary>
    public readonly SortedDictionary<int, int[]> Raw = new();
    /// <summary>What goes into them: a net of Made is made from the item Of, PerKg of it a kg; BatchKg: what has to lie there before crew go to that plant.</summary>
    public readonly (int Made, int Of, double PerKg, double BatchKg)[] Feeds;

    public StockMap(Model m)
    {
        var spine = m.Spine;
        var order = spine.MakeFirst.Concat(spine.StoreTargets.Where(t => t.Value.Keep != null).Select(t => t.Key).Where(k => !spine.MakeFirst.Contains(k))).ToArray();
        First = spine.MakeFirst.Count;
        Res = order.Select(r => Array.IndexOf(m.ResId, r)).ToArray();
        Rule = order.Select(r => spine.StoreTargets[r].Keep!).ToArray();
        int sites = m.SiteId.Length;
        OfNet = Enumerable.Repeat(-1, m.NetCount).ToArray();
        Net = new int[Res.Length, sites];
        Makers = new int[Res.Length, sites][];
        for (int q = 0; q < Res.Length; q++)
            for (int s = 0; s < sites; s++)
            {
                int n = Res[q] >= 0 ? m.SiteNet[s, Res[q]] : -1;
                if (n >= 0 && m.NetStoreStart[n + 1] == m.NetStoreStart[n]) n = -1;
                Net[q, s] = n;
                if (n >= 0) OfNet[n] = q;
                var makers = new List<(int O, double Rate)>();
                if (n >= 0)
                    for (int k = m.SiteOpStart[s]; k < m.SiteOpStart[s + 1]; k++)
                        if (m.SiteOpList[k] is var o && MadeAt(m, o, n) is var rate and > 0) makers.Add((o, rate));
                Makers[q, s] = makers.OrderByDescending(x => x.Rate).Select(x => x.O).ToArray();
            }
        for (int k = 0; k < m.MatCount; k++)
        {
            if (m.MNet[k] is not (var n and >= 0) || m.MIsKit[k] || m.MAir[k] >= 0 || OfNet[n] >= 0 || Raw.ContainsKey(n)) continue;
            int s = m.WSite[m.MWork[k]];
            var makers = new List<(int O, double Rate)>();
            for (int e = m.SiteOpStart[s]; e < m.SiteOpStart[s + 1]; e++) if (m.SiteOpList[e] is var o && MadeAt(m, o, n) is var rate and > 0) makers.Add((o, rate));
            if (makers.Count > 0) Raw[n] = makers.OrderByDescending(x => x.Rate).Select(x => x.O).ToArray();
        }
        var feeds = new Dictionary<(int, int), (double PerKg, double BatchKg)>();
        for (int c = 0; c < m.ConvCount; c++)
        {
            if (m.CPastLevel[c]) continue;
            for (int x = m.COutStart[c]; x < m.COutStart[c] + m.COutCount[c]; x++)
            {
                if (m.COutNet[x] is not (var made and >= 0) || OfNet[made] < 0) continue;
                for (int i = m.CInStart[c]; i < m.CInStart[c] + m.CInCount[c]; i++)
                    if (m.CInNet[i] is var of and >= 0 && OfNet[of] >= 0)
                    {
                        var had = feeds.GetValueOrDefault((made, of));
                        feeds[(made, of)] = (Math.Max(had.PerKg, m.CInRate[i] / m.COutRate[x]), Math.Max(had.BatchKg, m.CInRate[i] * m.ResBatchS[m.NetRes[of]]));
                    }
            }
        }
        Feeds = feeds.Select(f => (f.Key.Item1, f.Key.Item2, f.Value.PerKg, f.Value.BatchKg)).ToArray();
    }

    /// <summary>How fast the plant at seat o makes what net n holds (kg/s).</summary>
    static double MadeAt(Model m, int o, int n)
    {
        double rate = 0;
        for (int c = m.OConvStart[o]; c < m.OConvEnd[o]; c++)
            if (m.COperate[c] == o && !m.CPastLevel[c])
                for (int x = m.COutStart[c]; x < m.COutStart[c] + m.COutCount[c]; x++) if (m.COutNet[x] == n) rate += m.COutRate[x];
        return rate;
    }
}

/// <summary>
/// Stock levels (Ivo, 2026-12-27): one number an item for the whole colony, on the card of every building that makes it. The level is the player's (KeepOrder, in the
/// plan) or, until they set one, what spine.json store_targets keep gives a crew this size. A plant makes an item up to its level, and past it only what
/// building sites still lack; what it is made of is made on top of that one's own level for as long as the item is short, so nothing piles up that nobody
/// asked for. Making something for the shelf leaves what sites wait for alone. Who goes to make it: PickMaker (Industry.cs).
/// </summary>
public sealed partial class Colony
{
    [NotSaved] double[] _stockTo = Array.Empty<double>();   // per net, this tick: makers run until it holds this much; NaN: no such item
    [NotSaved] double[] _stockLack = Array.Empty<double>(); // per net, this tick: what the sites still want of it

    void StockScratch(Model m)
    {
        _stockTo = new double[m.NetCount]; _stockLack = new double[m.NetCount];
        Array.Fill(_stockTo, double.NaN);
        _firstRank = Array.Empty<int>();
    }

    [NotSaved] int[] _firstRank = Array.Empty<int>();       // [item] its place among those the player wants made first (0: before all), int.MaxValue: not one; empty: there are none

    bool IsFirst(int n) => _firstRank.Length > 0 && M.Stocks.OfNet[n] is var q and >= 0 && _firstRank[q] < int.MaxValue;

    /// <summary>What converter c, which makes net n's item, stands back for: another item of the same plant the player wants first, short of its level and with something to make it of. -1: nothing.</summary>
    int FirstAt(int c, int n)
    {
        var m = M;
        int o = m.COperate[c];
        if (o < 0 || m.CPastLevel[c]) return -1;
        int rank = m.Stocks.OfNet[n] is var q and >= 0 ? _firstRank[q] : int.MaxValue;
        for (int e = m.OConvStart[o]; e < m.OConvEnd[o]; e++)
        {
            if (e == c || m.COperate[e] != o || m.CPastLevel[e]) continue;
            for (int x = m.COutStart[e]; x < m.COutStart[e] + m.COutCount[e]; x++)
                if (m.COutNet[x] is var other and >= 0 && other != n && m.Stocks.OfNet[other] is var p and >= 0 && _firstRank[p] < rank && _netLevel[other] < _stockTo[other] - KitEps && Fed(e)) return other;
        }
        return -1;
    }

    /// <summary>There is a tick's work at least of every input of converter e in store.</summary>
    bool Fed(int e)
    {
        var m = M;
        for (int i = m.CInStart[e]; i < m.CInStart[e] + m.CInCount[e]; i++)
            if (m.CInNet[i] is var n and >= 0 && m.NetRes[n] != m.ResPower && _netLevel[n] < m.CInRate[i] * m.Dt) return false;
        return true;
    }

    /// <summary>The level of item q at a site (kg): the player's, else the colony's own; never more than its stores hold.</summary>
    double KeepKg(int q, int site)
    {
        var m = M;
        double set = Plan.KeepOf(m.ResId[m.Stocks.Res[q]]);
        return Math.Min(double.IsNaN(set) ? m.Stocks.Rule[q].For(_siteAlive[site]) + StormMore(q) : set, m.NetCap[m.Stocks.Net[q, site]]);
    }

    /// <summary>The player wants the workshop lit through the storm (its lever is up, or the power switch is on Push): it goes on past its usual level, or its full rack leaves everybody standing about in the light they chose (SKELETON 18f).</summary>
    double StormMore(int q) => CD.Goal is { } g && _insolation < 0.97 && M.ResId[M.Stocks.Res[q]] == g.Good && (Mode.More || WantedUp(g.Maker)) ? CD.StormMoreKg : 0;
    bool WantedUp(string kind) { for (int b = 0; b < M.BuildingCount; b++) if (M.BKind[b] == kind && Plan.BumpOf(M.BId[b]) < 0) return true; return false; }

    /// <summary>The pose phase, before the converters say what they want: what each level asks for now.</summary>
    void PoseStocks()
    {
        var m = M; var map = m.Stocks;
        if (map.Res.Length == 0) return;
        Array.Clear(_stockLack);
        if (Plan.MakeFirst.Count == 0) _firstRank = Array.Empty<int>();
        else
        {
            if (_firstRank.Length != map.Res.Length) _firstRank = new int[map.Res.Length];
            for (int q = 0; q < map.Res.Length; q++)
            {
                _firstRank[q] = int.MaxValue;
                for (int i = 0; i < Plan.MakeFirst.Count; i++) if (Plan.MakeFirst[i] == m.ResId[map.Res[q]]) _firstRank[q] = i;
            }
        }
        for (int k = 0; k < m.MatCount; k++)
            if (m.MNet[k] is var n and >= 0 && map.OfNet[n] >= 0 && !m.MIsKit[k] && !m.WDown[m.MWork[k]]) _stockLack[n] += MatRoom(k);
        for (int q = 0; q < map.Res.Length; q++)
            for (int s = 0; s < m.SiteId.Length; s++)
                if (map.Net[q, s] is var n and >= 0) _stockTo[n] = KeepKg(q, s) + _stockLack[n];
        // what a short item is made of: enough of it for the rest, and for the shop to be worth the walk
        foreach (var (made, of, perKg, batch) in map.Feeds)
            if (_stockTo[made] - _netLevel[made] is var shortBy and > KitEps) _stockTo[of] += shortBy * perKg + batch;
        for (int q = 0; q < map.Res.Length; q++)
            for (int s = 0; s < m.SiteId.Length; s++)
                if (map.Net[q, s] is var n and >= 0) _stockTo[n] = Math.Min(_stockTo[n], m.NetCap[n]);
    }

    /// <summary>Sites want more of what net n holds than there is.</summary>
    bool SitesShort(int n) => _stockLack[n] > _netLevel[n] + KitEps;

    /// <summary>How much of its input on net n converter c leaves there (kg): what a drain target keeps, or of an item people make what the building sites wait for;
    /// nothing, if sites wait for what c makes, or c makes an item under the mark sites leave in store (spares under sites_leave_kg: a colony that cannot mend its
    /// scrubber needs no buildings). NaN: it takes what there is.</summary>
    double KeptBack(int c, int n)
    {
        var m = M;
        if (m.Stocks.OfNet[n] < 0) return m.NetDrainKg[n];
        if (_stockLack[n] <= KitEps) return double.NaN;
        for (int x = m.COutStart[c]; x < m.COutStart[c] + m.COutCount[c]; x++)
            if (m.COutNet[x] is var o and >= 0 && m.Stocks.OfNet[o] >= 0 && (SitesShort(o) || m.ResSitesLeaveKg[m.NetRes[o]] is var low and > 0 && _netLevel[o] < Mark(o, low))) return double.NaN;
        return _stockLack[n];
    }

    /// <summary>A mark on another item's stock (spares before parts): under a level set lower than the mark it is reached a little under that level, or it would hold for ever.</summary>
    double Mark(int n, double kg) => M.Stocks.OfNet[n] is var q and >= 0 ? Math.Min(kg, M.Spine.WaitsNear * KeepKg(q, M.NetSite[n])) : kg;

    /// <summary>The levels as the cards show them, the first site's: the one the player builds.</summary>
    IReadOnlyList<StockSnap> StockSnapshot()
    {
        var m = M; var map = m.Stocks;
        var list = new List<StockSnap>();
        for (int q = 0; q < map.Res.Length; q++)
        {
            if (map.Net[q, 0] is not (var n and >= 0)) continue;
            string id = m.ResId[map.Res[q]];
            double lack = 0;
            for (int k = 0; k < m.MatCount; k++) if (m.MNet[k] == n && !m.MIsKit[k] && !m.WDown[m.MWork[k]]) lack += MatRoom(k);
            double keep = KeepKg(q, 0);
            list.Add(new StockSnap(id, NetLevelNow(n), keep, !double.IsNaN(Plan.KeepOf(id)), m.NetCap[n], lack)
            {
                First = Plan.MakeFirst.Contains(id), EverMade = WasMade(id), Up = Math.Min(map.Rule[q].Step(keep, true), m.NetCap[n]), Down = map.Rule[q].Step(keep, false), Least = map.Rule[q].LeastKg, PieceKg = map.Rule[q].PieceKg,
            });
        }
        return list;
    }
}

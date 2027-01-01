using MarsColony.Data;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// A machine moved (MoveOrder; Ivo, 1 Jan 2027: a cancelled move left him with no digger). It is a site at the new spot and the old machine coming down for its crate, and the two know each
/// other by a mark (_tMade, "move:SITE:OLD"): the site called off while the old one is still coming down, and that one stands again; the packing up called off, and the site goes too. A site
/// whose crates are not there yet can go to another spot, and the move goes on.
/// A crate its site no longer wants comes off the trailer wherever the rover stands at home, by night and in a storm too (CratesOff), so none waits there for a day without one.
/// </summary>
public sealed partial class Colony
{
    const string MoveMark = "move:";

    /// <summary>The other half of a move: the machine coming down for this site, or the site it comes down for. Null: none.</summary>
    string? MovedFrom(string site) => Half(site, 1, 2);
    string? MovedTo(string old) => Half(old, 2, 1);
    string? Half(string id, int at, int other)
    {
        foreach (var x in _tMade) if (x.StartsWith(MoveMark, StringComparison.Ordinal) && x.Split(':') is { Length: 3 } p && p[at] == id) return p[other];
        return null;
    }

    void Unmark(string site) => _tMade = [.. _tMade.Where(x => !x.StartsWith(MoveMark + site + ":", StringComparison.Ordinal))];

    /// <summary>A mark is done with once its site stands or is gone.</summary>
    void MarkMove(string site, string old, List<LayoutEntry> layout)
        => _tMade = [.. _tMade.Where(x => !x.StartsWith(MoveMark, StringComparison.Ordinal) || x.Split(':') is { Length: 3 } p && p[1] != site && layout.Any(e => e.Id == p[1] && e.State == LayoutEntry.UnderWay)), $"{MoveMark}{site}:{old}"];

    /// <summary>Its crates are not there yet, so it can still go elsewhere (what was levelled is left behind).</summary>
    bool CanResite(int b)
    {
        var m = M; int w = m.BWork[b];
        if (w < 0 || m.WDown[w] || m.BState[b] != LayoutEntry.UnderWay) return false;
        for (int k = m.WMatStart[w]; k < m.WMatEnd[w]; k++) if (_mHave[k] > 1) return false;
        return true;
    }

    [NotSaved] readonly List<(int Vehicle, string To)> _turned = new();   // rovers on their way to a site that went to another spot, this tick

    void MoveTaken(MoveOrder o, List<LayoutEntry> layout, ref List<string>? rooms)
    {
        int at = layout.FindIndex(e => e.Id == o.BuildingId);
        if (at < 0) return;
        var was = layout[at]; int b = Array.IndexOf(M.BId, was.Id), n = layout.Count;
        if (was.State == LayoutEntry.UnderWay)   // the site of a move: to another spot
        {
            if (b < 0 || !CanResite(b) || MovedFrom(was.Id) is not { } old) return;
            layout.RemoveAt(at);
            BuildOrder(new PlaceOrder(o.Kind, o.X, o.Y, o.Rot), layout, ref rooms);
            if (layout.Count < n) { layout.Insert(at, was); return; }
            ReturnKit(b);
            for (int v = 0; v < VehicleCount; v++)
                if (_vHaulTo[v] == was.Id) { _vHaulTo[v] = layout[^1].Id; if (_vHaul[v] is HaulKitOut or HaulUnload or HaulSite) _turned.Add((v, layout[^1].Id)); }
            Unmark(was.Id); MarkMove(layout[^1].Id, old, layout);
            return;
        }
        if (was.State != LayoutEntry.Standing || b < 0 || WhyStays(b) != DismantleWhy.Ok || M.BIndoor[b]) return;
        BuildOrder(new PlaceOrder(o.Kind, o.X, o.Y, o.Rot), layout, ref rooms);
        if (layout.Count == n) return;
        string site = layout[^1].Id;
        BuildOrder(new DismantleOrder(was.Id, false), layout, ref rooms);
        MarkMove(site, was.Id, layout);
    }

    /// <summary>One half of a move was called off: the other goes with it.</summary>
    void CancelTaken(CancelOrder c, List<LayoutEntry> layout, ref List<string>? rooms)
    {
        string? old = MovedFrom(c.BuildingId), site = MovedTo(c.BuildingId);
        bool Is(string? id, byte state) => id != null && layout.Any(e => e.Id == id && e.State == state);
        BuildOrder(c, layout, ref rooms);
        if (Is(old, LayoutEntry.ComingDown)) BuildOrder(new CancelOrder(old!), layout, ref rooms);
        if (Is(site, LayoutEntry.UnderWay)) BuildOrder(new CancelOrder(site!), layout, ref rooms);
        if (old != null) Unmark(c.BuildingId);
        if (site != null) Unmark(site);
    }

    /// <summary>The layout is as it is now: a rover that was on its way to the old spot drives on to the new one from where it is.</summary>
    void TurnRovers()
    {
        foreach (var (v, to) in _turned)
            if (_vTrip[v] == TripHaul && _vHaulTo[v] == to) { _vHaul[v] = HaulKitOut; _vHaulT[v] = _time; if (_vAboard[v]) StartLeg(v, _time); }
        _turned.Clear();
    }

    /// <summary>A rover at home with a crate no site wants any more: the crew lift it off where it stands, at the pace they unload at, in any weather.</summary>
    void CratesOff()
    {
        var m = M; int nr = m.ResId.Length;
        for (int v = 0; v < VehicleCount; v++)
        {
            if (KindOf(v).Cargo is not { } cargo || !IdleAtHome(v) || CargoKg(v) <= 1e-6) continue;
            double left = cargo.Need("unload_kg_h") / 3600 * m.Dt;
            for (int r = 0; r < nr && left > 0; r++)
            {
                double kg = _vCargo[v * nr + r];
                if (kg <= 1e-9 || !m.Data.Resources[m.ResId[r]].IsKit || Wanted(v, r)) continue;
                double put = Math.Min(Math.Min(kg, left), TipRoom(m.SiteNet[_vSite[v], r]));
                if (put <= 0) continue;
                PutInNetByRoom(m.SiteNet[_vSite[v], r], put);
                _vCargo[v * nr + r] -= put; _haulTippedKg += put; left -= put;
            }
        }
        bool Wanted(int v, int r)
        {
            foreach (int b in m.RideList)
                if (m.BWork[b] is var w and >= 0 && !m.WDown[w]) for (int k = m.WMatStart[w]; k < m.WMatEnd[w]; k++) if (m.MRes[k] == r && MatRoom(k) > KitEps) return true;
            return false;
        }
    }
}

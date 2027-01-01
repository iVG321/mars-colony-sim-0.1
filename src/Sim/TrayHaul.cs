using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// SKELETON 18c: far loads by rover (data/carry.json rover). What a machine wants in its tray and what lies farther off than tray_from_m goes on the haul
/// rover with a driver, by the half tonne instead of by the cart: one ride instead of six walks. It is a haul like any other (Haul.cs), but what is aboard
/// stays in the colony's books, as a cart's load does. Near loads stay with people. A far one waits for the rover; on foot only when none can go and the water runs low (OnFoot).
/// </summary>
public sealed partial class Colony
{
    [SaveMayLack] int[] _vTRes = Array.Empty<int>();        // per vehicle: the solid it hauls for a tray, plus one; 0 none
    [SaveMayLack] double[] _vTKg = Array.Empty<double>();   // kg of it aboard

    void CopyTrayHaul(Colony o) { _vTRes = (int[])o._vTRes.Clone(); _vTKg = (double[])o._vTKg.Clone(); }

    bool TrayTrip(int v) => v < _vTRes.Length && _vTRes[v] > 0;
    double TrayAboard(int v) => v < _vTKg.Length ? _vTKg[v] : 0;

    bool FarHaul(int a, int b) => CD.RideFromM > 0 && a >= 0 && b >= 0 && (M.BX[a] - M.BX[b]) * (M.BX[a] - M.BX[b]) + (M.BY[a] - M.BY[b]) * (M.BY[a] - M.BY[b]) >= CD.RideFromM * CD.RideFromM;

    bool TrayRover(int v) => KindOf(v).Seat != null && KindOf(v).Cargo != null;

    bool Charging(int v)
    {
        for (int k = 0; k < M.DkBuilding.Length; k++) if (OnDock(k) == v) return _r.Grant[M.DkDemand[k]] > 0;
        return false;
    }

    /// <summary>May somebody walk a far load of r now, and why (NoRover)? Ice only while the water runs low and no rover can go. Anything else only where there is no rover to wait for. 0: no.</summary>
    byte OnFoot(int site, int r)
    {
        byte why = NoRover(site, true);
        return why != 0 && (M.ResId[r] == "ice" ? CleanWaterKg() < CD.WalkWaterSols * AliveCount * M.CrewWater * M.SolS : why == 4) ? why : (byte)0;
    }

    /// <summary>Idle rovers at home by day: the emptiest tray whose load lies far off.</summary>
    void TrayWants(double tEnd)
    {
        int nv = VehicleCount; var m = M;
        if (_vTRes.Length != nv) { Array.Resize(ref _vTRes, nv); Array.Resize(ref _vTKg, nv); }
        for (int v = 0; v < nv; v++)
            if (_vTRes[v] > 0 && (_vTrip[v] != TripHaul || _vHaul[v] is not (HaulOut or HaulLoad or HaulDrop or HaulTip))) { _vTRes[v] = 0; _vTKg[v] = 0; }   // it gave up: the load lies loose again
        if (!CD.On || CD.RideFromM <= 0 || StormHold || _tripsHold || _trKey.Length == 0 || IsNight(LocalHourAt(tEnd))) return;
        for (int v = 0; v < nv; v++)
        {
            if (!TrayRover(v) || !IdleAtHome(v) || LateBlocked(v, tEnd) || CargoKg(v) > 1) continue;
            var def = KindOf(v); var cargo = def.Cargo!;
            double best = double.MaxValue, bestKg = 0; int bFrom = -1, bTo = -1, bRes = -1;
            for (int t = 0; t < _trKey.Length; t++)
            {
                int n = _trN[t], b = _trB[t], r = m.NetRes[n];
                if (!_trIn[t] || m.BSite[b] != _vSite[v] || Holed(b) || _bOff[b] || m.BState[b] != LayoutEntry.Standing) continue;
                double here = _trKg[t] + Coming(b, r, true), room = _trCap[t] - here;
                double least = !RunsDry(t, here) ? CD.TrayLeastKg : m.ResId[r] == "ice" && CleanWaterKg() < CD.WalkWaterSols * AliveCount * m.CrewWater * m.SolS ? CD.ArmKg : Math.Min(CD.TrayUrgentKg, 0.5 * _trCap[t]);
                if (room < least || here / _trCap[t] >= best) continue;
                int from = SourceOf(n, b, least);
                if (from < 0 || !FarHaul(from, b)) continue;
                best = here / _trCap[t]; bestKg = Math.Min(Math.Min(room, LiesAt(from, n)), cargo.Need("capacity_kg")); (bFrom, bTo, bRes) = (from, b, r);
            }
            if (bFrom < 0) (bFrom, bTo, bRes, bestKg) = SiteLoad(v);   // the machines have what they want: then a building site whose dirt or sand lies far off
            if (bFrom < 0) (bFrom, bTo, bRes, bestKg) = Empties(v);
            if (bFrom < 0) continue;
            var (fx, fy) = HaulSpot(v, bFrom); var (tx, ty) = HaulSpot(v, bTo);
            var car = CarFor(v);
            double d = HomeM(v, fx, fy) + HomeM(v, tx, ty) + Math.Sqrt((fx - tx) * (fx - tx) + (fy - ty) * (fy - ty)) * VR.Need("home_detour");
            if (_vCharge[v] - VR.Need("reserve_frac") * BatteryJ(def) < 1.3 * d * car.FlatJPerM / Eta(def)) { Waits(v, WaitCharge, bFrom); continue; }
            if (d / car.Speed + bestKg * 3600 * (1 / cargo.Need("load_kg_h") + 1 / cargo.Need("unload_kg_h")) > ToDarkS(tEnd)) { Waits(v, WaitDark, bFrom); continue; }
            _vTRes[v] = bRes + 1; _vTKg[v] = 0;
            _vTrip[v] = TripHaul; _vHaul[v] = HaulOut; _vHaulFrom[v] = m.BId[bFrom]; _vHaulTo[v] = m.BId[bTo]; _vHaulT[v] = tEnd; _vWhy[v] = 0;
        }
    }

    /// <summary>Out there with its driver: loading from the tray (or the heap) it came for, or tipping into the one that wants it.</summary>
    void TrayHaulStep(int v, double tEnd)
    {
        var m = M; int r = _vTRes[v] - 1, n = m.SiteNet[_vSite[v], r], from = B(_vHaulFrom[v]), to = B(_vHaulTo[v]);
        var cargo = KindOf(v).Cargo!;
        void Done() { _vTRes[v] = 0; _vTKg[v] = 0; EndHaul(v, tEnd); }
        if (from < 0 || to < 0 || n < 0) { Done(); return; }
        int tray = -1;
        for (int q = 0; q < _trKey.Length; q++) if (_trIn[q] && _trB[q] == to && _trN[q] == n) tray = q;
        bool site = tray < 0 && m.BWork[to] >= 0;
        bool heap = tray < 0 && !site && LoosePlace(n) == to;
        if (tray < 0 && !site && !heap) { Done(); return; }
        if (_vHaul[v] == HaulLoad)
        {
            double kg = Math.Min(Math.Min(LiesAt(from, n), cargo.Need("load_kg_h") / 3600 * m.Dt), Math.Min(cargo.Need("capacity_kg"), heap ? cargo.Need("capacity_kg") : site ? SitesLackKg(_vSite[v], r, from) : _trCap[tray] - _trKg[tray]) - _vTKg[v]);
            // a trickle is no reason to stand here all day: a drill that runs drops a little more every tick
            if (kg > Math.Min(5, cargo.Need("load_kg_h") / 3600 * m.Dt / 2) && !HomeTime(v, tEnd)) { TakeAt(from, n, kg); _vTKg[v] += kg; return; }
            if (_vTKg[v] < 1) { Done(); return; }
            _vHaul[v] = HaulDrop; _vHaulT[v] = tEnd;
            StartLeg(v, tEnd);
            return;
        }
        double put = Math.Min(_vTKg[v], cargo.Need("unload_kg_h") / 3600 * m.Dt);
        if (site)
        {
            // to the sites round here, the one it came for first; what they no longer want lies loose again
            double left = put;
            foreach (int k in SiteMats(_vSite[v], r).OrderBy(k => m.WBuilding[m.MWork[k]] == to ? 0 : 1))
            {
                double x = Math.Min(left, MatRoom(k));
                if (x <= 0 || m.WBuilding[m.MWork[k]] is var at && at != to && FarHaul(at, to)) continue;
                TakeFromNet(n, x); _mHave[k] += x; _vTKg[v] -= x; left -= x;
            }
            if (_vTKg[v] <= 1e-6 || left >= put - 1e-9) Done();
            return;
        }
        if (!heap) _trKg[tray] += put;   // tipped on the heap it lies loose: in the books, in no tray
        _vTKg[v] -= put;
        if (_vTKg[v] <= 1e-6) Done();
    }

    /// <summary>The materials of resource r that building sites near the base still want and that people would have to fetch from afar.</summary>
    IEnumerable<int> SiteMats(int site, int r)
    {
        var queue = WorkQueue(); var m = M;
        for (int q = m.SiteWorkStart[site]; q < m.SiteWorkStart[site + 1]; q++)
        {
            int w = queue[q], b = m.WBuilding[w];
            if (m.WDown[w] || m.BRide[b] || SiteHeld(b)) continue;
            for (int k = m.WMatStart[w]; k < m.WMatEnd[w]; k++) if (m.MAir[k] < 0 && m.MRes[k] == r && MatRoom(k) > KitEps) yield return k;
        }
    }

    /// <summary>Material k of a building site lies farther off than people carry (the same rule as a tray's load).</summary>
    bool FarMat(int k) => CD.On && !M.MIsKit[k] && M.MNet[k] >= 0 && _solidOf.Length > 0 && _solidOf[M.MRes[k]] != null && !M.BRide[M.WBuilding[M.MWork[k]]] && FarHaul(Src(k), M.WBuilding[M.MWork[k]]);

    double SitesLackKg(int site, int r, int from) { double s = 0; foreach (int k in SiteMats(site, r)) if (FarMat(k) && Src(k) == from) s += MatRoom(k); return s; }

    /// <summary>A rover with nothing else to haul: what the first building site in the queue lacks and only a far place has, and as much again for the sites beside it.</summary>
    (int From, int To, int Res, double Kg) SiteLoad(int v)
    {
        var m = M; int site = _vSite[v]; var queue = WorkQueue();
        for (int q = m.SiteWorkStart[site]; q < m.SiteWorkStart[site + 1]; q++)
        {
            int w = queue[q], b = m.WBuilding[w];
            if (m.WDown[w] || m.BRide[b] || SiteHeld(b)) continue;
            for (int k = m.WMatStart[w]; k < m.WMatEnd[w]; k++)
            {
                if (m.MAir[k] >= 0 || MatRoom(k) <= KitEps || !FarMat(k)) continue;
                int r = m.MRes[k], from = Src(k);
                bool coming = false;
                for (int u = 0; u < VehicleCount; u++) coming |= _vTRes[u] == r + 1;
                double all = SitesLackKg(site, r, from), kg = Math.Min(Math.Min(all, LiesAt(from, m.MNet[k])), KindOf(v).Cargo!.Need("capacity_kg"));
                if (!coming && kg >= Math.Min(all, CD.TrayUrgentKg) - 1e-6) return (from, b, r, kg);
            }
        }
        return (-1, -1, -1, 0);
    }

    /// <summary>A rover with nothing to fetch: the fullest tray whose heap lies far off (slag, where no slag heap is marked near the smelter).</summary>
    (int From, int To, int Res, double Kg) Empties(int v)
    {
        var m = M; int at = -1, heap = -1; double full = CD.ClearFree;
        for (int t = 0; t < _trKey.Length; t++)
        {
            int n = _trN[t], b = _trB[t], to;
            if (_trIn[t] || m.BSite[b] != _vSite[v] || _trKg[t] < full * _trCap[t] || m.ResId[m.NetRes[n]] is "ice" or "regolith" or "iron_sand") continue;
            if ((to = LoosePlace(n)) < 0 || !FarHaul(b, to) || Coming(b, m.NetRes[n], false) > 0) continue;
            (at, heap, full) = (t, to, _trKg[t] / _trCap[t]);
        }
        return at < 0 ? (-1, -1, -1, 0) : (_trB[at], heap, m.NetRes[_trN[at]], _trKg[at]);
    }

    /// <summary>What rovers have aboard of net n: in the books, in no tray.</summary>
    double OnRovers(int n)
    {
        double s = 0;
        for (int v = 0; v < _vTRes.Length; v++) if (_vTRes[v] > 0 && _vTKg[v] > 0 && M.SiteNet[_vSite[v], _vTRes[v] - 1] == n) s += _vTKg[v];
        return s;
    }

    /// <summary>What a rover with its driver in brings to building b of resource r; or, with into false, whether one is on its way to fetch it all.</summary>
    double RoverComing(int b, int r, bool into)
    {
        double s = 0;
        for (int v = 0; v < _vTRes.Length; v++)
            if (_vTRes[v] == r + 1 && _vAboard[v] && (into ? _vHaulTo[v] : _vHaul[v] is HaulOut or HaulLoad ? _vHaulFrom[v] : "") == M.BId[b]) s += into ? Math.Max(_vTKg[v], CD.TrayLeastKg) : 99;
        return s;
    }
}

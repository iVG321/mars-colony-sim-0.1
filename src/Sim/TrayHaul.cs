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

    bool FarHaul(int a, int b) => CD.TrayFromM > 0 && a >= 0 && b >= 0 && (M.BX[a] - M.BX[b]) * (M.BX[a] - M.BX[b]) + (M.BY[a] - M.BY[b]) * (M.BY[a] - M.BY[b]) >= CD.TrayFromM * CD.TrayFromM;

    bool TrayRover(int v) => KindOf(v).Seat != null && KindOf(v).Cargo != null;

    /// <summary>Why no rover can take a far load now: 1 the storm (or a flare), 2 no daylight left, 3 flat with nothing to charge it, 4 none here, 5 it could not get there. 0: one can,
    /// or will once it is back or charged, and then the load waits for it.</summary>
    byte NoRover(int site)
    {
        if (StormHold || _tripsHold) return 1;
        byte why = 4;
        for (int v = 0; v < VehicleCount; v++)
        {
            if (_vSite[v] != site || !TrayRover(v)) continue;
            if (TrayTrip(v)) return 0;
            if (LateBlocked(v, _time)) why = 5;
            else if (_vCharge[v] < CD.WalkFlat * BatteryJ(KindOf(v)) && !Charging(v)) why = 3;
            else if (IsNight(LocalHour) || ToDarkS(_time) < CD.WalkDarkH * 3600) why = 2;
            else return 0;
        }
        return why;
    }

    bool Charging(int v)
    {
        for (int k = 0; k < M.DkBuilding.Length; k++) if (OnDock(k) == v) return _r.Grant[M.DkDemand[k]] > 0;
        return false;
    }

    /// <summary>May somebody walk a far load of r now, and why (NoRover)? Ice only while the water runs low and no rover can go. Anything else only where there is no rover to wait for. 0: no.</summary>
    byte OnFoot(int site, int r)
    {
        byte why = NoRover(site);
        return why != 0 && (M.ResId[r] == "ice" ? CleanWaterKg() < CD.WalkWaterSols * AliveCount * M.CrewWater * M.SolS : why == 4) ? why : (byte)0;
    }

    /// <summary>Idle rovers at home by day: the emptiest tray whose load lies far off.</summary>
    void TrayWants(double tEnd)
    {
        int nv = VehicleCount; var m = M;
        if (_vTRes.Length != nv) { Array.Resize(ref _vTRes, nv); Array.Resize(ref _vTKg, nv); }
        for (int v = 0; v < nv; v++)
            if (_vTRes[v] > 0 && (_vTrip[v] != TripHaul || _vHaul[v] is not (HaulOut or HaulLoad or HaulDrop or HaulTip))) { _vTRes[v] = 0; _vTKg[v] = 0; }   // it gave up: the load lies loose again
        if (!CD.On || CD.TrayFromM <= 0 || StormHold || _tripsHold || _trKey.Length == 0 || IsNight(LocalHourAt(tEnd))) return;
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
        if (tray < 0) { Done(); return; }
        if (_vHaul[v] == HaulLoad)
        {
            double kg = Math.Min(Math.Min(LiesAt(from, n), cargo.Need("load_kg_h") / 3600 * m.Dt), Math.Min(cargo.Need("capacity_kg"), _trCap[tray] - _trKg[tray]) - _vTKg[v]);
            // a trickle is no reason to stand here all day: a drill that runs drops a little more every tick
            if (kg > Math.Min(5, cargo.Need("load_kg_h") / 3600 * m.Dt / 2) && !HomeTime(v, tEnd)) { TakeAt(from, n, kg); _vTKg[v] += kg; return; }
            if (_vTKg[v] < 1) { Done(); return; }
            _vHaul[v] = HaulDrop; _vHaulT[v] = tEnd;
            StartLeg(v, tEnd);
            return;
        }
        double put = Math.Min(_vTKg[v], cargo.Need("unload_kg_h") / 3600 * m.Dt);
        _trKg[tray] += put; _vTKg[v] -= put;
        if (_vTKg[v] <= 1e-6) Done();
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

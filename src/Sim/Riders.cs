using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// Who rides besides the driver, and the blade (moving day, part 6). A vehicle with more seats than one takes people along when the trip is work:
/// a known site, or an outpost too far to walk to. They walk to it and climb in as the driver does, and everyone aboard works there; never more
/// of the colony than rules.ride_share. A vehicle with a blade levels the ground of a building site instead of the builders (Build.cs: the
/// levelling is the first part of a site's work), out of its own battery, and goes home.
/// Cost: a few vehicles times a few seats; nothing per colonist.
/// </summary>
public sealed partial class Colony
{
    internal const int MateMax = 3;   // riders a row holds (the loader refuses more seats)
    const byte HaulBladeOut = 10, HaulBlade = 11;

    // ---- state (saved), MateMax a vehicle
    int[] _vMate = Array.Empty<int>();                 // on their way to ride along or aboard, -1 none
    double[] _vBoardS = Array.Empty<double>();         // when its driver climbed in, a vehicle each

    void CopyRiders(Colony o) { _vMate = (int[])o._vMate.Clone(); _vBoardS = (double[])o._vBoardS.Clone(); }

    /// <summary>Rows for every vehicle (a new game, a save from before riders).</summary>
    void RidersFit()
    {
        int n = VehicleCount;
        if (_vMate.Length != n * MateMax) { int had = _vMate.Length; Array.Resize(ref _vMate, n * MateMax); for (int k = had; k < _vMate.Length; k++) _vMate[k] = -1; }
        if (_vBoardS.Length != n) Array.Resize(ref _vBoardS, n);
    }

    bool IsMate(int v, int i) { for (int q = 0; q < MateMax; q++) if (v * MateMax + q < _vMate.Length && _vMate[v * MateMax + q] == i) return true; return false; }

    /// <summary>Rider q of vehicle v if they are aboard, or -1.</summary>
    int MateAboard(int v, int q) => v * MateMax + q < _vMate.Length && _vMate[v * MateMax + q] is var i and >= 0 && _alive[i] && _cPhase[i] == Riding && _cRide[i] == v ? i : -1;

    int MatesAboard(int v) { int n = 0; for (int q = 0; q < MateMax; q++) if (MateAboard(v, q) >= 0) n++; return n; }

    /// <summary>The people working where vehicle v stands: its driver and the riders aboard, into <see cref="_hands"/>.</summary>
    int HandsOf(int v)
    {
        int n = 0;
        if (HasDriver(v)) _hands[n++] = _vDriver[v];
        for (int q = 0; q < MateMax; q++) if (MateAboard(v, q) is var i and >= 0) _hands[n++] = i;
        return n;
    }

    [NotSaved] readonly int[] _hands = new int[MateMax + 1];   // scratch

    /// <summary>Its trip is work that more hands do sooner.</summary>
    bool TripTakesHands(int v)
    {
        if (_vTrip[v] == TripHaul) return _vHaul[v] is HaulPackOut or HaulKitOut;
        if (_vTrip[v] != TripGo || _vRouteN[v] == 0) return false;
        for (int k = 0; k < _exX.Length; k++) if (SiteOpen(k) && Away(k, _vRoute[v * RouteMax * 2], _vRoute[v * RouteMax * 2 + 1]) <= Ex.ReachM) return true;
        return false;
    }

    /// <summary>A free rider's seat in vehicle v for its trip, standing at home with a driver: its slot, or -1.</summary>
    int MateSeat(int v)
    {
        if (KindOf(v).Seats < 2 || _vDriver[v] < 0 || _vMode[v] is not (VDocked or VParked) || v * MateMax >= _vMate.Length || !TripTakesHands(v)) return -1;
        int most = Math.Min(KindOf(v).Seats - 1, (int)(_siteAlive[_vSite[v]] * VR.Need("ride_share")) - 1);
        for (int q = 0; q < Math.Min(most, MateMax); q++) if (_vMate[v * MateMax + q] < 0) return q;
        return -1;
    }

    /// <summary>Riders who went off to something else free their seat; a driver lost with riders aboard is followed by one of them.</summary>
    void RidersCheck(int v)
    {
        for (int q = 0; q < MateMax; q++)
        {
            ref int i = ref _vMate[v * MateMax + q];
            if (i >= 0 && (!_alive[i] || _cRide[i] != v || _cPhase[i] != Riding && (_cJob[i] != JobDrive || _vMode[v] is VDriving || _vMode[v] == VOut && !(v < _vBore.Length && _vBore[v] > 0)))) { if (_cRide[i] == v) _cRide[i] = -1; i = -1; }
        }
        if (_vDriver[v] >= 0) return;
        for (int q = 0; q < MateMax; q++)
            if (MateAboard(v, q) is var i and >= 0) { _vDriver[v] = i; _vAboard[v] = true; _vMate[v * MateMax + q] = -1; return; }
    }

    /// <summary>The driver is in: does the vehicle wait a little for riders? Those on their way, or a seat still free just after the driver got in.</summary>
    bool WaitsForRiders(int v, double t)
    {
        double waited = t - _vBoardS[v];
        if (KindOf(v).Seats < 2 || waited > VR.Need("ride_wait_h") * 3600) return false;
        for (int q = 0; q < MateMax; q++) if (_vMate[v * MateMax + q] >= 0 && MateAboard(v, q) < 0) return true;
        return waited < VR.Need("ride_gather_h") * 3600 && MateSeat(v) >= 0;
    }

    void BoardMate(int i, int v, double t)
    {
        _cPhase[i] = Riding; _cOut[i] = true; _cViaN[i] = 0;
        _cX0[i] = _cX1[i] = _vX[v]; _cY0[i] = _cY1[i] = _vY[v]; _cT0[i] = _cT1[i] = t;
        _cNext[i] = double.PositiveInfinity;
    }

    void MatesMove(int v, Pose at, double t)
    {
        for (int q = 0; q < MateMax; q++)
            if (MateAboard(v, q) is var i and >= 0) { _cX0[i] = _cX1[i] = at.X; _cY0[i] = _cY1[i] = at.Y; _cT0[i] = _cT1[i] = t; }
    }

    /// <summary>Everyone but the driver gets off where the vehicle stands, a step apart.</summary>
    void MatesOff(int v, double t)
    {
        for (int q = 0; q < MateMax && v * MateMax + q < _vMate.Length; q++)
        {
            int i = MateAboard(v, q);
            _vMate[v * MateMax + q] = -1;
            if (i >= 0) OffAt(i, v, t, q + 1);
        }
    }

    // ---------------------------------------------------------------- the blade

    /// <summary>Levelling left at building b's site (s of one person's work), 0 when none.</summary>
    double LevelLeft(int b) => M.BWork[b] is var w and >= 0 && !M.WDown[w] ? Math.Max(0, M.BLevelS[b] - _bDone[b]) : 0;

    /// <summary>The nearest site to where vehicle v stands with enough ground left to level and no other blade on it, or -1.</summary>
    int BladeSite(int v)
    {
        var m = M;
        int best = -1; double near = double.MaxValue, least = VR.Need("blade_min_h") * 3600;
        for (int w = 0; w < m.WorkCount; w++)
        {
            int b = m.WBuilding[w];
            if (m.BSite[b] != _vSite[v] || LevelLeft(b) < least) continue;
            double dx = m.BX[b] - _vX[v], dy = m.BY[b] - _vY[v], d = dx * dx + dy * dy;
            if (d >= near) continue;
            bool taken = false;
            for (int u = 0; u < VehicleCount && !taken; u++) taken = u != v && _vHaul[u] is HaulBladeOut or HaulBlade && _vHaulTo[u] == m.BId[b];
            if (!taken) (best, near) = (b, d);
        }
        return best;
    }

    /// <summary>An idle vehicle with a blade, at home by day: the nearest site with levelling to do, if it is worth the drive.</summary>
    void BladeWants(double tEnd)
    {
        var m = M;
        if (_tripsHold || IsNight(LocalHourAt(tEnd))) return;
        for (int v = 0; v < VehicleCount; v++)
        {
            var def = KindOf(v);
            if (def.Blade is not { } blade || def.Seat == null || !IdleAtHome(v) || LateBlocked(v, tEnd)) continue;
            int best = BladeSite(v);
            if (best < 0) continue;
            double most = LevelLeft(best);
            var (sx, sy) = HaulSpot(v, best);
            double d = HomeM(v, sx, sy), workS = most / blade.Need("people");
            var car = CarFor(v);
            double needJ = (2 * d * car.FlatJPerM + Math.Min(workS, 3600) * blade.Need("draw_kw") * 1000) / Eta(def);
            if (_vCharge[v] - VR.Need("reserve_frac") * BatteryJ(def) < needJ) { Waits(v, WaitCharge, best); continue; }
            if (2 * d / car.Speed + Math.Min(workS, 3600) > ToDarkS(tEnd)) { Waits(v, WaitDark, best); continue; }
            _vTrip[v] = TripHaul; _vHaul[v] = HaulBladeOut; _vHaulFrom[v] = ""; _vHaulTo[v] = m.BId[best]; _vHaulT[v] = tEnd; _vWhy[v] = 0;
        }
    }

    /// <summary>The work counts: a blade at a site is worth that many people there, for the levelling alone.</summary>
    void CountBlades()
    {
        for (int v = 0; v < VehicleCount; v++)
        {
            if (_vHaul[v] != HaulBlade || _vMode[v] != VOut || !HasDriver(v)) continue;
            int b = Array.IndexOf(M.BId, _vHaulTo[v]);
            if (b < 0 || LevelLeft(b) is var left && left <= 0) continue;
            int w = M.BWork[b];
            _wWorkers[w]++;
            _wSpeed[w] += Math.Min(KindOf(v).Blade!.Need("people") * SpiritSpeed(_vDriver[v]), left / M.Dt);
        }
    }

    void BladeStep(int v, double tEnd)
    {
        var def = KindOf(v);
        int b = Array.IndexOf(M.BId, _vHaulTo[v]);
        double take = Math.Min(_vCharge[v], def.Blade!.Need("draw_kw") * 1000 * M.Dt / Eta(def));
        _vCharge[v] -= take; _vEOut += take * Eta(def); _vELoss += take * (1 - Eta(def));
        if (!HomeFits(v) || HomeTime(v, tEnd)) { EndHaul(v, tEnd); return; }
        if (b >= 0 && LevelLeft(b) > 1) return;
        // done here: straight on to the next site, if there is one
        int next = BladeSite(v);
        if (next < 0) { EndHaul(v, tEnd); return; }
        _vHaul[v] = HaulBladeOut; _vHaulTo[v] = M.BId[next]; _vHaulT[v] = tEnd;
        StartLeg(v, tEnd);
    }
}

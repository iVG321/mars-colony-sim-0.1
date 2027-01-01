using MarsColony.Data;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// SKELETON 18c: to the ice holes by rover (data/carry.json rover holes_*). When the ice lies far from the base the people of the ice hunt drive there together,
/// get off and drill, each a hole and another if the day and the air allow, with the rover's tank beside them; then they drive home. Near ice, a rover that is
/// out or flat, or too little day left: they walk, a hole each. A rover that stands at the ice hauls and surveys nothing meanwhile.
/// </summary>
public sealed partial class Colony
{
    [SaveMayLack] int[] _vBore = Array.Empty<int>();      // per vehicle: the deposit it takes people to, plus one; 0 none
    [SaveMayLack] int[] _vBoreLeft = Array.Empty<int>();  // holes still to begin on this trip
    [SaveMayLack] int[] _vBoreWho = Array.Empty<int>();   // two a vehicle: who got off there, plus one
    [SaveMayLack] double[] _vBoreT = Array.Empty<double>();   // when the first of them was back in

    void CopyHoleRide(Colony o) { _vBore = (int[])o._vBore.Clone(); _vBoreLeft = (int[])o._vBoreLeft.Clone(); _vBoreWho = (int[])o._vBoreWho.Clone(); _vBoreT = (double[])o._vBoreT.Clone(); }

    void HoleRideSize()
    {
        int n = VehicleCount;
        if (_vBore.Length == n) return;
        Array.Resize(ref _vBore, n); Array.Resize(ref _vBoreLeft, n); Array.Resize(ref _vBoreWho, n * 2); Array.Resize(ref _vBoreT, n);
    }

    /// <summary>The rover that stands at the ice for colonist i, who got off it to drill; -1 none.</summary>
    int BoreRide(int i)
    {
        for (int q = 0; q < _vBoreWho.Length; q++) if (_vBoreWho[q] == i + 1) return q / 2;
        return -1;
    }

    void LeaveBore(int i) { for (int q = 0; q < _vBoreWho.Length; q++) if (_vBoreWho[q] == i + 1) _vBoreWho[q] = 0; }

    /// <summary>Is deposit k far enough to ride to, and which rover can go now with these many holes to drill? -1: they walk. The scout first, the haul rover if it is out.</summary>
    int HoleRover(int k, out double x, out double y)
    {
        x = y = 0;
        double from = CD.HolesFromM;
        if (from <= 0 || StormHold || _tripsHold || IsNight(LocalHour)) return -1;
        HoleRideSize();
        var d = Scout.Deposits[k];
        int best = -1; bool cargo = true;
        for (int v = 0; v < VehicleCount; v++)
        {
            var def = KindOf(v);
            if (def.Seat == null || def.HasCabin || !(IdleAtHome(v) || NobodyCame(v)) || LateBlocked(v, _time) || CargoKg(v) > 1 || best >= 0 && !cargo) continue;
            int home = M.SiteHome[_vSite[v]];
            if (home < 0 || (M.BX[home] - d.X) * (M.BX[home] - d.X) + (M.BY[home] - d.Y) * (M.BY[home] - d.Y) < from * from) continue;
            var (px, py) = HoleSpot(v, k);
            double m = HomeM(v, px, py); var car = CarFor(v);
            if (!(m < 5000) || _vCharge[v] - VR.Need("reserve_frac") * BatteryJ(def) < 2.6 * m * car.FlatJPerM / Eta(def)) continue;
            if (2 * m / car.Speed + Scout.SurveyTimeS + CD.HolesSpareH * 3600 > ToDarkS(_time)) continue;
            best = v; cargo = def.Cargo != null; (x, y) = (px, py);
        }
        return best;
    }

    /// <summary>At home with a survey nobody has come to drive yet: the people of the ice hunt may have it.</summary>
    bool NobodyCame(int v) => _vTrip[v] == TripSurvey && _vDriver[v] < 0 && (_vMode[v] == VDocked || _vMode[v] == VParked && NearHome(v));

    /// <summary>No rover can take people to deposit k this minute, but one is out on a trip or charging, and the day is young: worth the wait. Its number, or -1: they walk.</summary>
    int HoleRoverSoon(int k)
    {
        if (CD.HolesFromM <= 0 || StormHold || _tripsHold || LocalHour >= CD.HolesWaitH || !HoleFar(k)) return -1;
        for (int v = 0; v < VehicleCount; v++)
            if (KindOf(v) is { Seat: not null, HasCabin: false } && !LateBlocked(v, _time)) return v;
        return -1;
    }

    bool HoleFar(int k)
    {
        if (CD.HolesFromM <= 0 || M.SiteHome.Length == 0 || M.SiteHome[0] is not (var h and >= 0)) return false;
        var d = Scout.Deposits[k];
        return (M.BX[h] - d.X) * (M.BX[h] - d.X) + (M.BY[h] - d.Y) * (M.BY[h] - d.Y) >= CD.HolesFromM * CD.HolesFromM;
    }

    /// <summary>For the ice's card: the rover that would take people to deposit k now, null when they would walk; far: the ice is far enough to ride to.</summary>
    string? HoleRideWord(int k, out bool far, out string? soon)
    {
        far = false; soon = null;
        if (CD.HolesFromM <= 0 || k >= _depFound.Length || _depFound[k] || !_depRadar[k] || Scout.Deposits[k].Family != MarsColony.World.Scouting.ShallowIce && !DarkPatch(k)) return null;
        far = HoleFar(k);
        if (!far) return null;
        if (HoleRover(k, out _, out _) is var v and >= 0) return KindOf(v).Name;
        if (HoleRoverSoon(k) is var w and >= 0) soon = KindOf(w).Name;
        return null;
    }

    [NotSaved] double _ridesAt = double.NaN;   // when the rides below were worked out
    [NotSaved] ScoutSnap? _ridesOf, _ridesNow;

    /// <summary>The survey picture is kept while the map stands still; which rover could go changes by the hour, so its words are set anew every few minutes.</summary>
    ScoutSnap WithRides(ScoutSnap s)
    {
        if (CD.HolesFromM <= 0) return s;
        if (ReferenceEquals(_ridesOf, s) && _ridesNow != null && _time - _ridesAt < 300 && _time >= _ridesAt) return _ridesNow;
        _ridesOf = s; _ridesAt = _time;
        return _ridesNow = s with { Found = s.Found.Select(f => HoleRideWord(f.Index, out bool far, out var soon) is var by && by == f.RidesBy && soon == f.RidesSoon && far == f.FarIce ? f : f with { RidesBy = by, RidesSoon = soon, FarIce = far }).ToList() };
    }

    /// <summary>Where the rover stops: a few steps short of the next hole, on the side it comes from, on ground it can stand on.</summary>
    (double X, double Y) HoleSpot(int v, int k)
    {
        var (hx, hy) = NextBore(k);
        double dx = _vX[v] - hx, dy = _vY[v] - hy, l = Math.Max(1, Math.Sqrt(dx * dx + dy * dy)), off = CD.HolesStandOffM;
        double x = hx + dx / l * off, y = hy + dy / l * off;
        var map = M.Drive(KindOf(v).Drive.Need("max_slope_deg"));
        int c = map.CoarseCell(x, y);
        return !map.CoarseOpen(c) && map.NearestOpen(x, y) is var o and >= 0 ? map.CoarseCentre(o) : (x, y);
    }

    /// <summary>Sends these people off together: both walk to the rover, the first of them drives.</summary>
    void RideOut(int v, int k, double x, double y, List<int> who)
    {
        int max = RouteMax;
        _vRoute[v * max * 2] = x; _vRoute[v * max * 2 + 1] = y; _vRouteN[v] = 1; _vTrip[v] = TripGo; _vWhy[v] = 0;
        if (v < _vDawn.Length) _vDawn[v] = 0;
        _vBore[v] = k + 1; _vBoreLeft[v] = 0; _vBoreWho[v * 2] = _vBoreWho[v * 2 + 1] = 0;
        for (int q = 0; q < who.Count; q++) SeatFor(who[q], v);
    }

    /// <summary>Colonist i drops what they are at and makes for vehicle v: its wheel if nobody has it, else the seat beside.</summary>
    void SeatFor(int i, int v)
    {
        if (_cTask[i] >= 0) DropTask(i);
        else if (_cJob[i] == JobOperate && _cFor[i] >= 0 && M.BOperate[_cFor[i]] >= 0) _oCrew[M.BOperate[_cFor[i]]]--;
        LeavePost(i);
        if (_vDriver[v] < 0) _vDriver[v] = i; else _vMate[v * MateMax] = i;
        _cRide[i] = v; _cJob[i] = JobDrive; _cFor[i] = Anchor(v); _cMat[i] = -1; _cByYou[i] = -1; _cPick[i] = -1; _cSpot[i] = false; _cStay[i] = double.PositiveInfinity;
        if (_cPhase[i] == AtPlace) _cNext[i] = Math.Min(_cNext[i], _time);
    }

    /// <summary>Every tick, before the vehicles move: who arrived gets off to drill; a rover left alone out there waits for a driver to fetch it.</summary>
    void HoleRides(double tEnd)
    {
        HoleRideSize();
        for (int v = 0; v < _vBore.Length; v++)
        {
            if (_vBore[v] == 0) continue;
            for (int q = v * 2; q < v * 2 + 2; q++) if (_vBoreWho[q] > 0 && !_alive[_vBoreWho[q] - 1]) _vBoreWho[q] = 0;
            if (_vMode[v] is VDocked or VParked) { if (_vTrip[v] != TripGo) { _vBore[v] = 0; _vBoreWho[v * 2] = _vBoreWho[v * 2 + 1] = 0; } continue; }
            if (_vMode[v] != VOut) continue;
            if (_vTrip[v] == TripNone && _vAboard[v])
            {
                int d = _vDriver[v], mate = MateAboard(v, 0);
                _vBoreLeft[v] = CD.HolesEach * (mate >= 0 ? 2 : 1); _vBoreT[v] = 0;
                GetOff(v, tEnd);
                _vBoreWho[v * 2] = d + 1; _vBoreWho[v * 2 + 1] = mate + 1;
            }
            else if (_vBoreWho[v * 2] == 0 && _vBoreWho[v * 2 + 1] == 0 && !_vAboard[v] && _vTrip[v] == TripNone) { _vTrip[v] = TripHome; _vRouteN[v] = 0; _vWhy[v] = 0; }
        }
    }

    /// <summary>The next step of somebody who drills beside their rover and has nothing in hand (Walk.cs Think): another hole, or back into the rover.</summary>
    void BoreStep(int i, int v, double t)
    {
        if (_vMode[v] != VOut) { LeaveBore(i); return; }   // it left without them: home on foot
        int k = _vBore[v] - 1;
        if (_vTrip[v] == TripNone && k >= 0 && _vBoreLeft[v] > 0 && !_tripsHold && !StormHold && k < _depFound.Length && !_depFound[k] && !RockAt(k))
        {
            double drive = HomeM(v, _vX[v], _vY[v]) / CarFor(v).Speed, hole = Scout.SurveyTimeS + CD.HolesSpareH * 3600;
            double air = _suAir.Length > i && SuitsOn ? _suAir[i] + _vO2[v] / SU("o2_kg_h") / 2 : 99;
            if (drive + hole < ToDarkS(t) && air * 3600 > hole + drive * SU("ride_air") && !Spent(i) && !OffWork(i))
            {
                _vBoreLeft[v]--;
                if (i < _cSurveyFrom.Length) _cSurveyFrom[i] = double.NaN;   // the next hole is a step away, sooner there than a tick: a new count all the same
                var (x, y) = NextBore(k);
                CrewOrderTaken(new GoOrder(i, x, y));
                return;
            }
        }
        if (_vTrip[v] == TripNone)
        {
            // the first to be done waits in the seat for the other, who finishes their hole
            _vBoreLeft[v] = 0; _vTrip[v] = TripHome; _vRouteN[v] = 0; _vWhy[v] = 0; _vBoreT[v] = t;
        }
        SeatFor(i, v);
    }

    /// <summary>The same in the middle of a look (a hole done, a word of the player's that stops them): they think again next tick with it.</summary>
    bool BoreNext(int i, double t, double tEnd)
    {
        if (_cJob[i] != JobNone || _cOrderKind[i] != OrderNone || !_cOut[i] || BoreRide(i) is not (var v and >= 0)) return false;
        BoreStep(i, v, t);
        _cNext[i] = tEnd + M.Dt;
        return true;
    }

    /// <summary>Out at the ice, somebody in: is the other still on the way back to it?</summary>
    bool WaitsForDrillers(int v, double t)
    {
        if (v >= _vBore.Length || _vBore[v] == 0 || t - _vBoreT[v] > Scout.SurveyTimeS + 3600) return false;
        for (int q = v * 2; q < v * 2 + 2; q++)
            if (_vBoreWho[q] > 0 && _vBoreWho[q] - 1 is var i && _alive[i] && _cPhase[i] != Riding) return true;
        return false;
    }

    /// <summary>The tank a suit beside the rover it came with drinks from, or -1.</summary>
    int TankBeside(int i)
    {
        int v = BoreRide(i);
        if (v < 0 || _vMode[v] != VOut) return -1;
        var (x, y) = PositionAt(i, _time);
        double r = CD.HolesTankM;
        return (x - _vX[v]) * (x - _vX[v]) + (y - _vY[v]) * (y - _vY[v]) <= r * r ? v : -1;
    }

    /// <summary>People this rover has on the way to, or at, deposit k.</summary>
    bool RidersOnHoles(int k) { foreach (int b in _vBore) if (b == k + 1) return true; return false; }
}

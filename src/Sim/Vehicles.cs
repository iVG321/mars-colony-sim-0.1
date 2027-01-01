using System.Globalization;
using MarsColony.Data;
using MarsColony.Laws;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// Vehicles (vehicles design step 3): buildings on wheels. Rows in plain arrays from the first line (any number of them, of any kind in
/// data/vehicles.json); every number comes from the kind's parts and the shared rules. Nothing here knows a kind by name.
///
/// - The driver's seat is a work seat: a colonist who does "drive" work takes it in their own pick, like a plant seat (PickJob), walks out
///   to the vehicle, boards and rides; at home they get off and walk in. A driverless kind (no seat) needs nobody.
/// - A trip is a want plus a route (fenced special, ARCHITECTURE 2: it posts wants, it never cuts): a drawn survey route (then home), a spot
///   (right click: drive there and wait, home at the driver's bedtime) or home. Its leg is planned once when it starts (RoutePlanner) and the
///   vehicle's place at any moment is read off it; a relayout replans moving legs, a load plans them again from the saved start.
/// - Charging is an ordinary demand of the pad it stands on (Model kind 10) in band_of.rover_charging; the battery is the vehicle's own store
///   with its own small energy ledger (charge in = grant x sqrt(round trip); driving takes path energy / sqrt(round trip)).
/// - Out on a route it turns for home when what is left would fall under rules.reserve_frac on the way back (the coarse field's distance
///   home): never stranded by a flat battery. Life support never depends on a vehicle.
/// - Ground radar (a sensor part, law ground_radar) maps strip_m either side of the tracks into its own bit grid: a deposit whose shape
///   shows there is "radar found" (rules.radar_confidence sure, a tonnage guess); a survey on foot then makes it exact.
/// Cost: nothing for a parked vehicle but its charge; a moving one reads its path and maps a few cells a tick. Planning is per leg.
/// </summary>
public sealed partial class Colony
{
    const byte VDocked = 0, VParked = 1, VDriving = 2, VOut = 3;
    const byte TripNone = 0, TripSurvey = 1, TripGo = 2, TripHome = 3;
    const byte Riding = 3;
    const byte JobDrive = 10;

    // ---- state (saved, copied by Clone)
    string[] _vKind = Array.Empty<string>(), _vId = Array.Empty<string>(), _vHome = Array.Empty<string>();
    string[] _vAt = Array.Empty<string>();          // the pad it stands on or heads for ("" none)
    int[] _vSite = Array.Empty<int>();
    double[] _vCharge = Array.Empty<double>();     // battery (J)
    byte[] _vMode = Array.Empty<byte>();
    byte[] _vTrip = Array.Empty<byte>();           // the trip it has (waiting for a driver, or under way)
    int[] _vDriver = Array.Empty<int>();           // the colonist on their way to drive it or aboard, -1
    bool[] _vAboard = Array.Empty<bool>();
    double[] _vX = Array.Empty<double>(), _vY = Array.Empty<double>(), _vH = Array.Empty<double>();
    double[] _vRoute = Array.Empty<double>();      // per vehicle RouteMax points (x, y)
    int[] _vRouteN = Array.Empty<int>();
    // the leg under way: what it was planned from (a load plans it again from these)
    double[] _vLx = Array.Empty<double>(), _vLy = Array.Empty<double>(), _vLh = Array.Empty<double>(), _vLt = Array.Empty<double>();
    double[] _vLRev = Array.Empty<double>();       // metres backed out of a bay first
    double[] _vLDone = Array.Empty<double>();      // seconds of the leg already driven at the last tick
    bool[] _vLHome = Array.Empty<bool>();          // it ends at home (a pad, or a parking spot by the first pad)
    bool[] _vLPoints = Array.Empty<bool>();        // it drives the route's points first
    double[] _vLPx = Array.Empty<double>(), _vLPy = Array.Empty<double>(); // a parking spot (when home has no free pad)
    double[] _vOdo = Array.Empty<double>();        // metres driven
    [SaveMayLack] byte[] _vDawn = Array.Empty<byte>();   // the trip it has waits for first light: 0 no, 1 till it is light again, 2 till it has been dark first (told by day); a save from before this: none waits
    byte[] _vWhy = Array.Empty<byte>();            // the last word on a trip: 0 none, 1 turned back for the battery, 2 could not get through, 3 done, 4 turned back for a solar flare, 5 done but for points it could not reach
    int[] _cRide = Array.Empty<int>();             // per colonist: the vehicle they drive (on their way to it or aboard), -1
    double _vEIn, _vEOut, _vELoss, _vE0;           // the vehicles' energy ledger: charged in, driven out, lost; their charge at the start
    // tracks: a point every track_spacing_m of every leg driven, oldest overwritten past track_max_points
    double[] _trackXY = Array.Empty<double>();
    int _trackN, _trackHead, _trackVersion;
    double[] _vTx = Array.Empty<double>(), _vTy = Array.Empty<double>();   // per vehicle: its last track point
    // ground radar: its own bits over the surveyed grid, and the deposits it found
    ulong[] _fogRadar = Array.Empty<ulong>();
    bool[] _depRadar = Array.Empty<bool>();
    double[] _depRadarSol = Array.Empty<double>();

    // ---- derived (rebuilt on load)
    [NotSaved] DrivePath?[] _vPath = Array.Empty<DrivePath?>();
    [NotSaved] Task<DrivePath>?[] _vPlan = Array.Empty<Task<DrivePath>?>();   // a leg being planned off the sim thread (the vehicle starts it a tick later)
    [NotSaved] Dictionary<string, RoutePlanner.Car>? _cars;
    [NotSaved] int _routeMax;

    VehicleRules VR => M.Data.VehicleRules ?? throw new DataException("vehicles need data/vehicles.json");

    void InitVehicles(ScenarioDef scenario)
    {
        var m = M;
        int n = scenario.Vehicles.Count;
        _routeMax = n > 0 ? (int)VR.Need("route_max_points") : 0;
        _vKind = new string[n]; _vId = new string[n]; _vHome = new string[n]; _vAt = new string[n]; _vSite = new int[n];
        _vCharge = new double[n]; _vMode = new byte[n]; _vTrip = new byte[n]; _vDriver = Enumerable.Repeat(-1, n).ToArray(); _vAboard = new bool[n];
        _vX = new double[n]; _vY = new double[n]; _vH = new double[n];
        _vRoute = new double[n * _routeMax * 2]; _vRouteN = new int[n];
        _vLx = new double[n]; _vLy = new double[n]; _vLh = new double[n]; _vLt = new double[n]; _vLRev = new double[n]; _vLDone = new double[n];
        _vLHome = new bool[n]; _vLPoints = new bool[n]; _vLPx = new double[n]; _vLPy = new double[n];
        _vOdo = new double[n]; _vWhy = new byte[n]; _vDawn = new byte[n]; _vTx = new double[n]; _vTy = new double[n];
        _vPath = new DrivePath?[n];
        _cRide = Enumerable.Repeat(-1, _alive.Length).ToArray();
        var taken = new HashSet<string>(StringComparer.Ordinal);
        for (int v = 0; v < n; v++)
        {
            var sv = scenario.Vehicles[v];
            if (!m.Data.Vehicles.TryGetValue(sv.Kind, out var def)) throw new DataException($"{scenario.Name}: vehicle {sv.Id}: unknown kind '{sv.Kind}' (data/vehicles.json)");
            int site = Array.IndexOf(m.SiteId, sv.Site);
            if (site < 0) throw new DataException($"{scenario.Name}: vehicle {sv.Id}: unknown site '{sv.Site}'");
            int pad = Array.IndexOf(m.BId, sv.Pad);
            if (pad < 0 || m.BDock[pad] < 0) throw new DataException($"{scenario.Name}: vehicle {sv.Id}: '{sv.Pad}' is not a pad (a building with a vehicle_dock special)");
            _vKind[v] = sv.Kind; _vId[v] = sv.Id; _vHome[v] = sv.Pad; _vSite[v] = site;
            _vCharge[v] = BatteryJ(def);
            // on its pad if the pad is free, else parked in the row beside the first pad
            if (taken.Add(sv.Pad)) { Dock(v, pad); }
            else { var (px, py, ph) = ParkSpot(v, site); _vX[v] = px; _vY[v] = py; _vH[v] = ph; _vMode[v] = VParked; _vAt[v] = ""; }
            _vTx[v] = _vX[v]; _vTy[v] = _vY[v];
        }
        _vE0 = _vCharge.Sum();
        var sc = Scout;
        _fogRadar = new ulong[(sc.SvCols * sc.SvRows + 63) / 64];
        _depRadar = new bool[sc.Deposits.Count]; _depRadarSol = new double[sc.Deposits.Count];
        _trackXY = n > 0 ? new double[(int)VR.Need("track_max_points") * 2] : Array.Empty<double>();
        InitHaul();
    }

    void CopyVehicles(Colony o, bool ahead)
    {
        _vKind = (string[])o._vKind.Clone(); _vId = (string[])o._vId.Clone(); _vHome = (string[])o._vHome.Clone(); _vAt = (string[])o._vAt.Clone();
        _vSite = (int[])o._vSite.Clone(); _vCharge = (double[])o._vCharge.Clone(); _vMode = (byte[])o._vMode.Clone(); _vTrip = (byte[])o._vTrip.Clone();
        _vDriver = (int[])o._vDriver.Clone(); _vAboard = (bool[])o._vAboard.Clone();
        _vX = (double[])o._vX.Clone(); _vY = (double[])o._vY.Clone(); _vH = (double[])o._vH.Clone();
        _vRoute = (double[])o._vRoute.Clone(); _vRouteN = (int[])o._vRouteN.Clone();
        _vLx = (double[])o._vLx.Clone(); _vLy = (double[])o._vLy.Clone(); _vLh = (double[])o._vLh.Clone(); _vLt = (double[])o._vLt.Clone();
        _vLRev = (double[])o._vLRev.Clone(); _vLDone = (double[])o._vLDone.Clone(); _vLHome = (bool[])o._vLHome.Clone(); _vLPoints = (bool[])o._vLPoints.Clone();
        _vLPx = (double[])o._vLPx.Clone(); _vLPy = (double[])o._vLPy.Clone(); _vOdo = (double[])o._vOdo.Clone(); _vWhy = (byte[])o._vWhy.Clone(); _vDawn = (byte[])o._vDawn.Clone();
        _cRide = (int[])o._cRide.Clone();
        _vEIn = o._vEIn; _vEOut = o._vEOut; _vELoss = o._vELoss; _vE0 = o._vE0;
        _trackXY = (double[])o._trackXY.Clone(); _trackN = o._trackN; _trackHead = o._trackHead; _trackVersion = o._trackVersion;
        _vTx = (double[])o._vTx.Clone(); _vTy = (double[])o._vTy.Clone();
        _fogRadar = (ulong[])o._fogRadar.Clone(); _depRadar = (bool[])o._depRadar.Clone(); _depRadarSol = (double[])o._depRadarSol.Clone();
        _vPath = (DrivePath?[])o._vPath.Clone();   // paths are immutable: shared
        _vPlan = (Task<DrivePath>?[])o._vPlan.Clone();   // and so is a plan under way (its answer is the same for both)
        _cars = o._cars; _routeMax = o._routeMax;
        CopyHaul(o); CopyRiders(o);
        CopyRoads(o);
        CopyFeet(o);
        if (!ahead) CopyWorn(o);   // a copy that runs ahead wears nothing
    }

    // =============================================================================================
    // vehicles that come and go with their pad (a vehicle_dock special that brings one: the driverless hauler's)
    // =============================================================================================

    /// <summary>Keeps the rows in <paramref name="keep"/> (in that order) of a per-vehicle array of <paramref name="per"/> entries each, and adds
    /// <paramref name="add"/> rows of <paramref name="fill"/>.</summary>
    static T[] Rows<T>(T[] a, List<int> keep, int add, int per, T fill)
    {
        var b = new T[(keep.Count + add) * per];
        for (int k = 0; k < keep.Count; k++) for (int q = 0; q < per; q++) b[k * per + q] = keep[k] * per + q < a.Length ? a[keep[k] * per + q] : fill;
        for (int q = keep.Count * per; q < b.Length; q++) b[q] = fill;
        return b;
    }

    void VehicleRows(List<int> keep, int add)
    {
        int max = _routeMax > 0 ? _routeMax : _routeMax = (int)VR.Need("route_max_points"), nr = M.ResId.Length;
        _vKind = Rows(_vKind, keep, add, 1, ""); _vId = Rows(_vId, keep, add, 1, ""); _vHome = Rows(_vHome, keep, add, 1, ""); _vAt = Rows(_vAt, keep, add, 1, "");
        _vSite = Rows(_vSite, keep, add, 1, 0); _vCharge = Rows(_vCharge, keep, add, 1, 0.0); _vMode = Rows(_vMode, keep, add, 1, VParked); _vTrip = Rows(_vTrip, keep, add, 1, TripNone);
        _vDriver = Rows(_vDriver, keep, add, 1, -1); _vAboard = Rows(_vAboard, keep, add, 1, false);
        _vX = Rows(_vX, keep, add, 1, 0.0); _vY = Rows(_vY, keep, add, 1, 0.0); _vH = Rows(_vH, keep, add, 1, 0.0);
        _vRoute = Rows(_vRoute, keep, add, max * 2, 0.0); _vRouteN = Rows(_vRouteN, keep, add, 1, 0);
        _vLx = Rows(_vLx, keep, add, 1, 0.0); _vLy = Rows(_vLy, keep, add, 1, 0.0); _vLh = Rows(_vLh, keep, add, 1, 0.0); _vLt = Rows(_vLt, keep, add, 1, 0.0);
        _vLRev = Rows(_vLRev, keep, add, 1, 0.0); _vLDone = Rows(_vLDone, keep, add, 1, 0.0); _vLHome = Rows(_vLHome, keep, add, 1, false); _vLPoints = Rows(_vLPoints, keep, add, 1, false);
        _vLPx = Rows(_vLPx, keep, add, 1, 0.0); _vLPy = Rows(_vLPy, keep, add, 1, 0.0); _vOdo = Rows(_vOdo, keep, add, 1, 0.0); _vWhy = Rows(_vWhy, keep, add, 1, (byte)0); _vDawn = Rows(_vDawn, keep, add, 1, (byte)0);
        _vTx = Rows(_vTx, keep, add, 1, 0.0); _vTy = Rows(_vTy, keep, add, 1, 0.0); _vRdCell = Rows(_vRdCell, keep, add, 1, -1);
        _vCargo = Rows(_vCargo, keep, add, nr, 0.0); _vHaul = Rows(_vHaul, keep, add, 1, HaulNone); _vHaulFrom = Rows(_vHaulFrom, keep, add, 1, ""); _vHaulTo = Rows(_vHaulTo, keep, add, 1, "");
        _vHaulT = Rows(_vHaulT, keep, add, 1, 0.0); _vSamples = Rows(_vSamples, keep, add, 1, 0);
        RidersFit(); _vMate = Rows(_vMate, keep, add, MateMax, -1); _vBoardS = Rows(_vBoardS, keep, add, 1, 0.0);
        _vPath = Rows(_vPath, keep, add, 1, null); _vPlan = Rows(_vPlan, keep, add, 1, null);
        for (int i = 0; i < _cRide.Length; i++) if (_cRide[i] >= 0) _cRide[i] = keep.IndexOf(_cRide[i]);
        if (_trackXY.Length == 0) _trackXY = new double[(int)VR.Need("track_max_points") * 2];
    }

    /// <summary>A pad that brings a vehicle stands: the vehicle is on it, charged. Its mass is the kit's (the ledger counts it in the building).</summary>
    void AddVehicle(string kind, int pad)
    {
        var m = M;
        int v = VehicleCount, n = 1;
        while (Array.IndexOf(_vId, $"{kind}-{n}") >= 0) n++;
        VehicleRows(Enumerable.Range(0, v).ToList(), 1);
        _vKind[v] = kind; _vId[v] = $"{kind}-{n}"; _vHome[v] = m.BId[pad]; _vSite[v] = m.BSite[pad];
        _vCharge[v] = BatteryJ(m.Data.Vehicles[kind]); _vE0 += _vCharge[v];
        Dock(v, pad);
        _vTx[v] = _vX[v]; _vTy[v] = _vY[v];
        WarmDriveMaps();
    }

    /// <summary>The vehicle that came with pad b (its home, of the kind the pad brings), or -1.</summary>
    int BroughtBy(int b)
    {
        if (M.Data.Buildings[M.BKind[b]].Special?.Brings is not { } kind) return -1;
        for (int v = 0; v < VehicleCount; v++) if (_vKind[v] == kind && _vHome[v] == M.BId[b]) return v;
        return -1;
    }

    /// <summary>Its pad is coming down: is vehicle v home, to go back in the crate with it? One standing out on the map with nothing to do is called in.</summary>
    bool HomeToPack(int v)
    {
        if (IdleAtHome(v)) return true;
        if (_vMode[v] == VOut && _vHaul[v] == HaulNone && _vTrip[v] != TripHome && (_vAboard[v] || KindOf(v).Seat == null)) { _vTrip[v] = TripHome; _vRouteN[v] = 0; _vWhy[v] = 0; StartLeg(v, _time); }
        return false;
    }

    /// <summary>Its pad is taken down: the vehicle goes back in the kit. What it carries goes to the base's stores (spilled if they are full), its charge is lost.</summary>
    void RemoveVehicle(int v)
    {
        var m = M; int nr = m.ResId.Length;
        for (int r = 0; r < nr; r++)
        {
            double kg = _vCargo[v * nr + r];
            if (kg <= 0) continue;
            int n = m.SiteNet[_vSite[v], r];
            double put = Math.Min(kg, m.NetFinite[n] ? Math.Max(0, m.NetCap[n] - NetLevelNow(n)) : 0);
            if (put > 0) PutInNetByRoom(n, put);
            if (kg > put) _vented[_spillVent] += kg - put;
            _haulTippedKg += kg; _vCargo[v * nr + r] = 0;
        }
        SitesBroughtHome(v); // what a known site gave is unloaded first (Expeditions.cs)
        _vELoss += _vCharge[v]; _vCharge[v] = 0;
        Plan.Give(new KeepSurveyOrder(_vId[v], false, 0));   // the next one to bear its name starts afresh
        var keep = Enumerable.Range(0, VehicleCount).Where(u => u != v).ToList();
        VehicleRows(keep, 0);
    }

    int VehicleCount => _vKind.Length;
    VehicleDef KindOf(int v) => M.Data.Vehicles[_vKind[v]];
    int RouteMax => _routeMax > 0 ? _routeMax : _routeMax = VehicleCount > 0 ? (int)VR.Need("route_max_points") : 0;

    RoutePlanner.Car CarOf(int v)
    {
        _cars ??= new Dictionary<string, RoutePlanner.Car>(StringComparer.Ordinal);
        if (!_cars.TryGetValue(_vKind[v], out var c)) _cars[_vKind[v]] = c = new RoutePlanner.Car(KindOf(v), VR, M.Data.Law("mars_gravity"));
        return c;
    }

    static double BatteryJ(VehicleDef d) => d.Battery is { } b ? b.Need("capacity_kwh") * 3.6e6 : 0;
    static double Eta(VehicleDef d) => d.Battery is { } b ? Math.Sqrt(b.Need("round_trip")) : 1;

    /// <summary>The vehicle stands nose-in on pad building b's bay.</summary>
    void Dock(int v, int b)
    {
        var m = M;
        var dk = RoutePlanner.DockOf(m.Data.Buildings[m.BKind[b]], m.BX[b], m.BY[b], m.BRot[b]);
        _vX[v] = dk.Bay.X; _vY[v] = dk.Bay.Y; _vH[v] = dk.Bay.H;
        _vMode[v] = VDocked; _vAt[v] = m.BId[b];
        SamplesHandedIn(v);   // the samples aboard go to the lab (Tech.cs)
    }

    /// <summary>A parking spot for vehicle v when every pad of its site is taken: a row beside the site's first pad's mouth.</summary>
    (double X, double Y, double H) ParkSpot(int v, int site)
    {
        var m = M;
        int first = -1;
        for (int k = 0; k < m.DkBuilding.Length && first < 0; k++) if (m.DkSite[k] == site) first = m.DkBuilding[k];
        double gap = VR.Need("park_spacing_m");
        int slot = 0;
        for (int u = 0; u < v; u++) if (_vSite[u] == site) slot++;
        if (first < 0) { int h = m.SiteHome[site]; return (m.BX[h] - 30 - slot * gap, m.BY[h] - 30, 0); }
        var dk = RoutePlanner.DockOf(m.Data.Buildings[m.BKind[first]], m.BX[first], m.BY[first], m.BRot[first]);
        double hx = Math.Cos(dk.Bay.H), hy = Math.Sin(dk.Bay.H);
        // across the lane's line, beside its mouth, a row going away from the pad, nose towards the lane
        double sx = -hy, sy = hx;
        double side = m.BHalfX[first] + gap * (slot + 1);
        return (dk.MouthX - hx * 6 + sx * side, dk.MouthY - hy * 6 + sy * side, dk.Bay.H);
    }

    /// <summary>The parking spot vehicle v can drive to: its own in the row, else the next along it, else the open ground nearest to it
    /// (buildings may have closed the row since the start).</summary>
    (double X, double Y) OpenParkSpot(int v)
    {
        var m = M;
        var (x0, y0, h) = ParkSpot(v, _vSite[v]);
        var map = m.Drive(KindOf(v).Drive.Need("max_slope_deg"));
        double gap = VR.Need("park_spacing_m"), ax = -Math.Sin(h) * gap, ay = Math.Cos(h) * gap;
        for (int k = 0; k < 8; k++)
        {
            double x = x0 + ax * k, y = y0 + ay * k;
            if (!map.CoarseOpen(map.CoarseCell(x, y))) continue;
            bool held = false;
            for (int u = 0; u < VehicleCount && !held; u++) held = u != v && _vMode[u] != VDriving && Math.Abs(_vX[u] - x) + Math.Abs(_vY[u] - y) < gap * 0.8;
            if (!held) return (x, y);
        }
        return map.NearestOpen(x0, y0) is var o and >= 0 ? map.CoarseCentre(o) : (x0, y0);
    }

    // =============================================================================================
    // orders (inputs phase)
    // =============================================================================================

    void VehicleOrderTaken(Order o)
    {
        int v = o switch { VehicleRouteOrder r => Array.IndexOf(_vId, r.VehicleId), VehicleGoOrder g => Array.IndexOf(_vId, g.VehicleId), VehicleHomeOrder h => Array.IndexOf(_vId, h.VehicleId), _ => -1 };
        if (v < 0) return;
        int max = RouteMax;
        _vHaul[v] = HaulNone; _vHaulFrom[v] = ""; _vHaulTo[v] = "";   // the player's word ends a haul (what is aboard stays aboard)
        switch (o)
        {
            case VehicleRouteOrder r:
            {
                var pts = VehicleRouteOrder.Points(r.Route);
                int n = Math.Min(max, pts.Count);
                if (n == 0) return;
                for (int k = 0; k < n; k++) { _vRoute[(v * max + k) * 2] = pts[k].X; _vRoute[(v * max + k) * 2 + 1] = pts[k].Y; }
                _vRouteN[v] = n; _vTrip[v] = TripSurvey; _vWhy[v] = 0;
                break;
            }
            case VehicleGoOrder g:
                (_vRoute[v * max * 2], _vRoute[v * max * 2 + 1]) = SiteOrSpot(v, g.X, g.Y); _vRouteN[v] = 1; _vTrip[v] = TripGo; _vWhy[v] = 0;
                break;
            case VehicleHomeOrder:
                if (_vMode[v] is VDocked || (_vMode[v] == VParked && _vTrip[v] == TripNone && NearHome(v))) { _vTrip[v] = TripNone; return; }
                _vTrip[v] = TripHome; _vRouteN[v] = 0; _vWhy[v] = 0;
                break;
        }
        // told in the dark, with nobody aboard: it leaves at first light (nobody can be back in time from a night's drive)
        DawnFit();
        _vDawn[v] = _vTrip[v] is TripSurvey or TripGo && !_vAboard[v] && KindOf(v) is { Seat: not null, DrivesAtNight: false } && Dark() ? (byte)1 : (byte)0;
        // already moving or out with its driver: the new trip starts from where it is, now
        if (_vAboard[v] || KindOf(v).Seat == null) StartLeg(v, _time);
    }

    void DawnFit() { if (_vDawn.Length != VehicleCount) Array.Resize(ref _vDawn, VehicleCount); }

    /// <summary>The sun is too low to drive by (rules.dark_sun_deg).</summary>
    bool Dark() => Rates.SunElevationDeg(M.Data, _time / M.SolS, LocalHour) < VR.Need("dark_sun_deg");

    /// <summary>VehicleMorningOrder: a trip nobody has set off on yet waits for the next first light.</summary>
    void TripWaits(string id)
    {
        int v = Array.IndexOf(_vId, id);
        if (v < 0 || _vTrip[v] is not (TripSurvey or TripGo) || _vAboard[v] || KindOf(v) is not { Seat: not null, DrivesAtNight: false }) return;
        DawnFit();
        _vDawn[v] = Dark() ? (byte)1 : (byte)2;
    }

    /// <summary>Has first light come for the trip that waits for it?</summary>
    void DawnStep(int v)
    {
        if (_vDawn[v] == 0) return;
        if (_vTrip[v] == TripNone || _vAboard[v]) { _vDawn[v] = 0; return; }
        if (Dark()) _vDawn[v] = 1; else if (_vDawn[v] == 1) _vDawn[v] = 0;
    }

    /// <summary>The daylight a driver has tomorrow (s): from first light, or getting up if that is later, till dark. Looked up once a sol.</summary>
    double DayS()
    {
        int sol = (int)(_time / M.SolS);
        if (sol == _daySol) return _dayS;
        _daySol = sol;
        double half = Rates.HoursToDark(M.Data, sol + 1.0, 12, VR.Need("dark_sun_deg"));   // the sun is as high as long before noon as after it
        return _dayS = Math.Max(0, 12 + half - Math.Max(12 - half, _sleepTo)) / 24 * M.SolS;
    }
    [NotSaved] int _daySol = -1;
    [NotSaved] double _dayS;

    /// <summary>Keep surveying: a radar vehicle home with nothing to do goes round the nearest orbital hint nobody has settled, if it can be back with its
    /// reserve and before dark. One whose last survey was cut short or left points out takes the next hint first, so a hint it cannot get to never
    /// holds it up for good.</summary>
    void SurveyDue(string id)
    {
        int v = Array.IndexOf(_vId, id);
        if (v < 0 || _tripsHold || !IdleAtHome(v) || KindOf(v).Sensor("ground_radar") == null || KindOf(v).KeepsToTracks) return;
        if (Plan.IceHunt is { } hunt && LocalHour < CD.HolesWaitH && HoleFar(hunt.Deposit) && !Drilled(hunt.Deposit)) return;   // people want it for the ice first
        var fog = ScoutPicture();
        var h = M.Data.Hints;
        var (battery, dark) = ReachOf(v, ToDarkS());
        if (Scout.SurveyLoop(fog.Surveyed, fog.Radar, new HashSet<int>(fog.Found.Select(f => f.Index)), _vX[v], _vY[v], Math.Min(battery, dark) * h.SurveyReachShare,
            h.SurveyDoneShare, h.SurveyRadarDoneShare, _vWhy[v] is 1 or 2 or 5 ? 1 : 0) is { } loop)
            VehicleOrderTaken(new VehicleRouteOrder(id, VehicleRouteOrder.Encode(loop)));
    }

    /// <summary>Seconds till dark (rules.dark_sun_deg).</summary>
    double ToDarkS() => Rates.HoursToDark(M.Data, _time / M.SolS, LocalHour, VR.Need("dark_sun_deg")) / 24 * M.SolS;

    /// <summary>How far out vehicle v gets and back again (m): on its charge, keeping the reserve, and before dark.</summary>
    (double Battery, double Dark) ReachOf(int v, double toDarkS, bool charged = false)
    {
        var def = KindOf(v);
        var car = CarOf(v);
        double usable = Math.Max(0, (charged ? BatteryJ(def) : _vCharge[v]) - VR.Need("reserve_frac") * BatteryJ(def));
        return (def.Battery != null ? usable / (car.FlatJPerM / Eta(def)) / 2 : double.PositiveInfinity, Math.Max(0, toDarkS - VR.Need("dark_margin_h") / 24 * M.SolS) * car.Speed / 2);
    }

    bool NearHome(int v)
    {
        bool By(int b) => Math.Abs(_vX[v] - M.BX[b]) + Math.Abs(_vY[v] - M.BY[b]) < 80;
        if (Array.IndexOf(M.BId, _vHome[v]) is var own and >= 0 && By(own)) return true;
        // every pad taken: it parks by the first of its site's, which may be across the base from its own
        for (int k = 0; k < M.DkBuilding.Length; k++) if (M.DkSite[k] == _vSite[v] && By(M.DkBuilding[k])) return true;
        return false;
    }

    // =============================================================================================
    // apply: charging, driving, radar, tracks (before the colonists walk)
    // =============================================================================================

    void Vehicles(double tEnd)
    {
        FadeWorn(tEnd);   // boots wear the ground without a single vehicle too
        int nv = VehicleCount;
        if (nv == 0) return;
        var m = M;
        if (_cRide.Length < _alive.Length) { int n0 = _cRide.Length; Array.Resize(ref _cRide, _alive.Length); for (int i = n0; i < _cRide.Length; i++) _cRide[i] = -1; }
        if (_vPath.Length != nv) Array.Resize(ref _vPath, nv);
        if (_vPlan.Length != nv) Array.Resize(ref _vPlan, nv);
        // charging: what the solver granted each pad's demand goes into the vehicle on its bay
        for (int k = 0; k < m.DkBuilding.Length; k++)
        {
            int d = m.DkDemand[k];
            double g = _r.Grant[d];
            if (g <= 0) continue;
            int v = OnDock(k);
            if (v < 0) { _vELoss += g; _vEIn += g; continue; }   // asked for a vehicle that left this tick: the post's draw is lost as heat
            double eta = Eta(KindOf(v));
            double room = BatteryJ(KindOf(v)) - _vCharge[v];
            double put = Math.Min(g * eta, room);
            _vCharge[v] += put; _vEIn += g; _vELoss += g - put;
        }
        RidersFit(); DawnFit();
        GradeRoads(tEnd);
        FadeFeet(tEnd);
        HaulStep(tEnd);
        HoleRides(tEnd);
        for (int v = 0; v < nv; v++)
        {
            RidersCheck(v);
            DawnStep(v);
            // a driver who went off to something else (a meal, bed, a player's order) frees the seat; one aboard stays
            int dr = _vDriver[v];
            if (dr >= 0 && !_vAboard[v] && (!_alive[dr] || _cJob[dr] != JobDrive || _cRide[dr] != v)) _vDriver[v] = -1;
            if (dr >= 0 && _vAboard[v] && !_alive[dr]) { _vDriver[v] = -1; _vAboard[v] = false; }
            bool driverless = KindOf(v).Seat == null;
            switch (_vMode[v])
            {
                case VDriving:
                    DriveOn(v, tEnd);
                    break;
                case VOut:
                    // loading, tipping or working out there on a haul (Haul.cs, FieldWork.cs)
                    if (_vTrip[v] == TripHaul && _vHaul[v] is HaulLoad or HaulTip or HaulPack or HaulUnload or HaulSite or HaulBlade) { if (_vAboard[v] || driverless) { HaulWork(v, tEnd); WorkAfoot(v, tEnd); } break; }
                    // a known site worked out: home with what came of it (Expeditions.cs)
                    if (WorkSite(v, m.Dt)) { _vTrip[v] = TripHome; _vWhy[v] = 0; StartLeg(v, _time); break; }
                    // waiting out on the map with its driver: home at their bedtime, or on to a new trip
                    if (_vTrip[v] != TripNone && (_vAboard[v] || driverless)) { if (!WaitsForDrillers(v, tEnd)) StartLeg(v, _time); }
                    else if (_vAboard[v] && (IsNight(LocalHourAt(tEnd)) || _vDriver[v] >= 0 && OwnNight(_vDriver[v], tEnd))) { _vTrip[v] = TripHome; StartLeg(v, _time); }
                    break;
                default:
                    if (_vTrip[v] != TripNone && (_vAboard[v] || driverless) && !WaitsForRiders(v, tEnd)) StartLeg(v, _time);
                    break;
            }
        }
    }

    /// <summary>The vehicle standing on dock k's bay, or -1.</summary>
    int OnDock(int k)
    {
        string id = M.BId[M.DkBuilding[k]];
        for (int v = 0; v < VehicleCount; v++) if (_vMode[v] == VDocked && _vAt[v] == id) return v;
        return -1;
    }

    /// <summary>What dock k's pad asks this tick: its vehicle's charge, as far as the post, the vehicle's charger and the room in its battery let.</summary>
    double DockAskJ(int k, double dt)
    {
        int v = OnDock(k);
        if (v < 0 || Stopped(M.DkBuilding[k])) return 0;
        var def = KindOf(v);
        if (def.Battery is not { } bat) return 0;
        double room = (BatteryJ(def) - _vCharge[v]) / Eta(def);
        return Math.Max(0, Math.Min(Math.Min(M.DkChargeW[k], bat.Need("charge_kw") * 1000) * dt, room));
    }

    /// <summary>Plans vehicle v's next leg from where it stands at time t, for its trip; nothing to do: it stays.</summary>
    void StartLeg(int v, double t)
    {
        var m = M;
        var car = CarOf(v);
        int max = RouteMax;
        // where it starts: on a bay it backs straight out down the lane first
        double rev = 0;
        if (_vMode[v] == VDocked && Array.IndexOf(m.BId, _vAt[v]) is var pb and >= 0)
        {
            var pd = m.Data.Buildings[m.BKind[pb]];
            rev = pd.FootprintD - (pd.Special?.Need("bay_m") ?? 0) / 2 + car.R * 0.25;
        }
        if (_vTrip[v] == TripHaul && _vHaul[v] is not (HaulOut or HaulDrop or HaulPackOut or HaulKitOut or HaulBladeOut)) { _vHaul[v] = HaulNone; _vTrip[v] = TripHome; }
        if (_vTrip[v] == TripHaul)
        {
            // a haul's leg: to the pickup (or the pad a kit is on), or to the building it tips into (or the site), stopping beside it
            int hb = Array.IndexOf(m.BId, _vHaul[v] is HaulOut or HaulPackOut ? _vHaulFrom[v] : _vHaulTo[v]);
            if (hb < 0) { _vHaul[v] = HaulNone; _vTrip[v] = TripHome; }
            else { var (sx, sy) = HaulSpot(v, hb); _vRoute[v * max * 2] = sx; _vRoute[v * max * 2 + 1] = sy; _vRouteN[v] = 1; }
        }
        bool points = _vTrip[v] is TripSurvey or TripGo or TripHaul;
        bool home = _vTrip[v] is TripSurvey or TripHome or TripPark;
        if (!points && !home) return;
        double back = BackIn(v, t);
        // the leg starts a tick from now: it is planned off the sim thread meanwhile (a 2-3 km leg takes tens of ms), the vehicle waits
        // where it stands; the same numbers plan the same leg however long the planning takes, so a run stays deterministic
        _vLx[v] = _vX[v]; _vLy[v] = _vY[v]; _vLh[v] = _vH[v]; _vLt[v] = t + Math.Max(PlanWaitS, back); _vLRev[v] = rev; _vLDone[v] = 0;
        _vLPoints[v] = points; _vLHome[v] = home;
        if (home) PickHome(v);
        if (_vTrip[v] == TripPark) { _vAt[v] = ""; var (px, py) = OpenParkSpot(v); _vLPx[v] = px; _vLPy[v] = py; }
        PlanAsync(v);
        if (_vMode[v] == VDocked) _vAt[v] = home ? _vAt[v] : "";
        _vMode[v] = VDriving;
    }

    /// <summary>May vehicle v take this pad: nothing stands on it or heads for it, and no vehicle that calls it home is out on a trip and
    /// coming back to it (where two share a home, the first of them has the say).</summary>
    bool PadFree(string id, int v)
    {
        for (int u = 0; u < VehicleCount; u++)
        {
            if (u == v) continue;
            if (_vAt[u] == id && (_vMode[u] == VDocked || (_vMode[u] == VDriving && _vLHome[u]))) return false;
            bool outNow = _vMode[u] == VOut || (_vMode[u] == VDriving && _vTrip[u] != TripPark);
            if (outNow && _vHome[u] == id && (_vHome[v] != id || u < v)) return false;
        }
        return true;
    }

    /// <summary>A vehicle that could not get through to a pad and stopped where it was tries once more at first light, if its pad is free
    /// (it used to stand there for good).</summary>
    void RetryHome(double tEnd)
    {
        if (_tripsHold || IsNight(LocalHourAt(tEnd)) || !IsNight(LocalHourAt(tEnd - M.Dt))) return;
        for (int v = 0; v < VehicleCount; v++)
            if (_vMode[v] == VParked && _vTrip[v] == TripNone && _vWhy[v] == 2 && _vAt[v].Length == 0 && _vDriver[v] < 0 && Array.IndexOf(M.BId, _vHome[v]) >= 0 && PadFree(_vHome[v], v))
            { _vTrip[v] = TripHome; _vRouteN[v] = 0; }
    }

    /// <summary>Where vehicle v goes home to: its own pad if no other vehicle stands on it or heads for it, else any free pad of its site,
    /// else a parking spot. Sets _vAt (the pad, or "") and the parking spot.</summary>
    void PickHome(int v)
    {
        var m = M;
        bool Free(string id) => PadFree(id, v);
        int own = Array.IndexOf(m.BId, _vHome[v]);
        string pick = "";
        if (own >= 0 && m.BDock[own] >= 0 && Free(_vHome[v])) pick = _vHome[v];
        else
            for (int k = 0; k < m.DkBuilding.Length && pick.Length == 0; k++)
                if (m.DkSite[k] == _vSite[v] && Free(m.BId[m.DkBuilding[k]])) pick = m.BId[m.DkBuilding[k]];
        _vAt[v] = pick;
        if (pick.Length == 0) { var (px, py) = OpenParkSpot(v); _vLPx[v] = px; _vLPy[v] = py; }
    }

    /// <summary>Starts planning vehicle v's leg on a worker thread from its leg's numbers as they stand now; the first tick that drives it
    /// takes the answer (waiting only if it is not in yet). The home pad's distance field is made there too, for the reserve check.</summary>
    void PlanAsync(int v)
    {
        if (_vPath.Length != VehicleCount) Array.Resize(ref _vPath, VehicleCount);
        if (_vPlan.Length != VehicleCount) Array.Resize(ref _vPlan, VehicleCount);
        _vPath[v] = null;
        var plan = PlanInputs(v);
        var home = HomeGoalOf(v);
        _vPlan[v] = Task.Run(() => { var path = plan(); var (map, goal) = home(); if (goal >= 0) map.Field(goal); return path; });
    }

    /// <summary>Seconds a vehicle waits for its leg's plan before it sets off (rules.plan_ticks ticks).</summary>
    double PlanWaitS => VR.Need("plan_ticks") * M.Dt;

    /// <summary>Makes each vehicle kind's driving map for this layout on a worker thread (the first leg would otherwise make it).</summary>
    void WarmDriveMaps()
    {
        if (VehicleCount == 0) return;
        var m = M;
        var slopes = new HashSet<double>();
        for (int v = 0; v < VehicleCount; v++) slopes.Add(KindOf(v).Drive.Need("max_slope_deg"));
        foreach (double sl in slopes) Task.Run(() => m.Drive(sl));
    }

    /// <summary>The leg from its saved start (a pure function of the map, the layout and those numbers: a load plans the same leg).</summary>
    DrivePath PlanLeg(int v) => PlanInputs(v)();

    /// <summary>Vehicle v's leg as a function of values read now (safe to run on another thread while the colony steps on).</summary>
    Func<DrivePath> PlanInputs(int v)
    {
        var m = M;
        var car = CarFor(v);
        int max = RouteMax;
        var pts = new List<(double X, double Y)>();
        if (_vLPoints[v]) for (int k = 0; k < _vRouteN[v]; k++) pts.Add((_vRoute[(v * max + k) * 2], _vRoute[(v * max + k) * 2 + 1]));
        DockTarget? dock = null;
        if (_vLHome[v])
        {
            int b = Array.IndexOf(m.BId, _vAt[v]);
            if (b >= 0 && m.BDock[b] >= 0) dock = RoutePlanner.DockOf(m.Data.Buildings[m.BKind[b]], m.BX[b], m.BY[b], m.BRot[b]);
            else pts.Add((_vLPx[v], _vLPy[v]));
        }
        double slope = KindOf(v).Drive.Need("max_slope_deg");
        var start = new Pose(_vLx[v], _vLy[v], _vLh[v]);
        double rev = _vLRev[v];
        var roads = Roads();
        var marks = MarksBefore(_vLt[v] - PlanWaitS);
        return () => RoutePlanner.Plan(m.Drive(slope), car, start, rev, pts, dock, roads, marks);
    }

    DrivePath PathOf(int v)
    {
        if (_vPath.Length != VehicleCount) Array.Resize(ref _vPath, VehicleCount);   // a loaded colony: legs are planned again from their saved starts
        if (_vPath[v] != null) return _vPath[v]!;
        if (v < _vPlan.Length && _vPlan[v] is { } task) { _vPlan[v] = null; return _vPath[v] = task.Result; }
        return _vPath[v] = PlanLeg(v);
    }

    /// <summary>The leg if it is planned already (the picture never waits for a plan), else null.</summary>
    DrivePath? PathIfReady(int v)
    {
        if (v < _vPath.Length && _vPath[v] != null) return _vPath[v];
        if (v < _vPlan.Length && _vPlan[v] is { IsCompletedSuccessfully: true } task) return task.Result;
        return null;
    }

    /// <summary>The driving map and the coarse cell of vehicle v's home pad's mouth (the reserve check's field), -1 if no home pad.</summary>
    /// (A function of values read now: it runs on the worker thread with the plan.)
    Func<(DriveMap Map, int Goal)> HomeGoalOf(int v)
    {
        var m = M;
        double slope = KindOf(v).Drive.Need("max_slope_deg");
        string home = _vHome[v];
        return () =>
        {
            var map = m.Drive(slope);
            int b = Array.IndexOf(m.BId, home);
            if (b < 0) return (map, -1);
            var dk = RoutePlanner.DockOf(m.Data.Buildings[m.BKind[b]], m.BX[b], m.BY[b], m.BRot[b]);
            return (map, MouthCell(map, dk));
        };
    }

    /// <summary>The coarse cell a pad's lane opens on, or the open one nearest to it.</summary>
    static int MouthCell(DriveMap map, DockTarget dk) => map.CoarseCell(dk.MouthX, dk.MouthY) is var c && map.CoarseOpen(c) ? c : map.NearestOpen(dk.MouthX, dk.MouthY);

    /// <summary>One tick of a moving vehicle: along its leg to tEnd, its battery, radar, explored fog and tracks; the leg's end.</summary>
    void DriveOn(int v, double tEnd)
    {
        if (tEnd <= _vLt[v]) return;   // the leg starts next tick (being planned)
        var def = KindOf(v);
        bool loaded = v >= _vPath.Length || _vPath[v] == null && (v >= _vPlan.Length || _vPlan[v] == null);
        var path = PathOf(v);
        // a save from a version that planned this leg another way: it would jump onto the new route. It goes on from where it stands
        if (loaded && _vLDone[v] > 0 && OffPath(v, path.PoseAt(_vLDone[v]))) { ReplanLeg(v, Along(v, path), _time); return; }
        double from = _vLDone[v], to = Math.Min(path.Duration, tEnd - _vLt[v]);
        if (to < from) to = from;
        double drawn = (path.EnergyAt(to) - path.EnergyAt(from)) / Eta(def);
        if (def.Battery != null)
        {
            double take = Math.Min(drawn, _vCharge[v]);
            _vCharge[v] -= take; _vEOut += take * Eta(def); _vELoss += take * (1 - Eta(def));
        }
        // what it passed this tick: radar strip, explored ground, tracks (a point every few metres)
        var (k0, _) = path.At(from);
        var (k1, _) = path.At(to);
        var pose = path.PoseAt(to);
        Sweep(v, path, k0, k1, pose);
        _vOdo[v] += Math.Max(0, Dist(path, k0, k1));
        _vX[v] = pose.X; _vY[v] = pose.Y; _vH[v] = pose.H;
        _vLDone[v] = to;
        if (_vAboard[v] && _vDriver[v] is var dr and >= 0) { _cX0[dr] = _cX1[dr] = pose.X; _cY0[dr] = _cY1[dr] = pose.Y; _cT0[dr] = _cT1[dr] = tEnd; }
        MatesMove(v, pose, tEnd);
        if (to >= path.Duration)
        {
            EndLeg(v, path, tEnd);
            return;
        }
        // out on a route, not yet heading home: turn for home when the way back would spend the reserve
        if (_vLPoints[v] && _vLHome[v] && (def.Battery != null && !HomeFits(v) || RideAirLow(v)))
        {
            _vWhy[v] = 1;
            _vTrip[v] = TripHome;
            StartLeg(v, tEnd);
        }
    }

    static double Dist(DrivePath p, int k0, int k1)
    {
        double d = 0;
        for (int k = k0; k < k1 && k + 1 < p.Count; k++) d += Math.Sqrt((p.X[k + 1] - p.X[k]) * (p.X[k + 1] - p.X[k]) + (p.Y[k + 1] - p.Y[k]) * (p.Y[k + 1] - p.Y[k]));
        return d;
    }

    /// <summary>Is there enough charge to get home from here and keep the reserve? (The coarse field's distance home, times the weave.)</summary>
    bool HomeFits(int v)
    {
        var def = KindOf(v);
        double reserve = VR.Need("reserve_frac") * BatteryJ(def);
        return _vCharge[v] - reserve >= HomeJ(v, _vX[v], _vY[v]);
    }

    /// <summary>Battery energy (J) to drive home from (x, y), at the flat rate on loose ground.</summary>
    double HomeJ(int v, double x, double y) => HomeM(v, x, y) * CarFor(v).FlatJPerM / Eta(KindOf(v));

    /// <summary>The drive home from (x, y) in metres: the home pad's shared field, times rules.home_detour. On loose ground: what a road saves is margin.</summary>
    double HomeM(int v, double x, double y)
    {
        var m = M;
        var def = KindOf(v);
        var map = m.Drive(def.Drive.Need("max_slope_deg"));
        int b = Array.IndexOf(m.BId, _vHome[v]);
        if (b < 0) return 0;
        var dk = RoutePlanner.DockOf(m.Data.Buildings[m.BKind[b]], m.BX[b], m.BY[b], m.BRot[b]);
        var f = map.Field(MouthCell(map, dk));
        int c = map.CoarseCell(x, y);
        double dist = c >= 0 && !float.IsPositiveInfinity(f[c]) ? f[c] : Math.Sqrt((x - dk.MouthX) * (x - dk.MouthX) + (y - dk.MouthY) * (y - dk.MouthY));
        return dist * VR.Need("home_detour") + m.Data.Buildings[m.BKind[b]].FootprintD;
    }

    void EndLeg(int v, DrivePath path, double tEnd)
    {
        var m = M;
        _vPath[v] = null;
        if (!path.Through)
        {
            _vWhy[v] = 2;
            _vHaul[v] = HaulNone; _vHaulFrom[v] = ""; _vHaulTo[v] = "";
            // could not get through: home if it was not already trying; else it stops here and its driver walks home
            if (!_vLHome[v] || _vLPoints[v]) { _vTrip[v] = TripHome; StartLeg(v, tEnd); return; }
            _vTrip[v] = TripNone; _vMode[v] = VParked; _vAt[v] = "";
            GetOff(v, tEnd);
            return;
        }
        if (_vLHome[v])
        {
            if (path.Docks && Array.IndexOf(m.BId, _vAt[v]) is var b and >= 0) Dock(v, b);
            else { _vMode[v] = VParked; _vAt[v] = ""; }
            if (_vWhy[v] == 0) _vWhy[v] = (byte)(_vLPoints[v] && path.Missed > 0 ? 5 : 3);
            _vTrip[v] = TripNone; _vRouteN[v] = 0;
            if (_vAboard[v] && _vDriver[v] >= 0) NoteSmall(LogKind.Drove, KindOf(v).Name, _vDriver[v]);
            SitesBroughtHome(v);
            GetOff(v, tEnd);
            return;
        }
        // a haul: it loads or tips here (Haul.cs)
        if (_vTrip[v] == TripHaul)
        {
            _vMode[v] = VOut; _vHaulT[v] = tEnd;
            _vHaul[v] = _vHaul[v] switch { HaulOut => HaulLoad, HaulPackOut => HaulPack, HaulKitOut => HaulUnload, HaulBladeOut => HaulBlade, _ => HaulTip };
            return;
        }
        // a spot: it waits there with its driver
        _vMode[v] = VOut; _vTrip[v] = TripNone; _vWhy[v] = 3;
    }

    /// <summary>The driver gets off where the vehicle stands, outside, and goes back to their own day (in through the lock).</summary>
    void GetOff(int v, double t)
    {
        MatesOff(v, t);
        int i = _vDriver[v];
        _vDriver[v] = -1;
        if (i < 0 || !_vAboard[v]) { _vAboard[v] = false; return; }
        _vAboard[v] = false;
        if (_alive[i]) OffAt(i, v, t, 0);
    }

    /// <summary>Colonist i stands beside vehicle v, place paces back from the driver's door, and is their own again.</summary>
    void OffAt(int i, int v, double t, int place)
    {
        double hx = Math.Cos(_vH[v]), hy = Math.Sin(_vH[v]);
        double w = KindOf(v).FootprintW / 2 + 0.8, back = place * 0.9;
        Stand(i, _vX[v] - hy * w - hx * back, _vY[v] + hx * w - hy * back, t);
        _cOut[i] = true; _cRide[i] = -1;
        _cJob[i] = JobNone; _cFor[i] = -1; _cByYou[i] = -1;
        _cAt[i] = Anchor(v); _cGoal[i] = HomeOf(i); _cStay[i] = t;
        _cNext[i] = t;
    }

    /// <summary>The outdoor building a driver walks to on the way to vehicle v (its home pad, else the site's lock): their walk ends at the vehicle's door.</summary>
    int Anchor(int v)
    {
        var m = M;
        int b = Array.IndexOf(m.BId, _vAt[v].Length > 0 ? _vAt[v] : _vHome[v]);
        if (b >= 0) return b;
        b = Array.IndexOf(m.BId, _vHome[v]);
        if (b >= 0) return b;
        int a = m.SiteAirlock[_vSite[v]];
        return a >= 0 ? m.ABuilding[a] : m.SiteHome[_vSite[v]];
    }

    /// <summary>Where a driver climbs in: beside the vehicle's seat (its left side).</summary>
    (double X, double Y) Door(int v)
    {
        double nx = -Math.Sin(_vH[v]), ny = Math.Cos(_vH[v]);
        double w = KindOf(v).FootprintW / 2 + 0.6;
        return (_vX[v] + nx * w, _vY[v] + ny * w);
    }

    /// <summary>Colonist i at vehicle v's door: aboard; the vehicle starts its trip next tick.</summary>
    void Board(int i, int v, double t)
    {
        if (_vDriver[v] != i && IsMate(v, i)) { BoardMate(i, v, t); return; }
        _vAboard[v] = true; _vDriver[v] = i; if (v < _vBoardS.Length) _vBoardS[v] = t;
        BoardMate(i, v, t);
    }

    /// <summary>A vehicle of colonist i's site with a trip waiting and nobody to drive it, nearest first; -1 if none.</summary>
    int VehicleWanting(int i)
    {
        int best = -1; double bd = double.MaxValue;
        for (int v = 0; v < VehicleCount; v++)
        {
            if (_vSite[v] != _home[i] || _vTrip[v] == TripNone || _vDriver[v] >= 0 && MateSeat(v) < 0 || _vMode[v] == VDriving || KindOf(v).Seat == null) continue;
            if (v < _vDawn.Length && _vDawn[v] != 0) continue;   // it waits for first light
            if (_tripsHold) continue;   // a dust storm's outside hold, a flare on its way: nobody goes out to drive
            double d = Math.Abs(_vX[v] - _cX1[i]) + Math.Abs(_vY[v] - _cY1[i]);
            if (d < bd) { bd = d; best = v; }
        }
        return best;
    }

    /// <summary>The sweep of a moving vehicle over the samples it passed this tick: tracks every track_spacing_m, the explored fog round it, its radar strip.</summary>
    void Sweep(int v, DrivePath p, int k0, int k1, Pose now)
    {
        var sc = Scout;
        var def = KindOf(v);
        double spacing = VR.Need("track_spacing_m"), explore = VR.Need("explore_m");
        double strip = def.Sensor("ground_radar") is { } rad ? rad.Need("strip_m") : 0;
        bool fog = false;
        int lastCell = -1;
        for (int k = k0; k <= Math.Min(k1 + 1, p.Count - 1); k++)
        {
            double x = k <= k1 ? p.X[k] : now.X, y = k <= k1 ? p.Y[k] : now.Y;
            Wear(v, x, y);
            WearLookBy(v, x, y, k <= k1 ? p.H[k] : now.H);
            if ((x - _vTx[v]) * (x - _vTx[v]) + (y - _vTy[v]) * (y - _vTy[v]) >= spacing * spacing)
            {
                Track(v, x, y, k <= k1 ? p.H[k] : now.H);
                _vTx[v] = x; _vTy[v] = y;
                if (strip > 0 && sc.Disc(_fogRadar, true, x, y, strip, c => RadarIn(c, v)) > 0) fog = true;
            }
            int cell = sc.ExploredCell(x, y);
            if (cell != lastCell) { lastCell = cell; if (sc.Disc(_fogSeen, false, x, y, explore) > 0) fog = true; }
        }
        if (fog) { _fogVersion++; if (strip > 0) { SettleHints(v, now.X, now.Y); SamplesFromStop(v, now.X, now.Y); } }
    }

    void Track(int v, double x, double y, double h)
    {
        int cap = _trackXY.Length / 2;
        if (cap == 0) return;
        MarkTrack(v, x, y, h);
        _trackXY[_trackHead * 2] = x; _trackXY[_trackHead * 2 + 1] = y;
        _trackHead = (_trackHead + 1) % cap;
        _trackN = Math.Min(cap, _trackN + 1);
        _trackVersion++;
    }

    /// <summary>A surveyed cell newly under a radar strip: a deposit whose shape shows there is found by radar (a likely find with a tonnage guess).</summary>
    void RadarIn(int c, int v)
    {
        var sc = Scout;
        var (x, y) = sc.SurveyedCentre(c);
        for (int k = 0; k < _depRadar.Length; k++)
        {
            if (_depRadar[k] || _depFound[k] || DarkPatch(k)) continue;
            var d = sc.Deposits[k];
            if ((d.X - x) * (d.X - x) + (d.Y - y) * (d.Y - y) > d.RadiusM * d.RadiusM) continue;
            if (!sc.DepositInCell(k, c)) continue;
            RadarFound(k, v);
        }
    }

    void RadarFound(int k, int v)
    {
        _depRadar[k] = true; _depRadarSol[k] = _time / M.SolS;
        if (CD.IceHoles > 0 && Scout.Deposits[k].Family == MarsColony.World.Scouting.ShallowIce) Plan.Give(new KeepSurveyOrder(_vId[v], false, 0));   // what it was looking for: the rover's own surveys end here
        SamplesFromRadar(v, k);   // its samples ride aboard to the pad (Tech.cs)
        NoteBy(LogKind.Found, Scout.Deposits[k].Family, _vAboard[v] ? _vDriver[v] : -1);
    }

    /// <summary>A hint the radar has been round is settled, ice or no ice: a deposit whose edge the strip itself just missed is found too
    /// (the great sheet once stayed unfound with every hint on the map scanned, and HALE-9 had nowhere left to send the rover).</summary>
    void SettleHints(int v, double x, double y)
    {
        var hints = Scout.Hints;
        for (int h = 0; h < hints.Count; h++)
        {
            var q = hints[h];
            int k = q.DepositIndex;
            if (k < 0 || k >= _depRadar.Length || _depRadar[k] || _depFound[k] || (q.X - x) * (q.X - x) + (q.Y - y) * (q.Y - y) > q.RadiusM * q.RadiusM) continue;
            if (Scout.HintSurveyed(_fogRadar, q) >= M.Data.Hints.SurveyRadarDoneShare) RadarFound(k, v);
        }
    }

    /// <summary>The radar's tonnage guess for deposit k: off by up to rules.radar_tonnage_error, drawn from the map seed and the deposit (fixed per game).</summary>
    double RadarGuessKg(int k)
    {
        ulong z = WorldSeed + (ulong)(k + 1) * 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL; z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL; z ^= z >> 31;
        double u = (z >> 11) * (1.0 / 9007199254740992.0);
        return Scout.Deposits[k].WaterKg * (1 + VR.Need("radar_tonnage_error") * (2 * u - 1));
    }

    [NotSaved] TracksSnap? _tracksSnap;
    TracksSnap? TracksPicture()
    {
        if (_trackN == 0) return null;
        if (_tracksSnap is { } s && (s.Version == _trackVersion || _time - _gwMarksS < VR.Need("look_marks_s"))) return s;
        int cap = _trackXY.Length / 2;
        var pts = new double[_trackN * 2];
        int start = _trackN < cap ? 0 : _trackHead;
        for (int k = 0; k < _trackN; k++) { int q = (start + k) % cap; pts[2 * k] = _trackXY[2 * q]; pts[2 * k + 1] = _trackXY[2 * q + 1]; }
        return _tracksSnap = new TracksSnap(_trackVersion, pts, MarksPicture());
    }

    /// <summary>A relayout: moving legs are planned again from where each vehicle is (a new building may stand in the way); the walk of a
    /// driver on their way keeps its building by id (Relayout maps it).</summary>
    void VehiclesRelayout()
    {
        WarmDriveMaps();
        ReplanLegs();
    }

    /// <summary>Every leg under way planned again from where its vehicle is now: the layout changed, or the worn ground was graded.</summary>
    void ReplanLegs()
    {
        if (_vPath.Length != VehicleCount) Array.Resize(ref _vPath, VehicleCount);   // a loaded colony placing before its first tick (crashed on main too)
        for (int v = 0; v < VehicleCount; v++)
        {
            if (_vMode[v] != VDriving) { _vPath[v] = null; if (v < _vPlan.Length) _vPlan[v] = null; continue; }
            if (_vLDone[v] <= 0) { _vLt[v] = _time + PlanWaitS; PlanAsync(v); continue; }   // not off yet: the same leg, on the ground as it is now
            ReplanLeg(v, Along(v, PathOf(v)), _time);
        }
    }

    /// <summary>The sample of its path vehicle v has come to: by the clock, or the nearest to it where a save's leg is planned another way now.</summary>
    int Along(int v, DrivePath path)
    {
        var at = path.PoseAt(_vLDone[v]);
        return OffPath(v, at) ? path.Nearest(_vX[v], _vY[v]) : path.At(_vLDone[v]).K;
    }
    bool OffPath(int v, Pose at) => Math.Abs(at.X - _vX[v]) + Math.Abs(at.Y - _vY[v]) > 2 * CarOf(v).Step;

    /// <summary>Vehicle v's leg planned again from where it stands, having driven its path as far as sample k: what is left of backing off its bay,
    /// and only the points still ahead (it used to begin the whole route again each time something was built).</summary>
    void ReplanLeg(int v, int k, double t)
    {
        var path = PathOf(v);
        double backed = 0;
        for (int q = 0; q < k && backed < _vLRev[v]; q++) backed += Dist(path, q, q + 1);
        if (_vLPoints[v] && _vLHome[v])
        {
            int max = RouteMax, n = 0;
            for (int p = 0; p < _vRouteN[v]; p++)
            {
                if (p < path.PassedAt.Length && path.PassedAt[p] >= 0 && path.PassedAt[p] <= k) continue;
                (_vRoute[(v * max + n) * 2], _vRoute[(v * max + n) * 2 + 1]) = (_vRoute[(v * max + p) * 2], _vRoute[(v * max + p) * 2 + 1]);
                n++;
            }
            _vRouteN[v] = n;
        }
        _vLx[v] = _vX[v]; _vLy[v] = _vY[v]; _vLh[v] = _vH[v]; _vLt[v] = t + PlanWaitS; _vLDone[v] = 0; _vLRev[v] = Math.Max(0, _vLRev[v] - backed);
        PlanAsync(v);
    }

    /// <summary>The vehicles' energy ledger: charged in = driven out + lost + held now - held at the start.</summary>
    double VehicleEnergyError() => _vEIn - _vEOut - _vELoss - (_vCharge.Sum() - _vE0);

    // =============================================================================================
    // the picture
    // =============================================================================================

    IReadOnlyList<VehicleSnap> VehicleSnaps()
    {
        int nv = VehicleCount;
        if (nv == 0) return Array.Empty<VehicleSnap>();
        var m = M;
        var list = new List<VehicleSnap>(nv);
        double toDarkS = ToDarkS(), dayS = DayS();
        int max = RouteMax;
        for (int v = 0; v < nv; v++)
        {
            var def = KindOf(v);
            double cap = BatteryJ(def);
            DrivePath? path = _vMode[v] == VDriving ? PathIfReady(v) : null;
            var route = new double[_vRouteN[v] * 2];
            Array.Copy(_vRoute, v * max * 2, route, 0, route.Length);
            var (battReach, darkReach) = ReachOf(v, toDarkS);
            var (battDawn, darkDawn) = ReachOf(v, dayS, charged: _vMode[v] == VDocked);
            int dr = _vDriver[v];
            int home = Array.IndexOf(m.BId, _vHome[v]);
            list.Add(new VehicleSnap(_vId[v], _vKind[v], def.Name, _vX[v], _vY[v], _vH[v], VehicleStatus(v), _vCharge[v], cap)
            {
                DriverIndex = dr, DriverName = dr >= 0 ? _name[dr] : null, Aboard = _vAboard[v], DriverOut = dr >= 0 && Afoot(dr), RidersOut = Enumerable.Range(0, MateMax).Select(q => MateAboard(v, q)).Any(i => i >= 0 && Afoot(i)), HasSeat = def.Seat != null, Seats = def.Seats, Blade = def.Blade != null, Cabin = def.HasCabin, CabinFlareShare = def.HasCabin ? Rates.FlareShare(m.Data, def.CabinGcm2) : 1,
                Riders = Enumerable.Range(0, MateMax).Select(q => MateAboard(v, q)).Where(i => i >= 0).ToArray(), RiderNames = Enumerable.Range(0, MateMax).Select(q => MateAboard(v, q)).Where(i => i >= 0).Select(i => _name[i]).ToArray(),
                O2Kg = v < _vO2.Length ? _vO2[v] : 0, O2CapKg = TankCap(v), HolesAt = v < _vBore.Length ? _vBore[v] - 1 : -1,
                KeepSurvey = Plan.KeepsSurveying(_vId[v]),
                Radar = def.Sensor("ground_radar") is { } rd ? rd.Need("strip_m") : 0, OpenHintM = _vMode[v] == VDocked && def.Sensor("ground_radar") != null ? OpenHintReach(v) : double.PositiveInfinity,
                Route = route, Trip = (VehicleTrip)_vTrip[v], Moving = _vMode[v] == VDriving, Docked = _vMode[v] == VDocked, PadId = _vAt[v].Length > 0 ? _vAt[v] : null,
                Path = path, PathStartS = _vLt[v], ArriveS = path != null ? _vLt[v] + path.Duration : double.NaN,
                ReachBatteryM = battReach, ReachDarkM = darkReach, ToDarkS = toDarkS, DayS = dayS, DawnBatteryM = battDawn, DawnDarkM = darkDawn, WaitsForLight = _vTrip[v] != TripNone && v < _vDawn.Length && _vDawn[v] != 0, OdometerM = _vOdo[v],
                HomePad = _vHome[v], HomeX = home >= 0 ? m.BX[home] : _vX[v], HomeY = home >= 0 ? m.BY[home] : _vY[v],
                Model = def.Model, LengthM = def.FootprintD, WidthM = def.FootprintW, Last = (VehicleWord)_vWhy[v],
                CargoKg = CargoKg(v) + TrayAboard(v), CargoCapKg = CargoCap(v), CargoRes = TrayTrip(v) ? m.ResId[_vTRes[v] - 1] : CargoTop(v) is var ct and >= 0 ? m.ResId[ct] : null,
                CargoName = CargoTop(v) is var cn and >= 0 ? m.Data.Resources[m.ResId[cn]].Name : null,
                Waits = HaulWaitWords(v), KeepsToTracks = def.KeepsToTracks, DrivesAtNight = def.DrivesAtNight,
                TrackShare = path != null && Roads() is { } rd2 ? rd2.ShareOn(path, (int)VR.Need("track_stage")) : double.NaN,
                HaulFrom = _vHaul[v] != HaulNone ? _vHaulFrom[v] : null, HaulTo = _vHaul[v] != HaulNone ? _vHaulTo[v] : null,
            });
        }
        return list;
    }

    string VehicleStatus(int v)
    {
        if (HaulStatus(v) is { } haul) return haul;
        var def = KindOf(v);
        int dr = _vDriver[v];
        string who = dr >= 0 ? _name[dr] : "";
        return _vMode[v] switch
        {
            VDriving when _time < _vLt[v] && dr >= 0 && Afoot(dr) => "everybody climbs back in",
            VDriving when _time < _vLt[v] => "planning the route",
            VDriving when _vLHome[v] && !_vLPoints[v] => _vWhy[v] == 1 ? "heading home: battery low" : _vWhy[v] == 2 ? "heading home: could not get through" : _vWhy[v] == 4 ? "heading home: solar flare" : "heading home",
            VDriving when _vLHome[v] => PathIfReady(v) is { Missed: > 0 } rp ? $"on a survey route, leaving out {rp.Missed} point{(rp.Missed == 1 ? "" : "s")} it cannot reach" : "on a survey route",
            VDriving when v < _vBore.Length && _vBore[v] > 0 => "taking people to the ice",
            VDriving => "driving to a spot",
            VOut when v < _vBore.Length && _vBore[v] > 0 => _vTrip[v] == TripHome ? "at the ice, waiting for everybody to climb in" : "at the ice: its people are drilling",
            VOut when SiteAt(v) is var x and >= 0 => $"{who} is at work at the {Ex.Sites[x].Label.ToLowerInvariant()}",
            VOut => dr >= 0 ? $"waiting out here with {who}" : "parked out on the map",
            _ when _vTrip[v] != TripNone && v < _vDawn.Length && _vDawn[v] != 0 => "waiting for first light",
            _ when _vTrip[v] != TripNone && def.Seat != null => dr >= 0 ? $"waiting for {who} to climb in" : _tripsHold ? FlareHold || _flTold ? "waiting: outside work held for the solar flare" : "waiting: outside work held for the storm" : "waiting for a driver",
            VDocked => _vCharge[v] >= BatteryJ(def) - 1 ? "on its pad, charged" : "on its pad, charging",
            _ => _vWhy[v] == 2 ? "stopped: could not get through" : "parked: every pad taken",
        };
    }

    /// <summary>For the view's route card (any thread: a pure function of the snapshot's buildings, the map and data): what a drawn route would cost.</summary>
    public static RouteCostSnap RouteCost(GameData data, MarsColony.World.Land land, ColonySnapshot s, string vehicleId, IReadOnlyList<(double X, double Y)> points, DriveMap? map = null, bool morning = false)
    {
        var vs = s.Vehicles.FirstOrDefault(x => x.Id == vehicleId);
        if (vs == null || !data.Vehicles.TryGetValue(vs.Kind, out var def) || data.VehicleRules is not { } rules) return RouteCostSnap.None;
        var car = new RoutePlanner.Car(def, rules, data.Law("mars_gravity"));
        map ??= DriveMapFor(data, land, s, def.Drive.Need("max_slope_deg"));
        double rev = 0;
        var padB = vs.Docked && vs.PadId != null ? s.Buildings.FirstOrDefault(b => b.Id == vs.PadId) : null;
        if (padB != null && data.Buildings.TryGetValue(padB.Kind, out var pd0)) rev = pd0.FootprintD - (pd0.Special?.Need("bay_m") ?? 0) / 2 + car.R * 0.25;
        var home = s.Buildings.FirstOrDefault(b => data.Buildings.TryGetValue(b.Kind, out var bd) && bd.Special?.Kind == "vehicle_dock" && b.Id == (vs.PadId ?? "")) ??
                   s.Buildings.FirstOrDefault(b => data.Buildings.TryGetValue(b.Kind, out var bd) && bd.Special?.Kind == "vehicle_dock");
        DockTarget? dock = home != null ? RoutePlanner.DockOf(data.Buildings[home.Kind], home.X, home.Y, home.RotDeg) : null;
        var path = RoutePlanner.Plan(map, car, new Pose(vs.X, vs.Y, vs.Heading), rev, points, dock, s.Roads, s.Tracks?.Marks);
        double eta = def.Battery is { } b2 ? Math.Sqrt(b2.Need("round_trip")) : 1;
        double used = path.Energy / eta;
        // told in the dark it leaves at first light: tomorrow's daylight, and off its pad a full battery
        morning |= vs.WaitsForNext;
        double toDark = morning ? vs.DayS : vs.ToDarkS;
        double left = (morning && vs.Docked ? vs.CapacityJ : vs.ChargeJ) - used;
        double reserve = rules.Need("reserve_frac") * vs.CapacityJ;
        double margin = rules.Need("dark_margin_h") / 24 * s.SolS;
        return new RouteCostSnap(true, path.Length, path.Duration, vs.CapacityJ > 0 ? left / vs.CapacityJ : 1, left >= reserve || vs.CapacityJ <= 0,
            path.Duration <= toDark - margin, path.Through, path.Reached, path)
        { ToDarkS = toDark, Morning = morning, TrackShare = s.Roads?.ShareOn(path, (int)rules.Need("track_stage")) ?? 0 };
    }

    /// <summary>The driving map for a snapshot's buildings (the view's route card): the same rule the sim's model uses.</summary>
    public static DriveMap DriveMapFor(GameData data, MarsColony.World.Land land, ColonySnapshot s, double maxSlopeDeg, DriveMap? before = null)
    {
        var boxes = new List<TurnedBox>();
        foreach (var b in s.Buildings)
        {
            if (data.Buildings.TryGetValue(b.Kind, out var d) && d.Special?.Kind == "vehicle_dock") continue;
            boxes.Add(b.Box);
        }
        return new DriveMap(land, data.VehicleRules!, maxSlopeDeg, boxes, Model.DriveGrow(data), before);
    }
}

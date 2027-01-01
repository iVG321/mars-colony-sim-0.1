using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// Crewed hauling (vehicles design step 5, Ivo 12-20: "hauling starts crewed: a person drives a rover with a trailer, so every haul costs
/// colonist time"). No separate brain: a haul is a trip like a survey route, a want that waits for a driver who does "drive" work, and its
/// load comes off the pickup's own net through the solver (demand kind 11, in the pickup's band), like a crate off the pad.
///
/// - A haul pickup is any standing building with a store part marked haul_out (a dig site's spoil piles). A vehicle with a cargo part (a
///   store of "cargo": a trailer or a bed) that stands at home, charged enough and with daylight left, takes a haul when a pickup holds
///   rules.haul_trigger of a load and the site has room for it: out to the pickup, load, to the building that takes it (the soil oven's
///   hopper), tip, home.
/// - The load is moved with its own resources (per resource kg aboard), so the mass ledger counts it in the trailer.
/// - A loaded vehicle is heavier: its legs are planned with the trailer and the load (more energy per metre, from the same drive numbers).
/// - Pads: a vehicle parked at home (every pad taken) and low asks for a pad; a full one on a pad makes room (drives off to park).
/// Cost: a few loops over the vehicles and the pickups per tick; nothing per colonist.
/// </summary>
public sealed partial class Colony
{
    const byte TripHaul = 4, TripPark = 5;
    const byte HaulNone = 0, HaulOut = 1, HaulLoad = 2, HaulDrop = 3, HaulTip = 4;

    // ---- state (saved, copied by Clone)
    double[] _vCargo = Array.Empty<double>();   // per vehicle x resource: kg aboard
    byte[] _vHaul = Array.Empty<byte>();        // per vehicle: the haul's stage
    string[] _vHaulFrom = Array.Empty<string>(), _vHaulTo = Array.Empty<string>();
    double[] _vHaulT = Array.Empty<double>();   // when the stage began (s)
    double _haulLoadedKg, _haulTippedKg;        // everything loaded and tipped so far (the haul ledger's two ends: aboard = loaded - tipped)

    void InitHaul()
    {
        int n = VehicleCount, nr = M.ResId.Length;
        _vCargo = new double[n * nr]; _vHaul = new byte[n];
        _vHaulFrom = Enumerable.Repeat("", n).ToArray(); _vHaulTo = Enumerable.Repeat("", n).ToArray(); _vHaulT = new double[n];
    }

    void CopyHaul(Colony o)
    {
        _vCargo = (double[])o._vCargo.Clone(); _vHaul = (byte[])o._vHaul.Clone();
        _vHaulFrom = (string[])o._vHaulFrom.Clone(); _vHaulTo = (string[])o._vHaulTo.Clone(); _vHaulT = (double[])o._vHaulT.Clone();
        _packAsk = (double[])o._packAsk.Clone(); _packBy = (int[])o._packBy.Clone();
        _haulLoadedKg = o._haulLoadedKg; _haulTippedKg = o._haulTippedKg;
    }

    double CargoKg(int v)
    {
        int nr = M.ResId.Length; double s = 0;
        for (int r = 0; r < nr; r++) s += _vCargo[v * nr + r];
        return s;
    }

    double CargoCap(int v) => KindOf(v).Cargo is { } c ? c.Need("capacity_kg") : 0;

    double AllCargoKg()
    {
        double s = 0;
        foreach (double k in _vCargo) s += k;
        return s;
    }

    /// <summary>Vehicle v's driving numbers with what it pulls: its empty trailer and the load aboard (planned per leg).</summary>
    RoutePlanner.Car CarFor(int v)
    {
        var def = KindOf(v);
        double extra = (def.Cargo?.Get("trailer_kg", 0) ?? 0) + CargoKg(v) + TrayAboard(v);
        if (extra <= 0) return CarOf(v);
        double step = Math.Round(extra / 25) * 25;   // a car per 25 kg of load: a handful per kind
        _cars ??= new Dictionary<string, RoutePlanner.Car>(StringComparer.Ordinal);
        string key = _vKind[v] + "#" + step.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (!_cars.TryGetValue(key, out var c)) _cars[key] = c = new RoutePlanner.Car(def, VR, M.Data.Law("mars_gravity"), step);
        return c;
    }

    /// <summary>Where a vehicle stops to load at, or tip into, building b: beside it on the side towards the vehicle's home, rules.haul_spot_m
    /// past its footprint.</summary>
    (double X, double Y) HaulSpot(int v, int b)
    {
        var m = M;
        int home = Array.IndexOf(m.BId, _vHome[v]);
        double hx = home >= 0 ? m.BX[home] : m.SiteX[_vSite[v]], hy = home >= 0 ? m.BY[home] : m.SiteY[_vSite[v]];
        double dx = hx - m.BX[b], dy = hy - m.BY[b];
        double gap = VR.Need("haul_spot_m");
        // off the side that faces home, so the spot is off the footprint whichever way it turns
        var box = m.BBox[b];
        var (lx, ly) = box.In(dx, dy);
        var (sx, sy) = Math.Abs(lx) >= Math.Abs(ly) ? box.World(Math.Sign(lx == 0 ? 1 : lx) * (box.Hx + gap), 0) : box.World(0, Math.Sign(ly) * (box.Hy + gap));
        // a spot the drive grid has shut (buildings packed round it): the middle of the nearest open coarse cell, so the leg gets there
        var map = m.Drive(KindOf(v).Drive.Need("max_slope_deg"));
        int c = map.CoarseCell(sx, sy);
        if (!map.CoarseOpen(c) && map.NearestOpen(sx, sy) is var o and >= 0) return map.CoarseCentre(o);
        return (sx, sy);
    }

    /// <summary>The haul pickup a loading vehicle stands at (stage HaulLoad, out there with its driver), by building, or -1.</summary>
    int LoaderAt(int b)
    {
        string id = M.BId[b];
        for (int v = 0; v < VehicleCount; v++)
            if (_vHaul[v] == HaulLoad && _vMode[v] == VOut && _vHaulFrom[v] == id && !TrayTrip(v) && (_vAboard[v] || KindOf(v).Seat == null)) return v;
        return -1;
    }

    /// <summary>A pickup store's loading ask this tick (demand kind 11): its share (by what it holds) of the vehicle's loading rate, up to the
    /// room left in the cargo.</summary>
    double LoadAskKg(int h, double dt)
    {
        var m = M;
        int b = m.HsBuilding[h];
        if (Stopped(b)) return 0;
        int v = LoaderAt(b);
        if (v < 0) return 0;
        var cargo = KindOf(v).Cargo!;
        double room = Math.Max(0, cargo.Need("capacity_kg") - CargoKg(v));
        double total = Math.Min(room, cargo.Need("load_kg_h") / 3600 * dt);
        double pile = PileKg(b);
        if (pile <= 1e-9) return 0;
        return total * _level[m.HsStore[h]] / pile;
    }

    /// <summary>What building b's haul_out stores hold (kg).</summary>
    double PileKg(int b)
    {
        var m = M; double s = 0;
        for (int h = 0; h < m.HsStore.Length; h++) if (m.HsBuilding[h] == b) s += _level[m.HsStore[h]];
        return s;
    }

    /// <summary>The apply phase (from Vehicles, before the vehicles move): what the solver granted each pickup goes into the trailer loading
    /// there (a vehicle that left this tick: back on the pile); then the wants: hauls and pad swaps.</summary>
    void HaulStep(double tEnd)
    {
        var m = M;
        int nr = m.ResId.Length;
        for (int h = 0; h < m.HsStore.Length; h++)
        {
            double g = _r.Grant[m.HsDemand[h]];
            if (g <= 0) continue;
            int v = LoaderAt(m.HsBuilding[h]);
            if (v < 0) { PutInNet(m.SNet[m.HsStore[h]], g); continue; }
            _vCargo[v * nr + m.SRes[m.HsStore[h]]] += g;
            _haulLoadedKg += g;
        }
        ClearWaits();
        CratesOff();
        FieldWants(tEnd);
        TrayWants(tEnd);
        BladeWants(tEnd);
        HaulWants(tEnd);
        RetryHome(tEnd);
        PadWants(tEnd);
    }

    /// <summary>A vehicle out at its haul's pickup or drop: load until full or the pile is out, tip until empty or nothing fits; then on.</summary>
    void HaulWork(int v, double tEnd)
    {
        var m = M;
        int nr = m.ResId.Length;
        if (_vHaul[v] == HaulBlade) { BladeStep(v, tEnd); return; }
        if (FieldStage(_vHaul[v])) { FieldStep(v, tEnd); return; }
        if (TrayTrip(v)) { TrayHaulStep(v, tEnd); return; }
        var cargo = KindOf(v).Cargo!;
        double waitS = VR.Need("haul_wait_h") * 3600;
        if (_vHaul[v] == HaulLoad)
        {
            int b = Array.IndexOf(m.BId, _vHaulFrom[v]);
            bool full = CargoKg(v) >= cargo.Need("capacity_kg") - 1e-6;
            // empty: under half a tick's loading (a machine that still runs adds a little every tick)
            bool empty = b < 0 || PileKg(b) <= Math.Max(1e-6, cargo.Need("load_kg_h") / 3600 * m.Dt / 2);
            if (!full && !empty && tEnd - _vHaulT[v] < waitS) return;
            // the driver finishes what they are at out here (a panel to wipe) if the day allows
            if (b >= 0 && HasDriver(v) && WorkThere(b) && !HomeTime(v, tEnd)) return;
            if (CargoKg(v) <= 1e-6) { EndHaul(v, tEnd); return; }
            _vHaul[v] = HaulDrop; _vHaulT[v] = tEnd;
            int to = Array.IndexOf(m.BId, _vHaulTo[v]);
            if (to < 0) { EndHaul(v, tEnd); return; }
            StartLeg(v, tEnd);
            return;
        }
        if (_vHaul[v] == HaulTip)
        {
            double held = CargoKg(v);
            double amount = Math.Min(held, cargo.Need("unload_kg_h") / 3600 * m.Dt);
            double moved = 0;
            if (held > 1e-9)
                for (int r = 0; r < nr; r++)
                {
                    double have = _vCargo[v * nr + r];
                    if (have <= 0) continue;
                    int n = m.SiteNet[_vSite[v], r];
                    double put = Math.Min(Math.Min(have, amount * have / held), TipRoom(n));
                    if (put <= 0) continue;
                    PutInNetByRoom(n, put);
                    _vCargo[v * nr + r] -= put; moved += put;
                }
            _haulTippedKg += moved;
            if (CargoKg(v) > 1e-6 && (moved > 0 || tEnd - _vHaulT[v] < waitS)) return;
            // a load of dug ground brings its cores (Tech.cs); a tank of water has none
            if (CargoKg(v) <= 1e-6 && Array.IndexOf(m.BId, _vHaulFrom[v]) is var dug and >= 0 && m.Data.Buildings[m.BKind[dug]].SplitWater != null) SamplesFromDigTrip();
            EndHaul(v, tEnd);
        }
    }

    /// <summary>The haul is over (done, or nothing to load, or nowhere to tip): home with what is left aboard.</summary>
    void EndHaul(int v, double tEnd)
    {
        _vHaul[v] = HaulNone; _vHaulFrom[v] = ""; _vHaulTo[v] = "";
        _vTrip[v] = TripHome;
        StartLeg(v, tEnd);
    }

    // the pickups of this layout, each once, and what each holds when full
    [NotSaved] Model? _puFor;
    [NotSaved] int[] _puB = Array.Empty<int>();
    [NotSaved] double[] _puCap = Array.Empty<double>();

    void Pickups()
    {
        if (ReferenceEquals(_puFor, M)) return;
        var m = M; _puFor = m;
        _puB = m.HsBuilding.Distinct().ToArray();
        _puCap = _puB.Select(b => { double c = 0; for (int k = 0; k < m.HsStore.Length; k++) if (m.HsBuilding[k] == b) c += m.SCap[m.HsStore[k]]; return c; }).ToArray();
    }

    /// <summary>Hauls: each idle cargo vehicle at home, by day, with charge and daylight for the trip, takes the fullest pickup nobody else is
    /// on that holds rules.haul_trigger of its load, if the site has room for the load.</summary>
    void HaulWants(double tEnd)
    {
        var m = M;
        // a flare's hold is for people: a driverless vehicle drives on through it; a dust storm holds them all
        bool crewHeld = _tripsHold;
        if (StormHold) return;
        bool night = IsNight(LocalHourAt(tEnd));
        int nr = m.ResId.Length;
        Pickups();
        double toDarkS = double.NaN;
        for (int turn = 0; turn < 2 * VehicleCount; turn++)
        {
            // the driverless ones pick first: a load they can fetch is a day a driver keeps
            int v = turn % VehicleCount;
            var def = KindOf(v);
            if (def.Seat == null != turn < VehicleCount || night && !def.DrivesAtNight) continue;
            if (def.Cargo is not { } cargo || !IdleAtHome(v) || LateBlocked(v, tEnd) || crewHeld && def.Seat != null) continue;
            if (def.Seat == null && (Array.IndexOf(m.BId, _vHome[v]) is var pad && (pad < 0 || m.BDock[pad] < 0 || Stopped(pad)))) continue;   // its pad is coming down, or switched off
            double cap = cargo.Need("capacity_kg");
            double room = Math.Max(0, cap - CargoKg(v));
            double trigger = cargo.Get("haul_trigger", VR.Need("haul_trigger"));
            if (CargoKg(v) >= trigger * cap || CargoKg(v) > 1 && !TopsUp(v))
            {
                // a load still aboard (a haul that could not finish, a kit its site no longer wants): straight to where it fits. A smaller rest
                // rides along only if something out there tops it up: one kind of load in the trailer at a time
                int drop = DropFor(v, r => _vCargo[v * nr + r] > 0, out double free);
                if (drop < 0 || free < trigger * CargoKg(v)) { Waits(v, WaitTrailer, 0); continue; }
                _vTrip[v] = TripHaul; _vHaul[v] = HaulDrop; _vHaulFrom[v] = ""; _vHaulTo[v] = m.BId[drop]; _vHaulT[v] = tEnd; _vWhy[v] = 0;
                if (def.Seat == null) StartLeg(v, tEnd);
                continue;
            }
            int best = -1; double bestPile = 0;
            for (int h = 0; h < _puB.Length; h++)
            {
                int b = _puB[h];
                if (m.BSite[b] != _vSite[v] || Stopped(b)) continue;
                double pile = PileKg(b), pileCap = _puCap[h];
                if (pile < trigger * Math.Min(room, pileCap) || pile <= bestPile || !SameLoad(v, b)) continue;
                if (def.KeepsToTracks && !TrackLeads(v, b)) { if (_vWait.Length <= v || _vWait[v] == WaitNone) Waits(v, WaitTrack, b); continue; }
                bool taken = false;
                for (int u = 0; u < VehicleCount && !taken; u++) taken = u != v && _vTrip[u] == TripHaul && _vHaulFrom[u] == m.BId[b];
                // a driver leaves it to a driverless hauler that can fetch it: that is a day at home
                if (taken || def.Seat != null && DriverlessServes(b)) continue;
                best = b; bestPile = pile;
            }
            if (best < 0) continue;
            double load = Math.Min(room, bestPile) + CargoKg(v);
            var pileRes = new HashSet<int>();
            for (int h = 0; h < m.HsStore.Length; h++) if (m.HsBuilding[h] == best) pileRes.Add(m.SRes[m.HsStore[h]]);
            int to = DropFor(v, r => pileRes.Contains(r), out double netRoom);
            if (to < 0 || netRoom < trigger * load) { Waits(v, WaitRoom, best); continue; }
            // the trip's cost, out empty and back loaded: the straight line times the weave (a far site: the way round the rims), both ways; daylight and battery for it
            var (sx, sy) = HaulSpot(v, best);
            double d = m.BRide[best] ? HomeM(v, sx, sy) : Math.Sqrt((sx - _vX[v]) * (sx - _vX[v]) + (sy - _vY[v]) * (sy - _vY[v])) * VR.Need("home_detour");
            var empty = CarFor(v);
            double trailer = cargo.Get("trailer_kg", 0);
            var full = new RoutePlanner.Car(def, VR, m.Data.Law("mars_gravity"), trailer + load);
            double eta = Eta(def);
            double needJ = d * (empty.FlatJPerM + full.FlatJPerM) / eta;
            double timeS = 2 * d / empty.Speed + load / cargo.Need("load_kg_h") * 3600 + load / cargo.Need("unload_kg_h") * 3600;
            if (def.Battery != null && _vCharge[v] - VR.Need("reserve_frac") * BatteryJ(def) < needJ) { Waits(v, WaitCharge, best); continue; }
            if (double.IsNaN(toDarkS)) toDarkS = ToDarkS(tEnd);
            if (timeS > toDarkS && !def.DrivesAtNight) { Waits(v, WaitDark, best); continue; }
            if (_vWait.Length > v) _vWait[v] = WaitNone;
            _vTrip[v] = TripHaul; _vHaul[v] = HaulOut; _vHaulFrom[v] = m.BId[best]; _vHaulTo[v] = m.BId[to]; _vHaulT[v] = tEnd; _vWhy[v] = 0;
            if (def.Seat == null) StartLeg(v, tEnd);
        }
    }

    /// <summary>A driverless hauler of the site can fetch from pickup b: its pad is on, its last trip got through, and a track leads there.</summary>
    bool DriverlessServes(int b)
    {
        for (int u = 0; u < VehicleCount; u++)
        {
            var def = KindOf(u);
            if (def.Seat != null || def.Cargo == null || _vSite[u] != M.BSite[b] || _vWhy[u] == 2) continue;
            if (Array.IndexOf(M.BId, _vHome[u]) is var pad && (pad < 0 || M.BDock[pad] < 0 || Stopped(pad))) continue;
            if (!def.KeepsToTracks || TrackLeads(u, b)) return true;
        }
        return false;
    }

    /// <summary>Room on a base net for what a vehicle tips: up to rules.haul_fill_frac of it. The rest is kept for the base's own machines (the
    /// water recycler has to have somewhere to put what it cleans).</summary>
    double TipRoom(int n) => M.NetFinite[n] ? Math.Max(0, M.NetCap[n] * VR.Need("haul_fill_frac") - NetLevelNow(n)) : 0;

    /// <summary>Does pickup b hold what vehicle v already carries (or is the trailer empty)? Dirt and drinking water never share it.</summary>
    bool SameLoad(int v, int b)
    {
        if (CargoKg(v) <= 1) return true;
        int nr = M.ResId.Length;
        for (int r = 0; r < nr; r++)
        {
            if (_vCargo[v * nr + r] <= 1e-6) continue;
            bool held = false;
            for (int h = 0; h < M.HsStore.Length && !held; h++) held = M.HsBuilding[h] == b && M.SRes[M.HsStore[h]] == r;
            if (!held) return false;
        }
        return true;
    }

    /// <summary>Is there a pickup of vehicle v's site that would top up what it carries?</summary>
    bool TopsUp(int v)
    {
        for (int h = 0; h < M.HsStore.Length; h++) if (M.BSite[M.HsBuilding[h]] == _vSite[v] && SameLoad(v, M.HsBuilding[h])) return true;
        return false;
    }

    /// <summary>The resource most of vehicle v's load is, or -1 when it is empty.</summary>
    int CargoTop(int v)
    {
        int nr = M.ResId.Length, top = -1; double most = 1e-6;
        for (int r = 0; r < nr; r++) if (_vCargo[v * nr + r] > most) { most = _vCargo[v * nr + r]; top = r; }
        return top;
    }

    /// <summary>Where vehicle v tips a load of the resources that pass <paramref name="carries"/>: the standing building of its site (not out in the
    /// field) with the most room for them (the soil oven's hopper), and the room on those nets in all (kg); -1 if none.</summary>
    int DropFor(int v, Func<int, bool> carries, out double netRoom)
    {
        var m = M;
        int to = -1; double toRoom = 0; netRoom = 0;
        for (int r = 0; r < m.ResId.Length; r++)
        {
            if (!carries(r)) continue;
            int n = m.SiteNet[_vSite[v], r];
            netRoom += TipRoom(n);
            for (int k = m.NetStoreStart[n]; k < m.NetStoreStart[n + 1]; k++)
            {
                int j = m.NetStoreList[k], b = m.SBuilding[j];
                if (m.BField[b] || m.BState[b] != LayoutEntry.Standing) continue;
                double rj = Math.Max(0, m.SCap[j] - _level[j]);
                if (rj > toRoom) { toRoom = rj; to = b; }
            }
        }
        return to;
    }

    /// <summary>Pads: a vehicle parked at home (every pad was taken) under rules.swap_below_frac asks for a free pad; with none free, a vehicle
    /// on a pad that is charged past rules.swap_full_frac and idle drives off to park and makes room. One swap at a time per site.</summary>
    void PadWants(double tEnd)
    {
        var m = M;
        if (VehicleCount < 2 || m.DkBuilding.Length == 0 || _outsideHold || IsNight(LocalHourAt(tEnd))) return;
        for (int v = 0; v < VehicleCount; v++)
        {
            var def = KindOf(v);
            if (def.Battery == null || _vMode[v] != VParked || _vTrip[v] != TripNone || _vDriver[v] >= 0 || !NearHome(v)) continue;
            if (_vCharge[v] >= VR.Need("swap_below_frac") * BatteryJ(def)) continue;
            int site = _vSite[v];
            bool busy = false;
            for (int u = 0; u < VehicleCount && !busy; u++) busy = _vSite[u] == site && (_vTrip[u] == TripPark || (_vTrip[u] == TripHome && _vMode[u] == VParked));
            if (busy) continue;
            bool free = false;
            for (int k = 0; k < m.DkBuilding.Length && !free; k++)
            {
                if (m.DkSite[k] != site) continue;
                string id = m.BId[m.DkBuilding[k]];
                free = PadFree(id, v);
            }
            if (free) { _vTrip[v] = TripHome; _vWhy[v] = 0; continue; }
            for (int u = 0; u < VehicleCount; u++)
            {
                if (_vSite[u] != site || _vMode[u] != VDocked || _vTrip[u] != TripNone || _vDriver[u] >= 0) continue;
                var du = KindOf(u);
                if (du.Battery == null || _vCharge[u] < VR.Need("swap_full_frac") * BatteryJ(du) || du.Seat == null) continue;
                _vTrip[u] = TripPark; _vWhy[u] = 0;
                break;
            }
        }
    }

    string? HaulStatus(int v)
    {
        if (_vHaul[v] == HaulNone) return null;
        var m = M;
        int from = Array.IndexOf(m.BId, _vHaulFrom[v]), to = Array.IndexOf(m.BId, _vHaulTo[v]);
        string fromName = from >= 0 ? m.BName[from].ToLowerInvariant() : "the dig site", toName = to >= 0 ? m.BName[to].ToLowerInvariant() : "the base";
        double kg = CargoKg(v) + TrayAboard(v);
        return _vHaul[v] switch
        {
            HaulOut when _vMode[v] != VDriving => _vDriver[v] >= 0 ? $"haul: waiting for {_name[_vDriver[v]]} to climb in" : "haul: waiting for a driver",
            HaulOut => $"haul: driving out to the {fromName}",
            HaulLoad => $"haul: loading at the {fromName} ({kg:0} kg aboard)",
            HaulDrop => $"haul: bringing {kg:0} kg to the {toName}",
            HaulTip => $"haul: tipping into the {toName} ({kg:0} kg left)",
            HaulPackOut or HaulKitOut when _vMode[v] != VDriving => _vDriver[v] >= 0 ? $"field work: waiting for {_name[_vDriver[v]]} to climb in" : "field work: waiting for a driver",
            HaulPackOut => $"field work: fetching what the {toName} needs",
            HaulPack => $"field work: loading for the {toName} ({kg:0} kg aboard)",
            HaulKitOut => kg > 1 ? $"field work: bringing {kg:0} kg to the {toName}" : $"field work: driving out to the {toName}",
            HaulUnload when kg < 0.5 => $"field work: {_name[_vDriver[v]]} works on the {toName}",
            HaulUnload => $"field work: unloading at the {toName} ({kg:0} kg left)",
            HaulBladeOut when _vMode[v] != VDriving => _vDriver[v] >= 0 ? $"to level ground: waiting for {_name[_vDriver[v]]} to climb in" : "to level ground: waiting for a driver",
            HaulBladeOut => $"driving over to level the ground for the {toName}",
            HaulBlade => $"levelling the ground for the {toName}",
            HaulSite => to >= 0 && m.BWork[to] >= 0 ? $"field work: {_name[_vDriver[v]]} works on the {toName}" : $"field work: {_name[_vDriver[v]]} looks after the {toName}",
            _ => null,
        };
    }
}

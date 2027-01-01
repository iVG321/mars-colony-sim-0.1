using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// Work at a site too far to walk to (ice outpost, 12-22): past rules.ride_beyond_m from the base a colonist on foot would spend the day
/// walking and turn round at bedtime, so nobody sets off. A driver takes the haul rover instead: packs the kit at the pad (or the spares for a
/// worn part), drives out, unloads, works there as one of the site's builders until the drive home before dark is due, and comes back the next
/// day for the rest. It is a haul with other stages (Haul.cs): the packing comes off the pad's net through the solver (the site's own material
/// demand, the pad's spares demand), the work is the site's ordinary work, a repair or a panel cleaning the ordinary job.
///
/// An outpost is one stop: a well and the panels and batteries wired to it (Model.BLead) are packed for, unloaded at and worked on in one trip,
/// the first that wants something first.
///
/// A driver who waits while a trailer fills at a field building looks after it meanwhile: wipes its panels, fits spares that are there. A
/// driverless hauler does not, so an outpost still sees a person now and then.
/// Cost: the far buildings (a handful) for each idle vehicle, by day; nothing per colonist.
/// </summary>
public sealed partial class Colony
{
    const byte HaulSite = 5, HaulPackOut = 6, HaulPack = 7, HaulKitOut = 8, HaulUnload = 9;
    const byte WaitNone = 0, WaitTrack = 1, WaitDark = 2, WaitCharge = 3, WaitRoom = 4, WaitTrailer = 5, WaitBlocked = 6;

    // the spares a trailer at each site's pad asked for this tick, and whose: what is granted goes to the same one
    double[] _packAsk = Array.Empty<double>();
    int[] _packBy = Array.Empty<int>();

    // why an idle vehicle leaves something waiting out there (worked out each tick it looks, for its card)
    [NotSaved] byte[] _vWait = Array.Empty<byte>();
    [NotSaved] int[] _vWaitFor = Array.Empty<int>();

    static bool FieldStage(byte s) => s is HaulSite or HaulPackOut or HaulPack or HaulKitOut or HaulUnload;

    bool HasDriver(int v) => _vAboard[v] && _vDriver[v] >= 0;

    /// <summary>The field building whose driver is at it (working, or while the trailer loads), or -1.</summary>
    int DriverWorksAt(int v)
    {
        if (_vMode[v] != VOut || _vTrip[v] != TripHaul || !HasDriver(v)) return -1;
        return _vHaul[v] == HaulSite ? Array.IndexOf(M.BId, _vHaulTo[v]) : _vHaul[v] == HaulLoad ? Array.IndexOf(M.BId, _vHaulFrom[v]) : -1;
    }

    /// <summary>Is building b part of the outpost that trip target to stands for?</summary>
    bool SameStop(int b, int to) => to >= 0 && M.BLead[b] == M.BLead[to];

    /// <summary>The work counts (Build.cs CountWork): a driver at an outpost is a builder at the first of its sites that can go on, and what is on a
    /// trailer is on its way to the sites that lack it, in order.</summary>
    void CountFieldWork()
    {
        CountBlades();
        var m = M;
        for (int v = 0; v < VehicleCount; v++)
        {
            if (!FieldStage(_vHaul[v])) continue;
            int to = Array.IndexOf(m.BId, _vHaulTo[v]);
            if (to < 0) continue;
            bool there = DriverWorksAt(v) >= 0, seated = false;
            FillPack(v);
            foreach (int b in m.RideList)
            {
                int w = m.BWork[b];
                if (w < 0 || !SameStop(b, to)) continue;
                if (!m.WDown[w])
                    for (int k = m.WMatStart[w]; k < m.WMatEnd[w]; k++)
                    { double x = Math.Min(_packLeft[m.MRes[k]], MatRoom(k)); _mInflight[k] += x; _packLeft[m.MRes[k]] -= x; }
                if (!there || seated || !CanProgress(w)) continue;
                for (int h = HandsOf(v) - 1; h >= 0; h--) { _wBuilders[w]++; _wWorkers[w]++; _wSpeed[w] += SpiritSpeed(_hands[h]); }
                seated = true;
            }
        }
    }

    [NotSaved] double[] _packLeft = Array.Empty<double>();   // scratch: what a trailer holds that no site has been given yet, by resource

    void FillPack(int v)
    {
        int nr = M.ResId.Length;
        if (_packLeft.Length != nr) _packLeft = new double[nr];
        Array.Copy(_vCargo, v * nr, _packLeft, 0, nr);
    }

    /// <summary>The job counts (HeatWear.cs CountJobs): the driver takes the first job there that has its spares, once no site there needs hands;
    /// spares aboard are on their way.</summary>
    void CountFieldJobs()
    {
        var m = M; int nr = m.ResId.Length;
        for (int v = 0; v < VehicleCount; v++)
        {
            int at = DriverWorksAt(v), to = FieldStage(_vHaul[v]) ? Array.IndexOf(m.BId, _vHaulTo[v]) : -1;
            if (at < 0 && to < 0) continue;
            double spares = to >= 0 ? _vCargo[v * nr + m.ResSpares] : 0;
            int hands = at >= 0 ? HandsOf(v) : 0;   // each takes a job
            bool busy = at >= 0 && SiteWaits(at);
            int site = _vSite[v];
            for (int k = m.SiteJobStart[site]; k < m.SiteJobStart[site + 1]; k++)
            {
                int j = m.SiteJobList[k], b = m.JBuilding[j];
                if (b < 0 || !ByRover(b) || !SameStop(b, at >= 0 ? at : to)) continue;
                if (to >= 0 && spares > 0) { double x = Math.Min(spares, SparesShort(j)); _jInflight[j] += x; spares -= x; }
                if (at < 0 || busy || !JobOpen(j) || !SparesIn(j)) continue;
                _jCrew[j]++; _jWorkers[j]++; _jSpeed[j] += WorkSpeed(_hands[--hands]);
                busy = hands == 0;
            }
        }
    }

    /// <summary>Nobody walks there now: too far, a heavy kit still has to come on the haul rover, or a rover can take people there, now or once it is back (Rides.cs).</summary>
    bool RideNow(int b) => M.BRide[b] && (M.BField[b] || WalksFar(b) == 0);
    /// <summary>People come to it by rover: a site or an outpost too far to walk to, or a machine that stands far out (its repairs).</summary>
    bool ByRover(int b) => M.BRide[b] || M.BFar[b];
    bool KitThere(int b)
    {
        int w = M.BWork[b];
        if (w < 0) return true;
        for (int k = M.WMatStart[w]; k < M.WMatEnd[w]; k++) if (M.MAir[k] < 0 && _mHave[k] < M.MCap[k] - KitEps) return false;
        return true;
    }

    /// <summary>A site at the outpost of building b wants hands and has what it needs to go on.</summary>
    bool SiteWaits(int b)
    {
        foreach (int r in M.RideList) if (SameStop(r, b) && M.BWork[r] >= 0 && CanProgress(M.BWork[r])) return true;
        return false;
    }

    /// <summary>The vehicle packing at building pad for the outpost far building b is part of, or -1.</summary>
    int PackerFor(int b, int pad)
    {
        for (int v = 0; v < VehicleCount; v++)
            if (_vHaul[v] == HaulPack && _vMode[v] == VOut && HasDriver(v) && _vHaulFrom[v] == M.BId[pad] && SameStop(b, Array.IndexOf(M.BId, _vHaulTo[v]))) return v;
        return -1;
    }

    double PackRoomKg(int v, double dt)
    {
        var c = KindOf(v).Cargo!;
        return Math.Max(0, Math.Min(c.Need("capacity_kg") - CargoKg(v), c.Need("load_kg_h") / 3600 * dt));
    }

    /// <summary>What a vehicle packing for material k asks of its source this tick (on top of the crew on foot; demand kind 5).</summary>
    double PackAskKg(int k, double dt)
    {
        var m = M; int b = m.WBuilding[m.MWork[k]];
        if (!m.BRide[b] || m.MSource[k] < 0 || (m.MIsKit[k] && !_mKitOk[k])) return 0;
        int v = PackerFor(b, m.MSource[k]);
        // one thing at a time goes up the ramp: the first the outpost lacks
        return v < 0 || NextPack(v, b, out int pad) != k || pad != m.MSource[k] ? 0 : Math.Min(PackRoomKg(v, dt), MatRoom(k));
    }

    /// <summary>What a vehicle packing spares at a site's pad asks for this tick (demand kind 9), and which vehicle.</summary>
    double PackSparesAsk(int site, double dt, out int packer)
    {
        var m = M; packer = -1;
        if (m.SiteSparesPad[site] < 0) return 0;
        for (int v = 0; v < VehicleCount; v++)
        {
            if (_vHaul[v] != HaulPack || _vMode[v] != VOut || _vSite[v] != site || !HasDriver(v) || _vHaulFrom[v] != m.BId[m.SiteSparesPad[site]]) continue;
            int b = Array.IndexOf(m.BId, _vHaulTo[v]);
            double want = b >= 0 && NextPack(v, b, out _) < 0 ? SparesWanted(b) : 0;
            if (want <= KitEps) continue;
            packer = v;
            return Math.Min(want, PackRoomKg(v, dt));
        }
        return 0;
    }

    /// <summary>Spares the open repairs at the outpost of building b still want, past what is there and on its way.</summary>
    double SparesWanted(int b)
    {
        var m = M; double s = 0; int site = m.BSite[b];
        for (int k = m.SiteJobStart[site]; k < m.SiteJobStart[site + 1]; k++)
        { int j = m.SiteJobList[k]; if (m.JBuilding[j] is var jb and >= 0 && ByRover(jb) && SameStop(jb, b) && JobOpen(j)) s += SparesShort(j); }
        return s;
    }

    /// <summary>Granted kit or spares into the trailer (the haul ledger's loaded end).</summary>
    void PackIn(int v, int res, double kg)
    {
        if (kg <= 0) return;
        _vCargo[v * M.ResId.Length + res] += kg; _haulLoadedKg += kg;
    }

    /// <summary>Is there work a person could do at the outpost of far building b now with what is there?</summary>
    bool WorkThere(int b)
    {
        var m = M; int site = m.BSite[b];
        if (!m.BRide[b]) { int w = m.BWork[b]; if (w >= 0) return CanProgress(w); }
        else if (SiteWaits(b)) return true;
        for (int k = m.SiteJobStart[site]; k < m.SiteJobStart[site + 1]; k++)
        { int j = m.SiteJobList[k]; if (m.JBuilding[j] is var jb and >= 0 && (jb == b || ByRover(jb) && SameStop(jb, b)) && JobOpen(j) && SparesIn(j)) return true; }
        return false;
    }

    /// <summary>The first material the outpost of far building b lacks, past what vehicle v has aboard for it, that can be had: its index and
    /// the store it is packed at; -1 when no site there lacks any.</summary>
    int NextPack(int v, int b, out int pad)
    {
        var m = M; pad = -1;
        bool counted = FieldStage(_vHaul[v]);   // on its way there already: what is aboard is in the counts (CountFieldWork)
        FillPack(v);
        foreach (int r in m.RideList)
        {
            int w = m.BWork[r];
            if (w < 0 || m.WDown[w] || !SameStop(r, b)) continue;
            for (int k = m.WMatStart[w]; k < m.WMatEnd[w]; k++)
            {
                double room = MatRoom(k), have = counted ? 0 : Math.Min(_packLeft[m.MRes[k]], room);
                _packLeft[m.MRes[k]] -= have;
                if (room - have > KitEps && m.MSource[k] >= 0 && (!m.MIsKit[k] || _mKitOk[k]) && ForSiteKg(k) > KitEps) { pad = m.MSource[k]; return k; }
            }
        }
        return -1;
    }

    /// <summary>Where vehicle v would pack for the outpost of far building b: the store of the first thing it lacks that is not aboard already and
    /// can be had there; -1 for nothing to pack.</summary>
    int PackAt(int v, int b)
    {
        var m = M;
        if (NextPack(v, b, out int at) >= 0) return at;
        double aboard = FieldStage(_vHaul[v]) ? 0 : _vCargo[v * m.ResId.Length + m.ResSpares];
        int pad = m.SiteSparesPad[m.BSite[b]];
        return pad >= 0 && SparesWanted(b) - aboard > KitEps && NetLevelNow(m.SiteNet[m.BSite[b], m.ResSpares]) > KitEps ? pad : -1;
    }

    /// <summary>Does vehicle v carry something the outpost of far building b lacks?</summary>
    bool AboardFor(int v, int b)
    {
        var m = M; int nr = m.ResId.Length;
        foreach (int r in m.RideList)
        {
            int w = m.BWork[r];
            if (w < 0 || m.WDown[w] || !SameStop(r, b)) continue;
            for (int k = m.WMatStart[w]; k < m.WMatEnd[w]; k++) if (_vCargo[v * nr + m.MRes[k]] > KitEps && MatRoom(k) > KitEps) return true;
        }
        return _vCargo[v * nr + m.ResSpares] > KitEps && SparesWanted(b) > KitEps;
    }

    /// <summary>An idle crewed vehicle with a trailer, at home by day: the first far site that wants a kit or hands (sites before upkeep), if
    /// the day is long enough to get there, do some good and be back before dark.</summary>
    void FieldWants(double tEnd)
    {
        var m = M;
        if (m.RideList.Length == 0 || _tripsHold || IsNight(LocalHourAt(tEnd))) return;
        double toDarkS = ToDarkS(tEnd);
        for (int v = 0; v < VehicleCount; v++)
        {
            var def = KindOf(v);
            if (def.Seat == null || def.HasCabin && def.Cargo == null || !IdleAtHome(v) || LateBlocked(v, tEnd)) continue;
            int best = -1, bestPack = -1; bool bestSite = false;
            foreach (int b in m.RideList)
            {
                if (m.BSite[b] != _vSite[v] || Stopped(b)) continue;
                bool site = m.BWork[b] >= 0;
                if (best >= 0 && (bestSite || !site)) continue;
                if (best >= 0 && SameStop(b, best)) continue;
                bool taken = false;
                for (int u = 0; u < VehicleCount && !taken; u++) taken = u != v && FieldStage(_vHaul[u]) && SameStop(b, Array.IndexOf(m.BId, _vHaulTo[u]));
                // a trailer with another kind of load in it is emptied first (HaulWants)
                int pack = def.Cargo == null || CargoKg(v) > 1 && !AboardFor(v, b) ? -1 : PackAt(v, b);
                if (taken && pack < 0) continue;   // a second rover goes only with more to bring
                if (pack < 0 && !AboardFor(v, b) && !(WorkThere(b) && CargoKg(v) <= 1)) continue;
                // the kit is there and people are at it on foot already (no rover could go): theirs to finish
                if (pack < 0 && !m.BField[b] && m.BWork[b] is var bw and >= 0 && _wBuilders[bw] >= Math.Min(2, SitePlaces(bw))) continue;
                (best, bestPack, bestSite) = (b, pack, site);
            }
            if (best < 0) continue;
            best = m.BLead[best];
            var (sx, sy) = HaulSpot(v, best);
            double d = HomeM(v, sx, sy);
            var car = CarFor(v);
            var cargo = def.Cargo;
            double kg = bestPack >= 0 ? cargo!.Need("capacity_kg") : CargoKg(v), loadH = cargo != null ? kg / cargo.Need("load_kg_h") + kg / cargo.Need("unload_kg_h") : 0;
            var full = new RoutePlanner.Car(def, VR, m.Data.Law("mars_gravity"), (cargo?.Get("trailer_kg", 0) ?? 0) + kg);
            if (def.Battery != null && _vCharge[v] - VR.Need("reserve_frac") * BatteryJ(def) < d * (car.FlatJPerM + full.FlatJPerM) / Eta(def)) { Waits(v, WaitCharge, best); continue; }
            double workS = VR.Need("field_work_min_h") * 3600;
            if (2 * d / car.Speed + loadH * 3600 + workS > toDarkS) { Waits(v, WaitDark, best); continue; }
            _vTrip[v] = TripHaul; _vHaul[v] = bestPack >= 0 ? HaulPackOut : HaulKitOut;
            _vHaulFrom[v] = bestPack >= 0 ? m.BId[bestPack] : ""; _vHaulTo[v] = m.BId[best]; _vHaulT[v] = tEnd; _vWhy[v] = 0;
        }
    }

    /// <summary>A driver out with the vehicle on field work: pack, unload, work, home in time.</summary>
    void FieldStep(int v, double tEnd)
    {
        var m = M; int nr = m.ResId.Length;
        var cargo = KindOf(v).Cargo;
        int b = Array.IndexOf(m.BId, _vHaulTo[v]);
        if (b < 0) { EndHaul(v, tEnd); return; }
        double waitS = VR.Need("haul_wait_h") * 3600;
        switch (_vHaul[v])
        {
            case HaulPack:
            {
                bool more = PackRoomKg(v, m.Dt) > 1e-6 && PackAt(v, b) is var at and >= 0 && m.BId[at] == _vHaulFrom[v];
                if (more && tEnd - _vHaulT[v] < waitS) return;
                if (CargoKg(v) <= 1e-6 && !WorkThere(b)) { EndHaul(v, tEnd); return; }
                _vHaul[v] = HaulKitOut; _vHaulT[v] = tEnd;
                StartLeg(v, tEnd);
                return;
            }
            case HaulUnload:
            {
                double left = cargo != null ? cargo.Need("unload_kg_h") / 3600 * m.Dt : 0, moved = 0;
                foreach (int t in m.RideList)
                {
                    int w = m.BWork[t];
                    if (w < 0 || m.WDown[w] || !SameStop(t, b)) continue;
                    for (int k = m.WMatStart[w]; k < m.WMatEnd[w] && left > 0; k++)
                    {
                        int r = v * nr + m.MRes[k];
                        double put = Math.Min(Math.Min(_vCargo[r], left), Math.Max(0, m.MCap[k] - _mHave[k]));
                        if (put <= 0) continue;
                        _vCargo[r] -= put; _mHave[k] += put; moved += put; left -= put;
                    }
                }
                for (int k = m.SiteJobStart[m.BSite[b]]; k < m.SiteJobStart[m.BSite[b] + 1] && left > 0; k++)
                {
                    int j = m.SiteJobList[k], r = v * nr + m.ResSpares;
                    if (m.JBuilding[j] is not (var jb and >= 0) || !ByRover(jb) || !SameStop(jb, b) || !JobOpen(j)) continue;
                    double put = Math.Min(Math.Min(_vCargo[r], left), Math.Max(0, m.JSparesKg[j] - _jSpares[j]));
                    if (put <= 0) continue;
                    _vCargo[r] -= put; _jSpares[j] += put; moved += put; left -= put;
                }
                _haulTippedKg += moved;
                if (moved > 1e-9) return;
                _vHaul[v] = HaulSite; _vHaulT[v] = tEnd;
                return;
            }
            default:
                if (WorkThere(b) && !HomeTime(v, tEnd)) return;
                EndHaul(v, tEnd);
                return;
        }
    }

    /// <summary>Is it time to drive home: the daylight left is about the drive, or the driver's bedtime is?</summary>
    bool HomeTime(int v, double tEnd)
    {
        double driveS = HomeM(v, _vX[v], _vY[v]) / CarFor(v).Speed;
        return RideAirLow(v) || !KindOf(v).DrivesAtNight && ToDarkS(tEnd) <= driveS || IsNight(LocalHourAt(tEnd + driveS));
    }

    /// <summary>Daylight left (s), less the margin the route card keeps too.</summary>
    double ToDarkS(double tEnd)
        => (Rates.HoursToDark(M.Data, tEnd / M.SolS, LocalHourAt(tEnd), VR.Need("dark_sun_deg")) - VR.Need("dark_margin_h")) / 24 * M.SolS;

    bool IdleAtHome(int v) => _vTrip[v] == TripNone && _vDriver[v] < 0 && (_vMode[v] == VDocked || (_vMode[v] == VParked && NearHome(v)));

    /// <summary>Its last trip could not get through: not again till the next sol.</summary>
    bool LateBlocked(int v, double tEnd) => _vWhy[v] == 2 && _vHaulT[v] > 0 && tEnd - _vHaulT[v] < 0.8 * M.SolS;

    void Waits(int v, byte why, int b)
    {
        if (_vWait.Length != VehicleCount) { _vWait = new byte[VehicleCount]; _vWaitFor = new int[VehicleCount]; }
        _vWait[v] = why; _vWaitFor[v] = b;
    }

    void ClearWaits() { Array.Clear(_vWait); }

    /// <summary>Why vehicle v stands at home while something out there waits, in words for its card, or null.</summary>
    string? HaulWaitWords(int v)
    {
        if (v >= _vWait.Length || _vWait[v] == WaitNone || !IdleAtHome(v) || _vWaitFor[v] >= M.BuildingCount) return null;
        string at = M.BName[_vWaitFor[v]].ToLowerInvariant();
        return _vWait[v] switch
        {
            WaitTrack => $"no worn track leads to the {at} yet. It follows tracks: a driven rover has to wear one first",
            WaitDark => $"the {at} waits for the morning: too little daylight left for the trip",
            WaitCharge => $"charging before the trip to the {at}",
            WaitRoom => $"the base has no room for a load from the {at}",
            WaitTrailer => "its trailer still holds a load the base has no room for",
            WaitBlocked => $"it could not get through to the {at}: it tries again tomorrow",
            _ => null,
        };
    }
}

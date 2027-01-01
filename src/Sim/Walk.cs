using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// Colonists' places and walks (ARCHITECTURE.md section 6). Each colonist is always somewhere: on a leg from (x0, y0) at t0
/// to (x1, y1) at t1, a straight line at walking speed, so where they are at any moment is known without stepping them.
/// They think only when a leg ends, a stay ends or their staggered rethink comes round. Going between the pressurised
/// rooms and outside costs one airlock cycle, and they wait in the lock until it is done (honest, never a teleport).
/// </summary>
public sealed partial class Colony
{
    const byte AtPlace = 0, OnLeg = 1, InLock = 2;
    const byte JobNone = 0, JobHaul = 1, JobBuild = 2, JobTend = 3, JobSpares = 4, JobRepair = 5, JobOperate = 6;

    // ---- state (copied by Clone)
    byte[] _cPhase = Array.Empty<byte>();
    int[] _cAt = Array.Empty<int>();     // the building they are at, or the one their leg ends at
    int[] _cGoal = Array.Empty<int>();   // the building they head for
    bool[] _cOut = Array.Empty<bool>();  // outside, suited
    double[] _cX0 = Array.Empty<double>(), _cY0 = Array.Empty<double>(), _cT0 = Array.Empty<double>();
    double[] _cX1 = Array.Empty<double>(), _cY1 = Array.Empty<double>(), _cT1 = Array.Empty<double>();
    double[] _cNext = Array.Empty<double>();  // when they next think
    double[] _cStay = Array.Empty<double>();  // when the stay at the goal ends
    long[] _cTicket = Array.Empty<long>();    // the lock's done count that frees them
    int[] _cPick = Array.Empty<int>();        // indoors by day: which spot of the room (-1: their own bunk)
    byte[] _cJob = Array.Empty<byte>();       // what they are doing for the colony: none, hauling a site's kit, building a site, tending
    int[] _cFor = Array.Empty<int>();         // the building the job is for (a site, or the building they tend), -1 if none
    double[] _cCarry = Array.Empty<double>(); // kit or spares in their hands (kg), for the site _cFor or the job _cTask
    int[] _cTask = Array.Empty<int>();        // the maintenance job (repair or cleaning) they are on, -1 if none
    int[] _cMat = Array.Empty<int>();         // hauling: the site material they fetch (Model.M*), -1 if none
    long[] _lockDone = Array.Empty<long>();   // per airlock: cycles finished
    double[] _cVia = Array.Empty<double>();   // per colonist, ViaMax corners (x, y) of their leg between (x0, y0) and (x1, y1): round buildings outside, through doors inside
    byte[] _cViaN = Array.Empty<byte>();      // how many of them their leg has (0: a straight leg)
    ulong _crewRng;

    // ---- numbers (from crew.json)
    [NotSaved] double _walkSpeed, _rethinkS, _insideStayS, _choreShare, _choreS, _tendShare, _crowdShare, _bunkGridSeats, _standOutM, _standApartM, _chunkS, _chunkShare;

    void InitWalk(CrewDef crew)
    {
        var m = M;
        int n = _alive.Length;
        _walkSpeed = crew.Need("walk_speed_m_s"); _rethinkS = crew.Need("rethink_s");
        _insideStayS = crew.Need("inside_stay_h") * 3600; _choreShare = crew.Need("chore_share"); _choreS = crew.Need("chore_h") * 3600;
        _crewRng = (ulong)crew.Need("seed");
        _tendShare = crew.Need("tend_share");
        _crowdShare = crew.Need("site_crowd_share");
        _bunkGridSeats = crew.Need("bunk_grid_seats");
        _chunkS = crew.Need("site_chunk_h") * 3600; _chunkShare = crew.Need("site_chunk_share");
        _standOutM = crew.Need("stand_out_m"); _standApartM = crew.Need("stand_apart_m");
        _cPhase = new byte[n]; _cAt = new int[n]; _cGoal = new int[n]; _cOut = new bool[n];
        _cX0 = new double[n]; _cY0 = new double[n]; _cT0 = new double[n]; _cX1 = new double[n]; _cY1 = new double[n]; _cT1 = new double[n];
        _cNext = new double[n]; _cStay = new double[n]; _cTicket = new long[n];
        _cPick = Enumerable.Repeat(-1, n).ToArray();
        _cJob = new byte[n]; _cFor = Enumerable.Repeat(-1, n).ToArray(); _cCarry = new double[n];
        _cTask = Enumerable.Repeat(-1, n).ToArray();
        _cMat = Enumerable.Repeat(-1, n).ToArray();
        _lockDone = new long[m.ABuilding.Length];
        _cVia = new double[n * ViaMax * 2]; _cViaN = new byte[n];
        for (int i = 0; i < n; i++)
        {
            int home = HomeOf(i);
            _cAt[i] = _cGoal[i] = home;
            var (x, y) = Spot(i, home, false);
            Stand(i, x, y, _time);
            _cStay[i] = _time + _insideStayS * (0.05 + 0.6 * Next01()); // the first stays are short: the crew are up and about within a few real seconds at 1x
            _cNext[i] = _time + _rethinkS * (i + 0.5) / n; // staggered
        }
    }

    void CopyWalk(Colony o)
    {
        _cPhase = (byte[])o._cPhase.Clone(); _cAt = (int[])o._cAt.Clone(); _cGoal = (int[])o._cGoal.Clone(); _cOut = (bool[])o._cOut.Clone();
        _cX0 = (double[])o._cX0.Clone(); _cY0 = (double[])o._cY0.Clone(); _cT0 = (double[])o._cT0.Clone();
        _cX1 = (double[])o._cX1.Clone(); _cY1 = (double[])o._cY1.Clone(); _cT1 = (double[])o._cT1.Clone();
        _cNext = (double[])o._cNext.Clone(); _cStay = (double[])o._cStay.Clone(); _cTicket = (long[])o._cTicket.Clone();
        _cPick = (int[])o._cPick.Clone();
        _cJob = (byte[])o._cJob.Clone(); _cFor = (int[])o._cFor.Clone(); _cCarry = (double[])o._cCarry.Clone();
        _cTask = (int[])o._cTask.Clone(); _cMat = (int[])o._cMat.Clone();
        _lockDone = (long[])o._lockDone.Clone();
        _cVia = (double[])o._cVia.Clone(); _cViaN = (byte[])o._cViaN.Clone();
        _crewRng = o._crewRng;
        _walkSpeed = o._walkSpeed; _rethinkS = o._rethinkS; _insideStayS = o._insideStayS; _choreShare = o._choreShare; _choreS = o._choreS; _tendShare = o._tendShare; _crowdShare = o._crowdShare; _bunkGridSeats = o._bunkGridSeats; _standOutM = o._standOutM; _standApartM = o._standApartM; _chunkS = o._chunkS; _chunkShare = o._chunkShare;
    }

    /// <summary>The apply phase's last step: every colonist whose think time has come thinks, at that time, in index order.</summary>
    void Walk(double tEnd)
    {
        for (int i = 0; i < _alive.Length; i++)
        {
            if (!_alive[i]) continue;
            for (int k = 0; k < 6 && _cNext[i] <= tEnd; k++) Think(i, _cNext[i], tEnd);
        }
    }

    void Think(int i, double t, double tEnd)
    {
        var m = M;
        int home = HomeOf(i);
        bool cut = false; // an order or a flare's warning stopped them mid-leg: they stand short of _cAt
        switch (_cPhase[i])
        {
            case Riding: // aboard a vehicle: it carries them, and lets them off at the end (Vehicles.cs GetOff)
                _cNext[i] = double.PositiveInfinity;
                return;
            case OnLeg:
                if (t < _cT1[i])
                {
                    if (_cOrderKind[i] == OrderNone && !(i < _cCut.Length && _cCut[i]) || Laden(i)) { _cNext[i] = _cT1[i]; return; }
                    var (px, py) = PositionAt(i, t);
                    Stand(i, px, py, t);
                    cut = true;
                    break;
                }
                Stand(i, _cX1[i], _cY1[i], _cT1[i]);
                t = _cT1[i];
                break;
            case InLock:
            {
                int a = m.BAirlock[_cAt[i]];
                if (_lockDone[a] < _cTicket[i]) { _cNext[i] = tEnd + m.Dt; return; } // still cycling: look again next tick
                _cOut[i] = !_cOut[i]; if (!_cOut[i]) DustIn(a);
                var (x, y) = Spot(i, _cAt[i], _cOut[i]);
                Stand(i, x, y, tEnd);
                t = tEnd;
                break;
            }
        }
        if (i < _cCut.Length) _cCut[i] = false;
        // a one-off job the player gave them (go there, a turn at a seat) goes on through the night; a standing order (build, haul, fix)
        // stops for bed and goes on in the morning; a load in hand is put down at its site first (not held at the airlock all night)
        bool night = NightFor(i, t) || InForAir(i);

        // a job's own step where they stand: a load put down at its site, or a turn at its source for one (Build.cs)
        if (_cJob[i] == JobHaul && _cPhase[i] == AtPlace)
        {
            int f = _cFor[i], k = _cMat[i];
            if (_cCarry[i] > 0 && _cAt[i] == f && _cOut[i]) { if (Hands(i, _cCarry[i], t)) return; _hdAt[i] = 0; Drop(i); _cJob[i] = JobNone; _cFor[i] = -1; _cMat[i] = -1; }
            else if (!Laden(i) && f >= 0 && k >= 0 && AtSource(i, k) && !night)
            {
                int d = m.MPickup[k];
                bool refused = _p.DFull[d] > 0 && _r.Grant[d] <= 0;
                if (!refused && (!m.MIsKit[k] || _mKitOk[k]) && MatRoom(k) > KitEps && ForSiteKg(k) >= Load(k) - KitEps) { if (!Hands(i, Math.Min(m.MCrate[k], MatRoom(k)), t)) _cNext[i] = tEnd + m.Dt; return; } // unstrapped, then the pickup is next tick's ask
                _cJob[i] = JobNone; _cFor[i] = -1; _cMat[i] = -1; // none at the source for it now (or its band was cut): something else
            }
        }
        if (_cJob[i] == JobCarry && CarryStep(i, t, tEnd)) return;   // the cart loaded or tipped where they stand (Carry.cs)
        // spares carried in for a repair, or a turn at the pad for them
        if (_cJob[i] == JobSpares && _cPhase[i] == AtPlace)
        {
            int j = _cTask[i], b = m.JBuilding[j];
            if (_cCarry[i] > 0 && _cAt[i] == b && _cOut[i] == !m.BIndoor[b])
            {
                if (Hands(i, _cCarry[i], t)) return;
                _hdAt[i] = 0;
                _jSpares[j] += _cCarry[i]; _cCarry[i] = 0;
                _cJob[i] = JobRepair; // and stay to fit them
            }
            else if (!Laden(i) && _cOut[i] && _cAt[i] == m.SiteSparesPad[_home[i]] && !night)
            {
                int d = m.SiteSparesDemand[_home[i]];
                bool refused = d >= 0 && _p.DFull[d] > 0 && _r.Grant[d] <= 0;
                if (!refused && SparesShort(j) > KitEps && NetLevelNow(m.SiteNet[_home[i], m.ResSpares]) > KitEps) { if (!Hands(i, SparesShort(j), t)) _cNext[i] = tEnd + m.Dt; return; } // the pickup is next tick's ask
                DropTask(i); // none on the pad (or its band was cut): the part waits
            }
        }
        if (_cJob[i] == JobPatch && !Laden(i) && AtKitPad(i))
        {
            if (PatchOf(i) >= 0 && KitLevel(_home[i]) >= m.Data.Events.Strikes!.KitKg - 1e-9) { _cNext[i] = tEnd + m.Dt; return; } // the pickup is next tick's ask
            _cJob[i] = JobNone; _cFor[i] = -1;
        }
        // waiting at a site for its kit, the order standing: looked at again (build once the kit is in, or the order's end)
        if (_cJob[i] == JobGo && _cOrderFor[i] >= 0 && _cByYou[i] >= 0 && _cAt[i] == _cFor[i] && _cPhase[i] == AtPlace) { _cJob[i] = JobNone; _cFor[i] = -1; }
        // the same for somebody with a place on that site: they look again at what it wants
        if (_cJob[i] == JobGo && _cByYou[i] < 0 && _cFor[i] >= 0 && SiteOf(i) == _cFor[i] && _cAt[i] == _cFor[i] && _cPhase[i] == AtPlace) { _cJob[i] = JobNone; _cFor[i] = -1; }
        if (_cJob[i] != JobNone && !JobStillOn(i, night)) { if (_cTask[i] >= 0) DropTask(i); else { _cJob[i] = JobNone; _cFor[i] = -1; } }
        if (_cJob[i] == JobNone) _cByYou[i] = -1; // their ordered job is done: back to their own day
        if (_cJob[i] == JobNone && _cOrderKind[i] == OrderNone && BoreRide(i) is var boreV and >= 0) BoreStep(i, boreV, t);   // beside their rover at the ice: the next hole, or home (HoleRide.cs)
        // the player's word, taken now (a load in hand is delivered first)
        if (_cOrderKind[i] != OrderNone && !Laden(i) && !AirLow(i))
        {
            TakeOrder(i, t);
            if (BoreNext(i, t, tEnd)) return;
        }
        night = NightFor(i, t) || InForAir(i);

        // what they want: bed at night; by day a job for the colony if there is one, else a stay indoors, now and then a chore outside
        if (night)
        {
            if (_cTask[i] >= 0) DropTask(i);
            _cJob[i] = JobNone; _cFor[i] = -1; _cByYou[i] = -1;
            if (!InForAir(i)) { ForgetStops(i); LeavePost(i); }
            if (_cGoal[i] != home) { _cGoal[i] = home; _cStay[i] = t; }
            if (_cPick[i] >= 0 && _cAt[i] == home && !_cOut[i] && _cPhase[i] == AtPlace) { _cPick[i] = -1; Leg(i, home, t); return; } // to bed
        }
        else
        {
            // a meal: the table at home, whatever they were on (an ordered job and a load in hand come first)
            // (a standing order waits for the meal and goes on after it; a one-off order comes first)
            int meal = (_cByYou[i] < 0 || _cOrderFor[i] >= 0 || AtOwnSeat(i)) && !Laden(i) && !UpToBrush(i) && !AtTheBrush(i) && BoreRide(i) < 0 && _cJob[i] is not (JobEat or JobShelter or JobPatch) ? MealDue(i, t) : -1;
            if (meal >= 0 && LunchAtWork(i, meal)) { _cMeal[i] = meal; meal = -1; }
            if (meal >= 0)
            {
                _cByYou[i] = -1;
                GoEat(i, meal);
                if (_cAt[i] == _cFor[i] && !_cOut[i] && !cut) { Leg(i, _cFor[i], t); return; } // in the room already: across to the table
            }
            // an ordered stint at a plant ends after its stay; then they pick again like anyone
            if (_cByYou[i] >= 0 && _cJob[i] == JobOperate && _cAt[i] == _cFor[i] && t >= _cStay[i]) _cByYou[i] = -1;
            // a standing order of theirs, picked up again after a load, a meal or the night
            if (_cJob[i] == JobNone && _cOrderFor[i] >= 0 && !Laden(i) && ContinueOrder(i)) { }
            if (_flPhase != FlareNone && !Laden(i) && !Ordered(i)) TakeShelter(i, t);
            if (OffWork(i) && _cJob[i] == JobNone && !Ordered(i))
            {
                if (PickLifeRepair(i) is { Job: not JobNone } fix) { _cJob[i] = fix.Job; _cFor[i] = fix.For; _cPick[i] = -1; _cStay[i] = double.PositiveInfinity; }
                else if (_cGoal[i] != home) { _cGoal[i] = home; _cStay[i] = t; } // home, wherever they were
            }
            else if (GoToBench(i, t)) { }
            else if (_cJob[i] is JobNone or JobTend or JobOperate && !Laden(i) && _cByYou[i] < 0)
            {
                // an operator looks again too: a repair or a site may come first, or their plant has run out of work
                int ownO = _cJob[i] == JobOperate && _cFor[i] >= 0 ? m.BOperate[_cFor[i]] : -1;
                // the seat the player gave them, or the post their worker number keeps them at (Staff.cs), comes first while it has something to
                // do, however full it is (the others make room); only a worn or broken life support part takes them off it (PickLifeRepair)
                int seat = SeatOf(i);
                bool named = seat >= 0;
                if (!named && PostOf(i) < 0 && _cSite[i] < 0) GapFor(i);   // an open place somebody just left
                if (!named) seat = SitePostOf(i) >= 0 ? -1 : PostOf(i);
                // the night shift of a machine that runs alone keeps nobody there: they are up, and take its visits as they come due (PickPlant). A place is
                // left while there is nothing to do in it. An open one is then anybody's; the one the player gave stays theirs, and they are called back to it
                // (SeatsCallBack). Relieved by the other shift, both are free till bed
                bool keep = seat >= 0 && m.BOperate[seat] is var so && !RunsAlone(so) && PlaceOpenTo(i, seat, named) && (named ? OwnSeatCalls(so, _cJob[i] == JobOperate && _cFor[i] == seat) : PlaceCalls(so, true)) && !Relieved(i, so);
                // what a site waits for is made before anybody takes an open place on another (PickMaker); a place the player gave comes first
                int maker = (named ? !keep : seat < 0) && _cSite[i] < 0 && _siteGap | SitePostOf(i) >= 0 && !(SitePostOf(i) is var sp and >= 0 && FirstSite(sp)) ? PickMaker(i, ownO, AllWork(i)) : -1;
                if (maker >= 0) LeavePost(i);
                else if (!named && seat < 0 && _cSite[i] < 0 && PostOf(i) < 0) SiteGapFor(i);
                int mine = SiteOf(i);   // a place on a building site: its crates and its work by turns, before anything else
                // a wash or a workout when one is due: a post would never leave them the time else
                if ((keep || mine >= 0 || ownO >= 0 && LookedAfter(ownO)) && GoUse(i, t)) { if (ownO >= 0) _oCrew[ownO]--; LeavePost(i); }
                else
                {
                    (byte Job, int For) pick = (JobNone, -1);
                    if (keep || mine >= 0 || maker >= 0) pick = PickLifeRepair(i);
                    if (pick.Job == JobNone && mine >= 0 && !(ownO >= 0 && MakesForSite(i, mine))) { pick = SiteStep(i, mine); if (pick.Job == JobGo) _cSpot[i] = false; }
                    if (pick.Job == JobNone && maker >= 0) { pick = (JobOperate, m.OBuilding[maker]); if (maker != ownO) _oCrew[maker]++; }
                    else if (pick.Job == JobNone && keep) { pick = (JobOperate, seat); if (seat != _cFor[i] || ownO < 0) _oCrew[m.BOperate[seat]]++; }
                    else if (pick.Job == JobNone) pick = PickJobByPriority(i, ownO);
                    var (job, f) = pick;
                    if (PostOf(i) is var post and >= 0 && (f != post || job is JobNone or JobRepair or JobSpares)) LeavePost(i);
                    if (job != JobNone)
                    {
                        if (ownO >= 0 && !(job == JobOperate && f == _cFor[i])) _oCrew[ownO]--;
                        if (!(job == JobOperate && f == _cFor[i])) { _cPick[i] = -1; _cStay[i] = double.PositiveInfinity; }
                        _cJob[i] = job; _cFor[i] = f;
                    }
                    else if (ownO >= 0) { _oCrew[ownO]--; _cJob[i] = JobNone; _cFor[i] = -1; _cGoal[i] = home; _cStay[i] = t; }
                    // worn out, and nothing indoors wants them: they lie down, an hour at a time, instead of standing about till the evening
                    if (_cJob[i] == JobNone && (Spent(i) || Weary(i)) && !OffWork(i) && _cAt[i] == home && !_cOut[i]) LieDown(i, home, t);
                    // out there still: in at once, not an hour beside the site in a suit first (SKELETON 18e)
                    else if (_cJob[i] == JobNone && Spent(i) && _cOut[i] && !Laden(i) && _cTask[i] < 0 && _cGoal[i] != home && _cPhase[i] == AtPlace) { _cGoal[i] = home; _cStay[i] = t; }
                }
            }
            if (_cJob[i] == JobCarry) _cGoal[i] = CarryGoal(i);
            else if (_cJob[i] is JobDrive or JobShelter) _cGoal[i] = _cFor[i];
            else if (_cJob[i] == JobPatch) _cGoal[i] = _cCarry[i] > 0 ? _cFor[i] : m.SiteKitPad[_home[i]];
            else if (_cJob[i] == JobOperate || _cJob[i] == JobGo && !(t >= _cStay[i] && _cAt[i] == _cFor[i])) _cGoal[i] = _cFor[i]; // a "go here" ends once its stay is up, at a spot or at a building
            else if (_cJob[i] == JobEat && t < _cStay[i]) _cGoal[i] = _cFor[i] >= 0 && RoomThing(_cFor[i], "meal") > 0 ? _cFor[i] : home;
            else if (_cJob[i] == JobRest && t < _cStay[i]) _cGoal[i] = AtBench(i) ? _cFor[i] : home;
            else if (_cJob[i] == JobUse && t < _cStay[i]) _cGoal[i] = _cFor[i];
            else if (_cJob[i] is JobHaul or JobBuild)
            {
                int f = _cFor[i];
                _cGoal[i] = _cJob[i] == JobHaul && !Laden(i) ? Src(_cMat[i]) : f;
            }
            else if (_cJob[i] is JobSpares or JobRepair)
                _cGoal[i] = _cJob[i] == JobSpares && !Laden(i) ? m.SiteSparesPad[_home[i]] : _cFor[i];
            else if (t >= _cStay[i] && _cAt[i] == _cGoal[i])
            {
                if (_cByYou[i] >= 0 && _cJob[i] is JobGo or JobRest or JobTend && _cOrderFor[i] < 0) EndOrder(i, _cJob[i] == JobGo && _cSpot[i] ? -1 : _cFor[i], OrderEndWhy.Done, _cJob[i]);
                if (_cJob[i] == JobUse) EndUse(i);
                if (_cJob[i] == JobEat) Eased(i, RoomThing(_cFor[i], "meal"));
                if (_cJob[i] is JobTend or JobEat or JobGo or JobRest or JobUse) { _cJob[i] = JobNone; _cFor[i] = -1; _cByYou[i] = -1; }
                if (BoreNext(i, t, tEnd)) return;
                if (_cOrderFor[i] >= 0) _cStay[i] = t; // after a meal with an order standing: back to it at the next look, not after a stay
                int site = _home[i];
                int n0 = m.SiteOutStart[site], nOut = m.SiteOutStart[site + 1] - n0;
                int t0 = m.SiteTendStart[site], nTend = m.SiteTendStart[site + 1] - t0;
                if (_cOrderFor[i] < 0 && GoUse(i, t)) { } // a wash or a workout, in their own time
                else if (_cOrderFor[i] < 0 && _cGoal[i] == home && _cAt[i] == home && !_cOut[i] && Weary(i)) { LieDown(i, home, t); Leg(i, home, t); return; }   // tired, and nobody wants them: to their bunk, a day off too
                else if (_cGoal[i] == home && nOut > 0 && !_outsideHold && !Spent(i) && !OffWork(i) && LooksRound(i) && Next01() < _choreShare)
                {
                    if (nTend > 0 && Next01() < _tendShare && Does(i, WorkKind.Operate)
                        && m.TBuilding[m.SiteTendList[t0 + (int)(Next01() * nTend) % nTend]] is var b && !StoppedOff(i, JobTend, b) && !Holed(b))
                    {
                        // a turn at a work seat: tend the grow module's racks
                        _cGoal[i] = b; _cJob[i] = JobTend; _cFor[i] = b;
                    }
                    else _cGoal[i] = m.SiteOutList[n0 + (int)(Next01() * nOut) % nOut];
                    _cStay[i] = double.PositiveInfinity; // set on arrival
                }
                else
                {
                    _cGoal[i] = home;
                    _cStay[i] = t + _insideStayS * (0.5 + Next01());
                    if (_cAt[i] == home && !_cOut[i])
                    {
                        // a new stay indoors: another spot in the room (the galley, a desk, a window), a short honest walk
                        _cPick[i] = (int)(Next01() * IndoorSpots);
                        Leg(i, home, t);
                        return;
                    }
                }
            }
        }

        if (_flPhase != FlareNone && !Laden(i) && !Ordered(i)) TakeShelter(i, t); // nothing to do out there after all: in
        if (!cut && StaysIn(i))
        {
            if (_cTask[i] >= 0) DropTask(i);
            else if (_cJob[i] == JobOperate && _cFor[i] >= 0 && m.BOperate[_cFor[i]] >= 0) _oCrew[m.BOperate[_cFor[i]]]--;
            _cJob[i] = JobNone; _cFor[i] = -1; _cMat[i] = -1; _cGoal[i] = _cAt[i]; _cStay[i] = t + _rethinkS;
        }
        // a room that is shut or still filling with air takes nobody in and keeps nobody: its hatches open once it is warm and has air (its builders walked in at -45 °C)
        if (_cGoal[i] is var into && m.BIndoor[into] && _cJob[i] != JobPatch && Holed(into) && (!Laden(i) || _cTask[i] >= 0) && into != home)
        {
            if (_cTask[i] >= 0) DropTask(i);
            else if (_cJob[i] == JobOperate && _cFor[i] >= 0 && m.BOperate[_cFor[i]] >= 0) _oCrew[m.BOperate[_cFor[i]]]--;
            _cJob[i] = JobNone; _cFor[i] = -1; _cMat[i] = -1; _cByYou[i] = -1; _cPick[i] = -1; _cGoal[i] = home; _cStay[i] = t;
        }
        // how to get there: a leg, or the airlock first
        int goal = _cGoal[i];
        bool goalOut = StandsOut(i, goal); // a hole is patched from outside, goods go in and out by a machine room's own hatch
        if (_cJob[i] == JobDrive && _cAt[i] == goal && _cOut[i] && !cut && _cPhase[i] == AtPlace)
        {
            int v = _cRide[i];
            var (dx, dy) = Door(v);
            if (Math.Abs(_cX1[i] - dx) + Math.Abs(_cY1[i] - dy) < 0.5) { Board(i, v, t); return; }
            Leg(i, goal, t); // the vehicle stands somewhere else than when they set off: on to its door
            return;
        }
        if (_cAt[i] == goal && _cOut[i] == goalOut && !cut)
        {
            // sent to a spot whose nearest building is the one they are at already: the spot is still a walk away. They used to drill beside the rover, the same dry hole each time (SKELETON 18f)
            if (_cJob[i] == JobGo && _cSpot[i] && goal == _cFor[i] && _cOut[i] && _cPhase[i] == AtPlace && Math.Abs(_cX1[i] - _cGoX[i]) + Math.Abs(_cY1[i] - _cGoY[i]) > 0.5) { Leg(i, goal, t); return; }
            if (_cJob[i] is JobHaul or JobSpares or JobCarry) { _cNext[i] = tEnd + m.Dt; return; } // at the pad: the pickup is next tick's ask
            if (_cJob[i] is JobEat or JobRest && _cPick[i] >= 0 && double.IsPositiveInfinity(_cStay[i]) && !_cOut[i] && _cPhase[i] == AtPlace
                && (_cX1[i], _cY1[i]) != Spot(i, goal, false)) { Leg(i, goal, t); return; } // in the room: to the table, or a seat to rest
            if (double.IsPositiveInfinity(_cStay[i]) && (_cJob[i] is not (JobBuild or JobRepair or JobOperate or JobShelter or JobPatch) || (_cJob[i] == JobOperate && _cByYou[i] >= 0)))
                _cStay[i] = StayFrom(i, t);
            _cNext[i] = _cStay[i] > t ? Math.Min(t + _rethinkS, _cStay[i]) : t + _rethinkS; // look again at the stay's end, or the rethink
            return;
        }
        if (_cOut[i] != goalOut)
        {
            int a = m.BAirlock[_cAt[i]] >= 0 && _cPhase[i] == AtPlace && !cut && !Holed(_cAt[i]) ? m.BAirlock[_cAt[i]] : PickLock(i, goal, t); // at a lock already: that one, unless it is not open yet (its builder went in through it at -48 °C)
            if (a < 0) { _cOut[i] = goalOut; Leg(i, goal, t); return; } // no airlock at this site: walk straight
            int lockB = m.ABuilding[a];
            if (_cAt[i] != lockB || cut) { Leg(i, lockB, t); return; }
            _lockQueue[a]++;
            _cTicket[i] = _lockDone[a] + _lockQueue[a];
            _cPhase[i] = InLock;
            _cNext[i] = tEnd + m.Dt;
            return;
        }
        Leg(i, goal, t);
    }

    /// <summary>On their bunk by day, an hour at a time; work that turns up meanwhile waits that long at most.</summary>
    void LieDown(int i, int home, double t) { _cJob[i] = JobRest; _cFor[i] = home; _cPick[i] = -1; _cStay[i] = t + CD.Out("lie_h") * 3600; }

    /// <summary>Which of their site's airlocks colonist i takes to reach goal: the least time all told, the walk to the lock, the wait for a
    /// free suitport (the cycles ahead of them over its ports) and the walk on from it. A switched-off lock only if every one is off.</summary>
    int PickLock(int i, int goal, double t)
    {
        var m = M;
        int site = _home[i], l0 = m.SiteLockStart[site], l1 = m.SiteLockStart[site + 1];
        if (l1 - l0 <= 1) return l1 > l0 ? m.SiteLockList[l0] : -1;
        var (px, py) = PositionAt(i, t);
        double gx = m.BX[goal], gy = m.BY[goal];
        int best = -1; double bestCost = double.PositiveInfinity;
        for (int k = l0; k < l1; k++)
        {
            int a = m.SiteLockList[k], lb = m.ABuilding[a];
            double lx = m.BX[lb], ly = m.BY[lb];
            double walk = (Math.Sqrt((lx - px) * (lx - px) + (ly - py) * (ly - py)) + Math.Sqrt((gx - lx) * (gx - lx) + (gy - ly) * (gy - ly))) / _walkSpeed;
            double wait = _lockQueue[a] / m.APorts[a] * m.ACycleS[a]; // whole cycles ahead: none while a port is free
            double cost = walk + wait + (Stopped(lb) ? 1e9 : 0) + (Holed(lb) ? 1e12 : 0);   // one still filling with air has no way in
            if (cost < bestCost) { bestCost = cost; best = a; }
        }
        return best;
    }

    /// <summary>Is their job still there to do? A site that stands now, a site with nothing to do until more kit comes, night.</summary>
    bool JobStillOn(int i, bool night)
    {
        var m = M;
        int f = _cFor[i];
        if (f < 0) return false;
        int w = m.BWork[f];
        // their hours outside are up: in they come, but for a load in hand or the player's word (Carry.cs)
        if (Spent(i) && !Laden(i) && !Ordered(i) && _cJob[i] is JobBuild or JobHaul or JobTend or JobOperate or JobCarry && SpentFor(i, _cJob[i], f)) return false;
        // a bad day: tools down, but for a life support repair, a load in hand or the player's word
        if (OffWork(i) && !Laden(i) && !Ordered(i) && (_cJob[i] is JobBuild or JobHaul or JobTend or JobOperate || _cTask[i] >= 0 && m.JBand[_cTask[i]] > 0)) return false;
        // a storm's outside hold: outdoor work stops and they come in (a load in hand is put down at its site first; life support repairs go on)
        if (_outsideHold)
            switch (_cJob[i])
            {
                case JobBuild: if (w >= 0 && SiteHeld(f)) return false; break;
                case JobHaul: if (!Laden(i) && w >= 0 && (SiteHeld(f) || (_cMat[i] >= 0 && SiteHeld(Src(_cMat[i]))))) return false; break;
                case JobOperate: if (m.BOperate[f] >= 0 && (SeatOf(i) != f || FlareHold) && !(m.BIndoor[f] && Ordered(i)) && HeldOutside(f, PlantBand(m.BOperate[f]))) return false; break;
                case JobSpares: case JobRepair: if (_cTask[i] >= 0 && !Laden(i) && JobHeldOutside(_cTask[i])) return false; break;
            }
        switch (_cJob[i])
        {
            case JobHaul: return w >= 0 && _cMat[i] >= 0 && (_cCarry[i] > 0 || (!night && !m.WDown[w] && m.MSource[_cMat[i]] >= 0));
            case JobCarry: return _hKg[i] > 0 || !night && !FlareHold && B(_hFrom[i]) >= 0 && B(_hTo[i]) >= 0;
            case JobBuild: return w >= 0 && !night && CanProgress(w);
            case JobTend: return m.BTend[f] >= 0 && !night && (m.BIndoor[f] || !FlareHold);
            case JobOperate: return m.BOperate[f] >= 0 && !night;
            case JobSpares: return _cTask[i] >= 0 && (_cCarry[i] > 0 || (!night && JobOpen(_cTask[i])));
            case JobRepair: return _cTask[i] >= 0 && !night && JobOpen(_cTask[i]) && SparesIn(_cTask[i]);
            case JobEat: case JobRest: return !night;
            case JobUse: return !night && m.BUse[f] is var u && u >= 0 && PlaceOpen(u);
            case JobGo: return _cByYou[i] >= 0 || SiteOf(i) == f;   // on their own they only wait at the site they have a place on: once it stands that is over
            case JobPatch: return PatchOf(i) >= 0;
            case JobShelter: return _flPhase != FlareNone;
            case JobDrive: return _cRide[i] >= 0 && (_vDriver[_cRide[i]] == i || IsMate(_cRide[i], i)) && _vTrip[_cRide[i]] != TripNone && (!night && !_tripsHold || BoreRide(i) >= 0);
            default: return false;
        }
    }

    /// <summary>The colony's work a waking colonist takes on: a repair, unless it ranks under building; a vehicle that wants a driver; the first
    /// site in the queue with something to do (Build.cs WorkQueue), or a plant's seat in a band above it.</summary>
    (byte Job, int For) PickJob(int i, int ownO, int mask)
    {
        bool doBuild = (mask & 1 << WorkKind.Build) != 0, doHaul = (mask & 1 << WorkKind.Haul) != 0, doRepair = (mask & 1 << WorkKind.Repair) != 0;
        var m = M;
        int site = _home[i];
        var (bestJob, bestW, bestMat) = PickSite(i, doBuild, doHaul);
        // maintenance first at equal band, "Build first" or not: a worn part or a dusty panel, one colonist each; one that wants spares only if the pad has some
        if (_anyJobOpen && doRepair)
        {
            var (j, fetch) = NextJob(i, int.MaxValue, !DustWaits() && !StoppedOff(i, StopDust));
            if (j >= 0 && (bestJob == JobNone || m.JBand[j] <= SiteBand(bestW))) return TakeJob(i, j, fetch);
        }
        // a load before the building sites: ice, while there is not much water (Carry.cs decides what is carried, here is only its place in the row)
        if (doHaul && PickCarry(i, CarryLife) is { Job: not JobNone } life) return life;
        if (doHaul && PickCarry(i, CarryJam) is { Job: not JobNone } jam) return jam;
        // a vehicle with a trip the player gave it and nobody to drive it (Vehicles.cs): the driver's seat, like a plant's
        if ((mask & 1 << WorkKind.Drive) != 0 && i < _cRide.Length && !IsNight(LocalHour) && VehicleWanting(i) is var veh and >= 0 && !StoppedOff(i, JobDrive, Anchor(veh)))
        {
            if (_vDriver[veh] < 0) _vDriver[veh] = i; else _vMate[veh * MateMax + MateSeat(veh)] = i;
            _cRide[i] = veh;
            return (JobDrive, Anchor(veh));
        }
        if (bestJob == JobNone)
        {
            if (doHaul && PickCarry(i, CarryFeed) is { Job: not JobNone } feed) return feed;
            if (doHaul && PickCarry(i, CarryClear) is { Job: not JobNone } clear) return clear;
            // nothing to build now: what a site waits for is dug or made first, but for a plant in a band above it
            if (PickMaker(i, ownO, mask) is not (var lack and >= 0)) return PickOperate(i, ownO, int.MaxValue, mask);
            if (PickOperate(i, ownO, PlantBand(lack) - 1, mask) is { Job: not JobNone } above) return above;
            if (lack != ownO) _oCrew[lack]++;
            return (JobOperate, m.OBuilding[lack]);
        }
        if (m.SiteOpStart[site + 1] > m.SiteOpStart[site])
        {
            // a plant's seat, in a band above the site's (a site wins a tie: building first; one to build first ranks right under life support)
            int band = _workLate[bestW] ? SiteBand(bestW) : _dBand[m.WToolDemand[bestW]];
            if (_workFirst[bestW]) band = Math.Min(band, m.BuildFirstBand);
            var op = PickOperate(i, ownO, band - 1, mask);
            if (op.Job != JobNone) return op;
            if (!_workFirst[bestW] && PickMaker(i, ownO, mask) is var maker and >= 0)
            {
                if (maker != ownO) _oCrew[maker]++;
                return (JobOperate, m.OBuilding[maker]);
            }
        }
        if (bestJob == JobBuild) _wBuilders[bestW]++; else { _mHaulers[bestMat]++; _cMat[i] = bestMat; }
        return (bestJob, m.WBuilding[bestW]);
    }

    /// <summary>The maintenance job at colonist i's site that comes first, in a band above bandBelow: nobody on it, its spares there or to be had. dust: the
    /// panels to wipe too. -1: none; Fetch: its spares are on the pad still.</summary>
    (int J, bool Fetch) NextJob(int i, int bandBelow, bool dust)
    {
        var m = M;
        int site = _home[i], best = -1; bool bestFetch = false;
        double padSpares = m.SiteSparesPad[site] >= 0 ? NetLevelNow(m.SiteNet[site, m.ResSpares]) : 0;
        for (int k = m.SiteJobStart[site]; k < m.SiteJobStart[site + 1]; k++)
        {
            int j = m.SiteJobList[k];
            if (m.JBand[j] >= bandBelow || _jCrew[j] > 0 || !JobOpen(j) || JobHeldOutside(j) || !dust && m.JWear[j] < 0 || m.BRide[m.JBuilding[j]] || m.BFar[m.JBuilding[j]] && NoRover(site, SparesShort(j) > KitEps) is 0 or 2) continue;   // too far to walk: a driver's (FieldWork.cs)
            if (m.JWear[j] >= 0 && StoppedOff(i, JobRepair, m.JBuilding[j])) continue;
            if (m.JBand[j] > 0 && Spent(i) && !m.BIndoor[m.JBuilding[j]]) continue;   // worn out: no work outside but what keeps everybody alive
            if (m.JWear[j] < 0 && m.GLaw[m.JGen[j]] == 1 && StormOn && (_dust[m.JGen[j]] > CD.Out("brush_self_at") || TiredOf(i) > CD.Out("brush_self_tired"))) continue;   // the reactor in a storm: on their own they go late, and only who is fit for it; sooner is the player's word. Under a clear sky it is wiped like a panel
            bool fetch = SparesShort(j) > KitEps;
            if (fetch && (padSpares <= KitEps || HeldOutside(m.SiteSparesPad[site], m.JBand[j]))) continue;
            best = j; bandBelow = m.JBand[j]; bestFetch = fetch;
        }
        return (best, bestFetch);
    }

    (byte Job, int For) TakeJob(int i, int j, bool fetch)
    {
        _jCrew[j]++;
        _cTask[i] = j;
        return (fetch ? JobSpares : JobRepair, M.JBuilding[j]);
    }

    /// <summary>The one thing that calls a colonist off the place they were given, or out of a bad day: a life support part that is worn or broken, and only that.</summary>
    (byte Job, int For) PickLifeRepair(int i)
        => LifeRepairWaits(_home[i]) && Does(i, WorkKind.Repair) && NextJob(i, 1, false) is { J: >= 0 } fix ? TakeJob(i, fix.J, fix.Fetch) : (JobNone, -1);

    /// <summary>The panels a colony lands to stand under old dust: on the first sols (spine.json wear clean_first_order_sols) the crew leave them till the player sends somebody. Once one is clean they do the rest by themselves.</summary>
    bool DustWaits()
    {
        var m = M;
        if (_time > m.Spine.Wear.CleanFirstOrderSols * m.SolS) return false;
        for (int g = 0; g < _dust.Length; g++) if (m.GDustPerSol[g] > 0 && m.GLaw[g] == 0 && _dust[g] >= m.Spine.Wear.CleanBelow) return false;
        return true;
    }

    (byte Job, int For) PickOperate(int i, int ownO, int bandAtMost, int mask)
    {
        int site = _home[i];
        if (M.SiteOpStart[site + 1] == M.SiteOpStart[site] || (mask & (1 << WorkKind.Operate | 1 << WorkKind.Dig)) == 0) return (JobNone, -1);
        int o = PickPlant(i, ownO, bandAtMost, mask);
        if (o < 0) return (JobNone, -1);
        if (o != ownO) _oCrew[o]++;
        return (JobOperate, M.OBuilding[o]);
    }

    /// <summary>Off a maintenance job; spares in hand go back to the pad's store.</summary>
    void DropTask(int i)
    {
        if (_cCarry[i] > 0) { PutInNet(M.SiteNet[_home[i], M.ResSpares], _cCarry[i]); _cCarry[i] = 0; }
        _cTask[i] = -1; _cJob[i] = JobNone; _cFor[i] = -1;
    }

    const int IndoorSpots = 8;
    /// <summary>Corners a leg keeps (a buffer size, not physics): a longer route walks its last stretch straight.</summary>
    internal const int ViaMax = 32;

    /// <summary>Bedtime for colonist i at t: at night (or tired out, Rest.cs), with nothing in their hands, unless a one-off order of the player's keeps them up.</summary>
    bool NightFor(int i, double t) => !UpToBrush(i) && BoreRide(i) < 0 && (_cNap[i] || OwnNight(i, t) || Sick(i)) && !Laden(i) && _cJob[i] is not (JobShelter or JobPatch) && !SitsTight(i) && (_cByYou[i] < 0 || _cJob[i] == JobRest || _cOrderFor[i] >= 0 || AtOwnSeat(i));

    /// <summary>At the reactor with a brush by their own choice: they finish it before dinner too. It is 40 minutes out, and a half-brushed reactor chokes again the same night.</summary>
    bool AtTheBrush(int i) => _cTask[i] is var j and >= 0 && M.JWear[j] < 0 && M.GLaw[M.JGen[j]] == 1 && _cOut[i];

    /// <summary>Sent to brush the reactor: that can't wait for the morning, so the player's word gets them out of bed, and nobody walks home for dinner with the brush half way.</summary>
    bool UpToBrush(int i)
    {
        int f = _cOrderFor[i];
        if (f < 0 || Sick(i)) return false;
        var m = M;
        for (int g = 0; g < _dust.Length; g++) if (m.GBuilding[g] == f && m.GLaw[g] == 1 && _dust[g] < m.Spine.Wear.CleanBelow) return true;
        return false;
    }

    /// <summary>Sent to the plant whose seat is theirs to keep: a day's work with its meals and its night, no one-off turn.</summary>
    bool AtOwnSeat(int i) => _cJob[i] == JobOperate && _cFor[i] >= 0 && SeatOf(i) == _cFor[i];

    bool IsNight(double hour) => _sleepFrom > _sleepTo ? hour >= _sleepFrom || hour < _sleepTo : hour >= _sleepFrom && hour < _sleepTo;

    void Stand(int i, double x, double y, double t)
    {
        _cPhase[i] = AtPlace;
        _cViaN[i] = 0;
        _cX0[i] = _cX1[i] = x; _cY0[i] = _cY1[i] = y; _cT0[i] = _cT1[i] = t;
    }

    /// <summary>A walk from where they stand to their spot at building to: round every building outside (the site's shared walking
    /// fields), through the doors between rooms inside (Nav.cs). Timed by its real length, corners and all.</summary>
    void Leg(int i, int to, double t)
    {
        var m = M;
        if (i < _hdAt.Length) _hdAt[i] = 0;
        var (x, y) = Spot(i, to, _cOut[i]);
        double fx = _cX1[i], fy = _cY1[i];
        var via = _cVia.AsSpan(i * ViaMax * 2, ViaMax * 2);
        int site = m.BSite[to], nv;
        if (_cOut[i])
        {
            bool spot = (_cSpot[i] && _cJob[i] == JobGo || _cJob[i] is JobDrive or JobPatch) && to == _cFor[i];
            var (sx, sy) = spot ? (x, y) : Spot(i, to, true, SeedSlot);
            var (ox, oy) = Spot(i, _cAt[i], true, SeedSlot);
            nv = m.Nav.Outside(site, fx, fy, x, y, !spot, sx, sy, ox, oy, i, t, via);
        }
        else nv = m.Nav.Inside(site, fx, fy, _cAt[i], to, via);
        _cViaN[i] = (byte)nv;
        double dist = CrewMemberSnap.Length(fx, fy, x, y, via[..(2 * nv)]);
        _cX0[i] = fx; _cY0[i] = fy; _cT0[i] = t;
        _cX1[i] = x; _cY1[i] = y; _cT1[i] = t + dist / _walkSpeed * (_cOut[i] ? Uphill(fx, fy, x, y, via[..(2 * nv)], dist) * (Trodden(fx, fy, x, y, via[..(2 * nv)], dist) is var tr ? tr * LoadedWalk(i, tr) : 1) : 1);
        _cAt[i] = to;
        _cPhase[i] = OnLeg;
        _cNext[i] = _cT1[i];
    }

    /// <summary>How much longer an outside walk takes for the slopes on it (Tobler, World/Land.cs): 1 on the flat zone, a few reads each few metres off it.</summary>
    double Uphill(double x0, double y0, double x1, double y1, ReadOnlySpan<double> via, double dist)
    {
        if (dist <= 0) return 1;
        var land = M.Land;
        double sum = 0, ax = x0, ay = y0;
        for (int k = 0; k <= via.Length / 2; k++)
        {
            var (bx, by) = k < via.Length / 2 ? (via[2 * k], via[2 * k + 1]) : (x1, y1);
            sum += Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay)) * land.WalkStretch(ax, ay, bx, by);
            (ax, ay) = (bx, by);
        }
        return sum / dist;
    }

    /// <summary>The slot whose spot at a building is its middle one (spread 0 by an outdoor building and by a lock's outer door): every
    /// colonist's walk there shares the field seeded on it.</summary>
    const int SeedSlot = 7;

    /// <summary>A dead colonist stays where they fell.</summary>
    void Fall(int i, double t)
    {
        var (x, y) = PositionAt(i, t);
        _cViaN[i] = 0;
        _cX0[i] = _cX1[i] = x; _cY0[i] = _cY1[i] = y; _cT0[i] = _cT1[i] = t;
        _cNext[i] = double.PositiveInfinity;
    }

    (double X, double Y) PositionAt(int i, double t)
    {
        double span = _cT1[i] - _cT0[i];
        double f = span > 0 ? Math.Clamp((t - _cT0[i]) / span, 0, 1) : 1;
        var (x, y, _, _) = CrewMemberSnap.Walked(_cX0[i], _cY0[i], _cX1[i], _cY1[i], _cVia.AsSpan(i * ViaMax * 2, 2 * _cViaN[i]), f);
        return (x, y);
    }

    /// <summary>Where colonist i stands at building b: inside a room, by the lock's inner or outer door, or at an outdoor building's edge nearest the lock.</summary>
    (double X, double Y) Spot(int i, int b, bool outside, int slotAs = -1)
    {
        var m = M;
        if (slotAs < 0 && outside && _cSpot[i] && _cJob[i] == JobGo && b == _cFor[i]) return (_cGoX[i], _cGoY[i]); // "go here": the spot itself
        if (slotAs < 0 && outside && _cJob[i] == JobDrive && b == _cFor[i] && _cRide[i] >= 0) return Door(_cRide[i]); // to drive: the vehicle's door
        if (slotAs < 0 && outside && _cJob[i] == JobPatch && b == _cFor[i] && PatchOf(i) is var hole and >= 0) return (_hoX[hole], _hoY[hole]); // the holed wall
        int slot = slotAs >= 0 ? slotAs : _slot[i];
        var box = m.BBox[b];
        double bx = m.BX[b], by = m.BY[b], hx = box.Hx, hy = box.Hy;   // spots are laid out in the building's own frame
        int site = m.BSite[b];
        int a = m.SiteAirlock[site];
        if (m.BAirlock[b] >= 0)
        {
            double dx = m.AOutX[m.BAirlock[b]], dy = m.AOutY[m.BAirlock[b]];
            double reach = box.Wall(dx, dy);
            int lanes = Math.Max(3, m.APorts[m.BAirlock[b]] / 2);   // a wide bank is walked to over its whole width
            double side = slotAs == SeedSlot ? 0 : (slot % lanes - (lanes - 1) / 2.0) * Math.Max(0.5, (2 * box.Wall(-dy, dx) - 1.5) / lanes);
            return outside
                ? (bx + dx * (reach + 1.2) - dy * side, by + dy * (reach + 1.2) + dx * side)
                : (bx - dx * reach * 0.3 - dy * side * 0.5, by - dy * reach * 0.3 + dx * side * 0.5);
        }
        if (m.BIndoor[b] && !outside)
        {
            if (_cJob[i] == JobUse && b == _cFor[i] && _cPick[i] >= 0 && m.BUse[b] is var use and >= 0) // washing, working out: the room's own spots, in a row
                return box.World(hx * 0.55 * (m.USeats[use] > 1 ? 2.0 * _cPick[i] / (m.USeats[use] - 1) - 1 : 0), hy * 0.5);
            bool alongX = hx >= hy;
            int place = m.BPlace[b];
            if (place >= 0 && m.PSeats[place] >= _bunkGridSeats)
            {
                // a big home (habitats, 12-21): bunks in a grid, each colonist their own; by day a picked spot is another bunk's place
                int seats = (int)Math.Round(m.PSeats[place]);
                int k = _bed[i] == b ? _bedSlot[i] : slot;
                bool meal = _cPick[i] == MealPick && (b == HomeOf(i) || _cJob[i] == JobEat && b == _cFor[i]);
                if (!meal && _cPick[i] >= 0) k += (_cPick[i] + 1) * 7;
                k = ((k % seats) + seats) % seats;
                double len = (alongX ? hx : hy) * 2 * 0.85, wid = (alongX ? hy : hx) * 2 * 0.85;
                // the galley is the first third of the floor (along its length), the bunks the other two thirds (the view draws the same grid)
                double off = meal ? -len / 3 : len / 6;
                len = meal ? len / 3 : len * 2 / 3;
                int cols = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(seats * len / Math.Max(0.1, wid))));
                int rows = Math.Max(1, (seats + cols - 1) / cols);
                double ga = off - len / 2 + len * (k % cols + 0.5) / cols, gc = -wid / 2 + wid * (k / cols % rows + 0.5) / rows;
                return alongX ? box.World(ga, gc) : box.World(gc, ga);
            }
            if (_cPick[i] < 0 && _bed[i] == b) slot = _bedSlot[i]; // their own bunk in a small home
            if (_cPick[i] == MealPick && (b == HomeOf(i) || _cJob[i] == JobEat && b == _cFor[i]))
            {
                // the table: a ring of seats a third of the way along the room, one seat each by their slot
                double ang = slot * 2.39996, r = Math.Min(1.1, Math.Min(hx, hy) * 0.45);
                double ta = -(alongX ? hx : hy) * 0.33;
                double ox2 = Math.Cos(ang) * r, oy2 = Math.Sin(ang) * r;
                return alongX ? box.World(ta + ox2, oy2) : box.World(ox2, ta + oy2);
            }
            // along the room's long side, two rows: their own bunk at night, the picked spot by day
            if (_cPick[i] >= 0 && b == HomeOf(i)) slot = _cPick[i] + 3;
            double along = ((slot % 4) - 1.5) * Math.Min(1.5, (alongX ? hx : hy) * 0.4) + (slot >= 4 ? ((slot / 8) % 2 == 0 ? 0.6 : -0.6) : 0);
            double across = ((slot / 4) % 2 - 0.5) * Math.Min(1.0, (alongX ? hy : hx) * 0.4);
            return alongX ? box.World(along, across) : box.World(across, along);
        }
        if (m.BIndoor[b] && m.Hatch(b) is { } nook && !double.IsNaN(nook.X)) return nook;
        // outdoor: the footprint's edge nearest the lock's outer door, a step out, spread by slot
        double ox = bx, oy = by - hy - 10;
        for (int k = m.SiteLockStart[site], near = int.MaxValue; k < m.SiteLockStart[site + 1]; k++) // the nearest lock's side
        {
            int lb = m.ABuilding[m.SiteLockList[k]];
            int d2 = (int)Math.Min(int.MaxValue - 1, (m.BX[lb] - bx) * (m.BX[lb] - bx) + (m.BY[lb] - by) * (m.BY[lb] - by));
            if (d2 < near) { near = d2; a = m.SiteLockList[k]; }
        }
        if (a >= 0) { var o = Spot(i, m.ABuilding[a], true, SeedSlot); ox = o.X; oy = o.Y; }
        if (m.BDef[b].WorkSide is var ws && ws != (0, 0)) // people work on this one from a side of its own
        {
            var (sx, sy) = Placement.Turn(ws.X * (hx + hy), ws.Y * (hx + hy), m.BRot[b]);
            (ox, oy) = (bx + sx, by + sy);
        }
        var (lx, ly) = box.Local(ox, oy);
        double ex = Math.Clamp(lx, -hx, hx), ey = Math.Clamp(ly, -hy, hy);
        double step = _standOutM;
        bool sideways = Math.Abs(ex / Math.Max(hx, 1e-9)) >= Math.Abs(ey / Math.Max(hy, 1e-9));
        (double X, double Y) Beside(double spread) => sideways
            ? box.World(Math.Sign(ex == 0 ? 1 : ex) * (hx + step), Math.Clamp(ey + spread, -hy, hy))
            : box.World(Math.Clamp(ex + spread, -hx, hx), Math.Sign(ey == 0 ? -1 : ey) * (hy + step));
        var mid = Beside(0);   // everybody's walk ends round this one (SeedSlot), so nobody's own spot may lie round a corner of something from it
        var ring = m.Ring(b);
        double s = ring.Of(mid.X, mid.Y);
        if (ring.Open(s) && ring.Off(mid.X, mid.Y) < step)
        {
            var own = Beside(((slot % 5) - 2) * 0.6);
            double there = ring.Of(own.X, own.Y);
            return ring.Open(there) && Math.Abs(ring.Way(s, there)) <= 2 * _standApartM ? own : mid;
        }
        // another building stands there (a room docked on, the next panel of the row): the nearest open ground round it
        double free = ring.OpenNear(s);
        if (double.IsNaN(free)) return mid;
        double aside = (slot % 5 - 2) * _standApartM;   // SeedSlot's is 0
        for (double way = Math.Abs(aside); way > 0; way -= _standApartM)   // to either side of it, as far as that is open
            foreach (double go in new[] { Math.Sign(aside) * way, -Math.Sign(aside) * way })
                if (ring.Open(free + go) && Math.Abs(ring.Way(free, free + go) - go) < 1e-6) { free += go; way = 0; break; }
        var at = ring.At(free);
        return (at.X, at.Y);
    }

    /// <summary>SplitMix64: the colonists' own stream.</summary>
    double Next01() => Next01(ref _crewRng);

    CrewDoing DoingOf(int i)
    {
        if (!_alive[i]) return CrewDoing.Dead;
        if (_cPhase[i] == InLock) return CrewDoing.WaitingLock;
        if (_cPhase[i] == Riding) return Afoot(i) ? AfootDoing(i) : CrewDoing.Driving;
        if (_cJob[i] is JobHaul or JobCarry) return CrewDoing.Hauling;
        if (_cJob[i] == JobSpares) return CrewDoing.FetchingSpares;
        if (_cJob[i] == JobRepair && _cPhase[i] == AtPlace && _cAt[i] == _cFor[i]) return M.JWear[_cTask[i]] >= 0 ? CrewDoing.Repairing : CrewDoing.Cleaning;
        if (_cPhase[i] == OnLeg) return CrewDoing.Walking;
        if (_cJob[i] == JobBuild && _cAt[i] == _cFor[i]) return CrewDoing.Building;
        if (_cJob[i] == JobTend && _cAt[i] == _cFor[i]) return CrewDoing.Tending;
        if (_cJob[i] == JobOperate && _cAt[i] == _cFor[i] && _cPhase[i] == AtPlace) return CrewDoing.Operating;
        if (_cJob[i] == JobEat && _cPhase[i] == AtPlace && _cAt[i] == _cFor[i] && !_cOut[i]) return CrewDoing.Eating;
        if (_cJob[i] == JobRest && _cPhase[i] == AtPlace && _cAt[i] == _cFor[i] && !_cOut[i]) return CrewDoing.Resting;
        if (_cJob[i] == JobPatch && _cPhase[i] == AtPlace && _cCarry[i] > 0) return CrewDoing.Patching;
        if (_cJob[i] == JobUse && _cPhase[i] == AtPlace && _cAt[i] == _cFor[i] && !_cOut[i]) return M.UServes[M.BUse[_cFor[i]]] switch { Model.UseWash => CrewDoing.Washing, Model.UseMeet => CrewDoing.Meeting, _ => CrewDoing.Exercising };
        if (_cJob[i] == JobShelter && _cPhase[i] == AtPlace && _cAt[i] == _cFor[i] && !_cOut[i]) return CrewDoing.Sheltering;
        if (_cJob[i] == JobGo && _cPhase[i] == AtPlace && _cAt[i] == _cFor[i]) return _cOut[i] ? CrewDoing.Chore : CrewDoing.Indoors;
        int home = HomeOf(i);
        if (_cAt[i] == home && !_cOut[i]) return _cNap[i] || OwnNight(i, _time) ? CrewDoing.Sleeping : CrewDoing.Indoors;
        return _cOut[i] ? CrewDoing.Chore : CrewDoing.Indoors;
    }
}

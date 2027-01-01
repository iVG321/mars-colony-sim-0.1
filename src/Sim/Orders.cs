using MarsColony.Data;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// The player's word to one colonist (Plan's CrewOrder and RestOrder) and each colonist's work priorities (Plan's PriorityOrder).
/// An order is taken at the colonist's next think, at once (a walk is cut where they stand; a load in hand is delivered first).
/// It is one job, then their own day again. It moves only the colonist: what the job gets (kit, power, spares) is still the
/// solver's grant in the job's own band. The priorities pick which work a colonist takes first; the band still orders it within.
/// </summary>
public sealed partial class Colony
{
    const byte JobGo = 8, JobRest = 9;
    const byte OrderNone = 0, OrderDo = 1, OrderRest = 2, OrderGo = 3, OrderStop = 4;

    // ---- state (copied by Clone)
    int[] _cOrder = Array.Empty<int>();        // the building the player sent them to, waiting for their next think, -1 none
    byte[] _cOrderKind = Array.Empty<byte>();  // OrderNone, OrderDo, OrderRest
    int[] _cByYou = Array.Empty<int>();        // the building of the job the player gave them, -1 while it is their own pick
    double[] _cRestTill = Array.Empty<double>();
    double[] _cGoX = Array.Empty<double>(), _cGoY = Array.Empty<double>(); // a "go here" spot: waiting in the order, then the spot they walk to
    bool[] _cSpot = Array.Empty<bool>();       // their JobGo heads for (_cGoX, _cGoY), not for the building _cFor (the spot's anchor)
    int[] _cOrderFor = Array.Empty<int>();     // a build, haul or repair order that stands until it is done: its building, -1 none
    byte[] _cOrderJob = Array.Empty<byte>();   // and the job it began as (JobBuild, JobHaul, JobRepair...)
    byte[] _cEndWhy = Array.Empty<byte>();     // the last order that ended: why (Snapshot.OrderEndWhy), what job, its building and name, when
    byte[] _cEndJob = Array.Empty<byte>();
    int[] _cEndFor = Array.Empty<int>();
    string[] _cEndName = Array.Empty<string>();
    double[] _cEndT = Array.Empty<double>();
    // deaths: what of (Snapshot.DeathCause), when, where (the building's name, kept if it goes), the reading and the line it crossed
    byte[] _cDiedOf = Array.Empty<byte>();
    double[] _cDiedT = Array.Empty<double>(), _cDiedVal = Array.Empty<double>(), _cDiedLine = Array.Empty<double>();
    string[] _cDiedAt = Array.Empty<string>();

    // ---- from the plan (rebuilt when it changes): per colonist and kind of work, its level (WorkKind.Never..Last)
    [NotSaved] byte[] _cPrio = Array.Empty<byte>();
    [NotSaved] bool[] _cPrioPlain = Array.Empty<bool>(); // every level normal: one pass, as before priorities
    [NotSaved] int _prioVersion = -1;
    [NotSaved] double _restS, _stintS;
    [NotSaved] int[] _cSeat = Array.Empty<int>(); // per colonist: the plant the player gave them a seat at (from the Plan), -1 none
    [NotSaved] int[] _cSite = Array.Empty<int>(); // per colonist: the building whose site the player gave them a place on (from the Plan), -1 none
    [NotSaved] int _seatVersion = -1;
    [NotSaved] Model? _seatModel;
    [NotSaved] double _orderAtS = double.NaN; // while orders are taken between ticks: the moment the player gave them (TakeOrdersNow)

    void InitOrders(CrewDef crew)
    {
        int n = _alive.Length;
        _cOrder = Enumerable.Repeat(-1, n).ToArray(); _cOrderKind = new byte[n];
        _cByYou = Enumerable.Repeat(-1, n).ToArray(); _cRestTill = new double[n];
        _cGoX = new double[n]; _cGoY = new double[n]; _cSpot = new bool[n];
        _cOrderFor = Enumerable.Repeat(-1, n).ToArray(); _cOrderJob = new byte[n]; _cEndWhy = new byte[n]; _cEndJob = new byte[n];
        _cEndFor = Enumerable.Repeat(-1, n).ToArray(); _cEndName = Enumerable.Repeat("", n).ToArray(); _cEndT = new double[n];
        _cDiedOf = new byte[n]; _cDiedT = new double[n]; _cDiedVal = new double[n]; _cDiedLine = new double[n]; _cDiedAt = Enumerable.Repeat("", n).ToArray();
        OrderNumbers(crew);
    }

    void OrderNumbers(CrewDef crew) { _restS = crew.Need("rest_order_h") * 3600; _stintS = crew.Need("order_stint_h") * 3600; _prioVersion = -1; }

    void CopyOrders(Colony o)
    {
        _cStopped = (int[])o._cStopped.Clone();
        _cOrder = (int[])o._cOrder.Clone(); _cOrderKind = (byte[])o._cOrderKind.Clone();
        _cByYou = (int[])o._cByYou.Clone(); _cRestTill = (double[])o._cRestTill.Clone();
        _cGoX = (double[])o._cGoX.Clone(); _cGoY = (double[])o._cGoY.Clone(); _cSpot = (bool[])o._cSpot.Clone();
        _cOrderFor = (int[])o._cOrderFor.Clone(); _cOrderJob = (byte[])o._cOrderJob.Clone(); _cEndWhy = (byte[])o._cEndWhy.Clone(); _cEndJob = (byte[])o._cEndJob.Clone();
        _cEndFor = (int[])o._cEndFor.Clone(); _cEndName = (string[])o._cEndName.Clone(); _cEndT = (double[])o._cEndT.Clone();
        _cDiedOf = (byte[])o._cDiedOf.Clone(); _cDiedT = (double[])o._cDiedT.Clone(); _cDiedVal = (double[])o._cDiedVal.Clone();
        _cDiedLine = (double[])o._cDiedLine.Clone(); _cDiedAt = (string[])o._cDiedAt.Clone();
        _restS = o._restS; _stintS = o._stintS; _prioVersion = -1;
    }

    void GrowOrders(int k, double t)
    {
        _cOrder = Grow(_cOrder, k, -1); _cOrderKind = Grow(_cOrderKind, k, OrderNone);
        _cByYou = Grow(_cByYou, k, -1); _cRestTill = Grow(_cRestTill, k, 0.0);
        _cGoX = Grow(_cGoX, k, 0.0); _cGoY = Grow(_cGoY, k, 0.0); _cSpot = Grow(_cSpot, k, false);
        _cOrderFor = Grow(_cOrderFor, k, -1); _cOrderJob = Grow(_cOrderJob, k, (byte)0); _cEndWhy = Grow(_cEndWhy, k, (byte)0); _cEndJob = Grow(_cEndJob, k, (byte)0);
        _cEndFor = Grow(_cEndFor, k, -1); _cEndName = Grow(_cEndName, k, ""); _cEndT = Grow(_cEndT, k, 0.0);
        _cDiedOf = Grow(_cDiedOf, k, (byte)0); _cDiedT = Grow(_cDiedT, k, 0.0); _cDiedVal = Grow(_cDiedVal, k, 0.0); _cDiedLine = Grow(_cDiedLine, k, 0.0); _cDiedAt = Grow(_cDiedAt, k, "");
        _cMeal = Grow(_cMeal, k, 0); _cNight = Grow(_cNight, k, false);
        _cRide = Grow(_cRide, k, -1);
        for (int i = _cMeal.Length - k; i < _cMeal.Length; i++) _cMeal[i] = LastMealBefore(i, t); // a landing crew eats from their next meal on
        _prioVersion = -1;
    }

    /// <summary>Inputs phase: a crew order waits on the colonist; they think this tick.</summary>
    void CrewOrderTaken(Order o)
    {
        var m = M;
        int i; int b = -1; byte kind;
        double gx = 0, gy = 0, atS = double.NaN;
        if (o is CrewOrder co)
        {
            i = co.Colonist; b = Array.IndexOf(m.BId, co.BuildingId); kind = OrderDo; atS = co.AtS;
            if (b < 0) { if (i >= 0 && i < _alive.Length) { _cEndWhy[i] = (byte)OrderEndWhy.Gone; _cEndJob[i] = JobGo; _cEndFor[i] = -1; _cEndName[i] = co.BuildingId; _cEndT[i] = _time; } return; }
        }
        else if (o is RestOrder ro) { i = ro.Colonist; kind = OrderRest; atS = ro.AtS; }
        else if (o is GoOrder go) { i = go.Colonist; kind = OrderGo; gx = go.X; gy = go.Y; atS = go.AtS; }
        else if (o is StopOrder so) { i = so.Colonist; kind = OrderStop; atS = so.AtS; }
        else return;
        if (i < 0 || i >= _alive.Length || !_alive[i]) return;
        if (Child(i) && kind is OrderDo or OrderGo)
        {
            _cEndWhy[i] = (byte)OrderEndWhy.TooYoung; _cEndJob[i] = JobGo; _cEndFor[i] = b; _cEndName[i] = b >= 0 ? m.BName[b] : ""; _cEndT[i] = _time;
            return;
        }
        if (i < _offTill.Length) _offTill[i] = 0;   // the player's word: the day off is over
        double tEnd = _time + m.Dt;
        if (double.IsNaN(atS)) atS = _orderAtS;   // the order's own moment, else the batch's (TakeOrdersNow)
        if (double.IsNaN(atS) || !_posed)
        {
            // given with no moment (a script, the runner): taken at their next think, by this tick's end at the latest
            if (kind == OrderStop) StopTaken(i);
            _cOrder[i] = b; _cOrderKind[i] = kind;
            if (kind == OrderGo) { _cGoX[i] = gx; _cGoY[i] = gy; }
            _cNext[i] = Math.Min(_cNext[i], tEnd);
            return;
        }
        // the player's click, at the moment the view showed (inside this tick): the thinks they had due before it run first, then they take
        // the order right there, so the new walk starts where they were drawn and the snapshot taken after shows it the same frame. Taken at
        // the tick's end instead, the colonist walked on the old leg up to a real second at 1x before turning.
        // on a walk, the moment may be a little before this tick (the view plays a walk it learnt of late from its start, CrewLayer): the
        // cut is still on the walk they are on, so the new one starts where they were drawn
        double lo = _cPhase[i] == OnLeg ? Math.Max(_time - m.Dt, Math.Min(_time, _cT0[i])) : _time;
        double tc = Math.Clamp(atS, lo, tEnd);
        for (int k = 0; k < 6 && _cNext[i] < tc; k++) Think(i, _cNext[i], tEnd);
        if (kind == OrderStop) StopTaken(i);
        _cOrder[i] = b; _cOrderKind[i] = kind;
        if (kind == OrderGo) { _cGoX[i] = gx; _cGoY[i] = gy; }
        _cNext[i] = Math.Min(_cNext[i], tc);
        for (int k = 0; k < 6 && _cNext[i] <= tc; k++) Think(i, _cNext[i], tEnd);
    }

    /// <summary>The plan's priorities as a flat array, when the plan changed or the crew grew.</summary>
    void PrioritiesFromPlan()
    {
        int n = _alive.Length, W = WorkKind.Names.Length;
        if (Plan.Version == _prioVersion && _cPrio.Length == n * W) return;
        _prioVersion = Plan.Version;
        var old = _cPrio.Length == n * W ? _cPrio : null;
        _cPrio = new byte[n * W]; _cPrioPlain = new bool[n];
        bool any = Plan.AnyPriority;
        for (int i = 0; i < n; i++)
        {
            bool plain = true;
            for (int w = 0; w < W; w++)
            {
                int v = Child(i) ? WorkKind.Never : any ? Plan.PriorityOf(i, WorkKind.Names[w]) : WorkKind.Normal;
                _cPrio[i * W + w] = (byte)v;
                plain &= v == WorkKind.Normal;
            }
            _cPrioPlain[i] = plain;
            // a level changed: they put down what they picked by the old levels and look again now
            if (old != null && !old.AsSpan(i * W, W).SequenceEqual(_cPrio.AsSpan(i * W, W))) Repick(i);
        }
    }

    /// <summary>The seats the player assigned, as building indexes for this model; a colonist given a new seat looks again now.</summary>
    void SeatsFromPlan()
    {
        var m = M;
        int n = _alive.Length;
        if (Plan.Version == _seatVersion && ReferenceEquals(_seatModel, m) && _cSeat.Length == n) return;
        var old = _cSeat.Length == n && ReferenceEquals(_seatModel, m) ? _cSeat : null;
        _seatVersion = Plan.Version; _seatModel = m;
        int[] seat = new int[n], onSite = new int[n];
        Array.Fill(seat, -1);
        Array.Fill(onSite, -1);
        List<int>? done = null;
        foreach (var (c, id) in Plan.Seats)
        {
            if (c < 0 || c >= n) continue;
            if (id.StartsWith(ColonyPlan.SiteMark, StringComparison.Ordinal))
            {
                int s = Array.IndexOf(m.BId, id[ColonyPlan.SiteMark.Length..]);
                if (s >= 0 && m.BWork[s] >= 0) onSite[c] = s; else (done ??= new List<int>()).Add(c);
                continue;
            }
            int b = Array.IndexOf(m.BId, id);
            if (b >= 0 && m.BOperate[b] >= 0 && !RunsAlone(m.BOperate[b])) seat[c] = b;
        }
        if (done != null) { Plan.SiteDone(done); _seatVersion = Plan.Version; }
        var oldSite = old != null ? _cSite : null;
        (_cSeat, _cSite) = (seat, onSite);
        if (old != null) for (int i = 0; i < n; i++) if (seat[i] >= 0 && seat[i] != old[i] || onSite[i] >= 0 && onSite[i] != oldSite![i]) Repick(i);
    }

    /// <summary>The place the player gave colonist i, for the picture: the plan's own word when it is newer than the last tick (an order given while the game stands still).</summary>
    (string? Plant, string? Site) PlaceNow(int i)
    {
        if (Plan.Version == _seatVersion) return (SeatOf(i) is var p and >= 0 ? M.BId[p] : null, _cSite[i] is var s and >= 0 ? M.BId[s] : null);
        if (!Plan.Seats.TryGetValue(i, out var id)) return (null, null);
        bool site = id.StartsWith(ColonyPlan.SiteMark, StringComparison.Ordinal);
        if (site) id = id[ColonyPlan.SiteMark.Length..];
        int b = Array.IndexOf(M.BId, id);
        return b < 0 ? (null, null) : site ? (null, M.BWork[b] >= 0 ? id : null) : (M.BOperate[b] >= 0 ? id : null, null);
    }

    /// <summary>The building whose site colonist i has a place on, -1 if none.</summary>
    int SiteOf(int i) { SeatOf(i); return _cSite[i] >= 0 ? _cSite[i] : SitePostOf(i); }

    /// <summary>What there is for colonist i on the site they have a place on: with somebody building and nobody fetching they bring the next load, else they build
    /// as long as what is there lets them, else they fetch. With the next load in somebody else's hands whoever is there already waits for it. Else they help elsewhere and look
    /// here again after it: nobody walks over only to stand there (Ivo, 2026-12-27).</summary>
    (byte Job, int For) SiteStep(int i, int b)
    {
        var m = M;
        int w = m.BWork[b];
        if (w < 0 || SiteHeld(b) || FlareHold || RideNow(b)) return (JobNone, -1);
        bool build = _cAt[i] == b && !_cOut[i] == M.BIndoor[b] ? CanProgress(w) : WorthBuilding(w), fetched = false, near = false;
        for (int k = m.WMatStart[w]; k < m.WMatEnd[w]; k++) { near |= _mInflight[k] > KitEps; fetched |= near || _mHaulers[k] + _mWaiting[k] > 0; }
        if (build && _cAt[i] != b && _wBuilders[w] > 0)   // the crew there are through with what the materials allow before this one has walked over
        {
            var (x, y) = PositionAt(i, _time);
            double left = (m.WDown[w] ? m.WNeedS[w] : WorkCap(w)) - _bDone[b];
            build = left / _wBuilders[w] > Math.Sqrt((x - m.BX[b]) * (x - m.BX[b]) + (y - m.BY[b]) * (y - m.BY[b])) / _walkSpeed;
        }
        int load = m.WDown[w] || build && (_wBuilders[w] == 0 || fetched) ? -1 : HaulPick(w, -1);
        if (load >= 0 && !SiteHeld(Src(load))) { _mHaulers[load]++; _cMat[i] = load; return (JobHaul, b); }
        if (build) { _wBuilders[w]++; return (JobBuild, b); }
        return near && _cAt[i] == b && _cPhase[i] == AtPlace ? (JobGo, b) : (JobNone, -1);
    }

    /// <summary>Colonist i's assigned seat (a building index), -1 if none; rebuilt if the layout changed since.</summary>
    int SeatOf(int i)
    {
        if (!ReferenceEquals(_seatModel, M) || _cSeat.Length != _alive.Length) SeatsFromPlan();
        return _cSeat[i];
    }

    /// <summary>Colonist i puts down work they picked themselves and looks again at once (a meal, bed, a load in hand and the player's
    /// own orders are kept). The tick's crew counts are rebuilt after the orders are taken.</summary>
    void Repick(int i)
    {
        if (!_alive[i]) return;
        if (_cByYou[i] < 0 && !Laden(i) && _cJob[i] is JobBuild or JobHaul or JobOperate or JobTend or JobRepair or JobSpares)
        {
            if (_cTask[i] >= 0) DropTask(i); else { _cJob[i] = JobNone; _cFor[i] = -1; _cMat[i] = -1; }
            _cStay[i] = _time;
        }
        if (_cJob[i] is not (JobEat or JobRest) && _cPhase[i] == AtPlace) _cNext[i] = Math.Min(_cNext[i], _time);
    }

    /// <summary>Which kinds of work colonist i takes at this level (a bit per Work index).</summary>
    int WorkMask(int i, int level)
    {
        int W = WorkKind.Names.Length, mask = 0;
        for (int w = 0; w < W; w++) if (_cPrio[i * W + w] == level) mask |= 1 << w;
        return mask;
    }

    /// <summary>Every kind of work colonist i does at all.</summary>
    int AllWork(int i) { int mask = 0; for (int w = 0; w < WorkKind.Names.Length; w++) if (Does(i, w)) mask |= 1 << w; return mask; }

    bool Does(int i, int work) => _cPrio.Length == 0 || _cPrio[i * WorkKind.Names.Length + work] != WorkKind.Never;

    /// <summary>The colony's work for colonist i: their first level, then normal, then last; within a level, as before (band, then age).</summary>
    (byte Job, int For) PickJobByPriority(int i, int ownO)
    {
        int all = (1 << WorkKind.Names.Length) - 1;
        if (_cPrioPlain.Length == 0 || _cPrioPlain[i]) return PickJob(i, ownO, all);
        for (int level = WorkKind.First; level <= WorkKind.Last; level++)
        {
            int mask = WorkMask(i, level);
            if (mask == 0) continue;
            var pick = PickJob(i, ownO, mask);
            if (pick.Job != JobNone) return pick;
        }
        return (JobNone, -1);
    }

    /// <summary>The order waiting on colonist i, taken now: what they were on is put down, the job at the building is theirs.</summary>
    void TakeOrder(int i, double t)
    {
        var m = M;
        int home = HomeOf(i);
        byte kind = _cOrderKind[i];
        int b = _cOrder[i];
        _cOrderKind[i] = OrderNone; _cOrder[i] = -1;
        if (kind == OrderStop)
        {
            if (_cByYou[i] >= 0) EndOrder(i, _cOrderFor[i] >= 0 ? _cOrderFor[i] : _cByYou[i], OrderEndWhy.Stopped, _cJob[i]);
            else if (_cOrderFor[i] >= 0) EndOrder(i, _cOrderFor[i], OrderEndWhy.Stopped, _cEndJobNow(i));   // the order stood while they ate, slept or went to
            else if (_cFor[i] >= 0 && _cJob[i] is not (JobEat or JobShelter)) EndOrder(i, _cFor[i], OrderEndWhy.Stopped, _cJob[i]);   // work they picked themselves, or a place the plan just took away
            if (_cByYou[i] < 0 && _cJob[i] is JobNone or JobEat or JobShelter)
            {
                // a meal, bed and cover from a flare are no work: they stay. A stroll outside ends
                if (_cJob[i] == JobNone && _cGoal[i] != home) { _cGoal[i] = home; _cStay[i] = t; }
                return;
            }
        }
        else if (b >= 0) MayAgain(i, b);
        if (b < 0 || b != PostOf(i)) LeavePost(i);   // off on the player's word: an open place is the next one's
        _cOrderFor[i] = -1;
        // put down the job they were on (nothing is in their hands here: a load is delivered before an order is taken)
        if (_cTask[i] >= 0) DropTask(i);
        else if (_cJob[i] == JobOperate && _cFor[i] >= 0) _oCrew[m.BOperate[_cFor[i]]]--;
        _cJob[i] = JobNone; _cFor[i] = -1; _cMat[i] = -1;
        _cPick[i] = -1;
        _cStay[i] = double.PositiveInfinity; // set on arrival
        _cSpot[i] = false;
        if (kind == OrderStop)
        {
            // their own day again, from where they stand
            _cByYou[i] = -1;
            _cGoal[i] = home; _cStay[i] = t;
            return;
        }
        if (kind == OrderGo)
        {
            // a spot on the ground: anchored to the outdoor building nearest it at their site (outside, through the lock), drawn at the spot
            int site = _home[i], anchor = -1; double best = double.MaxValue;
            for (int bb = 0; bb < m.BuildingCount; bb++)
            {
                if (m.BSite[bb] != site || m.BIndoor[bb] || m.BAirlock[bb] >= 0) continue;
                double d = (m.BX[bb] - _cGoX[i]) * (m.BX[bb] - _cGoX[i]) + (m.BY[bb] - _cGoY[i]) * (m.BY[bb] - _cGoY[i]);
                if (d < best) { best = d; anchor = bb; }
            }
            if (anchor < 0) { _cGoal[i] = home; _cStay[i] = t; return; }
            _cJob[i] = JobGo; _cFor[i] = anchor; _cByYou[i] = anchor; _cGoal[i] = anchor; _cSpot[i] = true;
            return;
        }
        if (kind == OrderRest)
        {
            _cJob[i] = JobRest; _cFor[i] = home; _cByYou[i] = home;
            _cRestTill[i] = t + _restS;
            _cGoal[i] = home;
            _cPick[i] = (int)(Next01() * IndoorSpots);
            return;
        }
        if (Holed(b))
        {
            // a holed room: they patch it, or the order ends and says why
            if (OrderPatch(i, b)) return;
            EndOrder(i, b, StoredAt(b) >= 0 ? OrderEndWhy.ClosedUp : OrderEndWhy.Holed, JobGo);
            _cGoal[i] = home; _cStay[i] = t;
            return;
        }
        var (job, f) = JobAt(i, b);
        if (job == JobGo && KitComing(b))
        {
            // the site's kit is in another colonist's hands: they go and wait for it, the order standing
            _cJob[i] = JobGo; _cFor[i] = b; _cByYou[i] = b; _cOrderFor[i] = b; _cOrderJob[i] = JobBuild;
            _cGoal[i] = b; _cPick[i] = -1; _cStay[i] = double.PositiveInfinity;
            return;
        }
        if (job == JobGo && HasWork(b))
        {
            // a site, the pad or a plant with nothing to do for them now: said, not walked to (Deck.Intent says it before the click too)
            EndOrder(i, b, WhyNoWork(b), m.BWork[b] >= 0 ? JobBuild : m.BOperate[b] >= 0 ? JobOperate : JobHaul);
            _cGoal[i] = home; _cStay[i] = t;
            return;
        }
        _cJob[i] = job; _cFor[i] = f; _cByYou[i] = f;
        if (job is JobBuild or JobHaul or JobRepair or JobSpares) { _cOrderFor[i] = b; _cOrderJob[i] = job == JobSpares ? JobRepair : job; } // it stands until the site is built, the load carried, the part fixed
    }

    /// <summary>Is the kit for site b in someone's hands or being fetched (so an order to build it waits at the site, not ends)?</summary>
    bool KitComing(int b)
    {
        var m = M;
        int w = m.BWork[b];
        if (w < 0 || m.WDown[w]) return false;
        for (int k = m.WMatStart[w]; k < m.WMatEnd[w]; k++) if (_mInflight[k] > KitEps || _mHaulers[k] + _mWaiting[k] > 0) return true;
        return false;
    }

    bool HasWork(int b) => M.BWork[b] >= 0 || M.BOperate[b] >= 0 || M.BKind[b] == "cargo_pad";

    OrderEndWhy WhyNoWork(int b) => M.BWork[b] >= 0 ? OrderEndWhy.NoKit : M.BOperate[b] >= 0 ? OrderEndWhy.PlantIdle : OrderEndWhy.NothingToCarry;

    byte _cEndJobNow(int i) => _cOrderJob[i] == JobHaul && M.BWork[_cOrderFor[i]] >= 0 ? JobBuild : _cOrderJob[i];

    /// <summary>The player's order to colonist i has ended: why, for which building (its name kept), when. The card and a toast say it.</summary>
    void EndOrder(int i, int b, OrderEndWhy why, byte job)
    {
        _cOrderFor[i] = -1;
        _cEndWhy[i] = (byte)why; _cEndJob[i] = job; _cEndFor[i] = b; _cEndName[i] = b >= 0 ? M.BName[b] : ""; _cEndT[i] = _time;
        if (why == OrderEndWhy.Done && b >= 0) Checked(b);
    }

    /// <summary>Sent to wipe panel b, and it is clean: the nearest dusty one nobody is at, or -1. "Send 4 people" is for the panels, not for four of twenty (SKELETON 18g).</summary>
    int NextPanel(int b)
    {
        var m = M;
        int best = -1, site = m.BSite[b]; double near = double.MaxValue; bool panel = false;
        for (int k = m.SiteJobStart[site]; k < m.SiteJobStart[site + 1]; k++)
        {
            int j = m.SiteJobList[k], at = m.JBuilding[j];
            if (m.JWear[j] >= 0 || m.GLaw[m.JGen[j]] == 1) continue;
            if (at == b) { panel = true; continue; }
            if (_jCrew[j] > 0 || !JobOpen(j)) continue;
            double d = (m.BX[at] - m.BX[b]) * (m.BX[at] - m.BX[b]) + (m.BY[at] - m.BY[b]) * (m.BY[at] - m.BY[b]);
            if (d < near) (near, best) = (d, at);
        }
        return panel ? best : -1;
    }

    /// <summary>A standing order, picked up again (after a load was put down, a meal, a night): the next step of the job at its building,
    /// or its end, with why (built, nothing left to carry, no kit, fixed).</summary>
    bool ContinueOrder(int i)
    {
        var m = M;
        int b = _cOrderFor[i];
        byte was = _cEndJobNow(i);
        var (job, f) = JobAt(i, b);
        if (job is JobBuild or JobHaul or JobRepair or JobSpares)
        {
            _cJob[i] = job; _cFor[i] = f; _cByYou[i] = f;
            _cPick[i] = -1; _cStay[i] = double.PositiveInfinity;
            return true;
        }
        if (job == JobOperate && f >= 0) _oCrew[m.BOperate[f]]--; // JobAt counted a seat it will not take
        if (job == JobGo && KitComing(b)) { _cJob[i] = JobGo; _cFor[i] = b; _cByYou[i] = b; _cPick[i] = -1; _cStay[i] = double.PositiveInfinity; return true; }
        if (was == JobRepair && NextPanel(b) is var p and >= 0 && JobAt(i, p) is { Job: JobRepair } next)
        {
            Checked(b); _cOrderFor[i] = p;
            _cJob[i] = next.Job; _cFor[i] = next.For; _cByYou[i] = next.For; _cPick[i] = -1; _cStay[i] = double.PositiveInfinity;
            return true;
        }
        bool done = m.BWork[b] < 0 || m.BKind[b] == "cargo_pad" || was == JobRepair || (m.WDown[m.BWork[b]] && !CanProgress(m.BWork[b]));
        EndOrder(i, b, done ? OrderEndWhy.Done : OrderEndWhy.NoKit, was);
        return false;
    }

    /// <summary>The one job at building b for colonist i: build its site, carry a load for it (or, at the pad or a store, for the oldest
    /// site that wants one from there), run its plant, fit its spares, tend it; none: just go there and look (JobGo).</summary>
    (byte Job, int For) JobAt(int i, int b)
    {
        var m = M;
        int w = m.BWork[b];
        var (seat, place) = PlaceNow(i);
        if (w >= 0)
        {
            if (place == m.BId[b] && SiteStep(i, b) is { Job: JobBuild or JobHaul } step) return step;   // theirs: they carry and build by turns
            if (CanProgress(w)) { _wBuilders[w]++; return (JobBuild, b); }
            if (!m.WDown[w] && HaulPick(w, -1) is var q and >= 0) { _mHaulers[q]++; _cMat[i] = q; return (JobHaul, b); }
        }
        // a source of site materials (the cargo pad's kits, a store): the oldest site that wants a load from it
        for (int ww = 0; ww < m.WorkCount; ww++)
        {
            if (m.WDown[ww] || RideNow(m.WBuilding[ww])) continue;
            int q = HaulPick(ww, b);
            if (q < 0) continue;
            _mHaulers[q]++; _cMat[i] = q;
            return (JobHaul, m.WBuilding[ww]);
        }
        int o = m.BOperate[b];
        if (o >= 0 && (PlantReady(o) || seat == m.BId[b] && PlaceOpenTo(i, b, true))) { _oCrew[o]++; return (JobOperate, b); }
        // a worn part or a dusty panel here: fit spares (fetching them first) or clean
        int site = m.BSite[b];
        for (int k = m.SiteJobStart[site]; k < m.SiteJobStart[site + 1]; k++)
        {
            int j = m.SiteJobList[k];
            if (m.JBuilding[j] != b || !JobOpen(j)) continue;
            bool fetch = SparesShort(j) > KitEps;
            if (fetch && (m.SiteSparesPad[site] < 0 || NetLevelNow(m.SiteNet[site, m.ResSpares]) <= KitEps)) continue;
            _jCrew[j]++; _cTask[i] = j;
            return (fetch ? JobSpares : JobRepair, b);
        }
        if (m.BTend[b] >= 0) return (JobTend, b);
        return (JobGo, b);
    }

    /// <summary>A load for site work w that its source has and its store has room for (the material furthest behind), only from source
    /// building `from` if given; -1 if none.</summary>
    int HaulPick(int w, int from, bool turn = false)
    {
        var m = M;
        int pick = -1; double pickFrac = double.MaxValue;
        for (int q = m.WMatStart[w]; q < m.WMatEnd[w]; q++)
        {
            if (m.MSource[q] < 0 || Holed(Src(q)) || (from >= 0 && Src(q) != from) || (m.MIsKit[q] && !_mKitOk[q]) || FarMat(q) && OnFoot(m.WSite[w], m.MRes[q]) == 0) continue;   // far: the rover brings it (TrayHaul.cs)
            double crate = _solidOf.Length > 0 && !m.MIsKit[q] && _solidOf[m.MRes[q]] is { } sd ? Math.Min(m.MCrate[q], sd.LoadKg) : m.MCrate[q], going = (_mHaulers[q] + _mWaiting[q]) * crate;
            double load = Math.Min(crate, MatRoom(q) - going);
            if (load <= KitEps || ForSiteKg(q) - (turn ? KeptAhead(w, q) : 0) < going + load - KitEps) continue;
            double frac = (_mHave[q] + _mInflight[q] + going) / m.MCap[q];
            if (frac < pickFrac) { pick = q; pickFrac = frac; }
        }
        return pick;
    }

    /// <summary>What lies in material q's source and is meant for a battery, or a site the player wants first, further up the queue (kg): beams come a few at a time, and without this every small thing behind the battery
    /// took them before there were enough for it. Only for what is made here, and only for sites that could take it now.</summary>
    double KeptAhead(int w, int q)
    {
        var m = M;
        if (_solidOf.Length == 0 || m.MIsKit[q] || _solidOf[m.MRes[q]] == null || m.MNet[q] < 0) return 0;
        var queue = WorkQueue();
        double kept = 0;
        for (int k = m.SiteWorkStart[m.WSite[w]]; k < m.SiteWorkStart[m.WSite[w] + 1] && queue[k] is var o && o != w; k++)
        {
            if (!_workFirst[o] && m.BDef[m.WBuilding[o]].Id != "battery_bank") continue;
            if (m.WDown[o] || SiteHeld(m.WBuilding[o]) || RideNow(m.WBuilding[o])) continue;
            double want = 0; bool ready = true;
            for (int x = m.WMatStart[o]; x < m.WMatEnd[o]; x++) { ready &= !m.MIsKit[x] || _mKitOk[x]; if (m.MNet[x] == m.MNet[q]) want += MatRoom(x); }
            if (ready) kept += want;
        }
        return kept;
    }

    /// <summary>Where the player's word to colonist i points, for the view's line: the order waiting on them, else the job they were given.</summary>
    (double X, double Y)? OrderPoint(int i)
    {
        var m = M;
        if (!_alive[i]) return null;
        switch (_cOrderKind[i])
        {
            case OrderDo: return _cOrder[i] >= 0 ? (m.BX[_cOrder[i]], m.BY[_cOrder[i]]) : null;
            case OrderGo: return (_cGoX[i], _cGoY[i]);
            case OrderRest: { int h = HomeOf(i); return (m.BX[h], m.BY[h]); }
            case OrderStop: return null;
        }
        if (_cByYou[i] < 0) return _cOrderFor[i] >= 0 ? (m.BX[_cOrderFor[i]], m.BY[_cOrderFor[i]]) : null;
        if (_cSpot[i] && _cJob[i] == JobGo) return (_cGoX[i], _cGoY[i]);
        int f = _cFor[i] >= 0 ? _cFor[i] : _cByYou[i];
        return (m.BX[f], m.BY[f]);
    }

    /// <summary>When a stay starts on arrival: a meal, an ordered rest, an ordered stint at a plant, a chore.</summary>
    double StayFrom(int i, double t) => _cJob[i] switch
    {
        JobEat => t + _mealS,
        JobRest => Math.Max(t, _cRestTill[i]),
        JobOperate => t + _stintS,
        JobUse => t + M.UStayS[M.BUse[_cFor[i]]],
        // a "go here" spot outside: long enough to survey it for ice (Survey.cs), however short the chore draw
        _ => _cSpot[i] && _cJob[i] == JobGo && _cOut[i] ? t + Math.Max(_choreS * (0.5 + Next01()), Scout.SurveyTimeS * 1.05) : t + _choreS * (0.5 + Next01()),
    };
}

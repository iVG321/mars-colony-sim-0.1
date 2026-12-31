using MarsColony.Data;
using MarsColony.Plan;

namespace MarsColony.Sim;

/// <summary>
/// Worker numbers (Manor Lords style): the player says how many places are open at a building (StaffOrder); without a number it is on auto and fills as crew come by.
/// A place is closed, open to anyone or somebody's own (Ivo, 2026-12-27). An open one is kept filled by whoever is spare: they have it till they leave for a meal, bed, a wash,
/// danger or a life support repair, and the next spare one steps in. One the player named somebody for (SeatOrder) is theirs and counts towards the number: with nothing to do there they help elsewhere, and are called back when there is.
/// With a night shift each one keeps the machine for half the sol; once the other has been there handover_min, whoever's hours are done helps elsewhere.
///
/// Two sorts of seat. A plant (empty_run 0) runs only while crew stand at it. A looked-after building (empty_run over 0: farms, works that
/// keep people alive, the fission plant) runs day and night by how well it has been looked after lately (its care, 1 to 0), and never under
/// its empty_run: a missed lunch costs nothing, a week without anyone costs it up to that share.
///
/// A plant with a robotics kit on it (upgrades.json "rounds") is the third: it runs alone, below its full rate, and somebody drops by every few hours.
/// Its care is then the time since the last visit, 1 just now to 0 at the hour it stops. Whoever is free makes the rounds, so one person keeps several going;
/// worker numbers, night shifts and named seats are for plants without one.
///
/// A building site has the same numbers (the plan's, under SiteMark). With one set, only so many are on it at a time: they carry for it and build on it by
/// turns, and while it only waits for material they are free hands. On auto whoever is free builds, as many as its cost says, and others carry.
/// </summary>
public sealed partial class Colony
{
    int[] _cPost = Array.Empty<int>();         // per colonist: the building the colony posted them to for its worker number, -1 a free hand
    double[] _oCare = Array.Empty<double>();   // per operate seat: how well its building has been looked after lately, 1 full to 0 (a plant's stays 1)

    [NotSaved] int[] _oStaff = Array.Empty<int>(); // per operate seat: the player's number, -1 auto
    [NotSaved] int[] _oNight = Array.Empty<int>(); // and how many again on the night shift, 0 none
    [NotSaved] int[] _wStaff = Array.Empty<int>(); // per work: the player's number for that site, -1 auto
    [NotSaved] int _postVersion = -1, _postCrew = -1, _postDead = -1;
    [NotSaved] Model? _postModel;
    [NotSaved] double _postHour = double.NaN, _postAt = double.PositiveInfinity;   // when the open places are looked at again before the hour
    [NotSaved] int[] _oShort = Array.Empty<int>(), _wShort = Array.Empty<int>();       // per operate seat, per work: open places nobody stands in now
    [NotSaved] bool _anyGap, _siteGap;

    /// <summary>A building that runs on without crew, slower.</summary>
    bool LookedAfter(int o) => M.OEmptyRun[o] > 0 || M.OAlone[o] > 0;

    /// <summary>A plant with a robotics kit on it: how long since somebody was there (s, counting only while it had work).</summary>
    bool RunsAlone(int o) => M.OAlone[o] > 0;
    double SinceVisitS(int o) => (1 - _oCare[o]) * M.OVisitStopS[o];

    /// <summary>Somebody should look in on it: the visit is due, or they are there and not done.</summary>
    bool VisitCalls(int o, bool there) => there ? _oCare[o] < 1 : SinceVisitS(o) >= M.OVisitEveryS[o];

    /// <summary>How far operate seat o lets its building run now, 0 to 1.</summary>
    double SeatShare(int o)
    {
        var m = M;
        if (RunsAlone(o)) return m.OAlone[o] * Math.Clamp((m.OVisitStopS[o] - SinceVisitS(o)) / (m.OVisitStopS[o] - m.OVisitSlowS[o]), 0, 1);
        if (m.OEmptyRun[o] > 0) return m.OEmptyRun[o] + (1 - m.OEmptyRun[o]) * _oCare[o];
        double full = Math.Min(1, _oSpeed[o] / m.OSeats[o]);
        return full is <= 0 or >= 1 || m.OCurve[o] == 1 ? full : Math.Pow(full, m.OCurve[o]);
    }

    void StaffScratch(Model m)
    {
        if (_oCare.Length != m.OBuilding.Length) { _oCare = new double[m.OBuilding.Length]; Array.Fill(_oCare, 1.0); }
        _oStaff = new int[m.OBuilding.Length];
        Array.Fill(_oStaff, -1);
        _oNight = new int[m.OBuilding.Length]; _oShort = new int[m.OBuilding.Length]; _wShort = new int[m.WorkCount];
        _wStaff = new int[m.WorkCount];
        Array.Fill(_wStaff, -1);
        _postVersion = -1;
    }

    void CopyStaff(Colony o) { _cPost = (int[])o._cPost.Clone(); _oCare = (double[])o._oCare.Clone(); CopyDark(o); }

    /// <summary>A new layout: posts and care follow their buildings by id; a building just stood up starts looked after (its builders were there).</summary>
    (int[] Post, double[] Care) StaffRelayout(Model old, Model m, int[] bMap)
    {
        var post = new int[_cPost.Length];
        for (int i = 0; i < post.Length; i++) post[i] = _cPost[i] >= 0 ? bMap[_cPost[i]] : -1;
        var care = new double[m.OBuilding.Length];
        Array.Fill(care, 1.0);
        for (int o = 0; o < old.OBuilding.Length; o++)
            if (bMap[old.OBuilding[o]] is var b and >= 0 && m.BOperate[b] is var n and >= 0 && old.OAlone[o] > 0 == m.OAlone[n] > 0) care[n] = _oCare[o];   // a kit fitted or taken out: they were there just now
        return (post, care);
    }

    /// <summary>The apply phase: care drifts to what the crew at each looked-after building give it. A full crew for shift_h of a day keeps it at 1.</summary>
    void CareApply(double dt)
    {
        var m = M;
        for (int o = 0; o < m.OBuilding.Length; o++)
        {
            if (RunsAlone(o))
            {
                if (_oAt[o] > 0) _oCare[o] = Math.Min(1, _oCare[o] + dt / m.OVisitS[o]);
                else if (PlantHasWork(o)) _oCare[o] = Math.Max(0, _oCare[o] - dt / m.OVisitStopS[o]);   // storms and flares too: nobody comes by, and it stands still at last
                continue;
            }
            if (m.OEmptyRun[o] <= 0) continue;
            int b = m.OBuilding[o];
            if (!m.BIndoor[b] && (HeldOutside(b, PlantBand(o)) || FlareHold)) continue; // a storm or a flare keeps everyone in: they button it up first, and it keeps
            double given = _oSpeed[o] / m.OSeats[o] * m.CareGain;
            _oCare[o] = Math.Clamp(_oCare[o] + (given - _oCare[o]) * dt / m.CareFadeS, 0, 1);
        }
    }

    /// <summary>On auto, crew come to a looked-after building in its own band once its care has slipped, and see it through; the rest of the
    /// time it only takes hands that have nothing better to do.</summary>
    bool CareCalls(int o, bool there) => _oCare[o] < (there ? M.CareStay : M.CareCall);

    /// <summary>How much the crew eat of a full ration, by the food standard.</summary>
    double Portion => Plan.StandardOf("food") switch { 0 => M.Data.People.Num("portion_sparing"), 2 => M.Data.People.Num("portion_generous"), _ => 1 };

    /// <summary>The building the player's worker number keeps colonist i at, -1 for a free hand.</summary>
    int PostOf(int i) => i < _cPost.Length ? _cPost[i] : -1;

    /// <summary>The site the colony posted colonist i to, -1 if none.</summary>
    int SitePostOf(int i) => PostOf(i) is var b and >= 0 && M.BWork[b] >= 0 ? b : -1;

    /// <summary>May colonist i take an open place on site b: theirs to do, with no place of their own that has work for them.</summary>
    bool CanSite(int i, int b) => _alive[i] && !Child(i) && M.BSite[b] == _home[i] && (Does(i, WorkKind.Build) || Does(i, WorkKind.Haul)) && SeatOf(i) < 0 && !OwnSiteCalls(i) && !StoppedOff(i, JobBuild, b);

    bool CanStaff(int i, int o) => _alive[i] && !Child(i) && M.BSite[M.OBuilding[o]] == _home[i] && Does(i, M.OWork[o]) && SeatOf(i) < 0 && !OwnSiteCalls(i) && !StoppedOff(i, JobOperate, M.OBuilding[o]);

    /// <summary>The player gave them a place on a site and it has something to do now. While it only waits for material they are as free as anybody.</summary>
    bool OwnSiteCalls(int i) { SeatOf(i); return _cSite[i] >= 0 && M.BWork[_cSite[i]] is var w and >= 0 && SiteCalls(w); }

    /// <summary>A site has something worth the walk: a stretch of building, or a load to bring.</summary>
    bool SiteCalls(int w)
    {
        int b = M.WBuilding[w];
        return !SiteHeld(b) && !FlareHold && !RideNow(b) && (WorthBuilding(w) || !M.WDown[w] && HaulPick(w, -1, true) is var k and >= 0 && !SiteHeld(Src(k)));
    }

    /// <summary>Colonist i can be sent to an open place now: up, with nothing of the player's or of their own body's to see to, and not making what a site waits for.</summary>
    bool Spare(int i)
        => _cPost[i] < 0 && _cPhase[i] != Riding && _cByYou[i] < 0 && _cOrderFor[i] < 0 && _cOrderKind[i] == OrderNone && !OffWork(i) && !NightFor(i, _time)
            && _cJob[i] is JobNone or JobHaul or JobBuild or JobTend or JobOperate or JobGo && !Making(i);

    /// <summary>They run a machine that makes what a building site waits for (PickMaker).</summary>
    bool Making(int i)
    {
        if (_cJob[i] != JobOperate || _cFor[i] < 0 || !ReferenceEquals(_wantedModel, M) || M.BOperate[_cFor[i]] is not (var o and >= 0) || _oStaff[o] >= 0) return false;
        foreach (var (site, _, makers, _, sites) in _wanted) if (sites && site == _home[i] && Array.IndexOf(makers, o) >= 0) return true;
        return false;
    }

    /// <summary>They dig or make what the site they have a place on waits for: they go on with it while others of the site's people see to it, or while there is nothing worth building yet.</summary>
    bool MakesForSite(int i, int b)
    {
        if (!Making(i)) return false;
        if (!WorthBuilding(M.BWork[b])) return true;
        for (int k = 0; k < _cSite.Length; k++) if (k != i && _cSite[k] == b && _alive[k]) return true;
        return false;
    }

    /// <summary>Colonist i leaves an open place (a meal, bed, a wash, another job): it is anybody's again, and whoever is spare steps in. A night shift's stays theirs.</summary>
    void LeavePost(int i)
    {
        if (i >= _cPost.Length || _cPost[i] < 0 || _cNight[i]) return;
        _cPost[i] = -1;
        _postAt = _time;
    }

    /// <summary>The other shift has been at the machine long enough to take it over, and colonist i's own hours there are done: they are free till bed.</summary>
    bool Relieved(int i, int o) => _oNight[o] > 0 && _oRelief[o] > 0 && ShiftDone(i, _time);

    /// <summary>The last hours before bed, when the other shift is up: with two shifts at a machine each keeps it for shift_night_h from getting up.</summary>
    bool ShiftDone(int i, double t) => OwnClock(i, t).Hour is var h && (h >= _sleepTo + _nightShiftH || h < _sleepTo);

    /// <summary>How many the player's number at seat o still asks for from the day's people: none for those the night shift has relieved.</summary>
    int DayWanted(int o) => _oStaff[o] <= 0 ? 0 : Math.Max(0, _oStaff[o] - (_oNight[o] > 0 && LocalHour is var h && (h >= _sleepTo + _nightShiftH || h < _sleepTo) ? _oRelief[o] : 0));

    /// <summary>The seat the player gave somebody has something to do. A storm or the cold does not count here: they go in all the same (PlaceOpenTo).</summary>
    bool OwnSeatCalls(int o, bool there) => PlantReady(o, there) && !NoPower(o);

    /// <summary>The inputs phase, every rethink_s: whoever carries or builds elsewhere while their own seat had nothing to do puts that down when it has (a load in hand is delivered first; a repair is finished).</summary>
    void SeatsCallBack()
    {
        if (Math.Floor(_time / _rethinkS) == Math.Floor((_time - M.Dt) / _rethinkS)) return;
        for (int i = 0; i < _alive.Length; i++)
            if (_alive[i] && _cJob[i] is JobBuild or JobHaul && _cCarry[i] <= 0 && _cByYou[i] < 0 && _cOrderFor[i] < 0 && SeatOf(i) is var b and >= 0 && M.BOperate[b] is var o and >= 0
                && !RunsAlone(o) && PlaceOpenTo(i, b, true) && !Relieved(i, o) && OwnSeatCalls(o, false)) Repick(i);
    }

    /// <summary>An open place at seat o has something to do for whoever stands in it.</summary>
    bool PlaceCalls(int o, bool there = false) => PlantReady(o, there) && !NoPower(o) && !HeldOutside(M.OBuilding[o], PlantBand(o)) && !HeldCold(M.OBuilding[o], PlantBand(o)) && (M.BIndoor[M.OBuilding[o]] ? !HeldThin(M.OBuilding[o], PlantBand(o)) : !FlareHold);

    /// <summary>An open place that is short of somebody now, for a colonist who is just looking for work: the highest band first. -1: none.</summary>
    int GapFor(int i)
    {
        if (!_anyGap || _cNight[i]) return -1;
        var m = M;
        int best = -1, band = int.MaxValue;
        for (int k = m.SiteOpStart[_home[i]]; k < m.SiteOpStart[_home[i] + 1]; k++)
            if (m.SiteOpList[k] is var o && _oShort[o] > 0 && PlantBand(o) < band && PlaceCalls(o) && !Relieved(i, o) && CanStaff(i, o)) { best = o; band = PlantBand(o); }
        if (best < 0) return -1;
        _oShort[best]--;
        return _cPost[i] = m.OBuilding[best];
    }

    /// <summary>The same for the sites with open places, in the building queue's order.</summary>
    int SiteGapFor(int i)
    {
        if (!_siteGap || _cNight[i]) return -1;
        var m = M;
        var queue = WorkQueue();
        for (int k = m.SiteWorkStart[_home[i]]; k < m.SiteWorkStart[_home[i] + 1]; k++)
            if (queue[k] is var w && _wShort[w] > 0 && SiteCalls(w) && CanSite(i, m.WBuilding[w])) { _wShort[w]--; return _cPost[i] = m.WBuilding[w]; }
        return -1;
    }

    /// <summary>The plan's numbers for the machines, by day and by night. The picture asks for them too, before the first tick of a colony just loaded.</summary>
    void NumbersFromPlan()
    {
        var m = M;
        for (int o = 0; o < _oStaff.Length; o++)
        {
            string id = m.BId[m.OBuilding[o]];
            if (RunsAlone(o)) { _oStaff[o] = -1; _oNight[o] = Plan.NightAt(id) ? 1 : 0; continue; }   // one up at night, who drops by (Walk.cs)
            _oStaff[o] = Plan.StaffOf(id) is var want and >= 0 ? Math.Min(want, m.OSeats[o]) : -1;
            _oNight[o] = Plan.NightAt(id) && !LookedAfter(o) ? _oStaff[o] >= 0 ? _oStaff[o] : m.OSeats[o] : 0;
        }
    }

    /// <summary>The inputs phase: the plan's worker numbers as people. A number is so many open places: each is kept filled by whoever is spare. Whoever stands in one has it till they leave
    /// for a meal, bed or a wash; then the next spare one steps in, and they come back to it only if it is free then. Looked at again when the plan, the layout or the crew changed,
    /// when somebody left a place, every rethink_s while one is short, and once an hour. A night shift is kept by the same people: it is their day that is moved. The highest band is
    /// filled first; somebody is taken out of another open place only when there are more places than people.</summary>
    void PostsFromPlan()
    {
        var m = M;
        int n = _alive.Length;
        if (_cPost.Length != n) { int had = _cPost.Length; Array.Resize(ref _cPost, n); for (int i = had; i < n; i++) _cPost[i] = -1; }
        double hour = Math.Floor(LocalHour);
        if (Plan.Version == _postVersion && ReferenceEquals(_postModel, m) && _postCrew == n && _postDead == _dead && _postHour == hour && _time < _postAt) return;
        bool numbers = Plan.Version != _postVersion || !ReferenceEquals(_postModel, m);
        _postVersion = Plan.Version; _postModel = m; _postCrew = n; _postDead = _dead; _postHour = hour; _postAt = double.PositiveInfinity;
        if (numbers) NumbersFromPlan();
        if (numbers)
        {
            for (int w = 0; w < _wStaff.Length; w++) _wStaff[w] = SiteNumber(w);
            Plan.SitesDone(id => Array.IndexOf(m.BId, id) is var b and >= 0 && m.BWork[b] >= 0);
            _postVersion = Plan.Version;
        }

        int[] day = new int[_oStaff.Length], late = new int[_oStaff.Length];   // who is kept there, by shift
        int hands = 0, places = 0;
        for (int i = 0; i < n; i++) if (_alive[i]) { if (SeatOf(i) is var s and >= 0) day[m.BOperate[s]]++; else if (!Child(i)) hands++; }
        int[] build = new int[_wStaff.Length];
        for (int i = 0; i < n; i++) if (_alive[i] && _cSite[i] is var s and >= 0) build[m.BWork[s]]++;
        for (int i = 0; i < n; i++)
        {
            if (_cPost[i] < 0) { SetShift(i, false); continue; }
            if (SitePostOf(i) is var at and >= 0)
            {
                if (_wStaff[m.BWork[at]] > build[m.BWork[at]] && CanSite(i, at)) { build[m.BWork[at]]++; continue; }
                _cPost[i] = -1;
                Repick(i);
                continue;
            }
            int o = m.BOperate[_cPost[i]];
            if (o >= 0 && (_cNight[i] ? _oNight[o] > late[o] : DayWanted(o) > day[o]) && CanStaff(i, o)) { (_cNight[i] ? late : day)[o]++; continue; }
            _cPost[i] = -1;
            SetShift(i, false);
            Repick(i);
        }
        var order = new List<(int O, bool Late)>();
        for (int o = 0; o < _oStaff.Length; o++)
        {
            if (DayWanted(o) is var d and > 0) { order.Add((o, false)); places += d; }
            if (_oNight[o] > 0) { order.Add((o, true)); places += _oNight[o]; }
        }
        // short of people, the highest band first, and everybody's day before anybody's night
        order.Sort((a, b) => a.Late != b.Late ? a.Late.CompareTo(b.Late) : PlantBand(a.O) != PlantBand(b.O) ? PlantBand(a.O).CompareTo(PlantBand(b.O)) : a.O.CompareTo(b.O));
        Array.Clear(_oShort); Array.Clear(_wShort);
        _anyGap = _siteGap = false;
        for (int k = 0; k < order.Count; k++)
        {
            var (o, night) = order[k];
            int b = m.OBuilding[o], want = night ? _oNight[o] : DayWanted(o);
            var have = night ? late : day;
            bool calls = night || have[o] >= want || PlaceCalls(o);
            while (have[o] < want && calls)
            {
                int who = Nearest(b, i => (night ? _cPost[i] < 0 && _cPhase[i] != Riding : Spare(i) && !Relieved(i, o)) && CanStaff(i, o), night ? JobNone : JobOperate);
                if (who < 0 && places > hands)
                    for (int q = order.Count - 1; q > k && who < 0; q--)   // more places than people: from a night shift, then from the lowest band that has somebody
                    {
                        var (from, lateToo) = order[q];
                        if (lateToo == night && PlantBand(from) <= PlantBand(o)) break;
                        for (int i = 0; i < n && who < 0; i++) if (_cPost[i] == m.OBuilding[from] && _cNight[i] == lateToo && (night || !Relieved(i, o)) && CanStaff(i, o)) who = i;
                        if (who >= 0) (lateToo ? late : day)[from]--;
                    }
                if (who < 0) break;
                _cPost[who] = b;
                SetShift(who, night);
                have[o]++;
                if (_cJob[who] != JobOperate || _cFor[who] != b) Repick(who);
            }
            if (have[o] >= want) continue;
            _postAt = Math.Min(_postAt, _time + _rethinkS);
            if (!night) { _oShort[o] = want - have[o]; _anyGap = true; }
        }
        SitePosts(build);
        if (numbers)   // a site with a number is its own people's: the others there put it down
            for (int i = 0; i < n; i++) if (_cJob[i] is JobBuild or JobHaul && _cFor[i] is var f and >= 0 && m.BWork[f] is var w and >= 0 && _wStaff[w] >= 0 && SiteOf(i) != f) Repick(i);
    }

    /// <summary>Of those who can, whoever is at building b already in this job, else with nothing on, else the nearest; empty hands before full ones. The count starts at another
    /// colonist every day and at every building, so of several standing together it is not always the first on the list. -1: nobody.</summary>
    int Nearest(int b, Func<int, bool> can, byte job)
    {
        var m = M;
        int n = _alive.Length, from = n == 0 ? 0 : (int)((b * 7L + (long)(_time / m.SolS)) % n), who = -1; double best = double.PositiveInfinity;
        for (int k = 0; k < n; k++)
        {
            int i = (from + k) % n;
            if (!can(i)) continue;
            if (_cFor[i] == b && (_cJob[i] == job || job == JobBuild && _cJob[i] == JobHaul)) return i;
            var (x, y) = PositionAt(i, _time);
            double d = Math.Sqrt((x - m.BX[b]) * (x - m.BX[b]) + (y - m.BY[b]) * (y - m.BY[b])) + (_cCarry[i] > 0 ? 2000 : _cJob[i] is JobBuild or JobHaul or JobOperate ? 1000 : 0);
            if (d < best) { best = d; who = i; }
        }
        return who;
    }

    /// <summary>The player's number for site work w, at most its places; -1 on auto (and for a site too far to walk to, which is a driver's).</summary>
    int SiteNumber(int w) => RideNow(M.WBuilding[w]) ? -1 : Plan.StaffOf(ColonyPlan.SiteMark + M.BId[M.WBuilding[w]]) is var want and >= 0 ? Math.Min(want, SitePlaces(w)) : -1;

    /// <summary>How many can be put on a site: more than its cost asks for crowd it and help less (crew.json site_crowd_share).</summary>
    int SitePlaces(int w) => Math.Max(M.WSeats[w], (int)M.Data.Crew.Need("site_places"));

    /// <summary>The sites' open places filled, in the building queue's order: who is at it already, then the nearest spare one. Nobody is sent to one that only waits.</summary>
    void SitePosts(int[] build)
    {
        var m = M;
        foreach (int w in WorkQueue())
        {
            if (build[w] >= _wStaff[w]) continue;
            int b = m.WBuilding[w];
            bool calls = SiteCalls(w);
            while (calls && build[w] < _wStaff[w] && Nearest(b, i => Spare(i) && CanSite(i, b), JobBuild) is var who and >= 0)
            {
                _cPost[who] = b;
                build[w]++;
                if (_cFor[who] != b) Repick(who);
            }
            if (build[w] >= _wStaff[w]) continue;
            _postAt = Math.Min(_postAt, _time + _rethinkS);
            _wShort[w] = _wStaff[w] - build[w];
            _siteGap = true;
        }
    }

    /// <summary>Can colonist i work at b now: it stands on, is whole, no flare or storm keeps them in and it is warm enough (the player's own seat goes out in a storm, and into the cold).</summary>
    bool PlaceOpenTo(int i, int b, bool named)
        => !_bOff[b] && M.BSite[b] == _home[i] && !Holed(b) && (M.BIndoor[b] ? !HeldThin(b, PlantBand(M.BOperate[b])) : !FlareHold) && (named || !HeldOutside(b, PlantBand(M.BOperate[b])) && !HeldCold(b, PlantBand(M.BOperate[b])));
}

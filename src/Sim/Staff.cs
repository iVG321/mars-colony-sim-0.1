using MarsColony.Data;
using MarsColony.Plan;

namespace MarsColony.Sim;

/// <summary>
/// Worker numbers (Manor Lords style): the player says how many work at a building, the colony picks who. The number is the plan's
/// (StaffOrder); a building without one is on auto and fills as crew come by. Whoever holds a post stays with it: they leave for meals, bed,
/// a wash, danger and a life support repair, and everybody without one is a free hand. A colonist the player named for the place
/// (SeatOrder) counts towards its number.
///
/// Two sorts of seat. A plant (empty_run 0) runs only while crew stand at it. A looked-after building (empty_run over 0: farms, works that
/// keep people alive, the fission plant) runs day and night by how well it has been looked after lately (its care, 1 to 0), and never under
/// its empty_run: a missed lunch costs nothing, a week without anyone costs it up to that share.
///
/// A plant with a robotics kit on it (upgrades.json "rounds") is the third: it runs alone, below its full rate, and somebody drops by every few hours.
/// Its care is then the time since the last visit, 1 just now to 0 at the hour it stops. Whoever is free makes the rounds, so one person keeps several going;
/// worker numbers, night shifts and named seats are for plants without one.
///
/// A building site has the same numbers (the plan's, under SiteMark). With one set, the site is its people's alone: they carry for it and build on it by
/// turns till it stands, and nobody else goes there. On auto whoever is free builds, as many as its cost says, and others carry.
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
    [NotSaved] double _postHour = double.NaN;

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
        _oNight = new int[m.OBuilding.Length];
        _wStaff = new int[m.WorkCount];
        Array.Fill(_wStaff, -1);
        _postVersion = -1;
    }

    void CopyStaff(Colony o) { _cPost = (int[])o._cPost.Clone(); _oCare = (double[])o._oCare.Clone(); }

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

    bool CanSite(int i, int b) => _alive[i] && !Child(i) && M.BSite[b] == _home[i] && (Does(i, WorkKind.Build) || Does(i, WorkKind.Haul)) && SeatOf(i) < 0 && _cSite[i] < 0 && !StoppedOff(i, JobBuild, b);

    bool CanStaff(int i, int o) => _alive[i] && !Child(i) && M.BSite[M.OBuilding[o]] == _home[i] && Does(i, M.OWork[o]) && SeatOf(i) < 0 && SiteOf(i) < 0 && !StoppedOff(i, JobOperate, M.OBuilding[o]);

    /// <summary>The inputs phase: the plan's worker numbers as posts, looked at again when the plan, the layout or the crew changed and once
    /// an hour. Whoever has a post keeps it; a gap takes the free hand who lives nearest; short of people, the highest band is filled first.</summary>
    void PostsFromPlan()
    {
        var m = M;
        int n = _alive.Length;
        if (_cPost.Length != n) { int had = _cPost.Length; Array.Resize(ref _cPost, n); for (int i = had; i < n; i++) _cPost[i] = -1; }
        double hour = Math.Floor(LocalHour);
        if (Plan.Version == _postVersion && ReferenceEquals(_postModel, m) && _postCrew == n && _postDead == _dead && _postHour == hour) return;
        bool numbers = Plan.Version != _postVersion || !ReferenceEquals(_postModel, m);
        _postVersion = Plan.Version; _postModel = m; _postCrew = n; _postDead = _dead; _postHour = hour;
        if (numbers)
            for (int o = 0; o < _oStaff.Length; o++)
            {
                string id = m.BId[m.OBuilding[o]];
                if (RunsAlone(o)) { _oStaff[o] = -1; _oNight[o] = Plan.NightAt(id) ? 1 : 0; continue; }   // one up at night, who drops by (Walk.cs)
                _oStaff[o] = Plan.StaffOf(id) is var want and >= 0 ? Math.Min(want, m.OSeats[o]) : -1;
                _oNight[o] = Plan.NightAt(id) && !LookedAfter(o) ? _oStaff[o] >= 0 ? _oStaff[o] : m.OSeats[o] : 0;
            }
        if (numbers)
        {
            for (int w = 0; w < _wStaff.Length; w++) _wStaff[w] = SiteNumber(w);
            Plan.SitesDone(id => Array.IndexOf(m.BId, id) is var b and >= 0 && m.BWork[b] >= 0);
            _postVersion = Plan.Version;
        }

        int[] day = new int[_oStaff.Length], late = new int[_oStaff.Length];   // who is kept there, by shift
        for (int i = 0; i < n; i++) if (_alive[i] && SeatOf(i) is var s and >= 0) day[m.BOperate[s]]++;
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
            if (o >= 0 && (_cNight[i] ? _oNight[o] > late[o] : _oStaff[o] > day[o]) && CanStaff(i, o)) { (_cNight[i] ? late : day)[o]++; continue; }
            _cPost[i] = -1;
            SetShift(i, false);
            Repick(i);
        }
        var order = new List<(int O, bool Late)>();
        for (int o = 0; o < _oStaff.Length; o++) { if (_oStaff[o] > 0) order.Add((o, false)); if (_oNight[o] > 0) order.Add((o, true)); }
        // short of people, the highest band first, and everybody's day before anybody's night
        order.Sort((a, b) => a.Late != b.Late ? a.Late.CompareTo(b.Late) : PlantBand(a.O) != PlantBand(b.O) ? PlantBand(a.O).CompareTo(PlantBand(b.O)) : a.O.CompareTo(b.O));
        for (int k = 0; k < order.Count; k++)
        {
            var (o, night) = order[k];
            int b = m.OBuilding[o];
            var have = night ? late : day;
            while (have[o] < (night ? _oNight[o] : _oStaff[o]))
            {
                int who = -1; double best = double.PositiveInfinity;
                for (int i = 0; i < n; i++)
                {
                    if (_cPost[i] >= 0 || _cPhase[i] == Riding || !CanStaff(i, o)) continue;
                    if (!night && _cJob[i] == JobOperate && _cFor[i] == b) { who = i; break; }   // there already
                    int home = HomeOf(i);   // they walk it for every meal and bed
                    double dx = m.BX[home] - m.BX[b], dy = m.BY[home] - m.BY[b], d = dx * dx + dy * dy;
                    if (d < best) { best = d; who = i; }
                }
                if (who < 0)
                    for (int q = order.Count - 1; q > k && who < 0; q--)   // nobody free: from a night shift, then from the lowest band that has somebody
                    {
                        var (from, lateToo) = order[q];
                        if (lateToo == night && PlantBand(from) <= PlantBand(o)) break;
                        for (int i = 0; i < n && who < 0; i++) if (_cPost[i] == m.OBuilding[from] && _cNight[i] == lateToo && CanStaff(i, o)) who = i;
                        if (who >= 0) (lateToo ? late : day)[from]--;
                    }
                if (who < 0) break;
                _cPost[who] = b;
                SetShift(who, night);
                have[o]++;
                if (_cJob[who] != JobOperate || _cFor[who] != b) Repick(who);
            }
        }
        SitePosts(build);
        if (numbers)   // a site with a number is its own people's: the others there put it down
            for (int i = 0; i < n; i++) if (_cJob[i] is JobBuild or JobHaul && _cFor[i] is var f and >= 0 && m.BWork[f] is var w and >= 0 && _wStaff[w] >= 0 && SiteOf(i) != f) Repick(i);
    }

    /// <summary>The player's number for site work w, at most its places; -1 on auto (and for a site too far to walk to, which is a driver's).</summary>
    int SiteNumber(int w) => M.BRide[M.WBuilding[w]] ? -1 : Plan.StaffOf(ColonyPlan.SiteMark + M.BId[M.WBuilding[w]]) is var want and >= 0 ? Math.Min(want, SitePlaces(w)) : -1;

    /// <summary>How many can be put on a site: more than its cost asks for crowd it and help less (crew.json site_crowd_share).</summary>
    int SitePlaces(int w) => Math.Max(M.WSeats[w], (int)M.Data.Crew.Need("site_places"));

    /// <summary>The sites' numbers filled, in the building queue's order: who is at it already, then the free hand who lives nearest.</summary>
    void SitePosts(int[] build)
    {
        var m = M;
        foreach (int w in WorkQueue())
        {
            int b = m.WBuilding[w];
            while (build[w] < _wStaff[w])
            {
                int who = -1; double best = double.PositiveInfinity;
                for (int i = 0; i < _alive.Length; i++)
                {
                    if (_cPost[i] >= 0 || _cPhase[i] == Riding || !CanSite(i, b)) continue;
                    if (_cJob[i] is JobBuild or JobHaul && _cFor[i] == b) { who = i; break; }
                    int home = HomeOf(i);
                    double dx = m.BX[home] - m.BX[b], dy = m.BY[home] - m.BY[b], d = dx * dx + dy * dy;
                    if (d < best) { best = d; who = i; }
                }
                if (who < 0) break;
                _cPost[who] = b;
                build[w]++;
                if (_cFor[who] != b) Repick(who);
            }
        }
    }

    /// <summary>Can colonist i work at b now: it stands on, is whole, no flare or storm keeps them in and it is warm enough (the player's own seat goes out in a storm, and into the cold).</summary>
    bool PlaceOpenTo(int i, int b, bool named)
        => !_bOff[b] && M.BSite[b] == _home[i] && !Holed(b) && (M.BIndoor[b] ? !HeldThin(b, PlantBand(M.BOperate[b])) : !FlareHold) && (named || !HeldOutside(b, PlantBand(M.BOperate[b])) && !HeldCold(b, PlantBand(M.BOperate[b])));
}

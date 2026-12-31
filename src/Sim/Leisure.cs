using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// Rooms people use in their own time: places that serve wash, exercise or meet (buildings/leisure.json). After a meal, or whenever they are off
/// duty, someone who wants a wash or a workout and finds a free spot walks there, stays for a session and walks back.
/// What the use costs is a converter of the building with the law in_use: it runs as far as its spots are taken, so its water, air and power
/// go through the solver like any plant's, in the homes band. A session does as much good as the converter ran.
/// Life support comes first: nobody goes while a life support repair waits for hands, while clean water runs low (a wash) or while the
/// air is stale (a workout).
/// </summary>
public sealed partial class Colony
{
    const byte JobUse = 13;

    double[] _nFit = Array.Empty<double>();   // how lately they had a workout: 1 right after one, fading. It only ever lifts a mood

    [NotSaved] int[] _uAt = Array.Empty<int>(), _uCrew = Array.Empty<int>(); // per place of use, this tick: people using it, using it or on their way

    void LeisureScratch(Model m) { _uAt = new int[m.UBuilding.Length]; _uCrew = new int[m.UBuilding.Length]; }

    /// <summary>A place people use: standing, on, whole, and not freezing.</summary>
    bool PlaceOpen(int u) => !Stopped(M.UBuilding[u]) && !Holed(M.UBuilding[u]) && !HeldCold(M.UBuilding[u], M.Bands);

    /// <summary>The body heat of the people working out in volume v, over what they give off anyway.</summary>
    double UseHeatW(int v)
    {
        double w = 0;
        for (int u = 0; u < M.UBuilding.Length; u++) if (_uAt[u] > 0 && M.UVolume[u] == v) w += _uAt[u] * M.UBodyW[u];
        return w;
    }

    /// <summary>Why nobody at site s washes or works out now: clean water runs low, the dirty tank is full, the air is stale.</summary>
    PlaceHold UseHeld(int s, byte serves)
    {
        var m = M; var p = m.Data.People;
        if (serves == Model.UseMeet) return PlaceHold.None;
        if (serves == Model.UseExercise) return _siteCo2Pa.Length > s && _siteCo2Pa[s] > p.Num("exercise_co2_kpa") * 1000 ? PlaceHold.Air : PlaceHold.None;
        if (NetLevelNow(m.SiteNet[s, m.ResWaterClean]) < p.Num("wash_keep_sols") * m.SolS * _siteAlive[s] * m.CrewWater) return PlaceHold.Water;
        int d = m.SiteNet[s, m.ResWaterDirty];
        return NetLevelNow(d) > p.Num("wash_dirty_share") * m.NetCap[d] ? PlaceHold.Dirty : PlaceHold.None;
    }

    /// <summary>A life support part at site s is worn or broken and waits for hands. Dust never is one: a dusty panel still runs.</summary>
    bool LifeRepairWaits(int s)
    {
        if (!_anyJobOpen) return false;
        for (int k = M.SiteJobStart[s]; k < M.SiteJobStart[s + 1]; k++)
            if (M.SiteJobList[k] is var j && M.JBand[j] == 0 && M.JWear[j] >= 0 && _jCrew[j] == 0 && JobOpen(j)) return true;
        return false;
    }

    /// <summary>Off to the wash station or the gym, if they want one, there is a free spot, and there is time before the next meal and bed.</summary>
    bool GoUse(int i, double t)
    {
        var m = M;
        if (m.UBuilding.Length == 0 || FlareHold || _cNap[i] || Sick(i)) return false;
        var p = m.Data.People;
        int s = _home[i];
        bool wash = _nClean[i] < p.Num(Plan.StandardOf("water") switch { 0 => "wash_below_sparing", 2 => "wash_below_generous", _ => "wash_below" }), work = _nFit[i] < p.Num("exercise_below") && !Child(i);
        bool meet = _nCompany[i] < p.Num("meet_below");
        if (!wash && !work && !meet || LifeRepairWaits(s)) return false;
        wash = wash && UseHeld(s, Model.UseWash) == PlaceHold.None; work = work && UseHeld(s, Model.UseExercise) == PlaceHold.None;
        double hour = OwnClock(i, t).Hour, left = Math.Min(((NextMealH(i, t) - hour) % 24 + 24) % 24, ((_sleepFrom - hour) % 24 + 24) % 24) * m.SolS / 24;
        var (px, py) = PositionAt(i, t);
        for (int pass = 0; pass < 3; pass++)
        {
            byte serves = pass == 0 ? Model.UseExercise : pass == 1 ? Model.UseWash : Model.UseMeet; // the workout first, the wash after it, then the others
            if (!(pass == 0 ? work : pass == 1 ? wash : meet)) continue;
            int best = -1; double bestD = double.PositiveInfinity;
            for (int u = 0; u < m.UBuilding.Length; u++)
            {
                int b = m.UBuilding[u];
                if (m.UServes[u] != serves || m.BSite[b] != s || _uCrew[u] >= m.USeats[u] || m.UStayS[u] > left || !PlaceOpen(u) || StoppedOff(i, JobUse, b)) continue;
                double d = (m.BX[b] - px) * (m.BX[b] - px) + (m.BY[b] - py) * (m.BY[b] - py);
                if (d < bestD) { bestD = d; best = u; }
            }
            if (best < 0) continue;
            _uCrew[best]++;
            int spot = 0; // the first spot nobody holds: where they stand in the room
            for (int k = 0; k < _cJob.Length; k++) if (k != i && _alive[k] && _cJob[k] == JobUse && _cFor[k] == m.UBuilding[best] && _cPick[k] == spot) { spot++; k = -1; }
            _cJob[i] = JobUse; _cFor[i] = _cGoal[i] = m.UBuilding[best]; _cPick[i] = spot; _cStay[i] = double.PositiveInfinity;
            return true;
        }
        return false;
    }

    /// <summary>A session is over: it did as much good as its water, air and power came through.</summary>
    void EndUse(int i)
    {
        int u = _cFor[i] >= 0 ? M.BUse[_cFor[i]] : -1;
        if (u < 0) return;
        int c = M.UConv[u];
        double got = _p.ConvWant[c] > 0 ? Math.Clamp(_r.ConvRun[c] / _p.ConvWant[c], 0, 1) : 0;
        switch (M.UServes[u])
        {
            case Model.UseWash: _nClean[i] += (1 - _nClean[i]) * got; Eased(i, got * RoomThing(_cFor[i], "wash")); break;
            case Model.UseExercise: _nFit[i] += (1 - _nFit[i]) * got; break;
            default: if (_uAt[u] > 1) _nCompany[i] += (1 - _nCompany[i]) * got; Eased(i, got * RoomThing(_cFor[i], "play")); break;   // an evening alone in there is no company
        }
    }
}

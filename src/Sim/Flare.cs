using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// Solar flares (trouble, 12-22): a burst of solar particles over the colony, drawn one at a time from the event table (data/events.json
/// solar_flares). At its warning everyone out on their own business drops it and comes in, rovers with someone aboard turn for home, and
/// outside work holds as in a dust storm till the all clear, and so does the work in rooms with thin walls; a crewed room under enough soil or bags
/// (events.json work_share) works on. Once the flare is on, nobody sets out for another building but for better cover. The player's orders still go. Where the colony has a clearly better covered
/// room than the one a colonist is in, they sit it out there.
/// The dose is honest: the open ground's rate times the share the mass over them lets in (laws flare_curve_*). It is added in the dose
/// pass that runs anyway (Homes.cs); who shelters where is worked out once, at the warning. Nothing else is per colonist.
/// </summary>
public sealed partial class Colony
{
    const byte JobShelter = 11;
    const byte FlareNone = 0, FlareWarned = 1, FlareOn = 2;

    // ---- state (copied by Clone)
    double[] _flStartS = Array.Empty<double>();   // per flare so far: when it reaches Mars; the last may be one nobody knows of yet
    double[] _flPower = Array.Empty<double>();    // and its strength against an ordinary one (1)
    byte _flPhase;                                // none, warned (on its way) or on, as the last tick's inputs saw it
    int[] _cShelter = Array.Empty<int>();         // per colonist: the room they sit this flare out in, -1 where they live
    double[] _cFlare = Array.Empty<double>();     // per colonist: dose from the last flare (mSv)
    double _flSickTillS;                          // while someone is over the sickness line: until when (0: nobody)

    [NotSaved] bool[] _cCut = Array.Empty<bool>();     // stop where they walk and think now (the warning)

    void InitFlare()
    {
        int n = _alive.Length;
        _cShelter = Enumerable.Repeat(-1, n).ToArray(); _cFlare = new double[n];
    }

    void CopyFlare(Colony o)
    {
        _flStartS = o._flStartS; _flPower = o._flPower; // replaced whole, never written in place
        _flPhase = o._flPhase; _flSickTillS = o._flSickTillS;
        _cShelter = (int[])o._cShelter.Clone(); _cFlare = (double[])o._cFlare.Clone();
    }

    void GrowFlare(int k) { _cShelter = Grow(_cShelter, k, -1); _cFlare = Grow(_cFlare, k, 0.0); }

    void RelayoutFlare(int[] bMap)
    {
        for (int i = 0; i < _cShelter.Length; i++) if (_cShelter[i] >= 0) _cShelter[i] = bMap[_cShelter[i]];
    }

    double FlareEndS(int k) { var d = M.Data.Events.Flares!; return _flStartS[k] + d.RampS + d.HoldS + d.DecayS; }

    /// <summary>The flare drawn last is one nobody has been told of yet.</summary>
    bool FlareSecret => _flStartS.Length > 0 && !_flTold && _time < _flStartS[^1] - M.Data.Events.Flares!.WarnS;

    /// <summary>A flare is warned or on: outside work holds.</summary>
    bool FlareHold => _flPhase != FlareNone;

    /// <summary>The next flare: at startS, or (NaN) a drawn gap after the last one's all clear.</summary>
    void AddFlare(double startS = double.NaN)
    {
        var d = M.Data.Events.Flares!;
        int n = _flStartS.Length;
        double gap = Draw(DrawFlare, n, 0), big = Draw(DrawFlare, n, 1);
        if (double.IsNaN(startS))
            startS = n == 0 ? d.FirstMinS + (d.FirstMaxS - d.FirstMinS) * gap : FlareEndS(n - 1) + Math.Max(d.GapMinS, -d.GapMeanS * Math.Log(1 - gap));
        _flStartS = [.. _flStartS, startS];
        _flPower = [.. _flPower, n == 0 ? d.FirstPower : big < d.LargeChance ? d.LargePower : 1];
    }

    /// <summary>How far up a flare is at time t: 0 before and after it, 1 at its height.</summary>
    double FlareShape(int k, double t)
    {
        var d = M.Data.Events.Flares!;
        double x = t - _flStartS[k];
        if (x <= 0) return 0;
        if (x < d.RampS) return x / d.RampS;
        x -= d.RampS + d.HoldS;
        return x <= 0 ? 1 : x < d.DecayS ? 1 - x / d.DecayS : 0;
    }

    /// <summary>The flare's own dose rate on the open ground at time t, in mSv a year (0 with none).</summary>
    double FlareMsvYr(double t) => _flStartS.Length == 0 ? 0 : M.OpenDoseMsvYr * M.Data.Events.Flares!.RateGain * _flPower[^1] * FlareShape(_flStartS.Length - 1, t);

    /// <summary>The inputs phase, before the question is posed: draws the next flare once the last is over, and at the warning and the all
    /// clear does the one pass over the colony each needs.</summary>
    void FlareStep()
    {
        if (M.Data.Events.Flares is not { } d) return;
        if (!_sealed && (_flStartS.Length == 0 || _time >= FlareEndS(_flStartS.Length - 1))) AddFlare();
        if (_flStartS.Length == 0) return;
        int k = _flStartS.Length - 1;
        byte now = _time < _flStartS[k] - d.WarnS || _time >= FlareEndS(k) ? FlareNone : _time < _flStartS[k] ? FlareWarned : FlareOn;
        if (now == FlareNone && !_flTold && _time < _flStartS[k] && _time >= _flStartS[k] - FlareNoticeS())
        {
            // Earth's early word (Comms.cs): the rovers have the time to come home, the rest of the outside work goes on till the usual warning
            _flTold = true;
            Note(LogKind.FlareWarned);
            RoversHome();
        }
        byte was = _flPhase;
        _flPhase = now;
        if (was == FlareNone && now != FlareNone) { if (!_flTold) Note(LogKind.FlareWarned); _flTold = false; FlareWarning(); }
        else if (was != FlareNone && now == FlareNone) { Note(LogKind.FlareOver); FlareClear(d); }
        if (_flSickTillS > 0 && _time >= _flSickTillS) { _flSickTillS = 0; Array.Clear(_cFlare); }
    }

    void FlareWarning()
    {
        var m = M;
        Array.Clear(_cFlare);
        _flSickTillS = 0;
        AssignShelters();
        PatchersIn(_flStartS[^1]);
        if (_cCut.Length != _alive.Length) _cCut = new bool[_alive.Length];
        for (int i = 0; i < _alive.Length; i++)
        {
            if (!_alive[i] || _cPhase[i] == Riding || Ordered(i)) continue;
            // out, or on the way out: in now (a load in hand is put down first; the lock's cycle runs its course)
            if (!_cOut[i] && _cPhase[i] == AtPlace) _cNext[i] = Math.Min(_cNext[i], _time);   // inside: they look up from their work
            if ((_cOut[i] || StandsOut(i, _cGoal[i])) && _cPhase[i] != InLock) { _cCut[i] = true; _cNext[i] = Math.Min(_cNext[i], _time); }
        }
        RoversHome();
    }

    /// <summary>Whoever is out in a rover turns for home.</summary>
    void RoversHome()
    {
        for (int v = 0; v < VehicleCount; v++)
        {
            if (!_vAboard[v] || _vDriver[v] < 0 || _vMode[v] is not (VDriving or VOut)) continue;
            if (_vTrip[v] == TripHome && _vMode[v] == VDriving) continue;   // on the way already
            _vHaul[v] = HaulNone; _vHaulFrom[v] = ""; _vHaulTo[v] = "";
            _vTrip[v] = TripHome; _vRouteN[v] = 0; _vWhy[v] = 4;
            StartLeg(v, _time);
        }
    }

    void FlareClear(FlareDef d)
    {
        for (int i = 0; i < _alive.Length; i++)
            if (_alive[i] && _cFlare[i] >= d.SickMsv) { _flSickTillS = _time + d.SickS; break; }
        Array.Fill(_cShelter, -1); // they find out at their next look round
    }

    /// <summary>A crewed room whose work goes on through a flare: it lets in work_share of it at most.</summary>
    bool WorksOn(int b) => M.BOperate[b] >= 0 && M.BIndoor[b] && M.BFlareShare[b] <= M.Data.Events.Flares!.WorkShare;

    /// <summary>Work indoors that holds for the flare: the walls let too much of it in, and it is not what keeps the crew breathing, fed or in water.</summary>
    bool HeldThin(int b, int band) => FlareHold && M.BIndoor[b] && band > M.FoodBand && M.BFlareShare[b] > M.Data.Events.Flares!.WorkShare;

    /// <summary>Does the work at b go on in a flare, by the rules that decide it: null where no crew work.</summary>
    bool? WorkInFlare(int b)
    {
        if (M.Data.Events.Flares is not { } d || M.BOperate[b] is var o && o < 0) return null;
        // the band as the next tick will have it: _dBand is empty till the first one after a load
        int band = M.OConvStart[o] < M.OConvEnd[o] ? M.ConvBand[M.OConvStart[o]] : M.BBand[b];
        if (band > 0) band = Math.Clamp(band + Plan.BumpOf(M.BId[b]), 1, M.Spine.Bands.Length - 1);
        return !M.BIndoor[b] ? band <= 0 : band <= M.FoodBand || M.BFlareShare[b] <= d.WorkShare;
    }

    /// <summary>The flare is on and colonist i stands inside a room that works on, no worse covered than their home: they stay till it is over.</summary>
    bool SitsTight(int i) => _flPhase == FlareOn && _cPhase[i] == AtPlace && !_cOut[i] && WorksOn(_cAt[i]) && !Holed(_cAt[i]) && !Chilled(i) && M.BFlareShare[HomeOf(i)] >= M.BFlareShare[_cAt[i]];

    /// <summary>The flare is on, and what they have in mind would take colonist i from the room they are in to another that covers them no better: not now. A life support
    /// repair, food and water, a hole in the hull, a load in hand and the player's orders go all the same.</summary>
    bool StaysIn(int i)
    {
        var m = M;
        int at = _cAt[i], goal = _cGoal[i];
        if (_flPhase != FlareOn || goal == at || _cPhase[i] != AtPlace || _cOut[i] || !m.BIndoor[at] || m.BAirlock[at] >= 0 || _cCarry[i] > 0 || Ordered(i) || _cJob[i] == JobPatch || Holed(at) || Chilled(i)) return false;
        if (at != HomeOf(i) && !WorksOn(at) && at != _cShelter[i]) return false;   // caught in a passage or a gym: on to where they were going
        if (m.BIndoor[goal] && m.BFlareShare[goal] < m.BFlareShare[at]) return false;
        if (_cTask[i] >= 0) return m.JBand[_cTask[i]] > M.FoodBand;
        return !(_cJob[i] == JobOperate && _cFor[i] >= 0 && m.BOperate[_cFor[i]] is var o and >= 0 && PlantBand(o) <= M.FoodBand);
    }

    /// <summary>On an order of the player's, or one is waiting for them.</summary>
    bool Ordered(int i) => _cByYou[i] >= 0 || _cOrderFor[i] >= 0 || _cOrderKind[i] != OrderNone;

    /// <summary>Radiation sickness: over the line from the last flare, and in bed till it passes.</summary>
    bool Sick(int i) => _flSickTillS > 0 && _cFlare[i] >= M.Data.Events.Flares!.SickMsv;

    /// <summary>A room people can sit a flare out in: standing, with air, nobody's lock, not shut, and warm (a home just built is as cold as the ground for a sol: a flare
    /// that found a new vault so sent sixteen people to bed in it at -58 C).</summary>
    bool CanShelterIn(int b) => M.BIndoor[b] && M.BVolume[b] is var v && v >= 0 && M.BAirlock[b] < 0 && M.BWork[b] < 0 && !_bOff[b] && !Holed(b) && !(v < _volT.Length && _volT[v] < M.Spine.Heat.LifeSupportFloorK);

    /// <summary>People room b has space for through a flare, by its volume.</summary>
    int ShelterSeats(int b) => (int)(M.BVolumeM3[b] / M.Data.Events.Flares!.RoomM3);

    /// <summary>Who sits the flare out where: the best covered rooms of each site fill first, with whoever lives there, then the rest. A
    /// colonist whose own home lets in little more than the room they would get stays home.</summary>
    void AssignShelters()
    {
        var m = M;
        double worth = m.Data.Events.Flares!.WorthShare;
        Array.Fill(_cShelter, -1);
        if (_flPower[^1] < m.Data.Events.Flares.BigPower) return;   // a weak one: in from outside is enough, nobody runs for a better wall
        var rooms = Enumerable.Range(0, m.BuildingCount).Where(CanShelterIn).OrderBy(b => m.BFlareShare[b]).ThenBy(b => b).ToArray();
        var free = new int[m.BuildingCount];
        foreach (int b in rooms) free[b] = ShelterSeats(b);
        for (int i = 0; i < _alive.Length; i++) if (_alive[i]) { int h = HomeOf(i); if (free[h] > 0) free[h]--; }   // everyone's own home has their place
        for (int site = 0; site < m.SiteId.Length; site++)
        {
            int at = 0;
            for (int i = 0; i < _alive.Length; i++)
            {
                if (!_alive[i] || _home[i] != site) continue;
                while (at < rooms.Length && (m.BSite[rooms[at]] != site || free[rooms[at]] <= 0)) at++;
                if (at == rooms.Length) break;
                if (m.BFlareShare[rooms[at]] > m.BFlareShare[HomeOf(i)] * worth) continue;
                _cShelter[i] = rooms[at]; free[rooms[at]]--;
            }
        }
    }

    /// <summary>Colonist i, awake with empty hands and no order, during a flare: to their shelter if they have a better one than home, else in.
    /// True if they changed what they do.</summary>
    void TakeShelter(int i, double t)
    {
        var m = M;
        if (_cJob[i] == JobPatch) return; // at the wall, done before it is here (Hull.cs PatchersIn)
        if (_cJob[i] == JobOperate && _cFor[i] >= 0 && WorksOn(_cFor[i]) && (_cAt[i] == _cFor[i] && !_cOut[i] || _flPhase == FlareWarned)) return; // under cover where they work, or there before it is here
        if (SitsTight(i)) return;
        int s = _cShelter[i];
        if (s >= 0 && _cJob[i] != JobShelter)
        {
            if (_cTask[i] >= 0) DropTask(i);
            else if (_cJob[i] == JobOperate && _cFor[i] >= 0 && m.BOperate[_cFor[i]] >= 0) _oCrew[m.BOperate[_cFor[i]]]--;
            // the room they sit it out in has a bench free that they can work at: better than a wall to look at
            if (WorksOn(s) && m.BOperate[s] is var o && _oCrew[o] < m.OSeats[o] && Does(i, m.OWork[o]) && PlantReady(o) && !NoPower(o) && !HeldCold(s, PlantBand(o)) && !OwnNight(i, t))
            {
                _cJob[i] = JobOperate; _cFor[i] = s; _cMat[i] = -1; _cPick[i] = -1; _cGoal[i] = s; _cStay[i] = double.PositiveInfinity; _oCrew[o]++;
                return;
            }
            _cJob[i] = JobShelter; _cFor[i] = s; _cMat[i] = -1; _cPick[i] = -1; _cGoal[i] = s; _cStay[i] = double.PositiveInfinity;
        }
        else if (s < 0 && _cJob[i] == JobNone && !m.BIndoor[_cGoal[i]]) { _cGoal[i] = HomeOf(i); _cStay[i] = t; }
    }

    /// <summary>The snapshot's flare: the one warned or on, else the last one that is over; null before the first.</summary>
    FlareSnap? FlareSnapshot()
    {
        if (M.Data.Events.Flares is not { } d) return null;
        int k = _flStartS.Length - 1;
        if (k >= 0 && FlareSecret) k--;
        if (k < 0) return null;
        double sol = M.SolS, s0 = _flStartS[k], perH = 3600 / M.Data.Law("earth_year"), peak = M.OpenDoseMsvYr * d.RateGain * _flPower[k];
        var phase = _time < s0 - d.WarnS ? FlarePhase.Early : _time < s0 ? FlarePhase.Warned : _time < s0 + d.RampS ? FlarePhase.Rising : _time < s0 + d.RampS + d.HoldS ? FlarePhase.Peak
            : _time < FlareEndS(k) ? FlarePhase.Fading : FlarePhase.Over;
        var rooms = new List<ShelterSnap>();
        for (int b = 0; b < M.BuildingCount; b++) if (CanShelterIn(b)) rooms.Add(new ShelterSnap(M.BName[b], M.BFlareShare[b], ShelterSeats(b)));
        return new FlareSnap(phase, k + 1, _flPower[k], s0 / sol, FlareEndS(k) / sol, peak * FlareShape(k, _time) * perH,
            peak * perH / 3600 * (d.HoldS + (d.RampS + d.DecayS) / 2), rooms) { Big = _flPower[k] >= d.BigPower };
    }
}

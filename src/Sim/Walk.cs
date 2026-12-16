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
    long[] _lockDone = Array.Empty<long>();   // per airlock: cycles finished
    ulong _crewRng;

    // ---- numbers (from crew.json)
    [NotSaved] double _walkSpeed, _rethinkS, _insideStayS, _choreShare, _choreS;

    void InitWalk(CrewDef crew)
    {
        var m = M;
        int n = _alive.Length;
        _walkSpeed = crew.Need("walk_speed_m_s"); _rethinkS = crew.Need("rethink_s");
        _insideStayS = crew.Need("inside_stay_h") * 3600; _choreShare = crew.Need("chore_share"); _choreS = crew.Need("chore_h") * 3600;
        _crewRng = (ulong)crew.Need("seed");
        _cPhase = new byte[n]; _cAt = new int[n]; _cGoal = new int[n]; _cOut = new bool[n];
        _cX0 = new double[n]; _cY0 = new double[n]; _cT0 = new double[n]; _cX1 = new double[n]; _cY1 = new double[n]; _cT1 = new double[n];
        _cNext = new double[n]; _cStay = new double[n]; _cTicket = new long[n];
        _cPick = Enumerable.Repeat(-1, n).ToArray();
        _lockDone = new long[m.ABuilding.Length];
        for (int i = 0; i < n; i++)
        {
            int home = m.SiteHome[_home[i]];
            _cAt[i] = _cGoal[i] = home;
            var (x, y) = Spot(i, home, false);
            Stand(i, x, y, 0);
            _cStay[i] = _insideStayS * (0.25 + Next01());
            _cNext[i] = _rethinkS * (i + 0.5) / n; // staggered
        }
    }

    void CopyWalk(Colony o)
    {
        _cPhase = (byte[])o._cPhase.Clone(); _cAt = (int[])o._cAt.Clone(); _cGoal = (int[])o._cGoal.Clone(); _cOut = (bool[])o._cOut.Clone();
        _cX0 = (double[])o._cX0.Clone(); _cY0 = (double[])o._cY0.Clone(); _cT0 = (double[])o._cT0.Clone();
        _cX1 = (double[])o._cX1.Clone(); _cY1 = (double[])o._cY1.Clone(); _cT1 = (double[])o._cT1.Clone();
        _cNext = (double[])o._cNext.Clone(); _cStay = (double[])o._cStay.Clone(); _cTicket = (long[])o._cTicket.Clone();
        _cPick = (int[])o._cPick.Clone();
        _lockDone = (long[])o._lockDone.Clone();
        _crewRng = o._crewRng;
        _walkSpeed = o._walkSpeed; _rethinkS = o._rethinkS; _insideStayS = o._insideStayS; _choreShare = o._choreShare; _choreS = o._choreS;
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
        int home = m.SiteHome[_home[i]];
        switch (_cPhase[i])
        {
            case OnLeg:
                if (t < _cT1[i]) { _cNext[i] = _cT1[i]; return; }
                Stand(i, _cX1[i], _cY1[i], _cT1[i]);
                t = _cT1[i];
                break;
            case InLock:
            {
                int a = m.BAirlock[_cAt[i]];
                if (_lockDone[a] < _cTicket[i]) { _cNext[i] = tEnd + m.Dt; return; } // still cycling: look again next tick
                _cOut[i] = !_cOut[i];
                var (x, y) = Spot(i, _cAt[i], _cOut[i]);
                Stand(i, x, y, tEnd);
                t = tEnd;
                break;
            }
        }

        // what they want: bed at night; by day a stay indoors, now and then a chore at an outdoor building
        bool night = IsNight(LocalHourAt(t));
        if (night)
        {
            if (_cGoal[i] != home) { _cGoal[i] = home; _cStay[i] = t; }
            if (_cPick[i] >= 0 && _cAt[i] == home && !_cOut[i] && _cPhase[i] == AtPlace) { _cPick[i] = -1; Leg(i, home, t); return; } // to bed
        }
        else if (t >= _cStay[i] && _cAt[i] == _cGoal[i])
        {
            int site = _home[i];
            int n0 = m.SiteOutStart[site], nOut = m.SiteOutStart[site + 1] - n0;
            if (_cGoal[i] == home && nOut > 0 && Next01() < _choreShare)
            {
                _cGoal[i] = m.SiteOutList[n0 + (int)(Next01() * nOut) % nOut];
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

        // how to get there: a leg, or the airlock first
        int goal = _cGoal[i];
        bool goalOut = !m.BIndoor[goal];
        if (_cAt[i] == goal && _cOut[i] == goalOut)
        {
            if (double.IsPositiveInfinity(_cStay[i])) _cStay[i] = t + _choreS * (0.5 + Next01());
            _cNext[i] = t + _rethinkS;
            return;
        }
        if (_cOut[i] != goalOut)
        {
            int a = m.SiteAirlock[_home[i]];
            if (a < 0) { _cOut[i] = goalOut; Leg(i, goal, t); return; } // no airlock at this site: walk straight
            int lockB = m.ABuilding[a];
            if (_cAt[i] != lockB) { Leg(i, lockB, t); return; }
            _lockQueue[a]++;
            _cTicket[i] = _lockDone[a] + _lockQueue[a];
            _cPhase[i] = InLock;
            _cNext[i] = tEnd + m.Dt;
            return;
        }
        Leg(i, goal, t);
    }

    const int IndoorSpots = 8;

    bool IsNight(double hour) => _sleepFrom > _sleepTo ? hour >= _sleepFrom || hour < _sleepTo : hour >= _sleepFrom && hour < _sleepTo;

    void Stand(int i, double x, double y, double t)
    {
        _cPhase[i] = AtPlace;
        _cX0[i] = _cX1[i] = x; _cY0[i] = _cY1[i] = y; _cT0[i] = _cT1[i] = t;
    }

    void Leg(int i, int to, double t)
    {
        var (x, y) = Spot(i, to, _cOut[i]);
        double dist = Math.Sqrt((x - _cX1[i]) * (x - _cX1[i]) + (y - _cY1[i]) * (y - _cY1[i]));
        _cX0[i] = _cX1[i]; _cY0[i] = _cY1[i]; _cT0[i] = t;
        _cX1[i] = x; _cY1[i] = y; _cT1[i] = t + dist / _walkSpeed;
        _cAt[i] = to;
        _cPhase[i] = OnLeg;
        _cNext[i] = _cT1[i];
    }

    /// <summary>A dead colonist stays where they fell.</summary>
    void Fall(int i, double t)
    {
        var (x, y) = PositionAt(i, t);
        _cX0[i] = _cX1[i] = x; _cY0[i] = _cY1[i] = y; _cT0[i] = _cT1[i] = t;
        _cNext[i] = double.PositiveInfinity;
    }

    (double X, double Y) PositionAt(int i, double t)
    {
        double span = _cT1[i] - _cT0[i];
        double f = span > 0 ? Math.Clamp((t - _cT0[i]) / span, 0, 1) : 1;
        return (_cX0[i] + (_cX1[i] - _cX0[i]) * f, _cY0[i] + (_cY1[i] - _cY0[i]) * f);
    }

    /// <summary>Where colonist i stands at building b: inside a room, by the lock's inner or outer door, or at an outdoor building's edge nearest the lock.</summary>
    (double X, double Y) Spot(int i, int b, bool outside)
    {
        var m = M;
        int slot = _slot[i];
        double bx = m.BX[b], by = m.BY[b], hx = m.BHalfX[b], hy = m.BHalfY[b];
        int site = m.BSite[b];
        int a = m.SiteAirlock[site];
        if (m.BAirlock[b] >= 0)
        {
            int home = m.SiteHome[site];
            double dx = home >= 0 ? bx - m.BX[home] : 1, dy = home >= 0 ? by - m.BY[home] : 0;
            double len = Math.Max(1e-9, Math.Sqrt(dx * dx + dy * dy));
            dx /= len; dy /= len;
            double reach = Math.Abs(dx) * hx + Math.Abs(dy) * hy;
            double side = ((slot % 3) - 1) * 0.5;
            return outside
                ? (bx + dx * (reach + 1.2) - dy * side, by + dy * (reach + 1.2) + dx * side)
                : (bx - dx * reach * 0.3 - dy * side * 0.5, by - dy * reach * 0.3 + dx * side * 0.5);
        }
        if (m.BIndoor[b])
        {
            // along the room's long side, two rows: their own bunk at night, the picked spot by day
            if (_cPick[i] >= 0 && b == m.SiteHome[site]) slot = _cPick[i] + 3;
            bool alongX = hx >= hy;
            double along = ((slot % 4) - 1.5) * Math.Min(1.5, (alongX ? hx : hy) * 0.4) + (slot >= 4 ? ((slot / 8) % 2 == 0 ? 0.6 : -0.6) : 0);
            double across = ((slot / 4) % 2 - 0.5) * Math.Min(1.0, (alongX ? hy : hx) * 0.4);
            return alongX ? (bx + along, by + across) : (bx + across, by + along);
        }
        // outdoor: the footprint's edge nearest the lock's outer door, a step out, spread by slot
        double ox = bx, oy = by - hy - 10;
        if (a >= 0) { var o = Spot(i, m.ABuilding[a], true); ox = o.X; oy = o.Y; }
        double cx = Math.Clamp(ox, bx - hx, bx + hx), cy = Math.Clamp(oy, by - hy, by + hy);
        double ex = cx - bx, ey = cy - by;
        double spread = ((slot % 5) - 2) * 0.6;
        if (Math.Abs(ex / Math.Max(hx, 1e-9)) >= Math.Abs(ey / Math.Max(hy, 1e-9)))
            return (bx + Math.Sign(ex == 0 ? 1 : ex) * (hx + 0.8), Math.Clamp(cy + spread, by - hy, by + hy));
        return (Math.Clamp(cx + spread, bx - hx, bx + hx), by + Math.Sign(ey == 0 ? -1 : ey) * (hy + 0.8));
    }

    /// <summary>SplitMix64: the colonists' own stream.</summary>
    double Next01()
    {
        ulong z = _crewRng += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        z ^= z >> 31;
        return (z >> 11) * (1.0 / 9007199254740992.0);
    }

    CrewDoing DoingOf(int i)
    {
        if (!_alive[i]) return CrewDoing.Dead;
        if (_cPhase[i] == OnLeg) return CrewDoing.Walking;
        if (_cPhase[i] == InLock) return CrewDoing.WaitingLock;
        int home = M.SiteHome[_home[i]];
        if (_cAt[i] == home && !_cOut[i]) return IsNight(LocalHour) ? CrewDoing.Sleeping : CrewDoing.Indoors;
        return _cOut[i] ? CrewDoing.Chore : CrewDoing.Indoors;
    }
}

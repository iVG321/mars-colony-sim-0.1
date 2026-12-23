using MarsColony.Data;
using MarsColony.Laws;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// Hull punctures (trouble, 12-22; data/events.json hull_strikes). A grain of dust from space holes one room: air leaves by the orifice law
/// (Laws/Leak.cs) into the mass ledger. The room's hatch sensor (a sensor part, ARCHITECTURE.md: it cuts its host and raises an alarm)
/// trips: everyone in it leaves, and once nobody is inside its hatches shut. A shut room is a fact of the layout (LayoutEntry.Shut): the
/// model compiled from it gives the room's three gases nets of their own and no doors, so the hole can only empty that room. Its machines
/// stay on the colony's ducts, cables and pipes: a holed home does not take its scrubber away from the people who left it.
/// One colonist takes a patch kit from the pad and patches the hole from outside, day or night (not through a solar flare, unless the player
/// says so: the shut room is empty and can wait); the patch cures. The refill is a demand like any other: the room asks the O2 and buffer gas
/// tanks for its air, and the rooms next door for what they lack, never taking their O2 under a safe floor; the solver grants it. At nearly
/// equal pressure the hatches open and people go back. Whether a room is shut is kept once, in the layout.
/// Per tick: one clock for the next strike, and work only while a hole is open.
/// </summary>
public sealed partial class Colony
{
    const byte JobPatch = 12;
    const byte HoleBare = 0, HoleCuring = 2, HoleFilling = 3;   // not patched yet (open or shut: the layout says), patch curing, air going back in

    // ---- state (copied by Clone). Per hole:
    int[] _hoB = Array.Empty<int>();              // the building it is in
    double[] _hoMm = Array.Empty<double>();       // its width
    double[] _hoX = Array.Empty<double>(), _hoY = Array.Empty<double>(); // where someone stands outside to patch it
    byte[] _hoPhase = Array.Empty<byte>();
    double[] _hoT = Array.Empty<double>();        // when the patch went on
    double[] _hoAtS = Array.Empty<double>();      // when it was struck
    double[] _hoLostKg = Array.Empty<double>(), _hoLostN2 = Array.Empty<double>(); // air gone through it, and the buffer gas in that
    double[] _hoDone = Array.Empty<double>();     // crew-seconds of patching done
    int[] _hoBy = Array.Empty<int>();             // who is on it, -1 nobody
    // the next strike: hull times time gathered since the last one, what it takes, and how many there have been
    double _skGathered, _skTakes = double.NaN;
    int _skCount;
    // the last hole mended, for the news row
    double _hoFirstS = -1;   // and when the first one was
    string _hoLastName = ""; double _hoLastS = double.NegativeInfinity, _hoLastKg, _hoLastN2, _hoLastTook;

    [NotSaved] Model? _skFor;                     // the model the strike list below is for
    [NotSaved] int[] _skRooms = Array.Empty<int>();
    [NotSaved] double _skM2;

    void CopyHull(Colony o)
    {
        _hoB = (int[])o._hoB.Clone(); _hoMm = (double[])o._hoMm.Clone(); _hoX = (double[])o._hoX.Clone(); _hoY = (double[])o._hoY.Clone(); _hoPhase = (byte[])o._hoPhase.Clone();
        _hoT = (double[])o._hoT.Clone(); _hoAtS = (double[])o._hoAtS.Clone(); _hoLostKg = (double[])o._hoLostKg.Clone(); _hoLostN2 = (double[])o._hoLostN2.Clone();
        _hoDone = (double[])o._hoDone.Clone(); _hoBy = (int[])o._hoBy.Clone();
        _skGathered = o._skGathered; _skTakes = o._skTakes; _skCount = o._skCount;
        _hoFirstS = o._hoFirstS; _hoLastName = o._hoLastName; _hoLastS = o._hoLastS; _hoLastKg = o._hoLastKg; _hoLastN2 = o._hoLastN2; _hoLastTook = o._hoLastTook;
        _skFor = o._skFor; _skRooms = o._skRooms; _skM2 = o._skM2; // replaced whole
    }

    void RelayoutHull(int[] bMap) { for (int h = 0; h < _hoB.Length; h++) _hoB[h] = bMap[_hoB[h]]; for (int k = 0; k < _moB.Length; k++) _moB[k] = bMap[_moB[k]]; }   // a holed room is never taken down

    /// <summary>Building b has a hole that is not mended and refilled yet, or is closed up (Mothball.cs): nobody goes in.</summary>
    bool Holed(int b) => _hoB.Length > 0 && b >= 0 && Array.IndexOf(_hoB, b) >= 0 || _moB.Length > 0 && b >= 0 && Array.IndexOf(_moB, b) >= 0;

    /// <summary>Hole h's room is shut and wants a patch.</summary>
    bool WantsPatch(int h) => _hoPhase[h] == HoleBare && M.BShut[_hoB[h]];

    // =============================================================================================
    // inputs: the next strike, the hatches, who patches
    // =============================================================================================

    void HullStep()
    {
        if (M.Data.Events.Strikes is not { } d) return;
        if (double.IsNaN(_skTakes)) _skTakes = StrikeTakes(d);
        if (!_sealed && _time >= d.FirstS)
        {
            StrikeRooms();
            if (_skM2 > 0) _skGathered += M.Dt / Math.Max(d.GapMinS, d.GapS * d.RefM2 / _skM2);
            if (_skGathered >= _skTakes) Strike(d);
        }
        if (_hoB.Length == 0) return;
        List<LayoutEntry>? layout = null;
        for (int h = _hoB.Length - 1; h >= 0; h--)
        {
            int b = _hoB[h];
            switch (_hoPhase[h])
            {
                case HoleBare when !M.BShut[b] && _time - _hoAtS[h] >= d.TripS && !AnyoneIn(b):
                    layout ??= Entries(); layout[b] = layout[b] with { Shut = true };
                    break;
                case HoleCuring when _time - _hoT[h] >= d.CureS:
                    _hoPhase[h] = HoleFilling;
                    break;
                case HoleFilling when RoomPa(b) >= d.OpenShare * SitePa(M.BSite[b]):
                    layout ??= Entries(); layout[b] = layout[b] with { Shut = false };
                    if (_hoFirstS < 0) _hoFirstS = _time;
                    _hoLastName = M.BName[b]; _hoLastS = _time; _hoLastKg = _hoLostKg[h]; _hoLastN2 = _hoLostN2[h]; _hoLastTook = _time - _hoAtS[h];
                    Note(LogKind.Mended, M.BName[b]);
                    RemoveHole(h);
                    break;
            }
        }
        if (layout != null) Relayout(layout);
        for (int h = 0; h < _hoB.Length; h++)
        {
            if (!WantsPatch(h)) continue;
            int i = _hoBy[h];
            if (i >= 0 && (!_alive[i] || _cJob[i] != JobPatch || _cFor[i] != _hoB[h])) _hoBy[h] = i = -1; // an order or worse took them off it
            if (i < 0 && FindPatcher(h, d) is var who and >= 0) SendToPatch(who, h);
        }
    }

    double StrikeTakes(StrikeDef d) => 1 + d.GapSpread * (2 * Draw(DrawStrike, _skCount, 0) - 1);

    /// <summary>The rooms a strike can hole on this layout, and their hull (m2): a hatch sensor of their own, bare to the sky (no soil over
    /// them), not a site's first home, whole now, and not the only way between two other rooms.</summary>
    void StrikeRooms()
    {
        var m = M;
        if (ReferenceEquals(_skFor, m)) return;
        _skFor = m;
        _skRooms = Enumerable.Range(0, m.BuildingCount).Where(b => m.BHatch[b] && m.BIndoor[b] && m.BCoverM[b] <= 0 && m.SiteHome[m.BSite[b]] != b && !Holed(b) && !m.Nav.Joins(b)).ToArray();
        _skM2 = _skRooms.Sum(b => m.BHullM2[b]);
    }

    void Strike(StrikeDef d)
    {
        var m = M;
        int n = _skCount++;
        _skGathered = 0; _skTakes = StrikeTakes(d);
        StrikeRooms();
        if (_skRooms.Length == 0) return;
        double at = Draw(DrawStrike, n, 1) * _skM2; int b = _skRooms[^1];
        foreach (int r in _skRooms) { at -= m.BHullM2[r]; if (at <= 0) { b = r; break; } }
        double most = Math.Clamp(d.MaxMmAtRef * _skM2 / d.RefM2, d.MaxMmAtRef, d.MaxMm);
        var (x, y) = PatchSpot(b, (int)(Draw(DrawStrike, n, 3) * 4));
        _hoB = [.. _hoB, b]; _hoMm = [.. _hoMm, d.MinMm + (most - d.MinMm) * Draw(DrawStrike, n, 2)]; _hoX = [.. _hoX, x]; _hoY = [.. _hoY, y];
        _hoPhase = [.. _hoPhase, HoleBare]; _hoT = [.. _hoT, _time]; _hoAtS = [.. _hoAtS, _time]; _hoLostKg = [.. _hoLostKg, 0]; _hoLostN2 = [.. _hoLostN2, 0];
        _hoDone = [.. _hoDone, 0]; _hoBy = [.. _hoBy, -1];
        _skFor = null;
        Note(LogKind.Hole, m.BName[b]);
        Evacuate(b);
    }

    void RemoveHole(int h)
    {
        T[] Drop<T>(T[] a) => a.Where((_, k) => k != h).ToArray();
        _hoB = Drop(_hoB); _hoMm = Drop(_hoMm); _hoX = Drop(_hoX); _hoY = Drop(_hoY); _hoPhase = Drop(_hoPhase); _hoT = Drop(_hoT); _hoAtS = Drop(_hoAtS);
        _hoLostKg = Drop(_hoLostKg); _hoLostN2 = Drop(_hoLostN2); _hoDone = Drop(_hoDone); _hoBy = Drop(_hoBy);
        _skFor = null;
    }

    /// <summary>Where someone stands outside room b to patch it: a step off the middle of a wall nothing stands against, the first free one
    /// from wall `from` round.</summary>
    (double X, double Y) PatchSpot(int b, int from)
    {
        var m = M;
        (double, double) At(int k) => (k & 3) switch
        {
            0 => (m.BX[b] + m.BHalfX[b] + 0.8, m.BY[b]), 1 => (m.BX[b], m.BY[b] + m.BHalfY[b] + 0.8),
            2 => (m.BX[b] - m.BHalfX[b] - 0.8, m.BY[b]), _ => (m.BX[b], m.BY[b] - m.BHalfY[b] - 0.8),
        };
        for (int k = 0; k < 4; k++)
        {
            var (x, y) = At(from + k);
            bool free = true;
            for (int o = 0; o < m.BuildingCount && free; o++) free = o == b || Math.Abs(m.BX[o] - x) > m.BHalfX[o] + 0.6 || Math.Abs(m.BY[o] - y) > m.BHalfY[o] + 0.6;
            if (free) return (x, y);
        }
        return At(from);
    }

    /// <summary>Someone alive is still between room b's walls, wherever they are heading.</summary>
    bool AnyoneIn(int b)
    {
        var m = M;
        for (int i = 0; i < _alive.Length; i++)
        {
            if (!_alive[i] || _cOut[i] || _cPhase[i] == Riding || _home[i] != m.BSite[b]) continue;
            var (x, y) = PositionAt(i, _time);
            if (Math.Abs(x - m.BX[b]) < m.BHalfX[b] && Math.Abs(y - m.BY[b]) < m.BHalfY[b]) return true;
        }
        return false;
    }

    /// <summary>The alarm in room b: beds in it are given up, everyone in it or bound for it puts down what they are on and goes home, wherever
    /// that is now. An order into it ends, and says why.</summary>
    void Evacuate(int b, OrderEndWhy why = OrderEndWhy.Holed)
    {
        AssignBeds();
        if (_cCut.Length != _alive.Length) _cCut = new bool[_alive.Length];
        for (int i = 0; i < _alive.Length; i++)
        {
            if (!_alive[i]) continue;
            if (_cShelter[i] == b) _cShelter[i] = -1;
            bool waits = _cOrderKind[i] != OrderNone && _cOrder[i] == b;
            if (waits || _cOrderFor[i] == b || _cByYou[i] >= 0 && _cFor[i] == b)
            {
                EndOrder(i, b, why, waits ? JobGo : _cJob[i]);
                _cByYou[i] = -1;
                if (waits) { _cOrder[i] = -1; _cOrderKind[i] = OrderNone; }
            }
            if (_cPhase[i] == Riding || _cFor[i] != b && _cGoal[i] != b && (_cAt[i] != b || _cOut[i])) continue;
            if (_cTask[i] >= 0) DropTask(i); // spares in hand go back to the shelf
            else if (_cCarry[i] <= 0) { _cJob[i] = JobNone; _cFor[i] = -1; _cMat[i] = -1; _cByYou[i] = -1; }
            _cPick[i] = -1; _cGoal[i] = HomeOf(i); _cStay[i] = _time;
            if (_cPhase[i] == InLock) continue; // the lock's cycle runs its course first
            _cCut[i] = true; _cNext[i] = Math.Min(_cNext[i], _time);
        }
    }

    double KitLevel(int site) => M.ResPatch >= 0 && M.SiteKitPad[site] >= 0 ? NetLevelNow(M.SiteNet[site, M.ResPatch]) : 0;

    /// <summary>Who patches hole h: the nearest colonist to the pad with free hands, someone awake first. Never one on the player's order or one who never repairs (the
    /// shut room can wait: HALE-9 asks the player to send someone), and nobody during a solar flare. -1 with no kit on the pad or nobody free.</summary>
    int FindPatcher(int h, StrikeDef d)
    {
        var m = M;
        int site = m.BSite[_hoB[h]];
        if (FlareHold || KitLevel(site) < d.KitKg - 1e-9) return -1;
        int pad = m.SiteKitPad[site], best = -1; double least = double.PositiveInfinity;
        for (int i = 0; i < _alive.Length; i++)
        {
            if (!_alive[i] || _home[i] != site || _cPhase[i] is Riding or InLock || _cCarry[i] > 0 || _cJob[i] == JobPatch || Sick(i) || Ordered(i) || !Does(i, WorkKind.Repair)) continue;
            var (x, y) = PositionAt(i, _time);
            double cost = Math.Abs(x - m.BX[pad]) + Math.Abs(y - m.BY[pad]) + (NightFor(i, _time) ? 1e3 : 0);
            if (cost < least) { least = cost; best = i; }
        }
        return best;
    }

    void SendToPatch(int i, int h)
    {
        if (_cTask[i] >= 0) DropTask(i);
        if (_cCut.Length != _alive.Length) _cCut = new bool[_alive.Length];
        TakePatch(i, h);
        _cCut[i] = true; _cNext[i] = Math.Min(_cNext[i], _time);
    }

    void TakePatch(int i, int h)
    {
        _hoBy[h] = i;
        _cJob[i] = JobPatch; _cFor[i] = _hoB[h]; _cMat[i] = -1; _cPick[i] = -1; _cStay[i] = double.PositiveInfinity; _cSpot[i] = false;
        _cGoal[i] = M.SiteKitPad[M.BSite[_hoB[h]]];
    }

    /// <summary>The hole colonist i is sent to patch, -1 none.</summary>
    int PatchOf(int i) => _hoBy.Length == 0 ? -1 : Array.IndexOf(_hoBy, i);

    /// <summary>The player sends colonist i to holed room b: they patch it if there is a kit and nobody has it in hand yet.</summary>
    bool OrderPatch(int i, int b)
    {
        int h = Array.IndexOf(_hoB, b);
        if (h < 0 || !WantsPatch(h) || M.Data.Events.Strikes is not { } d || KitLevel(M.BSite[b]) < d.KitKg - 1e-9 || _hoBy[h] >= 0 && _cCarry[_hoBy[h]] > 0) return false;
        if (_hoBy[h] >= 0) { int o = _hoBy[h]; _cJob[o] = JobNone; _cFor[o] = -1; _cGoal[o] = HomeOf(o); _cStay[o] = _time; }
        TakePatch(i, h);
        _cByYou[i] = b; // theirs through a flare too
        return true;
    }

    /// <summary>A flare is on its way: whoever is off to a hole on their own puts the kit back and comes in, unless they are at the wall and done
    /// before it is here. The player's order stands.</summary>
    void PatchersIn(double startS)
    {
        if (_hoB.Length == 0 || M.Data.Events.Strikes is not { } d) return;
        for (int h = 0; h < _hoB.Length; h++)
        {
            int i = _hoBy[h];
            if (i < 0 || Ordered(i)) continue;
            if (_cCarry[i] > 0 && _cPhase[i] == AtPlace && _cAt[i] == _hoB[h] && _cOut[i] && _time + (d.WorkS - _hoDone[h]) / WorkSpeed(i) <= startS) continue;
            if (_cCarry[i] > 0) { PutInNet(M.SiteNet[_home[i], M.ResPatch], _cCarry[i]); _cCarry[i] = 0; }
            _hoBy[h] = -1;
            _cJob[i] = JobNone; _cFor[i] = -1; _cGoal[i] = HomeOf(i); _cStay[i] = _time;
        }
    }

    /// <summary>Kits asked for at a site's pad this tick (kg): one for each patcher standing there.</summary>
    double PatchAskKg(int site)
    {
        if (_hoB.Length == 0 || M.Data.Events.Strikes is not { } d || KitLevel(site) < d.KitKg - 1e-9) return 0;
        double ask = 0;
        for (int h = 0; h < _hoB.Length; h++) if (AtKitPad(_hoBy[h]) && M.BSite[_hoB[h]] == site) ask += d.KitKg;
        return ask;
    }

    bool AtKitPad(int i) => i >= 0 && _cJob[i] == JobPatch && _cCarry[i] <= 0 && _cPhase[i] == AtPlace && _cOut[i] && _cAt[i] == M.SiteKitPad[_home[i]];

    // =============================================================================================
    // apply: air out, kits into hands, patching, air back in
    // =============================================================================================

    double NetPa(int n, int res) => Gas.PressurePa(NetLevelNow(n), M.NetVolume[n], M.Data.Law("cabin_temp"), M.ResMolar[res], M.Data.Law("gas_constant"));

    /// <summary>Total pressure in room b's own air (Pa): the site's while its hatches are open.</summary>
    double RoomPa(int b) { double p = 0; for (int k = 0; k < 3; k++) { int i = M.BAirStore[b] + k; p += NetPa(M.SNet[i], M.SRes[i]); } return p; }

    double SitePa(int s) => NetPa(M.SiteNet[s, M.ResO2], M.ResO2) + NetPa(M.SiteNet[s, M.ResN2], M.ResN2) + NetPa(M.SiteNet[s, M.ResCo2], M.ResCo2);

    /// <summary>Air's mean molar mass on the net holding store i0 and the two after it (O2, N2, CO2).</summary>
    double AirMolar(int i0)
    {
        double kg = 0, mol = 0;
        for (int k = 0; k < 3; k++) { double v = NetLevelNow(M.SNet[i0 + k]); kg += v; mol += v / M.ResMolar[M.SRes[i0 + k]]; }
        return mol > 0 ? kg / mol : 0;
    }

    double HoleKgS(int h)
    {
        if (_hoPhase[h] != HoleBare) return 0;
        var L = M.Data; int b = _hoB[h];
        return Leak.OrificeKgS(L.Law("leak_discharge"), Leak.HoleM2(_hoMm[h]), RoomPa(b), L.Law("mars_air_pressure_pa"), L.Law("cabin_temp"), AirMolar(M.BAirStore[b]), L.Law("air_gamma"), L.Law("gas_constant"));
    }

    void HullApply(double dt)
    {
        if (_hoB.Length == 0 && _moB.Length == 0 || M.Data.Events.Strikes is not { } d) return;
        var m = M;
        int vent = Array.IndexOf(m.VentLabels, "puncture");
        for (int h = 0; h < _hoB.Length; h++)
        {
            int b = _hoB[h], i0 = m.BAirStore[b], site = m.BSite[b], who = _hoBy[h];
            // out through the hole: every gas in its share of the air there
            double kg = HoleKgS(h) * dt, held = 0;
            for (int k = 0; k < 3; k++) held += NetLevelNow(m.SNet[i0 + k]);
            if (kg > 0 && held > 0)
            {
                double f = Math.Min(1, kg / held);
                for (int k = 0; k < 3; k++)
                {
                    int n = m.SNet[i0 + k]; double lost = NetLevelNow(n) * f;
                    TakeFromNet(n, lost); _vented[vent] += lost; _hoLostKg[h] += lost;
                    if (m.SRes[i0 + k] == m.ResN2) _hoLostN2[h] += lost;
                }
            }
            // the kit into the hands of whoever waits at the pad (what the solver granted), then the patch at the wall
            int dk = m.SiteKitDemand[site];
            if (AtKitPad(who) && dk >= 0 && _p.DFull[dk] > 0 && _r.Grant[dk] >= _p.DFull[dk] - 1e-9) { _cCarry[who] = d.KitKg; _cNext[who] = _time + dt; }
            else if (WantsPatch(h) && who >= 0 && _cJob[who] == JobPatch && _cCarry[who] > 0 && _cPhase[who] == AtPlace && _cOut[who] && _cAt[who] == b)
            {
                _hoDone[h] += WorkSpeed(who) * dt;
                if (_hoDone[h] >= d.WorkS - 1e-6)
                {
                    _builtKg += _cCarry[who]; _cCarry[who] = 0;   // the kit is part of the wall now
                    if (_cByYou[who] >= 0) EndOrder(who, b, OrderEndWhy.Done, JobPatch);
                    _cJob[who] = JobNone; _cFor[who] = -1; _cGoal[who] = HomeOf(who); _cStay[who] = _time; _cNext[who] = _time + dt;
                    _hoBy[h] = -1; _hoPhase[h] = HoleCuring; _hoT[h] = _time + dt;
                }
            }
        }
        // the refill: what the tanks and the rooms next door gave this tick goes in
        for (int k = 0; k < m.RfBuilding.Length; k++)
        {
            double got = _r.Grant[m.RfTankDemand[k]] + _r.Grant[m.RfCabinDemand[k]];
            if (got <= 0) continue;
            PutInNet(m.SNet[m.RfStore[k]], got);
            if (IsNew(m.RfBuilding[k]) && _r.Grant[m.RfTankDemand[k]] is var took and > 0) { int r = m.NetRes[m.DNet[m.RfTankDemand[k]]]; _roomsTook[r] = NewRoomsTookKg(r) + took; }
        }
    }

    bool Filling(int b) => Array.IndexOf(_hoB, b) is var h and >= 0 && _hoPhase[h] == HoleFilling || StoredAt(b) is var k and >= 0 && _moOpen[k];

    /// <summary>The gas kg that brings net `room` to net `site`'s pressure of gas res, and what it lacks of it now.</summary>
    (double Full, double Lacks) RefillKg(int k)
    {
        var m = M;
        int r = m.SRes[m.RfStore[k]], room = m.SNet[m.RfStore[k]], site = m.SiteNet[m.BSite[m.RfBuilding[k]], r];
        double full = NetLevelNow(site) * m.NetVolume[room] / m.NetVolume[site];
        return (full, Math.Max(0, full - NetLevelNow(room)));
    }

    /// <summary>What the tanks would give refill k (kg): all they hold, but for a new room the buffer gas kept back for the rooms people live in.</summary>
    double TankKgFor(int k)
    {
        double held = NetLevelNow(M.DNet[M.RfTankDemand[k]]);
        return IsNew(M.RfBuilding[k]) && M.SRes[M.RfStore[k]] == M.ResN2 ? Math.Max(0, held - M.Data.People.Num("new_room_keep_n2_kg")) : held;
    }

    [NotSaved] readonly Dictionary<int, double> _roomsTook = new();   // by tank resource: what new rooms took since this colony (or this copy) was made

    /// <summary>What new rooms have taken from the tanks of a resource (kg): a one-off the forecast leaves out of how fast a stock runs down.</summary>
    public double NewRoomsTookKg(int res) => _roomsTook.GetValueOrDefault(res);

    /// <summary>What refill k asks this tick (kg): the valve's flow, up to what the room lacks. The tanks give what they hold; the rooms next door
    /// the rest, their O2 no lower than the floor.</summary>
    double RefillAskKg(int k, bool tank, double dt)
    {
        var m = M;
        if (!Filling(m.RfBuilding[k]) || m.Data.Events.Strikes is not { } d) return 0;
        var (full, lacks) = RefillKg(k);
        // a new room can wait: one at a time, the oldest first, it leaves the tanks their reserve, takes no buffer gas out of the rooms people are
        // in, and their O2 no lower than its own, higher floor
        bool fresh = IsNew(m.RfBuilding[k]);
        if (fresh && WaitsItsTurn(k)) return 0;
        double want = Math.Min(lacks, full * dt / d.RefillS), have = Math.Min(want, TankKgFor(k));
        if (tank) return have;
        int cabin = m.DNet[m.RfCabinDemand[k]];
        if (fresh && m.NetRes[cabin] != m.ResO2) return 0;
        double spare = m.NetRes[cabin] != m.ResO2 ? double.PositiveInfinity : SpareO2Kg(cabin, fresh ? NewRoomO2FloorPa : d.RefillFloorPa);
        return Math.Clamp(want - have, 0, spare);
    }

    double NewRoomO2FloorPa => M.Data.People.Num("new_room_o2_floor_kpa") * 1000;

    /// <summary>The oxygen a cabin net can give away before its pressure is down to the floor (kg).</summary>
    double SpareO2Kg(int cabin, double floorPa) => Math.Max(0, NetLevelNow(cabin)
        - Gas.MassKg(floorPa, M.NetVolume[cabin], M.Data.Law("cabin_temp"), M.ResMolar[M.ResO2], M.Data.Law("gas_constant")));

    /// <summary>What an upgrade's piped gas k (Model.MAir) can draw on now (kg): the tanks past their reserve, or the cabin's oxygen past the floor
    /// new rooms leave it.</summary>
    double AirPipeHoldsKg(int k) => M.MAir[k] == M.ResO2 ? SpareO2Kg(M.MNet[k], NewRoomO2FloorPa) : Math.Max(0, NetLevelNow(M.MNet[k]) - M.Data.People.Num("new_room_keep_n2_kg"));

    /// <summary>What it asks this tick (kg): the valve's flow, as a patched room's refill.</summary>
    double AirPipeAskKg(int k, double dt)
        => M.Data.Events.Strikes is { } d ? Math.Min(Math.Min(M.MCap[k] - _mHave[k], M.MCap[k] * dt / d.RefillS), AirPipeHoldsKg(k)) : 0;

    void PipeAir(int k, double kg)
    {
        if (kg <= 0) return;
        _mHave[k] = Math.Min(M.MCap[k], _mHave[k] + kg);
        _roomsTook[M.MRes[k]] = NewRoomsTookKg(M.MRes[k]) + kg;
    }

    /// <summary>Shut room b's air on its way back: what it lacks of each gas and what the tanks hold of that, and how fast it goes in.</summary>
    RefillSnap RefillPicture(int b)
    {
        var m = M; int o2Net = m.SiteNet[m.BSite[b], m.ResO2];
        double o2 = 0, o2Tank = 0, n2 = 0, n2Tank = 0;
        bool fresh = IsNew(b), queued = false;
        for (int k = 0; k < M.RfBuilding.Length; k++)
        {
            if (M.RfBuilding[k] != b) continue;
            double lacks = RefillKg(k).Lacks, held = Math.Min(lacks, TankKgFor(k));
            queued |= fresh && m.SRes[m.RfStore[k]] == m.ResN2 && WaitsItsTurn(k);
            if (m.SRes[m.RfStore[k]] == m.ResO2) { o2 += lacks; o2Tank += held; } else { n2 += lacks; n2Tank += held; }
        }
        return new RefillSnap(RoomPa(b) / 1000, SitePa(m.BSite[b]) / 1000, o2, o2Tank, n2, n2Tank, FillKgS(b) * 3600, NetPa(o2Net, m.ResO2) / 1000, (fresh ? m.Data.People.Num("new_room_o2_floor_kpa") : (m.Data.Events.Strikes?.RefillFloorPa ?? 0) / 1000)) { New = fresh, Queued = queued };
    }

    /// <summary>The air that went into room b last tick (kg/s).</summary>
    double FillKgS(int b)
    {
        double got = 0;
        for (int k = 0; k < M.RfBuilding.Length; k++) if (M.RfBuilding[k] == b) got += _r.Grant[M.RfTankDemand[k]] + _r.Grant[M.RfCabinDemand[k]];
        return got / M.Dt;
    }

    /// <summary>The snapshot's holes, and the news of the last one mended.</summary>
    IReadOnlyList<HoleSnap> HoleSnapshot()
    {
        if (_hoB.Length == 0 || M.Data.Events.Strikes is not { } d) return Array.Empty<HoleSnap>();
        var m = M; var list = new List<HoleSnap>(_hoB.Length);
        for (int h = 0; h < _hoB.Length; h++)
        {
            int b = _hoB[h], who = _hoBy[h];
            list.Add(new HoleSnap(m.BId[b], m.BName[b], _hoPhase[h] != HoleBare ? (HolePhase)_hoPhase[h] : m.BShut[b] ? HolePhase.Shut : HolePhase.Open, _hoMm[h], _hoAtS[h] / m.SolS, _hoLostKg[h], _hoLostN2[h], HoleKgS(h) * 3600, RoomPa(b) / 1000, SitePa(m.BSite[b]) / 1000)
            {
                Fill = RefillPicture(b),
                FlareHeld = FlareHold && WantsPatch(h) && who < 0,
                Inside = !m.BShut[b] ? InsideCount(b) : 0, X = _hoX[h], Y = _hoY[h], PatchShare = Math.Min(1, _hoDone[h] / d.WorkS), PatcherIndex = who, Patcher = who >= 0 ? _name[who] : "",
                KitInHand = who >= 0 && _cCarry[who] > 0, AtWall = who >= 0 && _cCarry[who] > 0 && _cPhase[who] == AtPlace && _cAt[who] == b, Kits = (int)Math.Floor(KitLevel(m.BSite[b]) / d.KitKg + 1e-6),
                CureLeftS = _hoPhase[h] == HoleCuring ? Math.Max(0, d.CureS - (_time - _hoT[h])) : 0,
            });
        }
        return list;
    }

    int InsideCount(int b)
    {
        int n = 0;
        for (int i = 0; i < _alive.Length; i++)
        {
            if (!_alive[i] || _cOut[i] || _cPhase[i] == Riding) continue;
            var (x, y) = PositionAt(i, _time);
            if (Math.Abs(x - M.BX[b]) < M.BHalfX[b] && Math.Abs(y - M.BY[b]) < M.BHalfY[b]) n++;
        }
        return n;
    }

    /// <summary>Whole patch kits on the pads; -1 where none are kept.</summary>
    int PatchKitCount() => M.Data.Events.Strikes is not { } d || !M.SiteKitPad.Any(p => p >= 0) ? -1
        : Enumerable.Range(0, M.SiteId.Length).Where(s => M.SiteKitPad[s] >= 0).Select(s => M.SiteNet[s, M.ResPatch]).Distinct().Sum(n => (int)Math.Floor(NetLevelNow(n) / d.KitKg + 1e-6));

    MendedSnap? MendedSnapshot() => double.IsNegativeInfinity(_hoLastS) ? null : new MendedSnap(_hoLastName, _hoLastS / M.SolS, _hoLastKg, _hoLastN2, _hoLastTook / 3600);
}

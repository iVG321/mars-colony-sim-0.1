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
/// One colonist takes a patch kit from the pad and patches the hole from outside, day or night; the patch cures; air bleeds in from the
/// next room, never taking its O2 under a safe floor; at nearly equal pressure the hatches open and people go back.
/// Per tick: one clock for the next strike, and work only while a hole is open.
/// </summary>
public sealed partial class Colony
{
    const byte JobPatch = 12;
    const byte HoleOpen = 0, HoleShut = 1, HoleCuring = 2, HoleFilling = 3;

    // ---- state (copied by Clone). Per hole:
    int[] _hoB = Array.Empty<int>();              // the building it is in
    double[] _hoMm = Array.Empty<double>();       // its width
    double[] _hoX = Array.Empty<double>(), _hoY = Array.Empty<double>(); // where someone stands outside to patch it
    byte[] _hoPhase = Array.Empty<byte>();
    double[] _hoT = Array.Empty<double>();        // when this phase began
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

    void RelayoutHull(int[] bMap) { for (int h = 0; h < _hoB.Length; h++) _hoB[h] = bMap[_hoB[h]]; }   // a holed room is never taken down

    /// <summary>Building b has a hole that is not mended and refilled yet: nobody goes in.</summary>
    bool Holed(int b) => _hoB.Length > 0 && b >= 0 && Array.IndexOf(_hoB, b) >= 0;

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
                case HoleOpen when _time - _hoAtS[h] >= d.TripS && !AnyoneIn(b):
                    layout ??= Entries(); layout[b] = layout[b] with { Shut = true };
                    _hoPhase[h] = HoleShut; _hoT[h] = _time;
                    break;
                case HoleCuring when _time - _hoT[h] >= d.CureS:
                    _hoPhase[h] = HoleFilling; _hoT[h] = _time;
                    break;
                case HoleFilling when RoomPa(b) >= d.OpenShare * SitePa(M.BSite[b]):
                    layout ??= Entries(); layout[b] = layout[b] with { Shut = false };
                    if (_hoFirstS < 0) _hoFirstS = _time;
                    _hoLastName = M.BName[b]; _hoLastS = _time; _hoLastKg = _hoLostKg[h]; _hoLastN2 = _hoLostN2[h]; _hoLastTook = _time - _hoAtS[h];
                    RemoveHole(h);
                    break;
            }
        }
        if (layout != null) Relayout(layout);
        for (int h = 0; h < _hoB.Length; h++)
        {
            if (_hoPhase[h] != HoleShut) continue;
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
        _hoPhase = [.. _hoPhase, HoleOpen]; _hoT = [.. _hoT, _time]; _hoAtS = [.. _hoAtS, _time]; _hoLostKg = [.. _hoLostKg, 0]; _hoLostN2 = [.. _hoLostN2, 0];
        _hoDone = [.. _hoDone, 0]; _hoBy = [.. _hoBy, -1];
        _skFor = null;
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
    void Evacuate(int b)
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
                EndOrder(i, b, OrderEndWhy.Holed, waits ? JobGo : _cJob[i]);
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
    /// shut room can wait: HALE-9 asks the player to send someone). -1 with no kit on the pad or nobody free.</summary>
    int FindPatcher(int h, StrikeDef d)
    {
        var m = M;
        int site = m.BSite[_hoB[h]];
        if (KitLevel(site) < d.KitKg - 1e-9) return -1;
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
        if (h < 0 || _hoPhase[h] != HoleShut || M.Data.Events.Strikes is not { } d || KitLevel(M.BSite[b]) < d.KitKg - 1e-9 || _hoBy[h] >= 0 && _cCarry[_hoBy[h]] > 0) return false;
        if (_hoBy[h] >= 0) { int o = _hoBy[h]; _cJob[o] = JobNone; _cFor[o] = -1; _cGoal[o] = HomeOf(o); _cStay[o] = _time; }
        TakePatch(i, h);
        return true;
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
        if (_hoPhase[h] > HoleShut) return 0;
        var L = M.Data; int b = _hoB[h];
        return Leak.OrificeKgS(L.Law("leak_discharge"), Leak.HoleM2(_hoMm[h]), RoomPa(b), L.Law("mars_air_pressure_pa"), L.Law("cabin_temp"), AirMolar(M.BAirStore[b]), L.Law("air_gamma"), L.Law("gas_constant"));
    }

    void HullApply(double dt)
    {
        if (_hoB.Length == 0 || M.Data.Events.Strikes is not { } d) return;
        var m = M; var L = m.Data;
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
            else if (_hoPhase[h] == HoleShut && who >= 0 && _cJob[who] == JobPatch && _cCarry[who] > 0 && _cPhase[who] == AtPlace && _cOut[who] && _cAt[who] == b)
            {
                _hoDone[h] += WorkSpeed(who) * dt;
                if (_hoDone[h] >= d.WorkS - 1e-6)
                {
                    _builtKg += _cCarry[who]; _cCarry[who] = 0;   // the kit is part of the wall now
                    _cJob[who] = JobNone; _cFor[who] = -1; _cGoal[who] = HomeOf(who); _cStay[who] = _time; _cNext[who] = _time + dt;
                    _hoBy[h] = -1; _hoPhase[h] = HoleCuring; _hoT[h] = _time + dt;
                }
            }
            if (_hoPhase[h] != HoleFilling) continue;
            // the bleed valve in the hatch: air from the next room, as long as that keeps its O2 over the safe floor
            int o2 = m.SiteNet[site, m.ResO2];
            double floor = Gas.MassKg(d.BleedFloorPa, m.NetVolume[o2], L.Law("cabin_temp"), m.ResMolar[m.ResO2], L.Law("gas_constant")), have = NetLevelNow(o2);
            if (have <= floor) continue;
            double siteKg = have + NetLevelNow(m.SiteNet[site, m.ResN2]) + NetLevelNow(m.SiteNet[site, m.ResCo2]);
            double siteMol = have / m.ResMolar[m.ResO2] + NetLevelNow(m.SiteNet[site, m.ResN2]) / m.ResMolar[m.ResN2] + NetLevelNow(m.SiteNet[site, m.ResCo2]) / m.ResMolar[m.ResCo2];
            double into = dt * Leak.OrificeKgS(L.Law("leak_discharge"), Leak.HoleM2(d.BleedMm), SitePa(site), RoomPa(b), L.Law("cabin_temp"), siteKg / siteMol, L.Law("air_gamma"), L.Law("gas_constant"));
            double share = Math.Min(into / siteKg, 1 - floor / have);
            for (int k = 0; k < 3; k++)
            {
                int from = m.SiteNet[site, m.SRes[i0 + k]], to = m.SNet[i0 + k]; double g = NetLevelNow(from) * share;
                TakeFromNet(from, g); PutInNet(to, g);
            }
        }
    }

    /// <summary>The snapshot's holes, and the news of the last one mended.</summary>
    IReadOnlyList<HoleSnap> HoleSnapshot()
    {
        if (_hoB.Length == 0 || M.Data.Events.Strikes is not { } d) return Array.Empty<HoleSnap>();
        var m = M; var list = new List<HoleSnap>(_hoB.Length);
        for (int h = 0; h < _hoB.Length; h++)
        {
            int b = _hoB[h], who = _hoBy[h];
            list.Add(new HoleSnap(m.BId[b], m.BName[b], (HolePhase)_hoPhase[h], _hoMm[h], _hoAtS[h] / m.SolS, _hoLostKg[h], _hoLostN2[h], HoleKgS(h) * 3600, RoomPa(b) / 1000, SitePa(m.BSite[b]) / 1000)
            {
                Inside = _hoPhase[h] == HoleOpen ? InsideCount(b) : 0, X = _hoX[h], Y = _hoY[h], PatchShare = Math.Min(1, _hoDone[h] / d.WorkS), PatcherIndex = who, Patcher = who >= 0 ? _name[who] : "",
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

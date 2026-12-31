using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// SKELETON 18c: the air in a suit (data/carry.json suits). A range per trip, topped up indoors out of the base's oxygen; people turn round in time to
/// walk home. A suit wants an hour at a bench after some 40 hours outside, and the dust they bring in wears the airlock's seals. Rovers carry a small
/// oxygen tank the riders' suits drink from. Running low costs time, never a life. Cost: a few sums per colonist per tick.
/// </summary>
public sealed partial class Colony
{
    // ---- state (saved), new in 18c: a save from before starts with full, fresh suits
    [SaveMayLack] double[] _suAir = Array.Empty<double>();    // hours of air left
    [SaveMayLack] double[] _suWorn = Array.Empty<double>();   // hours outside since the suit was serviced
    [SaveMayLack] bool[] _suLow = Array.Empty<bool>();        // on the way in for air, or in and still filling
    [SaveMayLack] byte[] _suAt = Array.Empty<byte>();         // at the bench: 1 their suit, 2 the airlock's seals
    [SaveMayLack] double[] _suDone = Array.Empty<double>();   // s of that done
    [SaveMayLack] string[] _seId = Array.Empty<string>();     // airlocks by id, and the dust in their seals (1: they want doing)
    [SaveMayLack] double[] _seDust = Array.Empty<double>();
    [SaveMayLack] double[] _vO2 = Array.Empty<double>();      // kg in each vehicle's tank

    double SU(string k) => CD.Suit(k);
    bool SuitsOn => CD.Suits.Count > 0;

    void CopySuits(Colony o)
    {
        _suAir = (double[])o._suAir.Clone(); _suWorn = (double[])o._suWorn.Clone(); _suLow = (bool[])o._suLow.Clone(); _suAt = (byte[])o._suAt.Clone(); _suDone = (double[])o._suDone.Clone();
        _seId = (string[])o._seId.Clone(); _seDust = (double[])o._seDust.Clone(); _vO2 = (double[])o._vO2.Clone();
    }

    void SuitsSize()
    {
        int n = _alive.Length, had = _suAir.Length;
        if (_cCut.Length != n) _cCut = new bool[n];
        if (had < n)
        {
            Array.Resize(ref _suAir, n); Array.Resize(ref _suWorn, n); Array.Resize(ref _suLow, n); Array.Resize(ref _suAt, n); Array.Resize(ref _suDone, n);
            for (int i = had; i < n; i++) { _suAir[i] = SU("air_h"); _suWorn[i] = SU("service_h") * 0.4 * (i * 0.618034 % 1); }   // not all four on the same day
        }
        if (_vO2.Length < VehicleCount) { int hv = _vO2.Length; Array.Resize(ref _vO2, VehicleCount); for (int v = hv; v < VehicleCount; v++) _vO2[v] = TankCap(v); }
        else if (_vO2.Length > VehicleCount) Array.Resize(ref _vO2, VehicleCount);
        int L = M.ABuilding.Length;
        bool same = _seId.Length == L;
        for (int a = 0; a < L && same; a++) same = _seId[a] == M.BId[M.ABuilding[a]];
        if (same) return;
        var was = new Dictionary<string, double>(StringComparer.Ordinal);
        for (int a = 0; a < _seId.Length; a++) was[_seId[a]] = _seDust[a];
        _seId = M.ABuilding.Select(b => M.BId[b]).ToArray(); _seDust = _seId.Select(id => was.GetValueOrDefault(id)).ToArray();
    }

    /// <summary>A vehicle somebody rides has a tank; a driverless one none.</summary>
    double TankCap(int v) => SuitsOn && KindOf(v).Seat != null ? SU("rover_o2_kg") : 0;

    /// <summary>How far a suit past its service has gone: 0 in order, 1 as bad as it gets.</summary>
    double SuitWorse(int i) => i < _suWorn.Length && SuitsOn ? Math.Clamp((_suWorn[i] - SU("service_h")) / SU("worst_after_h"), 0, 1) : 0;
    double SealWorse(int a) => a < _seDust.Length && SuitsOn ? Math.Clamp(_seDust[a] - 1, 0, 1) : 0;

    /// <summary>On the way in for air, or filling: nobody starts anything outside. The player's word waits for it too.</summary>
    bool AirLow(int i) => i < _suLow.Length && _suLow[i];
    bool InForAir(int i) => AirLow(i) && !Laden(i) && _cJob[i] is not (JobShelter or JobPatch);
    /// <summary>The hours of air the way home takes, with something to spare.</summary>
    double AirHomeH(int i)
    {
        int a = M.SiteAirlock[_home[i]], b = a >= 0 ? M.ABuilding[a] : HomeOf(i);
        var (x, y) = PositionAt(i, _time);
        double d = Math.Sqrt((M.BX[b] - x) * (M.BX[b] - x) + (M.BY[b] - y) * (M.BY[b] - y));
        return SU("home_spare_h") + d * SU("home_detour") / _walkSpeed / 3600;
    }

    /// <summary>A loaded cart is slow: is there not the air to take it there and walk home? Then they fill up first.</summary>
    bool NoAirToCarry(int i, int from, int to) => SuitsOn && _cOut[i] && _suAir[i] < SU("air_h") * SU("out_again")
        && _suAir[i] < AirHomeH(i) + Math.Sqrt((M.BX[from] - M.BX[to]) * (M.BX[from] - M.BX[to]) + (M.BY[from] - M.BY[to]) * (M.BY[from] - M.BY[to])) * SU("home_detour") * CD.SlowFresh / _walkSpeed / 3600;

    /// <summary>What an hour aboard takes out of somebody, next to an hour on foot: little on the seat, more at work beside it, nothing in a cabin.</summary>
    double RideLoad(int i) => _cRide[i] is var v && (v < 0 || v >= VehicleCount) || KindOf(v).HasCabin ? 0 : _vMode[v] == VOut ? SU("ride_work") : SU("ride_tire");

    /// <summary>One tick: riding, outside or in.</summary>
    void SuitTick(int i, double dt)
    {
        if (!SuitsOn) return;
        double h = dt / 3600, full = SU("air_h");
        if (_cPhase[i] == Riding)
        {
            int v = _cRide[i];
            if (v < 0 || v >= _vO2.Length) return;
            bool works = _vMode[v] == VOut && !KindOf(v).HasCabin;
            double use = (works ? 1 : SU("ride_air")) * h;
            if (works) _suWorn[i] += h * (1 + SU("storm_wear_more") * StormDeep);
            double want = use + Math.Min(full - _suAir[i], full * h / SU("fill_h")), got = Math.Min(want, _vO2[v] / SU("o2_kg_h"));
            _vO2[v] = Math.Max(0, _vO2[v] - got * SU("o2_kg_h"));
            _suAir[i] = Math.Clamp(_suAir[i] + got - use, 0, full);
            return;
        }
        if (_cOut[i])
        {
            _suWorn[i] += h * (1 + SU("storm_wear_more") * StormDeep);   // fine dust in the joints
            _suAir[i] = Math.Max(0, _suAir[i] - h * (1 + SU("worn_air_more") * SuitWorse(i)));
            if (TankBeside(i) is var tv and >= 0)
            {
                double take = Math.Min(Math.Min(full - _suAir[i], full * h / SU("fill_h")), _vO2[tv] / SU("o2_kg_h"));
                _suAir[i] += take; _vO2[tv] = Math.Max(0, _vO2[tv] - take * SU("o2_kg_h"));
            }
            if (BoreRide(i) >= 0) return;   // they go back to their rover, which looks at the air itself (HoleRide.cs)
            if (_suLow[i] || _suAir[i] > SU("look_below_h") || _suAir[i] > AirHomeH(i)) return;
            _suLow[i] = true; _cNext[i] = Math.Min(_cNext[i], _time);
            if (!Laden(i)) _cCut[i] = true;
            return;
        }
        if (_suAt[i] != 0) BenchTick(i, dt);
        double lack = full - _suAir[i];
        if (lack <= 1e-9 || _cPhase[i] == InLock) { if (lack <= 1e-9) _suLow[i] = false; return; }
        int s = _home[i], lock0 = M.SiteAirlock[s];
        // no power for the pump: by hand, slower. No oxygen in the tanks: the rooms' own air, slower too
        double pace = lock0 >= 0 && M.AirlockDemand[lock0] is var d && d >= 0 && _p.DFull[d] > 0 ? Math.Max(SU("by_hand"), Share(d)) : 1;
        int tank = M.ResO2Tank >= 0 ? M.SiteNet[s, M.ResO2Tank] : -1;
        double fill = Math.Min(lack, full * h / SU("fill_h") * pace), kg = fill * SU("o2_kg_h");
        if (tank < 0 || NetLevelNow(tank) < kg * 2) { tank = M.SiteNet[s, M.ResO2]; fill *= SU("by_hand"); kg = fill * SU("o2_kg_h"); if (NetLevelNow(tank) < kg * 1000) kg = 0; }
        if (kg > 0) { TakeFromNet(tank, kg); _vented[Array.IndexOf(M.VentLabels, "airlock")] += kg; }
        _suAir[i] = Math.Min(full, _suAir[i] + fill);
        if (_suAir[i] >= full * SU("out_again")) _suLow[i] = false;
    }

    /// <summary>What the suit pumps of a site's first airlock draw while suits fill (W): on top of its cycles, through the solver.</summary>
    double SuitPumpW(int a)
    {
        if (!SuitsOn || M.SiteAirlock[M.ASite[a]] != a) return 0;
        int n = 0;
        for (int i = 0; i < _suAir.Length; i++) if (_alive[i] && !_cOut[i] && _home[i] == M.ASite[a] && _suAir[i] < SU("air_h") - 1e-9) n++;
        return n * SU("pump_w");
    }

    /// <summary>Rovers on their pads fill their tank from the base's.</summary>
    void RoverTanks(double dt)
    {
        if (!SuitsOn || M.ResO2Tank < 0) return;
        for (int v = 0; v < _vO2.Length; v++)
        {
            double lack = TankCap(v) - _vO2[v];
            if (lack <= 1e-9 || _vMode[v] != VDocked) continue;
            int n = M.SiteNet[_vSite[v], M.ResO2Tank];
            double kg = Math.Min(lack, TankCap(v) * dt / 3600 / SU("rover_fill_h"));
            if (n < 0 || NetLevelNow(n) < kg + SU("rover_leaves_kg")) continue;   // the last of it is for the rooms
            TakeFromNet(n, kg); _vO2[v] += kg; _vented[Array.IndexOf(M.VentLabels, "airlock")] += kg;
        }
    }

    /// <summary>Does the driver of v have only enough air left for the way home?</summary>
    bool RideAirLow(int v)
    {
        if (!SuitsOn || v >= _vO2.Length || !HasDriver(v) || _vO2[v] > 0.02) return false;
        double needs = HomeM(v, _vX[v], _vY[v]) / CarFor(v).Speed / 3600 * SU("ride_air") + SU("home_spare_h");
        for (int h = HandsOf(v) - 1; h >= 0; h--) if (_suAir[_hands[h]] <= needs) return true;
        return false;
    }

    /// <summary>Somebody came in through lock a: the dust on their suit.</summary>
    void DustIn(int a) { if (SuitsOn && a < _seDust.Length) _seDust[a] += 1 / SU("seal_trips") * (1 + SU("storm_seal_more") * StormDeep); }

    // ---- the bench

    /// <summary>With nothing else begun, indoors: is their suit due, or the seals? They do it by themselves before they pick other work.</summary>
    bool GoToBench(int i, double t)
    {
        if (!SuitsOn || i >= _suWorn.Length || _cJob[i] != JobNone || _cOut[i] || _cPhase[i] != AtPlace || Laden(i) || Ordered(i) || _cOrderFor[i] >= 0 || Child(i)) return false;
        byte what = 0; int at = -1, a = M.SiteAirlock[_home[i]];
        if (_suWorn[i] >= SU("service_h")) { what = 1; at = Bench(i); }
        else if (a >= 0 && a < _seDust.Length && _seDust[a] >= 1)
        {
            for (int j = 0; j < _suAt.Length; j++) if (j != i && _suAt[j] == 2 && _home[j] == _home[i]) return false;
            what = 2; at = HabBench(i);   // the seal rings come off and are cleaned at the bench
        }
        if (what == 0) return false;
        if (what != _suAt[i]) _suDone[i] = 0;
        _suAt[i] = what; _cJob[i] = JobRest; _cFor[i] = at; _cPick[i] = -1; _cStay[i] = t + 6 * 3600;
        return true;
    }

    /// <summary>The workshop's bench if there is one with air in it, else the one in the main hab's corner.</summary>
    int Bench(int i)
    {
        for (int b = 0; b < M.BuildingCount; b++)
            if (M.BKind[b] == "workshop" && M.BSite[b] == _home[i] && M.BState[b] == LayoutEntry.Standing && M.BIndoor[b] && !Holed(b) && !_bOff[b]) return b;
        return HabBench(i);
    }
    int HabBench(int i)
    {
        int home = HomeOf(i);
        if (M.BKind[home].StartsWith("base_", StringComparison.Ordinal)) return home;
        for (int b = 0; b < M.BuildingCount; b++)
            if (M.BSite[b] == _home[i] && M.BKind[b].StartsWith("base_", StringComparison.Ordinal) && M.BState[b] == LayoutEntry.Standing && M.BIndoor[b] && !Holed(b) && !_bOff[b]) return b;
        return home;
    }

    bool AtBench(int i) => i < _suAt.Length && _suAt[i] != 0 && _cJob[i] == JobRest;

    void BenchTick(int i, double dt)
    {
        if (_cJob[i] != JobRest) { _suAt[i] = 0; return; }   // called away: what is done stays done
        if (_cPhase[i] != AtPlace || _cAt[i] != _cFor[i]) return;
        _suDone[i] += dt;
        double needs = 3600 * (_suAt[i] == 2 ? SU("seal_h") : M.BKind[_cAt[i]] == "workshop" ? SU("bench_h") : SU("table_h"));
        if (_suDone[i] < needs) return;
        if (_suAt[i] == 1) _suWorn[i] = 0; else if (M.SiteAirlock[_home[i]] is var a and >= 0) _seDust[a] = 0;
        _suAt[i] = 0; _suDone[i] = 0; _cJob[i] = JobNone; _cFor[i] = -1; _cGoal[i] = HomeOf(i); _cStay[i] = _time; _cNext[i] = Math.Min(_cNext[i], _time);
    }
}

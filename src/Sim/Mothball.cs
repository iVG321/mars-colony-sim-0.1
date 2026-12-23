using MarsColony.Laws;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// Closing a room up (StoreRoomOrder): everybody moves out, its hatches shut, a pump puts its O2 and buffer gas back in the colony's tanks, and it
/// goes cold and draws nothing. Opening it again is the way a mended room comes back (Hull.cs): the tanks and the rooms next door fill it, its
/// heater warms it, and only then do the hatches open. A shut room is a fact of the layout, as with a hole.
/// The pump runs on the room's own comfort heater line, in the homes band: what it draws ends as heat in that room, and what the solver gives it
/// is how fast it pumps. Work only while a room is on its way in or out.
/// </summary>
public sealed partial class Colony
{
    int[] _moB = Array.Empty<int>();             // the rooms closed up, or on their way in or out
    bool[] _moOpen = Array.Empty<bool>();        // and whether each is being opened again

    bool[] _moNew = Array.Empty<bool>();         // and whether it is a new building that has never been open

    [NotSaved] Model? _moFor;
    [NotSaved] bool[] _moCan = Array.Empty<bool>();

    void CopyRooms(Colony o) { _moB = (int[])o._moB.Clone(); _moOpen = (bool[])o._moOpen.Clone(); _moNew = (bool[])o._moNew.Clone(); _moFor = o._moFor; _moCan = o._moCan; }

    int StoredAt(int b) => _moB.Length > 0 ? Array.IndexOf(_moB, b) : -1;

    /// <summary>Room b has just been built: it stands empty behind shut hatches and fills from the tanks, on the same way in as a room opened again.</summary>
    void FillNew(int b) { _moB = [.. _moB, b]; _moOpen = [.. _moOpen, true]; _moNew = [.. _moNew, true]; _bumpVersion = -1; }

    bool IsNew(int b) => StoredAt(b) is var k and >= 0 && _moNew[k];

    /// <summary>A home with its air in that only warmth keeps shut, while someone at its site has no bunk: its warm-up counts as life support. On the homes band
    /// a weak grid would leave them on the floor beside a finished home for sols (the tight start's second ship, 12-23).</summary>
    bool AwaitedHome(int b)
    {
        var m = M;
        if (StoredAt(b) is not (var k and >= 0) || !_moOpen[k] || m.BPlace[b] < 0 || !AirIn(b)) return false;
        for (int i = 0; i < _alive.Length; i++) if (_alive[i] && _bed[i] < 0 && _home[i] == m.BSite[b]) return true;
        return false;
    }

    /// <summary>Its pressure is close enough to the rooms' next door for the hatches to open.</summary>
    bool AirIn(int b) => M.Data.Events.Strikes is not { } d || RoomPa(b) >= d.OpenShare * SitePa(M.BSite[b]);

    /// <summary>Another room asks for the gas of new room's refill k first: any that people have lived in, or an older new one.</summary>
    bool WaitsItsTurn(int k)
    {
        var m = M; int at = StoredAt(m.RfBuilding[k]);
        for (int o = 0; o < m.RfBuilding.Length; o++)
        {
            int b = m.RfBuilding[o];
            if (o == k || m.BSite[b] != m.BSite[m.RfBuilding[k]] || m.SRes[m.RfStore[o]] != m.SRes[m.RfStore[k]] || !Filling(b)) continue;
            if ((!IsNew(b) || StoredAt(b) < at) && RefillKg(o) is var (full, lacks) && lacks > 0.01 * full) return true;
        }
        return false;
    }

    /// <summary>Room b's air is being pumped out, or is out.</summary>
    bool PumpedOut(int b) => StoredAt(b) is var k and >= 0 && !_moOpen[k] && M.BShut[b];

    /// <summary>A room that can be closed up: people sleep or spend their free time in it, it has a hatch sensor, it is not the site's first home
    /// and nobody has to walk through it to get anywhere.</summary>
    bool CanStore(int b)
    {
        var m = M;
        if (!ReferenceEquals(_moFor, m))
        {
            _moFor = m;
            var use = new HashSet<int>(m.UBuilding);
            _moCan = new bool[m.BuildingCount];
            for (int k = 0; k < _moCan.Length; k++)
                _moCan[k] = m.BHatch[k] && m.BIndoor[k] && m.BVolume[k] >= 0 && m.BWork[k] < 0 && m.BAirlock[k] < 0 && (m.BPlace[k] >= 0 || use.Contains(k))
                    && m.SiteHome[m.BSite[k]] != k && !m.Nav.Joins(k);
        }
        return _moCan[b];
    }

    /// <summary>People who sleep in b and would find no bunk anywhere else.</summary>
    int BunksLacking(int b)
    {
        int here = 0;
        for (int i = 0; i < _alive.Length; i++) if (_alive[i] && _bed[i] == b) here++;
        return here == 0 ? 0 : Math.Max(0, here - BunksFreeOn(M.BSite[b], b));
    }

    /// <summary>Free bunks in the switched-on, whole homes of a site, leaving out home `but`.</summary>
    int BunksFreeOn(int site, int but)
    {
        var m = M; int free = 0;
        for (int k = m.SitePlaceStart[site]; k < m.SitePlaceStart[site + 1]; k++)
        {
            int p = m.SitePlaceList[k];
            if (m.PBuilding[p] == but || SwitchedOff(m.PBuilding[p]) || Holed(m.PBuilding[p])) continue;
            free += (int)Math.Round(m.PSeats[p]) - (p < _placeTaken.Length ? _placeTaken[p] : 0);
        }
        return Math.Max(0, free);
    }

    /// <summary>The inputs phase: rooms the plan wants closed or open.</summary>
    void RoomsStep()
    {
        var m = M;
        // asked every tick while wanted: a room refused for want of bunks must be tried again the same way before and after a load
        if (_moB.Length == 0 && Plan.StoredRooms.Count == 0) return;
        // the bunks taken are not saved: count them before judging whether anyone would be left without one
        if (Plan.StoredRooms.Count > _moB.Length) AssignBeds();
        foreach (var id in Plan.StoredRooms)
        {
            int b = Array.IndexOf(m.BId, id);
            if (b < 0 || StoredAt(b) >= 0 || Holed(b) || !CanStore(b) || BunksLacking(b) > 0) continue;
            _moB = [.. _moB, b]; _moOpen = [.. _moOpen, false]; _moNew = [.. _moNew, false];
            _bumpVersion = -1;   // its switch with it
            Evacuate(b, OrderEndWhy.ClosedUp);
        }
        List<LayoutEntry>? layout = null;
        for (int k = _moB.Length - 1; k >= 0; k--)
        {
            int b = _moB[k];
            bool want = Plan.IsStored(m.BId[b]);
            if (_moOpen[k] == want) { _moOpen[k] = !want; _bumpVersion = -1; }
            if (want) { if (!m.BShut[b] && !AnyoneIn(b)) { layout ??= Entries(); layout[b] = layout[b] with { Shut = true }; } }
            else if (!m.BShut[b]) DropStored(k);
            else if (AirIn(b) && _volT[m.BVolume[b]] >= m.Spine.Heat.LifeSupportFloorK)
            {
                layout ??= Entries(); layout[b] = layout[b] with { Shut = false };
                if (_moNew[k]) Note(LogKind.RoomOpen, m.BName[b]);
                DropStored(k);
            }
        }
        if (layout != null) Relayout(layout);
    }

    void DropStored(int k)
    {
        _moB = _moB.Where((_, j) => j != k).ToArray(); _moOpen = _moOpen.Where((_, j) => j != k).ToArray(); _moNew = _moNew.Where((_, j) => j != k).ToArray();
        _bumpVersion = -1; _skFor = null;
    }

    /// <summary>Gas left to pump out of room b into tanks that have room for it (kg), and whether some must stay in because the tanks are full.</summary>
    (double Kg, bool TanksFull) LeftToPump(int b)
    {
        double left = 0; bool full = false;
        for (int g = 0; g < 2; g++)
        {
            var (_, kg, room) = PumpGas(b, g);
            left += Math.Min(kg, room); full |= kg > room + 1e-6;
        }
        return (left, full);
    }

    /// <summary>Gas g (0 O2, 1 buffer gas) of shut room b: its tank's net, what may still go out of the room (kg), and what the tank has room for.</summary>
    (int Tank, double Kg, double Room) PumpGas(int b, int g)
    {
        var m = M;
        for (int k = 0; k < m.RfBuilding.Length; k++)
        {
            if (m.RfBuilding[k] != b || (m.SRes[m.RfStore[k]] == m.ResO2) != (g == 0)) continue;
            int from = m.SNet[m.RfStore[k]], tank = m.DNet[m.RfTankDemand[k]];
            double keep = Gas.MassKg(m.Data.People.Num("store_room_left_pa") / 2, m.NetVolume[from], m.Data.Law("cabin_temp"), m.ResMolar[m.NetRes[from]], m.Data.Law("gas_constant"));
            return (tank, Math.Max(0, NetLevelNow(from) - keep), m.NetFinite[tank] ? Math.Max(0, m.NetCap[tank] - NetLevelNow(tank)) : 0);
        }
        return (-1, 0, 0);
    }

    /// <summary>What the pump asks for in the room on volume v (W): its rating while there is air to move.</summary>
    double PumpAskW(int b) => LeftToPump(b).Kg > 1e-6 ? M.Data.People.Num("store_room_pump_w") : 0;

    /// <summary>The apply phase: the pump moves air for what power it got.</summary>
    void RoomsApply(double dt)
    {
        var m = M;
        for (int k = 0; k < _moB.Length; k++)
        {
            int b = _moB[k], v = m.BVolume[b];
            if (!PumpedOut(b) || _volCfAsk[v] <= 0) continue;
            double share = Share(m.VDemandComfort[v]), most = m.NetVolume[m.SNet[m.BAirStore[b]]] * m.Data.People.Num("store_room_kg_m3") * dt / (m.Data.People.Num("store_room_h") * 3600);
            for (int g = 0; g < 2; g++)
            {
                var (tank, kg, room) = PumpGas(b, g);
                double go = Math.Min(Math.Min(kg, room), most * share);
                if (tank < 0 || go <= 0) continue;
                TakeFromNet(m.SNet[RoomStore(b, g)], go); PutInNet(tank, go);
            }
        }
    }

    int RoomStore(int b, int g)
    {
        for (int k = 0; k < M.RfBuilding.Length; k++) if (M.RfBuilding[k] == b && (M.SRes[M.RfStore[k]] == M.ResO2) == (g == 0)) return M.RfStore[k];
        return -1;
    }

    RoomStoreSnap? StoredSnap(int b)
    {
        int k = StoredAt(b);
        if (k < 0 && !CanStore(b)) return null;
        if (k < 0) return new RoomStoreSnap(RoomStage.InUse, 0, 0, BunksLacking(b), false);
        double pa = RoomPa(b), share = pa / Math.Max(1, SitePa(M.BSite[b]));
        if (_moOpen[k]) return new RoomStoreSnap(RoomStage.Opening, share, 0, 0, false) { New = _moNew[k], Fill = RefillPicture(b) };
        if (!M.BShut[b]) return new RoomStoreSnap(RoomStage.Leaving, share, 0, 0, false);
        var (left, full) = LeftToPump(b);
        return new RoomStoreSnap(left > 1e-6 ? RoomStage.Pumping : RoomStage.Closed, share, left, 0, full);
    }
}

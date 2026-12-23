using MarsColony.Data;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// Earth is the clock (data/earth.json). Mission Support (MS) is a store like any other, on the cargo pad: goals met pay into it,
/// manifest lines take their price out. Launch windows send a split fleet; a ship lands its cargo on the pad (the mass ledger's
/// door in) on schedule, always, and its crew as permanent people at the lander, who walk to the base. The crew land only to room:
/// free built bunks, then Earth's word (a forecast on a copy with them landed: LandVerdictOrder, the same check as the seats'
/// SeatVerdictOrder); else they wait in orbit on the ship's supplies and land crowded when those run out. While a ship waits, Earth
/// launches nothing.
/// </summary>
public sealed partial class Colony
{
    const byte ShipFlying = 0, ShipParked = 1, ShipDown = 2;
    const byte GoalOpen = 0, GoalMet = 1, GoalMissed = 2;

    // ---- state (copied by Clone)
    int[] _shWindow = Array.Empty<int>(), _shWave = Array.Empty<int>(), _shSeats = Array.Empty<int>();
    byte[] _shState = Array.Empty<byte>();
    double[] _shLandS = Array.Empty<double>(), _shParkS = Array.Empty<double>(), _shDownS = Array.Empty<double>();
    double[] _shX = Array.Empty<double>(), _shY = Array.Empty<double>();
    string[] _shWhy = Array.Empty<string>();     // why a parked ship waits ("" when it does not)
    bool[] _shCargoDown = Array.Empty<bool>();   // its cargo landed (on schedule, whatever its crew do)
    bool[] _shVerOk = Array.Empty<bool>();       // Earth's last word on landing its crew, its words and when (-1: never asked)
    string[] _shVerWhy = Array.Empty<string>();
    double[] _shVerAt = Array.Empty<double>();
    double[] _shCrowdS = Array.Empty<double>();  // when its crew landed crowded, supplies out (-1: they did not)
    string[] _shCrowdNote = Array.Empty<string>();
    int[] _cgShip = Array.Empty<int>(), _cgCount = Array.Empty<int>(); // the cargo aboard: ship, catalogue item, count
    string[] _cgItem = Array.Empty<string>();
    string[] _manItem = Array.Empty<string>();   // the next window's manifest: catalogue item, count (paid for)
    int[] _manCount = Array.Empty<int>();
    int _window = 1;                             // the next window to launch (0 is the founding one, launched before sol 0)
    string _earthNote = "";                      // the last launch's words: what flew, what was held and why
    byte[] _goalState = Array.Empty<byte>();
    double[] _goalSol = Array.Empty<double>();
    double[] _made = Array.Empty<double>();      // per resource: kg made by converters since sol 0
    double _ms0, _msIn, _msOut;                  // the MS ledger: held = start + earned and refunded - spent
    double _landedKg;                            // mass that came down from Earth: the mass ledger's other door
    int _seatFor = -1;                           // the seat count Earth's last verdict was for, its answer and its words
    bool _seatOk;
    string _seatWhy = "";
    double _seatAtS = -1;                        // when that verdict came
    long _earthHour = -1;

    [NotSaved] EarthDef _e = null!;
    [NotSaved] int _bunksFreeAtInputs;           // scratch: free bunks when this tick's orders were taken (the host asked Earth before it)

    void InitEarth()
    {
        var m = M;
        _e = m.Data.Earth;
        _goalState = new byte[_e.Goals.Count]; _goalSol = new double[_e.Goals.Count];
        _made = new double[m.ResId.Length];
        for (int j = 0; j < _e.Founding.Count; j++)
        {
            int s = AddShip(0, j);
            _shSeats[s] = _e.Founding[j].Seats;
            foreach (var (item, count) in _e.Founding[j].Cargo) AddCargo(s, item, count);
        }
        if (_e.MsStart > 0 && MsNet >= 0) PutInNet(MsNet, _e.MsStart);
        _ms0 = MsNow();
        InitDepot();
    }

    void CopyEarth(Colony o)
    {
        _e = o._e;
        _shWindow = (int[])o._shWindow.Clone(); _shWave = (int[])o._shWave.Clone(); _shSeats = (int[])o._shSeats.Clone();
        _shState = (byte[])o._shState.Clone(); _shLandS = (double[])o._shLandS.Clone(); _shParkS = (double[])o._shParkS.Clone();
        _shDownS = (double[])o._shDownS.Clone(); _shX = (double[])o._shX.Clone(); _shY = (double[])o._shY.Clone(); _shWhy = (string[])o._shWhy.Clone();
        _shCargoDown = (bool[])o._shCargoDown.Clone(); _shVerOk = (bool[])o._shVerOk.Clone(); _shVerWhy = (string[])o._shVerWhy.Clone();
        _shVerAt = (double[])o._shVerAt.Clone(); _shCrowdS = (double[])o._shCrowdS.Clone(); _shCrowdNote = (string[])o._shCrowdNote.Clone();
        _cgShip = (int[])o._cgShip.Clone(); _cgCount = (int[])o._cgCount.Clone(); _cgItem = (string[])o._cgItem.Clone();
        _manItem = (string[])o._manItem.Clone(); _manCount = (int[])o._manCount.Clone();
        _window = o._window; _earthNote = o._earthNote;
        _goalState = (byte[])o._goalState.Clone(); _goalSol = (double[])o._goalSol.Clone(); _made = (double[])o._made.Clone();
        _ms0 = o._ms0; _msIn = o._msIn; _msOut = o._msOut; _landedKg = o._landedKg;
        _seatFor = o._seatFor; _seatOk = o._seatOk; _seatWhy = o._seatWhy; _seatAtS = o._seatAtS; _earthHour = o._earthHour;
        CopyDepot(o);
    }

    /// <summary>The MS account's net: the first site's with a Mission Support store, -1 if none stands.</summary>
    int MsNet
    {
        get
        {
            var m = M;
            for (int s = 0; s < m.SiteId.Length; s++) { int n = m.SiteNet[s, m.ResMs]; if (m.NetStoreStart[n + 1] > m.NetStoreStart[n]) return n; }
            return -1;
        }
    }

    double MsNow()
    {
        double sum = 0;
        for (int i = 0; i < M.StoreCount; i++) if (M.SRes[i] == M.ResMs) sum += _level[i];
        return sum;
    }

    double MsError() => MsNow() - _ms0 - _msIn + _msOut;

    int AddShip(int window, int wave)
    {
        int s = _shWindow.Length;
        _shWindow = Grow(_shWindow, 1, window); _shWave = Grow(_shWave, 1, wave); _shSeats = Grow(_shSeats, 1, 0);
        _shState = Grow(_shState, 1, ShipFlying);
        _shLandS = Grow(_shLandS, 1, WindowStartS(window) + _e.LandsSol[wave] * M.SolS);
        _shParkS = Grow(_shParkS, 1, -1.0); _shDownS = Grow(_shDownS, 1, -1.0);
        _shX = Grow(_shX, 1, 0.0); _shY = Grow(_shY, 1, 0.0); _shWhy = Grow(_shWhy, 1, "");
        _shCargoDown = Grow(_shCargoDown, 1, false); _shVerOk = Grow(_shVerOk, 1, false); _shVerWhy = Grow(_shVerWhy, 1, ""); _shVerAt = Grow(_shVerAt, 1, -1.0);
        _shCrowdS = Grow(_shCrowdS, 1, -1.0); _shCrowdNote = Grow(_shCrowdNote, 1, "");
        return s;
    }

    void AddCargo(int ship, string item, int count)
    {
        _cgShip = Grow(_cgShip, 1, ship); _cgItem = Grow(_cgItem, 1, item); _cgCount = Grow(_cgCount, 1, count);
    }

    static T[] Grow<T>(T[] a, int add, T fill)
    {
        var b = new T[a.Length + add];
        Array.Copy(a, b, a.Length);
        for (int i = a.Length; i < b.Length; i++) b[i] = fill;
        return b;
    }

    double WindowStartS(int w) => w * _e.PeriodS;

    /// <summary>When window w launches: its first ship's fast transfer before that ship lands. The manifest closes then.</summary>
    public double LaunchS(int w) => WindowStartS(w) + _e.LandsSol[0] * M.SolS - _e.CrewTransitS;

    /// <summary>The seats on the next window's manifest.</summary>
    public int ManifestSeats
    {
        get
        {
            int n = 0;
            for (int i = 0; i < _manItem.Length; i++) if (_e.Catalogue[_manItem[i]].Seat) n += _manCount[i];
            return n;
        }
    }

    /// <summary>Earth's verdict on the manifest's seats is due: the next step crosses the launch and no verdict from the last sol holds for this seat count.</summary>
    public bool SeatVerdictDue => _time + M.Dt >= LaunchS(_window) && ManifestSeats > 0 && !LaunchHeldByParked
        && (_seatFor != ManifestSeats || _seatAtS < LaunchS(_window) - M.SolS);

    void TakeSeatVerdict(SeatVerdictOrder v) { _seatFor = v.Seats; _seatOk = v.Ok; _seatWhy = v.Why; _seatAtS = _time; }

    /// <summary>For Earth's seat and landing checks: why the colony has no bunks for this many more now, or null. The rest (air, water,
    /// food for everyone) is the forecast's to say, on a copy with them landed.</summary>
    public string? SeatRoom(int seats) => NoBunks(0, seats);

    /// <summary>A crew ship whose landing check is due before the next step: its time has come (or it waits in orbit), its bunks are
    /// free, and Earth's last word on it is older than the recheck; -1 if none.</summary>
    public int LandingVerdictDue
    {
        get
        {
            double t = _time + M.Dt;
            for (int s = 0; s < _shState.Length; s++)
                if (_shState[s] != ShipDown && _shSeats[s] > 0 && t >= _shLandS[s] && !VerdictFresh(s, t) && NoBunks(0, _shSeats[s]) == null) return s;
            return -1;
        }
    }

    public int ShipSeats(int s) => _shSeats[s];

    bool VerdictFresh(int s, double t) => _shVerAt[s] >= 0 && t - _shVerAt[s] < _e.LandingRecheckS;

    void TakeLandVerdict(LandVerdictOrder v)
    {
        if (v.Ship < 0 || v.Ship >= _shState.Length) return;
        _shVerOk[v.Ship] = v.Ok; _shVerWhy[v.Ship] = v.Why; _shVerAt[v.Ship] = _time;
    }

    /// <summary>For the landing check on a copy only: this ship's crew (and its cargo, if still aboard) come down now.</summary>
    public void LandShipForCheck(int s)
    {
        if (!_shCargoDown[s]) LandCargo(s, 0);
        LandCrew(s, 0, _time, crowded: false);
    }

    /// <summary>For the forecast: the first crew ship that landed crowded at or after a time (its name, when, how crowded), or null.</summary>
    public (string Ship, double AtS, string Note)? FirstCrowdedLanding(double fromS)
    {
        int best = -1;
        for (int s = 0; s < _shCrowdS.Length; s++)
            if (_shCrowdS[s] >= fromS && (best < 0 || _shCrowdS[s] < _shCrowdS[best])) best = s;
        return best < 0 ? null : (_e.Ships[_shWave[best]].Label, _shCrowdS[best], _shCrowdNote[best]);
    }

    /// <summary>For Earth's seat check on a copy only: the seats' crew step off a lander by the pad now, as a ship would land them.</summary>
    public void LandSeatsForCheck(int seats)
    {
        var m = M;
        int pad = m.SitePad[0] >= 0 ? m.SitePad[0] : m.SiteHome[0];
        double x = (pad >= 0 ? m.BX[pad] : 0) + _e.ZoneX, y = (pad >= 0 ? m.BY[pad] : 0) + _e.ZoneY;
        LandSuppliesOf(seats, 0);
        AddColonists(seats, 0, x, y, _time);
    }

    /// <summary>What everyone alive needs of something (crew.json, kg a day a head) in so many days, kg.</summary>
    public double CrewDaysKg(string need, double days) => AliveCount * M.Data.Crew.Need(need) * days;
    /// <summary>A crew store with less than this many days of need in it counts as out (spine forecast.out_days).</summary>
    public double OutDays => M.Spine.ForecastOutDays;

    public int AliveCount { get { int n = 0; foreach (bool a in _alive) if (a) n++; return n; } }

    bool LaunchHeldByParked
    {
        get
        {
            if (!_e.NoLaunchWhileParked) return false;
            foreach (byte st in _shState) if (st == ShipParked) return true;
            return false;
        }
    }

    // ---- orders

    void ManifestLine(ManifestOrder o)
    {
        if (!_e.Catalogue.TryGetValue(o.Item, out var item) || o.Delta == 0 || LinkDown) return;   // nobody hears an order while the line is down (Comms.cs)
        // the tech map: a kit is ordered only while its node is open (Tech.cs; an Earth kit waits for research only where tech.json says for_kits)
        if (o.Delta > 0 && o.Item.StartsWith("kit:", StringComparison.Ordinal) && KindLock(o.Item[4..], placing: false) != null) return;
        int at = Array.IndexOf(_manItem, o.Item);
        int have = at >= 0 ? _manCount[at] : 0;
        int delta = Math.Max(o.Delta, -have);
        if (delta > 0)
        {
            // only what the account holds: a line Earth cannot pay for is not taken
            int n = MsNet;
            if (n < 0) return;
            delta = Math.Min(delta, (int)Math.Floor(NetLevelNow(n) / Math.Max(item.Price, 1e-9) + 1e-9));
            if (delta <= 0) return;
            TakeFromNet(n, delta * item.Price); _msOut += delta * item.Price;
        }
        else if (delta < 0) PayIn(-delta * item.Price); // back into the account
        if (delta == 0) return;
        if (at < 0) { _manItem = Grow(_manItem, 1, o.Item); _manCount = Grow(_manCount, 1, 0); at = _manItem.Length - 1; }
        _manCount[at] += delta;
        if (_manCount[at] == 0)
        {
            _manItem = _manItem.Where((_, k) => k != at).ToArray();
            _manCount = _manCount.Where((_, k) => k != at).ToArray();
        }
    }

    void PayIn(double ms)
    {
        if (ms <= 0) return;
        int n = MsNet;
        if (n < 0) return;
        PutInNet(n, ms); _msIn += ms;
    }

    int StandingOf(string kind)
    {
        int n = 0;
        for (int b = 0; b < M.BuildingCount; b++) if (M.BKind[b] == kind && M.BState[b] == LayoutEntry.Standing) n++;
        return n;
    }

    // ---- the tick's step (apply phase, before the walk: crew who land this tick walk this tick)

    void EarthStep(double t)
    {
        // launch: the window's ships leave with the manifest, seats only on Earth's yes
        if (t >= LaunchS(_window)) Launch();
        // landings: a ship whose time has come lands, or parks while there is no room for its crew; parked ones look again each hour
        long hour = (long)Math.Floor(t / 3600);
        bool newHour = hour != _earthHour;
        _earthHour = hour;
        for (int s = 0; s < _shState.Length; s++)
        {
            if (_shState[s] == ShipDown || t < _shLandS[s]) continue;
            int site = 0;
            // the cargo never waits for seats: the crates come down on schedule
            if (!_shCargoDown[s]) LandCargo(s, site);
            if (_shSeats[s] == 0) { _shState[s] = ShipDown; _shDownS[s] = t; _shWhy[s] = ""; continue; }
            if (_shState[s] == ShipParked && !newHour) continue;
            // the crew: free built bunks, then Earth's word on a copy with them landed (a copy has no host: past the recheck, bunks alone)
            string? why = NoBunks(site, _shSeats[s]);
            if (why == null && VerdictFresh(s, t) && !_shVerOk[s]) why = _shVerWhy[s];
            // bunks freed inside this tick (a death): the host had no chance to ask Earth yet; it asks before the next
            else if (why == null && !VerdictFresh(s, t) && _bunksFreeAtInputs < _shSeats[s]) why = "waiting for Earth's word";
            bool suppliesOut = _shState[s] == ShipParked && t - _shParkS[s] >= _e.OrbitSuppliesS;
            if (why != null && !suppliesOut)
            {
                if (_shState[s] != ShipParked) { _shState[s] = ShipParked; _shParkS[s] = t; }
                _shWhy[s] = why;
                continue;
            }
            LandCrew(s, site, t, crowded: why != null);
        }
        DepotStep(t);
        if (newHour) CheckGoals(t);
    }

    void Launch()
    {
        var e = _e;
        int w = _window++;
        if (LaunchHeldByParked)
        {
            _earthNote = $"Window {w} held: a ship waits in orbit, so Earth launched nothing. The manifest waits for window {w + 1}.";
            return;
        }
        int seats = ManifestSeats;
        bool seatsGo = seats > 0 && _seatFor == seats && _seatOk;
        int first = _shWindow.Length;
        for (int j = 0; j < e.Ships.Count; j++) AddShip(w, j);
        var room = e.Ships.Select(sh => sh.CargoKg).ToArray();
        var seatRoom = e.Ships.Select(sh => sh.Seats).ToArray();
        var keepItem = new List<string>(); var keepCount = new List<int>();
        int heldSeats = 0, flown = 0;
        for (int i = 0; i < _manItem.Length; i++)
        {
            var item = e.Catalogue[_manItem[i]];
            int left = _manCount[i];
            if (item.Seat && !seatsGo) { heldSeats += left; keepItem.Add(_manItem[i]); keepCount.Add(left); continue; }
            for (int j = 0; j < e.Ships.Count && left > 0; j++)
            {
                int fit = item.Seat ? Math.Min(left, seatRoom[j]) : item.Kg <= 0 ? left : Math.Min(left, (int)Math.Floor(room[j] / item.Kg + 1e-9));
                if (fit <= 0) continue;
                if (item.Seat) { _shSeats[first + j] += fit; seatRoom[j] -= fit; }
                else { AddCargo(first + j, _manItem[i], fit); room[j] -= fit * item.Kg; }
                left -= fit; flown += fit;
            }
            if (left > 0) { keepItem.Add(_manItem[i]); keepCount.Add(left); }
        }
        _manItem = keepItem.ToArray(); _manCount = keepCount.ToArray();
        // ships with nothing aboard stay home
        for (int j = 0; j < e.Ships.Count; j++)
            if (_shSeats[first + j] == 0 && Array.IndexOf(_cgShip, first + j) < 0) _shState[first + j] = ShipDown;
        _earthNote = $"Window {w} launched {flown} line{(flown == 1 ? "" : "s")}" + (heldSeats > 0 ? $"; {heldSeats} seat{(heldSeats == 1 ? "" : "s")} held: {(_seatFor == seats ? _seatWhy : "no verdict")}" : "") + ".";
    }

    /// <summary>Why the site has too few free built bunks for this many more crew, or null (an unbuilt kit counts for nothing).</summary>
    string? NoBunks(int site, int more)
    {
        int free = BunksFreeOn(site);
        return free < more ? $"{free} of {more} bunk{(more == 1 ? "" : "s")} free" : null;
    }

    /// <summary>A ship's cargo comes down on schedule: the lander stands on the first spot of the landing zone with nothing built on it, its crates go to the pad (its own
    /// stores first, the site's after), mass in through the colony's door.</summary>
    void LandCargo(int s, int site)
    {
        (_shX[s], _shY[s]) = LandingSpotFor(s, site);
        _shCargoDown[s] = true;
        for (int k = 0; k < _cgShip.Length; k++)
            if (_cgShip[k] == s) LandItem(_cgItem[k], _cgCount[k], site);
        if (Array.IndexOf(_cgShip, s) >= 0) Note(LogKind.Cargo);
        DepotRestock(_shWave[s]);
    }

    /// <summary>Where a ship would set down now: the first spot of the landing zone with nothing built on it.</summary>
    (double X, double Y) LandingSpotFor(int s, int site)
    {
        var m = M;
        int pad = m.SitePad[site] >= 0 ? m.SitePad[site] : m.SiteHome[site];
        int down = 0;
        for (int k = 0; k < _shCargoDown.Length; k++) if (_shCargoDown[k]) down++;
        double bx = pad >= 0 ? m.BX[pad] : 0, by = pad >= 0 ? m.BY[pad] : 0;
        int spot = down;
        for (int tries = 0; tries < 200 && !LandingClear(spot); tries++) spot++;   // full all round: it lands where it would have
        if (!LandingClear(spot)) spot = down;
        return LandingSpot(spot);

        (double X, double Y) LandingSpot(int k) => (bx + _e.ZoneX + (k % 4) * _e.SpacingM, by + _e.ZoneY - (k / 4) * _e.SpacingM);
        bool LandingClear(int k)
        {
            var (x, y) = LandingSpot(k);
            double half = _e.SpacingM / 2;
            for (int b = 0; b < m.BX.Length; b++)
                if (Math.Abs(m.BX[b] - x) < m.BHalfX[b] + half && Math.Abs(m.BY[b] - y) < m.BHalfY[b] + half) return false;
            for (int o = 0; o < _shCargoDown.Length; o++)
                if (o != s && _shCargoDown[o] && Math.Abs(_shX[o] - x) < half && Math.Abs(_shY[o] - y) < half) return false;
            return true;
        }
    }

    /// <summary>A catalogue line comes down on a site's pad: its crates into the pad's own stores first, the site's after; mass in through the
    /// colony's door (the ship's cargo and the depot's drop capsules).</summary>
    void LandItem(string id, int count, int site)
    {
        var m = M;
        var item = _e.Catalogue[id];
        if (item.Resource == null) return;
        int pad = m.SitePad[site] >= 0 ? m.SitePad[site] : m.SiteHome[site];
        double kg = item.Kg * count;
        int r = Array.IndexOf(m.ResId, item.Resource);
        if (r < 0) return;
        _landedKg += kg;
        if (r == m.ResWaterClean) _quietWaterIn += kg;
        for (int i = 0; i < m.StoreCount && kg > 0; i++)
        {
            if (m.SBuilding[i] != pad || m.SRes[i] != r) continue;
            double put = Math.Min(kg, Math.Max(0, m.SCap[i] - _level[i]));
            _level[i] += put; kg -= put;
        }
        if (kg > 0) PutInNet(m.SiteNet[site, r], kg);
    }

    /// <summary>What each of these new people brings with them (earth.json seat_brings): their first year's food.</summary>
    void LandSuppliesOf(int seats, int site)
    {
        if (seats > 0) foreach (var (item, count) in _e.SeatBrings) LandItem(item, count * seats, site);
    }

    /// <summary>A ship's crew come down its lander's stair. Crowded: its supplies ran out with no room for them (the forecast shows it).</summary>
    void LandCrew(int s, int site, double t, bool crowded)
    {
        if (crowded)
        {
            _shCrowdS[s] = t;
            _shCrowdNote[s] = $"{_siteAlive[site] + _shSeats[s]} crew on {BunksOn(site)} bunks";
        }
        _shState[s] = ShipDown; _shDownS[s] = t; _shWhy[s] = "";
        if (_shSeats[s] > 0) Note(LogKind.Landed, "", _shSeats[s]);
        LandSuppliesOf(_shSeats[s], site);
        if (_shSeats[s] > 0) AddColonists(_shSeats[s], site, _shX[s], _shY[s], t);
    }

    /// <summary>Room for k more colonists in every column (a landing, a birth).</summary>
    void GrowCrew(int k, int site, double t)
    {
        _name = Grow(_name, k, ""); _home = Grow(_home, k, site); _slot = Grow(_slot, k, 0); _alive = Grow(_alive, k, true);
        _nO2 = Grow(_nO2, k, 1.0); _nWater = Grow(_nWater, k, 1.0); _nFood = Grow(_nFood, k, 1.0); _nSleep = Grow(_nSleep, k, 1.0); _nWarm = Grow(_nWarm, k, 1.0);
        _cPhase = Grow(_cPhase, k, AtPlace); _cAt = Grow(_cAt, k, 0); _cGoal = Grow(_cGoal, k, 0); _cOut = Grow(_cOut, k, true);
        _cX0 = Grow(_cX0, k, 0.0); _cY0 = Grow(_cY0, k, 0.0); _cT0 = Grow(_cT0, k, 0.0); _cX1 = Grow(_cX1, k, 0.0); _cY1 = Grow(_cY1, k, 0.0); _cT1 = Grow(_cT1, k, 0.0);
        _cNext = Grow(_cNext, k, t); _cStay = Grow(_cStay, k, t); _cTicket = Grow(_cTicket, k, 0L); _cPick = Grow(_cPick, k, -1);
        _cJob = Grow(_cJob, k, JobNone); _cFor = Grow(_cFor, k, -1); _cCarry = Grow(_cCarry, k, 0.0); _cTask = Grow(_cTask, k, -1); _cMat = Grow(_cMat, k, -1);
        GrowOrders(k, t);
        _cVia = Grow(_cVia, k * ViaMax * 2, 0.0); _cViaN = Grow(_cViaN, k, (byte)0);
        GrowHomes(k);
    }

    /// <summary>New crew off a lander: permanent people from this moment (ARCHITECTURE section 6), born where they step down, outside and
    /// suited, who walk to their home's airlock. Homes: free built bunks first; a ship forced down on empty supplies crowds the base.</summary>
    void AddColonists(int k, int site, double x, double y, double t)
    {
        var m = M;
        var crew = m.Data.Crew;
        int n0 = _alive.Length;
        GrowCrew(k, site, t);
        for (int i = n0; i < n0 + k; i++)
        {
            int home = site;
            for (int s = 0; s < m.SiteId.Length; s++)
                if (m.SiteHome[s] >= 0 && _siteAlive[s] < m.SiteBeds[s]) { home = s; break; }
            int f = i % crew.FirstNames.Length, l = (i / crew.FirstNames.Length + i * 7) % crew.LastNames.Length;
            _name[i] = $"{crew.FirstNames[f]} {crew.LastNames[l]}";
            int slot = 0;
            for (int j = 0; j < i; j++) if (_home[j] == home) slot++;
            _home[i] = home; _slot[i] = slot; _siteAlive[home]++;
            int pad = m.SitePad[home] >= 0 ? m.SitePad[home] : m.SiteHome[home];
            _cAt[i] = pad; _cGoal[i] = m.SiteHome[home]; // their own bunk once beds are handed out below
            // a few steps apart at the foot of the lander's stair, then down the stair one by one and the walk to the pad: a real leg,
            // so they are seen crossing the ground (the pad is where every walk outside starts from)
            Stand(i, x + ((i - n0) % 3 - 1) * 1.2, y - _e.RampFootM - (i - n0) / 3 * 1.2, t);
            Leg(i, pad, t + (i - n0) * 2.0);
        }
        AssignBeds();
        for (int i = n0; i < n0 + k; i++) _cGoal[i] = HomeOf(i);
    }

    /// <summary>A deposit of that family or type is on the map: under a radar strip or surveyed on foot.</summary>
    bool Found(string family)
    {
        for (int k = 0; k < Scout.Deposits.Count; k++)
            if ((Scout.Deposits[k].Family == family || Scout.Deposits[k].Type == family) && (k < _depFound.Length && _depFound[k] || k < _depRadar.Length && _depRadar[k])) return true;
        return false;
    }

    void CheckGoals(double t)
    {
        var m = M;
        var goals = _e.Goals;
        int alive = 0;
        foreach (bool a in _alive) if (a) alive++;
        double sol = t / m.SolS;
        if (_goalState.Length < goals.Count) { _goalSol = Grow(_goalSol, goals.Count - _goalSol.Length, 0.0); _goalState = Grow(_goalState, goals.Count - _goalState.Length, GoalOpen); }   // data grew since the save
        for (int g = 0; g < goals.Count; g++)
        {
            if (_goalState[g] != GoalOpen) continue;
            var d = goals[g];
            bool met;
            if (d.Built != null)
                met = StandingOf(d.Built) >= d.Count;
            else if (d.Made != null) { int r = Array.IndexOf(m.ResId, d.Made); met = r >= 0 && _made[r] >= d.Kg; }
            else if (d.Found != null) met = Found(d.Found);
            else if (d.Sites > 0) met = SitesHome() >= d.Sites;
            else if (d.Born > 0) met = _bornN >= d.Born;
            else if (d.Fitted > 0) met = FittedCount() >= d.Fitted;
            else if (d.Soil > 0) met = BestSoil() >= d.Soil;
            else if (d.QuietSols > 0) met = Quiet().Sols >= d.QuietSols;
            else if (d.AliveThrough != null)
            {
                if (_dead > 0) { _goalState[g] = GoalMissed; _goalSol[g] = sol; continue; }
                double end = EventEndOf(d.AliveThrough);
                met = end >= 0 && t >= end;
            }
            else if (d.AliveAtSol > 0)
            {
                if (_dead > 0) { _goalState[g] = GoalMissed; _goalSol[g] = sol; continue; }
                met = sol >= d.AliveAtSol;
            }
            else met = d.CrewAtLeast > 0 && alive >= d.CrewAtLeast;
            if (!met) continue;
            _goalState[g] = GoalMet; _goalSol[g] = sol;
            Note(LogKind.Goal, d.Label, (int)d.Pays);
            PayIn(d.Pays); // into the account: the ledger's earned column
        }
    }

    // ---- the snapshot's Earth

    EarthSnap EarthSnapshot()
    {
        var m = M;
        var e = _e;
        double sol = _time / m.SolS;
        int alive = 0;
        var quiet = Quiet();
        foreach (bool a in _alive) if (a) alive++;
        var goals = new List<GoalSnap>(e.Goals.Count);
        for (int g = 0; g < e.Goals.Count; g++)
        {
            var d = e.Goals[g];
            var st = g < _goalState.Length ? (GoalState)_goalState[g] : GoalState.Open;
            double when = g < _goalSol.Length ? _goalSol[g] : 0;
            double have, need; string unit;
            if (d.Built != null)
            {
                have = StandingOf(d.Built); need = d.Count; unit = "";
            }
            else if (d.Made != null) { int r = Array.IndexOf(m.ResId, d.Made); have = r >= 0 ? _made[r] : 0; need = d.Kg; unit = "kg"; }
            else if (d.Found != null) { have = Found(d.Found) ? 1 : 0; need = 1; unit = "found"; }
            else if (d.Sites > 0) { have = SitesHome(); need = d.Sites; unit = "site"; }
            else if (d.Born > 0) { have = _bornN; need = d.Born; unit = "born"; }
            else if (d.Fitted > 0) { have = FittedCount(); need = d.Fitted; unit = "fitted"; }
            else if (d.Soil > 0) { have = Math.Round(BestSoil() * 100); need = Math.Round(d.Soil * 100); unit = "%"; }
            else if (d.QuietSols > 0) { have = Math.Min(quiet.Sols, d.QuietSols); need = d.QuietSols; unit = "quiet"; }
            else if (d.AliveThrough != null) { double end = Math.Max(0, Math.Ceiling(EventEndOf(d.AliveThrough) / m.SolS * 10) / 10); have = Math.Min(sol, end); need = end; unit = "sol"; }
            else if (d.AliveAtSol > 0) { have = Math.Min(sol, d.AliveAtSol); need = d.AliveAtSol; unit = "sol"; }
            else { have = alive; need = d.CrewAtLeast; unit = "crew"; }
            goals.Add(new GoalSnap(d.Id, d.Label, d.Pays, st, when, have, need, unit));
        }
        var ships = new List<ShipSnap>(_shState.Length);
        for (int s = 0; s < _shState.Length; s++)
        {
            var cargo = new List<CargoLineSnap>();
            for (int k = 0; k < _cgShip.Length; k++)
            {
                if (_cgShip[k] != s) continue;
                var it = e.Catalogue[_cgItem[k]];
                cargo.Add(new CargoLineSnap(_cgItem[k], it.Label, _cgCount[k], it.Kg * _cgCount[k], it.Resource));
            }
            if (_shSeats[s] > 0)
                foreach (var (item, count) in e.SeatBrings) { var it = e.Catalogue[item]; cargo.Add(new CargoLineSnap(item, it.Label, count * _shSeats[s], it.Kg * count * _shSeats[s], it.Resource)); }
            bool empty = _shState[s] == ShipDown && _shDownS[s] < 0; // a ship that never flew (nothing aboard)
            if (empty) continue;
            var state = (ShipState)_shState[s];
            double left = state == ShipState.Parked ? Math.Max(0, (e.OrbitSuppliesS - (_time - _shParkS[s])) / m.SolS) : 0;
            bool coming = state == ShipState.Flying && !_shCargoDown[s] && _shLandS[s] - _time <= e.ShipDescentS;
            var (x, y) = coming ? LandingSpotFor(s, 0) : (_shX[s], _shY[s]);
            ships.Add(new ShipSnap(s, e.Ships[_shWave[s]].Label, _shWindow[s], state, _shLandS[s] / m.SolS,
                _shParkS[s] >= 0 ? _shParkS[s] / m.SolS : -1, left, _shSeats[s], cargo, x, y, _shWhy[s])
            { CargoDown = _shCargoDown[s], ComingDown = coming, CrowdedSol = _shCrowdS[s] >= 0 ? _shCrowdS[s] / m.SolS : -1, LandWord = _shVerAt[s] >= 0 ? _shVerWhy[s] : "" });
        }
        var manifest = new List<ManifestLineSnap>(_manItem.Length);
        for (int i = 0; i < _manItem.Length; i++)
        {
            var it = e.Catalogue[_manItem[i]];
            manifest.Add(new ManifestLineSnap(_manItem[i], it.Label, _manCount[i], it.Price, it.Seat, it.Kg));
        }
        var depot = DepotSnapshot();
        var cat = e.CatalogueOrder.Select(id => { var it = e.Catalogue[id]; return new CatalogueSnap(id, it.Label, it.Price, it.Seat, it.Kg); }).ToList();
        return new EarthSnap
        {
            Unit = m.Data.Resources[e.MsResource].Unit, MsHeld = MsNow(), QuietSols = quiet.Sols, QuietFirst = quiet.First, CutOff = LinkDown, Goals = goals, Ships = ships, Manifest = manifest, Catalogue = cat,
            NextWindow = _window, LaunchSol = LaunchS(_window) / m.SolS, LaunchHeld = LaunchHeldByParked, Note = _earthNote,
            ManifestSeats = ManifestSeats, SeatFor = _seatFor, SeatOk = _seatOk, SeatWhy = _seatWhy,
            Depot = depot.Lines, Drops = depot.Drops, DepotNote = _dpNote, BunksFree = BunksFreeOn(0), DropSols = e.DepotDropS / m.SolS, DescentSols = e.DepotDescentS / m.SolS, ShipDescentSols = e.ShipDescentS / m.SolS,
        };
    }
}

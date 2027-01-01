using MarsColony.Data;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// SKELETON (30 Dec, thrown away after it is played). Solids are carried (data/carry.json). The stores of a net stay the books: a tray is a share
/// of what is in them, per building and solid, so no mass is ever made or lost here. An "in" tray lies in front of a machine that eats the solid and
/// it uses only that; an "out" tray holds what it made till somebody takes it away. What is in no tray and on no cart is loose: it lies at the
/// solid's own place (LoosePlace). PickCarry is the ONE place that decides who carries what.
/// </summary>
public sealed partial class Colony
{
    const byte JobCarry = 14;
    internal const byte HeldTray = 17, HeldJam = 18;

    // ---- state (saved, copied by Clone)
    string[] _trKey = Array.Empty<string>();      // "building|resource|i" (in) or "|o" (out)
    double[] _trKg = Array.Empty<double>();
    double[] _hKg = Array.Empty<double>();        // per colonist: kg on their cart
    int[] _hRes = Array.Empty<int>();
    string[] _hFrom = Array.Empty<string>(), _hTo = Array.Empty<string>();

    // hands on a load: where (building + 1, minus while they put it down, 0 nowhere) and till when
    [SaveMayLack] int[] _hdAt = Array.Empty<int>();
    [SaveMayLack] double[] _hdTill = Array.Empty<double>();
    [SaveMayLack] byte[] _hWhy = Array.Empty<byte>();   // why a far load goes on foot (NoRover), 0 it is near

    // ---- scratch, from the model
    [NotSaved] Model? _trModel;
    [NotSaved] int[] _trB = Array.Empty<int>(), _trN = Array.Empty<int>();
    [NotSaved] bool[] _trIn = Array.Empty<bool>();
    [NotSaved] double[] _trCap = Array.Empty<double>(), _trRate = Array.Empty<double>();
    [NotSaved] CarrySolid[] _trSolid = Array.Empty<CarrySolid>();
    [NotSaved] int[] _cInTray = Array.Empty<int>(), _cOutTray = Array.Empty<int>();   // per converter input / output: its tray, -1
    [NotSaved] CarrySolid?[] _solidOf = Array.Empty<CarrySolid?>();                   // per resource

    CarryDef CD => M.Data.Carry;

    void CopyCarry(Colony o)
    {
        _trKey = (string[])o._trKey.Clone(); _trKg = (double[])o._trKg.Clone(); _hKg = (double[])o._hKg.Clone(); _hRes = (int[])o._hRes.Clone();
        _hFrom = (string[])o._hFrom.Clone(); _hTo = (string[])o._hTo.Clone();
        _hdAt = (int[])o._hdAt.Clone(); _hdTill = (double[])o._hdTill.Clone(); _hWhy = (byte[])o._hWhy.Clone();
        _outH = (double[])o._outH.Clone(); _outPay = (double[])o._outPay.Clone(); _outPush = (bool[])o._outPush.Clone(); _outDay = o._outDay; _offTill = (double[])o._offTill.Clone(); _fell = (bool[])o._fell.Clone(); _ruin = (double[])o._ruin.Clone(); _fellAt = (bool[])o._fellAt.Clone(); CopySuits(o); CopyTrayHaul(o); CopyHoleRide(o);
    }

    void CarrySize()
    {
        int n = _alive.Length, had = _hKg.Length;
        if (had < n)
        {
            Array.Resize(ref _hKg, n); Array.Resize(ref _hRes, n); Array.Resize(ref _hFrom, n); Array.Resize(ref _hTo, n);
            Array.Resize(ref _outH, n); Array.Resize(ref _outPay, n); Array.Resize(ref _outPush, n);
            for (int i = had; i < n; i++) _hFrom[i] = _hTo[i] = "";
        }
        if (_offTill.Length < n) Array.Resize(ref _offTill, n);
        if (_hdAt.Length < n) { Array.Resize(ref _hdAt, n); Array.Resize(ref _hdTill, n); Array.Resize(ref _hWhy, n); }
        if (_fell.Length < n) { Array.Resize(ref _fell, n); Array.Resize(ref _ruin, n); Array.Resize(ref _fellAt, n); }
        if (ReferenceEquals(_trModel, M)) return;
        var m = M; _trModel = m;
        var was = new Dictionary<string, double>(StringComparer.Ordinal);
        for (int t = 0; t < _trKey.Length; t++) was[_trKey[t]] = _trKg[t];
        _solidOf = new CarrySolid?[m.ResId.Length];
        for (int r = 0; r < m.ResId.Length; r++) _solidOf[r] = CD.On && CD.Solids.TryGetValue(m.ResId[r], out var sd) ? sd : null;
        var key = new List<string>(); var tb = new List<int>(); var tn = new List<int>(); var tin = new List<bool>(); var cap = new List<double>(); var rate = new List<double>(); var sol = new List<CarrySolid>();
        var at = new Dictionary<string, int>(StringComparer.Ordinal);
        _cInTray = Enumerable.Repeat(-1, m.CInNet.Length).ToArray(); _cOutTray = Enumerable.Repeat(-1, m.COutNet.Length).ToArray();
        bool Solid(int b, int n) => n >= 0 && _solidOf[m.NetRes[n]] != null && !m.BField[b] && !m.BRide[b] && m.NetOwner[n] < 0;
        int Tray(int b, int n, bool isIn)
        {
            string k = m.BId[b] + "|" + m.ResId[m.NetRes[n]] + (isIn ? "|i" : "|o");
            if (at.TryGetValue(k, out int t)) return t;
            var s = _solidOf[m.NetRes[n]]!;
            at[k] = t = key.Count; key.Add(k); tb.Add(b); tn.Add(n); tin.Add(isIn); cap.Add(isIn ? s.TrayKg : s.OutKg); rate.Add(0); sol.Add(s);
            return t;
        }
        for (int c = 0; c < m.ConvCount; c++)
            for (int k = 0; k < m.CInCount[c]; k++)
                if (m.CName[c] != "Backfill" && m.CInStart[c] + k is var i && Solid(m.CBuilding[c], m.CInNet[i])) { _cInTray[i] = Tray(m.CBuilding[c], m.CInNet[i], true); rate[_cInTray[i]] += m.CInRate[i]; }
        for (int c = 0; c < m.ConvCount; c++)
            for (int k = 0; k < m.COutCount[c]; k++)
                if (m.COutStart[c] + k is var o && Solid(m.CBuilding[c], m.COutNet[o]))
                {
                    int b = m.CBuilding[c], on = m.COutNet[o];
                    bool own = at.TryGetValue(m.BId[b] + "|" + m.ResId[m.NetRes[on]] + "|i", out int mine);   // the crucible's steel drops into the lathe's own tray
                    _cOutTray[o] = own ? mine : Tray(b, on, false);
                    if (!own) rate[_cOutTray[o]] += m.COutRate[o];
                }
        _trKey = key.ToArray(); _trB = tb.ToArray(); _trN = tn.ToArray(); _trIn = tin.ToArray(); _trCap = cap.ToArray(); _trRate = rate.ToArray(); _trSolid = sol.ToArray();
        _trKg = new double[_trKey.Length];
        for (int t = 0; t < _trKey.Length; t++) _trKg[t] = was.GetValueOrDefault(_trKey[t]);
        // what was in a tray that is gone lies loose now
    }

    /// <summary>Before the wants: carts of people who are on something else now are put down, and nothing in trays that is not in the books.</summary>
    void PoseCarry()
    {
        CarrySize();
        var m = M;
        for (int i = 0; i < _hKg.Length; i++) if (_hKg[i] > 0 && (!_alive[i] || _cJob[i] != JobCarry)) _hKg[i] = 0;
        for (int t = 0; t < _trKey.Length; t++)
        {
            bool first = true;
            for (int q = 0; q < t && first; q++) first = _trN[q] != _trN[t];
            if (!first) continue;
            int n = _trN[t]; double sum = OnCarts(n), level = NetLevelNow(n);
            for (int q = t; q < _trKey.Length; q++) if (_trN[q] == n) sum += _trKg[q];
            double over = sum - level;
            if (over <= 1e-9) continue;
            foreach (bool isIn in new[] { false, true })
                for (int q = t; q < _trKey.Length && over > 0; q++)
                    if (_trN[q] == n && _trIn[q] == isIn) { double x = Math.Min(over, _trKg[q]); _trKg[q] -= x; over -= x; }
        }
    }

    double OnCarts(int n)
    {
        double s = 0;
        for (int i = 0; i < _hKg.Length; i++) if (_hKg[i] > 0 && _hRes[i] == M.NetRes[n] && M.SiteNet[_home[i], _hRes[i]] == n) s += _hKg[i];
        return s + OnRovers(n);
    }

    /// <summary>What lies in no tray and on no cart.</summary>
    double Loose(int n)
    {
        double s = NetLevelNow(n) - OnCarts(n);
        for (int t = 0; t < _trKey.Length; t++) if (_trN[t] == n) s -= _trKg[t];
        return Math.Max(0, s);
    }

    /// <summary>Where loose stuff lies: dirt and slag on a slag heap, else by the digger; the rest on the cargo pad.</summary>
    int LoosePlace(int n)
    {
        var m = M; int site = m.NetSite[n];
        string id = m.ResId[m.NetRes[n]];
        if (id is "slag" or "regolith" or "iron_sand")
            foreach (string kind in id == "slag" ? new[] { "slag_heap", "regolith_digger", "digger_own" } : new[] { "regolith_digger", "digger_own" })
                for (int b = 0; b < m.BuildingCount; b++) if (m.BKind[b] == kind && m.BSite[b] == site && m.BState[b] == LayoutEntry.Standing) return b;
        return m.SitePad[site];
    }

    /// <summary>The tray in which building b keeps what it makes of net n, -1.</summary>
    int OutTray(int b, int n) { for (int t = 0; t < _trKey.Length; t++) if (!_trIn[t] && _trB[t] == b && _trN[t] == n) return t; return -1; }

    double LiesAt(int b, int n) => (OutTray(b, n) is var t and >= 0 ? _trKg[t] : 0) + (LoosePlace(n) == b ? Loose(n) : 0);

    /// <summary>The tray in front of building b with net n in it, -1.</summary>
    int InTray(int b, int n) { for (int t = 0; t < _trKey.Length; t++) if (_trIn[t] && _trB[t] == b && _trN[t] == n) return t; return -1; }

    /// <summary>Material k is for an upgrade: a few kilos, which it may take out of the tray in front of a machine where nothing else has them, and only the whole load at once. The steel "here" on its tile is mostly that.
    /// Never dirt: bags against a wall take tonnes, and emptied the brick press's tray as fast as it was filled (everybody busy for sols, and nothing done).</summary>
    bool FromTrays(int k) => M.MCap[k] <= CD.CartKg && M.BDef[M.WBuilding[M.MWork[k]]].Fit != null && M.ResId[M.MRes[k]] != "regolith";

    /// <summary>Takes kg of n from where it lies at b (the tray first; into: or the one in front of it).</summary>
    void TakeAt(int b, int n, double kg, bool into = false)
    {
        if (into && OutTray(b, n) < 0 && InTray(b, n) is var f and >= 0) _trKg[f] = Math.Max(0, _trKg[f] - kg);
        else if (OutTray(b, n) is var t and >= 0) _trKg[t] = Math.Max(0, _trKg[t] - kg);
    }

    /// <summary>Where a building site's people fetch material k: a carried solid lies in some machine's tray or on the pad, whichever has a load of it.</summary>
    int Src(int k)
    {
        var m = M; int n = m.MNet[k];
        if (!CD.On || m.MIsKit[k] || n < 0 || m.MSource[k] < 0 || _solidOf.Length == 0 || _solidOf[m.MRes[k]] == null) return m.MSource[k];
        double load = Math.Min(m.MCrate[k], Math.Max(1, m.MCap[k] - _mHave[k]));
        int best = LoosePlace(n); double most = best >= 0 ? LiesAt(best, n) : 0;
        if (most >= load) return best;
        // nobody walks to a far machine for what one near the site makes too: they wait for that one
        int site = m.WBuilding[m.MWork[k]]; bool near = false;
        for (int t = 0; t < _trKey.Length && !near; t++) near = !_trIn[t] && _trN[t] == n && !_bOff[_trB[t]] && !FarHaul(_trB[t], site);
        for (int t = 0; t < _trKey.Length; t++)
            if (!_trIn[t] && _trN[t] == n && _trKg[t] > most + 1e-6 && !(near && FarHaul(_trB[t], site))) { most = _trKg[t]; best = _trB[t]; }
        if (most < load && FromTrays(k))
            for (int t = 0; t < _trKey.Length; t++)
                if (_trIn[t] && _trN[t] == n && _trKg[t] >= load) { most = _trKg[t]; best = _trB[t]; }
        return best >= 0 ? best : m.MSource[k];
    }

    double SrcKg(int k) => CD.On && !M.MIsKit[k] && M.MNet[k] >= 0 && _solidOf[M.MRes[k]] != null && Src(k) is var b and >= 0 ? LiesAt(b, M.MNet[k]) + (FromTrays(k) && OutTray(b, M.MNet[k]) < 0 && InTray(b, M.MNet[k]) is var f and >= 0 ? _trKg[f] : 0) : double.PositiveInfinity;

    /// <summary>How far converter c can run on what lies in its trays, and into them.</summary>
    double TrayWant(int c, double dt, out byte held, out int net)
    {
        var m = M; held = HeldNone; net = -1;
        for (int k = 0; k < m.CInCount[c]; k++)
            if (_cInTray[m.CInStart[c] + k] is var t and >= 0 && _trKg[t] < m.CInRate[m.CInStart[c] + k] * dt) { held = HeldTray; net = _trN[t]; return 0; }
        if (CD.Jams)
            for (int k = 0; k < m.COutCount[c]; k++)
                if (_cOutTray[m.COutStart[c] + k] is var t and >= 0 && !_trIn[t] && !_trSolid[t].TipBack && _trCap[t] - _trKg[t] < m.COutRate[m.COutStart[c] + k] * dt) { held = HeldJam; net = _trN[t]; return 0; }
        return 1;
    }

    /// <summary>After the solve: what converter c ate comes out of its tray, what it made drops into one.</summary>
    void TrayRun(int c, double run, double dt)
    {
        var m = M;
        for (int k = 0; k < m.CInCount[c]; k++) if (_cInTray[m.CInStart[c] + k] is var t and >= 0) _trKg[t] = Math.Max(0, _trKg[t] - run * m.CInRate[m.CInStart[c] + k] * dt);
        for (int k = 0; k < m.COutCount[c]; k++) if (_cOutTray[m.COutStart[c] + k] is var t and >= 0) _trKg[t] = Math.Min(Math.Max(_trCap[t], _trKg[t]), _trKg[t] + run * m.COutRate[m.COutStart[c] + k] * dt);
    }

    bool Laden(int i) => _cCarry[i] > 0 || i < _hKg.Length && _hKg[i] > 0;
    double CartKg(int i) => i < _hKg.Length ? _hKg[i] : 0;
    int B(string id) => id.Length == 0 ? -1 : Array.IndexOf(M.BId, id);

    // ---- who carries what

    const int CarryLife = 0, CarryFeed = 1, CarryClear = 2, CarryJam = 3;

    /// <summary>The next load for colonist i of this rank: life support, then feeding machines, then clearing away (building sites come between the first two: PickJob). A tray nearly full (CarryJam) goes ahead of the sites, for whoever looks for work next.
    /// Only full loads, unless the machine is about to run dry. Returns the job, and notes from where to where.</summary>
    (byte Job, int For) PickCarry(int i, int rank)
    {
        if (!CD.On || _trKey.Length == 0 || FlareHold) return (JobNone, -1);
        var m = M; int site = _home[i];
        double best = double.MaxValue; int bFrom = -1, bTo = -1, bRes = -1; byte why = 0;
        for (int t = 0; t < _trKey.Length; t++)
        {
            int n = _trN[t], b = _trB[t], r = m.NetRes[n]; var s = _trSolid[t];
            if (m.BSite[b] != site || rank >= CarryClear == _trIn[t] || Holed(b) || m.BState[b] != LayoutEntry.Standing || SpentFor(i, JobCarry, b)) continue;
            double load = Math.Min(CD.CartKg, s.LoadKg);
            if (rank >= CarryClear)
            {
                // a tray four fifths full, of something nobody comes for: off to the heap or the pad
                int to = LoosePlace(n);
                if (!CD.Jams || to < 0 || to == b || _trKg[t] < (rank == CarryJam ? CD.ClearSoon : CD.ClearFree) * _trCap[t] || m.ResId[r] is "ice" or "regolith" or "iron_sand" || Coming(b, r, false) > 0 || SpentFor(i, JobCarry, to)) continue;
                double full = 1 - _trKg[t] / _trCap[t];
                byte foot = 0;
                if (FarHaul(b, to) && (rank != CarryJam || (foot = NoRover(site, true)) == 0)) continue;   // a far heap: the rover takes it (TrayHaul.cs Empties); on foot only before the machine jams
                if (full < best) { best = full; bFrom = b; bTo = to; bRes = r; why = foot; }
                continue;
            }
            bool life = m.ResId[r] == "ice" && CleanWaterKg() < CD.IceUrgentSols * AliveCount * m.CrewWater * m.SolS;
            if (_bOff[b]) continue;
            double here = _trKg[t] + Coming(b, r, true), room = _trCap[t] - here;
            // a machine with an empty tray stands still: its first load goes ahead of the building sites, the rest wait their turn
            if ((life || CD.EmptyFirst && here < 1) != (rank == CarryLife)) continue;
            bool urgent = RunsDry(t, here);   // a shop that could eat its whole tray in six hours was always "about to run dry": ten kilos of steel a walk
            if (room < load && !urgent) continue;
            double least = urgent ? LeastLoad(r, load) : load;
            int from = SourceOf(n, b, least);
            if (from < 0 || SpentFor(i, JobCarry, from)) continue;
            byte walks = 0;
            if (FarHaul(from, b) && (walks = OnFoot(site, r)) == 0) continue;   // far: that is the rover's, however empty the tray is
            double empty = here / _trCap[t];
            if (empty < best) { best = empty; bFrom = from; bTo = b; bRes = r; why = walks; }
        }
        if (bFrom < 0) return (JobNone, -1);
        _hFrom[i] = m.BId[bFrom]; _hTo[i] = m.BId[bTo]; _hRes[i] = bRes; _hKg[i] = 0; _hWhy[i] = why;
        return (JobCarry, bTo);
    }

    /// <summary>The machine behind tray t is about to run dry.</summary>
    bool RunsDry(int t, double here) => here < Math.Min(_trRate[t] * CD.UrgentH * 3600, (M.ResId[M.NetRes[_trN[t]]] == "ice" ? 1 : CD.UrgentShare) * _trCap[t]);

    /// <summary>The smallest load worth the walk for a machine about to run dry.</summary>
    double LeastLoad(int r, double load) => M.ResId[r] == "ice" && CleanWaterKg() < CD.IceDireSols * AliveCount * M.CrewWater * M.SolS ? Math.Min(CD.ArmKg, load) : load * CD.PartLoad;

    /// <summary>What is on its way to building b (or, with into false, how many are on their way to fetch from it), of resource r.</summary>
    double Coming(int b, int r, bool into)
    {
        double s = 0;
        for (int i = 0; i < _hKg.Length; i++)
            if (_alive[i] && _cJob[i] == JobCarry && _hRes[i] == r && (into ? _hTo[i] : _hKg[i] > 0 ? "" : _hFrom[i]) == M.BId[b]) s += into ? Math.Max(_hKg[i], Math.Min(CD.CartKg, _solidOf[r]!.LoadKg)) : 1;
        return s + RoverComing(b, r, into);
    }

    /// <summary>Where a load of n for building b lies: the place that has most of it, past what others are on their way for. -1: nowhere has least kg.</summary>
    int SourceOf(int n, int b, double least)
    {
        int from = -1, r = M.NetRes[n]; double most = least - 1e-6;
        void Try(int at)
        {
            if (at < 0 || at == b) return;
            double kg = LiesAt(at, n) - Coming(at, r, false) * Math.Min(CD.CartKg, _solidOf[r]!.LoadKg);
            if (kg > most) { most = kg; from = at; }
        }
        Try(LoosePlace(n));
        for (int t = 0; t < _trKey.Length; t++) if (!_trIn[t] && _trN[t] == n) Try(_trB[t]);
        return from;
    }

    /// <summary>Colonist i's hands are on a load of kg here, picking it up or putting it down (Laden): true, and they look again when that is done. False: it is done.
    /// Walking off (Leg) forgets it.</summary>
    bool Hands(int i, double kg, double t)
    {
        int at = Laden(i) ? -_cAt[i] - 1 : _cAt[i] + 1;
        if (_hdAt[i] != at) { _hdAt[i] = at; _hdTill[i] = t + CD.HandsS(kg); }
        if (t >= _hdTill[i] - 1e-6) return false;
        _cNext[i] = _hdTill[i];
        return true;
    }
    bool HandsDone(int i) => _hdAt[i] == _cAt[i] + 1 && _time >= _hdTill[i] - 1e-6;
    /// <summary>1 picking a load up, 2 putting it down, 0 neither.</summary>
    byte HandsOn(int i) => i < _hdAt.Length && _hdAt[i] != 0 && _cPhase[i] == AtPlace && _time < _hdTill[i] && _cJob[i] is JobHaul or JobCarry or JobSpares ? (byte)(_hdAt[i] > 0 ? 1 : 2) : (byte)0;

    /// <summary>The carrier's own step where they stand (Walk.cs Think): load the cart, or tip it. True: they stay where they are till _cNext.</summary>
    bool CarryStep(int i, double t, double tEnd)
    {
        if (_cPhase[i] != AtPlace) return false;
        var m = M; int from = B(_hFrom[i]), to = B(_hTo[i]);
        void Done() { _hKg[i] = 0; _cJob[i] = JobNone; _cFor[i] = -1; _hFrom[i] = _hTo[i] = ""; }
        if (to < 0 || from < 0) { Done(); return false; }
        int r = _hRes[i], n = m.SiteNet[_home[i], r];
        if (_hKg[i] <= 0 && _cAt[i] == from && _cOut[i] == StandsOut(i, from))
        {
            if (NoAirToCarry(i, from, to)) { _suLow[i] = true; Done(); return false; }
            double lies = LiesAt(from, n);
            int tray = -1;
            for (int q = 0; q < _trKey.Length; q++) if (_trIn[q] && _trB[q] == to && _trN[q] == n) tray = q;
            double kg = Math.Min(CD.CartKg, tray >= 0 ? Math.Min(lies, Math.Max(0, _trCap[tray] - _trKg[tray])) : lies);
            if (kg < Math.Min(5, _solidOf[r]!.LoadKg)) { Done(); return false; }
            if (Hands(i, kg, t)) return true;
            TakeAt(from, n, kg);
            _hKg[i] = kg; _hdAt[i] = 0;
            return false;   // and off with it
        }
        if (_hKg[i] > 0 && _cAt[i] == to && _cOut[i] == StandsOut(i, to))
        {
            if (Hands(i, _hKg[i], t)) return true;
            _hdAt[i] = 0;
            for (int q = 0; q < _trKey.Length; q++) if (_trIn[q] && _trB[q] == to && _trN[q] == n) { _trKg[q] += _hKg[i]; break; }   // no tray there: it lies loose from now on
            Done();
        }
        return false;
    }

    /// <summary>Does colonist i do what they came for at building b from outside? Everything in the open, a hull patch, and goods: a machine room has an outside hatch
    /// by its trays (Model.cs Hatch), so nobody wheels steel through the airlock and the living rooms. From one room to another they stay indoors.</summary>
    bool StandsOut(int i, int b)
    {
        var m = M;
        if (!m.BIndoor[b] || _cJob[i] == JobPatch) return true;
        if (!CD.On || Array.IndexOf(_trB, b) < 0 || m.Hatch(b) == null) return false;
        if (_cJob[i] == JobCarry) return B(_hFrom[i]) is var f && B(_hTo[i]) is var g && (f < 0 || g < 0 || !m.BIndoor[f] || !m.BIndoor[g]);
        return _cJob[i] == JobHaul && _cMat[i] is var k and >= 0 && b == Src(k) && b != m.WBuilding[m.MWork[k]] && !m.BIndoor[m.WBuilding[m.MWork[k]]];
    }

    int CarryGoal(int i) => B(_hKg[i] > 0 ? _hTo[i] : _hFrom[i]) is var g and >= 0 ? g : HomeOf(i);

    /// <summary>How much slower somebody with a load walks: the most on fresh ground, hardly at all on a worn path (trodden: Roads.cs, 1 on fresh ground).</summary>
    double LoadedWalk(int i, double trodden)
    {
        if (!CD.On || !Laden(i)) return 1;
        double worn = Math.Clamp((1 / Math.Max(0.1, trodden) - 1) / Math.Max(0.01, VR.Need("walk_road_gain")), 0, 1);
        return CD.SlowFresh + (CD.SlowWorn - CD.SlowFresh) * worn;
    }

    // ---- hours outside

    double[] _outH = Array.Empty<double>(), _outPay = Array.Empty<double>();   // hours out since they got up; how tired they are, 0 to 1
    /// <summary>Worn out: inside until rested.</summary>
    bool[] _outPush = Array.Empty<bool>();
    int _outDay = int.MinValue;

    bool HasShower(int i) { for (int u = 0; u < M.UBuilding.Length; u++) if (M.UServes[u] == Model.UseWash && M.BSite[M.UBuilding[u]] == _home[i]) return true; return false; }
    /// <summary>A bunk in the base's main hab is a landing bunk: only one in a real home counts.</summary>
    bool OwnBed(int i) => _bed[i] >= 0 && !M.BKind[_bed[i]].StartsWith("base_", StringComparison.Ordinal);

    /// <summary>Worn out: they stay in until they have slept it off (data/carry.json outside worn_out, back_out).</summary>
    bool Spent(int i) => i < _outPush.Length && (_outPush[i] || CD.Out("dry_in_at") > 0 && _nWater[i] < CD.Out("dry_in_at") && NetLevelNow(M.SiteNet[_home[i], M.ResWaterClean]) < 2 * CD.Out("suit_keep_kg"));

    /// <summary>With nothing to do, somebody goes and looks at a machine outside: once a day at most, and rested. A suit hour costs them rest, and idle hands should not come home tired.</summary>
    bool LooksRound(int i) => i >= _outH.Length || _outH[i] < CD.Out("look_round_h") && TiredOf(i) < CD.Out("look_round_tired");

    /// <summary>They are worn out, and this work is out there.</summary>
    bool SpentFor(int i, byte job, int b) => Spent(i) && (job is JobBuild or JobHaul || b < 0 || !M.BIndoor[b]);

    /// <summary>How tired somebody has to be to stay in: a limit of their own each, so one lies down while the others go on, not all four on sol 3 (SKELETON 18f).</summary>
    double WornAt(int i) => CD.Out("worn_out") - CD.Out("worn_out_spread") * (i * 0.618034 % 1);

    void OutsideTick(double dtAll)
    {
        SuitsSize(); RoverTanks(dtAll);
        for (int i = 0; i < _alive.Length; i++) if (_alive[i]) SuitTick(i, dtAll);
        if (CD.Outside.Count == 0) return;
        CarrySize();
        int day = (int)Math.Floor(_time / M.SolS + (M.Data.Law("start_hour") - _sleepTo) / 24);
        if (day != _outDay)
        {
            _outDay = day;
            for (int i = 0; i < _outH.Length; i++)
            {
                _outH[i] = 0;
            }
            MoveToRealBeds();
        }
        double tire = CD.Out("tire_per_h") * (Known("node:suits") ? CD.Study("suits_tire") : 1) / 3600;
        double tire0 = tire;
        for (int i = 0; i < _alive.Length; i++)
            if (_alive[i] && _cOut[i])
            {
                double ride = _cPhase[i] == Riding ? RideLoad(i) : 1, dt = dtAll * ride;   // aboard a rover it is a fraction of it
                int siteOf = _home[i];
                tire = tire0 * SiteFactor(siteOf, "tire") * (1 + CD.Out("storm_tire_more") * StormDeep) * (1 + SU("worn_tire_more") * SuitWorse(i)) * (_outH[i] > CD.Out("long_day_h") ? CD.Out("long_day_tire") : 1);   // what is past a normal day costs double, and shows the next morning
                _outH[i] += dt / 3600;
                _outPay[i] = Math.Min(1, _outPay[i] + tire * dt);
                double boil = CD.Out("suit_water_kg_h") * SiteFactor(siteOf, "suit_water") * dt / 3600; int tank = M.SiteNet[siteOf, M.ResWaterClean];
                if (boil > 0 && tank >= 0 && NetLevelNow(tank) > boil * 2 + CD.Out("suit_keep_kg")) { TakeFromNet(tank, boil); _vented[Array.IndexOf(M.VentLabels, "airlock")] += boil; }
                else if (boil > 0) { _nWater[i] = Math.Max(0, _nWater[i] - CD.Out("dry_sweat_per_h") * dt / 3600); _outPay[i] = Math.Min(1, _outPay[i] + tire * dt); }   // a dry suit is a hot one: they sweat, and tire twice as fast   // a suit cools by boiling water off
                Collapse(i, dt);
                if (_outPay[i] >= WornAt(i)) _outPush[i] = true;   // everybody has a limit of their own, so four who landed together do not all drop on the same day
            }
            else if (_alive[i] && RestShare(i) is > 0 and var share)
            {
                _outPay[i] = Math.Max(0, _outPay[i] - share * RestPerH(i) * dtAll / 3600);
                if (_fell[i]) { if (_outPay[i] < CD.Out("fell_up_at")) _fell[i] = _outPush[i] = false; continue; }   // they stay down till they are properly rested; one night is not enough
                _ruin[i] = Math.Max(0, _ruin[i] - share * CD.Out("ruin_heal_night") / CD.Out("sleep_h") * dtAll / 3600);
                if (_outPay[i] < Math.Min(CD.Out("back_out"), WornAt(i) - CD.Out("back_gap"))) _outPush[i] = false;
            }
        for (int i = 0; i < _offTill.Length; i++) if (_offTill[i] > 0 && _time >= _offTill[i]) _offTill[i] = 0;
    }

    /// <summary>The sim time till which somebody has the day off (the player's word), 0 for none.</summary>
    [SaveMayLack] double[] _offTill = Array.Empty<double>();
    bool DayOff(int i) => i < _offTill.Length && _offTill[i] > 0;
    /// <summary>Not at work today: a bad day, or a day off the player gave them.</summary>
    bool OffWork(int i) => BadDay(i) || DayOff(i);

    // Rest (Ivo, 31 Dec 2026: "a bunk bed and tight quarters should give back enough to work 8 hours or so. It should still be deadly"). A night on a bunk undoes
    // eight hours outside, for as long as you like; their own bed and a shower about ten. More than that and they go down day by day: slow, grumpy, and at 1 they
    // collapse: whatever they were at is dropped and they are off to bed. Only the player's own word sends somebody in that state out again; ruin_h of such hours kill.
    /// <summary>They have collapsed, and have not slept it off yet.</summary>
    [SaveMayLack] bool[] _fell = Array.Empty<bool>();
    /// <summary>How far such hours have brought them, 1 is death.</summary>
    [SaveMayLack] double[] _ruin = Array.Empty<double>();
    /// <summary>It has happened already and they are at 1 still: sent out again they go, and it takes them down only once.</summary>
    [SaveMayLack] bool[] _fellAt = Array.Empty<bool>();

    void Collapse(int i, double dt)
    {
        if (_fell[i] && Ordered(i))
        {
            _ruin[i] += dt / 3600 / CD.Out("ruin_h");
            if (_ruin[i] >= 1) { int s = _home[i]; _alive[i] = false; _dead++; _siteAlive[s]--; Fall(i, _time); RecordDeath(i, s, _time); return; }
        }
        if (_outPay[i] < 1) { _fellAt[i] = false; return; }
        if (_fellAt[i] || _cPhase[i] == Riding) return;
        _fellAt[i] = _fell[i] = _outPush[i] = true;
        Note(LogKind.Collapsed, _name[i], i + 1);
        CrewOrderTaken(new StopOrder(i));
    }

    /// <summary>Tired enough that they lie down when nobody wants them, by day too.</summary>
    bool Weary(int i) => i < _outPay.Length && CD.Outside.Count > 0 && !Child(i) && _outPay[i] > CD.Out("lie_down_at");

    /// <summary>What an hour in bed takes off: a whole night (sleep_h) is sleep_gives, sleep_bed more in a bed of their own, sleep_wash more with a shower, and what the small things in the room add.</summary>
    double RestPerH(int i) => (CD.Out("sleep_gives") + (OwnBed(i) ? CD.Out("sleep_bed") : 0) + (HasShower(i) ? CD.Out("sleep_wash") : 0) + RoomThing(_bed[i], "sleep")) / CD.Out("sleep_h") * (ColdBed(i) ? CD.Out("cold_bed_share") : 1);
    /// <summary>Their room is too cold to sleep well in.</summary>
    bool ColdBed(int i) => HomeOf(i) is var h && h >= 0 && M.BVolume[h] is var v && v >= 0 && _volT[v] < 273.15 + CD.Out("cold_bed_c");

    /// <summary>Any rest counts, hour by hour: in bed all of it, on a day off or sent inside to rest most, an idle hour or a meal some. A bench indoors neither tires nor rests.</summary>
    double RestShare(int i)
    {
        if (_cOut[i] || _cPhase[i] is Riding or InLock || AtBench(i)) return 0;
        if (_cPhase[i] == AtPlace && _cAt[i] == HomeOf(i) && (NightFor(i, _time) || _cNap[i])) return 1;
        if (_cJob[i] == JobRest && _cPhase[i] == AtPlace && _cAt[i] == HomeOf(i)) return 1;   // on their bunk by day
        if (OffWork(i) || _cJob[i] == JobRest) return CD.Out("rest_off");
        return _cJob[i] is JobNone or JobEat or JobUse ? CD.Out("rest_idle") : 0;
    }

    /// <summary>The player gives somebody the rest of the day off, till they get up next. Given in the evening or at night it is the whole of the next day.</summary>
    void DayOffTaken(int i, bool on)
    {
        CarrySize();
        if (i < 0 || i >= _alive.Length || !_alive[i]) return;
        if (!on) { _offTill[i] = 0; _cNext[i] = Math.Min(_cNext[i], _time); return; }
        double hour = LocalHour, toUp = ((_sleepTo - hour) % 24 + 24) % 24;
        if (hour >= _sleepFrom - 3 || hour < _sleepTo) toUp += 24;
        CrewOrderTaken(new StopOrder(i));
        _offTill[i] = _time + toUp / 24 * M.SolS;
    }

    /// <summary>How rested somebody is, the one number shown: 1 fresh, 0 worn out. The worse of what suits took out of them and of sleep they lack.</summary>
    double RestedOf(int i) => Math.Min(1 - (i < _outPay.Length ? _outPay[i] : 0), _nSleep[i] >= _slowBelow ? 1 : 0.5 * _nSleep[i] / Math.Max(0.01, _slowBelow));

    /// <summary>Whoever sleeps in the main hab moves to a free bunk in a real home, once a sol, as they get up.</summary>
    void MoveToRealBeds()
    {
        var m = M;
        for (int i = 0; i < _alive.Length; i++)
        {
            if (!_alive[i] || _bed[i] < 0 || OwnBed(i)) continue;
            for (int k = m.SitePlaceStart[_home[i]]; k < m.SitePlaceStart[_home[i] + 1]; k++)
            {
                int p = m.SitePlaceList[k], h = m.PBuilding[p];
                if (m.BKind[h].StartsWith("base_", StringComparison.Ordinal) || SwitchedOff(h) || Holed(h) || m.PVolume[p] is var v && v >= 0 && _volT[v] < 288) continue;
                int seats = (int)Math.Round(m.PSeats[p]), slot = 0;
                while (slot < seats && Enumerable.Range(0, _alive.Length).Any(j => _alive[j] && _bed[j] == h && _bedSlot[j] == slot)) slot++;
                if (slot >= seats) continue;
                _bed[i] = h; _bedSlot[i] = slot;
                break;
            }
        }
    }

    /// <summary>How tired they are past the point where it shows, 0 to 1.</summary>
    double TiredPast(int i) => i < _outPay.Length && CD.Outside.Count > 0 ? Math.Clamp((_outPay[i] - CD.Out("slow_from")) / Math.Max(0.01, 1 - CD.Out("slow_from")), 0, 1) : 0;
    double TiredOf(int i) => i < _outPay.Length ? _outPay[i] : 0;
    /// <summary>How deep the storm is now, 0 to 1.</summary>
    double StormDeep { get { double f = 0; for (int k = 0; k < _stStartS.Length; k++) f = Math.Max(f, StormDepth(k, _time)); return f; } }
    double PaySpeed(int i) => 1 - CD.Out("slow_most") * TiredPast(i);
    double PayMood(int i) => i < _outPay.Length && CD.Outside.Count > 0 ? -CD.Out("mood_most") * Math.Clamp((_outPay[i] - CD.Out("mood_from")) / Math.Max(0.01, 1 - CD.Out("mood_from")), 0, 1) : 0;

    void PushTaken(PushOrder o) { }

    // ---- the picture

    IReadOnlyList<TraySnap> TraysOf(int b)
    {
        if (!ReferenceEquals(_trModel, M)) CarrySize();
        List<TraySnap>? l = null;
        for (int t = 0; t < _trKey.Length; t++)
            if (_trB[t] == b) (l ??= new()).Add(new TraySnap(M.ResId[M.NetRes[_trN[t]]], _trSolid[t].Word, _trIn[t], _trKg[t], _trCap[t], (int)(Coming(b, M.NetRes[_trN[t]], _trIn[t]) is var x && _trIn[t] ? x : 0)) { LeastKg = LeastLoad(M.NetRes[_trN[t]], Math.Min(CD.CartKg, _trSolid[t].LoadKg)) });
        for (int r = 0; r < _solidOf.Length; r++)
            if (_solidOf[r] is { } s && M.SiteNet[M.BSite[b], r] is var n && n >= 0 && LoosePlace(n) == b && Loose(n) is > 0.5 and var kg) (l ??= new()).Add(new TraySnap(M.ResId[r], s.Word, false, kg, 0, 0) { Loose = true });
        return (IReadOnlyList<TraySnap>?)l ?? Array.Empty<TraySnap>();
    }
}

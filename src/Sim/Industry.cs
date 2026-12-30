using MarsColony.Data;

namespace MarsColony.Sim;

/// <summary>
/// Plants (the Mars resource chain): converters with an operate seat run only as far as crew sit at it. Nothing here cuts: the crew at the
/// seat is a fact of the state, like a worn part, and it sets how hard the converter wants to run; the solver then fills its inputs by band.
/// Each converter also keeps why it wanted less than full (held): its output store full, no store to put it in, at its target, worn,
/// switched off, or no crew at the seat. The why card reads it.
/// </summary>
public sealed partial class Colony
{
    /// <summary>Why a converter wanted less than full this tick (the term that held it lowest).</summary>
    internal const byte HeldNone = 0, HeldOff = 1, HeldNoStore = 2, HeldFull = 3, HeldTarget = 4, HeldWorn = 5, HeldCrew = 6, HeldDugOut = 7, HeldDark = 8, HeldSunlit = 9, HeldUse = 12, HeldFrozen = 13, HeldKept = 16;

    // ---- the last tick's picture (saved with the question and answer)
    byte[] _cHeld = Array.Empty<byte>();   // per converter: HeldNone..HeldSunlit
    int[] _cHeldNet = Array.Empty<int>();  // per converter: the net a store reason names, -1 if none

    // ---- scratch
    [NotSaved] int[] _oAt = Array.Empty<int>(), _oCrew = Array.Empty<int>(), _oRelief = Array.Empty<int>(); // _oRelief: with two shifts, those on duty there for handover_min. The others per operate seat, this tick: crew at it, crew at it or on the way
    [NotSaved] double[] _oSpeed = Array.Empty<double>(); // per operate seat: the crew at it by how fast they work (Rest.cs)
    [NotSaved] bool[] _oLab = Array.Empty<bool>(); // per operate seat: a lab bench, where mood counts too (People.cs)
    [NotSaved] double[] _cFree = Array.Empty<double>();                    // per converter: its want before the crew at its seat (0 = nothing to do)

    void IndustryScratch(Model m)
    {
        LeisureScratch(m);
        StaffScratch(m);
        _oAt = new int[m.OBuilding.Length]; _oCrew = new int[m.OBuilding.Length]; _oSpeed = new double[m.OBuilding.Length]; _oRelief = new int[m.OBuilding.Length];
        _cFree = new double[m.ConvCount];
        _oLab = new bool[m.OBuilding.Length];
        foreach (int c in m.LabBench) if (m.BOperate[m.CBuilding[c]] is var o && o >= 0) _oLab[o] = true;
        if (_cHeld.Length != m.ConvCount) { _cHeld = new byte[m.ConvCount]; _cHeldNet = new int[m.ConvCount]; Array.Fill(_cHeldNet, -1); }
    }

    /// <summary>Who sits at each operate seat this tick, and who is on their way to one, from the colonists' own state.</summary>
    void CountOperators()
    {
        var m = M;
        if (m.OBuilding.Length == 0 && m.UBuilding.Length == 0) return;
        Array.Clear(_oAt); Array.Clear(_oCrew); Array.Clear(_oSpeed); Array.Clear(_oRelief); Array.Clear(_uAt); Array.Clear(_uCrew);
        for (int i = 0; i < _alive.Length; i++)
        {
            if (!_alive[i] || _cJob[i] is not (JobOperate or JobUse)) continue;
            int f = _cFor[i];
            if (_cJob[i] == JobUse)
            {
                if (f < 0 || m.BUse[f] is not (var u and >= 0)) continue;
                _uCrew[u]++;
                if (_cPhase[i] == AtPlace && _cAt[i] == f && !_cOut[i]) _uAt[u]++;
                continue;
            }
            int o = f >= 0 ? m.BOperate[f] : -1;
            if (o < 0) continue;
            _oCrew[o]++;
            if (_cPhase[i] == AtPlace && _cAt[i] == f && _cOut[i] == !m.BIndoor[f]) { if (_oNight[o] > 0 && _time - _cT1[i] >= _handoverS && !ShiftDone(i, _time)) _oRelief[o]++; _oAt[o]++; _oSpeed[o] += (_oLab[o] ? SpiritSpeed(i) : WorkSpeed(i)) * PaceAt(f); }
        }
    }

    /// <summary>A plant has work for its crew: one of its converters wants to run (before the crew) and has something in every input.</summary>
    bool PlantReady(int o, bool there = false)
    {
        var m = M;
        if (_bOff[m.OBuilding[o]] || Holed(m.OBuilding[o])) return false;
        return LookedAfter(o) && !RunsAlone(o) || PlantHasWork(o, there);
    }

    /// <summary>One of its converters wants to run (before the crew) and has something in every input. What only trickles in (kept steel over its mark, scrap: Model.ResBatchS) waits till it is worth the walk: nobody is sent for that, and whoever works it off goes when next to nothing is left.</summary>
    /// <param name="only">Only what makes this net's item counts; -1: anything it does.</param>
    bool PlantHasWork(int o, bool there = true, int only = -1)
    {
        var m = M;
        int band = PlantBand(o);
        for (int c = m.OConvStart[o]; c < m.OConvEnd[o]; c++)
        {
            if (_cFree[c] <= 0 || M.COperate[c] != o || only >= 0 && !Makes(c, only)) continue;
            if (Fed(o, c, band, there)) return true;
        }
        return false;
    }

    /// <summary>Converter c of seat o has something in every input but power.</summary>
    bool Fed(int o, int c, int band, bool there)
    {
        var m = M;
        for (int k = 0; k < m.CInCount[c]; k++)
        {
            int i = m.CInStart[c] + k, n = m.CInNet[i];
            if (n < 0 || m.NetRes[n] == m.ResPower) continue;
            double floor = KeptForCrewKg(n, band); // under its band's floor it is not theirs to take
            if (_netLevel[n] <= floor + KitEps) return false;
            if (m.ResBatchS[m.NetRes[n]] > 0 && _netLevel[n] - (KeptBack(c, n) is var back && !double.IsNaN(back) && DrainHolds(c, n) ? back : 0) < m.CInRate[i] * m.ResBatchS[m.NetRes[n]] * (there ? LastOfBatch : 1)) return false;
        }
        return true;
    }

    /// <summary>Converter c puts something into net n.</summary>
    bool Makes(int c, int n)
    {
        for (int x = M.COutStart[c]; x < M.COutStart[c] + M.COutCount[c]; x++) if (M.COutNet[x] == n) return true;
        return false;
    }

    const int VisitBand = 1;
    const double LastOfBatch = 0.05;

    /// <summary>The operate seat a waking colonist takes: the lowest band first (a bumped plant goes first), then the plant with the
    /// fewest crew for its seats, the one they sit at already on a tie. -1 if none has work and a free seat.</summary>
    int PickPlant(int i, int ownO, int bandAbove, int mask)
    {
        var m = M;
        int site = _home[i];
        int best = -1, bestBand = bandAbove; double bestFill = double.MaxValue;
        for (int k = m.SiteOpStart[site]; k < m.SiteOpStart[site + 1]; k++)
        {
            int o = m.SiteOpList[k];
            int crew = _oCrew[o] - (o == ownO ? 1 : 0);
            if ((mask & 1 << m.OWork[o]) == 0 || crew >= m.OSeats[o] || !PlantReady(o, o == ownO) || NoPower(o) || StoppedOff(i, JobOperate, m.OBuilding[o])) continue;
            if (_oStaff[o] >= 0 || Relieved(i, o)) continue; // the player set its number: its people are posted to it (Staff.cs)
            int band = PlantBand(o);
            if (HeldOutside(m.OBuilding[o], band) || HeldCold(m.OBuilding[o], band)) continue;
            if (RunsAlone(o))
            {
                if (!VisitCalls(o, o == ownO)) continue;
                band = Math.Min(band, VisitBand); // twenty minutes that keep a machine going for hours: before a long job, never before life support
            }
            else if (LookedAfter(o) && !CareCalls(o, o == ownO)) band = m.Bands; // well looked after: only for hands with nothing else to do
            double fill = (double)crew / m.OSeats[o];
            if (band > bestBand) continue;
            if (band == bestBand && (fill > bestFill || (fill == bestFill && o != ownO))) continue;
            best = o; bestBand = band; bestFill = fill;
        }
        return best;
    }

    [NotSaved] readonly List<(int Site, int Net, int[] Makers, bool Low, bool Sites)> _wanted = new();   // this tick: what is to be made before more building work, and the seats that make it, the fastest first
    [NotSaved] readonly SortedDictionary<int, double> _rawLack = new();   // scratch: what the sites still lack of something with no stock level, by net
    [NotSaved] readonly List<int> _makersOn = new();      // scratch: the seats somebody makes one of them at
    [NotSaved] int[] _siteCrew = Array.Empty<int>();   // this tick, with _wanted: who lives at each site
    [NotSaved] long _wantedTick = -1;
    [NotSaved] Model? _wantedModel;

    /// <summary>The seat to take before more building work: a site waits for something made here or its stock is low (spine.json make_first), a plant that makes it
    /// can run and nobody makes it yet. One seat an item, and only so many for the crew there is (crew_each); -1 if there is none. Whoever makes one stays till its level is reached.</summary>
    int PickMaker(int i, int ownO, int mask)
    {
        var m = M;
        int site = _home[i];
        if (_wantedTick != _tick || !ReferenceEquals(_wantedModel, m)) FindWanted();
        _makersOn.Clear();
        int open = -1;
        foreach (var (s, net, makers, low, _) in _wanted)
        {
            if (s != site) continue;
            int best = -1;
            foreach (int o in makers)
            {
                if (_oCrew[o] - (o == ownO ? 1 : 0) > 0) { if (!_makersOn.Contains(o)) _makersOn.Add(o); best = -1; break; }   // somebody is on it
                if (RunsAlone(o) && PlantHasWork(o, true, net)) { best = -1; break; }      // or a robot
                if (best >= 0 || !low && o != ownO || (mask & 1 << m.OWork[o]) == 0 || _oStaff[o] >= 0 || Relieved(i, o) || RunsAlone(o) || StoppedOff(i, JobOperate, m.OBuilding[o]) || !PlantReady(o, o == ownO) || NoPower(o) || !PlantHasWork(o, o == ownO, net)) continue;
                int b = m.OBuilding[o], band = PlantBand(o);
                if (!HeldOutside(b, band) && !HeldCold(b, band)) best = o;
            }
            if (open < 0) open = best;
        }
        return open >= 0 && _makersOn.Count < Math.Max(1, (int)(_siteCrew[site] / m.Spine.MakeCrewEach)) ? open : -1;
    }

    /// <summary>Once a tick at most, and only when somebody is about to take a building job: first what the sites wait for with no load of it in store, then
    /// the stocks under their level (Low: far enough under it to call somebody; else only whoever is at it already goes on).</summary>
    void FindWanted()
    {
        var m = M; var map = m.Stocks;
        _wantedTick = _tick; _wantedModel = m;
        _wanted.Clear(); _rawLack.Clear();
        if (_siteCrew.Length != m.SiteId.Length) _siteCrew = new int[m.SiteId.Length]; else Array.Clear(_siteCrew);
        for (int i = 0; i < _alive.Length; i++) if (_alive[i]) _siteCrew[_home[i]]++;
        for (int w = 0; w < m.WorkCount; w++)
        {
            if (m.WDown[w] || _workLate[w] || SiteHeld(m.WBuilding[w])) continue;
            for (int k = m.WMatStart[w]; k < m.WMatEnd[w]; k++)
            {
                int n = m.MNet[k];
                if (n < 0 || m.MIsKit[k] || m.MAir[k] >= 0) continue;
                int q = map.OfNet[n];
                var makers = q < 0 ? map.Raw.GetValueOrDefault(n) : q < map.First ? map.Makers[q, m.WSite[w]] : null;
                if (makers is not { Length: > 0 }) continue;
                double load = Math.Min(m.MCrate[k], MatRoom(k));
                if (q < 0) _rawLack[n] = _rawLack.GetValueOrDefault(n) + MatRoom(k);
                if (load <= KitEps || ForSiteKg(k) >= load - KitEps || _wanted.Exists(x => x.Net == n)) continue;
                _wanted.Add((m.WSite[w], n, makers, true, true));
            }
        }
        // something with no stock level (regolith) is dug for the sites only: a load of it calls somebody, and whoever is at it stays till all they lack is there
        foreach (var (n, kg) in _rawLack)
            if (NetLevelNow(n) < kg - KitEps && !_wanted.Exists(x => x.Net == n)) _wanted.Add((m.NetSite[n], n, map.Raw[n], false, true));
        int Place(int net) => map.OfNet[net] < 0 ? -1 : _firstRank.Length > 0 && _firstRank[map.OfNet[net]] is var r && r < int.MaxValue ? r - map.Res.Length : map.OfNet[net];   // the player's own first
        _wanted.Sort((a, b) => Place(a.Net) != Place(b.Net) ? Place(a.Net).CompareTo(Place(b.Net)) : a.Net.CompareTo(b.Net));   // the first in the data's list first
        for (int q = 0; q < map.First; q++)
            for (int s = 0; s < m.SiteId.Length; s++)
            {
                if (map.Net[q, s] is not (var n and >= 0) || map.Makers[q, s].Length == 0) continue;
                double level = NetLevelNow(n);
                if (level >= _stockTo[n] - KitEps || _wanted.Exists(x => x.Net == n)) continue;
                var low = (s, n, map.Makers[q, s], level < m.Spine.CallBelow * KeepKg(q, s), false);
                if (IsFirst(n)) _wanted.Insert(FirstPlace(n), low); else _wanted.Add(low);
            }
        int FirstPlace(int n) { int at = 0; while (at < _wanted.Count && IsFirst(_wanted[at].Net) && Place(_wanted[at].Net) < Place(n)) at++; return at; }   // before what sites wait for, too
    }

    /// <summary>A room under the cold harm line takes nobody in for work that can wait till it is warm again. Life support cannot, nor can the bench the spares
    /// come from while there is not a repair's worth left (its heater may want them); repairs never ask here, and the player's own seat goes in anyway.</summary>
    bool HeldCold(int b, int band)
    {
        var m = M;
        int v = m.BVolume[b];
        if (v < 0 || band <= 0 || _volT[v] >= _coldHarmK) return false;
        int o = m.BOperate[b];
        if (o >= 0 && NetLevelNow(m.SiteNet[m.BSite[b], m.ResSpares]) < m.CommonRepairKg)
            for (int c = m.OConvStart[o]; c < m.OConvEnd[o]; c++)
                for (int k = 0; k < m.COutCount[c]; k++)
                    if (m.COutNet[m.COutStart[c] + k] is >= 0 and var n && m.NetRes[n] == m.ResSpares) return false;
        return true;
    }

    /// <summary>The band a plant's crew work in: its first converter's, after the bump.</summary>
    int PlantBand(int o) => _oLab[o] && _labJob.Length > 0 && Plan.Way == "lab" ? Math.Min(VisitBand, PlantBand0(o)) : PlantBand0(o);   // skeleton: with the lab first somebody sits at the bench all day, ahead of the building sites

    int PlantBand0(int o) => M.ODemand[o] >= 0 ? _dBand[M.ODemand[o]] : M.OConvStart[o] < M.OConvEnd[o] ? M.ConvBand[M.OConvStart[o]] : M.BBand[M.OBuilding[o]];
}

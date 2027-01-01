using MarsColony.Data;
using MarsColony.Laws;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// Heat and wear (ARCHITECTURE.md section 2: the Heat and Wear parts). Every air volume has its own temperature from one law:
/// the heat of the power its parts use, its crew's bodies and its heaters, less what its walls lose to the outside air and what its
/// radiator sheds. Its heaters (life support up to the life support floor, homes up to comfort) and its radiator pump are demands like
/// any other: only the solver, by band, cuts them. A machine radiator caps its generator at what it can shed.
/// Wear parts lose condition with their part's run hours; a worn part gives less, a broken one nothing. A worn part (or a dusty panel)
/// is a maintenance job: open while its condition (or dust) says so, never a latch. A colonist fetches its spares from the pad (a
/// demand in the spares band), carries them in and works the seat; the old part leaves as scrap.
/// </summary>
public sealed partial class Colony
{
    // ---- state (copied by Clone)
    double[] _volT = Array.Empty<double>();     // per volume, K
    double _heat0, _heatIn, _heatOut;           // the heat ledger: what the volumes held at the start, what came in, what went out (J)
    double[] _wear = Array.Empty<double>();     // per wear part: condition, 1 new -> 0 broken
    double[] _jSpares = Array.Empty<double>();  // per job: spares delivered to it (kg)
    double[] _jDone = Array.Empty<double>();    // per job: crew-seconds of work done
    double[] _nWarm = Array.Empty<double>();    // per colonist: warmth, 1 fine -> 0 dead of cold or heat
    // the last tick's heat picture (saved, so a loaded game shows the same)
    double _outsideK;
    double[] _volMachW = Array.Empty<double>(), _volCrewW = Array.Empty<double>(), _volLsW = Array.Empty<double>(), _volCfW = Array.Empty<double>();
    double[] _volLossW = Array.Empty<double>(), _volRadW = Array.Empty<double>();
    double[] _volLsAsk = Array.Empty<double>(), _volCfAsk = Array.Empty<double>(), _volRadWant = Array.Empty<double>(), _volRadCap = Array.Empty<double>();
    /// <summary>Reactor heat (the pipe to the main hab): per volume what it got (W), and the shares of its asks it was given last time, life support and comfort: the electric heaters make up the rest.</summary>
    [SaveMayLack] double[] _volPipeW = Array.Empty<double>(), _volPipeLs = Array.Empty<double>(), _volPipeCf = Array.Empty<double>();
    double[] _wearRun = Array.Empty<double>();  // per wear part: its run share last tick
    double[] _genWasteW = Array.Empty<double>();// per generator: waste heat its radiator shed (W)
    bool[] _genCapped = Array.Empty<bool>();    // per generator: held under its output by its radiator

    // ---- scratch
    [NotSaved] int[] _jCrew = Array.Empty<int>(), _jWorkers = Array.Empty<int>(), _jWaiting = Array.Empty<int>();
    [NotSaved] double[] _jSpeed = Array.Empty<double>(); // per job: the crew at the seat by how fast they work (Rest.cs)
    [NotSaved] double[] _jInflight = Array.Empty<double>(), _siteSparesAsk = Array.Empty<double>();
    [NotSaved] bool _anyJobOpen;
    [NotSaved] double[] _volPipeLsAsk = Array.Empty<double>(), _volPipeCfAsk = Array.Empty<double>();   // per volume, this tick (W)
    // ---- numbers from data
    [NotSaved] double _coldHarmK, _hotHarmK, _tempBandK, _tempEmptyS;

    void InitHeatWear(double startK)
    {
        var m = M;
        _volT = Enumerable.Repeat(startK, m.VolumeCount).ToArray();
        _wear = Enumerable.Repeat(1.0, m.WearCount).ToArray();
        _jSpares = new double[m.JobCount]; _jDone = new double[m.JobCount];
        _nWarm = Enumerable.Repeat(1.0, _alive.Length).ToArray();
        HeatPicture(m);
        for (int v = 0; v < m.VolumeCount; v++) _heat0 += m.VCap[v] * _volT[v];
    }

    void HeatNumbers(CrewDef crew)
    {
        _coldHarmK = crew.Need("cold_harm_k"); _hotHarmK = crew.Need("hot_harm_k");
        _tempBandK = crew.Need("temp_band_k"); _tempEmptyS = crew.Need("temp_empty_s");
    }

    /// <summary>The picture arrays sized by the model (a relayout carries them across by key, then calls this for the rest).</summary>
    void HeatPicture(Model m)
    {
        int V = m.VolumeCount;
        _volMachW = Fit(_volMachW, V); _volCrewW = Fit(_volCrewW, V); _volLsW = Fit(_volLsW, V); _volCfW = Fit(_volCfW, V);
        _volLossW = Fit(_volLossW, V); _volRadW = Fit(_volRadW, V);
        _volLsAsk = Fit(_volLsAsk, V); _volCfAsk = Fit(_volCfAsk, V); _volRadWant = Fit(_volRadWant, V); _volRadCap = Fit(_volRadCap, V);
        _volPipeW = Fit(_volPipeW, V); _volPipeLs = Fit(_volPipeLs, V); _volPipeCf = Fit(_volPipeCf, V);
        _wearRun = Fit(_wearRun, m.WearCount);
        _genWasteW = Fit(_genWasteW, m.GBuilding.Length);
        _genCapped = _genCapped.Length == m.GBuilding.Length ? _genCapped : new bool[m.GBuilding.Length];
    }

    static double[] Fit(double[] a, int n) => a.Length == n ? a : new double[n];

    void HeatScratch(Model m)
    {
        int J = m.JobCount;
        _jCrew = new int[J]; _jWorkers = new int[J]; _jSpeed = new double[J]; _jWaiting = new int[J]; _jInflight = new double[J];
        _siteSparesAsk = new double[m.SiteId.Length];
        _volPipeLsAsk = new double[m.VolumeCount]; _volPipeCfAsk = new double[m.VolumeCount];
    }

    void CopyHeatWear(Colony o)
    {
        _volT = (double[])o._volT.Clone(); _heat0 = o._heat0; _heatIn = o._heatIn; _heatOut = o._heatOut;
        _wear = (double[])o._wear.Clone(); _jSpares = (double[])o._jSpares.Clone(); _jDone = (double[])o._jDone.Clone();
        _nWarm = (double[])o._nWarm.Clone();
        _outsideK = o._outsideK;
        _volMachW = (double[])o._volMachW.Clone(); _volCrewW = (double[])o._volCrewW.Clone(); _volLsW = (double[])o._volLsW.Clone(); _volCfW = (double[])o._volCfW.Clone();
        _volLossW = (double[])o._volLossW.Clone(); _volRadW = (double[])o._volRadW.Clone();
        _volLsAsk = (double[])o._volLsAsk.Clone(); _volCfAsk = (double[])o._volCfAsk.Clone(); _volRadWant = (double[])o._volRadWant.Clone(); _volRadCap = (double[])o._volRadCap.Clone();
        _volPipeW = (double[])o._volPipeW.Clone(); _volPipeLs = (double[])o._volPipeLs.Clone(); _volPipeCf = (double[])o._volPipeCf.Clone();
        _wearRun = (double[])o._wearRun.Clone(); _genWasteW = (double[])o._genWasteW.Clone(); _genCapped = (bool[])o._genCapped.Clone();
        _coldHarmK = o._coldHarmK; _hotHarmK = o._hotHarmK; _tempBandK = o._tempBandK; _tempEmptyS = o._tempEmptyS;
    }

    // =============================================================================================
    // wear
    // =============================================================================================

    /// <summary>Output share a wear part leaves its machine: full above worn_below, falling to worn_output_at_zero, nothing when broken.</summary>
    double WearFactor(int k)
    {
        if (k < 0) return 1;
        double c = _wear[k];
        if (c <= 0) return 0;
        var w = M.Spine.Wear;
        return c >= w.WornBelow ? 1 : w.WornOutputAtZero + (1 - w.WornOutputAtZero) * c / w.WornBelow;
    }

    bool Broken(int k) => k >= 0 && _wear[k] <= 0;

    /// <summary>A job is open while its part is worn or its panel dusty: read from the state, never set.</summary>
    bool JobOpen(int j)
    {
        var m = M;
        return m.JWear[j] >= 0 ? _wear[m.JWear[j]] < m.Spine.Wear.WornBelow : _dust[m.JGen[j]] < m.Spine.Wear.CleanBelow;
    }

    /// <summary>Spares a job still wants carried to it, after what is there and on its way.</summary>
    double SparesShort(int j) => Math.Max(0, M.JSparesKg[j] - _jSpares[j] - _jInflight[j]);

    bool SparesIn(int j) => _jSpares[j] >= M.JSparesKg[j] - KitEps;

    void ApplyWear(double dt)
    {
        var m = M;
        Array.Clear(_wearRun);
        for (int c = 0; c < m.ConvCount; c++)
        {
            int k = m.CWear[c];
            if (k >= 0 && _r.ConvRun[c] > _wearRun[k]) _wearRun[k] = _r.ConvRun[c];
        }
        for (int g = 0; g < m.GBuilding.Length; g++)
        {
            int k = m.GWear[g];
            if (k >= 0 && _genWBy[g] > 0) _wearRun[k] = 1;
        }
        for (int k = 0; k < m.WearCount; k++)
        {
            if (_wearRun[k] <= 0 || _wear[k] <= 0) continue;
            _wear[k] = Math.Max(0, _wear[k] - _wearRun[k] * dt / m.WpLifeS[k]);
            if (_wear[k] <= 0) Note(LogKind.Broke, m.BName[m.WpBuilding[k]]);
        }
    }

    /// <summary>For the forecast: adds this tick's run seconds to every wear part's sum. A layout with other parts starts the sums again.</summary>
    public void AddWearRuns(ref double[] ranS, ref double overS)
    {
        if (ranS.Length != _wearRun.Length) { ranS = new double[_wearRun.Length]; overS = 0; }
        for (int k = 0; k < ranS.Length; k++) ranS[k] += _wearRun[k] * TickS;
        overS += TickS;
    }

    /// <summary>In how many sols a repair finds too few spares when nobody makes any more: the parts wear on at the pace of those sums, and each takes its spares
    /// as it wears out, the soonest first. Null: nothing here takes spares at that pace.</summary>
    public double? SparesLastSols(double[] ranS, double overS)
    {
        var m = M;
        if (overS <= 0 || ranS.Length != _wear.Length) return null;
        double left = 0, worn = m.Spine.Wear.WornBelow;
        for (int i = 0; i < m.StoreCount; i++) if (m.SRes[i] == m.ResSpares) left += _level[i];
        var next = new PriorityQueue<int, double>();
        double Life(int k) => m.WpLifeS[k] * overS / ranS[k] / m.SolS;
        for (int k = 0; k < ranS.Length; k++) if (ranS[k] > 0 && m.WpSparesKg[k] > 0) next.Enqueue(k, Math.Max(0, _wear[k] - worn) * Life(k));
        while (next.TryDequeue(out int k, out double at))
        {
            if ((left -= m.WpSparesKg[k]) < -1e-6) return at;
            next.Enqueue(k, at + (1 - worn) * Life(k));
        }
        return null;
    }

    // =============================================================================================
    // heat: the question (Pose) and the answer (Apply)
    // =============================================================================================

    /// <summary>Each volume's heater and radiator asks: what lands it on its setpoints this tick, given last tick's machine heat, its crew
    /// and its walls now. The heaters ask up to their rating; the radiator up to what it can shed at this temperature.</summary>
    void PoseHeat(double outsideK)
    {
        var m = M;
        double dt = m.Dt;
        _outsideK = outsideK;
        CountBodies();
        _dawnK = Rates.OutsideK(m.Data, _time / m.SolS, _sleepTo);
        var h = m.Spine.Heat;
        Array.Clear(_volPipeLsAsk); Array.Clear(_volPipeCfAsk);
        for (int v = 0; v < m.VolumeCount; v++)
        {
            double t = _volT[v], cap = m.VCap[v];
            if (_moB.Length > 0 && PumpedOut(m.VBuilding[v])) { _volLsAsk[v] = _volRadWant[v] = _volRadCap[v] = 0; _volCfAsk[v] = PumpAskW(m.VBuilding[v]); continue; } // closed up: only its pump draws, then nothing (Mothball.cs)
            if (ShutDown(m.VBuilding[v])) { _volLsAsk[v] = _volCfAsk[v] = _volRadWant[v] = _volRadCap[v] = 0; continue; } // shut down: it cools to the outside
            double free = _volMachW[v] + BodiesW(v) - Heat.WallLossW(1, m.VUA[v], t, Heat.GroundK(outsideK, m.GroundMeanK, m.VDamp[v]));
            double To(double target) => cap * (target - t) / dt - free; // heater W that lands exactly on the target this tick
            // an empty room still under the life support floor (a home just built warms up from the ground's cold) warms on the homes band:
            // its warm-up must not take a lived-in room's life support heat (HALE-9). Once over the floor, or once anyone is in it, the floor is life support
            double floor = LsFloorK(v), warm = RoomOff(v) ? floor : RestsTonight(v) ? NightFloorK(v) : h.ComfortFloorK;
            double ls = t < floor && RoomEmpty(v) ? 0 : Math.Clamp(To(floor), 0, m.VHeaterW[v]);
            double cf = Math.Max(0, Math.Clamp(Math.Min(To(warm), Math.Max(0, -free) + cap * Math.Max(0, warm - t) / h.CatchUpS), 0, m.VHeaterW[v]) - ls);   // the last hundredth of a degree over a while, not in one tick at full power
            double radCap = m.VRadM2[v] > 0 ? Heat.RadiatorW(m.VEps[v], m.Sigma, m.VRadM2[v], t - m.VApproach[v], m.SinkK) : 0;
            if (m.VDemandPipe[v] is var pd and >= 0 && _p.Free[m.DNet[pd]] > 0 && m.Nav.WithHome(m.VBuilding[v]))
            {
                // the reactor's heat first, all it wants of it; its electric heaters only for the share the pipe had no heat for last tick (nothing in the pipe: all of it, at once)
                _volPipeLsAsk[v] = ls; _volPipeCfAsk[v] = cf;
                ls *= 1 - _volPipeLs[v]; cf *= 1 - _volPipeCf[v];
            }
            _volLsAsk[v] = ls; _volCfAsk[v] = cf; _volRadCap[v] = radCap;
            _volRadWant[v] = Math.Clamp(-To(h.CoolAboveK), 0, radCap);
        }
    }

    /// <summary>Room v is switched off and nobody lives in it: it is only kept free of frost. (The site's first home, and one with somebody's bunk, keep their heat.)</summary>
    bool RoomOff(int v) => M.VBuilding[v] is var b && SwitchedOff(b) && M.SiteHome[M.BSite[b]] != b && !(v < _volBeds.Length && _volBeds[v] > 0);

    /// <summary>What the life support heater holds room v at: a room switched off only over frost while nobody is in it.</summary>
    double LsFloorK(int v) => RoomOff(v) && RoomEmpty(v) ? M.Spine.Heat.OffFloorK : M.Spine.Heat.LifeSupportFloorK;

    /// <summary>It is night and room v is empty till morning: nobody is in it, sleeps in it or keeps a night shift there. Not a room still filling or holed, nor the site's first home.</summary>
    bool RestsTonight(int v)
    {
        var m = M;
        int b = m.VBuilding[v];
        return IsNight(LocalHour) && RoomEmpty(v) && !RoomOff(v) && m.SiteHome[m.BSite[b]] != b && StoredAt(b) < 0 && !Holed(b) && !(m.BOperate[b] is var o and >= 0 && _oNight[o] > 0);
    }

    [NotSaved] double _dawnK;   // this tick: how cold it is outside when the crew get up

    /// <summary>What an empty room is held at now, at night: low, but never so low that its heater could not have it warm again by the time the crew get up.</summary>
    double NightFloorK(int v)
    {
        var m = M; var h = m.Spine.Heat;
        double left = ((_sleepTo - LocalHour) % 24 + 24) % 24;   // hours of the local clock
        double ends = Heat.GroundK(_dawnK, m.GroundMeanK, m.VDamp[v]) + h.EmptyNightHeaterShare * m.VHeaterW[v] / m.VUA[v];   // where it would settle with that much heat
        if (ends <= h.EmptyNightReadyK) return h.ComfortFloorK;
        return Math.Clamp(ends - (ends - h.EmptyNightReadyK) * Math.Exp(left / 24 * m.SolS * m.VUA[v] / m.VCap[v]), h.EmptyNightK, h.ComfortFloorK);
    }

    /// <summary>What of generator g's waste heat reaches the base by its pipe (W): less what the pipe loses on the way, nothing from a cold reactor.</summary>
    double PipedW(int g) => M.GPipeM[g] > 0 ? Math.Max(0, _genWasteW[g] - M.GPipeLossW[g]) : 0;

    double RadPumpAskW(int v) => _volRadCap[v] > 0 ? M.VPumpW[v] * _volRadWant[v] / _volRadCap[v] : 0;

    /// <summary>The heat each volume got this tick, and its new temperature. The heat ledger takes every term.</summary>
    void ApplyHeat(double dt)
    {
        var m = M;
        int V = m.VolumeCount;
        if (V == 0) return;
        Array.Clear(_volMachW); Array.Clear(_volLsW); Array.Clear(_volCfW);
        for (int d = 0; d < m.DemandCount; d++)
        {
            int v = m.DHeatVol[d];
            if (v < 0) continue;
            double w = _r.Grant[d] * m.DHeatShare[d] / dt;
            switch (m.DKind[d])
            {
                case 6: _volLsW[v] += w; break;
                case 7: _volCfW[v] += w; break;
                default: _volMachW[v] += w; break;
            }
        }
        for (int v = 0; v < V; v++)
        {
            double t = _volT[v];
            double crew = BodiesW(v);
            double loss = Heat.WallLossW(1, m.VUA[v], t, Heat.GroundK(_outsideK, m.GroundMeanK, m.VDamp[v]));
            double rad = m.VDemandPump[v] >= 0 ? Share(m.VDemandPump[v]) * _volRadWant[v] : 0;
            _volPipeW[v] = 0;
            if (m.VDemandPipe[v] is var pd and >= 0)
            {
                _volPipeW[v] = (_r.Grant[pd] + _r.Grant[pd + 1]) / dt;
                bool any = _p.Free[m.DNet[pd]] > 0;   // asked for nothing: what there is would do
                _volPipeLs[v] = any ? Share(pd) : 0; _volPipeCf[v] = any ? Share(pd + 1) : 0;
            }
            double gain = _volMachW[v] + crew + _volLsW[v] + _volCfW[v] + _volPipeW[v];
            _volCrewW[v] = crew; _volLossW[v] = loss; _volRadW[v] = rad;
            _volT[v] = t + dt * (gain - loss - rad) / m.VCap[v];
            _heatIn += gain * dt;
            _heatOut += (loss + rad) * dt;
        }
    }

    /// <summary>Worn parts into the site's scrap bin; with no bin they leave the colony as the scrap vent (what the bin cannot hold spills).</summary>
    void Scrap(int site, double kg)
    {
        int n = M.SiteNet[site, M.ResScrap];
        if (M.NetStoreStart[n + 1] > M.NetStoreStart[n]) PutInNet(n, kg);
        else _vented[Array.IndexOf(M.VentLabels, "scrap")] += kg;
    }

    double HeatHeld()
    {
        double sum = 0;
        for (int v = 0; v < M.VolumeCount; v++) sum += M.VCap[v] * _volT[v];
        return sum;
    }

    double HeatError() => HeatHeld() - _heat0 - (_heatIn - _heatOut);

    /// <summary>Warmth per site: drains past the cold or hot harm line of the home's air (faster the further past), recovers inside them.</summary>
    /// <summary>What colonist i died of, when and where, with the reading and the line it crossed (the end screen's words).</summary>
    void RecordDeath(int i, int s, double t)
    {
        var m = M;
        DeathCause why; double val = 0, line = 0;
        if (i < _ruin.Length && _ruin[i] >= 1) why = DeathCause.Exhaustion;
        else if (_nO2[i] <= 0)
        {
            double o2 = _siteO2Pa.Length > s ? _siteO2Pa[s] : 0, co2 = _siteCo2Pa.Length > s ? _siteCo2Pa[s] : 0;
            bool hyp = (_hypoxiaPa - o2) / _hypoxiaBandPa >= (co2 - _co2DangerPa) / _co2BandPa;
            why = hyp ? DeathCause.Hypoxia : DeathCause.Co2; val = hyp ? o2 : co2; line = hyp ? _hypoxiaPa : _co2DangerPa;
        }
        else if (_nWater[i] <= 0) why = DeathCause.Thirst;
        else if (_nFood[i] <= 0) why = DeathCause.Hunger;
        else
        {
            int v = WarmVolumeOf(i);
            val = v >= 0 ? _volT[v] : 0;
            why = val > _hotHarmK ? DeathCause.Heat : DeathCause.Cold; line = why == DeathCause.Heat ? _hotHarmK : _coldHarmK;
        }
        _cDiedOf[i] = (byte)why; _cDiedT[i] = t; _cDiedVal[i] = val; _cDiedLine[i] = line;
        _cDiedAt[i] = _cAt[i] >= 0 ? m.BName[_cAt[i]] : "";
        Note(LogKind.Death, _name[i], (int)why, t);
    }

    // =============================================================================================
    // jobs: who is at each, the spares pickup, the work
    // =============================================================================================

    /// <summary>Who is on each job this tick, from the colonists' own state, and what the crew waiting at each pad ask for.</summary>
    void CountJobs()
    {
        var m = M;
        _anyJobOpen = false;
        for (int j = 0; j < m.JobCount && !_anyJobOpen; j++) if (JobOpen(j)) _anyJobOpen = true;
        Array.Clear(_jCrew); Array.Clear(_jWorkers); Array.Clear(_jSpeed); Array.Clear(_jInflight); Array.Clear(_siteSparesAsk);
        Array.Fill(_jWaiting, -1);
        bool anyone = false;
        for (int i = 0; i < _alive.Length; i++)
        {
            int j = _cTask[i];
            if (j < 0 || !_alive[i]) continue;
            anyone = true;
            _jCrew[j]++;
            int b = m.JBuilding[j];
            if (_cJob[i] == JobSpares)
            {
                if (_cCarry[i] > 0) _jInflight[j] += _cCarry[i];
                else if (_cPhase[i] == AtPlace && _cOut[i] && _cAt[i] == m.SiteSparesPad[m.JSite[j]] && HandsDone(i)) _jWaiting[j] = i;
            }
            else if (_cJob[i] == JobRepair && _cPhase[i] == AtPlace && _cAt[i] == b && _cOut[i] == !m.BIndoor[b]) { _jWorkers[j]++; _jSpeed[j] += WorkSpeed(i); }
        }
        if (m.RideList.Length > 0 || VehicleCount > 0 && m.HsStore.Length > 0) CountFieldJobs();
        if (m.RideList.Length > 0) for (int s = 0; s < m.SiteId.Length; s++) { if (_packAsk.Length != m.SiteId.Length) { _packAsk = new double[m.SiteId.Length]; _packBy = new int[m.SiteId.Length]; } _siteSparesAsk[s] += _packAsk[s] = PackSparesAsk(s, m.Dt, out _packBy[s]); }
        if (!anyone) return;
        for (int j = 0; j < m.JobCount; j++)
            if (_jWaiting[j] >= 0) _siteSparesAsk[m.JSite[j]] += SparesShort(j);
    }

    /// <summary>The apply phase's jobs: spares into the hands of those waiting at the pad (what the solver granted), work at the seats;
    /// a finished repair makes its part new and sends the old one out as scrap, a finished cleaning wipes the panel.</summary>
    void ApplyJobs(double dt)
    {
        var m = M;
        for (int s = 0; s < m.SiteId.Length; s++)
        {
            int d = m.SiteSparesDemand[s];
            if (d < 0 || _r.Grant[d] <= 0 || _p.DFull[d] <= 0) continue;
            double share = _r.Grant[d] / _p.DFull[d];
            if (s < _packAsk.Length && _packAsk[s] > 0) { PackIn(_packBy[s], m.ResSpares, _packAsk[s] * share); _packAsk[s] = 0; }
            for (int k = m.SiteJobStart[s]; k < m.SiteJobStart[s + 1]; k++)
            {
                int j = m.SiteJobList[k], i = _jWaiting[j];
                if (i < 0) continue;
                double got = SparesShort(j) * share;
                if (got <= 0) continue;
                _cCarry[i] = got;
                _jInflight[j] += got;
                _cNext[i] = _time; _hdAt[i] = 0; // in their hands at last: off to the part
            }
        }
        for (int j = 0; j < m.JobCount; j++)
        {
            if (_jWorkers[j] == 0 || !JobOpen(j) || !SparesIn(j)) continue;
            _jDone[j] += _jSpeed[j] * dt;
            if (_jDone[j] < m.JWorkS[j] - 1e-6) continue;
            _jDone[j] = 0;
            if (m.JWear[j] >= 0)
            {
                if (_wear[m.JWear[j]] <= 0) NoteBy(LogKind.Repaired, m.BName[m.JBuilding[j]], AtJob(JobRepair, m.JBuilding[j]));   // only what had stopped: the rest is routine
                else NoteSmall(LogKind.Tended, m.BName[m.JBuilding[j]], JobRepair, m.JBuilding[j]);
                _wear[m.JWear[j]] = 1;
                Scrap(m.JSite[j], _jSpares[j]); // the new part goes in, the worn one out to the scrap bin
                _jSpares[j] = 0;
            }
            else
            {
                _dust[m.JGen[j]] = 1; NoteSmall(LogKind.Cleaned, m.BName[m.JBuilding[j]], JobRepair, m.JBuilding[j]);
                // sent to brush the reactor: that was the job, and it is done. In a storm it is dusty again in an hour, and they are not to stand there till sol 18
                if (m.GLaw[m.JGen[j]] == 1) for (int i = 0; i < _cOrderFor.Length; i++) if (_cOrderFor[i] == m.JBuilding[j]) EndOrder(i, m.JBuilding[j], OrderEndWhy.Done, JobRepair);
            }
        }
    }
}

using MarsColony.Data;
using MarsColony.Laws;
using MarsColony.Snapshot;
using MarsColony.Solver;

namespace MarsColony.Sim;

public sealed partial class Colony
{
    /// <summary>A store of something with no limit shows no room to run out of.</summary>
    static double Shown(double cap) => cap >= Model.NoLimitKg ? double.PositiveInfinity : cap;

    static CutWhy Map(CutReason r) => r switch
    {
        CutReason.Short => CutWhy.Short,
        CutReason.BatteryFloor => CutWhy.BatteryFloor,
        CutReason.StoreRate => CutWhy.StoreRate,
        CutReason.MinLoad => CutWhy.MinLoad,
        CutReason.InputShort => CutWhy.InputShort,
        _ => CutWhy.None,
    };

    /// <summary>A crop's fill lights in a band under their building's: they take power nobody else wants (CutSnap.Spare).</summary>
    bool SpareLamps(int demand) => M.DKind[demand] == 0 && M.DConv[demand] is var c && M.CCrop[c] && M.ConvBand[c] > M.BBand[M.DOwner[demand]];

    /// <summary>A recipe without its material (res) that holds up nothing the player wants (CutSnap.Spare): it only works off what others leave, or all it makes has a stock level and
    /// no site waits for it, nor did the player mark it first or set a level it is under.</summary>
    bool NobodyWaits(int demand, int res)
    {
        var m = M;
        if (m.DKind[demand] != 0 || res == m.ResPower || m.DConv[demand] is not (var c and >= 0)) return false;
        if (m.ResSideLine[res]) return true;
        bool any = false;
        for (int x = m.COutStart[c]; x < m.COutStart[c] + m.COutCount[c]; x++)
        {
            if (m.COutNet[x] is not (var n and >= 0) || m.ResSideLine[m.NetRes[n]]) continue;
            if (m.Stocks.OfNet[n] < 0 || SitesShort(n) || (IsFirst(n) || !double.IsNaN(Plan.KeepOf(m.ResId[m.NetRes[n]]))) && _netLevel[n] < _stockTo[n] - KitEps) return false;
            any = true;
        }
        return any;
    }

    /// <summary>Per building, the band a bump moves it from: its machines' lowest (a workshop is industry, whatever band warms its room; a greenhouse is
    /// food, whatever band its fill lights wait in), or -1 when all of it is life support, locked on top.</summary>
    int[] BumpBase()
    {
        var m = M;
        var at = Enumerable.Repeat(-1, m.BuildingCount).ToArray();
        for (int d = 0; d < m.DemandCount; d++)
            if (m.DBandBase[d] != 0 && m.DKind[d] != 2 && !SpareLamps(d) && BandIn(m.DOwner[d], m.DBandBase[d]) is var band && band > at[m.DOwner[d]]) at[m.DOwner[d]] = band;
        return at;
    }

    /// <summary>The bands a building really stands off its own by the player's bump: held under life support and at the bottom band.</summary>
    int BumpNow(int[] bumpBase, int b) => bumpBase[b] < 0 ? 0 : Math.Clamp(bumpBase[b] + Plan.BumpOf(M.BId[b]), 1, M.Bands - 1) - bumpBase[b];

    /// <summary>What a bump order by so much comes to for the plan: 0 when the building has nowhere to go that way (homes stand right under life
    /// support), else the step from where it really stands.</summary>
    public int BumpStep(string buildingId, int delta)
    {
        int b = Array.IndexOf(M.BId, buildingId);
        if (b < 0) return delta;
        var at = BumpBase();
        if (at[b] < 0) return 0;
        int now = BumpNow(at, b), next = Math.Clamp(at[b] + now + delta, 1, M.Bands - 1) - at[b];
        return next == now ? 0 : next - Plan.BumpOf(buildingId);
    }

    /// <summary>A read-only picture of the last tick. Built on request only (allocates).</summary>
    public ColonySnapshot Snapshot()
    {
        var m = M;
        double dt = m.Dt;
        double gasR = m.Data.Law("gas_constant"), tempK = m.Data.Law("cabin_temp");

        var run = Enumerable.Repeat(1.0, m.BuildingCount).ToArray();
        for (int c = 0; c < m.ConvCount; c++)
            if (_posed) run[m.CBuilding[c]] = Math.Min(run[m.CBuilding[c]], _r.ConvRun[c]);
        var power = new double[m.BuildingCount];
        if (_posed)
            for (int d = 0; d < m.DemandCount; d++)
                if (m.NetRes[m.DNet[d]] == m.ResPower) power[m.DOwner[d]] += _r.Grant[d] / dt;

        var parts = new List<PartRunSnap>[m.BuildingCount];
        for (int c = 0; c < m.ConvCount; c++)
        {
            if (m.CLink[c] == 2) continue;   // a dish's transmitter runs when there is something to send: LinkSnap tells it, never an "idle" machine
            int b = m.CBuilding[c];
            var ins = new List<(string, double)>(m.CInCount[c]); var outs = new List<(string, double)>(m.COutCount[c]);
            for (int k = 0; k < m.CInCount[c]; k++) { int i = m.CInStart[c] + k; ins.Add((m.CInRes[i] >= 0 ? m.ResId[m.CInRes[i]] : m.VentLabels[m.CInVent[i]], m.CInRate[i] * (m.CInRes[i] >= 0 ? 1 : Yield(c)))); }
            for (int k = 0; k < m.COutCount[c]; k++) { int o = m.COutStart[c] + k; outs.Add((m.COutNet[o] >= 0 ? m.ResId[m.NetRes[m.COutNet[o]]] : "vent_" + m.VentLabels[m.COutVent[o]], m.COutRate[o] * Yield(c))); }
            (parts[b] ??= new List<PartRunSnap>()).Add(new PartRunSnap(m.CName[c], _posed ? _r.ConvRun[c] : 0, _posed ? _p.ConvWant[c] : 0)
            {
                Held = _posed ? (HeldWhy)_cHeld[c] : HeldWhy.None,
                HeldResource = _posed && _cHeldNet[c] >= 0 ? m.ResId[m.NetRes[_cHeldNet[c]]] : null,
                Crop = m.CCrop[c], In = ins, Out = outs, Operated = m.COperate[c] is var cop and >= 0 && (!LookedAfter(cop) || RunsAlone(cop)),
            });
        }
        var groundOf = new GroundSnap?[m.BuildingCount];
        for (int c = 0; c < m.ConvCount; c++)
        {
            int gp = m.CGround[c];
            if (gp < 0 || double.IsInfinity(m.GroundCapKg[gp])) continue;
            int o = -1;
            for (int k = 0; k < m.COutCount[c] && o < 0; k++) if (m.COutNet[m.COutStart[c] + k] >= 0) o = m.COutStart[c] + k;
            if (o < 0) continue;
            double y = m.COutRate[o] / m.CGroundRate[c]; // the yield per kg dug
            groundOf[m.CBuilding[c]] = new GroundSnap(m.GroundName(gp), m.ResId[m.NetRes[m.COutNet[o]]],
                Math.Max(0, m.GroundCapKg[gp] - _groundDug[gp]) * y, m.GroundCapKg[gp] * y);
        }
        var flows = BuildingFlows();
        var own = new List<StoreSnap>?[m.BuildingCount];
        for (int i = 0; i < m.StoreCount; i++)
        {
            if (m.SAir[i] || m.ResKind[m.SRes[i]] == ResourceKind.Data) continue;   // airtime: the link card speaks for it (Comms.cs)
            string r = m.ResId[m.SRes[i]];
            (own[m.SBuilding[i]] ??= new List<StoreSnap>()).Add(new StoreSnap(r, m.Data.Resources[r].Name, _level[i], Shown(m.SCap[i])));
        }
        // the band a bump moves: the first part of the building outside life support (nothing bumps into or out of it)
        var bumpBase = BumpBase();
        var kept = new int[m.BuildingCount];
        var keptNight = new int[m.BuildingCount];
        for (int i = 0; i < _alive.Length; i++) if (_alive[i] && (SeatOf(i) is var named and >= 0 ? named : PostOf(i)) is var kb and >= 0) (_cNight[i] ? keptNight : kept)[kb]++;
        if (_postVersion < 0) NumbersFromPlan();
        if (m.WorkCount > 0) CountWork(); // the counts as they stand now (the step's own were taken before the colonists moved)
        CountOperators();
        if (m.JobCount > 0) CountJobs();
        // wear per building, a repair job per wear part, a cleaning per panel; heat per volume; machine radiators
        var wearBy = new List<WearSnap>?[m.BuildingCount];
        var jobOf = new int[m.WearCount];
        Array.Fill(jobOf, -1);
        var cleanOf = new int[m.GBuilding.Length];
        Array.Fill(cleanOf, -1);
        int repairsOpen = 0, cleaningsOpen = 0, broken = 0;
        for (int j = 0; j < m.JobCount; j++)
        {
            if (m.JWear[j] >= 0) jobOf[m.JWear[j]] = j; else cleanOf[m.JGen[j]] = j;
            if (JobOpen(j)) { if (m.JWear[j] >= 0) repairsOpen++; else cleaningsOpen++; }
        }
        var machines = new int[m.BuildingCount]; var machinesDead = new int[m.BuildingCount];
        for (int c = 0; c < m.ConvCount; c++) { machines[m.CBuilding[c]]++; if (Broken(m.CWear[c])) machinesDead[m.CBuilding[c]]++; }
        for (int g = 0; g < m.GBuilding.Length; g++) { machines[m.GBuilding[g]]++; if (Broken(m.GWear[g])) machinesDead[m.GBuilding[g]]++; }
        for (int k = 0; k < m.WearCount; k++)
        {
            int b = m.WpBuilding[k];
            if (m.BState[b] != LayoutEntry.Standing) continue;   // being stripped: nothing to mend
            if (Broken(k)) broken++;
            double ran = _wearRun[k];
            double? toBreak = ran > 0 ? _wear[k] * m.WpLifeS[k] / ran / m.SolS : null;
            int j = jobOf[k];
            (wearBy[b] ??= new List<WearSnap>()).Add(new WearSnap(m.WpName[k], _wear[k], WearFactor(k), _wear[k] < m.Spine.Wear.WornBelow, Broken(k), toBreak,
                m.WpSparesKg[k], j >= 0 && JobOpen(j) ? JobOf(j) : null));
        }
        double sparesKg = 0;
        for (int i = 0; i < m.StoreCount; i++) if (m.SRes[i] == m.ResSpares) sparesKg += _level[i];
        double perRepair = m.CommonRepairKg;
        var h = m.Spine.Heat;
        bool morning = LocalHour - _sleepTo is var up && up >= 0 && up < h.EmptyNightCatchUpH;   // the rooms that were empty at night are still warming up
        var volumes = new List<VolumeSnap>(m.VolumeCount);
        var volOf = new VolumeSnap?[m.BuildingCount];
        for (int v = 0; v < m.VolumeCount; v++)
        {
            int b = m.VBuilding[v], site = m.VSite[v];
            bool home = v < _volBeds.Length && _volBeds[v] > 0;   // somebody lives in it: an empty new home warming up is no one's
            bool off = RoomOff(v), rests = RestsTonight(v);
            var vs = new VolumeSnap(m.BId[b], m.BName[b], m.SiteId[site], _volT[v], _outsideK,
                _volMachW[v], _volCrewW[v], v < _volBodies.Length ? _volBodies[v] : 0, _volLsW[v], _volLsAsk[v], _volCfW[v], _volCfAsk[v], m.VHeaterW[v],
                _volLossW[v], _volRadW[v], _volRadWant[v], _volRadCap[v], m.VUA[v], home, LsFloorK(v), off ? LsFloorK(v) : rests ? h.EmptyNightK : morning && !home ? h.EmptyNightReadyK - 1 : h.ComfortFloorK, h.CoolAboveK)
                { KeptLow = off ? LowHeat.Off : rests ? LowHeat.Night : LowHeat.No, WarmByH = _sleepTo, WarmK = h.EmptyNightReadyK, HeatCapJPerK = m.VCap[v], WallsSeeK = Heat.GroundK(_outsideK, m.GroundMeanK, m.VDamp[v]), PipeW = _volPipeW[v], Piped = m.VDemandPipe[v] >= 0 && m.Nav.WithHome(b) };
            volumes.Add(vs); volOf[b] = vs;
        }
        var radOf = new RadiatorSnap?[m.BuildingCount];
        var dustOf = Enumerable.Repeat(1.0, m.BuildingCount).ToArray();
        var cleanJob = new JobSnap?[m.BuildingCount]; var rampH = new double[m.BuildingCount]; Dictionary<int, WarmSnap>? warmOf = null;
        for (int g = 0; g < m.GBuilding.Length; g++)
        {
            int b = m.GBuilding[g];
            if (m.GThermalRatio[g] > 0) radOf[b] = new RadiatorSnap(_genWasteW[g], m.GRadiatorW[g], _genCapped[g])
                { Panels = m.GPanels[g], PanelsFull = m.PanelsFull(g), RatedW = m.GRatedW[g], AllowedW = Math.Min(m.GRatedW[g], m.GRadiatorW[g] / m.GThermalRatio[g]), PipeM = m.GPipeM[g], PipeLossW = Math.Min(_genWasteW[g], m.GPipeLossW[g]), PipeW = PipedW(g), ToBaseW = PipedW(g) * PipeUsed(m.BSite[b]) };
            if (m.GLaw[g] == 1 && m.BState[b] == LayoutEntry.Standing) rampH[b] = Math.Max(rampH[b], (m.GRampS[g] - UpS(g)) / 3600);
            if (rampH[b] > 0 || Warms().Count > 0) if (m.GLaw[g] == 1 && m.BState[b] == LayoutEntry.Standing && WarmOf(b) is { } warm) { warmOf ??= new(); warmOf[b] = warm; rampH[b] = Math.Max(rampH[b], warm.FullInH); }
            if (m.GDustPerSol[g] > 0) dustOf[b] = Math.Min(dustOf[b], _dust[g]);
            if (cleanOf[g] >= 0 && JobOpen(cleanOf[g])) cleanJob[b] = JobOf(cleanOf[g]);
        }
        var buildings = new List<BuildingSnap>(m.BuildingCount);
        var living = LivingIn();
        var bunksFree = Enumerable.Range(0, m.SiteHome.Length).Select(x => BunksFreeOn(x, -1)).ToArray();
        for (int b = 0; b < m.BuildingCount; b++)
        {
            int bump = BumpNow(bumpBase, b);   // what it moves, not what was asked
            string? bumped = bumpBase[b] < 0 ? null : m.Spine.Bands[Math.Clamp(bumpBase[b] + bump, 1, m.Bands - 1)];
            buildings.Add(new BuildingSnap(m.BId[b], m.BKind[b], m.BName[b], m.SiteId[m.BSite[b]], m.Spine.Bands[m.BBand[b]],
                bump, run[b], machines[b] > 0 && machinesDead[b] == machines[b], power[b],
                (IReadOnlyList<PartRunSnap>?)parts[b] ?? Array.Empty<PartRunSnap>())
            {
                X = m.BX[b], Y = m.BY[b], Z = m.BZ[b], RotDeg = m.BRot[b], HalfX = m.BHalfX[b], HalfY = m.BHalfY[b], Box = m.BBox[b], Indoor = m.BIndoor[b], Ground = groundOf[b], Soil = SoilOf(b), Pool = Array.IndexOf(m.PlBuilding, b) is var pl and >= 0 ? PoolOf(pl) : null,
                Lock = m.BAirlock[b] is int la and >= 0 ? new LockSnap(m.APorts[la], Math.Min(_lockQueue[la], m.APorts[la]), Math.Max(0, _lockQueue[la] - m.APorts[la]), _lockDone[la], m.ACycleS[la], _lockWaitS[la]) : null,
                Off = Plan.IsOff(m.BId[b]), Switchable = m.BSwitchable[b], OwnGrid = m.BField[b], PipeKm = m.BField[b] ? Model.PipeKm(m.Data.Buildings[m.BKind[b]], m.BX[b], m.BY[b], m.SiteX[m.BSite[b]], m.SiteY[m.BSite[b]]) : 0, PipeX = m.SiteX[m.BSite[b]], PipeY = m.SiteY[m.BSite[b]], FieldOf = m.BFieldOf[b].Length > 0 ? m.BFieldOf[b] : null, BumpedBand = bumped,
                Flows = (IReadOnlyList<FlowSnap>?)flows[b] ?? Array.Empty<FlowSnap>(),
                Stores = (IReadOnlyList<StoreSnap>?)own[b] ?? Array.Empty<StoreSnap>(),
                Work = m.BWork[b] >= 0 ? WorkOf(m.BWork[b]) : null,
                TendSeats = m.BTend[b] >= 0 ? m.TSeats[m.BTend[b]] : 0,
                OperateSeats = m.BOperate[b] >= 0 ? m.OSeats[m.BOperate[b]] : 0,
                Operating = m.BOperate[b] >= 0 ? _oAt[m.BOperate[b]] : 0,
                OperateComing = m.BOperate[b] >= 0 ? _oCrew[m.BOperate[b]] - _oAt[m.BOperate[b]] : 0,
                Staff = m.BWork[b] is var sw and >= 0 ? SiteNumber(sw) : m.BOperate[b] >= 0 && !RunsAlone(m.BOperate[b]) ? Math.Min(Plan.StaffOf(m.BId[b]), m.OSeats[m.BOperate[b]]) : -1, Staffed = kept[b], PlaceCalls = m.BWork[b] is var cw and >= 0 ? SiteCalls(cw) : m.BOperate[b] is not (var cs and >= 0) || !_posed || PlaceCalls(cs, true), NoPower = m.BOperate[b] is var dk and >= 0 && NoPower(dk), NightStaff = m.BOperate[b] is var ns and >= 0 && _oNight[ns] > 0 ? _oNight[ns] : 0, NightStaffed = keptNight[b], Room = StoredSnap(b),
                Care = m.BOperate[b] is var co and >= 0 && LookedAfter(co) && !RunsAlone(co) ? (_oCare[co], SeatShare(co), m.OEmptyRun[co]) : null,
                Rounds = m.BOperate[b] is var al and >= 0 && RunsAlone(al) ? new RoundsSnap(m.OAlone[al], SeatShare(al), SinceVisitS(al) / 3600, m.OVisitEveryS[al] / 3600, m.OVisitSlowS[al] / 3600, m.OVisitStopS[al] / 3600, PlantHasWork(al)) : null,
                Wear = (IReadOnlyList<WearSnap>?)wearBy[b] ?? Array.Empty<WearSnap>(),
                Heat = volOf[b], Radiator = radOf[b], RampLeftH = rampH[b], Warm = warmOf != null && warmOf.TryGetValue(b, out var wu) ? wu : null, Cools = m.IsPanel(b) ? (m.BCools[b] >= 0 ? m.BName[m.BCools[b]] : "") : null, Dust = dustOf[b], Cleaning = cleanJob[b], Labels = m.Labels,
                UseKind = m.BUse[b] >= 0 ? (PlaceUse)(m.UServes[m.BUse[b]] + 1) : PlaceUse.None, UseSpots = m.BUse[b] >= 0 ? m.USeats[m.BUse[b]] : 0, Using = m.BUse[b] >= 0 ? _uAt[m.BUse[b]] : 0, UseHeld = m.BUse[b] >= 0 ? UseHeld(m.BSite[b], m.UServes[m.BUse[b]]) : PlaceHold.None,
                Trays = TraysOf(b),
                ViewOpen = m.BOpen[b],
                Beds = m.BPlace[b] >= 0 ? (int)Math.Round(m.PSeats[m.BPlace[b]]) : 0,
                BedsTaken = m.BPlace[b] >= 0 ? living[b] : 0,
                Hole = _hoB.Length > 0 && Array.IndexOf(_hoB, b) is var hole and >= 0 ? (_hoPhase[hole] != HoleBare ? (HolePhase)_hoPhase[hole] : m.BShut[b] ? HolePhase.Shut : HolePhase.Open) : null, ShutDown = ShutDown(b) || StoredAt(b) >= 0,
                Dismantle = WhyStays(b), HomeBunksLacking = m.BPlace[b] >= 0 && m.BIndoor[b] && StoredAt(b) < 0 ? BunksLackingIn(b, bunksFree) : 0, Fits = m.BFits[b], CoverM = Rates.CoverM(m.BDef[b]), BagsM = Rates.BagsM(m.BDef[b]), FlareShare = m.BIndoor[b] ? m.BFlareShare[b] : double.NaN, WorkInFlare = WorkInFlare(b), FlareStopped = FlareHold && m.BIndoor[b] && WorkInFlare(b) == false, ShieldGcm2 = m.BShieldGcm2[b], DoseMsvYr = m.BDoseMsvYr[b], OpenDoseMsvYr = m.OpenDoseMsvYr,
            });
        }

        int W = WorkKind.Names.Length;
        var colonists = new List<CrewMemberSnap>(_alive.Length);
        var errand = FetchSnapshot();
        double errandKg = FetchWaits()?.FetchKg ?? 0;   // a scoop of Mars: seen in their hands, on nobody's books
        for (int i = 0; i < _alive.Length; i++)
        {
            int a = m.BAirlock[_cAt[i]] >= 0 ? m.BAirlock[_cAt[i]] : m.SiteAirlock[_home[i]]; // the lock they are at or heading to, else the site's first
            colonists.Add(new CrewMemberSnap(i, _name[i], _alive[i], m.BId[HomeOf(i)], m.BId[AtOf(i)], m.BId[_cGoal[i]], DoingOf(i), _cOut[i],
                _cX0[i], _cY0[i], _cT0[i], _cX1[i], _cY1[i], _cT1[i], _nO2[i], _nWater[i], _nFood[i], _nSleep[i],
                a >= 0 ? m.BId[m.ABuilding[a]] : null)
            {
                Via = _cViaN[i] > 0 && _cPhase[i] == OnLeg ? _cVia.AsSpan(i * ViaMax * 2, 2 * _cViaN[i]).ToArray() : null,
                Hands = HandsOn(i),
                OutsideH = i < _outH.Length ? _outH[i] : 0, OutsideCapH = 1, OutsidePushed = i < _outPush.Length && _outPush[i], OutsidePay = i < _outPay.Length ? _outPay[i] : 0, Collapsed = i < _fell.Length && _fell[i], Ruin = i < _ruin.Length ? _ruin[i] : 0, HasShower = HasShower(i), OwnBed = OwnBed(i), Rested = RestedOf(i), OffTillS = DayOff(i) ? _offTill[i] : double.NaN,
                Load = _cJob[i] == JobCarry && i < _hTo.Length ? new LoadSnap(CD.Word(m.ResId[_hRes[i]]), _hKg[i], _hFrom[i], _hTo[i], _hWhy[i]) : null,
                CarryKg = Afoot(i) ? AfootKg(i) : _cCarry[i] > 0 ? _cCarry[i] : CartKg(i) > 0 ? CartKg(i) : errand is { Stage: FetchStage.Carrying } && errand.Who == i ? errandKg : 0, Scoops = errand is { Stage: FetchStage.Scooping } && errand.Who == i, JobFor = Afoot(i) ? m.BId[AtOf(i)] : _cFor[i] >= 0 ? m.BId[_cFor[i]] : null, Afoot = Afoot(i), Warm = _nWarm[i],
                SuitH = i < _suAir.Length ? _suAir[i] : SU("air_h"), SuitFullH = SU("air_h"), SuitDueH = SU("service_h") - (i < _suWorn.Length ? _suWorn[i] : 0), SuitLow = AirLow(i), AtBench = AtBench(i) ? _suAt[i] : (byte)0,
                NightGives = CD.Outside.Count > 0 ? RestPerH(i) * CD.Out("sleep_h") : 0,
                HomeK = m.BVolume[HomeOf(i)] >= 0 ? _volT[m.BVolume[HomeOf(i)]] : double.NaN,
                HasBed = _bed[i] >= 0, WorkSpeed = _alive[i] ? WorkSpeed(i) : 0, Napping = _cNap[i] && !OwnNight(i, _time), ShiftH = _cNight[i] ? _nightShiftH : 0, DoseMsv = _doseMsv[i],
                DoseRateMsvYr = _cOut[i] || _cPhase[i] == Riding || _cAt[i] < 0 ? m.OpenDoseMsvYr + FlareMsvYr(_time) * FlareShareOn(i) : m.BDoseMsvYr[_cAt[i]] + FlareMsvYr(_time) * FlareShareOn(i),
                FlareMsv = _cFlare[i], Sick = Sick(i),
                Mood = _mood[i], MoodTo = MoodTo(i), Feeling = WordOf(_mood[i]), Pulls = new ArraySegment<float>(_moodPull, i * MoodTerms, MoodTerms),
                LandedSol = _hereS[i] / m.SolS,
                BornSol = _bornS[i] >= 0 ? _bornS[i] / m.SolS : double.NaN, GrownSol = _bornS[i] >= 0 ? (_bornS[i] + ChildhoodS) / m.SolS : double.NaN, Child = _alive[i] && Child(i),
                DueSol = _alive[i] && _dueS[i] > 0 ? _dueS[i] / m.SolS : double.NaN,
                BadDayEndS = _alive[i] && BadDay(i) ? _badTill[i] : double.NaN,
                BadDayInSols = _alive[i] && !BadDay(i) && _lowS[i] > 0 ? Math.Max(0, Math.Max(m.Data.People.Num("bad_day_after_sols") - _lowS[i] / m.SolS, (_badRest[i] - _time) / m.SolS)) : double.NaN,
                Company = _nCompany[i], Comfort = _nComfort[i], Clean = _nClean[i], BuildSpeed = _alive[i] ? SpiritSpeed(i) : 0,
                Traits = m.Data.People.Of(_trait[2 * i], _trait[2 * i + 1]),
                ByYou = _cByYou[i] >= 0, Job = (CrewJob)_cJob[i], OrderWaiting = _cOrderKind[i] != OrderNone,
                NextMealH = LocalOf(i, NextMealH(i, _time)), BedH = LocalOf(i, _sleepFrom), OwnTime = _alive[i] && OwnTime(i, _time),
                Priorities = _cPrio.Length >= (i + 1) * W ? new ArraySegment<byte>(_cPrio, i * W, W) : Array.Empty<byte>(),
                OrderAt = OrderPoint(i), ToSpot = _cSpot[i] && _cJob[i] == JobGo, SurveyShare = _cSpot[i] && _cJob[i] == JobGo ? SurveyShare(i, _time) : -1, Checks = _cJob[i] == JobGo && !_cSpot[i] && _cFor[i] >= 0 ? CheckAt(_cFor[i]) : null,
                OrderForId = _cOrderFor[i] >= 0 ? m.BId[_cOrderFor[i]] : null,
                SeatId = PlaceNow(i).Plant, SiteSeatId = PlaceNow(i).Site, PostId = SeatOf(i) < 0 && _cSite[i] < 0 && PostOf(i) is var po and >= 0 ? m.BId[po] : null,
                Death = _cDiedOf[i] == 0 ? null : new DeathSnap((DeathCause)_cDiedOf[i], _cDiedT[i] / m.SolS, _cDiedAt[i], _cDiedVal[i], _cDiedLine[i]),
                LastOrder = _cEndWhy[i] == 0 ? null : new OrderEndSnap((OrderEndWhy)_cEndWhy[i], _cEndName[i], _cEndT[i] / m.SolS, (CrewJob)_cEndJob[i]) { BuildingId = _cEndFor[i] >= 0 && _cEndFor[i] < m.BuildingCount ? m.BId[_cEndFor[i]] : null },
            });
        }
        var d0 = m.Data;
        double solsNow = _time / m.SolS;
        double ls = Rates.Ls(d0, solsNow);
        double cosZ = Solar.CosZenith(d0.Law("latitude"), ls, d0.Law("obliquity"), LocalHour);
        double az = Solar.AzimuthDeg(d0.Law("latitude"), ls, d0.Law("obliquity"), LocalHour);
        double sun = Rates.SunW(d0, solsNow, LocalHour) * _insolation;   // under a dust storm's scalar, as the generators see it
        double batCap = 0;
        for (int i = 0; i < m.StoreCount; i++) if (m.ResKind[m.SRes[i]] == ResourceKind.Energy && m.NetOwner[m.SNet[i]] < 0) batCap += m.SCap[i];   // the base's own, as BatteryFrac

        var cuts = new List<CutSnap>();
        for (int k = 0; _posed && k < _r.CutCount; k++)
        {
            var c = _r.Cuts[k];
            if (m.ResKind[m.NetRes[c.Net]] is ResourceKind.Data or ResourceKind.Heat) continue;   // calls and results wait their turn: LinkSnap tells it
            int lacks = m.NetRes[c.LimitNet >= 0 && Map(c.Reason) == CutWhy.InputShort ? c.LimitNet : c.Net];
            cuts.Add(new CutSnap(m.BId[c.Owner], m.DPart[c.Demand], m.ResId[m.NetRes[c.Net]], m.Spine.Bands[c.Band],
                c.Asked / dt, c.Got / dt, Map(c.Reason), Map(c.Cause), c.LimitNet >= 0 ? m.ResId[m.NetRes[c.LimitNet]] : null)
                { Spare = SpareLamps(c.Demand) && lacks == m.ResPower || NobodyWaits(c.Demand, lacks), StepAt = StepOf(c, out double back, out double charges), BackAt = back, ChargesTo = charges, KeptKg = lacks != m.ResPower && (c.Reason == CutReason.BatteryFloor || c.Cause == CutReason.BatteryFloor) ? KeptForCrewKg(c.LimitNet >= 0 && Map(c.Reason) == CutWhy.InputShort ? c.LimitNet : c.Net, c.Band) : 0 });
        }

        var stores = new List<StoreSnap>();
        for (int r = 0; r < m.ResId.Length; r++)
        {
            if (m.ResKind[r] is ResourceKind.Data or ResourceKind.Heat) continue;
            double level = 0, cap = 0; bool any = false;
            for (int i = 0; i < m.StoreCount; i++)
            {
                if (m.SRes[i] != r) continue;
                any = true;
                // a field building's own tank or battery is not the colony's: its water counts once it is hauled into the base
                if (m.NetOwner[m.SNet[i]] >= 0) continue;
                level += _level[i]; if (!m.SAir[i]) cap += m.SCap[i];
            }
            if (any) stores.Add(new StoreSnap(m.ResId[r], m.Data.Resources[m.ResId[r]].Name, level, Shown(cap)));
        }

        var air = new List<AirSnap>();
        for (int s = 0; s < m.SiteId.Length; s++)
        {
            int no2 = m.SiteNet[s, m.ResO2], nco2 = m.SiteNet[s, m.ResCo2], nn2 = m.SiteNet[s, m.ResN2];
            if (m.NetVolume[no2] <= 0) continue;
            air.Add(new AirSnap(m.SiteId[s],
                Gas.PressurePa(NetLevelNow(no2), m.NetVolume[no2], tempK, m.ResMolar[m.ResO2], gasR) / 1000,
                Gas.PressurePa(NetLevelNow(nco2), m.NetVolume[nco2], tempK, m.ResMolar[m.ResCo2], gasR) / 1000,
                Gas.PressurePa(NetLevelNow(nn2), m.NetVolume[nn2], tempK, m.ResMolar[m.ResN2], gasR) / 1000,
                m.NetVolume[no2]));
        }

        double minO2 = 1, minW = 1, minF = 1, minS = 1, sumS = 0, minWarm = 1; int alive = 0;
        for (int i = 0; i < _alive.Length; i++)
        {
            if (!_alive[i]) continue;
            alive++;
            minWarm = Math.Min(minWarm, _nWarm[i]);
            minO2 = Math.Min(minO2, _nO2[i]); minW = Math.Min(minW, _nWater[i]); minF = Math.Min(minF, _nFood[i]);
            minS = Math.Min(minS, _nSleep[i]); sumS += _nSleep[i];
        }

        // the outside column split by its sign: what left (vents, leaks, spills) and what intakes took in from Mars (dug regolith, Mars CO2)
        double ventedKg = 0, takenKg = 0;
        for (int v = 0; v < m.VentLabels.Length; v++)
        {
            if (m.VentLabels[v].StartsWith("intake_", StringComparison.Ordinal)) takenKg -= _vented[v]; else ventedKg += _vented[v];
        }
        double massNow = MassNow();
        var ledger = new LedgerSnap(ventedKg, massNow + _vented.Sum() - _mass0 - _massRounding - _landedKg,
            _eGen, EnergyError())
        {
            MassTakenInKg = takenKg, MassLandedKg = _landedKg,
            MsEarned = _msIn, MsSpent = _msOut, MsHeld = MsNow(), MsError = MsError(),
        };

        var (homeNightW, nightWallW, nightMadeW, nightH, pipedW) = HomeNights();
        return new ColonySnapshot
        {
            Way = m.Way, IceHunt = Plan.IceHunt, IceAim = Plan.IceAim, SandHunt = Plan.SandHunt, PowerMode = Mode.Id, BandCharges = Mode.ChargeFirst,
            Upgrades = m.UpgradesAll, Covers = m.Covers, HomeNightW = homeNightW, NightH = nightH, NightWallW = nightWallW, PipedMeanW = pipedW, NightMadeW = nightMadeW, PowerDraws = PowerDraws(), PowerCutSince = CutSinceSol(),
            Stocks = StockSnapshot(), Log = LogSnapshot(), LastStorm = StormReportSnapshot(), WindKinds = WindKinds(), WaterStandard = Plan.StandardOf("water"), FoodStandard = Plan.StandardOf("food"), TimeS = _time, Sol = _time / m.SolS, SolS = m.SolS, LocalHour = LocalHour, DoseLimitMsv = m.DoseLimitMsv,
            Bands = m.Spine.Bands, BandNames = m.Spine.BandNames, BandFloors = Mode.Floor,
            Buildings = buildings, Ground = KnownGround(), OldPads = _oldPads.Length == 0 ? Array.Empty<LevelPad>() : _oldPads.Chunk(5).Select(p => new LevelPad(p[0], p[1], p[2], p[3], p[4])).ToArray(), Scout = WithRides(ScoutPicture()), Vehicles = VehicleSnaps(), Sites = ExpeditionSnaps(), Roads = Roads(), Feet = Feet(), Worn = WornPicture(), Tracks = TracksPicture(), Cuts = cuts, Stores = stores, Air = air,
            Crew = new CrewSnap(alive, _dead, minO2, minW, minF, minS, alive > 0 ? sumS / alive : 0) { MinWarm = minWarm, Mood = _moodMean, Feeling = WordOf(_moodMean), LowMoods = _moodLow, MoodCause = (MoodTerm)_moodCause, MoodCauseN = _moodCauseN, BadDays = _badDays, BirthHold = BirthHeldBy(out string birthWhy), BirthWhy = birthWhy, Children = Enumerable.Range(0, _alive.Length).Count(i => _alive[i] && Child(i)),
                BabyBunksShort = Math.Max(0, _siteAlive[0] + DueWithin(0, m.Data.People.Num("birth_bunk_hold_sols") * m.SolS) - BunksOn(0)) },
            Ledger = ledger,
            BatteryFrac = BatteryFrac(),
            GenerationW = _genW, LoadW = _loadW,
            TickS = dt, Colonists = colonists,
            SunElevationDeg = Math.Asin(Math.Clamp(cosZ, -1, 1)) * 180 / Math.PI, SunAzimuthDeg = az, SunlightWm2 = sun,
            BatteryCapacityJ = batCap,
            LayoutVersion = _layoutVersion,
            Earth = EarthSnapshot(), Storms = StormSnapshot(), Flare = FlareSnapshot(), Link = LinkSnapshot(), Holes = HoleSnapshot(), Mended = MendedSnapshot(), PatchKits = PatchKitCount(), RoomO2KgM3 = m.RoomO2KgM3, RoomN2KgM3 = m.RoomN2KgM3, RoomKeepN2Kg = m.Data.People.Num("new_room_keep_n2_kg"), Labels = m.Labels, Tech = TechPicture(),
            Volumes = volumes, OutsideK = _outsideK,
            SparesKg = sparesKg, SparesPerRepairKg = perRepair,
            RepairsOpen = repairsOpen, CleaningsOpen = cleaningsOpen, PartsBroken = broken,
            HeatInJ = _heatIn, HeatErrorJ = HeatError(),
        };
    }

    JobSnap JobOf(int j)
    {
        var m = M;
        int fetching = 0;
        for (int i = 0; i < _alive.Length; i++) if (_alive[i] && _cTask[i] == j && _cJob[i] == JobSpares) fetching++;
        double pad = m.SiteSparesPad[m.JSite[j]] >= 0 ? NetLevelNow(m.SiteNet[m.JSite[j], m.ResSpares]) : 0;
        return new JobSnap(_jSpares[j], m.JSparesKg[j], pad, _jDone[j], m.JWorkS[j], _jCrew[j], _jWorkers[j], fetching) { StormHeld = JobHeldOutside(j), OnFoot = m.BFar[m.JBuilding[j]] && NoRover(m.JSite[j], SparesShort(j) > KitEps) is var why and not 2 ? why : (byte)0 };
    }

    WorkSnap WorkOf(int w)
    {
        var m = M;
        int b = m.WBuilding[w];
        int td = m.WToolDemand[w];
        double asked = _posed ? _p.DFull[td] / m.Dt : 0, got = _posed ? _r.Grant[td] / m.Dt : 0;
        double have = 0, need = 0, crate = 0; int haul = 0, wait = 0;
        var mats = new List<MaterialSnap>(m.WMatEnd[w] - m.WMatStart[w]);
        for (int k = m.WMatStart[w]; k < m.WMatEnd[w]; k++)
        {
            bool piped = m.MAir[k] >= 0;
            double at = piped ? AirPipeHoldsKg(k) : Math.Max(0, ForSiteKg(k));
            have += _mHave[k]; need += m.MCap[k]; haul += _mHaulers[k]; wait += _mWaiting[k];
            if (m.MIsKit[k]) crate = m.MCrate[k];
            else if (crate == 0) crate = m.MCrate[k];
            string r = m.ResId[m.MRes[k]];
            mats.Add(new MaterialSnap(r, m.Data.Resources[piped ? m.ResId[m.MAir[k]] : r].Name, m.MIsKit[k], _mHave[k], m.MCap[k], at, m.MSource[k] >= 0, m.MSource[k] >= 0 ? m.BName[m.MSource[k]] : null,
                _mHaulers[k], _mWaiting[k], _mInflight[k]) { Piped = piped, LoadKg = Load(k), KitClaimed = m.MIsKit[k] && !_mKitOk[k] && at > KitEps });
        }
        var queue = WorkQueue();
        int lined = 0;
        for (int k = m.SiteWorkStart[m.WSite[w]]; k < m.SiteWorkStart[m.WSite[w] + 1]; k++) if (_workPlace[queue[k]] > 0) lined++;
        bool inflight = false;
        for (int k = m.WMatStart[w]; k < m.WMatEnd[w]; k++) if (_mInflight[k] > 0) inflight = true;
        return new WorkSnap(m.WDown[w], have, need, crate, _bDone[b], m.WNeedS[w],
            _wWorkers[w], m.WSeats[w], haul + (inflight ? CarryingFor(b) : 0), wait, _wBuilders[w], asked, got,
            m.Spine.Bands[_posed ? _p.DBand[td] : m.DBandBase[td]])
        {
            MoveFrom = m.WDown[w] ? null : MovedFrom(m.BId[b]), MoveTo = m.WDown[w] ? MovedTo(m.BId[b]) : null, CanResite = CanResite(b),
            Place = _workPlace[w], Queue = lined, First = _workFirst[w],
            Materials = mats, Ride = RideNow(b), OnFoot = m.BRide[b] && !m.BField[b] ? WalksFar(b) : (byte)0, Strip = m.BState[b] == LayoutEntry.Stripping, Back = m.WDown[w] && m.BDef[b].Fit == null ? Yield(b, m.BFits[b]) : null,
            DigM3 = m.WDown[w] ? 0 : m.Data.Buildings[m.BKind[b]].Cost.DigM3,
            DigS = m.WDown[w] ? 0 : m.Data.Buildings[m.BKind[b]].Cost.DigM3 / m.Data.Crew.Need("dig_m3_per_crew_h") * 3600,
            LevelS = m.WDown[w] ? 0 : m.BLevelS[b], Places = SitePlaces(w), CrowdShare = _crowdShare, HaulS = HaulLeftS(w), SolWorkH = m.Data.Crew.Need("site_work_h_per_sol"),
            SpoilKg = m.WSpoilKg[w], SpoilDoneKg = m.WNeedS[w] > 0 ? m.WSpoilKg[w] * Math.Min(1, _bDone[b] / m.WNeedS[w]) : 0,
        };
    }

    /// <summary>What carrying the rest to a site takes one pair of hands (s): the trips still to make, there and back, and the loading.</summary>
    double HaulLeftS(int w)
    {
        var m = M;
        int b = m.WBuilding[w];
        double all = 0;
        if (m.WDown[w]) return 0;
        for (int k = m.WMatStart[w]; k < m.WMatEnd[w]; k++)
        {
            if (m.MAir[k] >= 0 || m.MSource[k] is var from && from < 0 || m.MCrate[k] <= 0) continue;
            double dx = m.BX[b] - m.BX[from], dy = m.BY[b] - m.BY[from];
            all += Math.Ceiling(MatRoom(k) / m.MCrate[k] - 1e-6) * (2 * CD.HandsS(m.MCrate[k]) + 2 * Math.Sqrt(dx * dx + dy * dy) / _walkSpeed);
        }
        return all;
    }

    int CarryingFor(int b)
    {
        int n = 0;
        for (int i = 0; i < _alive.Length; i++) if (_alive[i] && _cFor[i] == b && _cCarry[i] > 0) n++;
        return n;
    }

    /// <summary>Last tick's flows per building, read from the solver's grants, the converters' runs, the generators and the stores.</summary>
    List<FlowSnap>?[] BuildingFlows()
    {
        var m = M;
        double dt = m.Dt;
        var f = new List<FlowSnap>?[m.BuildingCount];
        void Add(int b, string part, string res, double perS, bool vent = false)
        {
            if (Math.Abs(perS) < 1e-15 || m.Data.Resources.TryGetValue(res, out var rd) && rd.Kind is ResourceKind.Data or ResourceKind.Heat) return;
            (f[b] ??= new List<FlowSnap>()).Add(new FlowSnap(part, res, perS, vent));
        }
        if (!_posed) return f;
        for (int d = 0; d < m.DemandCount; d++)
            Add(m.DOwner[d], m.DPart[d], m.ResId[m.NetRes[m.DNet[d]]], -_r.Grant[d] / dt);
        for (int c = 0; c < m.ConvCount; c++)
        {
            double run = _r.ConvRun[c];
            if (run <= 0) continue;
            for (int k = 0; k < m.COutCount[c]; k++)
            {
                int o = m.COutStart[c] + k, n = m.COutNet[o];
                Add(m.CBuilding[c], m.CName[c], n < 0 ? m.VentLabels[m.COutVent[o]] : m.ResId[m.NetRes[n]], run * m.COutRate[o] * Yield(c), n < 0);
            }
        }
        for (int s = 0; s < m.SiteId.Length; s++)
        {
            int alive = _siteAlive[s];
            if (alive == 0 || m.CrewDemandO2[s] < 0) continue;
            int owner = m.DOwner[m.CrewDemandO2[s]];
            double gO2 = Share(m.CrewDemandO2[s]), gW = Share(m.CrewDemandWater[s]), gF = Share(m.CrewDemandFood[s]);
            Add(owner, "Bodies", "co2", alive * (gO2 * m.CrewO2 + gF * Portion * m.CrewCo2FromFood));
            Add(owner, "Bodies", "water_dirty", alive * (gW * m.CrewWater + gF * m.CrewMetabolicWater));
            Add(owner, "Bodies", "waste", alive * gF * m.CrewSolids);
        }
        for (int g = 0; g < m.GBuilding.Length; g++) Add(m.GBuilding[g], "Generator", "power", _genWBy[g]);
        for (int i = 0; i < m.StoreCount; i++)
        {
            if (m.ResKind[m.SRes[i]] != ResourceKind.Energy) continue;
            double delta = (_level[i] - _levelBefore[i]) / dt;
            int n = m.SNet[i];
            if (delta > 0) Add(m.SBuilding[i], "Charging", "power", -delta / m.NetEffIn[n]);
            else if (delta < 0) Add(m.SBuilding[i], "Discharging", "power", -delta * m.NetEffOut[n]);
        }
        return f;
    }

    /// <summary>The share of the heat in the site's pipe its rooms take now.</summary>
    double PipeUsed(int site) => M.ResHeat >= 0 && M.SiteNet[site, M.ResHeat] is var n && _posed && _p.Free[n] > 0 ? Math.Clamp(_r.FromFree[n] / _p.Free[n], 0, 1) : 0;

    double BatteryFrac()
    {
        double level = 0, cap = 0;
        for (int i = 0; i < M.StoreCount; i++)
            if (M.ResKind[M.SRes[i]] == ResourceKind.Energy && M.NetOwner[M.SNet[i]] < 0) { level += _level[i]; cap += M.SCap[i]; }
        return cap > 0 ? level / cap : 0;
    }

    /// <summary>What a forecast watches: the worst site for each clock.</summary>
    public Probe Probe()
    {
        var m = M;
        double gasR = m.Data.Law("gas_constant"), tempK = m.Data.Law("cabin_temp");
        double minO2 = double.MaxValue, maxCo2 = 0, minWater = double.MaxValue, minFood = double.MaxValue;
        int alive = AliveCount;
        for (int s = 0; s < m.SiteId.Length; s++)
        {
            if (m.SiteHome[s] < 0) continue;
            int no2 = m.SiteNet[s, m.ResO2], nco2 = m.SiteNet[s, m.ResCo2];
            minO2 = Math.Min(minO2, Gas.PressurePa(NetLevelNow(no2), m.NetVolume[no2], tempK, m.ResMolar[m.ResO2], gasR) / 1000);
            maxCo2 = Math.Max(maxCo2, Gas.PressurePa(NetLevelNow(nco2), m.NetVolume[nco2], tempK, m.ResMolar[m.ResCo2], gasR) / 1000);
            // a site's store feeds its own crew only: read it as what the whole colony would hold if everyone had as much a head,
            // so one small site is never measured against all the crew's need (one home site: its store, as it is)
            if (_siteAlive[s] == 0 && alive > 0) continue;
            double whole = alive > 0 ? (double)alive / _siteAlive[s] : 1;
            minWater = Math.Min(minWater, NetLevelNow(m.SiteNet[s, m.ResWaterClean]) * whole);
            minFood = Math.Min(minFood, NetLevelNow(m.SiteNet[s, m.ResFood]) * whole);
        }
        double minBat = double.MaxValue;
        for (int n = 0; n < m.NetCount; n++)
            if (m.NetRes[n] == m.ResPower && m.NetCap[n] > 0 && m.NetOwner[n] < 0) minBat = Math.Min(minBat, NetLevelNow(n) / m.NetCap[n]);
        double minK = double.NaN, maxK = double.NaN;
        for (int s = 0; s < m.SiteId.Length; s++)
        {
            int v = m.SiteHomeVolume[s];
            if (v < 0 || _siteAlive[s] == 0 || RoomEmpty(v)) continue;   // the main hab stands empty while everybody sleeps in the quarters: its cold harms nobody
            Feels(_volT[v]);
        }
        for (int v = 0; v < m.VolumeCount && v < _volBeds.Length; v++) if (_volBeds[v] > 0) Feels(_volT[v]);
        void Feels(double t)
        {
            if (!(t >= minK)) minK = t;
            if (!(t <= maxK)) maxK = t;
        }
        int broken = 0;
        for (int k = 0; k < m.WearCount; k++) if (_wear[k] <= 0 && m.BState[m.WpBuilding[k]] == LayoutEntry.Standing) broken++;
        double spares = 0;
        for (int i = 0; i < m.StoreCount; i++) if (m.SRes[i] == m.ResSpares) spares += _level[i];
        int floorBands = 0;
        if (_posed)
            for (int i = 0; i < _r.CutCount; i++)
            {
                ref readonly var cut = ref _r.Cuts[i];
                if (m.NetRes[cut.Net] == m.ResPower && m.NetOwner[cut.Net] < 0 && (cut.Reason == CutReason.BatteryFloor || cut.Cause == CutReason.BatteryFloor)) floorBands |= 1 << cut.Band;
            }
        return new Probe(minO2, maxCo2, minWater, minFood, minBat == double.MaxValue ? 0 : minBat, minK, maxK, broken)
            { SparesKg = spares, RepairKg = m.CommonRepairKg, FloorBands = floorBands };
    }

    /// <summary>The buildings whose power the battery floor cut this tick in band b (as Probe.FloorBands), by id, each once.
    /// For the forecast: read only the first time a band hits its floor ahead.</summary>
    public List<string> FloorCutIds(int band)
    {
        var m = M;
        var names = new List<string>();
        if (!_posed) return names;
        for (int i = 0; i < _r.CutCount; i++)
        {
            ref readonly var cut = ref _r.Cuts[i];
            if (cut.Band != band || m.NetRes[cut.Net] != m.ResPower || (cut.Reason != CutReason.BatteryFloor && cut.Cause != CutReason.BatteryFloor)) continue;
            string n = m.BId[cut.Owner];
            if (!names.Contains(n)) names.Add(n);
        }
        return names;
    }

    /// <summary>The spine's band names, top first.</summary>
    public IReadOnlyList<string> BandNames => M.Spine.Bands;

    /// <summary>The homes band's index: a night whose battery floor cuts it (or a band above it) ran short.</summary>
    public int HomesBand => M.Spine.BandIndex("homes");

    /// <summary>The power the solver gave the bands under one this tick (W), for the forecast's near nights.</summary>
    public double PowerUnderBand(int band)
    {
        var m = M; double j = 0;
        for (int d = 0; d < m.DemandCount; d++)
            if (_dBand[d] > band && m.NetRes[m.DNet[d]] == m.ResPower && m.NetOwner[m.DNet[d]] < 0) j += _r.Grant[d];
        return j / m.Dt;
    }

    /// <summary>The power this band and the ones over it got this tick (W), and whether any of them was cut: for the forecast's storm.</summary>
    public (double W, bool Cut) PowerDownTo(int band)
    {
        var m = M; double j = 0; bool cut = false;
        for (int d = 0; d < m.DemandCount; d++)
            if (_dBand[d] <= band && m.NetRes[m.DNet[d]] == m.ResPower && m.NetOwner[m.DNet[d]] < 0) j += _r.Grant[d];
        for (int i = 0; i < _r.CutCount && !cut; i++)
        {
            ref readonly var c = ref _r.Cuts[i];
            cut = _dBand[c.Demand] <= band && m.NetRes[c.Net] == m.ResPower && m.NetOwner[c.Net] < 0 && c.Asked > c.Got;
        }
        return (j / m.Dt, cut);
    }

    /// <summary>How many nights ahead count as near (hints.json near_nights_sols), for the forecast.</summary>
    public double NearNightsSols => M.Data.Hints.NearNightsSols;

    /// <summary>Adds what the last tick made and used of each resource (kg, J), by its index in <see cref="ResourceIds"/>: a regulator that hands tank gas to
    /// the cabin makes nothing. breathed: the O₂ the crew took. For the forecast's first sol.</summary>
    public void Tally(double[] made, double[] used, ref double breathed)
    {
        var m = M;
        for (int d = 0; d < m.DemandCount; d++)
        {
            int res = m.NetRes[m.DNet[d]];
            used[res] += _r.Grant[d];
            if (m.DKind[d] == 2 && res == m.ResO2) breathed += _r.Grant[d];
        }
        for (int c = 0; c < m.ConvCount; c++)
        {
            double run = _r.ConvRun[c] * Yield(c) * m.Dt;
            if (run <= 0) continue;
            bool handsOn = false;   // tank gas let into the cabin
            for (int k = 0; k < m.CInCount[c] && !handsOn; k++) handsOn = m.CInRes[m.CInStart[c] + k] is var r and >= 0 && m.ResId[r].EndsWith("_bottled", StringComparison.Ordinal);
            for (int k = 0; k < m.COutCount[c] && !handsOn; k++)
                if (m.COutNet[m.COutStart[c] + k] is var n and >= 0) made[m.NetRes[n]] += run * m.COutRate[m.COutStart[c] + k];
        }
    }
    public IReadOnlyList<string> ResourceIds => M.ResId;

    /// <summary>The spare parts repairs fetched last tick (kg), and all the workshops ever made: seldom enough that one sol says nothing.</summary>
    public double SparesFetchedKg { get { double kg = 0; foreach (int d in M.SiteSparesDemand) if (d >= 0) kg += _r.Grant[d]; return kg; } }
    public double SparesMadeKg => _made[M.ResSpares];
    public string SparesId => M.ResId[M.ResSpares];

    /// <summary>The sun is over the horizon, for the forecast's first night.</summary>
    public bool SunUp => Rates.SunElevationDeg(M.Data, _time / M.SolS, LocalHour) > 0;

    /// <summary>What most of the colonists who died after a moment died of. For the forecast's end.</summary>
    public DeathCause MainDeathCause(double afterS)
    {
        Span<int> n = stackalloc int[Enum.GetValues<DeathCause>().Length];
        for (int i = 0; i < _cDiedOf.Length; i++) if (_cDiedOf[i] != 0 && _cDiedT[i] > afterS) n[_cDiedOf[i]]++;
        int best = 0;
        for (int k = 1; k < n.Length; k++) if (n[k] > n[best]) best = k;
        return (DeathCause)best;
    }

    /// <summary>What one more empty home of each kind draws through a night (W): its walls at the comfort floor against the mean cold of the
    /// hours without sun, and how many hours those are.</summary>
    (Dictionary<string, double> W, Dictionary<string, double> Walls, Dictionary<string, double> Made, double NightH, double PipedW) HomeNights()
    {
        var m = M; var d = m.Data;
        double sols = _time / m.SolS, ls = Rates.Ls(d, sols), cold = 0, all = 0; int dark = 0; var hours = new List<int>();
        for (int h = 0; h < 24; h++)
        {
            all += Rates.OutsideK(d, sols, h + 0.5) / 24;
            if (Solar.CosZenith(d.Law("latitude"), ls, d.Law("obliquity"), h + 0.5) > 0) continue;
            cold += Rates.OutsideK(d, sols, h + 0.5); dark++; hours.Add(h);
        }
        var w = new Dictionary<string, double>(StringComparer.Ordinal); var walls = new Dictionary<string, double>(StringComparer.Ordinal);
        var made = NightMadeW(hours);
        // what the rooms on the heat pipe take, and by night what is left in it for one more: that much of a new room's heat costs no power
        double Loses(int v, double outK) => Math.Max(0, m.VUA[v] * (m.Spine.Heat.ComfortFloorK - Rates.WallsSeeK(outK, m.GroundMeanK, m.VDamp[v])));
        double piped = 0, taken = 0, left = 0;
        for (int v = 0; v < m.VolumeCount; v++)
            if (m.VDemandPipe[v] >= 0 && m.Nav.WithHome(m.VBuilding[v])) { piped += Math.Max(0, Loses(v, all) - _volMachW[v] - _volCrewW[v]); if (dark > 0) taken += Loses(v, cold / dark); }
        for (int g = 0; g < m.GBuilding.Length; g++) left += PipedW(g);
        left = Math.Max(0, left - taken);
        if (dark == 0) return (w, walls, made, 0, piped);
        cold /= dark;
        foreach (var def in m.Data.Buildings.Values)
            if (def.Parts.FirstOrDefault(p => p.Type == PartType.Heat) is { } heat && heat.Get("wall_m2", 0) > 0)
            {
                walls[def.Id] = Math.Max(0, -left + Rates.WallUA(d, def, heat) * (m.Spine.Heat.ComfortFloorK - Rates.WallsSeeK(cold, m.GroundMeanK, Rates.CoverDamping(d, Rates.CoverM(def)))));
                if (def.IsHome) w[def.Id] = walls[def.Id];
            }
        return (w, walls, made, dark, piped);
    }

    /// <summary>For a what-if forecast on a copy only: switch a building off (as the player's Switch off), to see what its loss leads to.</summary>
    public void SwitchOffForCheck(string buildingId) => Plan.Give(new MarsColony.Plan.SwitchOrder(buildingId, false));

    /// <summary>Every broken part now: its name, its building's id, and whether its site's pad lacks the spares a repair takes.
    /// For the forecast, read only when the count of broken parts rises.</summary>
    public List<(string Part, string BuildingId, bool NoSpares)> BrokenNow()
    {
        var m = M;
        var list = new List<(string, string, bool)>();
        for (int k = 0; k < m.WearCount; k++)
        {
            if (_wear[k] > 0 || m.BState[m.WpBuilding[k]] != LayoutEntry.Standing) continue;
            int s = m.BSite[m.WpBuilding[k]];
            list.Add((m.WpName[k], m.BId[m.WpBuilding[k]], NetLevelNow(m.SiteNet[s, m.ResSpares]) < m.WpSparesKg[k] - KitEps));
        }
        return list;
    }

    public double ColdHarmK => _coldHarmK;
    public double HotHarmK => _hotHarmK;

    public double HypoxiaKpa => _hypoxiaPa / 1000;
}

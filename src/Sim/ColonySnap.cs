using MarsColony.Data;
using MarsColony.Laws;
using MarsColony.Snapshot;
using MarsColony.Solver;

namespace MarsColony.Sim;

public sealed partial class Colony
{
    static CutWhy Map(CutReason r) => r switch
    {
        CutReason.Short => CutWhy.Short,
        CutReason.BatteryFloor => CutWhy.BatteryFloor,
        CutReason.StoreRate => CutWhy.StoreRate,
        CutReason.MinLoad => CutWhy.MinLoad,
        CutReason.InputShort => CutWhy.InputShort,
        _ => CutWhy.None,
    };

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
            int b = m.CBuilding[c];
            (parts[b] ??= new List<PartRunSnap>()).Add(new PartRunSnap(m.CName[c], _posed ? _r.ConvRun[c] : 0, _posed ? _p.ConvWant[c] : 0));
        }
        var flows = BuildingFlows();
        var own = new List<StoreSnap>?[m.BuildingCount];
        for (int i = 0; i < m.StoreCount; i++)
        {
            if (m.SAir[i]) continue;
            string r = m.ResId[m.SRes[i]];
            (own[m.SBuilding[i]] ??= new List<StoreSnap>()).Add(new StoreSnap(r, m.Data.Resources[r].Name, _level[i], m.SCap[i]));
        }
        // the band a bump moves: the first part of the building outside life support (nothing bumps into or out of it)
        var bumpBase = Enumerable.Repeat(-1, m.BuildingCount).ToArray();
        for (int d = 0; d < m.DemandCount; d++)
            if (m.DBandBase[d] != 0 && m.DKind[d] != 2 && bumpBase[m.DOwner[d]] < 0) bumpBase[m.DOwner[d]] = m.DBandBase[d];
        var tenders = new int[m.BuildingCount];
        for (int i = 0; i < _alive.Length; i++)
            if (_alive[i] && _cJob[i] == JobTend && _cPhase[i] == AtPlace && _cAt[i] == _cFor[i]) tenders[_cFor[i]]++;
        if (m.WorkCount > 0) CountWork(); // the counts as they stand now (the step's own were taken before the colonists moved)
        var buildings = new List<BuildingSnap>(m.BuildingCount);
        for (int b = 0; b < m.BuildingCount; b++)
        {
            int bump = Plan.BumpOf(m.BId[b]);
            string? bumped = bumpBase[b] < 0 ? null : m.Spine.Bands[Math.Clamp(bumpBase[b] + bump, 1, m.Bands - 1)];
            buildings.Add(new BuildingSnap(m.BId[b], m.BKind[b], m.BName[b], m.SiteId[m.BSite[b]], m.Spine.Bands[m.BBand[b]],
                bump, run[b], _condition[b], WornOut(b), power[b],
                (IReadOnlyList<PartRunSnap>?)parts[b] ?? Array.Empty<PartRunSnap>())
            {
                X = m.BX[b], Y = m.BY[b], RotDeg = m.BRot[b], HalfX = m.BHalfX[b], HalfY = m.BHalfY[b], Indoor = m.BIndoor[b],
                Off = Plan.IsOff(m.BId[b]), Switchable = m.BSwitchable[b], BumpedBand = bumped,
                Flows = (IReadOnlyList<FlowSnap>?)flows[b] ?? Array.Empty<FlowSnap>(),
                Stores = (IReadOnlyList<StoreSnap>?)own[b] ?? Array.Empty<StoreSnap>(),
                Work = m.BWork[b] >= 0 ? WorkOf(m.BWork[b]) : null,
                TendSeats = m.BTend[b] >= 0 ? m.TSeats[m.BTend[b]] : 0, Tending = tenders[b],
            });
        }

        var colonists = new List<CrewMemberSnap>(_alive.Length);
        for (int i = 0; i < _alive.Length; i++)
        {
            int a = m.SiteAirlock[_home[i]];
            colonists.Add(new CrewMemberSnap(i, _name[i], _alive[i], m.BId[m.SiteHome[_home[i]]], m.BId[_cAt[i]], m.BId[_cGoal[i]], DoingOf(i), _cOut[i],
                _cX0[i], _cY0[i], _cT0[i], _cX1[i], _cY1[i], _cT1[i], _nO2[i], _nWater[i], _nFood[i], _nSleep[i],
                a >= 0 ? m.BId[m.ABuilding[a]] : null)
            { CarryKg = _cCarry[i], JobFor = _cFor[i] >= 0 ? m.BId[_cFor[i]] : null });
        }
        var d0 = m.Data;
        double solsNow = _time / m.SolS;
        double ls = Solar.Ls(solsNow, d0.Law("start_ls"), d0.Law("sols_per_year"), d0.Law("eccentricity"), d0.Law("ls_perihelion"));
        double cosZ = Solar.CosZenith(d0.Law("latitude"), ls, d0.Law("obliquity"), LocalHour);
        double az = Solar.AzimuthDeg(d0.Law("latitude"), ls, d0.Law("obliquity"), LocalHour);
        double au = Solar.DistanceAu(ls, d0.Law("semi_major_axis"), d0.Law("eccentricity"), d0.Law("ls_perihelion"));
        double sun = Solar.Horizontal(cosZ, au, d0.Law("solar_constant"), d0.Law("clear_tau"), d0.Law("diffuse_share"), d0.Law("flux_normalisation"));
        double batCap = 0;
        for (int i = 0; i < m.StoreCount; i++) if (m.ResKind[m.SRes[i]] == ResourceKind.Energy) batCap += m.SCap[i];

        var cuts = new List<CutSnap>();
        for (int k = 0; _posed && k < _r.CutCount; k++)
        {
            var c = _r.Cuts[k];
            cuts.Add(new CutSnap(m.BId[c.Owner], m.BName[c.Owner], m.DPart[c.Demand], m.ResId[m.NetRes[c.Net]], m.Spine.Bands[c.Band],
                c.Asked / dt, c.Got / dt, Map(c.Reason), Map(c.Cause), c.LimitNet >= 0 ? m.ResId[m.NetRes[c.LimitNet]] : null));
        }

        var stores = new List<StoreSnap>();
        for (int r = 0; r < m.ResId.Length; r++)
        {
            double level = 0, cap = 0; bool any = false;
            for (int i = 0; i < m.StoreCount; i++)
                if (m.SRes[i] == r) { level += _level[i]; if (!m.SAir[i]) cap += m.SCap[i]; any = true; }
            if (any) stores.Add(new StoreSnap(m.ResId[r], m.Data.Resources[m.ResId[r]].Name, level, cap));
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

        double minO2 = 1, minW = 1, minF = 1, minS = 1, sumS = 0; int alive = 0;
        for (int i = 0; i < _alive.Length; i++)
        {
            if (!_alive[i]) continue;
            alive++;
            minO2 = Math.Min(minO2, _nO2[i]); minW = Math.Min(minW, _nWater[i]); minF = Math.Min(minF, _nFood[i]);
            minS = Math.Min(minS, _nSleep[i]); sumS += _nSleep[i];
        }

        var vented = new Dictionary<string, double>(StringComparer.Ordinal);
        for (int v = 0; v < m.VentLabels.Length; v++) vented[m.VentLabels[v]] = _vented[v];
        double massNow = MassNow();
        var ledger = new LedgerSnap(_mass0, massNow, _vented.Sum(), massNow + _vented.Sum() - _mass0 - _massRounding,
            _eGen, _eUsed, _eLoss, EnergyInStores() - _stored0, EnergyError(), _eCurtailed, vented);

        return new ColonySnapshot
        {
            Tick = _tick, TimeS = _time, Sol = _time / m.SolS, LocalHour = LocalHour,
            Bands = m.Spine.Bands,
            Buildings = buildings, Cuts = cuts, Stores = stores, Air = air,
            Crew = new CrewSnap(alive, _dead, minO2, minW, minF, minS, alive > 0 ? sumS / alive : 0),
            Ledger = ledger,
            BatteryFrac = BatteryFrac(),
            GenerationW = _genW, LoadW = _loadW,
            TickS = dt, Colonists = colonists,
            SunElevationDeg = Math.Asin(Math.Clamp(cosZ, -1, 1)) * 180 / Math.PI, SunAzimuthDeg = az, SunlightWm2 = sun,
            BatteryCapacityJ = batCap,
            LayoutVersion = _layoutVersion,
        };
    }

    WorkSnap WorkOf(int w)
    {
        var m = M;
        int b = m.WBuilding[w];
        int td = m.WToolDemand[w];
        double asked = _posed ? _p.DFull[td] / m.Dt : 0, got = _posed ? _r.Grant[td] / m.Dt : 0;
        double pad = m.WKitNet[w] >= 0 ? NetLevelNow(m.WKitNet[w]) : 0;
        return new WorkSnap(m.WDown[w], _bKit[b], m.WKitCap[w], m.WCrateKg[w], pad, _bDone[b], m.WNeedS[w],
            _wWorkers[w], m.WSeats[w], _wHaulers[w] + (_wInflight[w] > 0 ? CarryingFor(b) : 0), _wWaiting[w], _wBuilders[w], asked, got,
            m.Spine.Bands[_posed ? _p.DBand[td] : m.DBandBase[td]]);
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
            if (Math.Abs(perS) < 1e-15) return;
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
                Add(m.CBuilding[c], m.CName[c], n < 0 ? m.VentLabels[m.COutVent[o]] : m.ResId[m.NetRes[n]], run * m.COutRate[o], n < 0);
            }
        }
        for (int s = 0; s < m.SiteId.Length; s++)
        {
            int alive = _siteAlive[s];
            if (alive == 0 || m.CrewDemandO2[s] < 0) continue;
            int owner = m.DOwner[m.CrewDemandO2[s]];
            double gO2 = Share(m.CrewDemandO2[s]), gW = Share(m.CrewDemandWater[s]), gF = Share(m.CrewDemandFood[s]);
            Add(owner, "Bodies", "co2", alive * (gO2 * m.CrewO2 + gF * m.CrewCo2FromFood));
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

    double BatteryFrac()
    {
        double level = 0, cap = 0;
        for (int i = 0; i < M.StoreCount; i++)
            if (M.ResKind[M.SRes[i]] == ResourceKind.Energy) { level += _level[i]; cap += M.SCap[i]; }
        return cap > 0 ? level / cap : 0;
    }

    /// <summary>What a forecast watches: the worst site for each clock.</summary>
    public Probe Probe()
    {
        var m = M;
        double gasR = m.Data.Law("gas_constant"), tempK = m.Data.Law("cabin_temp");
        double minO2 = double.MaxValue, maxCo2 = 0, minWater = double.MaxValue, minFood = double.MaxValue;
        for (int s = 0; s < m.SiteId.Length; s++)
        {
            if (m.SiteHome[s] < 0) continue;
            int no2 = m.SiteNet[s, m.ResO2], nco2 = m.SiteNet[s, m.ResCo2];
            minO2 = Math.Min(minO2, Gas.PressurePa(NetLevelNow(no2), m.NetVolume[no2], tempK, m.ResMolar[m.ResO2], gasR) / 1000);
            maxCo2 = Math.Max(maxCo2, Gas.PressurePa(NetLevelNow(nco2), m.NetVolume[nco2], tempK, m.ResMolar[m.ResCo2], gasR) / 1000);
            minWater = Math.Min(minWater, NetLevelNow(m.SiteNet[s, m.ResWaterClean]));
            minFood = Math.Min(minFood, NetLevelNow(m.SiteNet[s, m.ResFood]));
        }
        double minBat = double.MaxValue;
        for (int n = 0; n < m.NetCount; n++)
            if (m.NetRes[n] == m.ResPower && m.NetCap[n] > 0) minBat = Math.Min(minBat, NetLevelNow(n) / m.NetCap[n]);
        return new Probe(minO2, maxCo2, minWater, minFood, minBat == double.MaxValue ? 0 : minBat, _dead);
    }

    public double HypoxiaKpa => _hypoxiaPa / 1000;
}

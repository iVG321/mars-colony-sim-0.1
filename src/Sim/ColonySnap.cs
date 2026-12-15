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
            if (_tick > 0) run[m.CBuilding[c]] = Math.Min(run[m.CBuilding[c]], _r.ConvRun[c]);
        var power = new double[m.BuildingCount];
        if (_tick > 0)
            for (int d = 0; d < m.DemandCount; d++)
                if (m.NetRes[m.DNet[d]] == m.ResPower) power[m.DOwner[d]] += _r.Grant[d] / dt;

        var parts = new List<PartRunSnap>[m.BuildingCount];
        for (int c = 0; c < m.ConvCount; c++)
        {
            int b = m.CBuilding[c];
            (parts[b] ??= new List<PartRunSnap>()).Add(new PartRunSnap(m.CName[c], _tick > 0 ? _r.ConvRun[c] : 0, _tick > 0 ? _p.ConvWant[c] : 0));
        }
        var buildings = new List<BuildingSnap>(m.BuildingCount);
        for (int b = 0; b < m.BuildingCount; b++)
            buildings.Add(new BuildingSnap(m.BId[b], m.BKind[b], m.BName[b], m.SiteId[m.BSite[b]], m.Spine.Bands[m.BBand[b]],
                Plan.BumpOf(m.BId[b]), run[b], _condition[b], WornOut(b), power[b],
                (IReadOnlyList<PartRunSnap>?)parts[b] ?? Array.Empty<PartRunSnap>()));

        var cuts = new List<CutSnap>();
        for (int k = 0; _tick > 0 && k < _r.CutCount; k++)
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
        double massNow = MassInStores();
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
        };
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

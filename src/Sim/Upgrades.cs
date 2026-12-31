using MarsColony.Data;
using MarsColony.Laws;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// Building upgrades (data/upgrades.json, Data/Upgrades.cs). Fitting one is a building site over the building, of the upgrade's own job kind: the crew carry its Mars-made
/// parts there and work at it like at any site, while the building runs on. Finished, the site is gone and the building's layout entry names the upgrade; the model
/// compiles the building with its parts changed, so a tick costs nothing more. Taking one out is the same site coming down: the parts go back to the stores.
/// One for a whole kind is fitted once, at any building of the kind, and is then the colony's (_upAll).
/// </summary>
public sealed partial class Colony
{
    string[] _upAll = Array.Empty<string>();   // upgrades every building of their kinds has, in the order they were fitted; replaced whole on a change

    /// <summary>Per generator: when somebody last worked at an upgrade that stops it (s, 0 never). It gives nothing then, and ramps up from cold after it.</summary>
    [SaveMayLack] double[] _genCold = Array.Empty<double>();

    /// <summary>Somebody works at this site: is it an upgrade that stops the machine under it, that one is cold.</summary>
    void StopUnder(int site, double t)
    {
        var m = M;
        if (m.BDef[site].Fit is not { Stops: true }) return;
        if (_genCold.Length < m.GBuilding.Length) Array.Resize(ref _genCold, m.GBuilding.Length);
        for (int g = 0; g < m.GBuilding.Length; g++)
            if (m.GBuilding[g] is var b && b != site && Math.Abs(m.BX[b] - m.BX[site]) < 0.01 && Math.Abs(m.BY[b] - m.BY[site]) < 0.01) _genCold[g] = t;
    }

    /// <summary>How long a generator has been running since it was last switched on or stopped (s): what its ramp goes by.</summary>
    double UpS(int g) => g < _genCold.Length && _genCold[g] > 0 ? Math.Min(_genAge[g], Math.Max(0, _time - _genCold[g])) : _genAge[g];

    static bool SameSpot(in LayoutEntry a, in LayoutEntry b) => Math.Abs(a.X - b.X) < 0.01 && Math.Abs(a.Y - b.Y) < 0.01;

    /// <summary>The crew are building, upgrading or taking something out on this building's spot.</summary>
    static bool JobAt(List<LayoutEntry> layout, LayoutEntry at) => layout.Any(e => e.State != LayoutEntry.Standing && e.Id != at.Id && SameSpot(e, at));

    void FitOrderTaken(FitOrder o, List<LayoutEntry> layout)
    {
        var data = M.Data;
        int at = layout.FindIndex(e => e.Id == o.BuildingId && e.State == LayoutEntry.Standing);
        if (at < 0 || !data.Upgrades.TryGetValue(o.Upgrade, out var u)) return;
        var host = layout[at];
        if (JobAt(layout, host)) return;
        if (o.On)
        {
            if (Upgrading.Check(data, host.Kind, host.FitList, _upAll, u) != FitWhy.Ok || KindLock(u.JobKind(host.Kind)) != null) return;
            if (u.Global && layout.Any(e => data.Buildings[e.Kind].Fit == u)) return;   // on its way at another one
        }
        else if (u.Global || !host.FitList.Contains(u.Id)) return;
        string id = NewId(u.Id, layout);
        layout.Add(new LayoutEntry(u.JobKind(host.Kind), id, host.Site, host.X, host.Y, host.Rot, o.On ? LayoutEntry.UnderWay : LayoutEntry.ComingDown, null) { Z = host.Z, Field = host.Field });
    }

    /// <summary>A fitting job is done: its site goes, and its building has the upgrade, or has it no more.</summary>
    void FitDone(List<LayoutEntry> layout, int at, BuildingDef job, bool on)
    {
        var u = job.Fit!;
        var spot = layout[at];
        int host = layout.FindIndex(e => e.Kind == job.Upgrades && e.State == LayoutEntry.Standing && SameSpot(e, spot));
        if (u.Global) _upAll = _upAll.Append(u.Id).ToArray();
        else if (host >= 0)
        {
            var fits = layout[host].FitList.Where(f => f != u.Id);
            if (on) fits = fits.Append(u.Id);
            layout[host] = layout[host] with { Fits = string.Join(';', fits.OrderBy(f => M.Data.Upgrades[f].Order)) };
        }
        layout.RemoveAt(at);
    }

    /// <summary>An upgrade's parts back in the stores, out of the mass that stands as buildings.</summary>
    void GiveBack(UpgradeDef u, string hostKind, int site)
    {
        var cost = u.CostOn(hostKind);
        _builtKg -= cost.TotalKg;
        foreach (var (res, kg) in cost.Local) PutInNet(M.SiteNet[site, Array.IndexOf(M.ResId, res)], kg);
    }

    /// <summary>The upgrades a building keeps when it is made into the next of its ladder; the parts of the rest go back to the stores. What lies over its walls came off as
    /// they grew: it waits beside the building in a fitting job of its own (again), and the crew lay it on once more, with what the bigger walls take besides.</summary>
    string FitsCarried(LayoutEntry was, string kind, int site, List<(string Upgrade, string Old)> again)
    {
        var kept = Upgrading.Kept(M.Data, kind, was.FitList);
        foreach (var f in was.FitList)
        {
            if (kept.Contains(f)) continue;
            var u = M.Data.Upgrades[f];
            if (u.Covers != null && u.Fits.Contains(kind)) again.Add((f, was.Kind)); else GiveBack(u, was.Kind, site);
        }
        return string.Join(';', kept);
    }

    /// <summary>The site a covering is laid on again at, once the layout has it: what came off the smaller building lies there already.</summary>
    void LieReady(string siteId, UpgradeDef u, string oldKind)
    {
        int b = Array.IndexOf(M.BId, siteId), w = M.BWork[b];
        var cost = u.CostOn(oldKind);
        _builtKg -= cost.TotalKg;
        foreach (var (res, kg) in cost.Local)
        {
            double left = kg;
            for (int k = M.WMatStart[w]; k < M.WMatEnd[w]; k++)
                if (M.ResId[M.MRes[k]] == res) { double put = Math.Min(left, M.MCap[k]); _mHave[k] += put; left -= put; }
            PutInNet(M.SiteNet[M.BSite[b], Array.IndexOf(M.ResId, res)], left);
        }
    }

    /// <summary>Every upgrade at work in the colony, once each.</summary>
    IEnumerable<UpgradeDef> FittedNow() => _upAll.Concat(_lFit.Where(f => f.Length > 0).SelectMany(f => f.Split(';'))).Distinct().Select(f => M.Data.Upgrades[f]);

    /// <summary>How many are fitted: one for each building's own, one for each of a whole kind (goals, earth.json "fitted"). A covering (regolith bags) is not one: it is shelter, not equipment, and Earth pays nothing for it; nor for a kit it sent itself.</summary>
    int FittedCount() => _upAll.Length + _lFit.Sum(f => f.Length == 0 ? 0 : f.Split(';').Count(u => M.Data.Upgrades[u] is { Covers: null, FromEarth: false, People.Count: 0 }));

    /// <summary>No set of upgrades may make an oven of a room: with everything in it running and everyone in it, its radiator sheds the heat at the top of the setpoints, or at least no
    /// smaller a share of it than the building did as it came. (A hard-driven workshop did not: two people died of the heat at sol 397.)</summary>
    public static void CheckUpgradeHeat(GameData data)
    {
        double sigma = data.Law("stefan_boltzmann"), sinkK = data.Law("radiator_sink_k"), bodyW = data.Crew.Need("heat_w"), topK = data.Spine.Heat.CoolAboveK;
        // the share of its heat a building cannot shed is over 1
        double Load(BuildingDef d)
        {
            double heatW = 0, shedW = 0;
            foreach (var p in d.Parts)
            {
                heatW += p.In.Where(f => f.Resource == "power").Sum(f => f.PerSecond) * p.Get("heat_share", 1);
                if (p.Type is PartType.Place or PartType.WorkSeat) heatW += p.Get("seats", 0) * bodyW + (p.Type == PartType.Place ? p.Get("power_kw", 0) * 1000 : 0);
                if (p.Type == PartType.Heat) shedW += Heat.RadiatorW(p.Get("emissivity", 0), sigma, p.Get("radiator_m2", 0), topK - p.Get("loop_approach_k", 0), sinkK);
            }
            return shedW > 0 ? heatW / shedW : 0;
        }
        foreach (var def in data.Buildings.Values)
        {
            if (!def.Pressurised || def.Fit != null) continue;
            var ups = data.Upgrades.Values.Where(u => u.Fits.Contains(def.Id)).ToList();
            double most = Math.Max(1, Load(def));
            for (int set = 1; set < 1 << ups.Count; set++)
            {
                var on = ups.Where((_, i) => (set >> i & 1) != 0).ToList();
                if (on.Count(u => !u.Global && u.TakesSlot) > def.Slots || on.Where(u => u.Group != null).GroupBy(u => u.Group).Any(g => g.Count() > 1)) continue;
                double load = Load(Upgrading.Apply(def, on));
                if (load > most + 1e-9) throw new DataException($"upgrades.json: {def.Id} with {string.Join(" and ", on.Select(u => u.Id))} makes {load:0.00} times the heat its radiator sheds: give the upgrade a bigger one (with)");
            }
        }
    }
}

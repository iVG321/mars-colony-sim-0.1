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
        string id;
        do id = $"{u.Id}-{++_placed}"; while (layout.Any(e => e.Id == id));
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
    void GiveBack(UpgradeDef u, int site)
    {
        _builtKg -= u.Cost.TotalKg;
        foreach (var (res, kg) in u.Cost.Local) PutInNet(M.SiteNet[site, Array.IndexOf(M.ResId, res)], kg);
    }

    /// <summary>The upgrades a building keeps when it is made into the next of its ladder; the parts of the rest go back to the stores.</summary>
    string FitsCarried(LayoutEntry was, string kind, int site)
    {
        var kept = Upgrading.Kept(M.Data, kind, was.FitList);
        foreach (var f in was.FitList) if (!kept.Contains(f)) GiveBack(M.Data.Upgrades[f], site);
        return string.Join(';', kept);
    }

    /// <summary>Every upgrade at work in the colony, once each.</summary>
    IEnumerable<UpgradeDef> FittedNow() => _upAll.Concat(_lFit.Where(f => f.Length > 0).SelectMany(f => f.Split(';'))).Distinct().Select(f => M.Data.Upgrades[f]);

    /// <summary>How many are fitted: one for each building's own, one for each of a whole kind (goals, earth.json "fitted").</summary>
    int FittedCount() => _upAll.Length + _lFit.Sum(f => f.Length == 0 ? 0 : f.Split(';').Length);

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
                if (on.Count(u => !u.Global) > def.Slots || on.Where(u => u.Group != null).GroupBy(u => u.Group).Any(g => g.Count() > 1)) continue;
                double load = Load(Upgrading.Apply(def, on));
                if (load > most + 1e-9) throw new DataException($"upgrades.json: {def.Id} with {string.Join(" and ", on.Select(u => u.Id))} makes {load:0.00} times the heat its radiator sheds: give the upgrade a bigger one (with)");
            }
        }
    }
}

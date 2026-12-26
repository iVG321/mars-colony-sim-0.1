using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>Building the next step over a building that stands (header upgrades): what it is, what it takes, and why not now.</summary>
public static partial class Deck
{
    /// <summary>The next step up from this building: its kind, its cost in words, and what the colony lacks for it (null: it can be laid out). Null: the top of its ladder.</summary>
    public static (BuildingDef To, string Cost, string? No)? Upgrade(ColonySnapshot s, GameData data, BuildingSnap b)
    {
        if (b.Work != null) return null;
        BuildingDef? to = null;
        foreach (var d in data.Buildings.Values) if (d.Upgrades == b.Kind && d.Fit == null) { to = d; break; }
        if (to == null) return null;
        var parts = to.Cost.Local.Select(l => string.Format(Inv, "{0:0} kg of {1}", l.Value, Why.Res(s.Labels, l.Key))).ToList();
        if (to.Cost.KitKg > 0) parts.Insert(0, $"its {to.KitWord} from Earth");
        string cost = string.Join(", ", parts) + string.Format(Inv, "; {0:0} crew-hours", to.Cost.CrewHours);
        if (s.Buildings.Any(o => o.Work != null && o.Kind == to.Id && Math.Abs(o.X - b.X) < 0.01 && Math.Abs(o.Y - b.Y) < 0.01)) return (to, cost, "The crew are at it already");
        if (s.Tech is { } t && t.Locks.TryGetValue(to.Id, out var lk)) return (to, cost, LockWords(t, lk, data));
        if (to.KitResource is { } kit && s.Buildings.SelectMany(o => o.Stores).Where(x => x.Resource == kit).Sum(x => x.Level) < to.Cost.KitKg * 0.999)
            return (to, cost, $"No {to.KitWord} for it on the pad: the depot or a ship brings one (Earth tab)");
        return (to, cost, null);
    }

    /// <summary>For the upgrade card: each material the next step takes, how much of it is here, and for one that is short who makes it and how long that takes at the pace of the
    /// sol ahead (the forecast's, null: no words about time yet). A maker that does not stand says what opens it.</summary>
    public static IReadOnlyList<(string Words, bool Here)> UpgradeMaterials(ColonySnapshot s, ForecastSnapshot? f, GameData data, BuildingDef to)
    {
        var rows = new List<(string, bool)>();
        var st = Stores(s);
        foreach (var (res, need) in to.Cost.Local)
        {
            double have = st.GetValueOrDefault(res)?.Level ?? 0;
            string name = Cap(Why.Res(s.Labels, res));
            if (have >= need - 0.5) { rows.Add((string.Format(Inv, "{0}: {1:0} kg, all here", name, need), true)); continue; }
            string head = string.Format(Inv, "{0}: {1:0} of {2:0} kg. ", name, Math.Floor(have), need);
            bool Makes(BuildingDef d) => d.Parts.Any(p => p.Type == PartType.Converter && p.Out.Any(q => q.Resource == res));
            var makers = s.Buildings.Where(b => b.Work == null && Makes(data.Buildings[b.Kind])).ToList();
            if (makers.Count > 0)
            {
                var by = makers.FirstOrDefault(b => !b.Off && !b.WornOut) ?? makers[0];
                double sol = f?.SolFlows.GetValueOrDefault(res)?.MadeKg ?? 0;
                string pace = f == null ? "" : sol > 0.05 ? string.Format(Inv, ", {0:0.0} kg a sol now: about {1:0} {2}", sol, Math.Ceiling((need - have) / sol), need - have <= sol ? "sol" : "sols")
                    : by.Off ? ", and it is switched off" : ", and nothing comes of it now: its card says why";
                rows.Add((head + $"The {Low(by.Name)} makes it{pace}", false));
                continue;
            }
            if (s.Buildings.FirstOrDefault(b => b.Work is { Down: false } && Makes(data.Buildings[b.Kind])) is { } site) { rows.Add((head + $"The {Low(site.Name)} will make it, once it is built", false)); continue; }
            // nothing here makes it: the first kind the build menu has for it, and what opens that
            if (data.Buildings.Values.FirstOrDefault(d => d.Buildable && d.Menu != null && d.Fit == null && Makes(d)) is not { } kind) { rows.Add((head.TrimEnd(), false)); continue; }
            string way = s.Tech is { } t && t.Locks.TryGetValue(kind.Id, out var lk) ? (lk.ByTier ? TierWords(lk, data) : LockWords(t, lk, data)) : "You can build one now";
            rows.Add((head + $"A {Low(kind.Name)} makes it, and none stands here. {way}", false));
        }
        return rows;
    }

    /// <summary>The kind to place for one more of these: itself, the straight piece of a bent one, the lowest tier of one that was built up. Null: it is not in the build menu.</summary>
    public static BuildingDef? CopyOf(GameData data, BuildingSnap b)
    {
        var def = data.Buildings.GetValueOrDefault(b.Kind);
        if (def?.BendOf is { } straight) def = data.Buildings[straight];
        while (def?.Upgrades is { } under && data.Buildings.TryGetValue(under, out var lower)) def = lower;
        return def is { Menu: not null, Buildable: true } ? def : null;
    }
}

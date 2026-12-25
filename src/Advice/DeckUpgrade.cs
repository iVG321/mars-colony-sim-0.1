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

    /// <summary>The kind to place for one more of these: itself, the straight piece of a bent one, the lowest tier of one that was built up. Null: it is not in the build menu.</summary>
    public static BuildingDef? CopyOf(GameData data, BuildingSnap b)
    {
        var def = data.Buildings.GetValueOrDefault(b.Kind);
        if (def?.BendOf is { } straight) def = data.Buildings[straight];
        while (def?.Upgrades is { } under && data.Buildings.TryGetValue(under, out var lower)) def = lower;
        return def is { Menu: not null, Buildable: true } ? def : null;
    }
}

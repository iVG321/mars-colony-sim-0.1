using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>How an upgrade stands on a building: it can be fitted, the crew are at it, it is on, or it cannot go on now.</summary>
public enum TileState { Open, Fitting, Fitted, ComingOut, Blocked, Locked }

/// <summary>One good of a price: its picture, how much, and is it all in the stores.</summary>
public sealed record TilePrice(string Picture, string Name, string Amount, bool Here, string Tip);

/// <summary>What the plate over a tile offers to press: the verb and what it sends (null: nothing to press), and why not now (null: go ahead).</summary>
public sealed record TileKey(string? Verb, string? Press, string? No);

/// <summary>An upgrade as a picture tile on the building's card, with all its plate says. Picture: game/art/upgrades/ID.png, or items/NAME for one that is a good itself; Next: it is the
/// building's next tier, and Picture its model's. Done: how far the crew are, 0 to 1. Notes: what the crew lack for it and who makes that. Keys: more than one where a kit can come off several machines.</summary>
public sealed record UpgradeTile(string Id, string Label, string Picture, bool Next, TileState State, double Done, string Blurb, string Note, IReadOnlyList<string> Gives, IReadOnlyList<string> Costs,
    IReadOnlyList<TilePrice> Price, double Hours, IReadOnlyList<string> Notes, IReadOnlyList<TileKey> Keys)
{
    /// <summary>What it changes here, in numbers: all its plate says.</summary>
    public IReadOnlyList<EffectRow> Effects { get; init; } = Array.Empty<EffectRow>();
    /// <summary>How long the building stands still while the crew are at it (h); 0: it runs on.</summary>
    public double OffH { get; init; }
    /// <summary>The building stands still while the crew are at it.</summary>
    public bool Stops { get; init; }
}

/// <summary>All the tiles of a building, the next tier first, and its slots.</summary>
public sealed record UpgradeTiles(string Building, int Used, int Slots, IReadOnlyList<UpgradeTile> Tiles);

/// <summary>The upgrades folded into the building's card (Ivo, 31 Dec 2026): every upgrade that goes on it, always there to see.</summary>
public static partial class Deck
{
    /// <summary>What stands on the card of a building: null for one that takes no upgrade and has no next tier.</summary>
    public static UpgradeTiles? Tiles(ColonySnapshot s, ForecastSnapshot? f, GameData data, BuildingSnap b)
    {
        if (b.Work != null) return null;
        var tiles = new List<UpgradeTile>();
        if (Upgrade(s, data, b) is { } up) tiles.Add(NextTile(s, f, data, b, up.To, up.No));
        // in the file's order, whatever is on: a tile keeps its place
        foreach (var of in UpgradeRows(s, data, b).GroupBy(r => r.Def).OrderBy(g => g.Key.Global).ThenBy(g => g.Key.Order))
        {
            var (u, r) = (of.Key, of.First());
            var job = r.Job ? FitJob(s, data, b)!.Work! : null;
            var cost = u.CostOn(b.Kind);
            var state = job != null ? job.Down ? TileState.ComingOut : TileState.Fitting : r.Fitted ? TileState.Fitted
                : s.Tech is { } t && t.Locks.ContainsKey(u.JobKind(b.Kind)) ? TileState.Locked : of.All(x => x.No != null) ? TileState.Blocked : TileState.Open;
            string note = u.Global ? r.Fitted ? "On all of them" : "Once, for all of them" : r.Fitted ? "Fitted" : u.TakesSlot ? "Takes a slot" : "Needs no slot";
            if (job != null) note = string.Format(Inv, "{0}, {1:0}%", job.Down ? "Coming out" : "Being fitted", Math.Floor(job.Done * 100));
            bool moves = r.Press?.StartsWith("refit:", StringComparison.Ordinal) == true;
            tiles.Add(new UpgradeTile(u.Id, u.Label, u.FromEarth && cost.Local.Count > 0 ? "items/" + data.Resources[cost.Local.First().Key].Picture : u.Picture ?? "upgrades/" + u.Id, false, state, job?.Done ?? 0, u.Blurb, note, r.Gives,
                r.Costs.Count > 0 ? r.Costs : Array.Empty<string>(), r.Fitted || job != null ? Array.Empty<TilePrice>() : Prices(s, data, cost, moves), r.Fitted || job != null ? 0 : cost.CrewHours * (moves ? 1 + data.Spine.TeardownShare : 1),
                Array.Empty<string>(), of.Select(x => new TileKey(x.Verb, x.Press, x.No)).ToList()) { Stops = u.Stops, Effects = Effects(s, data, b, u), OffH = u.Stops && !r.Fitted && job == null ? StopNow(s, data, b, u).OffH : 0 });
        }
        return tiles.Count == 0 ? null : new UpgradeTiles(b.Id, Upgrading.SlotsUsed(data, b.Fits), data.Buildings[b.Kind].Slots, tiles);
    }

    static UpgradeTile NextTile(ColonySnapshot s, ForecastSnapshot? f, GameData data, BuildingSnap b, BuildingDef to, string? no)
    {
        var site = s.Buildings.FirstOrDefault(o => o.Work is { Down: false } && o.Kind == to.Id && Math.Abs(o.X - b.X) < 0.01 && Math.Abs(o.Y - b.Y) < 0.01);
        static double Bunks(BuildingDef d) => d.Parts.Where(p => p.Serves == "sleep").Sum(p => p.Get("seats", 0));
        var now = data.Buildings[b.Kind];
        var gives = new List<string>();
        if (Bunks(to) - Bunks(now) is > 0 and var more) gives.Add(string.Format(Inv, "{0:0} more bunks", more));
        if (NewAirM3(data, to) is > 0.5 and var room) gives.Add(string.Format(Inv, "{0:0} m³ more room", room));
        if (to.Slots - now.Slots is > 0 and var slots) gives.Add(Plural(slots, "more slot"));
        var price = Prices(s, data, to.Cost, false);
        if (to.KitResource is { } kit) price.Insert(0, new TilePrice(data.Resources.GetValueOrDefault(kit)?.Picture ?? "", Cap(to.KitWord), "1", s.Stores.Where(x => x.Resource == kit).Sum(x => x.Level) >= to.Cost.KitKg * 0.999, $"Its {to.KitWord} from Earth"));
        // what is short, and who makes it: only that needs words, and only once it can be built; the amounts stand in the price
        bool locked = site == null && s.Tech is { } t && t.Locks.ContainsKey(to.Id);
        var notes = site != null || locked ? new List<string>() : UpgradeMaterials(s, f, data, to).Where(m => !m.Here).Select(m => m.Words).ToList();
        return new UpgradeTile("next:" + to.Id, to.Name, "thumbs/" + to.Model, true, site != null ? TileState.Fitting : locked ? TileState.Locked : no != null ? TileState.Blocked : TileState.Open, site?.Work!.Done ?? 0, to.Blurb,
            site != null ? string.Format(Inv, "Being built, {0:0}%", Math.Floor(site.Work!.Done * 100)) : "Next tier", gives, Array.Empty<string>(), site != null ? Array.Empty<TilePrice>() : price, site != null ? 0 : to.Cost.CrewHours, notes,
            new[] { new TileKey("Build it", "upgrade:" + b.Id, no) }) { Effects = NextEffects(data, now, to) };
    }

    static List<TilePrice> Prices(ColonySnapshot s, GameData data, BuildCost cost, bool moved)
        => cost.Local.Select(l =>
        {
            double have = s.Stores.Where(x => x.Resource == l.Key).Sum(x => x.Level);
            string name = Cap(Why.Res(s.Labels, l.Key));
            return new TilePrice(data.Resources[l.Key].Picture, name, string.Format(Inv, "{0:#,0} kg", l.Value), moved || have >= l.Value - 0.5, moved ? $"{name}: it comes off the other machine" : string.Format(Inv, "{0}: {1:#,0} kg, {2:#,0} kg here", name, l.Value, Math.Floor(have)));
        }).ToList();
}

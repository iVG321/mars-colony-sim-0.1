using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>Something a recipe takes: its picture's name (data/resources.json "picture") and its hover.</summary>
public sealed record TileInput(string Item, string Name, string Picture, string Tip, bool Missing);

/// <summary>
/// One thing a plant makes, a tile of its own (the view's ItemBoard): the picture, what is happening to it in a few words, how much there is against the level to keep, and
/// the keys that move the level. Dim: it cannot be made yet. Share: of the level, or of the store for what has no level. First: a click on the picture, null where there is none.
/// </summary>
public sealed record ItemTile(string Key, string Name, string Picture, string State, Tone Tone, bool Dim, string Tip, string Here, double Share, bool Enough, IReadOnlyList<TileInput> In)
{
    public RowKey? First { get; init; }
    /// <summary>−, the level itself (a click: back to the colony's own) and +; null: it has no level.</summary>
    public RowKey? Less { get; init; }
    public RowKey? Keep { get; init; }
    public RowKey? More { get; init; }
    /// <summary>The state again in two or three short words, for a tile too narrow for all of it.</summary>
    public string Brief { get; init; } = "";
    /// <summary>What stands in the keys' place where there is no level.</summary>
    public string Foot { get; init; } = "";
}

/// <summary>The tiles of a plant's card. A stock level is one for the whole colony. The keys' ids: "keep:+:ITEM", "keep:-:ITEM", "keep:auto:ITEM", "first:ITEM".</summary>
public static partial class Deck
{
    static string StockAmount(StockSnap x, double kg) => x.PieceKg > 0 ? Math.Floor(kg / x.PieceKg + 1e-6).ToString("0", Inv) : string.Format(Inv, "{0:#,0} kg", Math.Floor(kg + 1e-6));

    /// <summary>A tile for every recipe of a plant; for a plant with a single one, a tile for everything that comes out of it. Null: it makes nothing that is kept in a store,
    /// or it is a home, whose machines only look after the people in it.</summary>
    static DeckColumn? TileColumn(ColonySnapshot s, GameData? data, BuildingSnap b, IReadOnlyList<CutSnap> cuts)
    {
        if (b.Work != null || b.OwnGrid || b.Beds > 0 || b.Pool != null || data?.Buildings.GetValueOrDefault(b.Kind) is not { } def) return null;
        bool Goods(string r) => data.Resources.TryGetValue(r, out var d) && d.Kind == ResourceKind.Mass;
        var recipes = new List<(PartDef Part, PartRunSnap Run, List<string> Out)>();
        foreach (var part in def.Parts)
        {
            if (part.Type != PartType.Converter || part.Law is "in_use" or "lab_draw" or "crop") continue;
            var gives = part.Out.Select(o => o.Resource).OfType<string>().Where(r => Goods(r) && !part.In.Any(i => i.Resource == r)).ToList();   // a pump hands on what it takes
            if (gives.Count > 0 && b.Parts.FirstOrDefault(p => p.Name == part.Name) is { } run) recipes.Add((part, run, gives));
        }
        if (recipes.Count == 0) return null;
        var tiles = new List<ItemTile>();
        foreach (var (part, run, gives) in recipes)
            foreach (var item in recipes.Count == 1 ? gives : gives.Take(1)) tiles.Add(Tile(s, data, b, cuts, part, run, item, gives));
        return new DeckColumn("MAKES", Array.Empty<DeckRow>()) { Tiles = tiles };
    }

    static ItemTile Tile(ColonySnapshot s, GameData data, BuildingSnap b, IReadOnlyList<CutSnap> cuts, PartDef part, PartRunSnap run, string item, List<string> gives)
    {
        var res = data.Resources[item];
        string word = Why.Res(b.Labels, item), name = Cap(word);
        bool past = part.Get("past_level", 0) > 0;   // it runs on over the level, so the keys that set the level stand on the tile that keeps to it
        var stock = past ? null : s.Stocks.FirstOrDefault(x => x.Resource == item);
        double Held(string r) => s.Stores.Where(x => x.Resource == r).Sum(x => x.Level);
        double hour = run.Out.Where(o => o.Resource == item).Sum(o => o.PerS) * 3600;

        // what goes in, and what of it nobody has
        var takes = new List<TileInput>();
        string? lacks = null;
        foreach (var (r, perS) in run.In)
        {
            if (!data.Resources.TryGetValue(r, out var d)) continue;
            if (r == "power") { takes.Add(new TileInput(r, d.Name, d.Picture, string.Format(Inv, "Power: {0:0.0} kW at full speed", perS / 1000), false)); continue; }
            if (d.Kind != ResourceKind.Mass) continue;
            double here = Held(r);
            bool none = here < perS * s.TickS;
            if (none) lacks ??= r;
            string w = Why.Res(b.Labels, r);
            takes.Add(new TileInput(r, Cap(w), d.Picture, $"{Cap(w)}: {Amount(perS * 3600 / Math.Max(1e-9, hour))} for a kilo of {word}\n{Kg1(here)} here" + (Maker(s, data, b, r) is { } maker ? $", {maker} makes it" : data.Resources[r].Tip is { Length: > 0 } from ? "\n" + from : ""), none));
        }
        string source = takes.FirstOrDefault(t => t.Item != "power") is { } main ? Low(main.Name) : "waste";
        double power = run.In.Where(x => x.Resource == "power").Sum(x => x.PerS);
        bool cannot = lacks != null && !s.Buildings.Any(x => x.Work == null && x.Id != b.Id && x.Parts.Any(p => p.Out.Any(o => o.Resource == lacks))) && !Leaves(b, lacks);

        bool runs = run.Run > 1e-6;
        if (runs) takes = takes.Select(t => t with { Missing = false }).ToList();   // it takes it as it comes in
        bool wanted = stock != null && (stock.SitesShort || stock.Level < stock.Keep - 1e-6);
        string? held = Why.PartState(b, run, cuts);
        var little = run.Held is HeldWhy.Crew && b.Operating == 0 && b.OperateComing == 0 ? TooLittle(s, data, run, stock) : null;
        var still = runs || (lacks ?? little?.Res) is not { } feed ? null : MakerStill(s, b, cuts, feed);
        (string state, Tone tone) = b.Off || b.ShutDown ? ("Switched off", Tone.Calm)
            : runs ? (stock is { SitesShort: true } ? "Making it now, for a building site" : "Making it now", Tone.Good)
            : cannot && lacks != null ? (Maker(s, data, b, lacks) is { } by ? $"Needs {by}" : $"No {Why.Res(b.Labels, lacks)} yet", Tone.Calm)
            : lacks != null ? (still is { } why ? $"No {Why.Res(b.Labels, lacks)}: {why.Tile}" : $"Waiting: no {Why.Res(b.Labels, lacks)} yet", wanted ? Tone.Notice : Tone.Calm)
            : stock != null && !wanted ? ("Enough in stock", Tone.Calm)
            : little is { } less ? (less.ForSite ? $"{Cap(Why.Res(b.Labels, less.Res))} is for a site" : still is { } it ? $"Low {Why.Res(b.Labels, less.Res)}: {it.Tile}" : $"Waiting for more {Why.Res(b.Labels, less.Res)}", Tone.Notice)
            : run.Held is HeldWhy.Crew && b.NoPower ? ("Waiting for power", Tone.Calm)
            : run.Held is HeldWhy.Crew && b.OperateSeats > 0 ? (b.OperateComing > 0 ? "Somebody is on the way" : wanted ? "Next in line" : past ? "Nobody at it now" : "Waiting: nobody here", Tone.Notice)
            : held != null ? (Sentence(InShort(held)), Tone.Notice)
            : (b.Operating > 0 ? "About to start" : "Nobody at it now", Tone.Calm);

        string tip = name + (past ? $" from {source}" : "") + ": " + Low(state) + (held is { } h && h.Contains(" (", StringComparison.Ordinal) && !runs ? $"\n{Sentence(h)}" : "")
            + (still is { } says && wanted ? "\n" + says.Tip : "")
            + $"\nAt full speed {Amount(hour)} an hour" + (power > 0 ? string.Format(Inv, ", with {0:0.0} kW", power / 1000) : "")
            + (gives.Count > 1 ? $". It leaves {string.Join(" and ", gives.Where(g => g != item).Select(g => Why.Res(b.Labels, g)))} too" : "");
        string key = b.Kind + ":" + part.Name + ":" + item;
        string brief = b.Off || b.ShutDown ? "Off" : runs ? "Making it" : lacks != null ? $"No {Why.Res(b.Labels, lacks)}" : stock != null && !wanted ? "Enough" : little is { } few ? $"Low {Why.Res(b.Labels, few.Res)}" : b.NoPower ? "No power" : "Waiting";
        if (stock is not { } x)
        {
            var stores = s.Stores.Where(z => z.Resource == item).ToList();
            double here = stores.Sum(z => z.Level), room = stores.Sum(z => z.Capacity);
            bool open = double.IsPositiveInfinity(room) || room <= 0;
            var from = past ? $"{name} from {source}" : name;
            return new ItemTile(key, from, res.Picture, state, tone, cannot, tip, Mass(here), open ? 0 : Math.Clamp(here / room, 0, 1), false, takes)
            {
                Brief = brief, Foot = past ? $"Uses up all the {source}" : open ? "No limit" : "Room for " + Mass(room),
            };
        }
        string keep = StockAmount(x, x.Keep), what = x.PieceKg > 0 && data.Resources[item].Pieces is { Length: > 0 } p2 ? Low(p2) : word;
        bool up = x.Up > x.Keep + 1e-6, down = x.Down < x.Keep - 1e-6;
        string rule = $"Keep {keep} of {what} in stock: one number for the whole colony, the same on every building that makes them.\nWith less than that, somebody makes more, even while others build. Once it is there, the work stops and they are free."
            + (x.ForSites > 0.5 ? $"\nBuilding sites still want {StockAmount(x, x.ForSites)}: that is made on top" : "\nWhat a building site needs is made on top");
        return new ItemTile(key, name, res.Picture, state, tone, cannot, tip, StockAmount(x, x.Level), x.Keep > 0 ? Math.Clamp(x.Level / x.Keep, 0, 1) : 1, x.Level >= x.Keep - 1e-6, takes)
        {
            Brief = brief, First = new RowKey("first:" + item, "", (x.First ? $"{name} first: made before anything else.\nClick: back in line with the rest" : "Click: make this first, before anything else, until there is enough of it") + "\n" + tip, true, x.First),
            Less = new RowKey("keep:-:" + item, "−", down ? $"Keep {StockAmount(x, x.Down)}" : x.Least > 0 ? $"Never under {StockAmount(x, x.Least)}: a repair may need it" : "None for the shelf: made only when a site needs it", down),
            Keep = new RowKey("keep:auto:" + item, keep, rule + (x.Set ? "\nYou set this. Click: back to auto, the colony picks the level, more as more people come" : "\nOn auto: the colony picks the level, more as more people come. Click: hold it as it is now"), true, x.Set),
            More = new RowKey("keep:+:" + item, "+", up ? $"Keep {StockAmount(x, x.Up)}" : "The stores hold no more. Another store makes room", up),
        };
    }

    /// <summary>A plant of several recipes in one short line: the rest stands on its tiles. Null: it has fewer.</summary>
    static string? PlantBrief(ColonySnapshot s, BuildingSnap b, DeckColumn? made) => PlantLine(s, b, made) is { } line ? line.Contains("battery", StringComparison.Ordinal) ? line : line + DrawsTo(s, b) : null;

    /// <summary>How far down it may draw the battery, where that is the player's doing or what it waits for: " One priority up: it runs the battery down to 50%."</summary>
    static string DrawsTo(ColonySnapshot s, BuildingSnap b)
        => StepAt(s, b) is not (> 0 and var floor) || b.Bump == 0 && !b.NoPower ? "" : floor >= 1 ? " On Saving it uses no battery."
            : (b.Bump < 0 ? " One priority up: it" : b.Bump > 0 ? " One priority down: it" : " It") + string.Format(Inv, " runs the battery down to {0:0}%.", floor * 100);

    static string? PlantLine(ColonySnapshot s, BuildingSnap b, DeckColumn? made)
    {
        if (made?.Tiles is not { Count: > 1 } tiles || tiles.Select(t => t.Key.Split(':')[1]).Distinct().Count() < 2) return null;
        var on = tiles.Where(t => t.Tone == Tone.Good).Select(t => Low(t.Name)).ToList();
        if (on.Count > 0) return $"Making {string.Join(" and ", on)}.";
        return tiles.FirstOrDefault(t => t.First?.Lit == true && !t.Enough) is { } first ? $"{first.Name} first: {Low(first.State)}."
            : tiles.FirstOrDefault(t => t.Tone == Tone.Notice) is { } next ? $"{next.Name}: {Low(next.State)}."
            : tiles.FirstOrDefault(t => Short(t)) is { } low ? $"{low.Name}, {low.Here.Replace(" kg", "")} of {low.Keep!.Label}: {Low(low.State)}.{SavesBattery(s, b)}" : "It has made enough for now.";
        static bool Short(ItemTile t) => t.Keep != null && !t.Enough && !t.Dim;   // under its mark: then "enough" is no reason, whatever holds it is
    }

    /// <summary>Why there is no power for a shop that waits for it: what of the battery it leaves alone. "" when it waits for something else.</summary>
    static string SavesBattery(ColonySnapshot s, BuildingSnap b)
        => !b.NoPower ? "" : StepAt(s, b) is > 0 and var floor && s.BatteryFrac < floor
            ? string.Format(Inv, " The battery is at {0:0}%, and under {1:0}% it is kept for what matters more.", s.BatteryFrac * 100, floor * 100)
            : " It goes on once the battery has filled up a little more.";

    static string Amount(double kg) => string.Format(Inv, kg >= 100 ? "{0:#,0} kg" : kg >= 1 ? "{0:0.#} kg" : "{0:0.##} kg", kg);

    /// <summary>The first few words of why something waits: "waiting: power (the battery is low, ...)" is "waiting: power".</summary>
    static string InShort(string why) => why.IndexOf(" (", StringComparison.Ordinal) is var k && k > 0 ? why[..k] : why;

    /// <summary>The plant leaves it over itself (the lathe's scrap).</summary>
    static bool Leaves(BuildingSnap b, string item) => b.Parts.Any(p => p.Out.Any(o => o.Resource == item));

    /// <summary>Who makes a thing: "the smelter" that stands, or "a polymer plant" that could. Null: nobody.</summary>
    static string? Maker(ColonySnapshot s, GameData data, BuildingSnap b, string item) => Leaves(b, item) ? null :
        s.Buildings.FirstOrDefault(x => x.Work == null && x.Id != b.Id && x.Parts.Any(p => p.Out.Any(o => o.Resource == item))) is { } stands ? "the " + Low(stands.Name)
            : data.Buildings.Values.FirstOrDefault(d => d.Menu != null && d.Id != b.Kind && d.Parts.Any(p => p.Type == PartType.Converter && p.Out.Any(o => o.Resource == item))) is { } could ? "a " + Low(could.Name) : null;

    /// <summary>What of its input is there, but not enough for anybody to walk over for (spine batch_h), or only what a building site waits for. Null: there is enough.</summary>
    static (string Res, bool ForSite)? TooLittle(ColonySnapshot s, GameData data, PartRunSnap run, StockSnap? made)
    {
        foreach (var (r, perS) in run.In)
        {
            if (s.Stocks.FirstOrDefault(x => x.Resource == r) is not { } of || !data.Spine.StoreTargets.TryGetValue(r, out var t) || t.BatchH <= 0) continue;
            double batch = perS * t.BatchH * 3600, sites = made is { SitesShort: true } ? 0 : of.ForSites;
            if (of.Level < sites + batch) return (r, sites > 0.5 && of.Level >= batch);
        }
        return null;
    }

    /// <summary>Why none of a thing comes in: every one here that makes it stands still. For a tile, which has two short lines ("smelter off"), and in full for its tip.
    /// Null: one is at it, or nobody here makes it.</summary>
    static (string Tile, string Tip)? MakerStill(ColonySnapshot s, BuildingSnap b, IReadOnlyList<CutSnap> cuts, string item)
    {
        var all = s.Buildings.Where(x => x.Work == null && x.Id != b.Id && x.Parts.Any(p => p.Out.Any(o => o.Resource == item))).ToList();
        if (all.Count == 0 || all.Any(x => x.OperateComing > 0 || x.Parts.Any(p => p.Run > 1e-6 && p.Out.Any(o => o.Resource == item)))) return null;
        var one = all.FirstOrDefault(x => !x.Off && !x.ShutDown) ?? all[0];
        string name = Low(one.Name), last = name[(name.LastIndexOf(' ') + 1)..];
        var (tile, tip) = one.Off || one.ShutDown ? ("off", "is switched off") : one.WornOut ? ("broke", "is broken") : one.FlareStopped ? ("waits", "waits till the flare is over")
            : one.NoPower || cuts.Any(c => c.BuildingId == one.Id && c.Resource == "power") ? ("rests", "is short of power")
            : one.OperateSeats > 0 && one.Operating == 0 ? ("idle", "has nobody at it now") : ("idle", "stands still");
        return ($"{last} {tile}", $"The {name} {tip}");
    }

    /// <summary>The level a press asks for (kg), under 0 for auto; null: there is no such item.</summary>
    public static double? StockStep(ColonySnapshot s, string step, string resource) => s.Stocks.FirstOrDefault(x => x.Resource == resource) is not { } x ? null
        : step == "+" ? x.Up : step == "-" ? x.Down : x.Set ? -1 : x.Keep;

    public static string StockToast(ColonySnapshot s, string resource, double kg)
    {
        string name = s.Labels.TryGetValue(resource, out var l) ? l.Name : resource;
        return s.Stocks.FirstOrDefault(x => x.Resource == resource) is not { } x ? name
            : kg < 0 ? $"{name}: on auto, the colony picks how much to keep" : kg <= 0 ? $"{name}: none for the shelf, made only when a site needs it" : $"{name}: {StockAmount(x, kg)} to keep, in the whole colony";
    }

    /// <summary>What a click on an item's picture asks for: first, or back in line. Null: there is no such item.</summary>
    public static bool? FirstStep(ColonySnapshot s, string resource) => s.Stocks.FirstOrDefault(x => x.Resource == resource) is { } x ? !x.First : null;

    public static string FirstToast(ColonySnapshot s, string resource, bool on)
        => (s.Labels.TryGetValue(resource, out var l) ? l.Name : resource) + (on ? ": first, before anything else is made" : ": back in line");
}

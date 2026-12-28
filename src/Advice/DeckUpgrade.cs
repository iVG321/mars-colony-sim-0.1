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
            rows.Add(((head + WhoMakes(s, f, data, res, need - have)).TrimEnd(), false));
        }
        // a bigger room takes air as well, and opens only with it in
        if (NewAirM3(data, to) * s.RoomN2KgM3 is > 0.5 and var gas)
        {
            double spare = Math.Max(0, GasToSpare(s, data)); bool enough = spare >= gas;
            rows.Add((string.Format(Inv, "Air for the bigger room: {0:0} kg of buffer gas. The tanks can spare {1:0}{2}", gas, Math.Floor(spare), enough ? "" : ". It is built without the rest, and opens only with it"), enough));
        }
        return rows;
    }

    /// <summary>Who makes a Mars material, and how long so many kg of it take at the pace of the sol ahead (the forecast's; null: no words about time yet). "": nothing does.</summary>
    static string WhoMakes(ColonySnapshot s, ForecastSnapshot? f, GameData data, string res, double kg)
    {
        if (MakerOf(s, data, res) is { } by)
        {
            double sol = PaceKg(f, res);
            string pace = f == null ? "" : sol > LeastPaceKg ? string.Format(Inv, ", {0:0.0} kg a sol now: about {1:0} {2}", sol, Math.Ceiling(kg / sol), kg <= sol ? "sol" : "sols")
                : by.Off ? ", and it is switched off" : ", and nothing comes of it now: its card says why";
            return $"The {Low(by.Name)} makes it{pace}";
        }
        if (s.Buildings.FirstOrDefault(b => b.Work is { Down: false } && Makes(data.Buildings[b.Kind], res)) is { } site) return $"The {Low(site.Name)} will make it, once it is built";
        // nothing here makes it: the first kind the build menu has for it, and what opens that
        if (data.Buildings.Values.FirstOrDefault(d => d.Buildable && d.Menu != null && d.Fit == null && Makes(d, res)) is not { } kind) return "";
        string way = s.Tech is { } t && t.Locks.TryGetValue(kind.Id, out var lk) ? (lk.ByTier ? TierWords(lk, data) : LockWords(t, lk, data)) : "You can build one now";
        return $"A {Low(kind.Name)} makes it, and none stands here. {way}";
    }

    /// <summary>The building that makes it here, one that runs before one that is off or worn out. Null: none stands.</summary>
    static BuildingSnap? MakerOf(ColonySnapshot s, GameData data, string res)
        => s.Buildings.Where(b => b.Work == null && Makes(data.Buildings[b.Kind], res)).MinBy(b => b.Off || b.WornOut ? 1 : 0);

    /// <summary>For the build menu: who makes what this building is still short of, and how long that takes; of several, the one that takes longest. "": it lacks nothing made here.</summary>
    public static string MadeBy(ColonySnapshot s, ForecastSnapshot? f, GameData data, BuildingDef d)
    {
        var st = Stores(s);
        var l = d.Cost.Local.Select(x => (Res: x.Key, Lack: x.Value - (st.GetValueOrDefault(x.Key)?.Level ?? 0))).Where(x => x.Lack > 0.5).OrderByDescending(x => x.Lack / Math.Max(PaceKg(f, x.Res), 1e-9)).FirstOrDefault();
        return l.Res == null || WhoMakes(s, f, data, l.Res, l.Lack) is not { Length: > 0 } who ? "" : d.Cost.Local.Count > 1 ? $"{Cap(Why.Res(s.Labels, l.Res))}: {Low(who[..1])}{who[1..]}." : who + ".";
    }

    /// <summary>On the card of what makes it (hints.json deck_waits_on): how long until the base's next deck has all of it, with what goes into the deck's panels and has yet to be made. Null: no next deck, or it takes none.</summary>
    static DeckRow? NextDeckRow(ColonySnapshot s, ForecastSnapshot? f, GameData data, BuildingSnap b)
    {
        if (data.Hints.DeckWaitsOn.FirstOrDefault(r => Makes(data.Buildings[b.Kind], r)) is not { } res) return null;
        if (s.Buildings.FirstOrDefault(h => h.Work == null && h.Beds > 0 && h.Site == b.Site && data.Buildings.Values.Any(d => d.Upgrades == h.Kind && d.Fit == null)) is not { } home) return null;
        var to = data.Buildings.Values.First(d => d.Upgrades == home.Kind && d.Fit == null);
        var site = s.Buildings.FirstOrDefault(o => o.Work is { Down: false } && o.Kind == to.Id && Math.Abs(o.X - home.X) < 0.01 && Math.Abs(o.Y - home.Y) < 0.01);
        if (site == null && s.Tech?.Locks.ContainsKey(to.Id) == true) return null;
        var st = Stores(s);
        // what the deck still takes of a material: less what lies at its site or is on the way there
        double Takes(string r) => to.Cost.Local.TryGetValue(r, out var need) ? Math.Max(0, need - (site?.Work!.Materials.Where(m => m.Resource == r).Sum(m => m.HaveKg + m.CarriedKg) ?? 0)) : 0;
        double own = Takes(res), inside = 0;
        foreach (var made in to.Cost.Local.Keys)
            if (Math.Max(0, Takes(made) - (st.GetValueOrDefault(made)?.Level ?? 0)) is > 0 and var lack
                && data.Buildings.Values.SelectMany(d => d.Parts).FirstOrDefault(p => p.Type == PartType.Converter && p.Out.Any(q => q.Resource == made) && p.In.Any(q => q.Resource == res)) is { } bench)
                inside += lack * bench.In.First(q => q.Resource == res).PerSecond / bench.Out.First(q => q.Resource == made).PerSecond;
        if (!to.Cost.Local.ContainsKey(res)) return null;
        double lacks = own + inside - (st.GetValueOrDefault(res)?.Level ?? 0), pace = PaceKg(f, res);
        string tip = own + inside < 0.05 ? $"The {Low(to.Name)} has all the {Why.Res(s.Labels, res)} it takes" : string.Format(Inv, "The {0} takes {1:0.#} kg of {2}{3}. {4:0.#} kg is in store", Low(to.Name), own + inside, Why.Res(s.Labels, res),
            inside > 0.05 ? string.Format(Inv, ", {0:0.#} of it in the panels still to be made", inside) : "", st.GetValueOrDefault(res)?.Level ?? 0);
        string says = lacks <= 0.05 ? "enough" : f == null ? "running…" : pace <= LeastPaceKg ? string.Format(Inv, "{0:0.#} kg short", lacks)
            : string.Format(Inv, "in {0:0} {1}", Math.Max(1, Math.Ceiling(lacks / pace)), lacks <= pace ? "sol" : "sols");
        return new DeckRow($"{Cap(Why.Res(s.Labels, res))} for the {Low(to.Name)}", says, lacks <= 0.05 ? Tone.Good : f != null && pace <= LeastPaceKg ? Tone.Notice : Tone.Calm,
            tip + (lacks <= 0.05 || f == null ? "" : pace <= LeastPaceKg ? ", and none is made" : string.Format(Inv, ", and {0:0.0} kg a sol is made", pace)));
    }

    /// <summary>On the card of a building the crew are building up: how far the next tier is, who is at it, what it lacks, and what it brings. Null: nobody builds one over it.</summary>
    static DeckColumn? NextTierColumn(ColonySnapshot s, ForecastSnapshot? f, GameData data, BuildingSnap b)
    {
        BuildingSnap? site = null;
        foreach (var o in s.Buildings)
            if (o.Work is { Down: false } && Math.Abs(o.X - b.X) < 0.01 && Math.Abs(o.Y - b.Y) < 0.01 && data.Buildings[o.Kind] is { Fit: null } d && d.Upgrades == b.Kind) { site = o; break; }
        if (site == null) return null;
        var w = site.Work!; var to = data.Buildings[site.Kind]; var now = data.Buildings[b.Kind];
        string goTo = site.Id, why = Why.Site(site, s);
        var rows = new List<DeckRow>
        {
            new("Built", string.Format(Inv, "{0:0}%", Math.Floor(w.Done * 100)), Tone.Calm, Sentence(why) + string.Format(Inv, ". {0:0.0} of {1:0.0} crew-hours", w.DoneS / 3600, w.NeedS / 3600), goTo) { Bar = w.Done },
        };
        var at = s.Colonists.Where(c => c.Alive && c.JobFor == site.Id && c.Job is not (CrewJob.None or CrewJob.Eat or CrewJob.Rest)).Select(c => c.Name).ToList();
        rows.Add(new DeckRow("At it", at.Count == 0 ? "nobody now" : at.Count == 1 ? at[0] : string.Format(Inv, "{0} + {1}", at[0], at.Count - 1), Tone.Calm, at.Count == 0 ? Sentence(why) : string.Join(", ", at), goTo));
        // the worst of what is in no store yet, the rest in the hover; built but not filled: its air
        var lacks = Short(w).OrderByDescending(x => x.Kg).ToList();
        if (Why.AirIn(site) is { } air) rows.Add(new DeckRow("Air in", string.Format(Inv, "{0:0} of {1:0} kg", Math.Floor(air.Have), air.Need), Tone.Notice, Sentence(why), goTo));
        else if (lacks.Count == 0) rows.Add(new DeckRow("Short of", "nothing", Tone.Good, "All it takes is there or in the stores", goTo));
        else rows.Add(new DeckRow("Short of", string.Format(Inv, "{0:#,0} kg {1}", lacks[0].Kg, lacks[0].Word) + (lacks.Count > 1 ? string.Format(Inv, " + {0}", lacks.Count - 1) : ""), Tone.Notice, string.Join("\n", w.Materials.Where(m => !m.Piped && lacks.Any(l => l.Word == m.Word))
            .Select(m => (Kg: m.NeedKg - m.HaveKg - m.CarriedKg - m.SourceKg, m)).Select(x => (string.Format(Inv, "{0}: {1:0} kg. ", Cap(x.m.Word), x.Kg) + (x.m.IsKit ? "" : WhoMakes(s, f, data, x.m.Resource, x.Kg))).TrimEnd())), goTo));
        static double Bunks(BuildingDef d) => d.Parts.Where(p => p.Serves == "sleep").Sum(p => p.Get("seats", 0));
        double more = Bunks(to) - Bunks(now), room = NewAirM3(data, to);
        rows.Add(new DeckRow("You get", more > 0 ? string.Format(Inv, "+{0:0} bunks", more) : room > 0 ? string.Format(Inv, "+{0:0} m³", room) : "see here", Tone.Good, to.Blurb + (more > 0 && room > 0 ? string.Format(Inv, " Bunks: {0:0} now, {1:0} then. Room: {2:0} m³ now, {3:0} then.", Bunks(now), Bunks(to), now.AirM3, to.AirM3) : ""), goTo));
        return new DeckColumn(to.Name.ToUpperInvariant(), rows);
    }

    const double LeastPaceKg = 0.05;   // under it nothing is made (display only)
    static double PaceKg(ForecastSnapshot? f, string res) => f?.SolFlows.GetValueOrDefault(res)?.MadeKg ?? 0;

    /// <summary>In how many sols what this building still lacks of Mars materials is made, at the pace of the sol ahead: 0 with all of it here or no forecast yet, endless when nothing is made.</summary>
    static double MadeInSols(ColonySnapshot s, ForecastSnapshot? f, GameData data, Dictionary<string, StoreSnap> st, BuildingDef d)
        => f == null ? 0 : d.Cost.Local.Max(l => l.Value - (st.GetValueOrDefault(l.Key)?.Level ?? 0) is > 0 and var lack ? Math.Max(PaceKg(f, l.Key), RestingKg(s, data, st, l.Key)) is > LeastPaceKg and var sol ? lack / sol : double.PositiveInfinity : 0);

    /// <summary>For the build menu: in how many sols the Mars materials this building is still short of are made ("in 3 sols"), and is that too far off for "Ready now" (hints.json
    /// ready_within_sols). Null: no forecast yet, or it lacks nothing.</summary>
    public static (string In, bool Far)? ShortFor(ColonySnapshot s, ForecastSnapshot? f, GameData data, BuildingDef d)
    {
        if (f == null || d.Cost.Local.Count == 0 || MadeInSols(s, f, data, Stores(s), d) is not (> 0 and var sols)) return null;
        return double.IsPositiveInfinity(sols) ? ("not made now", true) : (string.Format(Inv, "in {0:0} {1}", Math.Ceiling(sols), sols <= 1 ? "sol" : "sols"), sols > data.Hints.ReadyWithinSols);
    }

    /// <summary>What a shop that rests would make of an item in a sol if it were wanted: its stock level is reached (within one step) and no site waits for it, so the pace of the sol ahead
    /// says nothing. hale.json resting_pace_share of the plants' own pace. 0: it does not rest.</summary>
    static double RestingKg(ColonySnapshot s, GameData data, Dictionary<string, StoreSnap> st, string res)
        => s.Stocks.FirstOrDefault(x => x.Resource == res) is { Keep: > 0, ForSites: <= 1e-3 } k && k.Level >= k.Keep - Math.Max(0, k.Up - k.Keep)
            ? data.Hale.RestingPaceShare * ComesKgS(s, st, res, 3).KgS * s.SolS : 0;

    /// <summary>How much of what a building takes of a Mars material counts as here (kg): what lies in the stores; all of it when the shop only rests at its stock level and has the rest
    /// ready within that many sols (hale.json goal_reach_sols when left out). The stores never fill past the level by themselves, so nothing bigger would ever come up.</summary>
    static double CountsKg(ColonySnapshot s, GameData data, Dictionary<string, StoreSnap> st, string res, double kg, double? within = null)
    {
        double have = st.TryGetValue(res, out var x) ? x.Level : 0;
        return have >= kg || RestingKg(s, data, st, res) * (within ?? data.Hale.GoalReachSols) >= kg - have ? kg : have;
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

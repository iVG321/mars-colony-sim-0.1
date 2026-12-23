using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>One upgrade on a building's card: what it gives and costs, whether it is on, and the one thing to press (Press "fit:BUILDING:UPGRADE" or "unfit:BUILDING:UPGRADE");
/// No: why not now (null: go ahead). Job: the crew are at it (Press "cancel:SITE" calls a fitting off).</summary>
public sealed record UpgradeRow(UpgradeDef Def, bool Fitted, IReadOnlyList<string> Gives, IReadOnlyList<string> Costs, string Takes, string? Press, string? Verb, string? No, bool Job);

/// <summary>Building upgrades in words: the card's rows, and HALE-9's offer of one that answers a trouble the colony has.</summary>
public static partial class Deck
{
    /// <summary>The site over a building where the crew fit an upgrade or take one out, or null.</summary>
    static BuildingSnap? FitJob(ColonySnapshot s, GameData data, BuildingSnap b)
        => s.Buildings.FirstOrDefault(o => o.Work != null && o.Id != b.Id && Math.Abs(o.X - b.X) < 0.01 && Math.Abs(o.Y - b.Y) < 0.01 && data.Buildings[o.Kind].Fit != null);

    static string Mats(ColonySnapshot s, BuildCost c) => string.Join(", ", c.Local.Select(l => string.Format(Inv, "{0:0} kg {1}", l.Value, Why.Res(s.Labels, l.Key))));

    /// <summary>The slots of a building in words ("1 of 2 used"), or "" for one that takes no upgrades of its own.</summary>
    public static string SlotWords(GameData data, BuildingSnap b) => data.Buildings[b.Kind].Slots is var n and > 0 ? $"{b.Fits.Count} of {n} used" : "";

    /// <summary>The card's column: its slots, and each upgrade on it with what it gives and costs in the hover. Null for a building that takes none.</summary>
    static DeckColumn? UpgradeColumn(ColonySnapshot s, GameData data, BuildingSnap b)
    {
        var rows = UpgradeRows(s, data, b);
        if (rows.Count == 0) return null;
        var list = new List<DeckRow>();
        if (SlotWords(data, b) is { Length: > 0 } slots) list.Add(new DeckRow("Slots", slots, Tone.Calm, "Upgrades of its own this building takes. Press Upgrades to see them"));
        foreach (var r in rows.Where(r => r.Fitted || r.Job))
            list.Add(new DeckRow(r.Def.Label, r.Job ? (r.No!.Contains("out") ? "coming out" : "being fitted") : r.Def.Global ? "on all" : "fitted", r.Job ? Tone.Notice : Tone.Good,
                string.Join("\n", r.Gives.Select(x => "Gives " + x).Concat(r.Costs.Select(x => "Costs " + x)))));
        return new DeckColumn("UPGRADES", list);
    }

    /// <summary>Every upgrade that goes on this building: the fitted first, then the rest in the file's order, its own before those for its whole kind.</summary>
    public static IReadOnlyList<UpgradeRow> UpgradeRows(ColonySnapshot s, GameData data, BuildingSnap b)
    {
        var rows = new List<UpgradeRow>();
        if (b.Work != null || data.Upgrades.Count == 0) return rows;
        var job = FitJob(s, data, b);
        bool busy = job != null || s.Buildings.Any(o => o.Work != null && o.Id != b.Id && Math.Abs(o.X - b.X) < 0.01 && Math.Abs(o.Y - b.Y) < 0.01);
        foreach (var u in data.Upgrades.Values)
        {
            if (!u.Fits.Contains(b.Kind)) continue;
            bool on = (u.Global ? s.Upgrades : b.Fits).Contains(u.Id), here = job != null && data.Buildings[job.Kind].Fit == u;
            string takes = string.Join(", ", u.Cost.Local.Select(l => string.Format(Inv, "{0:0} kg {1}", l.Value, Why.Res(s.Labels, l.Key))
                + (!on && !here && s.Stores.Where(x => x.Resource == l.Key).Sum(x => x.Level) is var have && have < l.Value - 1e-6 ? string.Format(Inv, " ({0:0} here)", have) : ""))) + string.Format(Inv, "; {0:0} crew-hours", u.Cost.CrewHours);
            string? no = here ? (job!.Work!.Down ? "The crew are taking it out" : "The crew are fitting it") : busy ? "The crew are at this building already" : null;
            string? press = null, verb = null;
            if (here) { if (!job!.Work!.Down) (press, verb) = ("cancel:" + job.Id, "Call it off"); }
            else if (on) { if (!u.Global) (press, verb) = ($"unfit:{b.Id}:{u.Id}", "Take it out"); }
            else
            {
                (press, verb) = ($"fit:{b.Id}:{u.Id}", u.Global ? "Fit it for all" : "Fit it");
                no ??= FitNo(s, data, b, u);
            }
            rows.Add(new UpgradeRow(u, on, u.Gives.Select(g => g.Words).ToList(), u.Costs.Select(g => g.Words).ToList(), takes, press, verb, no, here));
        }
        return rows.OrderByDescending(r => r.Fitted || r.Job).ThenBy(r => r.Def.Global).ThenBy(r => r.Def.Order).ToList();
    }

    /// <summary>Why this upgrade cannot go on this building now, or null.</summary>
    static string? FitNo(ColonySnapshot s, GameData data, BuildingSnap b, UpgradeDef u)
    {
        switch (Upgrading.Check(data, b.Kind, b.Fits, s.Upgrades, u))
        {
            case FitWhy.NoSlot: return "No slot free: take another one out first";
            case FitWhy.Clash: return $"Not together with {data.Upgrades[b.Fits.First(f => data.Upgrades[f].Group == u.Group)].Label.ToLowerInvariant()}";
            case FitWhy.Fitted: return "It is on already";
            case FitWhy.NotForThis: return "It does not go on this building";
        }
        if (u.Global && s.Buildings.Any(o => data.Buildings[o.Kind].Fit == u)) return "The crew are fitting it at another one";
        if (s.Tech is { } t && t.Locks.TryGetValue(u.JobKind(b.Kind), out var lk))
            return lk.NeedsResearch ? $"Research {NodeLabel(t, lk.Node)} in the science lab first (K)" : $"Needs {string.Join(" and ", lk.DarkParents.Select(p => NodeLabel(t, p)))} first (tech map, K)";
        return null;
    }

    /// <summary>Which of the troubles an upgrade can name (HintsDef.Troubles) the colony has now.</summary>
    static HashSet<string> TroublesNow(Look at)
    {
        var (s, f, data, h) = (at.S, at.F, at.Data, at.Data.Hints);
        var now = new HashSet<string>(StringComparer.Ordinal);
        void If(bool x, string what) { if (x) now.Add(what); }
        If(at.ShortNights, "power");
        var (wantKg, kgS) = SteelShort(at);
        If(kgS > 0 && wantKg / (kgS * s.SolS) > h.MetalMoreSols, "steel");
        If(SlowSites(at).Count > 0, "slow");
        foreach (var (res, _) in h.StockKinds) If(StockOutSols(s, f, data, res).Sols != null, res == "food" ? "food" : "water");
        If(BunksWanted(s, data, at.Stock) != null, "bunks");
        If(f?.SparesOutAtRateSols is { } so && so < h.SparesShortSols, "spares");
        If(s.Buildings.Any(b => b.Work == null && WornOften(b, h)), "wear");
        If(s.Buildings.Where(b => b.Work == null && !b.Off).Sum(b => b.OperateSeats) > h.HandsShare * s.Crew.Alive, "hands");
        If(s.Buildings.Count(b => b.Cleaning != null) > s.Crew.Alive / 2, "dust");
        If(s.Buildings.Any(b => Queues(b, h)), "queue");
        return now;
    }

    /// <summary>What sites wait long for though a plant here makes it (hints.json slow_sols): the good, how much is missing, and the first site that waits.</summary>
    static Dictionary<string, (double Kg, string Site)> SlowSites(Look at)
    {
        var slow = new Dictionary<string, (double Kg, string Site)>(StringComparer.Ordinal);
        foreach (var b in at.S.Buildings)
            if (b.Work is { Down: false } w && at.Data.Buildings[b.Kind].Fit == null)
                foreach (var x in w.Materials)
                    if (x.NeedKg - x.HaveKg - x.CarriedKg is var lacks and > 1e-3) slow[x.Resource] = slow.TryGetValue(x.Resource, out var o) ? (o.Kg + lacks, o.Site) : (lacks, at.Data.Buildings[b.Kind].Name.ToLowerInvariant());
        foreach (var (res, (kg, site)) in slow.ToList())
        {
            double lacks = kg - at.Has(res), kgS = at.S.Buildings.Where(b => b.Work == null && !b.Off).Sum(b => MadeKgS(b, res));
            if (kgS <= 0 || lacks / (kgS * at.S.SolS) <= at.Data.Hints.SlowSols) slow.Remove(res); else slow[res] = (lacks, site);
        }
        return slow;
    }

    static double MadeKgS(BuildingSnap b, string res) => b.Parts.Sum(p => p.Out.Sum(o => o.Item1 == res ? o.Item2 : 0));

    /// <summary>The spares this building's wearing parts eat in a sol, at the rate they wear now.</summary>
    static double SparesPerSol(BuildingSnap b) => b.Wear.Sum(w => w.SolsToBreak is > 0.1 and var left ? w.SparesKg * w.Condition / left : 0);
    static double Draw(BuildingSnap b) => Math.Max(Math.Abs(b.PowerW), b.Parts.Sum(p => p.In.Sum(x => x.Item1 == "power" ? x.Item2 : 0)));

    static bool WornOften(BuildingSnap b, HintsDef h) => b.Wear.Any(w => w.Condition > 0.05 && w.SolsToBreak is { } left && left / w.Condition < h.OftenWornSols);
    static bool Queues(BuildingSnap b, HintsDef h) => b.Lock is { Done: > 20 } l && l.WaitedS / l.Done > h.QueueWaitMin * 60;

    /// <summary>An upgrade that answers a trouble the colony has (upgrades.json helps) and makes none of its others worse (not_in), with its parts lying spare: the first in the file's
    /// order, on the building where it does most. Not researched yet, the row is its research; and so it is while a goal asks for upgrades. One at a time.</summary>
    static Want? UpgradeNeed(Look at)
    {
        var (s, data) = (at.S, at.Data);
        if (s.Sol < data.Hints.UpgradeFromSol || data.Upgrades.Count == 0 || s.Buildings.Any(b => data.Buildings[b.Kind].Fit != null)) return null;
        return new Want("upgrade", null, s.Sol) { Say = purse => One(UpgradeRowNow(at, purse)) };
    }

    static Need? UpgradeRowNow(Look at, Purse purse)
    {
        var (s, data, h) = (at.S, at.Data, at.Data.Hints);
        var troubles = TroublesNow(at);
        bool goal = s.Earth?.Goals.Any(g => g.State == GoalState.Open && data.Earth.Goals.Any(d => d.Id == g.Id && d.Fitted > 0)) == true;
        var slow = SlowSites(at);
        // is this building where the upgrade answers one of them
        bool Answers(UpgradeDef u, BuildingSnap b) => u.Helps.Any(t => troubles.Contains(t) && t switch
        {
            "slow" => slow.Keys.Any(r => MadeKgS(b, r) > 0), "steel" => h.MetalWants.Any(r => MadeKgS(b, r) > 0), "wear" => WornOften(b, h), "queue" => Queues(b, h), _ => true,
        });
        foreach (var u in data.Upgrades.Values)
        {
            bool helps = u.Helps.Any(troubles.Contains) && !u.NotIn.Any(troubles.Contains);
            if (!helps && !goal) continue;
            // where it does most, the first of them that it can go on. What the whole colony is short of is answered at that one building and not then at the next and the next
            bool spares = !troubles.Contains("slow") && !troubles.Contains("steel") && (u.Helps.Contains("wear") || u.Helps.Contains("spares"));
            var hosts = s.Buildings.Where(b => b.Work == null && !b.Off && u.Fits.Contains(b.Kind)).OrderByDescending(b => spares ? SparesPerSol(b) : Draw(b)).ThenBy(b => b.Id, StringComparer.Ordinal).ToList();
            bool Free(BuildingSnap b) => Upgrading.Check(data, b.Kind, b.Fits, s.Upgrades, u) == FitWhy.Ok && !s.Buildings.Any(o => o.Work != null && Math.Abs(o.X - b.X) < 0.01 && Math.Abs(o.Y - b.Y) < 0.01);
            bool each = u.Helps.Any(t => troubles.Contains(t) && t is "slow" or "steel" or "wear" or "bunks" or "hands" or "queue");   // these are a building's own, or one more helps again
            var host = !helps ? null : hosts.Where(b => Answers(u, b)).Take(each ? hosts.Count : 1).FirstOrDefault(Free);
            if (host == null) helps = false;
            hosts.RemoveAll(b => !Free(b));
            host ??= goal ? hosts.FirstOrDefault() : null;
            if (host == null) continue;
            string kind = u.JobKind(host.Kind), name = host.Name.ToLowerInvariant();
            if (s.Tech is { } t && t.Locks.TryGetValue(kind, out var lk))
            {
                if (lk.NeedsResearch && t.Node(lk.Node) is { Research: LabWhy.Ok or LabWhy.Samples } n)   // Hints' Add makes the button the research, or the trip for its samples
                    return new Need($"Research: {n.Label}", helps ? $"{Cap(u.Label.ToLowerInvariant())} for the {name}: {u.Hale.Replace("{building}", name)}" : "Mars-made parts for what stands already. A goal asks for one", Tone.Notice, "goals", null)
                        { Verb = "", Press = "place:" + kind };
                continue;
            }
            // only a real trouble is a reason to fit one; its parts must be spare after all that comes first
            if (!helps) continue;
            string? good = u.Helps.Contains("slow") ? slow.Keys.FirstOrDefault(r => MadeKgS(host, r) > 0) : null;
            string held = good != null ? string.Format(Inv, "The {0} waits on {1:0} kg {2}. ", slow[good].Site, slow[good].Kg, Why.Res(s.Labels, good)) : "";
            if (u.Cost.Local.Any(l => purse.Spare("upgrade", l.Key) < l.Value)) continue;
            return new Need($"{u.Label} for {(u.Global ? "every " : "the ")}{name}", held + u.Hale.Replace("{building}", name), Tone.Notice, "industry", null)
                { Verb = $"Fit it · {Mats(s, u.Cost)}", Press = $"fit:{host.Id}:{u.Id}" };
        }
        return null;
    }
}

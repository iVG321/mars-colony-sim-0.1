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

    static string Mats(ColonySnapshot s, BuildCost c) => string.Join(", ", c.Local.Select(l => Why.Amount(s.Labels, l.Key, l.Value)));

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
            var cost = u.CostOn(b.Kind);
            // a kit from Earth: with none in store it can only come off another machine
            var from = u.FromEarth && !on && !here && SetsFree(s, data, u) == 0 ? s.Buildings.Where(o => o.Work == null && o.Id != b.Id && o.Fits.Contains(u.Id) && !WorkOn(s, o)).ToList() : null;
            if (from is { Count: 0 }) continue;
            string takes = string.Join(", ", cost.Local.Select(l => Why.Amount(s.Labels, l.Key, l.Value)
                + (!on && !here && s.Stores.Where(x => x.Resource == l.Key).Sum(x => x.Level) is var have && have < l.Value - 1e-6 && u.Covers == null && !u.FromEarth ? string.Format(Inv, " ({0:0} here)", have) : ""))) + string.Format(Inv, "; {0:0} crew-hours", cost.CrewHours);
            string? no = here ? (job!.Work!.Down ? "The crew are taking it out" : "The crew are fitting it") : busy ? $"One thing at a time in here: {Low((job ?? s.Buildings.First(o => o.Work != null && o.Id != b.Id && Math.Abs(o.X - b.X) < 0.01 && Math.Abs(o.Y - b.Y) < 0.01)).Name)} first" : null;
            string? press = null, verb = null;
            IReadOnlyList<string> Lines(IReadOnlyList<UpgradeChange> of) => u.Stops && on && of == u.Costs ? new[] { "Taking them out stops it in the same way" } : of.Select(g => StopIn(s, data, b, u, RoundsIn(u, CoverWords(s, u, b.Kind, g.Words)))).ToList();
            if (from != null)
            {
                no ??= FitNo(s, data, b, u);
                foreach (var o in from)
                    rows.Add(new UpgradeRow(u, false, Lines(u.Gives), Lines(u.Costs), string.Format(Inv, "the kit from the {0}; {1:0} crew-hours", Low(o.Name), cost.CrewHours * (1 + data.Spine.TeardownShare)), $"refit:{b.Id}:{u.Id}:{o.Id}", $"Move it here from the {Low(o.Name)}", no, false));
                continue;
            }
            if (here) { (press, verb) = ("cancel:" + job!.Id, "Call it off"); no = null; }
            else if (on) { if (!u.Global) (press, verb) = ($"unfit:{b.Id}:{u.Id}", "Take it out"); }
            else
            {
                (press, verb) = ($"fit:{b.Id}:{u.Id}", u.Global ? "Fit it for all" : "Fit it");
                no ??= FitNo(s, data, b, u);
            }
            rows.Add(new UpgradeRow(u, on, Lines(u.Gives), Lines(u.Costs), takes, press, verb, no, here));
        }
        return rows.OrderByDescending(r => r.Fitted || r.Job).ThenBy(r => r.Def.Global).ThenBy(r => r.Def.Order).ToList();
    }

    /// <summary>The words of a covering with its numbers for this kind of room put in (data/FORMAT.md, upgrades, covers).</summary>
    static string CoverWords(ColonySnapshot s, UpgradeDef u, string kind, string words)
        => !words.Contains('{') || !s.Covers.TryGetValue(u.Id + "/" + kind, out var c) ? words : words
            .Replace("{flare_now}", Pct(c.FlareNow)).Replace("{flare_then}", Pct(c.FlareThen)).Replace("{flare_times}", string.Format(Inv, "{0:0.#}", c.FlareNow / c.FlareThen))
            .Replace("{dose_now}", string.Format(Inv, "{0:0}", c.DoseNow)).Replace("{dose_then}", string.Format(Inv, "{0:0}", c.DoseThen))
            .Replace("{heat_kept}", string.Format(Inv, "{0:0}%", c.HeatKept * 100)).Replace("{thick_cm}", string.Format(Inv, "{0:0}", c.ThickM * 100));

    /// <summary>And of a robotics kit, with its hours and its speed.</summary>
    static string RoundsIn(UpgradeDef u, string words) => u.Rounds is not { } r ? words : words.Replace("{speed}", string.Format(Inv, "{0:0}%", r.Speed * 100))
        .Replace("{every_h}", r.EveryH.ToString("0", Inv)).Replace("{slow_h}", r.SlowH.ToString("0", Inv)).Replace("{stop_h}", r.StopH.ToString("0", Inv));

    /// <summary>And of one its machine stands still for: how long, and what the battery has to carry meanwhile (the hours off, a quarter more than the bare work for the meal in between, and half of the climb back).</summary>
    static string StopIn(ColonySnapshot s, GameData data, BuildingSnap b, UpgradeDef u, string words)
    {
        if (!u.Stops || !words.Contains('{')) return words;
        var (off, ramp, cover, heat, kwh) = StopNow(s, data, b, u);
        return words.Replace("{off_h}", off.ToString("0", Inv)).Replace("{ramp_h}", ramp.ToString("0", Inv)).Replace("{cover_h}", cover.ToString("0", Inv))
            .Replace("{kwh}", kwh.ToString("0", Inv)).Replace("{heat}", heat >= 1 ? string.Format(Inv, " ({0:0} of it heat, for the rooms it warms now)", heat) : "").Replace("{has_kwh}", (s.BatteryFrac * s.BatteryCapacityJ / 3.6e6).ToString("0", Inv));
    }

    /// <summary>The hours it stands still, its climb back, the hours that have to be covered, and the heat and everything (kWh) that is missing in them.</summary>
    static (double OffH, double RampH, double CoverH, double HeatKwh, double Kwh) StopNow(ColonySnapshot s, GameData data, BuildingSnap b, UpgradeDef u)
    {
        var cost = u.CostOn(b.Kind);
        double off = Math.Ceiling(cost.CrewHours / Math.Max(1, cost.Crew) * 1.25), ramp = data.Buildings[b.Kind].Parts.Where(p => p.Type == PartType.Generator).Select(p => p.Get("ramp_h", 0)).DefaultIfEmpty(0).Max(), cover = off + ramp / 2;
        double heat = b.Radiator is { PipeM: > 0 } ? s.PipedMeanW / 1000 * cover : 0;   // the rooms it warms go onto their electric heaters meanwhile
        return (off, ramp, cover, heat, (b.Radiator?.RatedW ?? 0) / 1000 * cover + heat);
    }

    static string Pct(double share) => string.Format(Inv, share < 0.1 ? "{0:0.#}%" : "{0:0}%", share * 100);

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
        if (u.Id == DirtBank && StormNow(s) is { } st && s.Sol >= st.StartSol - 0.5 && s.Stores.Where(x => x.Resource == "regolith").Sum(x => x.Level) is var dirt && dirt < u.Cost.Local.GetValueOrDefault("regolith"))
            return string.Format(Inv, "Only {0:0} kg of dirt here, and the digger rests in the storm", dirt);
        if (u.People.ContainsKey("sleep") && s.Colonists.All(c => !c.Alive || c.HomeId != b.Id)) return "Nobody sleeps in here";
        if (u.Global && s.Buildings.Any(o => data.Buildings[o.Kind].Fit == u)) return "The crew are fitting it at another one";
        if (s.Tech is { } t && t.Locks.TryGetValue(u.JobKind(b.Kind), out var lk))
            return lk.ByTier ? TierWords(lk, data) : lk.NeedsResearch ? $"Research {NodeLabel(t, lk.Node)} in the science lab first (K)" : $"Needs {string.Join(" and ", lk.DarkParents.Select(p => NodeLabel(t, p)))} first (tech map, K)";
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
        If(Lacking(at).Any(l => l.Sols > h.SlowSols), "slow");
        foreach (var (res, _) in h.StockKinds) If(StockOutSols(s, f, data, res).Sols != null, res == "food" ? "food" : "water");
        If(BunksWanted(s, data, at.Stock) != null, "bunks");
        If(SparesOut(s, f, data).Sols is { } so && so < h.SparesShortSols, "spares");
        If(s.Buildings.Any(b => b.Work == null && WornOften(b, h)), "wear");
        If(s.Buildings.Where(b => b.Work == null && !b.Off).Sum(b => b.SeatsToMan) > h.HandsShare * s.Crew.Alive, "hands");
        If(s.Buildings.Count(b => b.Cleaning != null) > s.Crew.Alive / 2, "dust");
        If(s.Buildings.Any(b => Queues(b, h)), "queue");
        return now;
    }

    /// <summary>A good building sites lack beyond what lies in the stores, though a plant here makes it: how much, how long till it is made with the plants running round the clock (sols), the first
    /// site that waits, and the good at the root of the wait: itself, or what its maker stands still for (parts wait on steel: the smelter is slow, not the workshop).</summary>
    sealed record Lack(string Good, double Kg, double Sols, string Site, string Root);

    /// <summary>All of them, the longest wait first.</summary>
    static List<Lack> Lacking(Look at)
    {
        var need = new Dictionary<string, (double Kg, string Site)>(StringComparer.Ordinal);
        foreach (var b in at.S.Buildings)
            if (b.Work is { Down: false } w && at.Data.Buildings[b.Kind].Fit == null)
                foreach (var x in w.Materials)
                    if (!x.Piped && x.NeedKg - x.HaveKg - x.CarriedKg is var kg and > 1e-3) need[x.Resource] = need.TryGetValue(x.Resource, out var o) ? (o.Kg + kg, o.Site) : (kg, at.Data.Buildings[b.Kind].Name.ToLowerInvariant());
        var lacks = new List<Lack>();
        foreach (var (res, (all, site)) in need)
            if (all - at.Has(res) is var kg and > 0 && ComesKgS(at.S, at.Stock, res, 3) is { KgS: > 0 } c) lacks.Add(new Lack(res, kg, kg / (c.KgS * at.S.SolS), site, c.Root));
        return lacks.OrderByDescending(l => l.Sols).ThenBy(l => l.Good, StringComparer.Ordinal).ToList();
    }

    /// <summary>How fast a good can come (kg/s): what its makers make, held back by an input with less than a sol in store that comes slower than they would take it; and the good that sets the pace.</summary>
    static (double KgS, string Root) ComesKgS(ColonySnapshot s, Dictionary<string, StoreSnap> st, string res, int deep)
    {
        double makes = 0; var takes = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var b in s.Buildings)
            if (b.Work == null && !b.Off)
                foreach (var p in b.Parts)
                {
                    double kgS = p.Out.Sum(o => o.Item1 == res ? o.Item2 : 0);
                    if (kgS <= 0) continue;
                    makes += kgS;
                    foreach (var (input, rate) in p.In) if (st.TryGetValue(input, out var x) && x.Level < rate * s.SolS) takes[input] = takes.GetValueOrDefault(input) + rate;
                }
        var pace = (KgS: makes, Root: res);
        if (makes > 0 && deep > 0)
            foreach (var (input, rate) in takes)
                if (ComesKgS(s, st, input, deep - 1) is { KgS: > 0 } c && makes * c.KgS / rate < pace.KgS) pace = (makes * c.KgS / rate, c.Root);
        return pace;
    }

    /// <summary>A building's place to the centimetre: a site over it shares it.</summary>
    static (long, long) Spot(BuildingSnap b) => ((long)Math.Round(b.X * 100), (long)Math.Round(b.Y * 100));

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
        if (s.Sol < data.Hints.UpgradeFromSol || data.Upgrades.Count == 0 || s.Buildings.Any(b => data.Buildings[b.Kind].Fit is { Covers: null })) return null;
        return new Want("upgrade", null, s.Sol) { Say = purse => One(UpgradeRowNow(at, purse)) };
    }

    static Need? UpgradeRowNow(Look at, Purse purse)
    {
        var (s, data, h) = (at.S, at.Data, at.Data.Hints);
        var troubles = TroublesNow(at);
        bool goal = s.Earth?.Goals.Any(g => g.State == GoalState.Open && data.Earth.Goals.Any(d => d.Id == g.Id && d.Fitted > 0)) == true;
        var lacks = Lacking(at);
        var slow = lacks.Where(l => l.Sols > h.SlowSols).ToList();
        // gathered once: every upgrade asks every building, and a colony has thousands
        var taken = s.Buildings.Where(o => o.Work != null).Select(o => Spot(o)).ToHashSet();
        var fitted = s.Buildings.SelectMany(o => o.Fits).ToHashSet(StringComparer.Ordinal);
        // is this building where the upgrade answers one of them
        bool Answers(UpgradeDef u, BuildingSnap b) => u.Helps.Any(t => troubles.Contains(t) && t switch
        {
            "slow" => slow.Any(l => MadeKgS(b, l.Root) > 0), "steel" => h.MetalWants.Any(r => MadeKgS(b, r) > 0), "wear" => WornOften(b, h), "queue" => Queues(b, h), _ => true,
        });
        foreach (var u in data.Upgrades.Values)
        {
            if (u.Covers != null || u.FromEarth) continue;   // he has a row of its own for those (BagsHint)
            bool helps = u.Helps.Any(troubles.Contains) && !u.NotIn.Any(x => x != "slow" && troubles.Contains(x));   // "slow" goes by the plant, below
            helps &= !fitted.Contains(u.Id);   // he names an upgrade once: with one at work the player knows it, and where else it goes is theirs to pick
            if (!helps && !goal) continue;
            // where it does most, the first of them that it can go on
            bool spares = u.Helps.Contains("wear") || u.Helps.Contains("spares");
            var hosts = s.Buildings.Where(b => b.Work == null && !b.Off && u.Fits.Contains(b.Kind)).OrderByDescending(b => spares ? SparesPerSol(b) : Draw(b)).ThenBy(b => b.Id, StringComparer.Ordinal).ToList();
            bool Free(BuildingSnap b) => Upgrading.Check(data, b.Kind, b.Fits, s.Upgrades, u) == FitWhy.Ok && !taken.Contains(Spot(b));
            bool slower = u.NotIn.Contains("slow");   // never at a plant that makes what a site still lacks
            var able = helps ? hosts.Where(b => Answers(u, b) && Free(b) && !(slower && lacks.Any(l => MadeKgS(b, l.Good) > 0 || MadeKgS(b, l.Root) > 0))).ToList() : new List<BuildingSnap>();
            // of the plants that hold a site up, the one behind the longest wait
            var ends = u.Helps.Contains("slow") ? slow.FirstOrDefault(l => able.Any(b => MadeKgS(b, l.Root) > 0)) : null;
            var host = ends != null ? able.First(b => MadeKgS(b, ends.Root) > 0) : able.FirstOrDefault();
            if (host == null) helps = false;
            hosts.RemoveAll(b => !Free(b));
            host ??= goal ? hosts.FirstOrDefault() : null;
            if (host == null) continue;
            string kind = u.JobKind(host.Kind), name = Low(host.Name);
            if (s.Tech is { } t && t.Locks.TryGetValue(kind, out var lk))
            {
                if (lk.NeedsResearch && t.Node(lk.Node) is { Research: LabWhy.Ok or LabWhy.Samples } n)   // Hints' Add makes the button the research, or the trip for its samples
                    return new Need($"Research: {n.Label}", helps ? $"{Cap(u.Label.ToLowerInvariant())} for the {name}: {u.Hale.Replace("{building}", name)}" : "Mars-made parts for what stands already. A goal asks for one", Tone.Notice, "goals", null)
                        { Verb = "", Press = "place:" + kind };
                continue;
            }
            // only a real trouble is a reason to fit one; its parts must be spare after all that comes first
            if (!helps) continue;
            // it ends the longest wait of all: then it may have what lies here, even what the sites lack too (of the good they wait for only if much is still to come)
            string held = ends != null ? string.Format(Inv, "The {0} waits on {1:0} kg {2}. ", ends.Site, ends.Kg, Why.Res(s.Labels, ends.Good)) : "";
            if (u.CostOn(host.Kind).Local.Any(l => ends != null && ends == slow[0] ? at.Has(l.Key) - SitesLeaveKg(data, l.Key) < l.Value || l.Key == ends.Good && ends.Kg < 3 * l.Value : purse.Spare("upgrade", l.Key) < l.Value)) continue;
            return new Need($"{u.Label} for {(u.Global ? "the whole colony" : "the " + name)}", held + u.Hale.Replace("{building}", name), Tone.Notice, "industry", null)
                { Verb = $"Fit it · {Mats(s, u.CostOn(host.Kind))}", Press = $"fit:{host.Id}:{u.Id}" };
        }
        return null;
    }
}

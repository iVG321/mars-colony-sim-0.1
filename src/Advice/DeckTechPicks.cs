using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>A box of the tech map HALE-9 would do next: its node, why, and what to press ("lab:node:ID", "survey:VEHICLE", "place:KIND"; null: nothing to press now, Verb says
/// what it waits for). Research: it is a lab job, not a building. Lead: the kind it leads to, if that is the reason.</summary>
public sealed record TechPick(string Node, string Why, string Verb, string? Press, bool Research, string? Lead = null);

/// <summary>HALE-9 and the tech map: the one or two boxes he marks, the row of a lab that stands idle, and the nudge to build one.</summary>
public static partial class Deck
{
    const int PicksMost = 2;

    /// <summary>The boxes he marks now: what answers a trouble the colony has (hints.json research_for), then what the leads (unlock_leads) wait for.
    /// In a new colony the building he marks is the next one of his list (data/steps.json), so the map and his card never point at two things; the lab's own pick stays beside it.</summary>
    public static IReadOnlyList<TechPick> TechPicks(ColonySnapshot s, ForecastSnapshot? f, GameData data)
    {
        var at = new Look(s, f, data);
        var picks = TechPicks(at);
        if (!StepsOn(s, data)) return picks;
        var lab = picks.Where(p => p.Research).Take(PicksMost - 1);
        var next = data.Steps.Steps.FirstOrDefault(d => d.Place is { } k && at.Placed.GetValueOrDefault(k) == 0 && !s.Tech!.Locks.ContainsKey(k) && data.Tech.NodeOf(k) >= 0);
        return next == null ? lab.ToList() : lab.Prepend(new TechPick(data.Tech.Nodes[data.Tech.NodeOf(next.Place!)].Id, next.Why.TrimEnd('.'), next.Verb ?? "", "place:" + next.Place, false)).ToList();
    }

    static IReadOnlyList<TechPick> TechPicks(Look at)
    {
        var (s, data, h) = (at.S, at.Data, at.Data.Hints);
        var picks = new List<TechPick>();
        if (s.Tech is not { AllOpen: false } t) return picks;
        void Add(TechPick? p) { if (p != null && picks.Count < PicksMost && picks.All(x => x.Node != p.Node)) picks.Add(p); }

        var troubles = TroublesNow(at);
        foreach (var (what, nodes) in h.ResearchFor)
            if (troubles.Contains(what))
                Add(nodes.Select(t.Node).Where(n => n != null && LabTag(n, t) > 0 && HasUse(at, n)).Select(n => LabPick(at, t, n!, h.ResearchWhy[what], null)).FirstOrDefault());
        foreach (var kind in h.UnlockLeads)
        {
            if (picks.Count >= PicksMost) break;
            if (!LeadDue(at, kind) || !t.Locks.TryGetValue(kind, out var lk)) continue;
            string name = at.Name(kind), good = h.LeadWhy.TryGetValue(kind, out var w) ? $"{name}: {w[..1].ToLowerInvariant()}{w[1..]}" : name;
            if (lk.NeedsResearch) { if (t.Node(lk.Node) is { } n && LabTag(n, t) > 0) Add(LabPick(at, t, n, good, kind)); }
            else if (Unlock(at, at.Place(name, "", Tone.Notice, kind, "goals")) is { Press: { } p } step && p.StartsWith("place:", StringComparison.Ordinal) && data.Tech.NodeOf(p[6..]) is var k and >= 0)
                Add(new TechPick(data.Tech.Nodes[k].Id, $"It is on the way to the {KindWord(data, kind)}", $"Place {Low(at.Name(p[6..]))}", p, false, kind));
        }
        // nothing for the lab in that: the research a lead waits for further down, so the bench does not stand empty while the crew builds the rest
        if (!picks.Any(p => p.Research) && OnTheWay(at, t) is { } way)
        {
            if (picks.Count >= PicksMost) picks.RemoveAt(picks.Count - 1);
            picks.Add(way);
        }
        return picks;
    }

    /// <summary>The first dark box right under a lead that the lab can take now, or null.</summary>
    static TechPick? OnTheWay(Look at, TechSnap t)
    {
        foreach (var kind in at.Data.Hints.UnlockLeads)
            if (t.Locks.TryGetValue(kind, out var lk) && !lk.NeedsResearch && LeadDue(at, kind)
                && lk.DarkParents.Append(lk.Node).Select(t.Node).FirstOrDefault(n => n != null && LabTag(n, t) > 0 && HasUse(at, n)) is { } n)
                return LabPick(at, t, n, $"It is on the way to the {KindWord(at.Data, kind)}", kind);
        return null;
    }

    /// <summary>Research as a pick: start it, fetch the samples it lacks, or what it waits for.</summary>
    static TechPick LabPick(Look at, TechSnap t, TechNodeSnap n, string why, string? lead)
    {
        // a kit that waits for the research and is not at the depot yet: when it comes
        if (n.Kinds.FirstOrDefault(k => k.KitWaits) is { } kit && at.S.Earth?.Depot.FirstOrDefault(d => d.Item == "kit:" + kit.Kind) is { Left: <= 0, NextSol: var next } && next > at.S.Sol)
            why += string.Format(Inv, ". The first kit is due at the depot on sol {0:0}", next);
        if (t.Labs == 0) return new TechPick(n.Id, why, "It takes a science lab", null, true, lead);
        if (n.Samples > t.Samples)
        {
            string have = $"{n.Samples} rock samples, {t.Samples} here" + (t.SamplesAboard > 0 ? $", {t.SamplesAboard} on the rover" : "");
            return t.Samples + t.SamplesAboard < n.Samples && SurveyVehicle(at.S, at.Data) is { } v
                ? new TechPick(n.Id, $"{why}. It takes {have}", $"Send {Low(v.Name)} to survey", "survey:" + v.Id, true, lead)
                : new TechPick(n.Id, why, $"It takes {have}", null, true, lead);
        }
        return t.Job != null ? new TechPick(n.Id, why, "Next, when the lab is free", null, true, lead)
            : new TechPick(n.Id, why, ResearchVerb(n), "lab:node:" + n.Id, true, lead);
    }

    static string ResearchVerb(TechNodeSnap n) => string.Format(Inv, "Research it ({0:0.#} h{1})", n.ResearchS / 3600, n.Samples > 0 ? $", {Plural(n.Samples, "sample")}" : "");

    /// <summary>What the research opens can be had: a kit from Earth, or something here makes what it is built of.</summary>
    static bool HasUse(Look at, TechNodeSnap n) => n.Kinds.Any(k => k.KitWaits || k.MarsMade && NoMaker(at.S, at.Data, at.Stock, at.Data.Buildings[k.Kind]) == null);

    /// <summary>What a Mars-made kind takes that nothing here makes yet, in words ("parts and bricks"), or null.</summary>
    public static string? LacksWords(ColonySnapshot s, GameData data, string kind)
    {
        if (!data.Buildings.TryGetValue(kind, out var d)) return null;
        var lacks = d.Cost.Local.Where(l => !s.Buildings.Any(b => b.Work is not { Down: true } && data.Buildings.TryGetValue(b.Kind, out var m) && Makes(m, l.Key))
            && s.Stores.Where(x => x.Resource == l.Key).Sum(x => x.Level) < l.Value).Select(l => Why.Res(s.Labels, l.Key)).ToList();
        return lacks.Count == 0 ? null : lacks.Count == 1 ? lacks[0] : string.Join(", ", lacks.SkipLast(1)) + " and " + lacks[^1];
    }

    /// <summary>Hints: a lab with nothing to do and something worth doing, or a steady base with no lab at all. Calm rows, both.</summary>
    static IEnumerable<Need> LabRows(Look at)
    {
        var (s, f, data) = (at.S, at.F, at.Data);
        if (s.Tech is not { AllOpen: false } t) yield break;
        if (t.Labs > 0)
        {
            if (t.Job == null && TechPicks(at).FirstOrDefault(p => p.Research && p.Press != null) is { } p && t.Node(p.Node) is { } n)
                yield return new Need("The lab is idle", $"{p.Why}. Research: {n.ResearchName}", Tone.Notice, "goals", null)
                    { Verb = p.Press!.StartsWith("lab:", StringComparison.Ordinal) ? $"Research {n.Label}{p.Verb["Research it".Length..]}" : p.Verb, Press = p.Press, Of = p.Lead != null ? "lead:" + p.Lead : null };
            yield break;
        }
        if (s.Sol < data.Hints.LabFromSol || StepsOn(s, data) || at.ShortNights || DoomAhead(f)) yield break;
        var kind = data.Buildings.Values.FirstOrDefault(d => d.Buildable && d.Menu != null && d.Parts.Any(x => x.Law == "lab_bench"))?.Id;
        if (kind != null && at.Placed.GetValueOrDefault(kind) == 0 && at.KitWaits(kind))
            yield return at.Place("No science lab yet", "Its kit waits on the pad. The bigger reactor, the greenhouse and everything built here need one first", Tone.Notice, kind, "goals");
    }
}

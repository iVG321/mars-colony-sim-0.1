using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>A box of the tech tree HALE-9 would do next: its job ("node:ID", "exp:ID"), why, what the button says and what it presses ("lab:JOB", "survey:VEHICLE"; null: nothing
/// to press now, Verb says what it waits for). Lead: the kind it leads to, if that is the reason.</summary>
public sealed record TechPick(string Job, string Why, string Verb, string? Press, string? Lead = null);

/// <summary>HALE-9 and the tech tree: the boxes he marks, the row of a lab that stands idle, and the nudge to build one.</summary>
public static partial class Deck
{
    const int PicksMost = 2;

    /// <summary>The boxes he marks now. In a new colony, the lab's next step of his list (data/steps.json), so the page and his card never point at two things; else what
    /// answers a trouble the colony has (hints.json research_for), then what the leads (unlock_leads) wait for. What stands in the dust is reached through the box before it.</summary>
    public static IReadOnlyList<TechPick> TechPicks(ColonySnapshot s, ForecastSnapshot? f, GameData data)
    {
        if (s.Tech is not { AllOpen: false } t) return Array.Empty<TechPick>();
        var at = new Look(s, f, data);
        if (StepsOn(s, data))
        {
            var tree = Tree(t, data);
            if (data.Steps.Steps.Where(d => d.Exp != null || d.Node != null).Select(d => (Step: d, Box: tree.FirstOrDefault(b => b.Job == (d.Node != null ? "node:" + d.Node : "exp:" + d.Exp)))).FirstOrDefault(x => x.Box is { Look: TreeLook.Ready }) is { Box: { } box } next)
                return new[] { LabPick(at, t, box, data.Steps.Steps.First(d => d.Node != null ? box.Job == "node:" + d.Node : box.Job == "exp:" + d.Exp).Why.TrimEnd('.'), null) };
        }
        return TechPicks(at);
    }

    static IReadOnlyList<TechPick> TechPicks(Look at)
    {
        var (s, data, h) = (at.S, at.Data, at.Data.Hints);
        var picks = new List<TechPick>();
        if (s.Tech is not { AllOpen: false } t) return picks;
        var tree = Tree(t, data);
        void Add(TreeBox? b, string why, string? lead)
        {
            if (b is { Look: TreeLook.Ready } && picks.Count < PicksMost && picks.All(x => x.Job != b.Job)) picks.Add(LabPick(at, t, b, why, lead));
        }

        var troubles = TroublesNow(at);
        foreach (var (what, nodes) in h.ResearchFor)
            if (troubles.Contains(what) && nodes.Select(t.Node).FirstOrDefault(n => n is { Known: false } && HasUse(at, n)) is { } n)
                Add(Toward(tree, "node:" + n.Id), h.ResearchWhy[what], null);
        foreach (bool shut in new[] { false, true })   // what only the lab holds back first, then what the lab can get ready while the crew builds the way there
            foreach (var kind in h.UnlockLeads)
            {
                if (picks.Count >= PicksMost) break;
                if (!LeadDue(at, kind) || !t.Locks.TryGetValue(kind, out var lk) || lk.NeedsResearch == shut) continue;
                if (t.Node(lk.Node) is not { Known: false } n || !HasUse(at, n) || !data.Tech.NeedsResearch(data.Buildings[kind])) continue;
                string name = at.Name(kind), good = h.LeadWhy.TryGetValue(kind, out var w) ? $"{name}: {w[..1].ToLowerInvariant()}{w[1..]}" : name;
                if (Toward(tree, "node:" + n.Id) is { } b) Add(b, b.Job == "node:" + n.Id ? good : $"It is on the way to the {KindWord(data, kind)}", kind);
            }
        return picks;
    }

    /// <summary>A box as a pick: start it, fetch the rocks it lacks, or what it waits for.</summary>
    static TechPick LabPick(Look at, TechSnap t, TreeBox b, string why, string? lead)
    {
        // a kit that waits for the research and is not at the depot yet: when it comes
        if (b.Opens.FirstOrDefault(k => k.KitWaits) is { } kit && at.S.Earth?.Depot.FirstOrDefault(d => d.Item == "kit:" + kit.Kind) is { Left: <= 0, NextSol: var next } && next > at.S.Sol)
            why += string.Format(Inv, ". The first kit is due at the depot on sol {0:0}", next);
        if (t.Labs == 0) return new TechPick(b.Job, why, "It takes a science lab", null, lead);
        if (b.Why == LabWhy.Core && IceWay(at.S, at.Data) is var ice) return new TechPick(b.Job, ice.Why, ice.Verb ?? "It takes an ice core", ice.Press, lead);
        if (b.Samples > t.Samples)
        {
            string have = $"{b.Samples} rock samples, {t.Samples} here" + (t.SamplesAboard > 0 ? $", {t.SamplesAboard} on the rover" : "");
            return t.Samples + t.SamplesAboard < b.Samples && SurveyVehicle(at.S, at.Data) is { } v
                ? new TechPick(b.Job, $"{why}. It takes {have}", $"Send {Low(v.Name)} to survey", "survey:" + v.Id, lead)
                : new TechPick(b.Job, why, $"It takes {have}", null, lead);
        }
        return t.Job != null ? new TechPick(b.Job, why, "Next, when the lab is free", null, lead)
            : TreePress(at.S, at.Data, b) is { } press ? new TechPick(b.Job, why, LabVerb(b), press, lead)
            : new TechPick(b.Job, why, Sentence(LabWhyWords(b.Why, b.Missing, t, at.Data)), null, lead);
    }

    static string LabVerb(TreeBox b) => b.Fetches ? $"{b.Def.Label}: send someone" : string.Format(Inv, "Find out: {0} ({1:0.#} h{2})", b.Def.Label, b.LabS / 3600, b.Samples > 0 ? $", {Plural(b.Samples, "sample")}" : "");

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
            if (t.Job == null && TechPicks(s, f, data).FirstOrDefault(p => p.Press != null) is { } p)
                yield return new Need("The lab is idle", $"{p.Why}. Next on the tech tree: {StepLabel(data, p.Job)}", Tone.Notice, "goals", null) { Verb = p.Verb, Press = p.Press, Of = p.Lead != null ? "lead:" + p.Lead : null };
            yield break;
        }
        if (s.Sol < data.Hints.LabFromSol || StepsOn(s, data) || at.ShortNights || DoomAhead(f)) yield break;
        var kind = data.Buildings.Values.FirstOrDefault(d => d.Buildable && d.Menu != null && d.Parts.Any(x => x.Law == "lab_bench"))?.Id;
        if (kind != null && at.Placed.GetValueOrDefault(kind) == 0 && at.KitWaits(kind))
            yield return at.Place("No science lab yet", "Its kit waits on the pad. The bigger reactor, the greenhouse and everything built here need one first", Tone.Notice, kind, "goals");
    }
}

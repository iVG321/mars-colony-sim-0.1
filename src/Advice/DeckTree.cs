using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>How a box of the tech tree stands. Dust: something has to be found out before it, so it is only a shape out there.</summary>
public enum TreeLook : byte { Dust, Ready, Running, Done }

/// <summary>A box of the tech tree as the player meets it: the data's words, how it stands, what it costs the lab, why it cannot start now (Why, Missing), and the
/// buildings its research opens. Near: at least one of the boxes it follows is done, so it is the next thing in the dust.</summary>
public sealed record TreeBox(TechStepDef Def, TreeLook Look, bool Near, LabWhy Why, string[] Missing, double LabS, int Samples, double WaterKg, double Pays, bool Again, bool Fetches, IReadOnlyList<TechKindSnap> Opens)
{
    public string Job => Def.Job;
}

/// <summary>The tech tree: the page that starts with one box and grows (data/tech.json tree; Ivo, 2026-12-26). Read from the snapshot, decides nothing.</summary>
public static partial class Deck
{
    public static string StepLabel(GameData data, string job) => data.Tech.StepOf.TryGetValue(job, out var d) ? d.Label : job;

    /// <summary>Every box, in the data's order (what comes before stands before).</summary>
    public static IReadOnlyList<TreeBox> Tree(TechSnap t, GameData data)
    {
        var all = new List<TreeBox>(data.Tech.Tree.Count);
        var done = new HashSet<string>(StringComparer.Ordinal);
        foreach (var d in data.Tech.Tree)
        {
            bool open = t.AllOpen || d.After.All(done.Contains), near = d.After.Count == 0 || d.After.Any(done.Contains), running = t.Job?.Job == d.Job;
            TreeLook Look(bool known) => running ? TreeLook.Running : known ? TreeLook.Done : open ? TreeLook.Ready : TreeLook.Dust;
            if (d.Job.StartsWith("node:", StringComparison.Ordinal))
            {
                if (t.Node(d.Job[5..]) is not { } n) continue;
                if (n.Known) done.Add(d.Job);
                all.Add(new TreeBox(d, Look(n.Known), near, n.Research, Lacking(d), n.ResearchS, n.Samples, 0, 0, false, false, n.Kinds.Where(WaitsForLab).ToList()));
            }
            else if (t.Experiments.FirstOrDefault(x => x.Id == d.Job[4..]) is { } x)
            {
                if (x.Known) done.Add(d.Job);
                all.Add(new TreeBox(d, Look(x.Known), near, x.Why, x.Why == LabWhy.Locked ? Lacking(d) : x.Missing, x.LabS, x.Samples, x.WaterKg, x.Points * t.PointsToMs, x.Repeat, x.FetchKg > 0, Array.Empty<TechKindSnap>()));
            }
        }
        return all;
        string[] Lacking(TechStepDef d) => d.After.Where(a => !done.Contains(a)).ToArray();
    }

    /// <summary>The box the lab can take on the way to this one: itself when nothing stands before it, else the first such before it. Null: it is done, or on no tree.</summary>
    static TreeBox? Toward(IReadOnlyList<TreeBox> tree, string job)
    {
        if (tree.FirstOrDefault(b => b.Job == job) is not { Look: not TreeLook.Done } box) return null;
        if (box.Look != TreeLook.Dust) return box;
        foreach (var a in box.Def.After) if (Toward(tree, a) is { } first) return first;
        return null;
    }

    /// <summary>The box's one line: what it asks, how far it is, or that it is done.</summary>
    public static string TreeWord(TreeBox b, TechSnap t) => b.Look switch
    {
        TreeLook.Done => b.Again && b.Why is LabWhy.Ok ? "Done, can go on" : "Done",
        TreeLook.Running => t.Job is { Fetch: not null } ? "Out for soil" : string.Format(Inv, "In the lab, {0:0}%", t.Job is { NeedS: > 0 } j ? Math.Min(1, j.DoneS / j.NeedS) * 100 : 0),
        TreeLook.Ready when b.Why == LabWhy.Core => "Starts with an ice core",
        TreeLook.Ready => string.Format(Inv, "{0:0.#} hours", b.LabS / 3600) + (b.Samples > 0 ? ", " + Plural(b.Samples, "rock") : ""),
        _ => "",
    };

    /// <summary>The button that starts it, or null when there is nothing to press: somebody by name when it starts outside.</summary>
    public static string? TreePress(ColonySnapshot s, GameData data, TreeBox b)
        => b.Why != LabWhy.Ok ? null : "lab:" + b.Job + (b.Fetches && FetchHands(s, data).FirstOrDefault() is { } who ? "@" + who.Index.ToString(Inv) : "");

    /// <summary>Who can walk out for soil now, whoever has nothing on first; nobody at night, in a storm or a flare.</summary>
    public static IReadOnlyList<CrewMemberSnap> FetchHands(ColonySnapshot s, GameData data)
        => s.LocalHour < data.Tech.FetchHours.From || s.LocalHour > data.Tech.FetchHours.To || OutsideHeld(s) ? Array.Empty<CrewMemberSnap>()
            : s.Colonists.Where(c => c.Alive && !c.Child && !c.Sick && !c.HasOrder && !c.ByYou && c.CarryKg <= 0 && double.IsNaN(c.BadDayEndS) && c.Doing is not (CrewDoing.Sleeping or CrewDoing.Driving))
                .OrderBy(c => c.Job == CrewJob.None ? 0 : 1).ThenBy(c => c.Index).ToList();

    /// <summary>What somebody is at, for a key with their name on it: "free", "building".</summary>
    public static string HandWord(CrewMemberSnap c) => c.Job == CrewJob.None ? "free" : LabElsewhere(c);

    /// <summary>What the player reads after pressing it.</summary>
    public static string LabToast(ColonySnapshot s, GameData data, string press)
    {
        string job = press.Split('@')[0];
        if (!data.Tech.StepOf.TryGetValue(job, out var d)) return "";
        return press.Contains('@') && int.TryParse(press.Split('@')[1], out int who) && who < s.Colonists.Count ? $"{FirstName(s.Colonists[who].Name)}: off to scoop up some Mars" : s.Tech is { Labs: 0 } ? $"{d.Label}: once a lab stands" : $"{d.Label}: the lab is on it";
    }

    /// <summary>The ice find somebody was sent to stand on, or null.</summary>
    static FoundDepositSnap? IceUnder(ColonySnapshot s, CrewMemberSnap c) => c is { ToSpot: true, OrderAt: { } o }
        ? s.Scout?.Found.FirstOrDefault(f => (f.Near || f.ByRadar) && FindReach(s, f) is var r && (f.X - o.X) * (f.X - o.X) + (f.Y - o.Y) * (f.Y - o.Y) <= r * r) : null;

    /// <summary>What somebody on the lab's errand is doing, or null: they are not on it, or it has not begun.</summary>
    public static string? FetchDoing(ColonySnapshot s, CrewMemberSnap c) => s.Tech?.Job?.Fetch is { } f && f.Who == c.Index && c.Doing is CrewDoing.Walking or CrewDoing.Chore
        && IceUnder(s, c) == null && (f.Stage == FetchStage.Carrying ? (c.Job is CrewJob.None or CrewJob.Go) && (!c.ToSpot || c.SurveyShare >= 1) : c.ToSpot) ? f.Stage switch   // not on their way to a meal, or to the ice, with the scoop still in the bag
    {
        FetchStage.Walking => "Walking out for a scoop of Mars", FetchStage.Scooping => "Scooping up soil for the lab", FetchStage.Carrying => "Carrying the soil to the lab", _ => null,
    } : null;

    /// <summary>What somebody does who sits in a parked rover that is on a job: they build from it, load it or level the ground. Null: no job, or it still drives.</summary>
    static (string Short, string Long)? RideWork(ColonySnapshot s, CrewMemberSnap c)
    {
        if (VehicleOf(s, c) is not { Moving: false, HaulTo: not null } ride) return null;
        string to = NameOf(s, ride.HaulTo);
        return ride.Status.Contains(" works on the ", StringComparison.Ordinal) ? ("building", $"Building {to}")
            : ride.Status.StartsWith("field work: unloading", StringComparison.Ordinal) ? ("unloading the rover", $"Unloading the {Low(ride.Name)} at {to}")
            : ride.Status.StartsWith("field work: loading", StringComparison.Ordinal) ? ("loading the rover", $"Loading the {Low(ride.Name)} for {to}")
            : ride.Status.StartsWith("levelling", StringComparison.Ordinal) ? ("levelling ground", $"Levelling the ground for {to}") : null;
    }

    /// <summary>A colonist's state in two words, and what they do from a parked rover in place of "aboard".</summary>
    public static string StatusIn(ColonySnapshot s, CrewMemberSnap c) => RideWork(s, c) is { } ride ? ride.Short : Status(c, s.TimeS);

    /// <summary>What somebody the player sent out is doing, for every list and card: the lab's errand, a check-up, the ice core, a look at a building; also the way to dusty panels. Null: none of these.</summary>
    public static string? ErrandDoing(ColonySnapshot s, CrewMemberSnap c)
    {
        if (FetchDoing(s, c) is { } fetch) return fetch;
        if (RideWork(s, c) is { } ride) return ride.Long;
        if (c.Doing is CrewDoing.Walking or CrewDoing.WaitingLock && !c.ToSpot && c.Job is CrewJob.None or CrewJob.Go or CrewJob.Operate && s.Scout?.Found.Any(f => f.Core == IceCoreStage.Carried && f.CoreWho == c.Index) == true) return "Bringing the ice core in";
        bool there = c.Doing is CrewDoing.Chore or CrewDoing.Indoors;
        if (!there && c.Doing is not (CrewDoing.Walking or CrewDoing.WaitingLock)) return null;
        if (c.Job == CrewJob.Repair && !there) return s.Buildings.FirstOrDefault(b => b.Id == c.JobFor) is { Cleaning: not null } dusty && !dusty.Wear.Any(x => x.Worn || x.Broken) ? $"Off to clean the {Low(dusty.Name)}" : null;
        if (c.Job != CrewJob.Go || c.OrderForId != null) return null;
        if (c.WaitsForLoad) return there ? "Waiting for the next load" : $"Off to {c.Checks}";
        if (c.Checks is { } what) return there ? $"Checking {what}" : $"Off to check {what}";
        if (c.ToSpot)
            return IceUnder(s, c) != null
                ? !there ? "Off to drill an ice core" : c.SurveyShare >= 1 ? "Packing up the ice core" : string.Format(Inv, "Drilling an ice core: {0:0}%", Math.Max(0, c.SurveyShare) * 100)
                : there && c.SurveyShare is >= 0 and < 1 ? string.Format(Inv, "Looking for ice: {0:0}%", c.SurveyShare * 100) : null;
        string name = s.Buildings.FirstOrDefault(b => b.Id == (c.JobFor ?? c.GoalId)) is { } at ? "the " + Low(at.Name) : "it";
        return there ? $"Looking over {name}" : $"Off to look over {name}";
    }

    /// <summary>What was found out since: the boxes done now that were not then, with something to say.</summary>
    public static IReadOnlyList<TreeBox> NewlyKnown(IReadOnlyList<TreeBox> tree, IReadOnlySet<string> before) => tree.Where(b => b.Look == TreeLook.Done && !before.Contains(b.Job)).ToList();

    /// <summary>What a finished box says: what was found, or what can be built now; and how many new ones came out of the dust.</summary>
    public static string FoundWords(TreeBox b) => b.Def.Found.Length > 0 ? b.Def.Found : b.Opens.Count > 0 ? $"You can build {(b.Opens.Count > 3 ? $"{b.Opens.Count} new things" : string.Join(" and ", b.Opens.Select(k => Low(k.Name))))} now, once you have what it is made of." : "";
}

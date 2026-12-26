using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>Where the first ice core is on its way through the lab: a few words, the whole of it, whether it moves by itself, and the key that helps (null: none).</summary>
public sealed record CoreNow(string Short, string Why, bool Goes, string? Verb = null, string? Press = null)
{
    /// <summary>How much of the check is done, or null while it has not begun.</summary>
    public double? Share { get; init; }
}

/// <summary>The first ice core and the lab (Sim IceCore.cs): the one source of its words, for the ice's own card, HALE-9's step, the lab and the crew list.</summary>
public static partial class Deck
{
    static bool IsBench(BuildingDef d) => d.Parts.Any(p => p.Law == "lab_bench");
    static bool IsCoreJob(GameData data, string? job) => job != null && data.Tech.Experiments.Any(e => e.Core && "exp:" + e.Id == job);

    /// <summary>The find whose core is not cleared yet, the one furthest on first.</summary>
    static FoundDepositSnap? CorePending(ColonySnapshot s) => s.Scout?.Found.Where(f => f.Core != IceCoreStage.None).MaxBy(f => f.Core);

    static string NameOf(ColonySnapshot s, int who) => who >= 0 && who < s.Colonists.Count ? FirstName(s.Colonists[who].Name) : "Somebody";

    /// <summary>What a pulled core is at.</summary>
    public static CoreNow CoreAt(ColonySnapshot s, GameData data, FoundDepositSnap f)
    {
        var w = data.Steps.Words;
        var labs = s.Buildings.Where(b => data.Buildings.TryGetValue(b.Kind, out var d) && IsBench(d)).ToList();
        if (labs.Count == 0)
        {
            var kind = data.Buildings.Values.First(IsBench);
            return new CoreNow("the core needs a lab", w["core_no_lab"], false, $"Place {KindWord(data, kind.Id)}", "place:" + kind.Id);
        }
        if (f.Core == IceCoreStage.Carried) return new CoreNow($"{NameOf(s, f.CoreWho)} brings the core in", w["core_in"], true);
        if (labs.All(b => b.Work != null)) return new CoreNow("the core waits for the lab", w["core_lab_built"], true);
        if (s.Tech?.Job is not { } j) return new CoreNow("the core is at the bench", w["core_test"], true);
        if (!IsCoreJob(data, j.Job)) return new CoreNow("the core waits for the bench", Said(w["core_busy"], ("job", StepLabel(data, j.Job) is var on && on != j.Job ? on : j.Label)), true);
        double share = j.NeedS > 0 ? Math.Min(1, j.DoneS / j.NeedS) : 0;
        if (!double.IsNaN(j.LeftS)) return new CoreNow(string.Format(Inv, "under test: {0:0}%", share * 100), w["core_test"], true) { Share = share };
        // a lab that is not in use yet: how long it still takes to warm up
        if (labs.FirstOrDefault(b => b.Work == null && Why.WarmingUp(b)) is { Heat: { } heat }) return new CoreNow("the lab is still cold", $"The lab is {Why.C(heat.TempK)}, {WarmsIn(heat)}. Then the core is first", true) { Share = share };
        return new CoreNow("test paused: " + LabHeldShort(s, data, j), LabHeldWords(s, data, j), true) { Share = share };
    }
}

using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>
/// What to build next (data/steps.json): the pinned order of a first evening. Each step not done yet is judged like one of Earth's goals (DeckGoals.cs) and
/// stands before them, so HALE-9's card, the first row of what needs you, the glowing key of the build menu and the hint bot all say the same thing. Done is
/// read off the colony itself (it stands, the radar has been out, the core was tested): nothing is kept, and what the player built in another order is ticked off too.
/// </summary>
public static partial class Deck
{
    const string StepMark = "step:";
    static bool IsStep(GoalSnap g) => g.Id.StartsWith(StepMark, StringComparison.Ordinal);

    /// <summary>What he says of a goal or a step.</summary>
    static string Of(GoalSnap g, GameData data) => IsStep(g) ? data.Steps.Steps.FirstOrDefault(d => StepMark + d.Id == g.Id)?.Why ?? "" : data.Hale.Goals.GetValueOrDefault(g.Id, "");

    /// <summary>"Step 3 of 13", or null for one of Earth's goals.</summary>
    static string? StepAt(GoalSnap g, GameData data)
    {
        if (!IsStep(g)) return null;
        for (int i = 0; i < data.Steps.Steps.Count; i++)
            if (StepMark + data.Steps.Steps[i].Id == g.Id) return Said(data.Steps.Words["count"], ("n", (i + 1).ToString(Inv)), ("all", data.Steps.Steps.Count.ToString(Inv)));
        return null;
    }

    /// <summary>The list still has something to say: a new colony with its own tech map, in its first sols.</summary>
    static bool StepsOn(ColonySnapshot s, GameData data) => s.Sol <= data.Steps.UntilSol && s.Tech is { AllOpen: false } && data.Steps.Steps.Count > 0;

    /// <summary>The steps not done yet, in order.</summary>
    static IEnumerable<GoalNow> StepsNow(Look at, Purse purse, IReadOnlyList<Need> rows)
    {
        var (s, data) = (at.S, at.Data);
        if (!StepsOn(s, data)) yield break;
        foreach (var d in data.Steps.Steps)
        {
            var g = new GoalSnap(StepMark + d.Id, d.Label, 0, GoalState.Open, double.NaN, 0, 1, "");
            GoalNow Is(GoalStep step, string? building = null) => new(g, step, "", null, building);
            GoalNow Do(string verb, string press) => new(g, GoalStep.Do, "", new Need("", "", Tone.Notice, "goals", null) { Verb = verb, Press = press }, null);
            if (d.Place is { } kind)
            {
                double need = d.CountGoal is { } cg ? s.Earth!.Goals.FirstOrDefault(x => x.Id == cg)?.Need ?? d.Count : d.Count;
                int up = s.Buildings.Count(b => b.Work == null && Counts(data, b.Kind, kind));
                if (up >= need) continue;
                yield return Judge(at, purse, g with { Need = need, Have = up }, new GoalDef(g.Id, d.Label, 0, kind, (int)need, null, 0, 0, 0), rows);
            }
            else if (d.Do == "survey")
            {
                bool been = s.Scout?.Radar.Any(x => x != 0) == true;
                if (s.Vehicles.FirstOrDefault(v => v.Radar > 0 && v.Trip == VehicleTrip.Survey) is not null) { if (!been || CoreAt(s, data) == null) yield return Is(GoalStep.Going); continue; }
                if (been || !s.Vehicles.Any(v => v.Radar > 0)) continue;
                yield return SurveyVehicle(s, data) is { } v2 ? Do("Send " + Low(v2.Name), "survey:" + v2.Id) : Is(GoalStep.Wait);
            }
            else if (d.Do == "core")
            {
                if (CoreAt(s, data) is not { } f || Tested(s, data)) continue;
                if (s.Colonists.Any(c => c.Alive && c.OrderAt is { } o && Near(o.X - f.X, o.Y - f.Y, f.RadiusM))) yield return Is(GoalStep.Going);
                else yield return s.LocalHour >= data.Steps.CoreHours.From && s.LocalHour <= data.Steps.CoreHours.To && CoreHands(s, data).Count > 0 && !OutsideHeld(s)
                    ? Do(CoreHands(s, data).Count == 1 ? "Send 1 person" : $"Send {CoreHands(s, data).Count} people", "core:" + f.Index.ToString(Inv)) : Is(GoalStep.Wait);
            }
            else if (d.Do == "test" && s.Tech!.Experiments.FirstOrDefault(x => x.Id == d.Exp) is { } x)
            {
                if (x.Why is LabWhy.Done or LabWhy.Sending) continue;
                if (x.Why == LabWhy.Running) yield return Is(GoalStep.Going, s.Buildings.FirstOrDefault(b => data.Buildings.TryGetValue(b.Kind, out var bd) && bd.Parts.Any(p => p.Law == "lab_bench"))?.Id);
                else yield return x.Why == LabWhy.Ok ? Do("Test the core", "lab:exp:" + x.Id) : Is(GoalStep.Later);
            }
        }
    }

    static bool Near(double dx, double dy, double r) => dx * dx + dy * dy <= r * r;
    static bool OutsideHeld(ColonySnapshot s) => StormNow(s) is { OutsideHold: true } || s.Flare is { Active: true };

    /// <summary>Does a building count as this kind: it is one, or it was built over one.</summary>
    static bool Counts(GameData data, string has, string kind)
    {
        for (string? k = has; k != null; k = data.Buildings.TryGetValue(k, out var d) ? d.Upgrades : null) if (k == kind) return true;
        return false;
    }

    static bool Tested(ColonySnapshot s, GameData data) => data.Steps.Steps.Any(d => d.Do == "test" && s.Tech?.Experiments.Any(x => x.Id == d.Exp && x.Why is LabWhy.Done or LabWhy.Sending or LabWhy.Running) == true);

    /// <summary>The ice the radar found that nobody has stood on yet, the nearest one within a walk; null: none.</summary>
    static FoundDepositSnap? CoreAt(ColonySnapshot s, GameData data)
    {
        if (s.Scout is not { } fog || s.Buildings.FirstOrDefault(b => b.Indoor) is not { } home) return null;
        return fog.Found.Where(f => f.ByRadar && data.Buildings.Values.Any(d => d.DigsFamily == f.Family) && Near(f.X - home.X, f.Y - home.Y, data.Steps.CoreWalkM))
            .OrderBy(f => (f.X - home.X) * (f.X - home.X) + (f.Y - home.Y) * (f.Y - home.Y)).FirstOrDefault();
    }

    /// <summary>Who goes for the core: grown up, well, awake and on nothing the player gave them.</summary>
    static IReadOnlyList<CrewMemberSnap> CoreHands(ColonySnapshot s, GameData data) => s.Colonists
        .Where(c => c.Alive && !c.Child && !c.Sick && !c.HasOrder && c.Doing is not (CrewDoing.Sleeping or CrewDoing.Driving)).Take(data.Steps.CorePeople).ToList();

    /// <summary>The core step's button ("core:DEPOSIT"): who goes and where each of them stands, a few steps apart on the ice.</summary>
    public static IReadOnlyList<(int Colonist, string Name, double X, double Y)> CoreTrip(ColonySnapshot s, GameData data, string press)
    {
        if (!press.StartsWith("core:", StringComparison.Ordinal) || !int.TryParse(press[5..], out int k) || s.Scout?.Found.FirstOrDefault(f => f.Index == k) is not { } ice) return Array.Empty<(int, string, double, double)>();
        return CoreHands(s, data).Select((c, i) => (c.Index, FirstName(c.Name), ice.X + 2.5 * i, ice.Y)).ToList();
    }

    /// <summary>What the player reads after sending them.</summary>
    public static string CoreToast(IReadOnlyList<(int Colonist, string Name, double X, double Y)> trip)
        => trip.Count == 0 ? "Nobody is free to go now" : $"{And(trip.Select(t => t.Name).ToList())}: off to the ice for a core sample";
}

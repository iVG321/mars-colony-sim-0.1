using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>A result of the lab's on HALE-9's card: what it is about, what was found, what that costs in plain numbers ("" when it costs nothing), the way out, and the button for it
/// (null: none). Bad: something was lost.</summary>
public sealed record LabResult(string Key, string Title, string Found, string Cost, string Way, bool Bad, string? Verb, string? Press);

/// <summary>The results a test can turn out badly or well with (Ivo, 2027-01-01: "this is news to me, no card, no warning about the salt"): each waits on the card, in the save too,
/// until the player presses something. What was found is data (tech.json luck); what it costs is worked out here from the building, the ice and the wind it is about.</summary>
public static partial class Deck
{
    public static LabResult? ResultNow(ColonySnapshot s, GameData data, IReadOnlySet<string> read)
    {
        if (s.Tech is not { } t) return null;
        foreach (var n in t.News)
            if (!read.Contains(n.Key) && data.Tech.Luck.GetValueOrDefault(n.Job)?.FirstOrDefault(o => o.Id == n.Id) is { } def) return Result(s, data, t, n, def);
        return null;
    }

    static LabResult Result(ColonySnapshot s, GameData data, TechSnap t, LabNewsSnap n, LuckDef def)
    {
        string title = StepLabel(data, n.Job), found = n.Again ? def.Again : def.Found.Length > 0 ? string.Format(Inv, def.Found, n.Lost * 100) : data.Tech.StepOf.GetValueOrDefault(n.Job)?.Found ?? "";
        // a later spot's ice came up after the first one's
        if (n.Deposit >= 0 && s.Scout?.Found.Any(f => f.Near && !f.ByRadar && !f.Sand && f.Index != n.Deposit && f.IceWords.Length > 0) == true && t.News.All(x => x.Deposit < 0 || x.Deposit == n.Deposit)) title += ", another spot";
        string? verb = null, press = null;
        bool bad = n.Again || n.Lost >= 0.2 || def.DustX > 1 || def.WindX < 1 || def.ThirstX > 1;
        if (n.Again) { if (t.Experiments.Any(x => "exp:" + x.Id == n.Job && x.Why == LabWhy.Ok) || n.Job.StartsWith("node:", StringComparison.Ordinal) && t.Node(n.Job[5..])?.Research == LabWhy.Ok) (verb, press) = ("Do it again", "lab:" + n.Job); }
        else if (n.Lost >= 0.2 && (IceToProve(s) != null || s.Scout?.NearLeft > 0) && IceWay(s, data) is { Step: GoalStep.Do, Press: { } go }) (verb, press) = ("Look for a second spot", go);
        else if (def.DustX > 1 && t.Node("cells") is { Known: false, Research: LabWhy.Ok }) (verb, press) = ("Start on clean cells", "lab:node:cells");
        return new LabResult(n.Key, title, found, ResultCost(s, data, n.Job, n.Id, n.Lost, n.Again), n.Again ? "" : def.Way, bad, verb, press);
    }

    /// <summary>What an outcome costs, in numbers of this colony's own; "": nothing. Also under the result on the experiment's box.</summary>
    public static string ResultCost(ColonySnapshot s, GameData data, string job, string id, double lost, bool again = false)
    {
        if (data.Tech.Luck.GetValueOrDefault(job)?.FirstOrDefault(o => o.Id == id) is not { } def) return "";
        if (again) return Again(def.MoreS / 3600, def.MoreWaterKg);
        if (lost > 0)
        {
            var (ice, water) = Ratio(1 - lost);
            return string.Format(Inv, "{0} kg of ice give {1} kg of water.", ice, water) + (lost >= 0.2 ? string.Format(Inv, " The drill runs {0:0.0} hours for what one hour would give.", 1 / (1 - lost)) : "");
        }
        if (def.IceX > 1) return string.Format(Inv, "An hour of drilling brings up what takes {0:0} hours elsewhere.", def.IceX);
        if (def.DustX > 1 && data.Buildings.Values.SelectMany(b => b.Parts).FirstOrDefault(p => p.Type == PartType.Generator && p.Law == "solar")?.Get("dust_loss_per_sol", 0) is > 0 and var dust)
            return string.Format(Inv, "In ten sols without a wipe a panel loses {0:0}% of its power. Elsewhere it is {1:0}%.", (1 - Math.Pow(1 - dust * def.DustX, 10)) * 100, (1 - Math.Pow(1 - dust, 10)) * 100);
        if (def.WindX < 1 && s.WindKinds.GetValueOrDefault("wind_turbine") is { } wind)
            return string.Format(Inv, "A wind turbine makes {0:0.#} kWh a sol here. Elsewhere it is {1:0}.", wind.SolWh / 1000, wind.SolWh / 1000 / def.WindX);
        if (def.ThirstX > 1 && data.Tech.Experiments.FirstOrDefault(e => "exp:" + e.Id == def.ThirstOf) is { WaterKg: > 0 } thirsty)
            return string.Format(Inv, "{0}: {1:0} kg of water, not the {2:0} we planned.", StepLabel(data, def.ThirstOf), thirsty.WaterKg * def.ThirstX, thirsty.WaterKg);
        return "";

        static string Again(double hours, double kg) => string.Format(Inv, "{0:0.#} hours at the bench", hours) + (kg > 0 ? string.Format(Inv, " and {0:0} kg of water.", kg) : ".");
    }

    /// <summary>The smallest whole numbers that say a share: 0.67 is "3 give 2"; a small loss in hundreds.</summary>
    static (int Of, int Left) Ratio(double left)
    {
        for (int n = 2; n <= 10; n++) if (Math.Round(n * left) is var m && m < n && Math.Abs(n * left - m) < 0.06) return (n, (int)m);
        return (100, (int)Math.Round(100 * left));
    }
}

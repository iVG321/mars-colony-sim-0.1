using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>
/// The tech map's words: why a kind is locked, the lab's line for the HUD, why a job cannot start, the lab's notes. Read from the
/// snapshot's TechSnap and the data's names only.
/// </summary>
public static partial class Deck
{
    static string NodeLabel(TechSnap t, string id) => t.Node(id)?.Label ?? id;
    static string KindName(GameData data, string kind) => data.Buildings.TryGetValue(kind, out var d) ? d.Name : kind;

    /// <summary>The lock on a kind, or null when it can be placed.</summary>
    public static KindLockSnap? Lock(ColonySnapshot s, string kind) => s.Tech is { } t && t.Locks.TryGetValue(kind, out var lk) ? lk : null;

    /// <summary>"needs Workshop lit" / "needs Steel researched": the short words under a locked build menu chip.</summary>
    public static string LockShort(TechSnap t, KindLockSnap lk) => lk.NeedsResearch
        ? $"needs {NodeLabel(t, lk.Node)} researched"
        : $"needs {string.Join(" + ", lk.DarkParents.Select(p => NodeLabel(t, p)))} lit";

    /// <summary>The whole reason, for a tooltip or a refused placement.</summary>
    public static string LockWords(TechSnap t, KindLockSnap lk, GameData data)
    {
        string name = KindName(data, lk.Kind);
        if (lk.NeedsResearch && lk.Kit)
            return $"Earth sends a {name.ToLowerInvariant()} only once {NodeLabel(t, lk.Node)} is researched in the science lab (K)";
        if (lk.NeedsResearch)
            return $"{name} is built from Mars-made material: research {NodeLabel(t, lk.Node)} in the science lab first (K)";
        var dark = lk.DarkParents.Select(p => t.Node(p)).Where(n => n != null).ToList();
        string how = string.Join("; ", dark.Select(n => n!.Kinds.Count > 0
            ? $"{n.Label} lights when a {string.Join(" or ", n.Kinds.Select(k => k.Name.ToLowerInvariant()))} stands"
            : $"{n.Label} is not in the game yet"));
        return $"{name} sits on {NodeLabel(t, lk.Node)} on the tech map (K), dark until {string.Join(" and ", dark.Select(n => n!.Label))} {(dark.Count == 1 ? "is" : "are")} lit: {how}";
    }

    /// <summary>A vehicle HALE-9 may send out for samples: a ground radar, at home on its pad with nothing to do, daylight enough left
    /// (hints.json survey_min_daylight_h). Null when none is.</summary>
    public static VehicleSnap? SurveyVehicle(ColonySnapshot s, GameData data)
    {
        foreach (var v in s.Vehicles)
            if (v.Radar > 0 && v.Docked && !v.Moving && v.Trip == VehicleTrip.None && v.ToDarkS >= data.Hints.SurveyMinDaylightH * 3600) return v;
        return null;
    }

    /// <summary>The HUD's lab line: "LAB · Steel · 3.2 h left", "LAB · E-3 · paused (no crew at the bench)", "LAB · idle"; null with no tech map.</summary>
    public static string? LabLine(ColonySnapshot s)
    {
        if (s.Tech is not { } t || t.AllOpen && t.Job == null) return null;
        if (t.Labs == 0 && t.Job == null) return null;
        if (t.Job is not { } j) return "LAB · idle · K for the tech map";
        string left = double.IsNaN(j.LeftS) ? "paused · " + LabHeldShort(j.Held) : Hours(j.LeftS) + " left";
        return string.Format(Inv, "LAB · {0} · {1:0}% · {2}", j.Label, j.NeedS > 0 ? Math.Min(1, j.DoneS / j.NeedS) * 100 : 0, left);
    }

    /// <summary>Why a job is paused (or runs short), in a few words.</summary>
    public static string LabHeldShort(LabHeld h) => h switch
    {
        LabHeld.NoCrew => "nobody at the bench",
        LabHeld.Power => "the bench short of power",
        LabHeld.Water => "clean water at the research floor",
        _ => "",
    };

    /// <summary>Why a job is paused, the whole of it.</summary>
    public static string LabHeldWords(LabJobSnap j) => j.Held switch
    {
        LabHeld.NoCrew => "paused: nobody at the bench (a colonist with operate work in their day takes the seat)",
        LabHeld.Power => "paused: the bench is short of power (research is the last band served)",
        LabHeld.Water => "paused: the clean water is at the research floor; the lab waits for the recycler, it never drinks the crew",
        _ => "paused",
    };

    /// <summary>A job's state in words: what it costs and why it cannot start now ("" when it can).</summary>
    public static string LabWhyWords(LabWhy why, string[] missing, TechSnap t, GameData data) => why switch
    {
        LabWhy.Ok => "",
        LabWhy.Running => "running in the lab now",
        LabWhy.Busy => "the lab is busy: one job at a time",
        LabWhy.NoLab => "build a science lab first",
        LabWhy.Done => "done",
        LabWhy.Locked => $"dark: light {string.Join(" and ", missing.Select(p => NodeLabel(t, p)))} first",
        LabWhy.Samples => $"not enough samples ({t.Samples} on hand{(t.SamplesAboard > 0 ? $", {t.SamplesAboard} aboard" : "")}): a rover's radar brings one home from every orbital hint it scans (pick the scout rover, T draws a survey route), and every load the hauler tips from a dig site brings one",
        LabWhy.NoGain => "nothing to gain: none of its buildings waits for it, so research would only change its label (and spend its samples)",
        LabWhy.Missing => $"needs {string.Join(" and ", missing.Select(q => t.Node(q) is { } n ? n.Label + " lit" : KindName(data, q) + " standing"))}",
        LabWhy.Floor => string.Format(Inv, "would take the clean water under the floor ({0:0} kg, {1:0} kg now): it never drinks the crew", t.FloorKg, t.CleanWaterKg),
        LabWhy.Hidden => "not in the game yet",
        LabWhy.NothingToResearch => "nothing to research: it lights when one of its kinds stands",
        LabWhy.Future => "not in the game yet",
        _ => "unknown job",
    };

    /// <summary>The stage in words.</summary>
    public static string StageWord(TechStage st) => st switch
    {
        TechStage.Locked => "dark",
        TechStage.Open => "open",
        TechStage.FromEarth => "lit · from Earth",
        TechStage.Researched => "researched",
        TechStage.MadeOnMars => "made on Mars",
        _ => "",
    };

    /// <summary>The lab's last note in words ("Steel researched: ...", "E-3 paid 15 points"), or "".</summary>
    public static string LabNoteWords(TechSnap t, GameData data)
    {
        var parts = t.Note.Split(':');
        if (parts.Length < 3) return "";
        string what = parts[1] == "node" ? NodeLabel(t, parts[2]) : parts[2];
        return parts[0] switch
        {
            "done" when parts[1] == "node" => $"{what} researched: its Mars-made kinds can be built",
            "done" => t.Experiments.FirstOrDefault(e => e.Id == parts[2]) is { } e
                ? string.Format(Inv, "{0} done: {1:0} points, {2:0} Mission Support", what, e.Points, e.Points * t.PointsToMs) : $"{what} done",
            "started" => $"{what} started",
            "cancelled" => $"{what} cancelled",
            "refused" when parts.Length > 3 && Enum.TryParse<LabWhy>(parts[3], out var w) => $"{what} refused: {LabWhyWords(w, Array.Empty<string>(), t, data)}",
            _ => "",
        };
    }
}

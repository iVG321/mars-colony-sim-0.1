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

    /// <summary>"needs Workshop first" / "needs Steel researched": the short words under a locked build menu chip.</summary>
    public static string LockShort(TechSnap t, KindLockSnap lk, GameData data) => lk.ByTier ? "needs " + TierWants(lk, data) : lk.NeedsResearch
        ? $"needs {NodeLabel(t, lk.Node)} researched"
        : $"needs {string.Join(" + ", lk.DarkParents.Select(p => NodeLabel(t, p)))} first";

    /// <summary>What a tier, or the kind itself, waits for, in a few words: "a workshop", "the first steel and the first parts", "a wind turbine or a regolith solar panel".</summary>
    static string TierWants(KindLockSnap lk, GameData data)
    {
        if (lk.Wants.Length > 0)
        {
            var names = lk.Wants.Select(k => "a " + Low(KindName(data, k))).Select(n => n.Length > 2 && "aeio".Contains(n[2]) ? "an" + n[1..] : n).ToList();
            return names.Count == 1 ? names[0] : names.Count <= 3 ? $"{string.Join(", ", names.SkipLast(1))} or {names[^1]}" : $"{string.Join(", ", names.Take(2))} or something like it";
        }
        if (lk.Makes.Length == 0) return "what you have in " + lk.Group + " to run first";
        return string.Join(" and ", lk.Makes.Select(m => "the first " + (data.Resources.TryGetValue(m.Split('|')[0], out var r) ? r.Name.ToLowerInvariant() : m)));
    }

    /// <summary>The same for a key of the build menu: "Needs a workshop", "Needs steel, spares". Only the first of several that would do: the card names them all.</summary>
    public static string LockBadge(KindLockSnap lk, GameData data)
        => lk.Wants.Length > 0 ? "Needs " + Low(KindName(data, lk.Wants[0]))
            : lk.Makes.Length == 0 ? "Not yet"
            : "Needs " + string.Join(", ", lk.Makes.Select(m => data.Resources.TryGetValue(m.Split('|')[0], out var r) ? r.Name.ToLowerInvariant() : m));

    /// <summary>The whole of it, a sentence each: what opens the tier, or the kind.</summary>
    public static string TierWords(KindLockSnap lk, GameData data)
    {
        string wants = TierWants(lk, data);
        string who = lk.Tier > 0 ? $"{Cap(lk.Group)} {lk.Tier} opens" : "It opens";
        return lk.Wants.Length > 0 ? $"{who} once {wants} stands" + (lk.Makes.Length > 0 ? " and has made something." : ".")
            : lk.Makes.Length > 0 ? $"{who} with {wants}." : $"{who} as soon as what you have there has run.";
    }

    /// <summary>The whole reason, for a tooltip or a refused placement.</summary>
    public static string LockWords(TechSnap t, KindLockSnap lk, GameData data)
    {
        string name = KindName(data, lk.Kind);
        if (lk.ByTier) return $"{name}: not yet. {TierWords(lk, data)}";
        if (lk.NeedsResearch && lk.Kit)
            return $"Earth sends a {name.ToLowerInvariant()} only once {NodeLabel(t, lk.Node)} is researched in the science lab (K)";
        if (lk.NeedsResearch)
            return $"{name} is built from Mars-made material: research {NodeLabel(t, lk.Node)} in the science lab first (K)";
        var dark = lk.DarkParents.Select(p => t.Node(p)).Where(n => n != null).ToList();
        string how = string.Join("; ", dark.Select(n => n!.Kinds.Count > 0
            ? $"for {n.Label}, build a {string.Join(" or a ", n.Kinds.Select(k => Low(k.Name)))}"
            : $"{n.Label} is not in the game yet"));
        return $"{name} needs {string.Join(" and ", dark.Select(n => n!.Label))} first: {how} (tech map, K)";
    }

    /// <summary>A vehicle HALE-9 may send out for samples: a ground radar, at home on its pad with nothing to do, daylight enough left
    /// (hints.json survey_min_daylight_h) for the nearest hint. Null when none is.</summary>
    public static VehicleSnap? SurveyVehicle(ColonySnapshot s, GameData data)
    {
        foreach (var v in s.Vehicles)
            if (v.Radar > 0 && !v.KeepSurvey && v.Docked && !v.Moving && v.Trip == VehicleTrip.None && v.ToDarkS >= data.Hints.SurveyMinDaylightH * 3600
                && v.OpenHintM <= Math.Min(v.ReachBatteryM, v.ReachDarkM) * data.Hints.SurveyReachShare) return v;   // and a hint left it can go round and be home by dark
        return null;
    }

    /// <summary>The HUD's lab line: "LAB · Steel · 3.2 h left", "LAB · E-3 · paused (no crew at the bench)", "LAB · idle"; null with no tech map.</summary>
    public static string? LabLine(ColonySnapshot s, GameData data)
    {
        if (s.Tech is not { } t || t.AllOpen && t.Job == null) return null;
        if (t.Labs == 0 && t.Job == null) return null;
        if (t.Job is not { } j) return "LAB · idle";
        string left = double.IsNaN(j.LeftS) ? "paused · " + LabHeldShort(s, data, j) : Hours(j.LeftS) + " left";
        return string.Format(Inv, "LAB · {0} · {1:0}% · {2}", j.Label, j.NeedS > 0 ? Math.Min(1, j.DoneS / j.NeedS) * 100 : 0, left);
    }

    /// <summary>Why a job is paused, in a few words.</summary>
    static string LabHeldShort(ColonySnapshot s, GameData data, LabJobSnap j) => j.Held switch
    {
        LabHeld.NoCrew => MostAsleep(s) ? "the crew are asleep" : "nobody at the bench",
        LabHeld.Power => "not enough power",
        LabHeld.Water => "clean water is low",
        _ => "about to start",
    };

    static bool MostAsleep(ColonySnapshot s) => s.Crew.Alive > 0 && s.Colonists.Count(c => c.Alive && c.Doing == CrewDoing.Sleeping) * 2 > s.Crew.Alive;

    /// <summary>Why a job is paused and when it goes on: the lab's own trouble first, then where everybody is.</summary>
    public static string LabHeldWords(ColonySnapshot s, GameData data, LabJobSnap j)
    {
        if (j.Held == LabHeld.Power) return "Paused: the bench is short of power. Research gets power last, so it goes on when there is some to spare";
        if (j.Held == LabHeld.Water) return "Paused: clean water is low, and the crew drink first. It goes on when the tank is fuller";
        if (j.Held != LabHeld.NoCrew) return "Starts when the clock runs";
        var labs = s.Buildings.Where(b => b.Work == null && b.OperateSeats > 0 && data.Buildings[b.Kind].Parts.Any(p => p.Law == "lab_bench")).ToList();
        if (labs.Count > 0 && labs.All(b => b.Off)) return "Paused: the lab is switched off";
        if (labs.Count > 0 && labs.All(b => b.WornOut)) return "Paused: the bench is broken. It goes on once it is mended";
        if (labs.Any(b => b.OperateComing > 0)) return "Paused: somebody is on their way to the bench";
        if (labs.Count > 0 && labs.All(b => b.Staff == 0)) return "Paused: the lab is set to 0 workers. Raise the number on its card, or put it on Auto";
        if (MostAsleep(s)) return $"Paused: the crew are asleep. It goes on in the morning, after {Cards.Clock(data.Crew.Need("sleep_to_h"))}";
        // what the grown-ups are at, the most common first
        var at = s.Colonists.Where(c => c.Alive && !c.Child).GroupBy(LabElsewhere).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Take(3)
            .Select(g => string.Format(Inv, "{0} {1}", g.Count(), g.Key));
        return $"Paused: nobody at the bench ({string.Join(", ", at)}). It goes on when somebody is free: more urgent work comes first. To keep one there, set a worker on the lab's card";
    }

    static string LabElsewhere(CrewMemberSnap c) => c.Doing switch
    {
        CrewDoing.Sleeping => "asleep", CrewDoing.Eating => "eating", CrewDoing.Driving => "driving", CrewDoing.Resting or CrewDoing.Washing or CrewDoing.Exercising or CrewDoing.Meeting => "off work",
        _ => c.Job switch
        {
            CrewJob.Build => "building", CrewJob.Haul => "hauling", CrewJob.Repair or CrewJob.Spares or CrewJob.Patch => "on repairs", CrewJob.Operate => "at other machines",
            CrewJob.Tend => "with the plants", CrewJob.Eat => "eating", CrewJob.Drive => "driving", CrewJob.Go => "on your orders", CrewJob.Shelter => "taking shelter", _ => "off work",
        },
    };

    /// <summary>A job's state in words: what it costs and why it cannot start now ("" when it can).</summary>
    public static string LabWhyWords(LabWhy why, string[] missing, TechSnap t, GameData data) => why switch
    {
        LabWhy.Ok => "",
        LabWhy.Running => "running in the lab now",
        LabWhy.Busy => "the lab is busy: one job at a time",
        LabWhy.NoLab => "build a science lab first",
        LabWhy.Done => "done",
        LabWhy.Locked when missing.Length == 0 => "its buildings are not open yet",
        LabWhy.Locked => $"needs {string.Join(" and ", missing.Select(p => NodeLabel(t, p)))} first",
        LabWhy.Samples => $"not enough rock samples: {t.Samples} here{(t.SamplesAboard > 0 ? $", {t.SamplesAboard} on the rover" : "")}. Send the scout rover on a survey",
        LabWhy.NoGain => "nothing to research here: you can build all of it already",
        LabWhy.Missing => $"needs {string.Join(" and ", missing.Select(q => t.Node(q) is { } n ? n.Label : "a " + KindName(data, q).ToLowerInvariant()))} first",
        LabWhy.Floor => string.Format(Inv, "not enough spare clean water: the lab always leaves {0:0} kg for the crew ({1:0} kg now)", t.FloorKg, t.CleanWaterKg),
        LabWhy.Sending => "its last result is still on its way to Earth",
        LabWhy.Hidden => "not in the game yet",
        LabWhy.NothingToResearch => "nothing to research here: you can build all of it already",
        LabWhy.Future => "not in the game yet",
        _ => "unknown job",
    };

    /// <summary>With a full stop at its end, and one only.</summary>
    public static string Stop(string s) => s.Length == 0 || s[^1] is '.' or '!' or '?' ? s : s + ".";

    /// <summary>The first letter up: a reason that stands as its own line.</summary>
    public static string Sentence(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    /// <summary>A chain's lane heading on the tech map.</summary>
    public static string ChainWord(string chain) => chain switch { "ind" => "industry", "lab" => "science", _ => chain };

    /// <summary>The kinds a node's research opens, in words: "Tall wind turbine and Wind plant".</summary>
    static string ResearchGives(TechNodeSnap n)
    {
        var names = n.Kinds.Where(WaitsForLab).Select(k => k.Name).ToList();
        return names.Count switch { 0 => "Its buildings", 1 => names[0], _ => string.Join(", ", names.SkipLast(1)) + " and " + names[^1] };
    }

    /// <summary>A kind nobody may build before its node is researched: made of Mars materials, or a kit Earth holds back till then.</summary>
    public static bool WaitsForLab(TechKindSnap k) => k.MarsMade || k.KitWaits;

    /// <summary>How a box of the map stands: what its line says, its colour, and its line in the legend. In the legend's order.</summary>
    public enum NodeLook { InLab, NeedsLab, NotBuilt, InUse, Done, Locked, Future }

    public static NodeLook LookOf(TechNodeSnap n, TechSnap t) => n.Future ? NodeLook.Future
        : t.Job is { IsNode: true } j && j.Job == "node:" + n.Id ? NodeLook.InLab
        : n.Stage switch
        {
            TechStage.Locked => NodeLook.Locked,
            TechStage.FromEarth => NodeLook.InUse,
            TechStage.Researched or TechStage.MadeOnMars => NodeLook.Done,
            _ => n.Kinds.Count > 0 && n.Kinds.All(WaitsForLab) ? NodeLook.NeedsLab : NodeLook.NotBuilt,
        };

    /// <summary>The box's line.</summary>
    public static string LookWord(TechNodeSnap n, TechSnap t) => LookOf(n, t) switch
    {
        NodeLook.InLab => string.Format(Inv, "In the lab, {0:0}%", Math.Min(1, t.Job!.DoneS / t.Job.NeedS) * 100),
        NodeLook.NeedsLab => "Research first", NodeLook.NotBuilt => "Not built yet", NodeLook.InUse => "In use",
        NodeLook.Done => n.Stage == TechStage.MadeOnMars ? "Made on Mars" : "Researched", NodeLook.Locked => "Locked", _ => "Not in the game yet",
    };

    /// <summary>The same in the legend: the very words of the boxes.</summary>
    public static string LegendWord(NodeLook l) => l switch
    {
        NodeLook.InLab => "In the lab", NodeLook.NeedsLab => "Research first", NodeLook.NotBuilt => "Not built yet", NodeLook.InUse => "In use",
        NodeLook.Done => "Researched, or made on Mars", NodeLook.Locked => "Locked", _ => "Not in the game yet",
    };

    /// <summary>The box's LAB tag: 0 none (nothing to research, or not yet), 1 the lab can take it (now, or once it is free), 2 it wants more rock samples first.</summary>
    public static int LabTag(TechNodeSnap n, TechSnap t) => n.Research is not (LabWhy.Ok or LabWhy.Busy or LabWhy.Samples or LabWhy.NoLab) ? 0 : n.Samples > t.Samples ? 2 : 1;

    public static string LabTagWord(int tag, TechSnap t) => tag == 2 ? "Research needs rock samples first" : t.Labs == 0 ? "Research, once there is a lab" : t.Job != null ? "Can be researched next" : "Can be researched now";

    /// <summary>What opens a locked box: one line per box that leads to it and stands empty.</summary>
    public static IEnumerable<string> OpensBy(TechNodeSnap n, TechSnap t, GameData data)
    {
        if (n.DarkParents.Length == 0 && n.Stage == TechStage.Locked && n.Kinds.Select(k => t.Locks.GetValueOrDefault(k.Kind)).Where(l => l is { ByTier: true }).MinBy(l => l!.Tier) is { } held) yield return TierWords(held, data);
        foreach (var p in n.DarkParents.Select(t.Node))
        {
            if (p == null) continue;
            var kinds = p.Kinds.Where(k => !WaitsForLab(k) || p.Stage is TechStage.Researched or TechStage.MadeOnMars).Select(k => Low(k.Name)).ToList();
            yield return p.Future ? $"{p.Label}: not in the game yet" : p.Stage == TechStage.Locked ? $"{p.Label}: locked too, open that first"
                : kinds.Count == 0 ? $"{p.Label}: research it, then build one of its buildings" : $"{p.Label}: build a {string.Join(" or a ", kinds.Take(3))}";
        }
    }

    /// <summary>The lab's last note in words ("Steel researched: ...", "E-3 paid 15 points"), or "".</summary>
    public static string LabNoteWords(TechSnap t, GameData data)
    {
        var parts = t.Note.Split(':');
        if (parts.Length < 3) return "";
        string what = parts[1] == "node" ? t.Node(parts[2]) is { ResearchName.Length: > 0 } rn ? rn.ResearchName : NodeLabel(t, parts[2]) : t.Experiments.FirstOrDefault(e => e.Id == parts[2])?.Label ?? parts[2];
        return parts[0] switch
        {
            "done" when parts[1] == "node" => $"{what}: done. {(t.Node(parts[2]) is { } dn ? ResearchGives(dn) : "Its buildings")} can be built now",
            "done" => t.Experiments.FirstOrDefault(e => e.Id == parts[2]) is { } e
                ? string.Format(Inv, "{0} done, it paid {1:0} Mission Support", what, e.Points * t.PointsToMs) : $"{what} done",
            "started" => $"{what} started",
            "cancelled" => $"{what} cancelled",
            "freed" => $"{what} needs no research any more: everything there is yours to build. The lab is free",
            "refused" when parts.Length > 3 && Enum.TryParse<LabWhy>(parts[3], out var w) => $"{what} refused: {LabWhyWords(w, Array.Empty<string>(), t, data)}",
            _ => "",
        };
    }
}

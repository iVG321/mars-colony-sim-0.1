using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>
/// The tag over a building on the map: two or three words on what holds it up, nothing when it runs. The whole reason is on its card; a
/// sentence over every machine covers the base it speaks of.
/// </summary>
public static partial class Deck
{
    /// <summary>A building's tag and its tone, or null when there is nothing the player needs to see from afar.</summary>
    public static (string Text, Tone Tone)? Tag(BuildingSnap b, IReadOnlyList<CutSnap>? cuts, ColonySnapshot s)
    {
        if (b.Work is { } w)
        {
            string site = Why.Site(b, s);
            string done = string.Format(Inv, "{0} {1:0}%", b.Name, Math.Floor((w.Down ? w.Done : w.Levelling ? w.Level : w.Built) * 100));
            if (!site.StartsWith("waiting: ", StringComparison.Ordinal)) return (done, Tone.Calm);
            string what = site[9..];
            int paren = what.IndexOf(" (", StringComparison.Ordinal);
            if (paren > 0) what = what[..paren];
            int comma = what.IndexOf(',');
            if (comma > 0) what = what[..comma];
            return ($"{done}, waiting for {(what.StartsWith("crew", StringComparison.Ordinal) ? "crew" : what)}", Tone.Notice);
        }
        if (b.Hole is HolePhase.Curing) return ("Patch curing", Tone.Calm);
        if (b.Hole is HolePhase.Filling) return (FillPct(HoleIn(s, b.Id)?.Fill), Tone.Calm);
        if (b.Hole != null) return ("Hull holed", Tone.Critical);
        if (b.Room is { Fill: { } fill } && fill.RoomKpa < fill.SiteKpa * 0.97) return (FillPct(fill), Tone.Calm);
        if (b.Room is { Stage: not RoomStage.InUse } room) return (RoomWord(room.Stage), Tone.Calm);
        if (b.Off) return ("Switched off", Tone.Notice);
        if (b.WornOut) return ("Broken", Tone.Critical);
        if (b.Heat is { } v && Why.Heat(b, v, null) != null)
            return Why.WarmingUp(b) ? ("Warming up", Tone.Notice) : ($"{(v.TempK < v.ComfortFloorK ? "Cold" : "Hot")}, {Why.C(v.TempK)}", Tone.Warning);
        if (b.Wear.Any(x => x.Broken)) return ("Part broken", Tone.Warning);
        // the cause, not the knock-on: a cut on the building's own net before "short of an input"
        CutSnap? main = null;
        if (cuts != null) foreach (var c in cuts) if (main == null || main.Reason == CutWhy.InputShort && c.Reason != CutWhy.InputShort) main = c;
        if (main is { Resource: "water_clean" } wet && b.PipeKm > 0) return (Why.PipeWords(wet), Tone.Calm);   // it carries what its well makes
        if (main != null)
        {
            string res = main.Reason == CutWhy.InputShort ? main.LimitResource ?? main.Resource : main.Resource;
            return (res == "power" ? "Low power" : $"Short of {Why.Res(b.Labels, res)}", Tone.Warning);
        }
        if (b.Radiator is { Capped: true }) return ("Needs radiators", Tone.Warning);
        if (b.Wear.Where(x => x.Worn).MinBy(x => x.Condition) is { } worn) return (string.Format(Inv, "Worn, {0:0}%", worn.Condition * 100), Tone.Notice);
        if (b.Cleaning != null) return (string.Format(Inv, "Dusty, {0:0}%", b.Dust * 100), Tone.Notice);
        return null;
    }
}

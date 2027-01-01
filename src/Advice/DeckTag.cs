using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>
/// The tag over a building on the map: two or three words on what holds it up, nothing when it runs. The whole reason is on its card; a
/// sentence over every machine covers the base it speaks of.
/// </summary>
public static partial class Deck
{
    /// <summary>The tags over a base: each building's own, but where many share one trouble (no power, dust; hints.json tag_crowd) one tag at each base says it for
    /// all of them. A building in focus (under the mouse, picked) always shows its own.</summary>
    public static Dictionary<string, MapTag> Tags(ColonySnapshot s, GameData data, IReadOnlyCollection<string> focus)
    {
        var tags = new Dictionary<string, MapTag>(StringComparer.Ordinal);
        var cuts = s.Cuts.Where(x => !x.Spare).ToLookup(x => x.BuildingId, StringComparer.Ordinal);
        var crowds = new Dictionary<(string Site, string Why), List<BuildingSnap>>();
        foreach (var b in s.Buildings)
        {
            var own = cuts[b.Id].ToList();
            if (Tag(b, own, s) is not { } tag) continue;
            tags[b.Id] = new MapTag(tag.Text, tag.Tone);
            if (Shared(b, own) is not { } why) continue;
            if (!crowds.TryGetValue((b.Site, why), out var l)) crowds[(b.Site, why)] = l = new List<BuildingSnap>();
            l.Add(b);
        }
        foreach (var ((_, why), l) in crowds)
        {
            if (l.Count < data.Hints.TagCrowd) continue;
            // on the one in the middle of them; no power on a room, if there is one: that is where the crew are
            var among = why == "power" && l.Any(b => b.Indoor) ? l.Where(b => b.Indoor).ToList() : l;
            double x = l.Average(b => b.X), y = l.Average(b => b.Y);
            var at = among.MinBy(b => (b.X - x) * (b.X - x) + (b.Y - y) * (b.Y - y))!;
            foreach (var b in l) if (!focus.Contains(b.Id)) tags.Remove(b.Id);
            if (focus.Contains(at.Id)) continue;
            tags[at.Id] = new MapTag(Said(data.Hints.TagWords[why], ("n", l.Count.ToString(Inv)), ("pct", (l.Average(b => b.Dust) * 100).ToString("0", Inv))), why == "power" ? Tone.Warning : Tone.Notice);
        }
        TagFields(tags, s, data, focus);
        return tags;
    }

    /// <summary>The trouble behind a building's tag, when it is one that others share: "power" (dark, or cold because its heater is), "dust". In step with Tag.</summary>
    static string? Shared(BuildingSnap b, IReadOnlyList<CutSnap> cuts)
    {
        if (b.Work != null || b.Hole != null || b.Off || b.WornOut || b.OwnGrid) return null;
        if (b.Heat is { } v && Why.Heat(b, v, null) != null)
            return !Why.WarmingUp(b) && v.TempK < v.ComfortFloorK && v.HeaterLsW + v.HeaterComfortW < (v.HeaterLsAskW + v.HeaterComfortAskW) * 0.999 - 1 ? "power" : null;
        if (b.Wear.Any(x => x.Broken)) return null;
        if (cuts.Count > 0 && cuts.Where(OfPower).All(Why.Rests) && cuts.Any(OfPower)) return null;   // its ordinary rest: no trouble to share
        if (cuts.Count > 0) return OfPower(cuts.FirstOrDefault(c => c.Reason != CutWhy.InputShort) ?? cuts[0]) ? "power" : null;
        return b.Radiator is not { Capped: true } && b.Cleaning != null && !b.Wear.Any(x => x.Worn) ? "dust" : null;
    }

    /// <summary>A site's place in the building queue, before its name: "Nr 2 · ", a field's "Nr 2-4 · "; nothing with no other site to wait behind.</summary>
    static string PlaceMark(int from, int to, int of) => of < 2 || from < 1 ? "" : from == to ? $"Nr {from} · " : $"Nr {from}-{to} · ";

    /// <summary>What a site still lacks that is dug or made here, and about how long that takes somebody at the machine: "400 kg still to dig, about 7 h". Of several things, the one
    /// that takes longest. Null: it lacks nothing of the kind, or nothing here makes it.</summary>
    static string? StillToMake(BuildingSnap b, ColonySnapshot s)
    {
        string? says = null; double most = 0;
        foreach (var m in b.Work!.Down ? Array.Empty<MaterialSnap>() : b.Work.Materials)
        {
            double kg = m.Piped || m.IsKit ? 0 : m.NeedKg - m.HaveKg - m.CarriedKg - m.SourceKg;
            if (kg < 1) continue;
            double perS = 0; bool late = false;
            foreach (var by in s.Buildings)
            {
                if (by.Work != null || by.Off || by.Site != b.Site) continue;
                double rate = 0;
                foreach (var p in by.Parts) if (p.Operated) foreach (var (res, r) in p.Out) if (res == m.Resource) rate += r;
                if (rate > perS) (perS, late) = (rate, by.NightStaff > 0 || by.Rounds != null);
            }
            if (perS <= 0 || kg / perS <= most) continue;
            most = kg / perS;
            double h = most / 3600, sols = h / (late ? 24 : b.Work.SolWorkH);
            string word = b.Labels.TryGetValue(m.Resource, out var l) ? l.Won : "make";
            says = string.Format(Inv, "{0:#,0} kg {1}still to {2}, about {3}", Math.Ceiling(kg), word == "dig" ? "" : m.Word + " ", word, sols < 0.95 ? string.Format(Inv, "{0:0} h", Math.Max(1, h)) : string.Format(Inv, sols < 10 ? "{0:0.#} sols" : "{0:0} sols", sols));
        }
        return says;
    }

    /// <summary>A building's tag and its tone, or null when there is nothing the player needs to see from afar.</summary>
    public static (string Text, Tone Tone)? Tag(BuildingSnap b, IReadOnlyList<CutSnap>? cuts, ColonySnapshot s)
    {
        if (b.Work != null && Why.AirIn(b) is { } air) return (string.Format(Inv, "{0}, filling with air, {1:0} of {2:0} kg", b.Name, Math.Floor(air.Have), air.Need), Tone.Notice);
        if (IsOpening(b)) return null;   // its dial says it (DeckDial.cs)
        if (b.Work is { } w)
        {
            string site = Why.Site(b, s);
            string done = PlaceMark(w.Place, w.Place, w.Queue) + string.Format(Inv, "{0}{1} {2:0}%", b.Name, w.Levelling ? ", levelling" : "", Math.Floor(w.Done * 100));
            if (StillToMake(b, s) is { } left) return ($"{done}, {left}", Tone.Notice);
            if (!site.StartsWith("waiting: ", StringComparison.Ordinal)) return (done, Tone.Calm);
            return ($"{done}, waiting for {WaitsFor(site)}", Tone.Notice);
        }
        if (b.Hole is HolePhase.Curing) return ("Patch curing", Tone.Calm);
        if (b.Hole != null) return ("Hull holed", Tone.Critical);
        if (b.Room is { Stage: not RoomStage.InUse } room) return (RoomWord(room.Stage), Tone.Calm);
        if (b.Off) return ("Switched off", Tone.Notice);
        if (b.WornOut) return ("Broken", Tone.Critical);
        if (b.Heat is { } v && Why.Heat(b, v, null) != null)
            return Why.Warms(b, v) ? ("Warming up", Tone.Notice) : ($"{(v.TempK < v.ComfortFloorK ? "Cold" : "Hot")}, {Why.C(v.TempK)}", Tone.Warning);
        if (b.Wear.Any(x => x.Broken)) return ("Part broken", Tone.Warning);
        // the cause, not the knock-on: a cut on the building's own net before "short of an input"
        CutSnap? main = null;
        if (cuts != null) foreach (var c in cuts) if (main == null || main.Reason == CutWhy.InputShort && c.Reason != CutWhy.InputShort) main = c;
        if (main is { Resource: "water_clean" } wet && b.PipeKm > 0) return (Why.PipeWords(wet), Tone.Calm);   // it carries what its well makes
        if (main != null)
        {
            if (Why.Rests(main)) return (Why.RestWord(b, cuts!), Tone.Calm);
            string res = main.Reason == CutWhy.InputShort ? main.LimitResource ?? main.Resource : main.Resource;
            return (res == "power" ? "Low power" : $"Short of {Why.Res(b.Labels, res)}", Tone.Warning);
        }
        if (b.NoPower && !Why.Makes(b)) return ("Waits for power", Tone.Calm);
        if (b.Warm is { } up) return (up.CheckDue ? "Wants a check" : string.Format(Inv, "Warming up, {0:0}%", up.Share * 100), Tone.Notice);
        if (b.RampLeftH > 0.5) return (string.Format(Inv, "Warming up, {0:0} h", b.RampLeftH), Tone.Notice);
        if (b.Radiator is { Capped: true }) return ("Needs radiators", Tone.Warning);
        if (b.Wear.Where(x => x.Worn).MinBy(x => x.Condition) is { } worn) return (string.Format(Inv, "Worn, {0:0}%", worn.Condition * 100), Tone.Notice);
        if (b.Cleaning != null) return (string.Format(Inv, "Dusty, {0:0}%", b.Dust * 100), Tone.Notice);
        return null;
    }
}

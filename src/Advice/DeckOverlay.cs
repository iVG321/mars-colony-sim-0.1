using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>A tag over a building. Chip: a small plate lying on the roof, for "all is well"; otherwise a label standing over it, for what needs a look.</summary>
public readonly record struct MapTag(string Text, Tone Tone, bool Chip = false);

/// <summary>
/// The power and air overlays' tags. A quiet building gets a chip of a word or a number, or nothing; the building the player points at or
/// has picked says all of it; only trouble stands up over the base by itself.
/// </summary>
public static partial class Deck
{
    /// <summary>Under this a building's draw is not worth a chip (W); pointing at it still says it.</summary>
    const double ChipMinW = 50;

    /// <summary>The overlay's tags by building id. <paramref name="focus"/>: the buildings pointed at or picked, with their numbers in full.</summary>
    public static Dictionary<string, MapTag> OverlayTags(ColonySnapshot s, GameData data, string overlay, IReadOnlyCollection<string> focus)
    {
        var tags = new Dictionary<string, MapTag>(StringComparer.Ordinal);
        if (overlay == "power")
        {
            var cut = s.Cuts.Where(c => c.Resource == "power" && !c.Spare).Select(c => c.BuildingId).ToHashSet(StringComparer.Ordinal);
            var rests = Resting(s);
            foreach (var b in s.Buildings)
                if ((rests.Contains(b.Id) ? new MapTag(Why.RestWord(b, s.Cuts.Where(c => c.BuildingId == b.Id)), Tone.Calm, Chip: true) : PowerChip(b, cut.Contains(b.Id))) is var chip && focus.Contains(b.Id)) tags[b.Id] = new MapTag(PowerTag(b), chip?.Tone ?? Tone.Calm);
                else if (chip is { } c) tags[b.Id] = c;
            return tags;
        }
        var air = s.Air.ToDictionary(a => a.Site, StringComparer.Ordinal);
        // rooms joined together breathe the same air: one chip for them all, on the biggest
        var biggest = new Dictionary<string, BuildingSnap>(StringComparer.Ordinal);
        foreach (var b in s.Buildings)
        {
            if (!b.Indoor || b.Work != null || !air.TryGetValue(b.Site, out var a) || a.VolumeM3 <= 0) continue;
            if (RoomTrouble(s, b) is { } own) tags[b.Id] = own;
            else if (!biggest.TryGetValue(b.Site, out var top) || b.HalfX * b.HalfY > top.HalfX * top.HalfY) biggest[b.Site] = b;
        }
        foreach (var (site, b) in biggest) tags[b.Id] = AirChip(air[site], data);
        foreach (var b in s.Buildings)
            if (focus.Contains(b.Id) && AirTag(s, b, air) is { } full)
                tags[b.Id] = new MapTag(full, RoomTrouble(s, b)?.Tone ?? AirChip(air[b.Site], data) switch { { Chip: true } => Tone.Calm, var bad => bad.Tone });
        return tags;
    }

    /// <summary>The buildings without all their power only because the battery is at their step: an ordinary night, no shortage.</summary>
    static HashSet<string> Resting(ColonySnapshot s)
        => s.Cuts.Where(c => c.Resource == "power" && !c.Spare).GroupBy(c => c.BuildingId).Where(g => g.All(Why.Rests)).Select(g => g.Key).ToHashSet(StringComparer.Ordinal);

    static MapTag? PowerChip(BuildingSnap b, bool cut)
    {
        if (b.WornOut) return new MapTag("Worn out", Tone.Critical);
        if (b.Off) return new MapTag("Off", Tone.Notice, Chip: true);
        double net = NetW(b);
        if (cut) return new MapTag("Low power", Tone.Warning);
        return Math.Abs(net) < ChipMinW ? null : new MapTag(string.Format(Inv, net > 0 ? "+{0:0.0} kW" : "{0:0.0} kW", Math.Abs(net) / 1000), net > 0 ? Tone.Good : Tone.Calm, Chip: true);
    }

    /// <summary>What a room's air is like in a word or two; the number only when it is off.</summary>
    static MapTag AirChip(AirSnap a, GameData data)
    {
        if (a.O2Kpa < data.Crew.Need("hypoxia_kpa")) return new MapTag(string.Format(Inv, "No air to breathe, O₂ {0:0.0} kPa", a.O2Kpa), Tone.Critical);
        if (a.Co2Kpa > data.Crew.Need("co2_danger_kpa")) return new MapTag(string.Format(Inv, "Bad air, CO₂ {0:0.0} kPa", a.Co2Kpa), Tone.Critical);
        if (a.Co2Kpa > data.People.Num("exercise_co2_kpa")) return new MapTag(string.Format(Inv, "Stuffy, CO₂ {0:0.0} kPa", a.Co2Kpa), Tone.Notice);
        if (data.Spine.StoreTargets.TryGetValue("o2", out var t) && t.FillToKpa is { } full && a.O2Kpa < full * data.Hints.CabinTopShare)
            return new MapTag(string.Format(Inv, "Thin air, O₂ {0:0.0} kPa", a.O2Kpa), Tone.Notice);
        return new MapTag("Air OK", Tone.Good, Chip: true);
    }

    /// <summary>What is wrong with this room alone, whatever the rooms joined to it are like: a hole, or its heat. A room not in use yet says its stage.</summary>
    static MapTag? RoomTrouble(ColonySnapshot s, BuildingSnap b)
    {
        if (b.Hole != null) return new MapTag(HoleShut(s, b) is { } h ? string.Format(Inv, "Shut, {0:0} kPa of air", h.RoomKpa) : "Hull holed", Tone.Critical);
        if (b.Room is { Stage: not RoomStage.InUse } room) return new MapTag(RoomWord(room.Stage), Tone.Calm, Chip: true);
        if (b.Heat is { } v && TempTone(v.TempK, v) == Tone.Warning) return Why.Warms(b, v) ? new MapTag($"Warming up, {Why.C(v.TempK)}", Tone.Notice) : new MapTag($"{(v.TempK < v.ComfortFloorK ? "Cold" : "Hot")}, {Why.C(v.TempK)}", Tone.Warning);
        return null;
    }

    static HoleSnap? HoleShut(ColonySnapshot s, BuildingSnap b) => b.Hole is not null and not HolePhase.Open ? HoleIn(s, b.Id) : null;

    /// <summary>Made less used (W): over 0 it feeds the base.</summary>
    static double NetW(BuildingSnap b)
    {
        double net = 0;
        foreach (var fl in b.Flows) if (fl.Resource == "power") net += fl.PerS;
        return net;
    }

    /// <summary>A building's power in full: what it makes or draws now.</summary>
    static string PowerTag(BuildingSnap b)
    {
        if (b.WornOut) return $"{b.Name}: worn out";
        if (b.Off) return $"{b.Name}: off";
        double net = NetW(b);
        return Math.Abs(net) < 5 ? $"{b.Name}: 0.00 kW"
            : string.Format(Inv, net > 0 ? "{0}: makes {1:0.00} kW" : "{0}: draws {1:0.00} kW", b.Name, Math.Abs(net) / 1000);
    }

    /// <summary>A room's air in full: warmth, O₂ and CO₂.</summary>
    static string? AirTag(ColonySnapshot s, BuildingSnap b, IReadOnlyDictionary<string, AirSnap> airBySite)
    {
        if (!b.Indoor || !airBySite.TryGetValue(b.Site, out var a) || a.VolumeM3 <= 0) return null;
        if (HoleShut(s, b) is { } ho) return string.Format(Inv, "{0}: shut, {1:0} kPa of air", b.Name, ho.RoomKpa);
        return string.Format(Inv, "{0}: {3}  O₂ {1:0.0}  CO₂ {2:0.00} kPa", b.Name, a.O2Kpa, a.Co2Kpa, b.Heat is { } v ? Cdeg(v.TempK) : "");
    }
}

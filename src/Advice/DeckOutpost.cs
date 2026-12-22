using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>The ice outpost in words: the well's pool, what waits in its tank and when it is fetched, and the rows that need somebody.</summary>
public static partial class Deck
{
    /// <summary>The well's own column: is the pool liquid, what it gives and when somebody fetches it. The tank is under HOLDS with the rest.</summary>
    static List<DeckRow> PoolRows(ColonySnapshot s, GameData data, BuildingSnap b, PoolSnap p)
    {
        bool cooling = p.HeatW < p.LossW;
        double waits = b.Stores.Where(x => x.Resource == "water_clean").Sum(x => x.Level);
        return new List<DeckRow>
        {
            new("Pool", p.Frozen ? p.First ? "melting" : "frozen" : cooling ? string.Format(Inv, "freezes in {0:0} h", p.HoldsH) : "liquid",
                p.Frozen && !p.First ? Tone.Warning : cooling && p.HoldsH < 24 ? Tone.Notice : p.Frozen ? Tone.Calm : Tone.Good,
                (p.Frozen ? string.Format(Inv, "{0:0} kWh still to melt it. ", p.ThawKwh) : "")
                + string.Format(Inv, "A pool melted in the ice sheet loses {0:0.0} kW to the ice round it. Without power it lasts about two sols, then it freezes: no water till {1:0} kWh has melted it again, which it does by itself once there is power", p.LossW / 1000, p.Frozen ? p.ThawKwh : p.ThawKwh / Math.Max(1e-6, 1 - p.HeatFrac))),
            new("Water a sol", string.Format(Inv, "{0:0} kg", p.KgPerSol), p.Share < 0.6 ? Tone.Notice : Tone.Calm,
                string.Format(Inv, "Over the last sol: more power beside it brings more. The pool has sunk {0:0.0} m, so the same power brings up {1:0}% of what it did. A new well starts at the top again", p.DepthM, p.Share * 100)),
            new("Next pickup", Pickup(s, data, b, waits, p.KgPerSol), Tone.Calm, "A haul rover fetches it when half a trailer waits; a driverless hauler once a track leads here. It counts for the colony only once it is in the base's tanks"),
        };
    }

    /// <summary>When the water in a field building's tank is fetched: a vehicle on it now, what holds one at home, or how long till there is a load.</summary>
    static string Pickup(ColonySnapshot s, GameData data, BuildingSnap b, double waits, double kgPerSol)
    {
        if (s.Vehicles.FirstOrDefault(v => v.HaulFrom == b.Id) is { } on)
            return on.Moving ? double.IsNaN(on.ArriveS) || on.ArriveS <= s.TimeS || on.CargoKg > 1 ? "on its way now" : "in " + Hours(on.ArriveS - s.TimeS) : on.Status.Contains("loading", StringComparison.Ordinal) ? "loading now" : "waits for a driver";
        var haulers = s.Vehicles.Where(v => v.CargoCapKg > 0 && data.Vehicles.ContainsKey(v.Kind)).OrderBy(v => v.HasSeat ? 1 : 0).ToList();
        if (haulers.Count == 0) return "no haul rover here";
        var by = haulers.FirstOrDefault(v => !v.KeepsToTracks || v.Waits?.Contains("no worn track", StringComparison.Ordinal) != true) ?? haulers[0];
        double cap = b.Stores.Where(x => x.Resource == "water_clean").Sum(x => x.Capacity);
        double load = data.Vehicles[by.Kind].Cargo!.Get("haul_trigger", data.VehicleRules!.Need("haul_trigger")) * Math.Min(by.CargoCapKg, cap);
        if (waits >= load) return by.Waits ?? (by.Trip != VehicleTrip.None ? $"when the {by.Name.ToLowerInvariant()} is back" : "in the morning");
        return b.Pool is { Frozen: true } || kgPerSol < load / 60 ? string.Format(Inv, "when {0:0} kg waits", load) : string.Format(Inv, "in ~{0:0.0} sols, when {1:0} kg waits", (load - waits) / kgPerSol, load);
    }

    /// <summary>Ice wells that want somebody: no power beside one, a pool about to freeze, one that did.</summary>
    static void PoolNeeds(ColonySnapshot s, List<Need> list)
    {
        foreach (var b in s.Buildings)
        {
            if (b.Pool is not { } p || b.Off) continue;
            bool sources = s.Buildings.Any(x => x.FieldOf == b.Id);
            if (!sources) list.Add(new Need($"{b.Name} has no power", "it stands alone: put panels, a battery or a reactor beside it", Tone.Notice, "water", b.Id));
            else if (p.Frozen && !p.First) list.Add(new Need($"{b.Name}: the pool froze", string.Format(Inv, "no water till {0:0} kWh melts it again: it does that by itself once the power beside it is back", p.ThawKwh), Tone.Notice, "water", b.Id));
            else if (!p.Frozen && p.HeatW < p.LossW && p.HoldsH < 24) list.Add(new Need(string.Format(Inv, "{0}: the pool freezes in {1:0} h", b.Name, p.HoldsH), "too little power beside it to keep it warm: more panels or a battery, or it waits for the sun", Tone.Notice, "water", b.Id));
        }
    }
}

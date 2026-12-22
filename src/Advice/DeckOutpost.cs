using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>The ice outpost in words: the well's pool, what waits in its tank and when it is fetched, and the rows that need somebody.</summary>
public static partial class Deck
{
    static void PoolRows(ColonySnapshot s, GameData data, BuildingSnap b, PoolSnap p, List<DeckRow> state)
    {
        bool cooling = p.HeatW < p.LossW;
        state.Add(new DeckRow("Pool", p.Frozen ? string.Format(Inv, "{0} · {1:0} kWh to go", p.First ? "melting the first" : "frozen", p.ThawKwh)
                : cooling ? string.Format(Inv, "liquid · freezes in {0:0} h", p.HoldsH) : "liquid, kept warm", p.Frozen && !p.First ? Tone.Warning : cooling && p.HoldsH < 24 ? Tone.Notice : p.Frozen ? Tone.Calm : Tone.Good,
            string.Format(Inv, "A pool melted in the ice sheet. It loses {0:0.0} kW to the ice round it. Without power it lasts about two sols, then it freezes: no water till {1:0} kWh has melted it again, which it does by itself once there is power", p.LossW / 1000, p.Frozen ? p.ThawKwh : p.ThawKwh / Math.Max(1e-6, 1 - p.HeatFrac))));
        state.Add(new DeckRow("Gives", string.Format(Inv, "{0:0} kg a sol", p.KgPerSol), Tone.Calm, "Water over the last sol. More power beside it means more water"));
        state.Add(new DeckRow("Pool depth", string.Format(Inv, "{0:0.0} m · {1:0}% yield", p.DepthM, p.Share * 100), p.Share < 0.6 ? Tone.Notice : Tone.Calm, "The pool sinks as water is taken, and the same power brings up less. A new well starts at the top again"));
        double waits = b.Stores.Where(x => x.Resource == "water_clean").Sum(x => x.Level);
        state.Add(new DeckRow("Waiting", string.Format(Inv, "{0:0} kg", waits), Tone.Calm, "It counts for the colony only once it is in the base's tanks"));
        state.Add(new DeckRow("Next pickup", Pickup(s, data, b, waits, p.KgPerSol), Tone.Calm, "A haul rover fetches it when half a trailer waits; a driverless hauler once a track leads here"));
    }

    /// <summary>When the water in a field building's tank is fetched: a vehicle on it now, what holds one at home, or how long till there is a load.</summary>
    static string Pickup(ColonySnapshot s, GameData data, BuildingSnap b, double waits, double kgPerSol)
    {
        if (s.Vehicles.FirstOrDefault(v => v.HaulFrom == b.Id) is { } on)
            return on.Moving ? string.Format(Inv, "{0} on its way{1}", on.Name, double.IsNaN(on.ArriveS) ? "" : ", there in " + Hours(on.ArriveS - s.TimeS)) : on.Status.Contains("loading", StringComparison.Ordinal) ? $"{on.Name} loads now" : $"{on.Name}: waiting for a driver";
        var haulers = s.Vehicles.Where(v => v.CargoCapKg > 0 && data.Vehicles.ContainsKey(v.Kind)).OrderBy(v => v.HasSeat ? 1 : 0).ToList();
        if (haulers.Count == 0) return "nothing here can fetch it: it takes a haul rover";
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

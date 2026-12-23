using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>
/// The air of new rooms: it comes out of the colony's own tanks, and its buffer gas (nitrogen) is what runs short, so what to dock is a choice.
/// The build card says what a room takes before it is placed; HALE-9 speaks up when one stands waiting for gas and says every way out: the
/// depot's cylinders, another maker, or closing a room that can wait. Every number is the snapshot's.
/// </summary>
public static partial class Deck
{
    static bool IsFilling(BuildingSnap b) => b.Room is { Stage: RoomStage.Opening, New: true };

    /// <summary>Bunks that stand in new homes still filling with air: on their way, but nobody can sleep there yet.</summary>
    static int BunksFilling(ColonySnapshot s) => s.Buildings.Where(IsFilling).Sum(b => b.Beds);

    /// <summary>Buffer gas (kg) the tanks could give one more room: what they hold less the reserve and what rooms filling and sites already placed will take.</summary>
    public static double GasToSpare(ColonySnapshot s, GameData data)
    {
        double free = -s.RoomKeepN2Kg;
        foreach (var x in s.Stores) if (x.Resource == "n2_bottled") free += x.Level;
        foreach (var b in s.Buildings)
        {
            if (IsFilling(b)) free -= (b.Room!.Fill?.BufferKg ?? 0);
            else if (AirToCome(b) is > 0 and var piped) free -= piped;
            else if (b.Work is { Down: false, Materials: var ms } && !ms.Any(x => x.Piped) && data.Buildings.TryGetValue(b.Kind, out var d)) free -= NewAirM3(data, d) * s.RoomN2KgM3;
        }
        return free;
    }

    /// <summary>The buffer gas an upgrade going up still has to pipe in for its bigger room (kg).</summary>
    static double AirToCome(BuildingSnap b) => b.Work is { Down: false } w ? w.Materials.Where(x => x.Piped && x.Resource == "n2_bottled").Sum(x => x.NeedKg - x.HaveKg) : 0;

    /// <summary>The air a building brings with it once it stands (m3): its room, or what an upgrade adds to the one it grows out of.</summary>
    static double NewAirM3(GameData data, BuildingDef d) => Math.Max(0, d.AirM3 - (d.Upgrades != null ? data.Buildings[d.Upgrades].AirM3 : 0));

    /// <summary>The build card's row for a room: the air it takes from the tanks, and whether they can spare it. Null for anything without one.</summary>
    public static DeckRow? AirRow(ColonySnapshot s, GameData data, BuildingDef d)
    {
        double m3 = NewAirM3(data, d);
        if (m3 <= 0) return null;
        double n2 = m3 * s.RoomN2KgM3, o2 = m3 * s.RoomO2KgM3, free = Math.Max(0, GasToSpare(s, data));
        bool ok = free >= n2;
        return new DeckRow("Air to fill it", string.Format(Inv, ok ? "{0:0} kg buffer gas, {1:0} kg O₂" : "{0:0} kg buffer gas, {2:0} to spare", n2, o2, free), ok ? Tone.Good : Tone.Warning,
            string.Format(Inv, d.Upgrades != null ? "The bigger room's extra air is piped in while it goes up: {0:0} kg of buffer gas from the tanks and {1:0} kg of O₂ from the cabin, as fast as the O2 machines make it good. The tanks can spare {2:0} kg of buffer gas. It opens when the air is in"
                : "A new room stands empty and fills from the colony's tanks: {0:0} kg of buffer gas and {1:0} kg of O₂. The tanks can spare {2:0} kg of buffer gas. Its hatches open when it is full", n2, o2, free));
    }

    /// <summary>Buffer gas the makers here put out flat out (kg a sol).</summary>
    static double GasMadeKgSol(ColonySnapshot s)
        => s.Buildings.Where(b => b.Work == null && !b.Off).Sum(b => b.Parts.Sum(p => p.Out.Where(o => o.Item1 == "n2_bottled").Sum(o => o.Item2))) * s.SolS;

    /// <summary>More buffer gas, this much short: what is on its way down, a maker whose kit or materials are here, the smallest depot tank that does it (else the
    /// biggest it has), or words.</summary>
    static Offer GasOffer(ColonySnapshot s, GameData data, Dictionary<string, StoreSnap> st, double kg)
    {
        var e = s.Earth;
        double coming = e == null ? 0 : e.Drops.Where(x => !x.Down).Sum(x => e.Depot.FirstOrDefault(d => d.Item == x.Item) is { Resource: "n2_bottled" } l ? l.Kg : 0);
        if (coming >= kg - 1e-6 && coming > 0) return new Offer(null, null, string.Format(Inv, "{0:0} kg is on its way down from the depot", coming));
        // a plant whose parts still have to be made is for a shortage the depot cannot just fill
        double sold = e == null ? 0 : e.Depot.Where(d => d.Resource == "n2_bottled").Sum(d => d.Left * d.Kg);
        var maker = data.Hints.GasKinds.FirstOrDefault(k => (kg - coming > sold ? CanStart(s, data, st, k) : CanRaise(s, data, st, k)) && !s.Buildings.Any(b => b.Kind == k && b.Work is not { Down: true }));
        if (maker != null) return new Offer("place:" + maker, "Place " + KindWord(data, maker), $"{(CanRaise(s, data, st, maker) ? "all it takes" : "enough to start")} for {Article(KindWord(data, maker))} is here, and it makes buffer gas from Mars air");
        var lines = e?.Depot.Where(d => d.Resource == "n2_bottled" && d.Left > 0).OrderBy(d => d.Kg).ToList() ?? new List<DepotSnap>();
        var can = lines.Where(d => DepotRefusal(e!, d) == null).ToList();
        if ((can.FirstOrDefault(d => d.Kg >= kg - coming) ?? can.LastOrDefault()) is { } buy)
            return new Offer("depot:" + buy.Item, string.Format(Inv, "Buy {0} · {1:0} {2}", buy.Label.ToLowerInvariant(), buy.Price, e!.Unit), string.Format(Inv, "the depot sells {0:0} kg, {1:0.0} sols to the pad", buy.Kg, e.DropSols));
        return new Offer(null, null, lines.Count > 0 ? string.Format(Inv, "the depot sells {0:0} kg for {1:0} {2}", lines[0].Kg, lines[0].Price, e!.Unit) : "the depot has none left");
    }

    static string Article(string word) => (word[0] is 'a' or 'e' or 'i' or 'o' or 'u' ? "an " : "a ") + word;

    /// <summary>The new room, or the upgrade, that waits for buffer gas longer than hints.json gas_wait_sols: its row, and for a home the depot line to save for.</summary>
    static (Need Row, Want? Save)? GasWait(ColonySnapshot s, GameData data, Dictionary<string, StoreSnap> st)
    {
        var room = s.Buildings.Where(IsFilling).FirstOrDefault(b => (b.Room!.Fill?.BufferKg ?? 0) > 0.5) ?? s.Buildings.FirstOrDefault(b => AirToCome(b) > 0.5);
        if (room == null) return null;
        double held = Math.Max(0, (st.TryGetValue("n2_bottled", out var x) ? x.Level : 0) - s.RoomKeepN2Kg), rest = (room.Room?.Fill?.BufferKg ?? AirToCome(room)) - held, made = GasMadeKgSol(s);
        if (rest <= 0 || rest < made * data.Hints.GasWaitSols) return null;
        bool home = room.Beds > 0;
        var offer = GasOffer(s, data, st, rest);
        string slow = made > 0 ? string.Format(Inv, "What is made here brings {0:0.0} kg a sol at best", made) : "Nothing here makes any";
        string closable = s.Buildings.FirstOrDefault(b => b.Beds == 0 && b.Room is { Stage: RoomStage.InUse }) is { } spare ? $". Or close up the {spare.Name.ToLowerInvariant()}: its air goes back to the tanks" : "";
        var row = offer.On(new Need(string.Format(Inv, "{0} waits for {1:0} kg of buffer gas", room.Name, rest), slow, home && s.Earth is { } e && e.Ships.Any(z => z.State != ShipState.Down && z.Seats > e.BunksFree && z.LandSol - s.Sol < data.Hints.BunksLeadSols / 4) ? Tone.Warning : Tone.Notice, "o2", room.Id));
        var line = home && offer.Press?.StartsWith("depot:", StringComparison.Ordinal) == true ? s.Earth!.Depot.First(d => "depot:" + d.Item == offer.Press)
            : home && offer.Press == null ? s.Earth?.Depot.Where(d => d.Resource == "n2_bottled" && d.Left > 0).OrderBy(d => d.Price).FirstOrDefault(d => DepotRefusal(s.Earth, d) != null) : null;
        return (row with { Detail = row.Detail + closable }, line != null ? new Want("gas", line, s.Sol) : null);
    }

    /// <summary>A hint that puts a room in the player's hand, or buys its kit, while the tanks cannot fill it: the gas first when it is to be had, a comfort waits
    /// (null), and a room the colony needs goes up with a word of warning (its walls take days, the gas can come meanwhile).</summary>
    static Need? WithAir(ColonySnapshot s, GameData data, Dictionary<string, StoreSnap> st, Purse purse, Need n)
    {
        string? kind = n.Press is not { } p ? null : p.StartsWith("place:", StringComparison.Ordinal) ? p[6..] : p.StartsWith("depot:kit:", StringComparison.Ordinal) ? p[10..] : null;
        if (kind == null || !data.Buildings.TryGetValue(kind, out var d) || NewAirM3(data, d) * s.RoomN2KgM3 is not (> 0 and var need)) return n;
        double free = Math.Max(0, GasToSpare(s, data));
        if (free >= need) return n;
        bool comfort = !d.IsHome && data.Hints.Comfort.Values.Any(k => k.Contains(kind));
        var offer = GasOffer(s, data, st, need - free);
        string why = string.Format(Inv, "it takes {0:0} kg of buffer gas and the tanks can spare {1:0}", need, free);
        // not over what the savings list keeps the money for
        bool pays = offer.Press is { } op && (!op.StartsWith("depot:", StringComparison.Ordinal) || purse.MayBuy(comfort ? "comfort" : d.IsHome ? "gas" : "leads", s.Earth!.Depot.First(x => "depot:" + x.Item == op).Price));
        if (pays) return offer.On(n with { Detail = why });
        return comfort ? null : n with { Detail = n.Detail.Length > 0 ? $"{n.Detail}; {why}" : why };
    }
}

using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>
/// The deaths ahead, said with their real cause, and the two offers that answer them: a home for people without bunks and a power source
/// for nights the battery cannot carry. An offer looks at what is really here (a kit in the stores, the depot, a ship on its way) and a
/// home is weighed against the nights first: a home that would sink the battery is not offered before more power is.
/// Which kinds, in what order, and where the lines lie: data/hints.json.
/// </summary>
public static partial class Deck
{
    /// <summary>What the player can do about a want now: the button (null when there is nothing to press) and the words beside it.</summary>
    sealed record Offer(string? Press, string? Verb, string Words)
    {
        public Need On(Need n) => n with { Detail = Words.Length == 0 ? n.Detail : n.Detail.Length == 0 ? Words : $"{n.Detail}. {Cap(Words)}", Press = Press, Verb = Verb };
    }

    static string KindWord(GameData data, string kind) => data.Buildings.TryGetValue(kind, out var d) ? d.Name.ToLowerInvariant() : kind;

    /// <summary>Kits of a kind on hand nobody has placed yet: what is in the stores (pad and sites) less one per site still being raised.</summary>
    static int KitsWaiting(ColonySnapshot s, GameData data, Dictionary<string, StoreSnap> st, string kind)
    {
        if (!data.Buildings.TryGetValue(kind, out var d) || d.KitResource is not { } kr || !st.TryGetValue(kr, out var x)) return 0;
        int raising = 0;
        foreach (var b in s.Buildings) if (b.Kind == kind && b.Work is { Down: false }) raising++;
        return Math.Max(0, (int)Math.Floor(x.Level / d.Cost.KitKg + 1e-6) - raising);
    }

    /// <summary>All it takes to raise one is here: its kit if it has one, its Mars materials if it takes any, its node open on the tech map.</summary>
    static bool CanRaise(ColonySnapshot s, GameData data, Dictionary<string, StoreSnap> st, string kind)
        => data.Buildings.TryGetValue(kind, out var d) && d.Buildable && s.Tech?.Locks.ContainsKey(kind) != true
            && (d.Cost.KitKg <= 0 || KitsWaiting(s, data, st, kind) > 0)
            && d.Cost.Local.All(l => st.TryGetValue(l.Key, out var x) && x.Level >= l.Value);

    /// <summary>The best way to one of these kinds now: raise it from what is here, wait for the drop in the air, buy it, else say what it
    /// would take (its price, the ship that brings it). None at all: null.</summary>
    static Offer? KindOffer(ColonySnapshot s, GameData data, Dictionary<string, StoreSnap> st, IReadOnlyList<string> kinds)
    {
        foreach (var kind in kinds)
            if (CanRaise(s, data, st, kind))
                return new Offer("place:" + kind, "Place " + KindWord(data, kind),
                    data.Buildings[kind].Cost.KitKg > 0 ? $"the {KindWord(data, kind)} kit is here" : $"the materials for a {KindWord(data, kind)} are here");
        if (s.Earth is not { } e) return null;
        var drop = e.Drops.FirstOrDefault(x => !x.Down && kinds.Contains(KitOf(x.Item)));
        if (drop != null) return new Offer(null, null, $"a drop with a {KindWord(data, KitOf(drop.Item))} kit lands {SolClock(s, drop.LandSol)}");
        // the depot sells whole kits: only of a kind whose Mars materials are here too (a core alone builds nothing)
        var lines = kinds.Where(k => s.Tech?.Locks.ContainsKey(k) != true && data.Buildings.TryGetValue(k, out var bd) && bd.Cost.Local.All(l => st.TryGetValue(l.Key, out var x) && x.Level >= l.Value))
            .Select(k => e.Depot.FirstOrDefault(d => d.Item == "kit:" + k && d.Left > 0)).Where(d => d != null).Select(d => d!).ToList();
        if (lines.FirstOrDefault(d => DepotRefusal(e, d) == null) is { } buy)
            return new Offer("depot:" + buy.Item, string.Format(Inv, "Buy {0} · {1:0} {2}", buy.Label.ToLowerInvariant(), buy.Price, e.Unit),
                string.Format(Inv, "the depot sells one, {0:0.0} sols to the pad", e.DropSols));
        var words = new List<string>();
        if (lines.OrderBy(d => d.Price).FirstOrDefault() is { } dear)
            words.Add(string.Format(Inv, "the depot sells a {0} for {1:0} {2} (you have {3:0})", dear.Label.ToLowerInvariant(), dear.Price, e.Unit, e.MsHeld));
        var ship = e.Ships.Where(x => x.State == ShipState.Flying && !x.CargoDown && x.Cargo.Any(c => kinds.Contains(KitOf(c.Item)))).OrderBy(x => x.LandSol).FirstOrDefault();
        if (ship != null)
            words.Add(string.Format(Inv, "the {0} brings a {1} sol {2:0}", ship.Label.ToLowerInvariant(), KindWord(data, KitOf(ship.Cargo.First(c => kinds.Contains(KitOf(c.Item))).Item)), ship.LandSol));
        return words.Count > 0 ? new Offer(null, null, string.Join("; ", words)) : null;

        static string KitOf(string item) => item.StartsWith("kit:", StringComparison.Ordinal) ? item[4..] : "";
    }

    /// <summary>More power: hints.json power_kinds first, then every other kind that feeds the site's net (a new reactor in data is found by
    /// itself), smallest kit last.</summary>
    static Offer PowerOffer(ColonySnapshot s, GameData data, Dictionary<string, StoreSnap> st)
    {
        var h = data.Hints;
        var rest = data.Buildings.Values.Where(d => d.IsPowerSource && d.Buildable && !d.OwnGrid && !d.Pressurised && !h.PowerKinds.Contains(d.Id))
            .OrderByDescending(d => d.Cost.KitKg).ThenBy(d => d.Id, StringComparer.Ordinal).Select(d => d.Id);
        var kinds = h.PowerKinds.Concat(rest).ToList();
        if (!kinds.Any(k => CanRaise(s, data, st, k)) && SpareHome(s, data) is { } spare)   // before paying for more: a home nobody needs
            return new Offer("switch:" + spare.Id, "Shut down " + spare.Name.ToLowerInvariant(),
                string.Format(Inv, "everyone in the {0} fits in the bunks elsewhere: shut down it saves up to {1:0.0} kW a night", spare.Name.ToLowerInvariant(), s.HomeNightW.GetValueOrDefault(spare.Kind) / 1000));
        return KindOffer(s, data, st, kinds)
            ?? new Offer(null, null, "no power source is to be had now: switch a building off or bump it down on its card");
    }

    /// <summary>The home that costs most to heat of those whose people all fit in free bunks elsewhere, with room left for the next crew ship;
    /// null if none. Only a warm home counts as elsewhere.</summary>
    static BuildingSnap? SpareHome(ColonySnapshot s, GameData data)
    {
        if (s.Earth is not { } e) return null;
        int next = e.Ships.Where(x => x.State == ShipState.Parked || (x.State == ShipState.Flying && x.LandSol - s.Sol <= data.Hints.BunksLeadSols)).Sum(x => x.Seats);
        BuildingSnap? best = null; double w = 0;
        foreach (var b in s.Buildings)
            if (b.Work == null && !b.Off && b.Beds > 0 && data.Hints.HomeKinds.Contains(b.Kind) && e.BunksFree - b.Beds >= next && AirWithout(s, b, next) && s.HomeNightW.GetValueOrDefault(b.Kind) is var x && x > w) { best = b; w = x; }
        return best;
    }

    /// <summary>Do the other buildings make the O₂ and scrub the CO₂ of everyone here and of more people to come, with home b shut down (HALE-9's
    /// check: a home brings its own air plant, and a big buried one leans on the others')? Today's flows, scaled to the heads, against what the
    /// rest can do flat out. Bottled O₂ counts only from machines that run by themselves, not from the smelter's or the polymer plant's shifts.</summary>
    static bool AirWithout(ColonySnapshot s, BuildingSnap without, int more)
    {
        if (s.Crew.Alive <= 0) return false;
        double heads = 1.1 * (s.Crew.Alive + more) / s.Crew.Alive, o2Now = 0, co2Now = 0, o2Can = 0, co2Can = 0;
        foreach (var b in s.Buildings)
            foreach (var p in b.Parts)
            {
                double scrub = p.In.Where(x => x.Item1 == "co2").Sum(x => x.Item2), air = p.Out.Where(x => x.Item1 == "o2").Sum(x => x.Item2);
                bool feed = p.In.Any(x => x.Item1 == "o2_bottled");
                o2Now += p.Run * air; co2Now += p.Run * scrub;
                if (b == without || b.Off || b.Work != null) continue;
                co2Can += scrub;
                if (!feed) o2Can += air + (p.Operated ? 0 : p.Out.Where(x => x.Item1 == "o2_bottled").Sum(x => x.Item2));
            }
        return o2Can >= o2Now * heads && co2Can >= co2Now * heads;
    }

    /// <summary>What the nights would save once a new home of this kind stands: the homes whose people fit in its bunks, dearest first.</summary>
    static double HomesReplacedW(ColonySnapshot s, GameData data, string kind)
    {
        double beds = data.Buildings[kind].Parts.Where(p => p.Serves == "sleep").Sum(p => p.Get("seats", 0)), w = 0;
        foreach (var b in s.Buildings.Where(b => b.Work == null && !b.Off && b.Beds > 0 && b.Kind != kind && data.Hints.HomeKinds.Contains(b.Kind)).OrderByDescending(b => s.HomeNightW.GetValueOrDefault(b.Kind)))
            if (b.BedsTaken <= beds) { beds -= b.BedsTaken; w += s.HomeNightW.GetValueOrDefault(b.Kind); }
        return w;
    }

    /// <summary>The nights ahead that already run short, as hints.json draws the line (power_short_share).</summary>
    static bool NightsShort(ForecastSnapshot? f, GameData data) => f != null && f.NearShortNights >= data.Hints.PowerShortShare * f.NearNights;

    /// <summary>Would one more home of this kind sink the battery? Yes when the nights are short already, or when its walls lose more through a
    /// night than the battery has over the homes floor and the bands under the homes (industry, research) could give up.</summary>
    static bool SinksBattery(ColonySnapshot s, ForecastSnapshot? f, GameData data, string kind)
    {
        if (f == null) return false;
        bool costed = s.HomeNightW.TryGetValue(kind, out double w);
        if (costed && w < HomesReplacedW(s, data, kind)) return false;   // it pays for itself: the homes it empties can be shut down
        if (NightsShort(f, data)) return true;
        if (s.NightH <= 0 || !costed) return false;
        double floor = data.Spine.ReserveFloor[data.Spine.BandIndex("homes")];
        double spareW = Math.Max(0, f.NearMinBatteryFrac - floor) * s.BatteryCapacityJ / (s.NightH * 3600);
        return w > spareW + f.NearLowBandsW;
    }

    /// <summary>Bunks for people who have none ahead. A home already being raised answers it; one with nothing to raise it from is said, never
    /// buttoned; one that would sink the battery comes after more power, unless there is no more power to be had and lives hang on the bunks.</summary>
    static Offer HomeOffer(ColonySnapshot s, ForecastSnapshot? f, GameData data, Dictionary<string, StoreSnap> st, bool livesHang)
    {
        var up = s.Buildings.FirstOrDefault(b => b.Work is { Down: false } && data.Buildings.TryGetValue(b.Kind, out var d) && d.IsHome);
        // a big home still short of its Mars materials is no answer to people without bunks now: a kit on hand is offered beside it
        if (up != null && livesHang && up.Work!.Materials.Any(x => !x.IsKit && x.HaveKg + x.CarriedKg + x.SourceKg < x.NeedKg)) up = null;
        if (up != null) return new Offer(null, null, $"{up.Name.ToLowerInvariant()} is being built");
        if (s.Buildings.FirstOrDefault(b => b.Work == null && b.Off && b.Beds > 0 && !SinksBattery(s, f, data, b.Kind)) is { } dark)
            return new Offer("switch:" + dark.Id, "Switch the " + dark.Name.ToLowerInvariant() + " back on", $"the {dark.Name.ToLowerInvariant()} stands shut down with {Plural(dark.Beds, "bunk")}");
        var home = KindOffer(s, data, st, data.Hints.HomeKinds);
        if (home == null) return new Offer(null, null, "no home kit is here, in the depot or on its way");
        if (home.Press == null) return home;
        string kind = home.Press.StartsWith("place:", StringComparison.Ordinal) ? home.Press[6..] : home.Press["depot:kit:".Length..];
        if (!SinksBattery(s, f, data, kind)) return home;
        string draws = string.Format(Inv, "a {0} takes {1:0.0} kW more every night and the battery {2}", KindWord(data, kind), s.HomeNightW.GetValueOrDefault(kind) / 1000,
            NightsShort(f, data) ? "already runs short" : "has no room for it");
        var power = PowerOffer(s, data, st);
        if (power.Press != null) return power with { Words = $"power first: {draws}; {power.Words}" };
        return livesHang ? home with { Words = $"{home.Words}, but {draws}; {power.Words}" } : new Offer(null, null, $"{draws}; {power.Words}");
    }

    /// <summary>The depot's home kit to put money by for: a crew ship on its way or parked will find too few bunks (what stands, is being raised,
    /// lies in kits or lands with a ship no later than it), and no drop with one is in the air. Null: nothing to save for.</summary>
    static DepotSnap? HomeToSaveFor(ColonySnapshot s, GameData data, Dictionary<string, StoreSnap> st)
    {
        if (s.Earth is not { } e) return null;
        double Beds(string kind) => data.Buildings.TryGetValue(kind, out var d) ? d.Parts.Where(p => p.Serves == "sleep").Sum(p => p.Get("seats", 0)) : 0;
        double free = e.BunksFree;
        foreach (var d in e.Drops) if (!d.Down && d.Item.StartsWith("kit:", StringComparison.Ordinal) && data.Hints.HomeKinds.Contains(d.Item[4..])) free += Beds(d.Item[4..]);
        foreach (var b in s.Buildings) if (b.Work is { Down: false }) free += Beds(b.Kind);
        foreach (var kind in data.Hints.HomeKinds) if (data.Buildings[kind].Cost.Local.Count == 0) free += KitsWaiting(s, data, st, kind) * Beds(kind);
        foreach (var ship in e.Ships.Where(x => x.State != ShipState.Down && x.LandSol - s.Sol <= data.Hints.HomeSavingSols).OrderBy(x => x.LandSol))
        {
            if (!ship.CargoDown) foreach (var c in ship.Cargo) if (c.Item.StartsWith("kit:", StringComparison.Ordinal) && data.Hints.HomeKinds.Contains(c.Item[4..])) free += c.Count * Beds(c.Item[4..]);
            free -= ship.Seats;
            if (free >= 0) continue;
            return data.Hints.HomeKinds.Where(k => data.Buildings[k].Cost.Local.Count == 0).Select(k => e.Depot.FirstOrDefault(d => d.Item == "kit:" + k && d.Left > 0)).FirstOrDefault(d => d != null);
        }
        return null;
    }

    /// <summary>A way to more of a stock: the first depot line that brings it, else words.</summary>
    static Offer StockOffer(ColonySnapshot s, string resource)
    {
        if (s.Earth is not { } e || e.Depot.FirstOrDefault(d => d.Resource == resource) is not { } line) return new Offer(null, null, "");
        if (DepotRefusal(e, line) is { } no) return new Offer(null, null, char.ToLowerInvariant(no[0]) + no[1..]);
        return new Offer("depot:" + line.Item, string.Format(Inv, "Buy {0} · {1:0} {2}", line.Label.ToLowerInvariant(), line.Price, e.Unit),
            string.Format(Inv, "a drop from the depot lands in {0:0.0} sols", e.DropSols));
    }

    /// <summary>More O₂ made or more CO₂ scrubbed: a home of theirs that was switched off, else hints.json air_kinds, as for power.</summary>
    static Offer AirOffer(ColonySnapshot s, GameData data, Dictionary<string, StoreSnap> st, string gas)
    {
        if (s.Buildings.FirstOrDefault(b => b.Off && b.Work == null && b.Parts.Any(p => (gas == "o2" ? p.Out : p.In).Any(x => x.Item1 == gas))) is { } dark)
            return new Offer("switch:" + dark.Id, "Switch the " + dark.Name.ToLowerInvariant() + " back on", $"the {dark.Name.ToLowerInvariant()} that is switched off {(gas == "o2" ? "makes O₂" : "scrubs CO₂")}");
        return (data.Hints.AirKinds.TryGetValue(gas, out var kinds) ? KindOffer(s, data, st, kinds) : null) ?? new Offer(null, null, "");
    }

    /// <summary>As loud as a death ahead is near (hints.json doom_*): never nothing.</summary>
    static Tone DoomTone(double sols, GameData data)
        => sols <= data.Hints.DoomCriticalWithinSols ? Tone.Critical : sols <= data.Hints.DoomWarningWithinSols ? Tone.Warning : Tone.Notice;

    /// <summary>The deaths ahead of the colony's own running down: how many, by when, the root of it first (short nights starve the workshop, the
    /// spares run out, the scrubber stops: the crew choke, but what killed them is power), the chain in the detail, and the button that answers it.</summary>
    static Need DoomNeed(ColonySnapshot s, ForecastSnapshot f, GameData data)
    {
        double sols = f.DeathSols ?? f.HorizonSols;
        var st = Stores(s);
        string SolOf(double at) => string.Format(Inv, "sol {0}", SolDay(s, f.StartSol + at));
        bool power = f.ShortNights >= data.Hints.PowerShortShare * f.NightsAhead;
        bool spares = f.BreakNoSpares && f.BreakSols is { } bk0 && bk0 <= sols;
        string end = f.DeathCause switch
        {
            DeathCause.Hypoxia => "the O₂ runs out", DeathCause.Co2 => "CO₂ builds up", DeathCause.Thirst => "the water runs out",
            DeathCause.Hunger => "the food runs out", DeathCause.Cold => "the homes freeze", DeathCause.Heat => "the homes overheat", _ => "",
        };
        string root = power ? "not enough power" : spares ? "no spares left" : end;
        var chain = new List<string>();
        if (power) chain.Add($"the battery runs out on {f.ShortNights} of the {f.NightsAhead} nights till then");
        if (spares) chain.Add($"no spares when the {f.BreakPart?.ToLowerInvariant()} breaks {SolOf(f.BreakSols!.Value)}");
        if ((power || spares) && end.Length > 0) chain.Add($"then {end}");
        var offer = power ? PowerOffer(s, data, st) : spares ? StockOffer(s, "spares")
            : f.DeathCause is DeathCause.Hypoxia or DeathCause.Co2 ? AirOffer(s, data, st, f.DeathCause == DeathCause.Hypoxia ? "o2" : "co2")
            : f.DeathCause == DeathCause.Hunger ? StockOffer(s, "food") : f.DeathCause == DeathCause.Thirst ? StockOffer(s, "water_clean") : new Offer(null, null, "");
        return offer.On(new Need($"{Plural(f.DeathsAhead, "death")} {DeathWhen(s, f)}{(root.Length > 0 ? ": " + root : "")}",
            string.Join(", ", chain), DoomTone(sols, data), "crew", null)) with { Doom = true };
    }
}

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

    static string KindWord(GameData data, string kind) => data.Buildings.TryGetValue(kind, out var d) ? Low(d.Name) : kind;
    /// <summary>What Earth sells for a kind, with its article: "an ice drill kit", "a solar cell pack".</summary>
    static string AKit(GameData data, string kind) => data.Buildings.TryGetValue(kind, out var d) ? A(d.KitName.ToLowerInvariant()) : "a kit";
    static string A(string word) => ("aeiou".Contains(word[0]) ? "an " : "a ") + word;

    /// <summary>Kits of a kind on hand nobody has placed yet: what is in the stores (pad and sites) less one per site still being raised.</summary>
    static int KitsWaiting(ColonySnapshot s, GameData data, Dictionary<string, StoreSnap> st, string kind)
    {
        if (!data.Buildings.TryGetValue(kind, out var d) || d.KitResource is not { } kr || !st.TryGetValue(kr, out var x)) return 0;
        int raising = 0;
        foreach (var b in s.Buildings) if (b.Work is { Down: false } && (b.Kind == kind || data.Buildings.TryGetValue(b.Kind, out var bd) && bd.KitResource == kr)) raising++;
        return Math.Max(0, (int)Math.Floor(x.Level / d.Cost.KitKg + 1e-6) - raising);
    }

    /// <summary>All it takes to raise one is here: its kit if it has one, its Mars materials if it takes any, its node open on the tech map.</summary>
    static bool CanRaise(ColonySnapshot s, GameData data, Dictionary<string, StoreSnap> st, string kind)
        => data.Buildings.TryGetValue(kind, out var d) && d.Buildable && s.Tech?.Locks.ContainsKey(kind) != true
            // Mars materials in the stores belong to the site being raised: one at a time
            && (d.Cost.KitKg <= 0 ? !s.Buildings.Any(b => b.Kind == kind && b.Work is { Down: false }) : KitsWaiting(s, data, st, kind) > 0)
            && d.Cost.Local.All(l => st.TryGetValue(l.Key, out var x) && x.Level >= l.Value);

    /// <summary>The best way to one of these kinds now: raise it from what is here, wait for the drop in the air, buy it, else say what it
    /// would take (its price, the ship that brings it). None at all: null.</summary>
    static Offer? KindOffer(ColonySnapshot s, GameData data, Dictionary<string, StoreSnap> st, IReadOnlyList<string> kinds)
    {
        foreach (var kind in kinds)
            if (CanRaise(s, data, st, kind) && !GroundFor(s, data.Buildings[kind].SitsOn))
            {
                var way = IceWay(s, data);   // it stands on ice nobody has proved yet: the way to that, never a button that does nothing
                return new Offer(way.Press, way.Press != null ? way.Verb : null, way.Why.Length > 0 ? way.Why.TrimEnd('.') : "the ice has to be found first");
            }
            else if (CanRaise(s, data, st, kind))
                return new Offer("place:" + kind, "Place " + KindWord(data, kind),
                    data.Buildings[kind].Cost.KitKg > 0 ? $"the {data.Buildings[kind].KitName.ToLowerInvariant()} is here" : $"the materials for a {KindWord(data, kind)} are here");
        if (s.Earth is not { } e) return null;
        var drop = e.Drops.FirstOrDefault(x => !x.Down && kinds.Contains(KitOf(x.Item)));
        if (drop != null) return new Offer(null, null, $"a drop with {AKit(data, KitOf(drop.Item))} lands {SolClock(s, drop.LandSol)}");
        // the depot sells whole kits: only of a kind whose Mars materials are here too (a core alone builds nothing)
        var lines = kinds.Where(k => s.Tech?.Locks.ContainsKey(k) != true && data.Buildings.TryGetValue(k, out var bd) && bd.Cost.Local.All(l => st.TryGetValue(l.Key, out var x) && x.Level >= l.Value))
            .Select(k => e.Depot.FirstOrDefault(d => d.Item == "kit:" + k && d.Left > 0)).Where(d => d != null).Select(d => d!).ToList();
        if (lines.FirstOrDefault(d => DepotRefusal(s, data, d) == null) is { } buy)
            return new Offer("depot:" + buy.Item, string.Format(Inv, "Buy {0} · {1}", buy.Label.ToLowerInvariant(), e.Money(buy.Price)),
                string.Format(Inv, "the depot sells one, {0:0.0} sols to the pad", e.DropSols));
        var words = new List<string>();
        if (lines.OrderBy(d => d.Price).FirstOrDefault() is { } dear)
            words.Add(dear.Price <= e.MsHeld ? $"the depot sells the {dear.Label.ToLowerInvariant()}, but Earth cannot hear an order now"
                : string.Format(Inv, "the depot sells the {0} for {1} (you have {2})", dear.Label.ToLowerInvariant(), e.Money(dear.Price), e.Money(e.MsHeld)));
        var ship = e.Ships.Where(x => x.State == ShipState.Flying && !x.CargoDown && x.Cargo.Any(c => kinds.Contains(KitOf(c.Item)))).OrderBy(x => x.LandSol).FirstOrDefault();
        if (ship != null)
            words.Add(string.Format(Inv, "the {0} brings {1} sol {2:0}", ship.Label.ToLowerInvariant(), AKit(data, KitOf(ship.Cargo.First(c => kinds.Contains(KitOf(c.Item))).Item)), ship.LandSol));
        return words.Count > 0 ? new Offer(null, null, string.Join("; ", words)) : null;

        static string KitOf(string item) => item.StartsWith("kit:", StringComparison.Ordinal) ? item[4..] : "";
    }

    /// <summary>More power: hints.json power_kinds first, then every other kind that feeds the site's net (a new reactor in data is found by
    /// itself), smallest kit last.</summary>
    static Offer PowerOffer(ColonySnapshot s, GameData data, Dictionary<string, StoreSnap> st)
    {
        var h = data.Hints;
        var big = LeadAtDepot(s, data, st, k => data.Buildings[k].IsPowerSource);
        var rest = data.Buildings.Values.Where(d => d.MakesPower && d.Buildable && !d.OwnGrid && !d.Pressurised && !h.PowerKinds.Contains(d.Id))
            .OrderByDescending(d => d.Cost.KitKg).ThenBy(d => d.Id, StringComparer.Ordinal).Select(d => d.Id);
        var kinds = h.PowerKinds.Concat(rest).ToList();
        if (!kinds.Any(k => CanRaise(s, data, st, k)) && CloseHome(s, null, data) is { } spare)   // before paying for more: a home nobody needs
            return new Offer(spare.Press, spare.Verb, spare.Title.ToLowerInvariant() + ". " + spare.Detail);
        // what is half built comes before what could be bought: another crate on the pad does not end a night
        if (!kinds.Any(k => CanRaise(s, data, st, k)) && PowerSite(s, data) is { } raising) return SiteHands(s, data, raising);
        // a reactor HALE-9 leads to is at the depot or near it: the money is for that, not for one more tile that does not carry the night
        if (big != null && s.Earth is { } e && !kinds.Any(k => CanRaise(s, data, st, k) || e.Drops.Any(x => !x.Down && x.Item == "kit:" + k)))
            return DepotRefusal(s, data, big) == null && s.Tech?.Locks.ContainsKey(big.Item[4..]) != true
                ? new Offer("depot:" + big.Item, string.Format(Inv, "Buy {0} · {1}", big.Label.ToLowerInvariant(), e.Money(big.Price)),
                    string.Format(Inv, "the depot sells one, {0:0.0} sols to the pad", e.DropSols))
                : e.MsHeld >= big.Price && big.Left == 0 ? new Offer(null, null, string.Format(Inv, "the money for the {0} is ready: the ship of sol {1:0} brings it to the depot", big.Label.ToLowerInvariant(), big.NextSol))
                : Saving(string.Format(Inv, "saving for the {0}: {1} of {2}", big.Label.ToLowerInvariant(), e.Money(e.MsHeld), e.Money(big.Price)), e.MsHeld < big.Price ? Earns(s) : null);

        // the way to get there sooner, when the lab stands idle: a paid experiment
        Offer Saving(string words, ExperimentSnap? x) => x == null ? new Offer(null, null, words)
            : new Offer("lab:exp:" + x.Id, EarnVerb(x), string.Format(Inv, "{0}; {1} in the lab pays {2:0}", words, x.Label, x.Points * s.Tech!.PointsToMs));
        return KindOffer(s, data, st, kinds)
            ?? new Offer(null, null, "no power source is to be had now: switch a building off or bump it down on its card");
    }

    /// <summary>The power source being raised here that has all it is made of, the one furthest along; null: none.</summary>
    static BuildingSnap? PowerSite(ColonySnapshot s, GameData data)
        => s.Buildings.Where(b => b.Work is { Down: false } w && !b.OwnGrid && b.FieldOf == null && data.Buildings.TryGetValue(b.Kind, out var d) && d.IsPowerSource && Supplied(w)).MaxBy(b => b.Work!.Done);

    /// <summary>What an unfinished power source waits for, and the button that sends the free hands to it ("crewto:SITE") while there are any.</summary>
    static Offer SiteHands(ColonySnapshot s, GameData data, BuildingSnap site)
    {
        var w = data.Hints.CauseWords["power"]; var at = site.Work!;
        Offer Say(string key, params (string, string)[] more) => new(null, null, Said(Said(w[key], more), ("kind", KindWord(data, site.Kind)), ("pct", Math.Floor(at.Done * 100).ToString("0", Inv))));
        if (at.Crew > 0) return Say(at.ToolsGotW < at.ToolsAskedW * 0.999 ? "site_dark" : "site_on");
        if (at.Ride && StormNow(s) is { OutsideHold: true } storm) return Say("site_storm", ("clear", SolClock(s, storm.EndSol)));
        if (s.Flare is { Active: true }) return Say("site_flare");
        if (Hands(s, site).Count == 0) return Say(s.Colonists.Any(c => c.Alive && c.JobFor == site.Id) ? "site_on" : "site_waits");
        return Say("site_waits") with { Press = "crewto:" + site.Id, Verb = Said(w["site_send"], ("kind", KindWord(data, site.Kind))) };
    }

    /// <summary>Who could go and work at a site this minute: awake, well, and on nothing the player gave them. As many as it has seats, less those already on it.</summary>
    public static IReadOnlyList<CrewMemberSnap> Hands(ColonySnapshot s, BuildingSnap site)
    {
        if (site.Work is not { Down: false, Ride: false } w) return Array.Empty<CrewMemberSnap>();
        int on = s.Colonists.Count(c => c.Alive && c.JobFor == site.Id);
        return s.Colonists.Where(c => c.Alive && !c.Child && !c.Sick && !c.HasOrder && c.JobFor != site.Id && c.Doing is not (CrewDoing.Sleeping or CrewDoing.Driving)).Take(Math.Max(0, w.Seats - on)).ToList();
    }

    /// <summary>What the player reads after sending them.</summary>
    public static string HandsToast(BuildingSnap site, IReadOnlyList<CrewMemberSnap> hands)
        => hands.Count == 0 ? $"Nobody is free for the {Low(site.Name)} now" : $"{And(hands.Select(c => FirstName(c.Name)).ToList())}: off to the {Low(site.Name)}";

    /// <summary>The experiment an idle lab could start now that pays best for its hours, or null. again: the one that can be done again and again (tech.json repeat) counts too.</summary>
    static ExperimentSnap? Earns(ColonySnapshot s, bool again = true) => s.Tech is { PointsToMs: > 0 } t
        ? t.Experiments.Where(x => x.Why == LabWhy.Ok && x.Points > 0 && (again || !x.Repeat)).OrderByDescending(x => x.Points / Math.Max(1, x.LabS)).FirstOrDefault() : null;

    static string EarnVerb(ExperimentSnap x) => string.Format(Inv, "Run the {0} in the lab ({1})", x.Label.ToLowerInvariant(), Hours(x.LabS));

    /// <summary>The home that costs most to heat of those whose people all fit in free bunks elsewhere, with room left for the next crew ship;
    /// null if none. Only a warm home counts as elsewhere. A ship further off than hints.json close_home_sols does not count: the home is open again by then (OpenHome).</summary>
    static BuildingSnap? SpareHome(ColonySnapshot s, GameData data)
    {
        if (s.Earth is not { } e) return null;
        int next = e.Ships.Where(x => x.State == ShipState.Parked || (x.State == ShipState.Flying && x.LandSol - s.Sol <= data.Hints.CloseHomeSols)).Sum(x => x.Seats);
        BuildingSnap? best = null; double w = 0;
        foreach (var b in s.Buildings)
            if (b.Work == null && !b.Off && b.Beds > 0 && b.Room is null or { Stage: RoomStage.InUse, BunksLacking: 0 } && data.Hints.HomeKinds.Contains(b.Kind) && !JustOpened(s, data, b) && !HoldsMore(s, data, b) && e.BunksFree - b.Beds >= next && AirWithout(s, data, b, next) && s.HomeNightW.GetValueOrDefault(b.Kind) is var x && x > w) { best = b; w = x; }
        return best;
    }

    /// <summary>It stands for less than hints.json close_home_new_sols: whoever built it had a reason (the log says when; a room opens a few sols after it is built).</summary>
    static bool JustOpened(ColonySnapshot s, GameData data, BuildingSnap b)
    {
        string name = data.Buildings[b.Kind].Name;
        for (int k = s.Log.Count - 1; k >= 0 && s.Sol - s.Log[k].Sol < data.Hints.CloseHomeNewSols; k--)
            if (s.Log[k].Kind == LogKind.Built && s.Log[k].What == name) return true;
        return false;
    }

    /// <summary>More than one room, standing or laid out, on its hatches: it is not the end of the line, something was built on past it.</summary>
    static bool HoldsMore(ColonySnapshot s, GameData data, BuildingSnap b)
    {
        var doors = Placement.Docks(data.Buildings[b.Kind], b.X, b.Y, b.RotDeg).ToList();
        int on = 0;
        foreach (var o in s.Buildings)
        {
            if (o.Id == b.Id || !data.Buildings.TryGetValue(o.Kind, out var d) || d.Fit != null || d.Upgrades != null && o.Work != null || d.Docks.Count == 0) continue;
            double reach = d.FootprintW + d.FootprintD + data.Buildings[b.Kind].FootprintW + data.Buildings[b.Kind].FootprintD;
            if (Math.Abs(o.X - b.X) + Math.Abs(o.Y - b.Y) > reach) continue;
            if (Placement.Docks(d, o.X, o.Y, o.RotDeg).Any(h => doors.Any(w => Math.Abs(w.X - h.X) < 0.3 && Math.Abs(w.Y - h.Y) < 0.3 && w.Nx * h.Nx + w.Ny * h.Ny < -0.9)) && ++on > 1) return true;
        }
        return false;
    }

    /// <summary>Do the other buildings make the O₂ and scrub the CO₂ of everyone here and of more people to come, with home b shut down (HALE-9's
    /// check: a home brings its own air plant, and a big buried one leans on the others')? With hints.json air_spare_share to spare.</summary>
    static bool AirWithout(ColonySnapshot s, GameData data, BuildingSnap without, int more)
    {
        double heads = (s.Crew.Alive + more) * (1 + data.Hints.AirSpareShare);
        return AirMadeKgS(s, "o2", without) >= AirNeedKgS(data, "o2", heads) && AirMadeKgS(s, "co2", without) >= AirNeedKgS(data, "co2", heads);
    }

    /// <summary>What so many people breathe in (o2) or out (co2), or drink and pass on (water_dirty), kg a second (crew.json).</summary>
    static double AirNeedKgS(GameData data, string gas, double heads) => heads * (gas == Dirty ? data.Crew.Need("water_kg_d") + data.Crew.Need("metabolic_water_kg_d") : data.Crew.Need(gas + "_kg_d")) / 86400;

    /// <summary>What the machines that stand and are switched on make (o2), scrub (co2) or clean (water_dirty) flat out, kg a second. Bottled O₂ counts only from
    /// machines that run round the clock by themselves: not from the smelter's or the polymer plant's shifts, nor from crops, which follow the sun.</summary>
    static double AirMadeKgS(ColonySnapshot s, string gas, BuildingSnap? without = null)
    {
        double kgS = 0;
        foreach (var b in s.Buildings) if (b != without && !b.Off && b.Work == null && b.Room is not { Stage: RoomStage.Leaving or RoomStage.Pumping or RoomStage.Closed }) kgS += AirOf(b, gas);
        return kgS;
    }

    /// <summary>One building's share of it.</summary>
    static double AirOf(BuildingSnap b, string gas)
    {
        double kgS = 0;
        foreach (var p in b.Parts)
        {
            if (gas != "o2") { foreach (var x in p.In) if (x.Item1 == gas) kgS += x.Item2; continue; }
            if (p.In.Any(x => x.Item1 == "o2_bottled")) continue;   // a feed only hands on what is made elsewhere
            bool roundTheClock = (!p.Operated || b.Rounds != null) && !p.Out.Any(x => x.Item1 == "food");
            foreach (var x in p.Out) if (x.Item1 == "o2" || (roundTheClock && x.Item1 == "o2_bottled")) kgS += x.Item2;
        }
        return kgS;
    }

    /// <summary>The same, of a kind not built yet (a home's kit), from its data.</summary>
    static double AirOf(BuildingDef d, string gas)
    {
        double kgS = 0;
        foreach (var p in d.Parts)
        {
            if (p.Type != PartType.Converter) continue;
            if (gas != "o2") { foreach (var x in p.In) if (x.Resource == gas) kgS += x.PerSecond; }
            else kgS += p.Get("o2_kg_d", 0) / 86400 + p.Get("o2_kg_h", 0) / 3600;
        }
        return kgS;
    }

    /// <summary>The machines against the heads, no forecast: does what stands make the O₂, scrub the CO₂ and clean the dirty water of everyone here and of
    /// each crew ship within hints.json air_lead_sols, with air_spare_share to spare? The first sol it does not, with the offer that
    /// answers it and the depot line to put money by for (DeckNeeds.cs). Air slips over tens of sols while the tanks and rooms hold
    /// it: a forecast sees that late, and the short one of a big colony never. A home in crates counts for a ship that finds too few bunks: nobody
    /// lands before theirs stand, and its racks come with them. Water the crew only wash with is a comfort: it is saved for as one. Null: enough.</summary>
    static (Need Row, Want? Save, double InSols)? MachineAhead(ColonySnapshot s, GameData data, Dictionary<string, StoreSnap> st, string gas)
    {
        if (s.Crew.Alive == 0) return null;
        var h = data.Hints;
        bool water = gas == Dirty;
        double washKgS = water ? WashKgS(s, data) : 0;
        double Need(double n) => AirNeedKgS(data, gas, n) + n * washKgS;
        var ships = s.Earth?.Ships.Where(x => x.State != ShipState.Down && x.Seats > 0 && x.LandSol - s.Sol <= h.AirLeadSols).OrderBy(x => x.LandSol).ToList() ?? new List<ShipSnap>();
        // a baby due this soon breathes like a crew ship of one, with nothing aboard
        ships.AddRange(s.Colonists.Where(c => c.Alive && c.DueSol - s.Sol <= h.AirLeadSols).Select(c => new ShipSnap(-1, c.Name, 0, ShipState.Flying, c.DueSol, -1, 0, 1, Array.Empty<CargoLineSnap>(), 0, 0, "")));
        ships.Sort((a, b) => a.LandSol.CompareTo(b.LandSol));
        double made = AirMadeKgS(s, gas), coming = 0;
        string raising = "";
        foreach (var b in s.Buildings)   // a site has no parts yet: what it will do is in its data
            if (b.Work is { Down: false } && data.Buildings.TryGetValue(b.Kind, out var rd) && AirOf(rd, gas) is > 0 and var w) { coming += w; raising = Low(b.Name); }
        // what stands switched off or closed up can run again long before a ship that is far off: asked for within close_home_sols of it, as the
        // closing was (else he says "shut it down" and "switch it back on" by turns)
        double idle = s.Buildings.Where(b => b.Work == null && (b.Off || b.Room is { Stage: RoomStage.Leaving or RoomStage.Pumping or RoomStage.Closed, Then: ComingApart.No })).Sum(b => AirOf(b, gas));
        int heads = s.Crew.Alive; double inSols = 0;
        bool Short(double m, int n) => m < Need(n * (1 + h.AirSpareShare));
        if (!Short(made + coming, heads))
        {
            double crated = 0; int seats = 0;   // homes still in crates: raised only if the bunks that stand do not do
            foreach (var kind in h.HomeKinds)
                if (data.Buildings[kind] is { Cost.Local.Count: 0 } hd)
                    crated += AirOf(hd, gas) * (KitsWaiting(s, data, st, kind) + (s.Earth?.Drops.Count(x => !x.Down && x.Item == "kit:" + kind) ?? 0));
            int k = 0;
            for (; k < ships.Count; k++)
            {
                heads += ships[k].Seats; seats += ships[k].Seats;
                if (!ships[k].CargoDown) foreach (var c in ships[k].Cargo) if (h.HomeKinds.FirstOrDefault(x => c.Item == "kit:" + x) is { } hk) crated += AirOf(data.Buildings[hk], gas) * c.Count;
                if (crated > 0 && s.Earth!.BunksFree < seats) { coming += crated; crated = 0; }
                if (Short(made + coming + (ships[k].LandSol - s.Sol > h.CloseHomeSols ? idle : 0), heads)) break;
            }
            if (k == ships.Count) return null;
            inSols = Math.Max(0, ships[k].LandSol - s.Sol);
        }
        double need = Need(heads);
        bool really = made + coming < need;   // past what they can do flat out, not just into the margin
        var offer = AirOffer(s, data, st, gas);
        string from = inSols > 0 ? string.Format(Inv, " from sol {0}", SolDay(s, s.Sol + inSols)) : "", with = raising.Length > 0 ? $" with the {raising} being built" : "";
        // the drinking water alone, without a wash: past it the dirty tank spills
        bool life = !water || made + coming < AirNeedKgS(data, gas, heads);
        var row = water
            ? new Need(string.Format(Inv, "Water recycling {0} for {1} crew{2}", really ? "short" : "just enough", heads, from),
                string.Format(Inv, "{0} kg of dirty water a sol{1}, the recyclers clean {2:0}{3}. When they fall behind, {4}", Math.Round(need * s.SolS),
                    washKgS > 0 ? string.Format(Inv, " ({0:0} of it from washing)", heads * washKgS * s.SolS) : "", (made + coming) * s.SolS, with, life ? "the tank spills and the water is lost" : "nobody gets to wash"),
                really && life && inSols <= h.AirLeadSols / 4 ? Tone.Warning : Tone.Notice, "water", null)
            : new Need(string.Format(Inv, "{0} {1} for {2} crew{3}", gas == "o2" ? "O₂" : "CO₂", gas == "o2" ? (really ? "short" : "just enough") : (really ? "scrubbing short" : "scrubbing just enough"), heads, from),
                string.Format(Inv, "they breathe {0} {1:0.0} kg a sol, the machines {2} {3:0.0} flat out{4}", gas == "o2" ? "in" : "out", need * s.SolS, gas == "o2" ? "make" : "scrub",
                    (made + coming) * s.SolS, with), really && inSols <= h.AirLeadSols / 4 ? Tone.Warning : Tone.Notice, gas, null) { Of = "air" };
        // not here and not on its way down: the line to put money by for
        var line = offer.Press?.StartsWith("depot:", StringComparison.Ordinal) != false && s.Earth is { } e && !e.Drops.Any(x => !x.Down && h.AirKinds[gas].Any(k => x.Item == "kit:" + k))
            ? h.AirKinds[gas].Select(k => e.Depot.FirstOrDefault(d => d.Item == "kit:" + k && d.Left > 0)).FirstOrDefault(d => d != null) : null;
        return (offer.On(row), line != null ? new Want(!life ? "comfort" : water ? "water" : "air", line, s.Sol) : null, inSols);
    }

    const string Dirty = "water_dirty";

    /// <summary>What one person's washing sends to the dirty tank, kg a second: their washes a sol (hints.json washes_per_sol) at the wash station that
    /// stands or is being raised. None without one.</summary>
    static double WashKgS(ColonySnapshot s, GameData data)
    {
        foreach (var b in s.Buildings)
        {
            if (b.Off || b.Work is { Down: true } || !data.Buildings.TryGetValue(b.Kind, out var d) || d.Parts.FirstOrDefault(p => p.Serves == "wash") is not { } place) continue;
            double kgS = d.Parts.Where(p => p.Type == PartType.Converter).SelectMany(p => p.Out).Where(o => o.Resource == Dirty).Sum(o => o.PerSecond);
            return kgS / place.Get("seats", 1) * place.Get("session_h", 0) * 3600 * data.Hints.WashesPerSol / s.SolS;
        }
        return 0;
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
        // a big home still short of its Mars materials is no answer to people without bunks now: a kit on hand is offered beside it
        var up = s.Buildings.FirstOrDefault(b => SureHome(b, data)) ?? (livesHang ? null : s.Buildings.FirstOrDefault(b => b.Work is { Down: false } && data.Buildings.TryGetValue(b.Kind, out var d) && d.IsHome));
        if (up != null) return new Offer(null, null, $"{Low(up.Name)} is being built");
        if (s.Buildings.FirstOrDefault(b => IsFilling(b) && b.Beds > 0) is { } filling) return new Offer(null, null, $"the {Low(filling.Name)} stands, and opens once it is full of air");
        if (ClosedHomes(s).FirstOrDefault() is { } closed) return new Offer("room:" + closed.Id, "Open up the " + Low(closed.Name), $"the {Low(closed.Name)} is closed up with {Plural(closed.Beds, "bunk")}");
        if (s.Buildings.FirstOrDefault(b => b.Work == null && b.Off && b.Beds > 0 && !SinksBattery(s, f, data, b.Kind)) is { } dark)
            return new Offer("switch:" + dark.Id, "Switch the " + Low(dark.Name) + " back on", $"the {Low(dark.Name)} stands shut down with {Plural(dark.Beds, "bunk")}");
        var home = KindOffer(s, data, st, data.Hints.HomeKinds);
        if (home == null) return new Offer(null, null, "no home kit is here, in the depot or on its way");
        // no money for a second one: a ship lands with a home no later than the crew that need it
        if (home.Press?.StartsWith("place:", StringComparison.Ordinal) != true && !s.Earth!.Drops.Any(x => !x.Down && data.Hints.HomeKinds.Any(k => x.Item == "kit:" + k)) && !(BunksWanted(s, data, st) is { Line: not null } w && w.BySol <= s.Sol)
            && s.Earth.Ships.Where(x => x.State == ShipState.Flying && !x.CargoDown).OrderBy(x => x.LandSol).Select(x => (Ship: x, Kind: data.Hints.HomeKinds.FirstOrDefault(k => x.Cargo.Any(c => c.Item == "kit:" + k)))).FirstOrDefault(x => x.Kind != null) is { Kind: { } hk } by)
            return new Offer(null, null, string.Format(Inv, "the {0} brings {1} sol {2:0}: raise it then", by.Ship.Label.ToLowerInvariant(), AKit(data, hk), by.Ship.LandSol));
        if (home.Press == null) return home;
        string kind = home.Press.StartsWith("place:", StringComparison.Ordinal) ? home.Press[6..] : home.Press["depot:kit:".Length..];
        if (!SinksBattery(s, f, data, kind)) return home;
        string draws = string.Format(Inv, "a {0} takes {1:0.0} kW more every night and the battery {2}", KindWord(data, kind), s.HomeNightW.GetValueOrDefault(kind) / 1000,
            NightsShort(f, data) ? "already runs short" : "has no room for it");
        var power = PowerOffer(s, data, st);
        if (power.Press is { } pw && !pw.StartsWith("lab:", StringComparison.Ordinal)) return power with { Words = $"power first: {draws}; {power.Words}" };
        return livesHang ? home with { Words = $"{home.Words}, but {draws}; {power.Words}" } : new Offer(null, null, $"{draws}; {power.Words}");
    }

    /// <summary>A way to more of a stock: the first depot line that brings it, else words.</summary>
    static Offer StockOffer(ColonySnapshot s, GameData data, string resource)
    {
        if (s.Earth is not { } e || e.Depot.FirstOrDefault(d => d.Resource == resource) is not { } line) return new Offer(null, null, "");
        if (DepotRefusal(s, data, line) is { } no) return new Offer(null, null, char.ToLowerInvariant(no[0]) + no[1..]);
        return new Offer("depot:" + line.Item, string.Format(Inv, "Buy {0} · {1}", line.Label.ToLowerInvariant(), e.Money(line.Price)),
            string.Format(Inv, "a drop from the depot lands in {0:0.0} sols", e.DropSols));
    }

    /// <summary>More food or clean water: the first of hints.json stock_kinds that none stands of yet, then the depot's crate of it, else what is on its way.
    /// While there is time (over half of stock_lead_sols) nothing smaller is bought out of the money for the one that answers it for good.</summary>
    static Offer SupplyOffer(ColonySnapshot s, ForecastSnapshot? f, GameData data, Dictionary<string, StoreSnap> st, string resource)
    {
        var crate = StockOffer(s, data, resource);
        if (!data.Hints.StockKinds.TryGetValue(resource, out var kinds)) return crate;
        var none = kinds.Where(k => !s.Buildings.Any(b => b.Kind == k && b.Work is not { Down: true })).ToList();
        var plant = none.Count > 0 ? KindOffer(s, data, st, none) : null;
        if (plant?.Press?.StartsWith("place:", StringComparison.Ordinal) == true) return plant;
        if (StockWant(s, f, data, st, resource)?.Line is { } line && line.Price > s.Earth!.MsHeld && StockOutSols(s, f, data, resource).Sols > data.Hints.StockLeadSols / 2)
            return new Offer(null, null, string.Format(Inv, "saving for the {0}: {1} of {2}", line.Label.ToLowerInvariant(), s.Earth.Money(s.Earth.MsHeld), s.Earth.Money(line.Price)));
        if (plant?.Press != null) return plant;
        if (crate.Press != null) return crate;
        if (s.Buildings.FirstOrDefault(b => b.Work is { Down: false } && kinds.Contains(b.Kind)) is { } up) return new Offer(null, null, $"the {Low(up.Name)} is being built");
        return plant ?? crate;
    }

    /// <summary>More O₂ made, more CO₂ scrubbed or more water cleaned: a home of theirs that was switched off, else hints.json air_kinds, as for power.</summary>
    static Offer AirOffer(ColonySnapshot s, GameData data, Dictionary<string, StoreSnap> st, string gas)
    {
        if (s.Buildings.FirstOrDefault(b => b.Off && b.Work == null && b.Parts.Any(p => (gas == "o2" ? p.Out : p.In).Any(x => x.Item1 == gas))) is { } dark)
            return new Offer("switch:" + dark.Id, "Switch the " + Low(dark.Name) + " back on", $"the {Low(dark.Name)} that is switched off {(gas == "o2" ? "makes O₂" : gas == Dirty ? "cleans water" : "scrubs CO₂")}");
        return (data.Hints.AirKinds.TryGetValue(gas, out var kinds) ? KindOffer(s, data, st, kinds) : null)
            ?? new Offer(null, null, gas == "o2" ? "no O₂ maker is to be had now" : gas == Dirty ? "no water recycler is to be had now" : "no CO₂ scrubber is to be had now");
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
        string end = f.DeathCause switch
        {
            DeathCause.Hypoxia => "the O₂ runs out", DeathCause.Co2 => "CO₂ builds up", DeathCause.Thirst => "the water runs out",
            DeathCause.Hunger => "the food runs out", DeathCause.Cold => "the homes freeze", DeathCause.Heat => "the homes overheat", DeathCause.Exhaustion => "somebody is worked to death", _ => "",
        };
        // the machines cannot make the air these people breathe even flat out: no power source answers that
        string? gas = f.DeathCause == DeathCause.Hypoxia ? "o2" : f.DeathCause == DeathCause.Co2 ? "co2" : null;
        int heads = s.Crew.Alive + (s.Earth?.Ships.Where(x => x.State != ShipState.Down && x.LandSol <= f.StartSol + sols).Sum(x => x.Seats) ?? 0);
        double need = gas != null ? AirNeedKgS(data, gas, heads) : 0, made = gas != null ? AirMadeKgS(s, gas) : 0;
        bool air = gas != null && made < need;
        bool spares = !air && f.BreakNoSpares && f.BreakSols is { } bk0 && bk0 <= sols;   // machines too few for the heads: mending them changes nothing
        string root = air ? (gas == "o2" ? "not enough O₂ made" : "not enough CO₂ scrubbed") : power ? "not enough power" : spares ? "no spares left" : end;
        var chain = new List<string>();
        if (air) chain.Add(string.Format(Inv, "{0} breathe {1} {2:0.0} kg a sol, the machines {3} {4:0.0} flat out", Plural(heads, "colonist"), gas == "o2" ? "in" : "out",
            need * s.SolS, gas == "o2" ? "make" : "scrub", made * s.SolS));
        if (power) chain.Add(f.NightsAhead <= 1 ? "the battery runs out tonight" : $"the battery runs out on {f.ShortNights} of the {f.NightsAhead} nights till then");
        if (spares) chain.Add($"no spares when the {f.BreakPart?.ToLowerInvariant()} breaks {SolOf(f.BreakSols!.Value)}");
        if ((air || power || spares) && end.Length > 0) chain.Add($"then {end}");
        // the cold or the heat: which room it is, and why (the words of the people rows, DeckWho.cs)
        VolumeSnap? room = null;
        if (f.DeathCause is DeathCause.Cold or DeathCause.Heat && s.Volumes.Where(v => s.Colonists.Any(c => c.Alive && c.HomeId == v.BuildingId)).ToList() is { Count: > 0 } slept)
        {
            bool cold = f.DeathCause == DeathCause.Cold;
            room = cold ? slept.MinBy(v => v.TempK)! : slept.MaxBy(v => v.TempK)!;
            var pw = data.Hale.People;
            chain.Insert(0, Said(pw[cold ? "room_cold" : "room_hot"], ("temp", Celsius(room.TempK)), ("place", Low(room.Name))) + (cold ? Heater(s, room, pw) : ""));
        }
        var offer = air ? AirOffer(s, data, st, gas!) : power ? PowerOffer(s, data, st) : spares ? StockOffer(s, data, "spares")
            : f.DeathCause is DeathCause.Hypoxia or DeathCause.Co2 ? AirOffer(s, data, st, f.DeathCause == DeathCause.Hypoxia ? "o2" : "co2")
            : f.DeathCause == DeathCause.Hunger ? SupplyOffer(s, f, data, st, "food") : f.DeathCause == DeathCause.Thirst ? SupplyOffer(s, f, data, st, "water_clean") : new Offer(null, null, "");
        // far off it is a job with a date, not a body count: the player is doing what they were told, and there is time (hints.json doom_far)
        var far = data.Hints.DoomFar;
        string job = air ? gas! : power ? "power" : spares ? "spares" : f.DeathCause switch
        {
            DeathCause.Hypoxia => "o2", DeathCause.Co2 => "co2", DeathCause.Thirst => "water", DeathCause.Hunger => "food", DeathCause.Cold => "cold", DeathCause.Heat => "heat", _ => "other",
        };
        var row = sols > data.Hints.DoomWarningWithinSols
            ? new Need(Said(far[job], ("n", heads.ToString(Inv)), ("sol", SolDay(s, f.StartSol + sols).ToString(Inv))), end.Length > 0 ? Said(far["then"], ("end", end)) : string.Join(", ", chain), Tone.Notice, "crew", null)
            : new Need($"{(f.DeathsAhead == 1 ? "1 death" : "First death")} {DeathWhen(s, f)}{(root.Length > 0 ? ": " + root : "")}", string.Join(", ", chain), DoomTone(sols, data), "crew", null);
        return offer.On(row with { BuildingId = room?.BuildingId }) with { Doom = true, Left = sols, Of = air ? "air" : power ? "power" : spares ? "spares" : null };
    }
}

using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>Earth in the console: the Goals tab (what Earth pays for), the Earth tab's manifest and fleet, a ship's card, and what needs you
/// from Earth (a ship parked in orbit, a seat Earth holds). Every number is read from the snapshot's Earth and the forecast.</summary>
public static partial class Deck
{
    /// <summary>The Goals key at the right end of the tabs: how many are met. The money has its own display in the top strip.</summary>
    public static string GoalsLine(ColonySnapshot s) => s.Earth is { } e
        ? string.Format(Inv, "Goals {0} of {1}", e.Goals.Count(g => g.State == GoalState.Met), e.Goals.Count)
        : "Goals · none";

    /// <summary>The top strip's money: what there is to spend; its hover: the next ship down and the next to leave, and the goal that pays next.</summary>
    static StripCell? MoneyCell(ColonySnapshot s, GameData data, string? goal)
    {
        if (s.Earth is not { } e) return null;
        string In(double sol) => sol - s.Sol < 0.05 ? "now" : $"in {Sols(sol - s.Sol)}";
        var tip = new List<DeckRow>();
        if (e.Ships.Where(x => x.State == ShipState.Flying && !x.CargoDown).MinBy(x => x.LandSol) is { } ship)
            tip.Add(new DeckRow($"{ship.Label} lands", In(ship.LandSol)));
        tip.Add(new DeckRow("The next ship leaves Earth", e.LaunchHeld ? "held: one waits in orbit" : In(e.LaunchSol), e.LaunchHeld ? Tone.Warning : Tone.Calm));
        if ((e.Goals.FirstOrDefault(g => g.Id == goal && g.State == GoalState.Open) ?? e.Goals.FirstOrDefault(g => g.State == GoalState.Open)) is { } next)
        {
            tip.Add(new DeckRow($"Next to pay: {next.Label}", "+" + e.Money(next.Pays), Tone.Good));
            tip.Add(new DeckRow("So far", GoalMeasure(next, data)));
        }
        return new StripCell("money", "MONEY", e.Money(e.MsHeld), "", tip) { Note = new DeckRow("Goals pay it in. Click: what Earth sells and sends", "") };
    }

    /// <summary>The Goals tab: the one that counts now on top, with its bar and what it waits for (the same one as HALE-9's card), then the ones after
    /// it, quieter, in Earth's order; the met ones, and the account. goals: every open goal as it stands (Voice.Goals); now: the card's (OneCard.GoalId).</summary>
    public static IReadOnlyList<DeckColumn> Goals(ColonySnapshot s, GameData data, IReadOnlyList<GoalNow> goals, string? now)
    {
        if (s.Earth is not { } e) return new[] { new DeckColumn("EARTH'S GOALS", Array.Empty<DeckRow>()) };
        const int shown = 9;
        string Pays(GoalSnap g) => "+" + e.Money(g.Pays);
        string Tip(GoalSnap g) => $"{GoalMeasure(g, data)}. Earth pays {e.Money(g.Pays)} once. {data.Hale.Goals.GetValueOrDefault(g.Id, "")}".TrimEnd();
        var cur = goals.FirstOrDefault(g => g.Goal.Id == now) ?? goals.FirstOrDefault();
        var first = new List<DeckRow>();
        if (cur != null)
        {
            first.Add(new DeckRow(cur.Goal.Label, Pays(cur.Goal), Tone.Good, Tip(cur.Goal), cur.BuildingId) { Bar = GoalShare(cur.Goal, data) });
            first.Add(new DeckRow(GoalMeasure(cur.Goal, data), cur.Step == GoalStep.Going ? data.Hale.Card["going"].ToLowerInvariant() : "", Tone.Calm, cur.Why));
        }
        else if (e.Goals.FirstOrDefault(g => g.State == GoalState.Open) is { } next) first.Add(new DeckRow(next.Label, Pays(next), Tone.Calm, Tip(next)));   // the steps of the opening have the card: Earth still pays for its own list
        else first.Add(new DeckRow("All of them met", ""));
        var after = goals.Where(g => g != cur).ToList();
        var open = after.Take(shown).Select(g => new DeckRow(g.Goal.Label, Pays(g.Goal), Tone.Calm, Tip(g.Goal) + (g.Why.Length > 0 ? "\n" + g.Why : ""), g.BuildingId)).ToList();
        if (after.Count > shown) open.Add(new DeckRow($"{after.Count - shown} more after these", "", Tone.Calm, string.Join("\n", after.Skip(shown).Select(g => $"{g.Goal.Label}: {Pays(g.Goal)}"))));
        var closed = e.Goals.Where(g => g.State != GoalState.Open).OrderByDescending(g => g.Sol).ToList();
        int met = closed.Count(g => g.State == GoalState.Met);
        const int lately = 4;
        var done = closed.Take(lately)
            .Select(g => g.State == GoalState.Met
                ? new DeckRow(g.Label, Pays(g), Tone.Calm, string.Format(Inv, "Met sol {0:0}: Earth paid {1}", g.Sol, e.Money(g.Pays)))
                : new DeckRow(g.Label, "missed", Tone.Notice, string.Format(Inv, "Missed sol {0:0}: someone died before it", g.Sol))).ToList();
        if (closed.Count > lately) done.Add(new DeckRow($"and {closed.Count - lately} before", "", Tone.Calm, string.Join("\n", closed.Skip(lately).Take(20).Select(g => g.Label))));
        if (done.Count == 0) done.Add(new DeckRow("None yet", ""));
        var account = new List<DeckRow>
        {
            new("To spend", e.Money(e.MsHeld), Tone.Calm, "Mission Support: Earth's goodwill as money. Goals pay it in, the Earth tab spends it"),
            new("Earned", e.Money(s.Ledger.MsEarned)),
            new("Spent", e.Money(s.Ledger.MsSpent)),
            new("Next ship leaves", InSols("in {0:0} sols", Math.Max(0, e.LaunchSol - s.Sol)),
                e.LaunchHeld ? Tone.Warning : Tone.Calm, e.LaunchHeld ? "A ship waits in orbit: Earth launches nothing at this window" : "What you put on it in the Earth tab (L) goes with it"),
        };
        var cols = new List<DeckColumn>
        {
            new("NOW", first),
            new("THEN", open),
            new($"MET: {met} OF {e.Goals.Count}", done),
            new("MISSION SUPPORT", account),
        };
        if (Places(s) is { } places) cols.Insert(2, places);
        return cols;
    }

    /// <summary>The goal met most lately, if it was met within the last few hours (earth.json goal_news_sols): HALE-9 says it.</summary>
    public static GoalSnap? GoalNews(ColonySnapshot s, double newsSols) => s.Earth?.Goals
        .Where(g => g.State == GoalState.Met && s.Sol - g.Sol < newsSols).OrderByDescending(g => g.Sol).FirstOrDefault();

    /// <summary>The words when a goal pays (the log, and a toast while the card has trouble to speak of).</summary>
    public static string GoalPaid(ColonySnapshot s, GoalSnap g)
        => $"Goal met: {g.Label}. Earth pays +{s.Earth!.Money(g.Pays)}, {s.Earth.Money(s.Earth.MsHeld)} to spend";

    /// <summary>The Earth tab's right side: the next window's manifest with Earth's word on its seats, and the fleet.</summary>

    public static IReadOnlyList<DeckColumn> Manifest(ColonySnapshot s, ForecastSnapshot? f, GameData data)
    {
        if (s.Earth is not { } e) return Array.Empty<DeckColumn>();
        var man = new List<DeckRow>();
        foreach (var l in e.Manifest)
            man.Add(new DeckRow($"{l.Count} × {l.Label}", e.Money(l.Count * l.Price), Tone.Calm,
                l.Seat ? "Crew seats: permanent colonists, born at the lander, who walk to the base" : string.Format(Inv, "{0:0} kg, crated on the pad when its ship lands", l.Count * l.Kg)));
        if (e.ManifestSeats > 0)
        {
            // Earth's word, the forecast's newest (the launch takes a fresh one)
            bool? ok = f?.SeatsFor == e.ManifestSeats ? f.SeatsOk : null;
            string why = f?.SeatsFor == e.ManifestSeats ? f.SeatsWhy : "Earth is checking: a copy of the colony with them landed now, run ahead";
            man.Insert(0, new DeckRow(Cap(why), "", ok == false ? Tone.Warning : ok == true ? Tone.Good : Tone.Calm,
                "Earth books a seat only if the colony could house and feed them now: built bunks, O₂ and CO₂ rated for everyone, and a forecast with them here that runs out of nothing"));
        }
        if (e.Manifest.Count == 0) man.Add(new DeckRow("Nothing on it yet: click to add", "", Tone.Calm));
        if (e.Note.Length > 0) man.Add(new DeckRow(e.Note, "", Tone.Calm, e.Note));
        var fleet = new List<DeckRow>();
        foreach (var sh in e.Ships.Where(x => x.State != ShipState.Down).OrderBy(x => x.LandSol))
            fleet.Add(ShipRow(sh));
        foreach (var sh in e.Ships.Where(x => x.State == ShipState.Down).OrderByDescending(x => x.LandSol).Take(2))
            fleet.Add(ShipRow(sh));
        return new[]
        {
            new DeckColumn(e.Money(e.MsHeld) + " TO SPEND", LinkLine(s).Concat(DepotRows(s, e, data)).Concat(man.Prepend(
                new DeckRow("Next ship", string.Format(Inv, "leaves sol {0:0}", e.LaunchSol), Tone.Calm,
                    "The next launch window: lines on it fly then and land months later on the split fleet"))).ToList()) { Key = "spend" },
            new DeckColumn("THE FLEET", fleet),
        };
    }

    /// <summary>The depot column: the capsules on their way (when each lands), the ones just down, what the depot still holds, the last buy's words.</summary>
    static List<DeckRow> DepotRows(ColonySnapshot s, EarthSnap e, GameData data)
    {
        var rows = new List<DeckRow>();
        foreach (var d in e.Drops.Where(x => !x.Down).OrderBy(x => x.LandSol))
            if (d.BackUntilSol >= 0 && !e.CutOff) rows.Add(new DeckRow($"{d.Label}, lands {SolClock(s, d.LandSol)}", "", Tone.Good) { Keys = new[] { new RowKey("back:" + d.Item, data.Earth.Capsule["back"], "Until " + SolClock(s, d.BackUntilSol)) } });
            else rows.Add(new DeckRow($"Capsule: {d.Label}", "lands " + SolClock(s, d.LandSol), Tone.Good,
                string.Format(Inv, "Dropped from the depot: it comes down beside the cargo pad {0}, in {1:0.0} sols, and its crates go on the pad", SolClock(s, d.LandSol), Math.Max(0, d.LandSol - s.Sol))));
        foreach (var d in e.Drops.Where(x => x.Down && s.Sol - x.LandSol < 1).OrderByDescending(x => x.LandSol))
            rows.Add(new DeckRow($"Capsule down: {d.Label}", SolClock(s, d.LandSol), Tone.Calm, "Its crates are on the cargo pad"));
        int left = e.Depot.Sum(d => d.Left);
        double next = e.Depot.Where(d => d.NextSol >= 0).Select(d => d.NextSol).DefaultIfEmpty(-1).Min();
        rows.Add(new DeckRow("Orbital depot", $"{Plural(left, "drop")} left", left == 0 ? Tone.Notice : Tone.Calm,
            string.Format(Inv, "Earth parked it in orbit before sol 0. A drop lands on the cargo pad {0:0.0} sols after you buy it. {1}", e.DropSols,
                next >= 0 ? string.Format(Inv, "Ships top it up as they come: the next sol {0:0}, with {1}", next, string.Join(", ", e.Depot.Where(d => d.NextSol == next).Select(d => $"{d.NextCount}× {Low(d.Label)}"))) : "No ship on its way brings it more")));
        return rows;

    }

    /// <summary>The next capsule of this line that is bought and not down yet, or null.</summary>
    public static DropSnap? OnItsWay(EarthSnap? e, string item) => e?.Drops.Where(d => !d.Down && d.Item == item).MinBy(d => d.LandSol);

    /// <summary>When a capsule lands: "today 14:20", "sol 27".</summary>
    public static string LandsAt(ColonySnapshot s, DropSnap d)
        => SolDay(s, d.LandSol) == SolDay(s, s.Sol) ? "today " + SolClock(s, d.LandSol) : string.Format(Inv, "sol {0}", SolDay(s, d.LandSol));

    /// <summary>What a depot line with nothing left says in place of its price.</summary>
    public static string DepotGone(ColonySnapshot s, DepotSnap d)
        => d.Left > 0 ? "" : OnItsWay(s.Earth, d.Item) is { } c ? "bought, lands " + LandsAt(s, c) : d.NextSol >= 0 ? string.Format(Inv, "back on sol {0}", SolDay(s, d.NextSol)) : "sold out";

    /// <summary>A depot chip's hover: what one drop carries, its price, how long it takes, what is left.</summary>
    public static string DepotTip(EarthSnap e, DepotSnap d) => string.Format(Inv,
        "{0}: {1}{2} a drop, on the cargo pad {3:0.0} sols after you buy it. The depot holds {4}{5}.{6}",
        d.Label, d.Kg > 0 ? string.Format(Inv, "{0:0} kg, ", d.Kg) : "", e.Money(d.Price), e.DropSols, d.Left,
        d.NextSol >= 0 ? string.Format(Inv, "; {0} more with the ship of sol {1:0}", d.NextCount, d.NextSol) : "", d.Left > 0 ? "\nClick buys one now. Right click takes the last one back, while its capsule is still up there." : "");

    /// <summary>What a building of two halves takes, in one go: "Needs a solar cell pack from Earth ($2M) and 150 kg of regolith from your digger."
    /// Price: what that half costs now, or null when nobody sells it.</summary>
    public static string BothHalves(GameData data, BuildingDef def, double? price, EarthSnap? earth)
    {
        var mars = def.Cost.Local.ToList();
        var needs = mars.Select(l => string.Format(Inv, "{0:#,0} kg of {1}", l.Value, data.Resources[l.Key].Name.ToLowerInvariant())
            + (mars.Count == 1 && data.Resources[l.Key].From is { Length: > 0 } from ? " from " + from : "")).ToList();
        needs.Insert(0, $"{AKit(data, def.Id)} from Earth" + (price is { } p && earth != null ? $" ({earth.Money(p)})" : ""));
        return $"Needs {string.Join(", ", needs.SkipLast(1))} and {needs[^1]}" + (mars.Count > 1 ? ", all made here" : "") + ".";
    }

    /// <summary>Which building an Earth part with a name of its own is for: the Earth tab's hover, after the line's own words. "" for the rest.</summary>
    public static string PartFor(GameData data, string item)
        => item.StartsWith("kit:", StringComparison.Ordinal) && data.Buildings.TryGetValue(item[4..], out var d) && d.Cost.EarthPart != null
            ? $"\nThe Earth half of a {Low(d.Name)}: the crew make the rest here." : "";

    /// <summary>Why a drop of this line cannot be bought now, or null: the toast says it and nothing is sent.</summary>
    public static string? DepotRefusal(ColonySnapshot s, GameData data, DepotSnap d) =>
        s.Earth is not { } e ? "Earth sells nothing here"
        : s.Sol < data.Carry.ShopFromSol ? string.Format(Inv, "The depot sells again from sol {0:0}, once the storm has passed", data.Carry.ShopFromSol)
        // the same answer the sim gives (Sim/Depot.cs): a kit is held back by the tech map, but not one whose Mars-made half alone is still to be researched
        : d.Item.StartsWith("kit:", StringComparison.Ordinal) && Lock(s, d.Item[4..]) is { } lk && (!lk.NeedsResearch || lk.Kit) ? LockWords(s.Tech!, lk, data)
        : e.CutOff ? "Earth cannot hear an order now"
        : d.Left <= 0 ? $"The depot has no {d.Label.ToLowerInvariant()} now" + (d.NextSol >= 0 ? string.Format(Inv, "; the ship of sol {0:0} leaves {1}", d.NextSol, d.NextCount) : "")
        : d.Price > e.MsHeld + 1e-9 ? string.Format(Inv, "{0} costs {1}; the account holds {2}. Goals met pay into it (G)", d.Label, e.Money(d.Price), e.Money(e.MsHeld))
        : null;

    /// <summary>The toast after a buy.</summary>
    public static string DepotBought(ColonySnapshot s, EarthSnap e, DepotSnap d) => string.Format(Inv,
        "Drop bought: {0} for {1}. Its capsule lands by the cargo pad {2}. Changed your mind? HALE-9's list (N) takes it back", d.Label, e.Money(d.Price), SolClock(s, s.Sol + e.DropSols));

    /// <summary>The orders that can still be taken back, a row each with its key, for HALE-9's list. Not among what needs the player: nothing does.</summary>
    static IEnumerable<Need> JustBought(ColonySnapshot s, GameData data)
    {
        if (s.Earth is not { CutOff: false } e) yield break;
        var w = data.Earth.Capsule;
        foreach (var d in e.Drops.Where(x => x.BackUntilSol >= 0).GroupBy(x => x.Item).Select(g => g.Last()))
            yield return new Need(Said(w["back_title"], ("item", d.Label)), Said(w["back_why"], ("when", LandsAt(s, d)), ("until", SolClock(s, d.BackUntilSol))), Tone.Good, "money", null)
                { Verb = w["back"], Press = "back:" + d.Item, Of = "back:" + d.Item };
    }

    /// <summary>The words when an order is taken back, or why it is too late (Late).</summary>
    public static (string Words, bool Late) TakenBack(ColonySnapshot s, GameData data, string item)
        => s.Earth is { CutOff: false } e && e.Drops.Any(d => d.Item == item && d.BackUntilSol >= 0) && e.Depot.FirstOrDefault(d => d.Item == item) is { } line
            ? (Said(data.Earth.Capsule["back_said"], ("item", line.Label), ("money", e.Money(line.Price))), false) : (data.Earth.Capsule["back_late"], true);


    static DeckRow ShipRow(ShipSnap sh)
    {
        string what = string.Join(", ", (sh.Seats > 0 ? new[] { $"{sh.Seats} crew" } : Array.Empty<string>()).Concat(sh.Cargo.Select(c => $"{c.Count}× {Low(c.Label)}")));
        return sh.State switch
        {
            ShipState.Parked => new DeckRow($"{sh.Label}: {(sh.CargoDown ? "crew waits" : "waits")} in orbit", InSols("{0:0} sols left", sh.SuppliesLeftSols), sh.SuppliesLeftSols < 10 ? Tone.Critical : Tone.Warning,
                $"Waits: {sh.Why}. Aboard: {what}"),
            ShipState.Flying => new DeckRow($"{sh.Label}", string.Format(Inv, "arrives sol {0:0}", sh.LandSol), Tone.Calm, $"Aboard: {what}"),
            _ => new DeckRow($"{sh.Label}: landed", string.Format(Inv, "sol {0:0}", sh.LandSol), Tone.Calm, $"Brought: {what}"),
        };
    }

    /// <summary>A ship is in the sky over the base: what it brings, and the key that shows it.</summary>
    public static string ShipComing(ShipSnap sh)
    {
        int loads = sh.Cargo.Sum(c => c.Count);
        string crew = sh.Seats == 0 ? "" : sh.Seats == 1 ? "one new colonist" : $"{sh.Seats} new colonists", crates = loads == 0 ? "" : loads == 1 ? "one load" : $"{loads} loads";
        return $"{sh.Label} is coming down with {crew}{(crew != "" && crates != "" ? " and " : "")}{crates}. Z to watch";
    }

    /// <summary>A ship's card: where it is, what it carries, and why a parked one waits.</summary>
    public static DeckCard Ship(ColonySnapshot s, GameData data, ShipSnap sh)
    {
        string why = sh.State switch
        {
            ShipState.Parked => string.Format(Inv, "Crew in orbit since sol {0:0}: {1}. They live on ship supplies, {2:0.0} sols left; then they land crowded. {3}Earth launches nothing while they wait",
                sh.ParkedSol, sh.Why, sh.SuppliesLeftSols, sh.CargoDown ? "Its cargo is already on the pad. " : ""),
            ShipState.Flying => InSols("On its way: arrives sol {0:0}, in {1:0} sols. It lands its crew if there is room (built bunks, O₂ and CO₂ for everyone), else it parks in orbit", sh.LandSol, Math.Max(0, sh.LandSol - s.Sol)),
            _ => sh.CrowdedSol >= 0 ? string.Format(Inv, "Down sol {0:0}: its crew landed crowded sol {1:0}, supplies out with no room for them", sh.LandSol, sh.CrowdedSol)
                : string.Format(Inv, "Down sol {0:0}: its cargo crated on the cargo pad, its crew walked to the base", sh.LandSol),
        };
        var (status, tone) = sh.State switch
        {
            ShipState.Parked => (sh.CargoDown ? "crew in orbit" : "parked in orbit", sh.SuppliesLeftSols < 10 ? Tone.Critical : Tone.Warning),
            ShipState.Flying => ("in flight", Tone.Calm),
            _ => ("landed", Tone.Good),
        };
        var aboard = new List<DeckRow>();
        if (sh.Seats > 0) aboard.Add(new DeckRow("Crew", sh.Seats.ToString(Inv), Tone.Calm, "Permanent colonists from the moment they step down"));
        bool down = sh.State == ShipState.Down || sh.CargoDown;
        foreach (var c in sh.Cargo)
        {
            string many = c.Kg > 0 ? string.Format(Inv, "{0} · {1:0} kg", c.Count, c.Kg) : c.Count.ToString(Inv);
            aboard.Add(down && PlaceKey(s, data, c.Item) is { } key ? new DeckRow($"{c.Label}  {many}", "", Tone.Calm) { Keys = new[] { key } } : new DeckRow(c.Label, many));
        }
        if (down && sh.Cargo.Count > 0) aboard.Add(PadRow(s, data));
        var clock = new List<DeckRow>
        {
            new("Window", sh.Window == 0 ? "founding" : sh.Window.ToString(Inv)),
            new(sh.State == ShipState.Down ? "Landed" : "Arrives", string.Format(Inv, "sol {0:0}", sh.LandSol)),
        };
        if (sh.State == ShipState.Parked)
        {
            clock.Add(new DeckRow("Parked since", string.Format(Inv, "sol {0:0.0}", sh.ParkedSol)));
            clock.Add(new DeckRow("Ship supplies left", string.Format(Inv, "{0:0.0} sols", sh.SuppliesLeftSols), sh.SuppliesLeftSols < 10 ? Tone.Critical : Tone.Warning));
            clock.Add(new DeckRow("Waits for", sh.Why, Tone.Warning, "Build crew quarters (bunks, a scrubber rack, an O₂ generator) and the ship lands the next hour"));
        }
        return new DeckCard(sh.Label, sh.Window == 0 ? "Founding fleet" : $"Window {sh.Window} fleet", status, tone, why, "Ship",
            new[] { new DeckColumn(down ? "BROUGHT" : "ABOARD", aboard), new DeckColumn("CLOCK", clock) });
    }

    /// <summary>The key that takes a landed kit in hand; null: it is no kit, or none of them lies on the pad any more.</summary>
    static RowKey? PlaceKey(ColonySnapshot s, GameData data, string item)
        => item.StartsWith("kit:", StringComparison.Ordinal) && KitsWaiting(s, data, Stores(s), item[4..]) > 0 ? new RowKey("place:" + item[4..], data.Earth.Capsule["place"], data.Earth.Capsule["place_tip"]) : null;

    /// <summary>Where the load is now: a click goes there.</summary>
    static DeckRow PadRow(ColonySnapshot s, GameData data)
        => s.Buildings.FirstOrDefault(b => b.Kind == "cargo_pad" && b.Work == null) is { } pad ? new DeckRow("Now", data.Earth.Capsule["where"], Tone.Calm, $"Go to the {Low(pad.Name)}", pad.Id) : new DeckRow("Now", data.Earth.Capsule["where"]);

    /// <summary>A landed drop capsule's card: what it brought, and when.</summary>
    public static DeckCard Capsule(ColonySnapshot s, GameData data, DropSnap d)
    {
        var w = data.Earth.Capsule;
        double kg = s.Earth?.Depot.FirstOrDefault(x => x.Item == d.Item)?.Kg ?? 0;
        string gone = string.Format(Inv, "sol {0}", SolDay(s, d.LandSol + data.Earth.DropStaySols));
        string mass = kg > 0 ? string.Format(Inv, "{0:#,0} kg", kg) : "";
        var key = PlaceKey(s, data, d.Item);
        var load = key != null ? new DeckRow($"{d.Label}  {mass}", "") { Keys = new[] { key } } : new DeckRow(d.Label, mass);
        var now = key == null && d.Item.StartsWith("kit:", StringComparison.Ordinal) ? new DeckRow("Now", w["placed"]) : PadRow(s, data);
        return new DeckCard(w["title"], w["sub"], w["status"], Tone.Good, Said(w["why"], ("gone", gone)), "Capsule",
            new[] { new DeckColumn("BROUGHT", new[] { load, now }), new DeckColumn("CLOCK", new[] { new DeckRow("Landed", LandsAt(s, d)) }) });
    }

    /// <summary>What the ships on the way bring of a resource: one row each (the forecast's clocks land them).</summary>
    static IEnumerable<DeckRow> ShipsBringing(ColonySnapshot s, string resource)
    {
        if (s.Earth is not { } e) yield break;
        foreach (var sh in e.Ships.Where(x => x.State != ShipState.Down && !x.CargoDown).OrderBy(x => x.LandSol))
        {
            double kg = sh.Cargo.Where(c => c.Resource == resource).Sum(c => c.Kg);
            if (kg <= 0) continue;
            yield return new DeckRow(string.Format(Inv, "{0} arrives sol {1:0}", sh.Label, sh.LandSol), string.Format(Inv, "+{0:0} kg", kg), Tone.Calm,
                sh.State == ShipState.Parked ? $"Parked in orbit: {sh.Why}" : "The forecast counts it already");
        }
    }

    /// <summary>Earth's rows in what needs you: a ship parked in orbit (its supplies clock), and seats Earth holds.</summary>
    static IEnumerable<Need> EarthNeeds(ColonySnapshot s, ForecastSnapshot? f, GameData data)
    {
        if (s.Earth is not { } e) yield break;
        var st = Stores(s);
        // a crowded landing ahead is never silent: when, how crowded, what it leads to, and the fix
        // (unless a home here that is closed up beds them: OpenHome says when to open it)
        if (f?.CrowdedSols is { } cs && !e.Ships.Any(x => x.Label == f.CrowdedShip && x.State == ShipState.Flying && ShutHomeBeds(s, x)))
        {
            string then = f.CrowdedThenSols is { } ct ? string.Format(Inv, "{0} sol {1:0}", f.CrowdedThenWhat, SolDay(s, f.StartSol + ct)) : "";
            // the ship's arrival sol is the one the Earth tab shows (the same ship record); the crowded landing is later, when its orbit supplies end
            var ship = e.Ships.FirstOrDefault(x => x.Label == f.CrowdedShip && x.State != ShipState.Down);
            // one sol only: while the ship flies, the sol it arrives (the bunks must stand by then, the Earth tab's same sol); once it waits
            // parked in orbit, the sol its supplies end and it lands crowded
            bool flying = ship != null && ship.State == ShipState.Flying, parked = ship != null && ship.State == ShipState.Parked;
            string when = flying ? string.Format(Inv, "arrives sol {0:0}, no bunks", ship!.LandSol)
                : parked ? InSols("{0} in orbit, {1:0} sols of supplies", ship!.CargoDown ? "crew waits" : "parked", ship.SuppliesLeftSols) : string.Format(Inv, "lands crowded sol {0}", SolDay(s, f.StartSol + cs));
            // the title says when and what it costs (short: it shares a line with its button); the detail says how
            string worst = CrowdedExplains(f) ? $"{Plural(f.DeathsAhead, "death")} {DeathWhen(s, f)}" : then;
            string detail = (flying ? "it waits in orbit on its own supplies, then lands crowded; " : "") + (CrowdedExplains(f) && then.Length > 0 ? then + "; " : "");
            // as loud as the harm it leads to is near (the first death, else the harm clock after the landing, else the landing)
            // and never quieter than the bunks hint it stands in for (arrival inside a quarter of hints.json bunks_lead_sols) or the parked
            // ship's own row (its supplies under 10 sols: critical)
            double lead = f.DeathSols ?? f.CrowdedThenSols ?? cs;
            var tone = LeadTone(lead, data);
            if (flying && ship!.LandSol - s.Sol <= data.Hints.BunksLeadSols / 4 && tone < Tone.Warning) tone = Tone.Warning;
            if (parked && (ship!.SuppliesLeftSols < 10 ? Tone.Critical : Tone.Warning) is var pt && pt > tone) tone = pt;
            // far enough out it is a plan, not an alarm: who comes, when, what they need (the crew tip in the strip still counts the deaths)
            bool plan = flying && tone < Tone.Warning;
            if (plan && !BedsDue(s, f, data, st, ship!)) { }   // there is time: its goal and the Earth tab have it
            else
            yield return HomeOffer(s, f, data, st, livesHang: true).On(plan
                ? new Need(string.Format(Inv, "{0} brings {1} people on sol {2:0}", f.CrowdedShip, ship!.Seats, ship.LandSol), "they need beds and air by then, and there is time to build both", tone, "crew", null) { Of = "bunks", Left = ship.LandSol - s.Sol, Key = "ship" }
                : new Need($"{f.CrowdedShip} {when}{(worst.Length > 0 ? ": " + worst : "")}",
                $"{detail}{f.CrowdedNote}: they need bunks and air before then",
                tone, "crew", e.Ships.FirstOrDefault(x => x.State == ShipState.Parked && x.Label == f.CrowdedShip) is { } p ? $"ship:{p.Index}" : null) { Of = "bunks", Left = parked ? ship!.SuppliesLeftSols : flying ? ship!.LandSol - s.Sol : cs, Key = flying ? "ship" : "" });
        }
        foreach (var sh in e.Ships.Where(x => x.State == ShipState.Parked && x.Label != f?.CrowdedShip))   // the crowded row speaks for its own ship
            yield return HomeOffer(s, f, data, st, livesHang: true).On(new Need(InSols("{0} {1} in orbit, {2:0} sols of supplies", sh.Label, sh.CargoDown ? "crew waits" : "parked", sh.SuppliesLeftSols),
                $"{(sh.CargoDown ? "the ship and its cargo are down; " : "")}{sh.Why}; {sh.Seats} crew land once they have beds, and Earth launches nothing until then", sh.SuppliesLeftSols < 10 ? Tone.Critical : Tone.Warning, "crew", $"ship:{sh.Index}") { Of = "bunks", Left = sh.SuppliesLeftSols });
        if (e.ManifestSeats > 0 && f?.SeatsFor == e.ManifestSeats && !f.SeatsOk)
            yield return new Need($"{Plural(e.ManifestSeats, "seat")} held by Earth", f.SeatsWhy, Tone.Notice, "crew", null);
    }
}

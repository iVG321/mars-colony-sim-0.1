using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>Earth in the console: the Goals tab (what Earth pays for), the Earth tab's manifest and fleet, a ship's card, and what needs you
/// from Earth (a ship parked in orbit, a seat Earth holds). Every number is read from the snapshot's Earth and the forecast.</summary>
public static partial class Deck
{
    /// <summary>HALE-9's right corner: goals met and the Mission Support account.</summary>
    public static string GoalsLine(ColonySnapshot s) => s.Earth is { } e
        ? string.Format(Inv, "Goals {0} of {1} · {2:0} {3}", e.Goals.Count(g => g.State == GoalState.Met), e.Goals.Count, e.MsHeld, e.Unit)
        : "Goals · none";

    /// <summary>The Goals tab: the open goals with how far along each is and what it pays, the met ones, and the account.</summary>
    public static IReadOnlyList<DeckColumn> Goals(ColonySnapshot s)
    {
        if (s.Earth is not { } e) return new[] { new DeckColumn("EARTH'S GOALS", Array.Empty<DeckRow>()) };
        string Progress(GoalSnap g) => g.Unit switch
        {
            "kg" => string.Format(Inv, "{0:0} / {1:0} kg", Math.Min(g.Have, g.Need), g.Need),
            "sol" when g.Need <= 0 => "none in sight",
            "sol" => string.Format(Inv, "sol {0:0} / {1:0}", g.Have, g.Need),
            "found" => g.Have > 0 ? "found" : "not found yet",
            "site" => string.Format(Inv, "{0:0} / {1:0} sites", g.Have, g.Need),
            "born" => string.Format(Inv, "{0:0} / {1:0} born", g.Have, g.Need),
            "%" => string.Format(Inv, "{0:0}% / {1:0}%", g.Have, g.Need),
            "quiet" => string.Format(Inv, "{0:0} / {1:0} sols", g.Have, g.Need),
            "crew" => string.Format(Inv, "{0:0} / {1:0} crew", g.Have, g.Need),
            _ => string.Format(Inv, "{0:0} / {1:0} built", g.Have, g.Need),
        };
        // Earth's checklist in its own order: the first open ones are what is next, the far ones are a count
        const int shown = 12;
        double Done(GoalSnap g) => g.Need > 0 ? Math.Clamp(g.Have / g.Need, 0, 1) : 0;
        var openGoals = e.Goals.Where(g => g.State == GoalState.Open).ToList();
        var open = openGoals.Take(shown).Select((g, k) => new DeckRow(g.Label, string.Format(Inv, "+{0:0} {1}", g.Pays, e.Unit), k < NextGoals ? Tone.Good : Tone.Calm,
                $"{g.Label}: {Progress(g)}. Earth pays {g.Pays:0} {e.Unit} once. No deadline: only a death misses an alive goal") { Bar = Done(g) }).ToList();
        if (openGoals.Count > shown) open.Add(new DeckRow($"{openGoals.Count - shown} more after these", "", Tone.Calm, string.Join("\n", openGoals.Skip(shown).Select(g => $"{g.Label}: +{g.Pays:0} {e.Unit}"))));
        var closed = e.Goals.Where(g => g.State != GoalState.Open).OrderByDescending(g => g.Sol).ToList();
        int met = closed.Count(g => g.State == GoalState.Met);
        const int lately = 4;
        var done = closed.Take(lately)
            .Select(g => g.State == GoalState.Met
                ? new DeckRow(g.Label, $"+{g.Pays:0} {e.Unit}", Tone.Calm, string.Format(Inv, "Met sol {0:0}: Earth paid {1:0} {2}", g.Sol, g.Pays, e.Unit))
                : new DeckRow(g.Label, "missed", Tone.Notice, string.Format(Inv, "Missed sol {0:0}: someone died before it", g.Sol))).ToList();
        if (closed.Count > lately) done.Add(new DeckRow($"and {closed.Count - lately} before", "", Tone.Calm, string.Join("\n", closed.Skip(lately).Take(20).Select(g => g.Label))));
        if (done.Count == 0) done.Add(new DeckRow("None yet", ""));
        var account = new List<DeckRow>
        {
            new("To spend", string.Format(Inv, "{0:0} {1}", e.MsHeld, e.Unit), Tone.Calm, "Mission Support: Earth's goodwill as money. Goals pay it in, the Earth tab spends it"),
            new("Earned", string.Format(Inv, "{0:0} {1}", s.Ledger.MsEarned, e.Unit)),
            new("Spent", string.Format(Inv, "{0:0} {1}", s.Ledger.MsSpent, e.Unit)),
            new("Next ship leaves", string.Format(Inv, "in {0:0} sols", Math.Max(0, e.LaunchSol - s.Sol)),
                e.LaunchHeld ? Tone.Warning : Tone.Calm, e.LaunchHeld ? "A ship waits in orbit: Earth launches nothing at this window" : "What you put on it in the Earth tab (L) goes with it"),
        };
        var cols = new List<DeckColumn>
        {
            new("NEXT GOALS", open),
            new($"MET: {met} OF {e.Goals.Count}", done),
            new("MISSION SUPPORT", account),
        };
        if (Places(s) is { } places) cols.Insert(1, places);
        return cols;
    }

    /// <summary>How many open goals the checklist marks as next.</summary>
    public const int NextGoals = 3;

    /// <summary>The first open goal of Earth's checklist, or null when all are met or missed.</summary>
    public static GoalSnap? NextGoal(ColonySnapshot s) => s.Earth?.Goals.FirstOrDefault(g => g.State == GoalState.Open);

    /// <summary>The goal met most lately, if it was met within the last few hours (earth.json goal_news_sols): HALE-9 says it.</summary>
    public static GoalSnap? GoalNews(ColonySnapshot s, double newsSols) => s.Earth?.Goals
        .Where(g => g.State == GoalState.Met && s.Sol - g.Sol < newsSols).OrderByDescending(g => g.Sol).FirstOrDefault();

    /// <summary>The words when a goal pays: the toast and HALE-9's line.</summary>
    public static string GoalPaid(ColonySnapshot s, GoalSnap g)
    {
        var e = s.Earth!;
        var next = NextGoal(s);
        bool depot = e.Depot.Any(d => d.Left > 0 && d.Price <= e.MsHeld + 1e-9);
        return string.Format(Inv, "Goal met: {0}. Earth pays +{1:0} {2}, {3:0} to spend{4}.{5}", g.Label, g.Pays, e.Unit, e.MsHeld,
            depot ? " at the orbital depot (Earth tab)" : "", next != null ? $" Next: {next.Label}" : "");
    }

    /// <summary>The Earth tab's right side: the next window's manifest with Earth's word on its seats, and the fleet.</summary>

    public static IReadOnlyList<DeckColumn> Manifest(ColonySnapshot s, ForecastSnapshot? f)
    {
        if (s.Earth is not { } e) return Array.Empty<DeckColumn>();
        var man = new List<DeckRow>();
        foreach (var l in e.Manifest)
            man.Add(new DeckRow($"{l.Count} × {l.Label}", string.Format(Inv, "{0:0} {1}", l.Count * l.Price, e.Unit), Tone.Calm,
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
            new DeckColumn(string.Format(Inv, "{0:0} {1} TO SPEND", e.MsHeld, e.Unit), LinkLine(s).Concat(DepotRows(s, e)).Concat(man.Prepend(
                new DeckRow("Next ship", string.Format(Inv, "leaves sol {0:0}", e.LaunchSol), Tone.Calm,
                    "The next launch window: lines on it fly then and land months later on the split fleet"))).ToList()),
            new DeckColumn("THE FLEET", fleet),
        };
    }

    /// <summary>The depot column: the capsules on their way (when each lands), the ones just down, what the depot still holds, the last buy's words.</summary>
    static List<DeckRow> DepotRows(ColonySnapshot s, EarthSnap e)
    {
        var rows = new List<DeckRow>();
        foreach (var d in e.Drops.Where(x => !x.Down).OrderBy(x => x.LandSol))
            rows.Add(new DeckRow($"Capsule: {d.Label}", "lands " + SolClock(s, d.LandSol), Tone.Good,
                string.Format(Inv, "Dropped from the depot: it comes down beside the cargo pad {0}, in {1:0.0} sols, and its crates go on the pad", SolClock(s, d.LandSol), Math.Max(0, d.LandSol - s.Sol))));
        foreach (var d in e.Drops.Where(x => x.Down && s.Sol - x.LandSol < 1).OrderByDescending(x => x.LandSol))
            rows.Add(new DeckRow($"Capsule down: {d.Label}", SolClock(s, d.LandSol), Tone.Calm, "Its crates are on the cargo pad"));
        int left = e.Depot.Sum(d => d.Left);
        double next = e.Depot.Where(d => d.NextSol >= 0).Select(d => d.NextSol).DefaultIfEmpty(-1).Min();
        rows.Add(new DeckRow("Orbital depot", $"{Plural(left, "drop")} left", left == 0 ? Tone.Notice : Tone.Calm,
            string.Format(Inv, "Earth parked it in orbit before sol 0. A drop lands on the cargo pad {0:0.0} sols after you buy it. {1}", e.DropSols,
                next >= 0 ? string.Format(Inv, "Ships top it up as they come: the next sol {0:0}, with {1}", next, string.Join(", ", e.Depot.Where(d => d.NextSol == next).Select(d => $"{d.NextCount} {d.Label.ToLowerInvariant()}"))) : "No ship on its way brings it more")));
        return rows;

    }

    /// <summary>A depot chip's hover: what one drop carries, its price, how long it takes, what is left.</summary>
    public static string DepotTip(EarthSnap e, DepotSnap d) => string.Format(Inv,
        "{0}: {1}{2:0} {3} a drop, on the cargo pad {4:0.0} sols after you buy it. The depot holds {5}{6}.{7}",
        d.Label, d.Kg > 0 ? string.Format(Inv, "{0:0} kg, ", d.Kg) : "", d.Price, e.Unit, e.DropSols, d.Left,
        d.NextSol >= 0 ? string.Format(Inv, "; {0} more with the ship of sol {1:0}", d.NextCount, d.NextSol) : "", d.Left > 0 ? "\nClick buys one now." : "");

    /// <summary>What a building of two halves takes, in one go: "Needs a solar cell pack from Earth (2 MS) and 150 kg of regolith from your digger."
    /// Price: what that half costs now, or null when nobody sells it.</summary>
    public static string BothHalves(GameData data, BuildingDef def, double? price, string unit)
    {
        var mars = def.Cost.Local.ToList();
        var needs = mars.Select(l => string.Format(Inv, "{0:#,0} kg of {1}", l.Value, data.Resources[l.Key].Name.ToLowerInvariant())
            + (mars.Count == 1 && data.Resources[l.Key].From is { Length: > 0 } from ? " from " + from : "")).ToList();
        needs.Insert(0, $"{AKit(data, def.Id)} from Earth" + (price is { } p ? string.Format(Inv, " ({0:0} {1})", p, unit) : ""));
        return $"Needs {string.Join(", ", needs.SkipLast(1))} and {needs[^1]}" + (mars.Count > 1 ? ", all made here" : "") + ".";
    }

    /// <summary>Which building an Earth part with a name of its own is for: the Earth tab's hover, after the line's own words. "" for the rest.</summary>
    public static string PartFor(GameData data, string item)
        => item.StartsWith("kit:", StringComparison.Ordinal) && data.Buildings.TryGetValue(item[4..], out var d) && d.Cost.EarthPart != null
            ? $"\nThe Earth half of a {d.Name.ToLowerInvariant()}: the crew make the rest here." : "";

    /// <summary>Why a drop of this line cannot be bought now, or null: the toast says it and nothing is sent.</summary>
    public static string? DepotRefusal(EarthSnap e, DepotSnap d) =>
        e.CutOff ? "Earth cannot hear an order now"
        : d.Left <= 0 ? $"The depot has no {d.Label.ToLowerInvariant()} now" + (d.NextSol >= 0 ? string.Format(Inv, "; the ship of sol {0:0} leaves {1}", d.NextSol, d.NextCount) : "")
        : d.Price > e.MsHeld + 1e-9 ? string.Format(Inv, "{0} costs {1:0} {2}; the account holds {3:0}. Goals met pay into it (G)", d.Label, d.Price, e.Unit, e.MsHeld)
        : null;

    /// <summary>The toast after a buy.</summary>
    public static string DepotBought(ColonySnapshot s, EarthSnap e, DepotSnap d) => string.Format(Inv,
        "Drop bought: {0} for {1:0} {2}. Its capsule lands by the cargo pad {3}", d.Label, d.Price, e.Unit, SolClock(s, s.Sol + e.DropSols));


    static DeckRow ShipRow(ShipSnap sh)
    {
        string what = string.Join(", ", (sh.Seats > 0 ? new[] { $"{sh.Seats} crew" } : Array.Empty<string>()).Concat(sh.Cargo.Select(c => $"{c.Count} {c.Label}")));
        return sh.State switch
        {
            ShipState.Parked => new DeckRow($"{sh.Label}: {(sh.CargoDown ? "crew waits" : "waits")} in orbit", string.Format(Inv, "{0:0} sols left", sh.SuppliesLeftSols), sh.SuppliesLeftSols < 10 ? Tone.Critical : Tone.Warning,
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
    public static DeckCard Ship(ColonySnapshot s, ShipSnap sh)
    {
        string why = sh.State switch
        {
            ShipState.Parked => string.Format(Inv, "Crew in orbit since sol {0:0}: {1}. They live on ship supplies, {2:0.0} sols left; then they land crowded. {3}Earth launches nothing while they wait",
                sh.ParkedSol, sh.Why, sh.SuppliesLeftSols, sh.CargoDown ? "Its cargo is already on the pad. " : ""),
            ShipState.Flying => string.Format(Inv, "On its way: arrives sol {0:0}, in {1:0} sols. It lands its crew if there is room (built bunks, O₂ and CO₂ for everyone), else it parks in orbit", sh.LandSol, Math.Max(0, sh.LandSol - s.Sol)),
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
        foreach (var c in sh.Cargo) aboard.Add(new DeckRow(c.Label, c.Kg > 0 ? string.Format(Inv, "{0} · {1:0} kg", c.Count, c.Kg) : c.Count.ToString(Inv)));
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
            new[] { new DeckColumn("ABOARD", aboard), new DeckColumn("CLOCK", clock) });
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
                sh.State == ShipState.Parked ? $"Parked in orbit: {sh.Why}" : "In the forecast: the copy run ahead lands it");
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
                : parked ? string.Format(Inv, "{0} in orbit, {1:0} sols of supplies", ship!.CargoDown ? "crew waits" : "parked", ship.SuppliesLeftSols) : string.Format(Inv, "lands crowded sol {0}", SolDay(s, f.StartSol + cs));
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
            yield return HomeOffer(s, f, data, st, livesHang: true).On(plan
                ? new Need(string.Format(Inv, "{0} brings {1} people on sol {2:0}", f.CrowdedShip, ship!.Seats, ship.LandSol), "they need beds and air by then, and there is time to build both", tone, "crew", null) { Of = "bunks" }
                : new Need($"{f.CrowdedShip} {when}{(worst.Length > 0 ? ": " + worst : "")}",
                $"{detail}{f.CrowdedNote}: they need bunks and air before then",
                tone, "crew", e.Ships.FirstOrDefault(x => x.State == ShipState.Parked && x.Label == f.CrowdedShip) is { } p ? $"ship:{p.Index}" : null) { Of = "bunks" });
        }
        foreach (var sh in e.Ships.Where(x => x.State == ShipState.Parked && x.Label != f?.CrowdedShip))   // the crowded row speaks for its own ship
            yield return HomeOffer(s, f, data, st, livesHang: true).On(new Need(string.Format(Inv, "{0} {1} in orbit, {2:0} sols of supplies", sh.Label, sh.CargoDown ? "crew waits" : "parked", sh.SuppliesLeftSols),
                $"{(sh.CargoDown ? "the ship and its cargo are down; " : "")}{sh.Why}; {sh.Seats} crew land once they have beds, and Earth launches nothing until then", sh.SuppliesLeftSols < 10 ? Tone.Critical : Tone.Warning, "crew", $"ship:{sh.Index}") { Of = "bunks" });
        if (e.ManifestSeats > 0 && f?.SeatsFor == e.ManifestSeats && !f.SeatsOk)
            yield return new Need($"{Plural(e.ManifestSeats, "seat")} held by Earth", f.SeatsWhy, Tone.Notice, "crew", null);
    }
}

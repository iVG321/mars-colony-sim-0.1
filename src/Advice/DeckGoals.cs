using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>Where a goal stands for the player. Do: one button away. Going: the crew are building it. Wait: time or the machines bring it.
/// Later: something else has to come first, and it is not one button.</summary>
public enum GoalStep : byte { Do, Going, Wait, Later }

/// <summary>An open goal and what there is to do about it now: Row carries the button (Do), BuildingId what it is happening at (Going, Wait).</summary>
public sealed record GoalNow(GoalSnap Goal, GoalStep Step, string Why, Need? Row, string? BuildingId)
{
    /// <summary>A step with a date (steps.json due) whose time has come: it goes before all the others.</summary>
    public bool Due { get; init; }
    /// <summary>For a step: how many of the list are behind the colony, and this one (DeckSteps.cs StepNr).</summary>
    public int Nr { get; init; }
    /// <summary>It should have stood by now: the title of the warning it is. How many sols are left till the ship lands.</summary>
    public string? Late { get; init; }
    public double Left { get; init; }
    /// <summary>What it is built of is too many sols away (hale.json goal_reach_sols): it stands in the list, and he does not speak of it.</summary>
    public bool Far { get; init; }
}

/// <summary>The open goals in Earth's order (all of them only when asked for: the Goals tab), the one that counts now, the one after it, and whether the crew have their hands full.</summary>
sealed record GoalBoard(IReadOnlyList<GoalNow> Open, GoalNow? Now, GoalNow? Then, bool Busy)
{
    /// <summary>The goal is something to do, or the thing the whole crew are busy with: it stands in what needs you.</summary>
    /// <summary>What to build next (DeckSteps.cs) stands before Earth's goals in Open while the list lasts.</summary>
    public bool Speaks => Now is { Step: GoalStep.Do } or { Late: not null } || Busy && Now is { Step: GoalStep.Going };
}

/// <summary>
/// One goal at a time. The goals of data/earth.json are judged in their order against what can be done now, and the first that can be is THE goal:
/// it is on HALE-9's card, first in what needs you (under real trouble) and marked on the Goals tab, all three with the same button. A row about
/// the same thing (a lead of the tech map, the beds of a crew ship) becomes that one row. A goal nobody can do a thing about yet waits.
/// </summary>
public static partial class Deck
{
    static bool Pressable(Need n) => n.Press is { } p && n.Verb != null && !p.StartsWith("tab:", StringComparison.Ordinal) && !p.StartsWith("tech:", StringComparison.Ordinal);

    static GoalBoard Board(Look at, Purse purse, IReadOnlyList<Need> rows, bool every)
    {
        var (s, data) = (at.S, at.Data);
        var open = new List<GoalNow>();
        if (s.Earth is not { } e) return new GoalBoard(open, null, null, false);
        bool sitesBusy = Busy(s, data) || StepsOn(s, data) && HandsFull(s, data);
        int toDo = 0; bool going = false;
        if (StepsOn(s, data)) { int nr = StepNr(at); open.AddRange(StepsNow(at, purse, rows).Select(g => g with { Nr = nr })); }
        int steps = open.Count;
        toDo = open.Count(g => g.Step == GoalStep.Do); going = open.Any(g => g.Step == GoalStep.Going);
        // a step waits for its material (dirt for the smelter) or is going up: Earth's buildings wait for it, or their builders would come off the digger and the site
        bool piling = open.Any(g => g.Step is GoalStep.Wait or GoalStep.Going && data.Steps.Steps.Any(d => d.Place != null && StepMark + d.Id == g.Goal.Id))
            || steps > 0 && CorePending(s) is { } core && CoreAt(s, data, core).Goes;   // or the lab has the first ice core: the drill is next
        // while the opening list has something to build, nobody is sent to grow food for a goal: the store is full, and food that runs short has a row of its own (hints.json stock_kinds)
        bool opening = open.Any(g => data.Steps.Steps.Any(d => d.Due == null && StepMark + d.Id == g.Goal.Id));
        bool Feeds(string? press) => press?.Split(':')[^1] is { } k && data.Hints.StockKinds.TryGetValue("food", out var kinds) && kinds.Contains(k);
        foreach (var g in e.Goals)
        {
            if (!every && s.Sol < data.Carry.ShopFromSol) break;   // skeleton 18: Earth's goals wait till the storm is over
            // the goal that counts and the one after it are settled: the rest is only for the Goals tab, and judging it all costs
            // a big colony several frames
            if (!every && (sitesBusy ? going && toDo >= 1 : toDo >= 2)) break;
            if (g.State != GoalState.Open || data.Earth.Goals.FirstOrDefault(x => x.Id == g.Id) is not { } def) continue;
            var judged = Judge(at, purse, g, def, rows);
            if (judged.Step == GoalStep.Do && (open.Count - steps >= data.Hale.GoalsAhead || piling && judged.Row?.Press?.StartsWith("place:", StringComparison.Ordinal) == true)) judged = judged with { Step = GoalStep.Later, Row = null };
            if (judged.Step == GoalStep.Do && opening && Feeds(judged.Row?.Press)) judged = judged with { Step = GoalStep.Later, Row = null };
            open.Add(judged);
            if (judged.Step == GoalStep.Do) toDo++;
            going |= judged.Step == GoalStep.Going;
        }
        GoalNow? First(GoalStep step) => open.FirstOrDefault(g => g.Step == step);
        bool busy = sitesBusy && First(GoalStep.Going) != null;
        var now = open.FirstOrDefault(g => g.Due && (g.Step == GoalStep.Do || g.Late != null && g.Step == GoalStep.Going))
            ?? open.FirstOrDefault(g => g.Step == GoalStep.Do && g.Row?.Press?.StartsWith("check:@", StringComparison.Ordinal) == true)   // a look at the reactor is a third of its power, and an hour of one person
            ?? open.FirstOrDefault(g => g.Step == GoalStep.Do && g.Row?.Press?.StartsWith("lab:node:", StringComparison.Ordinal) == true)   // skeleton: a free bench takes one press and no site waits for it
            ?? (busy ? First(GoalStep.Going) : null) ?? First(GoalStep.Do) ?? First(GoalStep.Going) ?? First(GoalStep.Wait) ?? open.FirstOrDefault(g => !g.Far);
        var then = open.FirstOrDefault(g => g != now && g.Step == GoalStep.Do) ?? open.FirstOrDefault(g => g != now && g.Step is not (GoalStep.Later or GoalStep.Going) && !(g.BuildingId != null && g.BuildingId == now?.BuildingId)) ?? open.FirstOrDefault(g => g != now && !g.Far && g.Step != GoalStep.Going);   // "after that" is what is still to come, not what stands half built
        return new GoalBoard(open, now, then, busy);
    }

    /// <summary>The sites that have all they are made of hold more work than the crew get through in hale.json busy_sols: nothing new is asked of them.</summary>
    static bool Busy(ColonySnapshot s, GameData data)
    {
        double workS = 0;
        foreach (var b in s.Buildings) if (b.Work is { Down: false } w && Supplied(w)) workS += Math.Max(0, w.NeedS - w.DoneS);
        return workS > data.Hale.BusySols * data.Hale.WorkHPerSol * 3600 * Math.Max(1, s.Crew.Alive - s.Crew.Children);
    }

    /// <summary>In a new colony every pair of hands counts. Those at a machine, out in a rover, wiping a panel or gone where the player sent them, and those the sites ask for, are all there are:
    /// a new job would only take them off the last one.</summary>
    static bool HandsFull(ColonySnapshot s, GameData data)
    {
        int free = 0;
        foreach (var c in s.Colonists)
            if (c.Alive && !c.Child && !(c.Job is CrewJob.Operate or CrewJob.Drive or CrewJob.Repair or CrewJob.Spares || c.HasOrder && c.SeatId == null && c.OrderForId == null)) free++;
        foreach (var b in s.Buildings)
            if (b.Work is { Down: false } w && Supplied(w) && data.Buildings.TryGetValue(b.Kind, out var d)) free -= d.Cost.Crew;
        return free <= 0;
    }

    static bool Supplied(WorkSnap w) => w.Materials.All(x => x.IsKit || x.Piped || x.HaveKg + x.CarriedKg + x.SourceKg >= x.NeedKg - 1e-6);

    static GoalNow Judge(Look at, Purse purse, GoalSnap g, GoalDef d, IReadOnlyList<Need> rows, bool early = false, bool due = false)
    {
        var e = at.S.Earth!;
        var (s, f, data, h) = (at.S, at.F, at.Data, at.Data.Hints);
        var card = data.Hale.Card;
        GoalNow Is(GoalStep step, string why = "", string? building = null) => new(g, step, why, null, building);
        GoalNow Do(Need n, string why = "") => new(g, GoalStep.Do, why, n, null);
        Need? Row(Func<Need, bool> of) => rows.FirstOrDefault(n => Pressable(n) && of(n));

        if (d.Found != null)
        {
            if (s.Vehicles.Any(v => v.Radar > 0 && v.Trip == VehicleTrip.Survey)) return Is(GoalStep.Going);
            return SurveyVehicle(s, data) is { } sv ? Do(new Need("", "", Tone.Notice, "goals", null) { Verb = $"Send {Low(sv.Name)} to survey", Press = "survey:" + sv.Id }) : Is(GoalStep.Wait);
        }
        if (d.Sites > 0)
            return Row(n => n.Press!.StartsWith("site:", StringComparison.Ordinal)) is { } trip ? Do(trip, trip.Title)
                : Is(s.Sites.Any(x => x.State is SiteState.OnTheWay or SiteState.Working or SiteState.Aboard) ? GoalStep.Going : GoalStep.Wait);
        if (d.Fitted > 0) return Row(n => n.Press!.StartsWith("fit:", StringComparison.Ordinal) && data.Upgrades.GetValueOrDefault(n.Press!.Split(':')[^1]) is { Covers: null }) is { } fit ? Do(fit, fit.Title) : Is(s.Sol < h.UpgradeFromSol ? GoalStep.Later : GoalStep.Wait);
        if ((d.Place ?? d.Built) is not { } kind || !data.Buildings.TryGetValue(kind, out var def)) return Is(GoalStep.Wait);

        // made: a maker that stands gets on with it, whichever it is (the steelworks for the smelter it outgrew)
        if (d.Made != null && s.Buildings.Where(b => b.Work is not { Down: true } && data.Buildings.TryGetValue(b.Kind, out var m) && Makes(m, d.Made)).MinBy(b => b.Work != null ? 1 : 0) is { } maker)
            return Is(maker.Work != null ? GoalStep.Going : GoalStep.Wait, "", maker.Id);
        int need = d.Built == kind ? (int)Math.Ceiling(g.Need - 1e-9) : 1;
        if (at.Placed.GetValueOrDefault(kind) >= need)
        {
            var site = s.Buildings.FirstOrDefault(b => b.Kind == kind && b.Work is { Down: false });
            string wait = site != null && Why.Site(site, s) is { } w && w.StartsWith("waiting", StringComparison.Ordinal) ? Sentence(w) : card["crew_on_it"];
            return site != null ? Is(GoalStep.Going, wait, site.Id) : Is(GoalStep.Wait);
        }

        // a row is about it already: a lead of the tech map, the beds of a ship, or simply the same button
        if (Row(n => n.Of == "lead:" + kind) is { } lead) return Do(lead, StepWords(at, lead, kind));
        // the same button, but no second kit is bought for a goal while one of its own still waits on the pad (the account's "to spend" row offers one)
        if (Row(n => n.Press == "place:" + kind || n.Press == "depot:kit:" + kind && !at.KitWaits(kind)) is { } same) return Do(same);
        bool kitHome = def.IsHome && def.Cost.Local.Count == 0;
        if (kitHome && !due && Row(n => n.Of == "bunks") is { } bunks)
            return Do(bunks, bunks.Press!.StartsWith("place:", StringComparison.Ordinal) && data.Buildings.TryGetValue(bunks.Press[6..], out var bk) && bk.IsPowerSource ? card["power_first"] : "");

        if (!early && def.Cost.Local.Count > 0 && NoMaker(s, data, at.Stock, def) == null && MadeInSols(s, f, data, at.Stock, def) > data.Hale.GoalReachSols) return Is(GoalStep.Later) with { Far = true };

        // beds nobody sleeps in cost heat every night: they wait for their ship
        if (kitHome && !due && !(e.Ships.Where(x => x.State != ShipState.Down && x.Seats > 0).MinBy(x => x.LandSol) is { } ship && e.BunksFree < ship.Seats && BedsDue(s, f, data, at.Stock, ship)))
            return Is(GoalStep.Later, card["beds_wait"]);
        if (def.IsHome && !due && SinksBattery(s, f, data, kind) || !IsStep(g) && h.UnlockLeads.Contains(kind) && !LeadDue(at, kind) || !IsStep(g) && !PowerFor(at, def)) return Is(GoalStep.Later);
        if (at.ShortNights && !def.IsHome && !def.IsPowerSource && def.DrawsPower) return Is(GoalStep.Later);
        var put = at.Place("", "", Tone.Notice, kind, "goals");
        if (Unlock(at, put) is { } step) return Pressable(step) ? Do(step, StepWords(at, step, kind)) : Is(GoalStep.Later);
        if (def.Cost.Local.Count > 0 && NoMaker(s, data, at.Stock, def) is { } lacks)
            return data.Buildings.Keys.FirstOrDefault(k => Makes(data.Buildings[k], lacks) && at.KitWaits(k)) is { } mk && Unlock(at, at.Place("", "", Tone.Notice, mk, "goals")) == null
                ? Do(at.Place("", "", Tone.Notice, mk, "goals"), Said(card["first_made"], ("kind", KindWord(data, mk)), ("what", Why.Res(s.Labels, lacks)))) : Is(GoalStep.Later);
        if (def.Cost.KitKg > 0 && !at.KitWaits(kind)) return Is(GoalStep.Later);
        if (!early && def.Cost.Local.Count > 0 && !CanStart(s, data, at.Stock, kind)) return Is(GoalStep.Wait, Lacks(at, def));
        if (WithAir(s, data, at.Stock, purse, put) is not { } filled) return Is(GoalStep.Later);
        if (Unlock(at, filled) is { } gas) filled = gas;
        return Pressable(filled) ? Do(filled, filled.Detail) : Is(GoalStep.Later);
    }

    /// <summary>The button builds something else than the goal: that comes first.</summary>
    static string StepWords(Look at, Need row, string kind)
        => row.Press!.StartsWith("place:", StringComparison.Ordinal) && row.Press[6..] is var k && k != kind ? Said(at.Data.Hale.Card["first"], ("kind", KindWord(at.Data, k))) : "";

    /// <summary>What a Mars-made thing still waits for: "It takes 1,200 kg of steel, 300 here".</summary>
    static string Lacks(Look at, BuildingDef def)
    {
        var l = def.Cost.Local.Where(x => at.Has(x.Key) < x.Value).OrderBy(x => at.Has(x.Key) / x.Value).FirstOrDefault();
        return l.Key == null ? "" : Said(at.Data.Hale.Card["takes"], ("kg", l.Value.ToString("#,0", Inv)), ("what", Why.Res(at.S.Labels, l.Key)), ("have", at.Has(l.Key).ToString("#,0", Inv)));
    }

    /// <summary>The goal as a row: its own name, what he says of it, and the button.</summary>
    static Need GoalRow(GoalNow n, GameData data)
    {
        string voice = Of(n.Goal, data);
        // a step says its button in its own plain words, while the button is its own building
        var step = IsStep(n.Goal) ? data.Steps.Steps.FirstOrDefault(d => StepMark + d.Id == n.Goal.Id) : null;
        string? verb = step?.Verb is { } v && n.Row?.Press == "place:" + step.Place ? v : n.Row?.Verb;
        return (n.Row ?? new Need("", "", Tone.Notice, "goals", n.BuildingId)) with
        {
            Verb = verb,
            Title = n.Goal.Label, Detail = n.Why.Length > 0 ? n.Why : voice, Tone = Tone.Notice, Goal = n.Goal, Of = null, Joins = false, Lift = false, Doom = false,
            Steps = Array.Empty<Need>(), Under = Array.Empty<Need>(), Follows = "", BuildingId = n.Row?.BuildingId ?? n.BuildingId,
        };
    }

    /// <summary>The goal joins what needs you: a row about the same thing carries the goal's pay if it is real trouble, and gives way to it if not.</summary>
    static void PutGoal(List<Need> rows, GoalBoard board, GameData data)
    {
        var now = board.Now;
        rows.RemoveAll(n => n.Far && n.Tone < Tone.Warning && !(board.Speaks && now!.Row?.Of == n.Of));   // steps to what is far ahead: its goal speaks when it is its turn
        if (!board.Speaks || now == null) return;
        var row = GoalRow(now, data);
        if (now.Late is { } late) row = row with { Title = late, Tone = Tone.Warning, Cell = "crew", Key = "ship", Left = now.Left };
        bool Same(Need n) => row.Press != null && n.Press == row.Press || now.Row != null && n.Of != null && n.Of == now.Row.Of && (n.Of == "bunks" || n.Of.StartsWith("lead:", StringComparison.Ordinal));
        int loud = rows.FindIndex(n => n.Tone >= Tone.Warning && Same(n));
        rows.RemoveAll(n => n.Tone < Tone.Warning && Same(n));
        if (loud >= 0) { rows[loud] = rows[loud] with { Goal = now.Goal }; return; }
        int to = rows.FindIndex(n => n.Tone < Tone.Warning || now.Late != null && n.Tone == Tone.Warning);
        to = to < 0 ? rows.Count : to;
        // beds heated for nobody cost battery every night: unless the goal's date has passed, that offer comes first and so has the card
        if (now.Late == null && rows.FindIndex(n => n.Idle) is var i and >= 0)
        {
            var idle = rows[i];
            rows.RemoveAt(i);
            if (i < to) to--;
            rows.Insert(to++, idle);
        }
        rows.Insert(to, row);
    }

    // ---- beds in time ------------------------------------------------------------------------------------------------

    /// <summary>Is it time to speak of a ship's beds? When what is left till it lands is no more than the drop, the money and the building of a home
    /// take, with hale.json beds_margin_sols to spare (and beds_power_sols when the nights have to be made ready first). Till then the Earth tab has the date.</summary>
    static bool BedsDue(ColonySnapshot s, ForecastSnapshot? f, GameData data, Dictionary<string, StoreSnap> st, ShipSnap ship)
    {
        var hale = data.Hale;
        string? kind = data.Hints.HomeKinds.FirstOrDefault(k => data.Buildings[k].Cost.Local.Count == 0 && KitsWaiting(s, data, st, k) > 0);
        double takes = 0;
        var line = kind == null ? data.Hints.HomeKinds.Where(k => data.Buildings[k].Cost.Local.Count == 0).Select(k => s.Earth!.Depot.FirstOrDefault(x => x.Item == "kit:" + k)).FirstOrDefault(x => x != null) : null;
        if (kind == null)
        {
            takes += s.Earth!.DropSols;
            double earns = s.Sol > 1 ? s.Ledger.MsEarned / s.Sol : 0, lacks = (line?.Price ?? 0) - s.Earth.MsHeld;
            if (line == null) return ship.LandSol - s.Sol <= data.Hints.HomeSavingSols;   // nobody sells one: the player hears of it in time to find another way
            if (lacks > 0) takes += earns > 0 ? lacks / earns : data.Hints.HomeSavingSols;
            kind = line.Item[4..];
        }
        var cost = data.Buildings[kind].Cost;
        takes += cost.CrewHours / Math.Max(1, Math.Min(cost.Crew, s.Crew.Alive - s.Crew.Children)) / hale.WorkHPerSol;
        double ahead = Math.Min(takes, data.Hints.HomeSavingSols) + hale.BedsMarginSols + (SinksBattery(s, f, data, kind) ? hale.BedsPowerSols : 0);
        return ship.LandSol - s.Sol <= ahead;
    }

    /// <summary>Deaths in the forecast that are not just a crew ship with no beds yet, far off: those have their own time (BedsDue).</summary>
    static bool DoomAhead(ForecastSnapshot? f) => f is { DeathsAhead: > 0 } && !CrowdedExplains(f);
}

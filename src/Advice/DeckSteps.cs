using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>
/// What to build next (data/steps.json): the pinned order of a first evening. Each step not done yet is judged like one of Earth's goals (DeckGoals.cs) and
/// stands before them, so HALE-9's card, the first row of what needs you, the glowing key of the build menu and the quick bot all say the same thing. Done is
/// read off the colony itself (it stands, the panels are clean, a drill has its ground): nothing is kept but the check-ups, and what the player built in another order is ticked off too.
/// </summary>
public static partial class Deck
{
    const string StepMark = "step:";
    static bool IsStep(GoalSnap g) => g.Id.StartsWith(StepMark, StringComparison.Ordinal);

    /// <summary>What he says of a goal or a step.</summary>
    static string Of(GoalSnap g, GameData data) => IsStep(g) ? data.Steps.Steps.FirstOrDefault(d => StepMark + d.Id == g.Id)?.Why ?? "" : data.Hale.Goals.GetValueOrDefault(g.Id, "");

    /// <summary>"Step 3 of 15".</summary>
    static string StepAt(GoalNow g, GameData data) => Said(data.Steps.Words["count"], ("n", g.Nr.ToString(Inv)), ("all", data.Steps.Steps.Count.ToString(Inv)));

    /// <summary>How many steps are done, and one. Not the place in the list: he takes them as they can be done, so that jumped back and forth. A wipe and a robot to give come back
    /// (dust falls, a kit lands): they count once something that lasts, further down the list, is done, so the number only goes up.</summary>
    static int StepNr(Look at)
    {
        var all = at.Data.Steps.Steps;
        int n = 0; bool later = false;
        for (int i = all.Count - 1; i >= 0; i--)
        {
            bool comesBack = all[i].Do is "clean" or "robot", done = !comesBack && StepDone(at, all[i]);
            if (done || comesBack && later) n++;
            later |= done;
        }
        return Math.Min(n + 1, all.Count);
    }

    /// <summary>The list still has something to say: a new colony with its own tech map, in its first sols.</summary>
    static bool StepsOn(ColonySnapshot s, GameData data) => s.Sol <= data.Steps.UntilSol && s.Tech is { AllOpen: false } && data.Steps.Steps.Count > 0;

    /// <summary>The steps not done yet, in order: those the player passed over (steps.json passed_after) at the end, and a check-up or a wipe passed over not at all.</summary>
    static List<StepDef> StepsLeft(Look at)
    {
        var all = at.Data.Steps.Steps;
        var done = all.Select(d => StepDone(at, d)).ToArray();
        var left = new List<StepDef>(); var passed = new List<StepDef>();
        for (int i = 0; i < all.Count; i++)
        {
            if (done[i]) continue;
            int later = 0;
            for (int k = i + 1; k < all.Count; k++) if (done[k]) later++;
            if (later < at.Data.Steps.PassedAfter || all[i].Do == "warm" || all[i].Id is "holes" or "drill" or "melter") left.Add(all[i]);   // the water line is never "passed over": one hole short of the drill it would be forgotten
            else if (all[i].Do is not ("check" or "clean")) passed.Add(all[i]);
        }
        left.AddRange(passed);
        left = ByWay(left, at.S.Way);
        // beds with a date go first once their time has come
        return left.OrderBy(d => DueShip(at.S, d) == null).ToList();
    }

    /// <summary>The digger that could be packed up for the ice: one on plain dirt before one on black sand, the newest first.</summary>
    static BuildingSnap? MovableDigger(ColonySnapshot s, GameData data)
        => s.Buildings.Where(b => data.Buildings[b.Kind].Moves && data.Buildings[b.Kind].KitOf == null && DismantleNo(s, b) == null).OrderBy(b => OnRich(s, data, b)).LastOrDefault(b => !OnRich(s, data, b)) ?? s.Buildings.LastOrDefault(b => data.Buildings[b.Kind].Moves && data.Buildings[b.Kind].KitOf == null && DismantleNo(s, b) == null);

    /// <summary>A digger on black sand.</summary>
    static bool OnRich(ColonySnapshot s, GameData data, BuildingSnap b) => data.Buildings[b.Kind] is { RichOn: { } rich } d && Placement.Under(d, rich, b.X, b.Y, b.RotDeg, s.Ground) >= 0;

    /// <summary>Every digger is on dirt, none is left in its crate, and the water only goes down: said while there is still time to find ice and move one.</summary>
    static Need? DiggersRow(ColonySnapshot s, GameData data)
    {
        if (data.OldDiggers || s.Buildings.FirstOrDefault(b => data.Buildings[b.Kind].Moves) == null || s.Buildings.Any(b => data.Buildings[b.Kind].KitOf != null)) return null;
        var drill = data.Buildings.Values.FirstOrDefault(d => d.KitOf != null);
        if (drill == null || KitsWaiting(s, data, Stores(s), drill.Id) > 0 || MovableDigger(s, data) is not { } digs) return null;
        double kg = s.Stores.Where(x => x.Resource == "water_clean").Sum(x => x.Level), sols = (kg - data.Carry.Out("suit_keep_kg")) / data.Carry.Out("water_fall_kg");
        if (sols > data.Carry.Out("digger_warn_sols")) return null;
        bool ice = GroundFor(s, drill.SitsOn);
        var n = new Need("Every digger is on dirt, none on ice", string.Format(Inv, "{0:0} kg of water, about {1:0} sols at this pace. {2}", kg, Math.Max(0, sols), ice ? "Moving one takes about a sol." : "Finding the ice takes days, moving a digger a sol."), sols < 5 ? Tone.Critical : Tone.Warning, "water", digs.Id);
        if (ice) return n with { Verb = "Move a digger there", Press = "move:" + digs.Id + ":" + drill.Id };
        var (_, _, verb, press) = IceWay(s, data);
        return n with { Verb = press != null ? verb : null, Press = press };
    }

    /// <summary>The crew ship this step's beds are for, once it is near enough to push for them (steps.json due). Null: no hurry, or beds enough.</summary>
    static ShipSnap? DueShip(ColonySnapshot s, StepDef d)
        => d.Due is { } due && s.Earth is { } e && e.Ships.Where(x => x.State != ShipState.Down && x.Seats > 0).MinBy(x => x.LandSol) is { } ship && ship.LandSol - s.Sol <= due.PushSols && e.BunksFree < ship.Seats ? ship : null;

    static double StepNeed(ColonySnapshot s, StepDef d) => d.CountGoal is { } cg ? s.Earth!.Goals.FirstOrDefault(x => x.Id == cg)?.Need ?? d.Count : d.Count;
    static int StepUp(Look at, string kind) => at.S.Buildings.Count(b => b.Work == null && Counts(at.Data, b.Kind, kind));

    /// <summary>How many of the list's buildings are being raised now, but for this kind (its panels count as one) and those that only wait for what is still being made.</summary>
    static int StepSites(ColonySnapshot s, GameData data, string but) => s.Buildings.Where(b => b.Kind != but && b.Work is { Down: false } w && (Supplied(w) || data.Buildings[b.Kind].Cost.Local.Any(l => l.Key == data.Carry.Goal?.Good)) && data.Steps.Steps.Any(d => d.Place == b.Kind)).Select(b => b.Kind).Distinct().Count();

    static bool StepDone(Look at, StepDef d)
    {
        var (s, data) = (at.S, at.Data);
        if (d.Place is { } kind) return StepUp(at, kind) >= StepNeed(s, d);
        return d.Do switch
        {
            "check" => StopsLeft(s, data, d).Count == 0,
            "warm" => !s.Buildings.Any(b => b.Warm is { } u && u.Step < u.Steps),
            "clean" => !s.Buildings.Any(b => b.Cleaning != null),
            "survey" => IceKnown(s, data) || s.Scout is not { NearHints: > 0 } || !s.Vehicles.Any(v => v.Radar > 0),   // nothing to look for near this base, or nothing to look with
            "radar" => IceToProve(s) != null || CorePending(s) != null || IceKnown(s, data) || s.Scout is not { NearHints: > 0 } || !s.Vehicles.Any(v => v.Radar > 0),
            "robot" => EarthKit(data) is not { } kit || SetsFree(s, data, kit) == 0 || RobotJobs(s, data, kit).Count == 0,   // none left to give, or nothing to give it to
            "fit" => s.Buildings.Any(b => b.Kind == d.Node && b.Work == null && UpgradeRows(s, data, b).Any(r => r.Def.Id == d.Exp && r.Fitted)),
            "research" => s.Tech!.Nodes.FirstOrDefault(x => x.Id == d.Node) is not { } rn || rn.Known,
            "make" => s.Stocks.Any(x => x.Resource == d.Make && x.EverMade),
            _ => s.Tech!.Experiments.FirstOrDefault(x => x.Id == d.Exp) is not { } x || x.Why is LabWhy.Done or LabWhy.Sending || s.Tech!.Selfs.Any(r => r.Job == "exp:" + x.Id),   // one that runs by itself asks for nothing more
        };
    }

    /// <summary>The steps not done yet, each judged.</summary>
    static IEnumerable<GoalNow> StepsNow(Look at, Purse purse, IReadOnlyList<Need> rows)
    {
        var (s, data) = (at.S, at.Data);
        if (!StepsOn(s, data)) yield break;
        bool all = true;   // every step before this one is a site already
        foreach (var d in StepsLeft(at))
        {
            bool upToHere = all;
            all &= d.Place == null || at.Placed.GetValueOrDefault(d.Place) >= StepNeed(s, d);
            var g = new GoalSnap(StepMark + d.Id, d.Label, 0, GoalState.Open, double.NaN, 0, 1, "");
            GoalNow Is(GoalStep step, string? building = null, string why = "") => new(g, step, why, null, building);
            GoalNow Do(string verb, string press, string why = "") => new(g, GoalStep.Do, why, new Need("", "", Tone.Notice, "goals", null) { Verb = verb, Press = press }, null);
            if (s.Sol < d.FromSol || d.Place is "smelter" or "regolith_digger" && StormNow(s) is { } st && s.Sol >= st.StartSol - 2.5 && s.Sol < st.EndSol - 0.3) yield return Is(GoalStep.Later);   // nothing for a machine that would only rest
            else if (d.After is { } first && !StepDone(at, data.Steps.Steps.First(x => x.Id == first))) yield return Is(GoalStep.Later);
            else if (d.LabAfter is { } lead && s.Way == "lab" && data.Steps.Steps.First(x => x.Id == lead).Place is { } first2 && at.Placed.GetValueOrDefault(first2) < 1) yield return Is(GoalStep.Later);
            else if (d.AfterCore && CorePending(s) != null) yield return Is(GoalStep.Later);
            // two sites at a time, the next step comes when one of them stands: there is always a next thing to choose
            else if (d.Place is { } pk && at.Placed.GetValueOrDefault(pk) < StepNeed(s, d) && (s.Buildings.Count(b => b.Kind == pk && b.Work is { Down: false }) >= data.Steps.RowOf || StepSites(s, data, pk) >= data.Steps.OpenSites)) yield return Is(GoalStep.Later);
            else if (d.Place is { } tool && data.Buildings[tool].KitOf != null && at.Placed.GetValueOrDefault(tool) < StepNeed(s, d) && at.Kits(tool) == 0 && MovableDigger(s, data) is { } digs)
                yield return Do("Move a digger there", "move:" + digs.Id + ":" + tool, "Both diggers dig dirt. Pack one up, it takes the drill there. About a sol.");
            else if (d.Place is { } kind)
            {
                double need = StepNeed(s, d);
                var ship = DueShip(s, d);
                var now = Judge(at, purse, g with { Need = need, Have = StepUp(at, kind) }, new GoalDef(g.Id, d.Label, 0, kind, (int)need, null, 0, 0, 0), rows, upToHere, ship != null || data.Buildings[kind].IsHome);   // skeleton: real beds are for the four who are here, they need no ship on its way
                if (ship != null && now.Step is GoalStep.Do or GoalStep.Going)
                {
                    yield return DueStep(s, d, now, ship);
                    continue;
                }
                // short of what is still being dug: the site can be laid out all the same, and takes the rest as it comes
                // (in the one line the card always shows, with the machine that has to keep going meanwhile)
                string? later = now.Step == GoalStep.Do && now.Row?.Press == "place:" + kind ? ComesLater(s, data, data.Buildings[kind]) : null, seat = later != null || now.Step == GoalStep.Going ? Unseated(s, data, kind) : null;
                if (kind == "regolith_panel" && now.Step == GoalStep.Do && StormNow(s) is { } dark && s.Sol >= dark.StartSol && s.Sol < dark.EndSol - 0.5)
                    yield return now with { Why = $"Hardly any sun now, so no power from it before sol {SolDay(s, dark.EndSol)}. Work for idle hands, in a suit." };
                else yield return seat != null ? now with { Why = Said(data.Steps.Words[later != null ? "early_seat" : "keep_seat"], ("kind", KindWord(data, seat).Split(' ')[^1])) }
                    : later != null ? now with { Why = Said(data.Steps.Words["early"], ("what", later)) } : now;
            }
            else if (d.Do == "check")
            {
                var left = StopsLeft(s, data, d);
                g = g with { Need = left.Count + d.Stops.Count(x => s.Tech!.Checked.Contains(x.Kind)), Have = d.Stops.Count(x => s.Tech!.Checked.Contains(x.Kind)) };
                string read = s.Tech!.Checked.Count > 0 ? d.Stops.FirstOrDefault(x => x.Kind == s.Tech.Checked[^1]).Said ?? "" : "";
                if (read.Length > 0) read = Read(s, read);
                int go = CheckTrip(s, data, "check:" + d.Id).Count;
                yield return go > 0 ? Do(SendWord(data, go), "check:" + d.Id, read) : Is(left.Any(b => SentTo(s, b)) ? GoalStep.Going : GoalStep.Wait, null, read);
            }
            else if (d.Do == "warm")
            {
                // the reactor's first start: a look at it, each time it has settled at a step
                if (s.Buildings.FirstOrDefault(b => b.Warm is { CheckDue: true }) is not { } hot) { yield return Is(GoalStep.Later); continue; }
                string why = Said(d.Why, ("at", Third(hot.Warm!.Step, hot.Warm.Steps)), ("next", Third(hot.Warm.Step + 1, hot.Warm.Steps)));
                string press = "check:@" + hot.Id;
                yield return CheckTrip(s, data, press).Count > 0 ? Do(d.Verb ?? SendWord(data, 1), press, why) : Is(SentTo(s, hot) ? GoalStep.Going : GoalStep.Wait, hot.Id, why);
            }
            else if (d.Do == "clean")
            {
                var dusty = s.Buildings.Where(b => b.Cleaning != null).ToList();
                string why = Said(d.Why, ("pct", (dusty.Average(b => b.Dust) * 100).ToString("0", Inv)));
                bool sent = dusty.Any(b => b.Cleaning!.Crew > 0 || SentTo(s, b));
                int go = sent ? 0 : CleanTrips(s).Trips.Count(t => t.Who.Doing != CrewDoing.Sleeping);
                yield return go > 0 ? Do(SendWord(data, go), "clean:", why) : Is(sent ? GoalStep.Going : GoalStep.Wait, null, why);
            }
            else if (d.Do is "survey" or "radar")
            {
                var (step, why, verb, press) = IceWay(s, data);
                yield return press != null ? Do(verb!, press, why) : Is(step, null, why);
            }
            else if (d.Do == "robot") yield return Do(d.Verb ?? d.Label, "robots:", RobotWhy(s, data, d));
            else if (d.Do == "research")
            {
                string job = "node:" + d.Node, lab = s.Buildings.FirstOrDefault(b => data.Buildings.TryGetValue(b.Kind, out var bd) && bd.Parts.Any(p => p.Law == "lab_bench"))?.Id ?? "";
                var why = s.Tech!.Nodes.First(x => x.Id == d.Node).Research;
                yield return why == LabWhy.Running ? Is(GoalStep.Going, lab, LabLine(s, data) is { } on ? on.Replace("LAB · ", "") + "." : "") : why == LabWhy.Ok ? Do(d.Verb ?? d.Label, "lab:" + job, d.Why) : Is(GoalStep.Later);
            }
            else if (d.Do == "fit")
            {
                var on = s.Buildings.FirstOrDefault(b => b.Kind == d.Node && b.Work == null);
                var fit = on == null ? null : UpgradeRows(s, data, on).FirstOrDefault(r => r.Def.Id == d.Exp);
                yield return fit == null ? Is(GoalStep.Later) : fit.Job ? Is(GoalStep.Going, on!.Id, FitJob(s, data, on) is { } job && Why.Site(job, s) is { } w && w.StartsWith("waiting", StringComparison.Ordinal) ? Sentence(w) : data.Hale.Card["crew_on_it"]) : fit is { No: null, Press: { } fp } ? Do(d.Verb ?? d.Label, fp, d.Why) : Is(GoalStep.Later);
            }
            else if (d.Do == "make")
            {
                // the shop that makes it stands: one press puts it before everything else it makes
                var shop = s.Buildings.FirstOrDefault(b => b.Work == null && data.Buildings.TryGetValue(b.Kind, out var bd) && Makes(bd, d.Make!));
                var item = s.Stocks.FirstOrDefault(x => x.Resource == d.Make);
                yield return shop == null || item == null ? Is(GoalStep.Later) : item.First ? Is(shop.Off ? GoalStep.Wait : GoalStep.Going, shop.Id) : Do(d.Verb ?? d.Label, "first:" + d.Make);
            }
            else if (d.Do == "test" && s.Tech!.Experiments.FirstOrDefault(x => x.Id == d.Exp) is { } x)
            {
                if (x.Why == LabWhy.Running) yield return Is(GoalStep.Going, s.Buildings.FirstOrDefault(b => data.Buildings.TryGetValue(b.Kind, out var bd) && bd.Parts.Any(p => p.Law == "lab_bench"))?.Id);
                else yield return x.Why == LabWhy.Ok ? Do(x.FetchKg <= 0 && data.Tech.Experiments.Any(e => e.Id == x.Id && e.FetchKg > 0) ? data.Steps.Words["soil_verb"] : d.Verb ?? d.Label, "lab:exp:" + x.Id + (x.FetchKg > 0 && FetchHands(s, data).FirstOrDefault() is { } who ? "@" + who.Index.ToString(Inv) : ""), x.FetchKg <= 0 && data.Tech.Experiments.Any(e => e.Id == x.Id && e.FetchKg > 0) ? data.Steps.Words["soil_here"] : "") : Is(GoalStep.Later);
            }
        }
    }

    /// <summary>Beds whose time has come: the date, and past it what he thinks of that, with hands for a site nobody is at.</summary>
    static GoalNow DueStep(ColonySnapshot s, StepDef d, GoalNow now, ShipSnap ship)
    {
        var due = d.Due!;
        double left = ship.LandSol - s.Sol;
        bool late = left <= due.LateSols, going = now.Step == GoalStep.Going;
        string Say(string words) => Said(words, ("n", ship.Seats.ToString(Inv)), ("sol", ship.LandSol.ToString("0", Inv)));
        now = now with { Due = true, Left = left, Late = late ? due.LateTitle : null };
        // on the way to it the first line may be something else (the gas for its rooms): that stays, what comes after it says the date
        if (!going) return now with { Why = late ? Say(due.Late) : now.Why.Length > 0 && now.Row?.Press != "place:" + d.Place ? now.Why : Say(due.Push) };
        if (!late) return now;
        return now with { Why = Say(due.LateGoing), Row = s.Buildings.FirstOrDefault(b => b.Id == now.BuildingId) is { Work.Crew: 0 } site && Hands(s, site).Count > 0
            ? new Need("", "", Tone.Notice, "crew", site.Id) { Verb = "Send hands to the " + Low(site.Name), Press = "crewto:" + site.Id } : null };
    }

    static string SendWord(GameData data, int n) => n == 1 ? data.Steps.Words["send_one"] : Said(data.Steps.Words["send_many"], ("n", n.ToString(Inv)));

    /// <summary>What he adds under a step's reason: what an earlier step still waits for while the crew get on with this one, or that there are more machines than hands.</summary>
    static string StepAside(ColonySnapshot s, GameData data, GoalBoard board, GoalNow now)
    {
        if (!IsStep(now.Goal)) return "";
        var w = data.Steps.Words;
        foreach (var g in board.Open)
        {
            if (g == now || g.Step != GoalStep.Wait || !IsStep(g.Goal) || data.Steps.Steps.FirstOrDefault(d => StepMark + d.Id == g.Goal.Id)?.Place is not { } kind || !data.Buildings.TryGetValue(kind, out var def)) continue;
            var stock = Stores(s);
            double Has(string res) => stock.TryGetValue(res, out var x) ? x.Level : 0;
            var l = def.Cost.Local.Where(x => Has(x.Key) < x.Value).OrderBy(x => Has(x.Key) / x.Value).FirstOrDefault();
            if (l.Key != null) return Said(w["waits"], ("kind", KindWord(data, kind)), ("have", Has(l.Key).ToString("#,0", Inv)), ("need", l.Value.ToString("#,0", Inv)), ("what", Why.Res(s.Labels, l.Key)));
        }
        int people = s.Crew.Alive - s.Crew.Children, seats = s.Buildings.Where(b => b.Work == null && !b.Off).Sum(b => b.SeatsToMan);
        return seats > people ? Said(w["turns"], ("people", people.ToString(Inv)), ("seats", seats.ToString(Inv))) : "";
    }

    /// <summary>The machine that makes what this building (or its site) is still short of, when nobody is seated there for good: whoever builds leaves it, and it stands still. Null: no such thing.</summary>
    static string? Unseated(ColonySnapshot s, GameData data, string kind)
    {
        var site = s.Buildings.FirstOrDefault(b => b.Kind == kind && b.Work is { Down: false })?.Work;
        foreach (var l in data.Buildings[kind].Cost.Local)
        {
            double have = (s.Stores.FirstOrDefault(x => x.Resource == l.Key)?.Level ?? 0) + (site?.Materials.Where(m => m.Resource == l.Key).Sum(m => m.HaveKg + m.CarriedKg) ?? 0);
            if (have >= l.Value - 1e-6) continue;
            var makers = s.Buildings.Where(b => b.Work == null && b.OperateSeats > 0 && data.Buildings.TryGetValue(b.Kind, out var m) && Makes(m, l.Key)).ToList();
            if (makers.Count > 0 && makers.All(b => b.Rounds == null && !b.NoPower) && !s.Colonists.Any(c => c.Alive && c.SeatId != null && makers.Any(b => b.Id == c.SeatId))) return makers[0].Kind;
        }
        return null;
    }

    // ---- check-ups ---------------------------------------------------------------------------------------------------

    static bool AtHand(CrewMemberSnap c) => c.Alive && !c.Child && !c.Sick && !c.HasOrder && double.IsNaN(c.OffTillS) && c.Doing is not (CrewDoing.Sleeping or CrewDoing.Driving);

    /// <summary>Somebody has the player's order to this building.</summary>
    static bool SentTo(ColonySnapshot s, BuildingSnap b) => s.Colonists.Any(c => c.Alive && c.HasOrder && !c.ToSpot && c.OrderAt is { } o && Math.Abs(o.X - b.X) + Math.Abs(o.Y - b.Y) < 0.5);

    /// <summary>What nobody has looked over yet: the first building standing of each stop's kind.</summary>
    static List<BuildingSnap> StopsLeft(ColonySnapshot s, GameData data, StepDef d) => d.Stops.Where(x => s.Tech?.Checked.Contains(x.Kind) != true)
        .Select(x => s.Buildings.FirstOrDefault(b => b.Work == null && Counts(data, b.Kind, x.Kind))).OfType<BuildingSnap>().ToList();

    /// <summary>"a third", "two thirds", "full power".</summary>
    static string Third(int step, int of) => step >= of ? "full power" : of == 3 ? (step == 1 ? "a third" : "two thirds") : $"{step} of {of}";

    /// <summary>The stops of every check-up that are still open, and every reactor that waits for a look: what Check-up at the bottom right sends people to. With none left it is the same
    /// round again, for who wants to know.</summary>
    public static List<BuildingSnap> CheckRound(ColonySnapshot s, GameData data, out bool due)
    {
        var steps = data.Steps.Steps.Where(d => d.Do == "check").ToList();
        var list = s.Buildings.Where(b => b.Warm is { CheckDue: true }).ToList();
        if (StepsOn(s, data)) list.AddRange(steps.SelectMany(d => StopsLeft(s, data, d)));
        due = list.Count > 0;
        if (!due) list = steps.SelectMany(d => d.Stops).Select(x => s.Buildings.FirstOrDefault(b => b.Work == null && Counts(data, b.Kind, x.Kind))).OfType<BuildingSnap>().ToList();
        return list.Distinct().ToList();
    }

    /// <summary>A check-up's button: "check:STEP" and "check:all" send one person to each stop nobody has been sent to, as far as there are free hands, "check:@BUILDING" one to that building.</summary>
    public static IReadOnlyList<(CrewMemberSnap Who, BuildingSnap At)> CheckTrip(ColonySnapshot s, GameData data, string press)
    {
        bool held = OutsideHeld(s);
        IEnumerable<BuildingSnap> stops;
        if (press == "check:all") stops = CheckRound(s, data, out _);
        else if (press.StartsWith("check:@", StringComparison.Ordinal)) stops = s.Buildings.Where(b => b.Id == press[7..] && b.Work == null);
        else if (!held && data.Steps.Steps.FirstOrDefault(d => "check:" + d.Id == press) is { } step) stops = StopsLeft(s, data, step);
        else return Array.Empty<(CrewMemberSnap, BuildingSnap)>();
        // whoever is at hand, the worn out last
        var free = s.Colonists.Where(AtHand).ToList();
        var trip = new List<(CrewMemberSnap, BuildingSnap)>();
        foreach (var b in stops.Where(b => !SentTo(s, b) && (b.Indoor || !held)))
        {
            if (free.Where(c => b.Indoor || !HoursUp(c)).OrderBy(c => c.Rested < WarnRested).FirstOrDefault() is not { } who) continue;
            free.Remove(who); trip.Add((who, b));
        }
        return trip;
    }

    /// <summary>The Check key of one building's card: what it says, whether it can be pressed, and whether a check is due (its lamp).</summary>
    public static (string Tip, bool Can, bool Due) CheckLever(ColonySnapshot s, GameData data, BuildingSnap b)
    {
        bool due = b.Warm is { CheckDue: true } || StepsOn(s, data) && data.Steps.Steps.Any(d => d.Do == "check" && StopsLeft(s, data, d).Any(x => x.Id == b.Id));
        if (SentTo(s, b)) return ("Somebody is on the way to it", false, due);
        string look = b.Warm is { } up ? up.CheckDue ? "It has settled. Somebody looks at it and it takes the next step" : double.IsNaN(up.CheckInH) ? "On its way to full power, it needs no more checks. Somebody can look all the same"
            : string.Format(Inv, "Too early: it takes the next step after a check in {0:0} h or later. Somebody can look all the same", Math.Ceiling(up.CheckInH)) : due ? "Nobody has looked at it yet. Somebody goes there and tells you how it is" : "Somebody goes there and tells you how it is";
        bool can = CheckTrip(s, data, "check:@" + b.Id).Count > 0;
        return (can ? look : OutsideHeld(s) && !b.Indoor ? "Nobody goes outside now" : "Nobody is free to go now", can, due);
    }

    /// <summary>Check-up at the bottom right: the same for everything that waits for a look.</summary>
    public static (string Tip, bool Can, bool Due) CheckAllLever(ColonySnapshot s, GameData data)
    {
        var round = CheckRound(s, data, out bool due);
        string names = string.Join(", ", round.Select(b => Low(b.Name)));
        int go = CheckTrip(s, data, "check:all").Count;
        string send = $"Send {(go == 1 ? "1 person" : go + " people")}";
        return (round.Count == 0 ? "Nothing to look at" : go == 0 ? round.Any(b => SentTo(s, b)) ? "They are on their way" : "Nobody is free to go now"
            : due ? $"{send} to look at what nobody has checked yet: {names}" : $"Everything was checked. {send} round again: {names}", go > 0, due);
    }

    /// <summary>What somebody sent to look at a building found there, for the toast; null: their order was something else.</summary>
    public static string? CheckFound(ColonySnapshot s, GameData data, CrewMemberSnap c, OrderEndSnap e)
    {
        if (e is not { Why: OrderEndWhy.Done, Job: CrewJob.Go, BuildingId: { } id } || s.Buildings.FirstOrDefault(b => b.Id == id) is not { Work: null } b) return null;
        string said = data.Steps.Steps.SelectMany(d => d.Stops).FirstOrDefault(x => Counts(data, b.Kind, x.Kind)).Said is { Length: > 0 } read ? Read(s, read)
            : b.Warm is { } up ? string.Format(Inv, up.StepInH > 0 ? "Reactor checked: on its way to {0}." : "Reactor looked at: it still has to settle at {0}.", Third(up.Step, up.Steps))
            : Sentence(Why.Line(b, s.Cuts)) + (b.Wear.MinBy(w => w.Condition) is { } w ? string.Format(Inv, ", condition {0:0}%.", w.Condition * 100) : ".");
        return $"{FirstName(c.Name)}: {said}";
    }

    static string Read(ColonySnapshot s, string words) => Said(words, ("o2", s.Air.Count > 0 ? s.Air[0].O2Kpa.ToString("0", Inv) : "0"), ("water", s.Stores.Where(x => x.Resource == "water_clean").Sum(x => x.Level).ToString("#,0", Inv)), ("battery", (s.BatteryFrac * 100).ToString("0", Inv)));

    /// <summary>What the player reads after sending them.</summary>
    public static string CheckToast(IReadOnlyList<(CrewMemberSnap Who, BuildingSnap At)> trip)
        => trip.Count == 0 ? "Nobody is free to go now" : string.Join(" · ", trip.Select(t => $"{FirstName(t.Who.Name)}: {Low(t.At.Name)}"));

    // ---- the first ice -----------------------------------------------------------------------------------------------

    static bool GroundFor(ColonySnapshot s, string? groundKind) => groundKind == null || s.Ground.Any(g => g.Kind == groundKind);
    static bool IceKnown(ColonySnapshot s, GameData data) => data.Buildings.Values.Any(d => d.SitsOn != null && GroundFor(s, d.SitsOn));

    /// <summary>What the radar found near the base and no core has proved yet, the nearest first.</summary>
    static FoundDepositSnap? IceToProve(ColonySnapshot s)
    {
        if (s.Buildings.FirstOrDefault(b => b.Indoor) is not { } home) return null;
        return s.Scout?.Found.Where(f => f.ByRadar && f.Near && f.Core == IceCoreStage.None).MinBy(f => (f.X - home.X) * (f.X - home.X) + (f.Y - home.Y) * (f.Y - home.Y));
    }

    /// <summary>How the ice near the base is found: the rover round the circles, then people for a core of what its radar saw. Press null: nothing to press now.</summary>
    static (GoalStep Step, string Why, string? Verb, string? Press) IceWay(ColonySnapshot s, GameData data)
    {
        var w = data.Steps.Words;
        if (CorePending(s) is { } core)
            return CoreAt(s, data, core) is var now && now.Press is { } help && Lock(s, help["place:".Length..]) == null ? (GoalStep.Do, now.Why, now.Verb, help) : (now.Goes ? GoalStep.Going : GoalStep.Wait, now.Why, null, null);
        if (IceToProve(s) is { } f)
            return IceGoers(s, f.X, f.Y, FindReach(s, f)).Count > 0 || s.Vehicles.Any(v => v.HolesAt == f.Index) ? (GoalStep.Going, f.HolesWanted > 0 ? $"{HolesSo(f)}. They are out there, drilling." : w["core_out"], null, null)
                : s.IceHunt is { } hunt && hunt.Deposit == f.Index ? (GoalStep.Going, hunt.Keep ? $"{HolesSo(f)}. They go by themselves, by daylight." : $"{HolesSo(f)}. {HuntWaits(s, data, f)}.", null, null)
                : CoreNo(s, data, f) == null ? (GoalStep.Do, f.HolesWanted > 0 && f.Bores.Count > 0 ? $"The last hole: {Low1(BoreWord(f.Bores[^1].Worth))}. {HolesSo(f)}, then the drill can stand there. " + (f.Bores[^1].Worth == 0 ? "They go back to the better ice next." : f.Bores[^1].Worth >= 2 ? "More of that is near." : "The ice is somewhere thicker.") : f.HolesWanted > 0 ? Said(w["holes"], ("n", f.Holes.ToString(Inv)), ("all", f.HolesWanted.ToString(Inv))) : w["found"], SendWord(data, data.Steps.CorePeople), CorePress(f)) : (GoalStep.Wait, w["found_wait"], null, null);
        if (s.Vehicles.Any(v => v.Radar > 0 && v.Trip == VehicleTrip.Survey)) return (GoalStep.Going, w["radar_out"], null, null);
        int left = s.Scout?.NearLeft ?? 0;
        string missed = left == 0 || left == s.Scout!.NearHints ? "" : left == 1 ? w["missed_last"] : Said(w["missed"], ("n", left.ToString(Inv)));
        return SurveyVehicle(s, data) is { } v ? (GoalStep.Do, missed, Said(w["send_rover"], ("rover", Low(v.Name))), "survey:" + v.Id)
            : s.Vehicles.Any(v => v.Radar > 0 && v.KeepSurvey) ? (GoalStep.Going, "The rover goes by itself, by daylight.", null, null)
            : s.Vehicles.FirstOrDefault(v => v.Radar > 0 && !v.KeepsToTracks && v.Docked && !v.Moving && v.Trip == VehicleTrip.None && v.OpenHintM <= Math.Min(v.DawnBatteryM, v.DawnDarkM) * data.Hints.SurveyReachShare) is { } dawn && s.LocalHour > 12 ? (GoalStep.Do, (missed.Length > 0 ? missed + " " : "") + "Too late today: it leaves at first light.", Said(w["send_rover"], ("rover", Low(dawn.Name))), "survey:" + dawn.Id)
            : (GoalStep.Wait, missed.Length > 0 ? missed : w["rover_wait"], null, null);
    }

    /// <summary>"2 of 14 holes" while the ice near the base is being proved, null otherwise.</summary>
    public static string? HolesNow(ColonySnapshot s) => IceToProve(s) is { HolesWanted: > 0 } f ? HolesSo(f) : null;

    static string CorePress(FoundDepositSnap f) => "core:" + f.Index.ToString(Inv);

    /// <summary>Who has the player's order to stand inside this circle: on their way there, or at it.</summary>
    static List<CrewMemberSnap> IceGoers(ColonySnapshot s, double x, double y, double r)
        => s.Colonists.Where(c => c.Alive && c.ToSpot && c.OrderAt is { } o && (o.X - x) * (o.X - x) + (o.Y - y) * (o.Y - y) <= r * r).ToList();

    /// <summary>How near its middle somebody has to stand for their core to count (m).</summary>
    static double FindReach(ColonySnapshot s, FoundDepositSnap f) => f.Near ? Math.Max(f.RadiusM, s.Scout?.CoreReachM ?? 0) : f.RadiusM;

    /// <summary>Why nobody can go for a core of this find now, or null when they can: HALE-9's button and the find's own card ask here.</summary>
    static string? CoreNo(ColonySnapshot s, GameData data, FoundDepositSnap f)
    {
        double far = BaseFar(s, f.X, f.Y);
        return far > data.Steps.CoreWalkM ? $"Too far to walk there and back: {FarWords(far)}"
            : s.Flare is { Active: true } ? "Nobody goes outside in a flare"
            : OutsideHeld(s) ? "Nobody goes that far out in this storm"
            : null;   // too late, too early, nobody free: they go as soon as they can (Sim/IceHunt.cs)
    }

    /// <summary>A row whose button places what stands on ice, with no ice on the map yet: finding it comes first. Null: it has its ground, or needs none.</summary>
    static Need? NeedsIce(Look at, Need n)
    {
        if (n.Press is not { } p || !p.StartsWith("place:", StringComparison.Ordinal) || !at.Data.Buildings.TryGetValue(p[6..], out var d) || GroundFor(at.S, d.SitsOn)) return null;
        var (_, why, verb, press) = IceWay(at.S, at.Data);
        return n with { Verb = press != null ? verb : null, Press = press, Detail = why.Length > 0 ? why : n.Detail };
    }

    static bool OutsideHeld(ColonySnapshot s) => StormNow(s) is { OutsideHold: true } || s.Flare is { Active: true };

    /// <summary>Does a building count as this kind: it is one, or it was built over one.</summary>
    static bool Counts(GameData data, string has, string kind)
    {
        for (string? k = has; k != null; k = data.Buildings.TryGetValue(k, out var d) ? d.Upgrades : null) if (k == kind) return true;
        return false;
    }

    /// <summary>Who goes for the core.</summary>
    static IReadOnlyList<CrewMemberSnap> CoreHands(ColonySnapshot s, GameData data) => s.Colonists.Where(AtHand).Where(c => !HoursUp(c) && double.IsNaN(c.OffTillS)).OrderBy(c => c.Rested < WarnRested).Take(data.Steps.CorePeople).ToList();

    /// <summary>The core's button ("core:DEPOSIT"): who goes and where each of them stands, a few steps apart on the ice.</summary>
    public static IReadOnlyList<(int Colonist, string Name, double X, double Y)> CoreTrip(ColonySnapshot s, GameData data, string press)
    {
        if (!press.StartsWith("core:", StringComparison.Ordinal) || s.Scout?.Found.FirstOrDefault(f => f.Index.ToString(Inv) == press[5..]) is not { } ice) return Array.Empty<(int, string, double, double)>();
        return CoreHands(s, data).Select((c, i) => (c.Index, FirstName(c.Name), ice.X + 2.5 * i, ice.Y)).ToList();
    }

    /// <summary>What the player reads after sending them.</summary>
    public static string CoreToast(IReadOnlyList<(int Colonist, string Name, double X, double Y)> trip)
        => trip.Count == 0 ? "Nobody is free to go now" : $"{And(trip.Select(t => t.Name).ToList())}: off to drill an ice core";
}

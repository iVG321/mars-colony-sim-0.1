using System.Globalization;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>A why card: a title, the plain why line, and the lines under it.</summary>
public sealed record Card(string Title, string Why, IReadOnlyList<string> Lines);

/// <summary>Why cards for a clicked building or colonist, read from the snapshot only.</summary>
public static class Cards
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static Card Building(ColonySnapshot s, BuildingSnap b)
    {
        var cuts = s.Cuts.Where(c => c.BuildingId == b.Id).ToList();
        var lines = new List<string>();
        string band = Why.Band(s, b.Band);
        if (b.BumpedBand is { } bb)
            lines.Add(b.Band == "life_support"
                ? $"Priority: {band} for its life support; {Why.Band(s, bb)} for the rest{BumpText(b.Bump)}"
                : $"Priority: {Why.Band(s, bb)}{BumpText(b.Bump)}");
        else lines.Add($"Priority: {band}, always first");
        foreach (var c in cuts)
            lines.Add(string.Format(Inv, "Cut: {0} {1} got {2} of {3}", c.Part, Why.Res(s.Labels, c.Resource), Rate(c.Resource, c.GotPerS), Rate(c.Resource, c.AskedPerS)));
        foreach (var f in b.Flows.Where(f => f.PerS > 0).OrderByDescending(f => f.Resource == "power"))
            lines.Add($"+ {Rate(f.Resource, f.PerS)} {Res(s.Labels, f)}  ({f.Part})");
        foreach (var f in b.Flows.Where(f => f.PerS < 0).OrderByDescending(f => f.Resource == "power"))
            lines.Add($"- {Rate(f.Resource, -f.PerS)} {Res(s.Labels, f)}  ({f.Part})");
        foreach (var st in b.Stores)
            lines.Add(st.Resource == "power"
                ? string.Format(Inv, "Holds {0:0.0} of {1:0} kWh ({2:0}%)", st.Level / 3.6e6, st.Capacity / 3.6e6, st.Capacity > 0 ? st.Level / st.Capacity * 100 : 0)
                : s.Labels.TryGetValue(st.Resource, out var lb) && lb.PieceKg > 0 ? "Holds " + Why.Amount(s.Labels, st.Resource, st.Level)
                : double.IsPositiveInfinity(st.Capacity) ? string.Format(Inv, "Holds {0:0.0} kg {1}", st.Level, Why.Res(s.Labels, st.Resource))
                : string.Format(Inv, "Holds {0:0.0} of {1:0} kg {2}", st.Level, st.Capacity, Why.Res(s.Labels, st.Resource)));
        if (b.Flows.Count == 0 && b.Stores.Count == 0 && !b.Off) lines.Add("Nothing going on right now");
        if (b.Heat is { } v)
        {
            lines.Add(string.Format(Inv, "Temperature {0} (outside {1}); heaters hold {2} (life support) and {3} (homes), the radiator sheds over {4}",
                Why.C(v.TempK), Why.C(v.OutsideK), Why.C(v.LifeSupportFloorK), Why.C(v.ComfortFloorK), Why.C(v.CoolAboveK)));
            lines.Add(string.Format(Inv, "Heat in: machines {0:0.00} kW, crew {1:0.00} kW ({2}), heater {3:0.00} of {4:0.00} kW asked (life support) + {5:0.00} of {6:0.00} kW (comfort)",
                v.MachinesW / 1000, v.CrewW / 1000, v.Crew, v.HeaterLsW / 1000, v.HeaterLsAskW / 1000, v.HeaterComfortW / 1000, v.HeaterComfortAskW / 1000));
            if (v.Piped) lines.Add(string.Format(Inv, "Reactor heat through the pipe: {0:0.00} kW", v.PipeW / 1000));
            lines.Add(string.Format(Inv, "Heat out: walls {0:0.00} kW (U x A {1:0.0} W/K), radiator {2:0.00} of {3:0.00} kW wanted ({4:0.00} kW at most)",
                v.WallsW / 1000, v.UaWPerK, v.RadiatorW / 1000, v.RadiatorWantW / 1000, v.RadiatorCapW / 1000));
        }
        if (b.Radiator is { } rad)
            lines.Add(string.Format(Inv, "Radiator: sheds {0:0.0} of {1:0.0} kW of waste heat{2}", rad.ShedW / 1000, rad.CapacityW / 1000, rad.Capped ? " (at its limit: the output is held to it)" : ""));
        if (b.Radiator is { PipeM: > 0 } pipe)
            lines.Add(string.Format(Inv, "Heat pipe, {0:0} m: {1:0.0} kW reach the base, its rooms take {2:0.0}; {3:0.0} kW lost on the way", pipe.PipeM, pipe.PipeW / 1000, pipe.ToBaseW / 1000, pipe.PipeLossW / 1000));
        foreach (var w in b.Wear)
            lines.Add(string.Format(Inv, "{0}: condition {1:0}%, output {2:0}%, {3}; a repair takes {4:0} kg of spares{5}", w.Part, w.Condition * 100, w.Output * 100,
                w.Broken ? "broken" : Deck.WearLeft(w, "breaks in {0:0.0} sols at today's run") ?? "idle, not wearing",
                w.SparesKg, w.Repair != null ? $" ({Why.Repair(w)})" : ""));
        if (b.Lock is { } lk)
        {
            lines.Add("The crew climb into the suits from indoors, through the pack: the dust stays out and the air stays in");
            lines.Add(string.Format(Inv, "Suitports: {0} of {1} cycling, {2} waiting behind them, {3:0} min a cycle; {4} cycles since landing", lk.Cycling, lk.Ports, lk.Waiting, lk.CycleS / 60, lk.Done));
        }
        if (b.Ground is { } gr)
            lines.Add(string.Format(Inv, "{0}: {1:0.0} of {2:0.0} t {3} left in the patch", gr.Name, gr.LeftKg / 1000, gr.CapKg / 1000, Why.Res(b.Labels, gr.Yield)));
        if (b.Cleaning != null || b.Dust < 1)
            lines.Add(string.Format(Inv, "Dust: {0:0}% of its output left{1}", b.Dust * 100, b.Cleaning != null ? $" ({Why.Clean(b.Cleaning)})" : ""));
        return new Card($"{b.Name}  ({b.Id})", Why.Line(b, cuts), lines);
    }

    public static Card Colonist(ColonySnapshot s, CrewMemberSnap c)
    {
        var byId = s.Buildings.ToDictionary(b => b.Id);
        string Name(string id) => byId.TryGetValue(id, out var b) ? b.Name : id;
        string jobFor = Name(c.JobFor ?? c.GoalId);
        string doing = Deck.ErrandDoing(s, c) is { } errand ? errand + (c.Outside ? " (suited)" : "") : c.Doing switch
        {
            CrewDoing.Driving => Deck.VehicleOf(s, c) is { } ride ? $"Aboard the {ride.Name} (suited): pick it to give it orders" : "Aboard a vehicle (suited)",
            CrewDoing.Dead => $"Dead, by {Name(c.AtId)}",
            CrewDoing.Sleeping => $"Asleep in {Name(c.AtId)}",
            CrewDoing.Indoors => c.Job == CrewJob.Go ? $"At {Name(c.AtId)}, as you said" : Deck.Idle(c) ? $"Nothing to do, in {Name(c.AtId)}" : $"Off duty in {Name(c.AtId)}",
            CrewDoing.Chore when c.Job == CrewJob.Patch => $"Fetching a patch kit from the cargo pad for {jobFor} (suited)",
            CrewDoing.Chore => c.ToSpot ? (c.SurveyShare >= 1 ? "Surveyed this spot for ice (suited): back when the stay is up" : c.SurveyShare >= 0 ? $"Surveying for ice here (suited): {c.SurveyShare * 100:0}%" : "At the spot you sent them to (suited)") : c.Job == CrewJob.Go ? $"At {Name(c.AtId)}, as you said (suited)" : $"Checking {Name(c.AtId)} (suited, outside)",
            CrewDoing.Walking => c.ToSpot && c.Outside ? "Walking to the spot you picked (suited)" : $"Walking to {Name(c.AtId)}" + Purpose(c, jobFor) + (c.Outside ? " (suited)" : ""),
            CrewDoing.WaitingLock => $"In the airlock, waiting for a cycle ({(c.Outside ? "coming in" : "going out")})",
            CrewDoing.Hauling when Deck.LoadWords(s, c) is { } load => load + (c.Outside ? " (suited)" : ""),
            CrewDoing.Hauling => c.CarryKg > 0
                ? AtSource(s, c) ? string.Format(Inv, "Loading {0:0} kg of kit onto the cart at {1} for {2} (suited)", c.CarryKg, Name(c.AtId), jobFor)
                    : string.Format(Inv, "Carrying {0:0} kg of kit to {1} (suited)", c.CarryKg, jobFor)
                : AtSource(s, c) ? $"Waiting at {Name(c.AtId)} for a load for {jobFor} (suited)" : $"Fetching kit from the cargo pad for {jobFor} (suited)",
            CrewDoing.Building => byId.TryGetValue(c.AtId, out var site) && site.Work is { Down: true } ? $"Taking down {Name(c.AtId)} (suited)" : $"Building {Name(c.AtId)} (suited)",
            CrewDoing.Tending => $"Tending {Name(c.AtId)} (suited)",
            CrewDoing.FetchingSpares => c.CarryKg > 0
                ? string.Format(Inv, "Carrying {0:0} kg of spares to {1}", c.CarryKg, jobFor) + (c.Outside ? " (suited)" : "")
                : $"Fetching spares from the cargo pad for {jobFor} (suited)",
            CrewDoing.Repairing => $"Repairing {Name(c.AtId)}" + (c.Outside ? " (suited)" : ""),
            CrewDoing.Cleaning => $"Cleaning {Name(c.AtId)} (suited)",
            CrewDoing.Operating => $"Running {Name(c.AtId)}" + (c.Outside ? " (suited)" : ""),
            CrewDoing.Eating => $"Eating at the table in {Name(c.AtId)}",
            CrewDoing.Resting when c.AtBench == 1 => $"Servicing their suit in {Name(c.AtId)}",
            CrewDoing.Resting when c.AtBench == 2 => $"Cleaning the airlock's seals in {Name(c.AtId)}",
            CrewDoing.Resting => $"Lying down in {Name(c.AtId)}, tired",
            CrewDoing.Sheltering => $"Sheltering from the solar flare in {Name(c.AtId)}",
            CrewDoing.Washing => $"Having a wash in {Name(c.AtId)}",
            CrewDoing.Exercising => $"Working out in {Name(c.AtId)}",
            CrewDoing.Meeting => $"With the others in {Name(c.AtId)}",
            CrewDoing.Patching => $"Patching the hole in {Name(c.AtId)} (suited)",
            _ => "",
        };
        var lines = new List<string> { doing };
        if (c.GoalId != c.AtId && c.Doing != CrewDoing.Dead) lines.Add(c.ToSpot ? "Heading for the spot you picked" : $"Heading for {Name(c.GoalId)}");
        lines.Add(string.Format(Inv, "O2 {0:0}%   water {1:0}%   food {2:0}%   rest {3:0}%   warmth {4:0}%", c.O2 * 100, c.Water * 100, c.Food * 100, c.Sleep * 100, c.Warm * 100));
        string why = c.Alive ? Reason(s, c, byId, jobFor) : "Dead";
        if (c.Alive)
        {
            var home = byId.TryGetValue(c.HomeId, out var h) ? h : null;
            var worst = new[] { ("O2", c.O2), ("water", c.Water), ("food", c.Food), ("rest", c.Sleep), ("warmth", c.Warm) }.MinBy(x => x.Item2);
            if (c.Doing == CrewDoing.WaitingLock && c.AirlockId != null && byId.TryGetValue(c.AirlockId, out var lk))
            {
                var lockCut = s.Cuts.FirstOrDefault(x => x.BuildingId == lk.Id && x.Part == "Lock pump");
                why = lk.Off ? "Stuck: the airlock is switched off"
                    : lockCut != null ? "Waiting: " + Why.Line(lk, new[] { lockCut })
                    : "Waiting: the lock is cycling";
            }
            else if (worst.Item2 < 0.5 && home != null)
            {
                var cut = s.Cuts.FirstOrDefault(x => x.BuildingId == home.Id && (worst.Item1 == "rest" ? x.Part == "Beds" : x.Part is "Breathing" or "Drinking" or "Eating"));
                if (worst.Item1 == "warmth" && home.Heat is { } hv)
                    why = $"Low warmth: " + (Why.Heat(home, hv, s.Cuts.Where(x => x.BuildingId == home.Id).ToList()) ?? $"{home.Name} {Why.C(hv.TempK)}");
                else if (worst.Item1 != "rest" || cut != null) why = cut != null ? $"Low {worst.Item1}: " + Why.Line(home, new[] { cut }) : $"Low {worst.Item1}";
            }
            if (home != null) lines.Add($"Home: {home.Name}");
            lines.Add("Next: " + Next(s, c, byId));
        }
        return new Card(c.Name, why, lines);
    }

    /// <summary>Standing (not on a leg) at a building that is not the one their job is for: the pad or another source.</summary>
    static bool AtSource(ColonySnapshot s, CrewMemberSnap c) => s.TimeS >= c.T1 && c.JobFor != null && c.AtId != c.JobFor;

    static string Purpose(CrewMemberSnap c, string jobFor) => c.Job switch
    {
        CrewJob.Eat => " for a meal",
        CrewJob.Rest => " to rest",
        CrewJob.Use => " in their own time",
        CrewJob.Patch => $" to patch the hole in {jobFor}",
        CrewJob.Shelter => " to sit out the solar flare",
        CrewJob.Build => $" to build {jobFor}",
        CrewJob.Operate => $" to run {jobFor}",
        CrewJob.Repair => $" to repair {jobFor}",
        CrewJob.Tend => $" to tend {jobFor}",
        CrewJob.Go => " (your order)",
        _ => "",
    };

    /// <summary>Why they do what they do: the player's order, the colony's work, the clock (bed, a meal), or nothing to do.</summary>
    static string Reason(ColonySnapshot s, CrewMemberSnap c, Dictionary<string, BuildingSnap> byId, string jobFor)
    {
        // standing at the pad with empty hands: what the load waits on (the queue, an older site, an empty pad, the band)
        if (c.Doing == CrewDoing.Hauling && c.CarryKg <= 0 && AtSource(s, c) && c.JobFor != null && byId.TryGetValue(c.JobFor, out var site) && site.Work is { } w)
        {
            var kit = w.Materials.Where(m => m.NeedKg > 0 && !m.Piped && m.HaveKg < m.NeedKg).MinBy(m => m.HaveKg / m.NeedKg);
            string wait = kit == null ? "the site has all it needs; they go back to their day"
                : s.Cuts.FirstOrDefault(x => x.BuildingId == site.Id && x.Part == (kit.IsKit ? "Kit" : kit.Name) && x.GotPerS < x.AskedPerS * 0.999) is { } cut
                    ? $"the {kit.Word} is held back: {Why.Band(s, cut.Band)} priority waits"
                : kit.KitClaimed ? $"the {kit.Word} on the pad goes to a site before it in the queue"
                : kit.SourceKg < kit.LoadKg - 1e-6 ? string.Format(Inv, "only {0:0} kg left there, a load is {1:0} kg", kit.SourceKg, kit.LoadKg)
                : kit.Waiting > 1 ? $"their turn at the crates ({kit.Waiting} waiting)"
                : "their turn at the crates";
            return (c.ByYou ? "Ordered by you, waiting: " : "Waiting at the pad: ") + wait;
        }
        if (c.Doing == CrewDoing.Driving) return Deck.VehicleOf(s, c) is { } ride ? $"At the wheel of the {ride.Name}: pick it to drive it or send it on a route" : "Aboard a vehicle";
        if (c.ByYou) return OrderLine(s, c);
        if (!double.IsNaN(c.BadDayEndS) && c.Job is CrewJob.None or CrewJob.Use or CrewJob.Eat)
            return $"Having a bad day ({Deck.MoodReasons(s, c, 2)}): off work until {Deck.SolClock(s, c.BadDayEndS / s.SolS)}. Life support repairs and your orders still come first";
        if (c.Child && c.Job is CrewJob.None) return string.Format(System.Globalization.CultureInfo.InvariantCulture, "A child: they eat, sleep and play indoors, and join the work sol {0:0}", c.GrownSol);
        if (c.OrderWaiting) return c.CarryKg > 0 ? "Your order is next: after the load in their hands is put down" : "Your order is next";
        return c.Job switch
        {
            CrewJob.Patch => $"{jobFor} has a hole in its hull: one patch kit from the pad mends it, from outside",
            CrewJob.Shelter => $"A solar flare: {jobFor} has the best cover with room for them; out again at the all clear",
            CrewJob.Use when c.Doing == CrewDoing.Meeting || byId.TryGetValue(c.JobFor ?? "", out var mb) && mb.UseKind == PlaceUse.Meet => $"Their own time: an hour with the others in {jobFor}",
            CrewJob.Use => c.Doing == CrewDoing.Exercising || c.Doing != CrewDoing.Washing && byId.TryGetValue(c.JobFor ?? "", out var ub) && ub.UseKind == PlaceUse.Exercise
                ? $"Their own time: a workout in {jobFor}; it burns more air, food and water" : $"Their own time: a wash in {jobFor}, once a sol or so",
            CrewJob.Eat => "Meal time: three meals a sol at the home's table",
            CrewJob.Build => $"Colony work: {jobFor} is a site with kit to build",
            CrewJob.Carry => $"Colony work: {jobFor} waits for this load",
            CrewJob.Haul => $"Colony work: {jobFor} needs its kit carried from the pad",
            CrewJob.Operate => $"Colony work: {jobFor} runs only with crew at its seat",
            CrewJob.Repair or CrewJob.Spares => $"Colony work: {jobFor} has a worn part or dust",
            CrewJob.Tend => $"A chore: {jobFor}'s racks want tending",
            _ when c.Sick => "Radiation sickness: in bed till it passes",
            _ => c.Napping && c.Doing == CrewDoing.Sleeping ? "Tired out: in bed until rested, whatever the hour"
                : c.Doing == CrewDoing.Sleeping ? "Night: in bed until morning"
                : Deck.Idle(c) ? "Nothing to do: " + Deck.IdleWhy(s, c)
                : c.Doing == CrewDoing.Chore ? "A chore: a look round the outside buildings"
                : "Their own time: the working day is over",
        };
    }

    /// <summary>The order the player gave them, in words ("Ordered by you: build Grow module"), whatever they are waiting on now.</summary>
    public static string OrderLine(ColonySnapshot s, CrewMemberSnap c)
    {
        if (Deck.FetchDoing(s, c) != null) return "Out for soil for the lab";
        if (c.Job == CrewJob.Go && !c.WaitsForLoad && c.Checks is { } what) return $"Ordered by you: check {what}";
        var byId = s.Buildings.ToDictionary(b => b.Id);
        string id = c.JobFor ?? c.GoalId;
        return OrderLine(c, byId.TryGetValue(id, out var b) ? b.Name : id);
    }

    static string OrderLine(CrewMemberSnap c, string jobFor) => c.Job switch
    {
        CrewJob.Rest => "Ordered by you: go inside and rest",
        CrewJob.Go when c.OrderForId != null => $"Ordered by you: build {jobFor}, waiting at the site for its kit",
        CrewJob.Go => c.ToSpot ? "Ordered by you: go to the spot you picked, stay a while" : $"Ordered by you: go to {jobFor} (nothing to do there now)",
        CrewJob.Build => $"Ordered by you: build {jobFor}",
        CrewJob.Haul => $"Ordered by you: carry a load for {jobFor}",
        CrewJob.Operate => $"Ordered by you: a turn at {jobFor}'s seat",
        CrewJob.Repair or CrewJob.Spares => $"Ordered by you: fix {jobFor}",
        CrewJob.Tend => $"Ordered by you: tend {jobFor}",
        CrewJob.Patch => $"Ordered by you: patch the hole in {jobFor}",
        _ => "Ordered by you",
    };

    /// <summary>What comes next for them: the open colony work at their site they would take, else their next meal and bed.</summary>
    static string Next(ColonySnapshot s, CrewMemberSnap c, Dictionary<string, BuildingSnap> byId)
    {
        var parts = new List<string>();
        if (c.ByYou || c.Job != CrewJob.None) parts.Add(c.ByYou ? "back to their own day" : c.SeatId != null && c.JobFor == c.SeatId ? "their seat, after each meal and night" : "this job until it is done");
        string? site = byId.TryGetValue(c.HomeId, out var home) ? home.Site : null;
        bool Can(int w) => c.Priorities.Count <= w || c.Priorities[w] != 0;
        var work = s.Buildings.Where(b => b.Site == site && b.Work is { Down: false } w && b.Id != c.JobFor && ((Can(0) && w.Crew < w.Seats) || (Can(1) && w.KitKg < w.KitNeedKg)))
            .OrderBy(b => Array.IndexOf(s.Bands, b.BumpedBand ?? b.Band)).FirstOrDefault();
        if (work != null) parts.Add($"{work.Name} site");
        if (!double.IsNaN(c.NextMealH)) parts.Add($"{MealName((c.NextMealH - c.ShiftH + 24) % 24)} at {Clock(c.NextMealH)}");
        if (!double.IsNaN(c.BedH)) parts.Add($"bed at {Clock(c.BedH)}{(c.ShiftH > 0 ? " (night shift)" : "")}");
        return string.Join(" · ", parts);
    }

    internal static string MealName(double h) => h < 10 ? "breakfast" : h < 15 ? "lunch" : "dinner";
    public static string Clock(double h) => string.Format(Inv, "{0:00}:{1:00}", Math.Floor(h % 24), Math.Floor(h % 1 * 60));

    static string BumpText(int bump) => bump == 0 ? "" : bump < 0 ? ", moved up" : ", moved down";

    static string Res(IReadOnlyDictionary<string, ResourceLabel> labels, FlowSnap f) => f.Vent ? $"{Why.Res(labels, f.Resource)} vented" : Why.Res(labels, f.Resource);

    /// <summary>Power in kW; mass in kg per Earth day.</summary>
    public static string Rate(string resource, double perS) => resource == "power"
        ? string.Format(Inv, "{0:0.00} kW", perS / 1000)
        : string.Format(Inv, "{0:0.##} kg/d", perS * 86400);
}

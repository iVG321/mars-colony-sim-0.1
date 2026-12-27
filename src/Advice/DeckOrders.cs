using System.Globalization;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>What a right click with crew selected would do over a target: the order the view sends, and the words by the pointer.</summary>
public enum OrderVerb : byte { None, GoSpot, Go, Build, Haul, TakeDown, Work, Site, Fix, Rest, Route, Refused }

/// <summary>An order's preview: its verb, the words ("Work at Regolith smelter", "Can't: no kit here or on the pad") and whether it can go.</summary>
public sealed record OrderIntent(OrderVerb Verb, string Words, bool Ok)
{
    /// <summary>How many of the picked colonists the order is for (the first ones), 0 for all: a plant with fewer free seats than them.</summary>
    public int Take { get; init; }
    /// <summary>It can go, but the words are a warning (red).</summary>
    public bool Warns { get; init; }
}

public static partial class Deck
{
    static readonly OrderIntent NoIntent = new(OrderVerb.None, "", false);

    /// <summary>The order a right click would give these colonists over building b (null: the bare ground at a spot). Read from the
    /// snapshot only, by the same rules the sim's order follows (Sim/Orders.cs JobAt): a site with work or kit to carry, a plant's seat,
    /// a worn part, home to rest, else just go there. A refusal says why, so a click never drops silently.</summary>
    public static OrderIntent Intent(ColonySnapshot s, IReadOnlyList<CrewMemberSnap> crew, BuildingSnap? b)
    {
        var alive = crew.Where(c => c.Alive).ToList();
        if (alive.Count == 0) return NoIntent;
        if (alive.All(c => c.Child)) return Refuse(alive.Count == 1 ? $"{alive[0].Name} is a child: too young to work or go out" : "Children: too young to work or go out");
        string who = alive.Count == 1 ? "" : $" ({alive.Count})";
        var home = s.Buildings.FirstOrDefault(x => x.Id == alive[0].HomeId);
        if (b == null)
        {
            var lockB = alive[0].AirlockId is { } lockId ? s.Buildings.FirstOrDefault(x => x.Id == lockId) : null;
            if (lockB is { Off: true } && alive.Any(c => !c.Outside)) return Refuse($"Can't go out: {lockB.Name} is switched off");
            return new OrderIntent(OrderVerb.GoSpot, "Go here" + who, true);
        }
        if (home != null && b.Site != home.Site) return Refuse($"Can't: {b.Name} is at another site");
        if (b.Work is { } w)
        {
            if (!w.Ride && w.Seats > 0)
            {
                // a place on the site, and there now: somebody with a place there who is off at something else comes back at once
                if (alive.All(c => c.SiteSeatId == b.Id && OnIt(c, b))) return Refuse(alive.Count == 1 ? $"{alive[0].Name} is on it already" : "They are on it already");
                int held = s.Colonists.Count(c => c.Alive && c.SiteSeatId == b.Id && !alive.Contains(c)), left = w.Places - held;
                if (left <= 0) return Refuse(string.Format(Inv, "Can't: every place on {0} is given ({1})", b.Name, w.Places));
                string does = w.Down ? $"Take down {b.Name}" : w.Levelling ? $"Level the ground for {b.Name}" : $"Build {b.Name}";
                return alive.Count > left ? new OrderIntent(OrderVerb.Site, string.Format(Inv, "{0} ({1} seat{2} free: the first {1})", does, left, left == 1 ? "" : "s"), true) { Take = left } : new OrderIntent(OrderVerb.Site, does + who, true);
            }
            if (w.Down) return new OrderIntent(OrderVerb.TakeDown, $"Take down {b.Name}" + who, true);
            double frac = w.Materials.Count == 0 ? 1 : w.Materials.Min(m => m.NeedKg > 0 && !m.Piped ? m.HaveKg / m.NeedKg : 1);
            bool canBuild = w.Levelling || w.Built < frac - 1e-9;
            var lacking = w.Materials.Where(m => !m.Piped && m.HaveKg < m.NeedKg - 1e-6).ToList();
            // a load is theirs to carry if the source holds one and the site has room past what others already carry or wait for (Build.cs HaulPick)
            bool canHaul = lacking.Any(m => !m.KitClaimed && m.SourceKg >= Math.Min(m.LoadKg > 0 ? m.LoadKg : 1e-6, m.NeedKg - m.HaveKg) - 1e-6
                && m.NeedKg - m.HaveKg - m.CarriedKg - (m.Haulers + m.Waiting) * Math.Max(m.LoadKg, 1e-6) > 1e-6);
            bool coming = lacking.Any(m => m.Haulers + m.Waiting > 0 || m.CarriedKg > 1e-6);
            if (canBuild) return new OrderIntent(OrderVerb.Build, (w.Levelling ? $"Level the ground for {b.Name}" : $"Build {b.Name}") + who, true);
            if (canHaul) return new OrderIntent(OrderVerb.Haul, $"Carry kit to {b.Name}" + who, true);
            if (coming) return new OrderIntent(OrderVerb.Build, $"Build {b.Name} (what it still needs is on the way)" + who, true);
            var short1 = lacking.FirstOrDefault();
            string why = short1 == null ? w.Materials.Any(m => m.Piped && m.HaveKg < m.NeedKg - 1e-6) ? "the work is done, it is filling with air" : "it has all it needs" :
                short1.KitClaimed ? $"the {short1.Word} on the pad goes to a site before it in the queue" :
                short1.IsKit ? $"no {short1.Word} here or on the cargo pad" :
                $"no {Low(short1.Name)} here or in the {short1.SourceName ?? "stores"}";
            return Refuse($"Can't build {b.Name}: {why}");
        }
        if (b.Room is { Stage: not RoomStage.InUse } room) return Refuse($"Can't: {b.Name} is {RoomWord(room.Stage).ToLowerInvariant()}, nobody goes in");
        if (HoleIn(s, b.Id) is { } hole)
            return hole.Phase switch
            {
                HolePhase.Open => Refuse($"Can't: {b.Name} is holed and its hatches are shutting"),
                HolePhase.Shut when hole.KitInHand => Refuse($"Can't: {hole.Patcher} has the patch in hand"),
                HolePhase.Shut when hole.Kits <= 0 => Refuse($"Can't patch {b.Name}: no patch kit on the pad"),
                HolePhase.Shut => new OrderIntent(OrderVerb.Fix, $"Patch the hole in {b.Name}" + (hole.FlareHeld && s.Flare is { } fl ? $": out in the solar flare, up to {Msv(fl.OpenMsv)} mSv, and the room can wait" : ""), true),
                HolePhase.Curing => Refuse($"Can't: the patch on {b.Name} is curing"),
                _ => Refuse($"Can't: {b.Name} is filling with air"),
            };
        if (b.Kind == "cargo_pad")
        {
            bool any = s.Buildings.Any(x => x.Site == b.Site && x.Work is { Down: false } sw && sw.Materials.Any(m => m.IsKit && m.HaveKg < m.NeedKg - 1e-6 && m.SourceKg > 1e-6 && !m.KitClaimed));
            return any ? new OrderIntent(OrderVerb.Haul, "Carry kit from the cargo pad" + who, true) : Refuse("Can't: no site needs kit from the pad now");
        }
        if (b.OperateSeats > 0)
        {
            if (b.Rounds != null && !b.Off) return new OrderIntent(OrderVerb.Go, $"Look in on {b.Name}" + who, true);   // a robotics kit runs it: nobody keeps a seat there
            if (b.Off) return Refuse($"Can't work at {b.Name}: it is switched off");
            // a seat given to a colonist is theirs (the sim's seat rule): the others at the plant make room, so only the given seats count
            if (alive.All(c => c.SeatId == b.Id && OnIt(c, b))) return Refuse(alive.Count == 1 ? $"{alive[0].Name} works there already" : "They work there already");
            int taken = s.Colonists.Count(c => c.Alive && c.SeatId == b.Id && !alive.Contains(c));
            int free = b.OperateSeats - taken;
            if (free <= 0) return Refuse(string.Format(Inv, "Can't: {0} is full ({1} of {1} seat{2} given to others)", b.Name, b.OperateSeats, b.OperateSeats == 1 ? "" : "s"));
            if (alive.Count > free) return new OrderIntent(OrderVerb.Work, string.Format(Inv, "Work at {0} ({1} seat{2} free: the first {1})", b.Name, free, free == 1 ? "" : "s"), true) { Take = free };
            return new OrderIntent(OrderVerb.Work, $"Work at {b.Name}" + who, true);
        }
        if (b.Wear.Any(x => x.Worn || x.Broken)) return new OrderIntent(OrderVerb.Fix, $"Fix {b.Name}" + who, true);
        if (b.Id == alive[0].HomeId) return new OrderIntent(OrderVerb.Rest, $"Rest in {b.Name}" + who, true);
        if (b.TendSeats > 0) return new OrderIntent(OrderVerb.Go, $"Tend {b.Name}" + who, true);
        return new OrderIntent(OrderVerb.Go, $"Go to {b.Name}" + who, true);
    }

    /// <summary>At work there or on the way, so there is nothing for an order to change.</summary>
    static bool OnIt(CrewMemberSnap c, BuildingSnap b) => !c.OrderWaiting && c.JobFor == b.Id;

    static OrderIntent Refuse(string why) => new(OrderVerb.Refused, why, false);

    /// <summary>The toast after a Stop: what they put down, and that it is not theirs again today.</summary>
    public static string Stopped(IReadOnlyList<CrewMemberSnap> crew)
    {
        if (crew.Count != 1) return $"{crew.Count} colonists: stopped, back to their own day. They leave those jobs till they have slept";
        var c = crew[0];
        return c.HasOrder ? $"{c.Name}: order stopped, back to their own day" : $"{c.Name}: stopped, and leaves that job till they have slept";
    }

    /// <summary>Everybody on their way to wipe a panel or at it, sent or by themselves.</summary>
    public static List<CrewMemberSnap> Cleaners(ColonySnapshot s)
    {
        var dusty = s.Buildings.Where(b => b.Cleaning != null && !b.Wear.Any(w => w.Worn || w.Broken)).Select(b => b.Id).ToHashSet(StringComparer.Ordinal);
        return dusty.Count == 0 ? new() : s.Colonists.Where(c => c.Alive && (c.Doing == CrewDoing.Cleaning || c.Job == CrewJob.Repair && c.JobFor is { } f && dusty.Contains(f) || c.OrderForId is { } o && dusty.Contains(o))).ToList();
    }

    /// <summary>The toast after a right click: who, what, and that it is the player's order.</summary>
    public static string Ordered(IReadOnlyList<CrewMemberSnap> crew, OrderIntent intent)
    {
        string who = crew.Count == 1 ? crew[0].Name : string.Format(CultureInfo.InvariantCulture, "{0} colonists", crew.Count);
        string words = intent.Words;
        int paren = words.LastIndexOf(" (", StringComparison.Ordinal);
        if (crew.Count > 1 && paren > 0 && words.EndsWith(")", StringComparison.Ordinal) && !words.Contains("seat", StringComparison.Ordinal)) words = words[..paren];
        return $"{who}: {char.ToLowerInvariant(words[0])}{words[1..]} (your order)";
    }
}

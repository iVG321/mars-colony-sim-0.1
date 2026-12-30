using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>SKELETON (30 Dec): carrying, jams, hours outside and the three ways to begin, in words.</summary>
public static partial class Deck
{
    static string NameOf(ColonySnapshot s, string id) => s.Buildings.FirstOrDefault(b => b.Id == id) is { } b ? "the " + Low(b.Name) : "its place";

    /// <summary>What a carrier is on: "Bringing 300 kg of dirt to the smelter", or null for anybody else.</summary>
    public static string? LoadWords(ColonySnapshot s, CrewMemberSnap c) => c.Load is not { } l ? null
        : l.Kg > 0 ? c.T1 <= s.TimeS && c.AtId == l.FromId ? string.Format(Inv, "Loading {0:0} kg of {1}", l.Kg, l.Word) : string.Format(Inv, "Bringing {0:0} kg of {1} to {2}", l.Kg, l.Word, NameOf(s, l.ToId))
        : $"Off to fetch {l.Word} from {NameOf(s, l.FromId)}, for {NameOf(s, l.ToId)}";

    /// <summary>Why a machine stands still over its trays, in one plain sentence; null when that is not it.</summary>
    public static string? TrayLine(ColonySnapshot s, BuildingSnap b)
    {
        if (b.Work != null || b.Off || b.Trays.Count == 0) return null;
        var parts = b.Parts.Where(p => p.Held is HeldWhy.Tray or HeldWhy.Jam).ToList();
        if (parts.Count == 0 || b.Parts.Any(p => p.Run > 0 && b.Trays.Any(t => p.Out.Any(o => o.Resource == t.Resource)))) return null;
        var hold = parts.FirstOrDefault(p => p.Held == HeldWhy.Jam) ?? parts[0];
        var tray = b.Trays.FirstOrDefault(t => t.Resource == hold.HeldResource && !t.Loose && t.In == (hold.Held == HeldWhy.Tray));
        if (tray == null) return null;
        if (hold.Held == HeldWhy.Jam)
            return tray.Resource is "regolith" or "ice" ? $"Resting. Its {tray.Word} tray is full and nobody needs more yet." : Coming(s, b.Id, tray.Resource, false) is { } who
                ? $"Stopped. Its {tray.Word} tray is full. {who} is on the way to clear it." : $"Stopped. Its {tray.Word} tray is full, nobody has cleared it.";
        if (Coming(s, b.Id, tray.Resource, true) is { } bringer) return $"Waits for {tray.Word}. {bringer} is bringing it.";
        double lies = s.Buildings.Where(x => x.Id != b.Id).SelectMany(x => x.Trays).Where(t => !t.In && t.Resource == tray.Resource).Sum(t => t.Kg);
        return lies < 1 ? $"Waits for {tray.Word}. There is none yet." : lies < tray.LeastKg ? string.Format(Inv, "Waits for {0}. Only {1:0} kg so far, a load is {2:0} kg.", tray.Word, lies, tray.LeastKg) : string.Format(Inv, "Waits for {0}. {1:0} kg lies ready, nobody has brought it.", tray.Word, lies);
    }

    static string? Coming(ColonySnapshot s, string id, string res, bool into)
        => s.Colonists.FirstOrDefault(c => c.Load is { } l && (into ? l.ToId : l.FromId) == id && s.Buildings.FirstOrDefault(b => b.Id == id)?.Trays.Any(t => t.Resource == res && t.Word == l.Word) == true) is { } c2 ? FirstName(c2.Name) : null;

    /// <summary>A building's trays as meters.</summary>
    static DeckColumn? TrayColumn(BuildingSnap b) => b.Trays.Count == 0 || b.Work != null ? null : new DeckColumn("TRAYS", b.Trays.Select(t => t.Loose
        ? new DeckRow($"{Cap(t.Word)} lying here", string.Format(Inv, "{0:#,0} kg", t.Kg), Tone.Calm, "In no tray: brought here out of the way, or landed here. Anybody can fetch it")
        : new DeckRow(t.In ? $"{Cap(t.Word)} in front" : $"{Cap(t.Word)} made", string.Format(Inv, "{0:0} of {1:0} kg", t.Kg, t.CapKg) + (t.ComingKg > 0 ? " · more coming" : ""),
            t.In ? t.Kg < 1 ? Tone.Warning : Tone.Calm : t.Kg >= t.CapKg - 1 ? Tone.Warning : Tone.Calm,
            t.In ? "It uses only what lies in this tray. Somebody carries it here" : "What it made, till somebody takes it away. Full, it stops") { Bar = t.CapKg > 0 ? Math.Clamp(t.Kg / t.CapKg, 0, 1) : null, Meter = Meter.Level }).ToList());

    /// <summary>A person's hours outside today.</summary>
    static IEnumerable<DeckRow> HoursRows(CrewMemberSnap c)
    {
        if (!c.Alive || c.Child || c.OutsideCapH <= 0) yield break;
        string has = (c.HasShower, c.OwnBed) switch
        {
            (true, true) => "A shower and a bed of their own: 10 hours a sol", (true, false) => "A shower but only a landing bunk: 8 hours a sol. A bed in the crew quarters makes it 10",
            (false, true) => "A bed of their own but no shower: 8 hours a sol. A wash station makes it 10", _ => "No shower, only a landing bunk: 6 hours a sol from sol 2. A wash station and the crew quarters make it 10",
        };
        yield return new DeckRow("Hours outside", string.Format(Inv, "{0:0.0} of {1:0}", c.OutsideH, c.OutsideCapH) + (c.OutsidePushed ? " · pushed on" : ""), c.OutsideH >= c.OutsideCapH ? Tone.Warning : Tone.Calm,
            has + ". Then they come in by themselves. The advice is 8 at most. Push them on, and tomorrow they are slower and grumpier");
        if (c.OutsidePay > 0) yield return new DeckRow("Pays for yesterday", string.Format(Inv, "{0:0.0} h too long", c.OutsidePay), Tone.Warning, "Slower and grumpier today. A normal day puts it right");
    }

    internal static bool HoursUp(CrewMemberSnap c) => c.OutsideCapH > 0 && !c.OutsidePushed && c.OutsideH >= c.OutsideCapH - 0.4;   // walk_home_h of data/carry.json

    public static string PushToast(ColonySnapshot s, int who) => who < 0 ? "Everybody goes on for up to 4 hours. They will remember it tomorrow." : $"{FirstName(s.Colonists[who].Name)} goes on for up to 4 hours. Tomorrow will be slow.";

    /// <summary>One plain line for whatever waits for a load or a pair of hands.</summary>
    static IEnumerable<Need> CarryNeeds(ColonySnapshot s)
    {
        var able = s.Colonists.Where(c => c.Alive && !c.Child && !c.Sick).ToList();
        if (able.Count > 0 && able.All(c => HoursUp(c) && !c.Outside) && s.LocalHour is > 8 and < 20.5)
            yield return new Need("Nobody goes outside any more today", "They had their hours. 8 is what I advise. You can push them on. They pay tomorrow.", Tone.Notice, "crew", null) { Verb = "Push everybody on", Press = "push:-1" };
        int told = 0;
        foreach (var b in s.Buildings)
        {
            if (told >= 2 || TrayLine(s, b) is not { } line || line.StartsWith("Resting", StringComparison.Ordinal) || line.Contains(" is ", StringComparison.Ordinal) && (line.Contains("bringing", StringComparison.Ordinal) || line.Contains("on the way", StringComparison.Ordinal))) continue;
            told++;
            int dot = line.IndexOf(". ", StringComparison.Ordinal);
            yield return new Need($"{b.Name}: {Low1(line[..dot])}", line[(dot + 2)..], Tone.Notice, "industry", b.Id);
        }
    }

    // ---- the three ways to begin

    /// <summary>The card "way:" opens: industry, people or the lab first. Nothing is shut by it, only what HALE-9 suggests first.</summary>
    public static DismantleOffer WayOffer(ColonySnapshot s, GameData data)
    {
        DismantleChoice Way(string id, string head, string blurb, string verb, params (string L, string R, string Tip)[] rows) => new(head, blurb, rows.Select(r => new DeckRow(r.L, r.R, Tone.Calm, r.Tip)).ToList(), verb, "way:" + id);
        return new DismantleOffer("What first?", "Four people, too much to do. All three have to happen. The order is yours.", new[]
        {
            Way("industry", "Industry", "Digger, then the smelter. Steel piles up while we do the rest.", "Dig first", ("You get", "steel, early", "The workshop wants 100 kg of our own steel"), ("It costs", "5 carts of dirt", "The smelter's base takes 1.5 tonnes of dirt, by hand"), ("It leaves", "short days", "No shower and no beds: 6 hours outside a sol")),
            Way("people", "People", "A shower and real beds. Then everybody works longer.", "Beds first", ("You get", "10 h outside", "Instead of 6 a sol, with a shower and a bed of their own"), ("It costs", "some 40 h of work", "Wash station and crew quarters, both on the pad"), ("It leaves", "no steel yet", "And no workshop without it")),
            Way("lab", "The lab", "Martian steel first, then water. One person sits inside.", "Lab first", ("You get", "workshop, water", "The lab opens the workshop, then the ice drill and melter"), ("It costs", "one pair of hands", "Somebody has to be at the bench, or nothing happens"), ("It leaves", "three outside", "To carry, build and dig")),
        }, "You can change your mind. Everything can be placed whatever you pick here.", Tone.Calm);
    }

    public static string WayToast(string way) => way switch { "industry" => "Industry first. Bring gloves.", "people" => "People first. They will like that.", _ => "The lab first. Quiet work." };

    /// <summary>The steps of the way that was chosen take the first of the places all three ways' steps have.</summary>
    static List<StepDef> ByWay(List<StepDef> left, string way)
    {
        if (way.Length == 0) return left;
        var mine = new Queue<StepDef>(left.Where(d => d.Path != null).OrderBy(d => d.Path == way ? 0 : 1));
        return left.Select(d => d.Path != null ? mine.Dequeue() : d).ToList();
    }
}

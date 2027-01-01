using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>A small key on a row of the card. Id "" is a number between two keys, not a key.</summary>
public sealed record RowKey(string Id, string Label, string Tip, bool Enabled = true, bool Lit = false)
{
    /// <summary>It is drawn as a switch: Lit says it is on.</summary>
    public bool Switch { get; init; }
    /// <summary>The number between two keys is one of these, At the one it is at: drawn as a slider in place of all three. Each says what a click on it sends.</summary>
    public IReadOnlyList<RowKey>? Stops { get; init; }
    public int At { get; init; }
}

/// <summary>One workplace on the Workers list.</summary>
public sealed record WorkRow(string Id, string Name, IReadOnlyList<RowKey> Keys, string Here, string State, Tone Tone, double? Bar, string Tip);

/// <summary>Worker numbers: the keys on a building's card and the Workers list. The keys' ids: "staff:+1:BUILDING", "staff:-1:BUILDING", "staff:auto:BUILDING".</summary>
public static partial class Deck
{
    /// <summary>The number in force: the player's, or on auto how many are at it or on the way.</summary>
    public static int WorkersNow(BuildingSnap b) => b.Work is { } w ? b.Staff >= 0 ? b.Staff : w.Seats : b.Staff >= 0 ? Math.Max(b.Staff, b.Staffed) : b.Operating + b.OperateComing;

    /// <summary>The number a press of a key asks for: -1 is auto. From auto it counts on from how many work there now.</summary>
    public static int StaffStep(BuildingSnap b, string step) => b.Work is { } w ? step == "auto" && b.Staff >= 0 ? -1 : Math.Clamp(WorkersNow(b) + (step == "+1" ? 1 : step is "auto" or "open" ? 0 : -1), step == "open" ? 1 : 0, w.Places) : step switch
    {
        "auto" => b.Staff >= 0 ? -1 : Math.Max(1, WorkersNow(b)),
        "open" => Math.Max(1, WorkersNow(b)),   // the place is open to anyone: as it is, and off auto
        "close" => Math.Clamp((b.Staff < 0 ? b.OperateSeats : WorkersNow(b)) - 1, 0, b.OperateSeats),   // one place shut: from auto, all the others stay open
        _ => Math.Clamp(Math.Min(WorkersNow(b), b.OperateSeats) + (step == "+1" ? 1 : -1), 0, b.OperateSeats),
    };

    static IReadOnlyList<RowKey> StaffKeys(BuildingSnap b)
    {
        int n = WorkersNow(b);
        bool auto = b.Staff < 0;
        return new RowKey[]
        {
            new("staff:-1:" + b.Id, "−", "One fewer here", n > 0),
            new("", string.Format(Inv, "{0} of {1}", n, b.OperateSeats), "", !auto),
            new("staff:+1:" + b.Id, "+", "One more place open here: whoever is spare fills it", n < b.OperateSeats),
            new("staff:auto:" + b.Id, "Auto", auto ? "On auto: crew come and go by themselves, the most urgent work first. Click to keep so many places filled" : "Back to auto: crew come and go by themselves", true, auto),
        };
    }

    /// <summary>Not kept anywhere: they build, carry, repair, and fill the workplaces on auto.</summary>
    public static int FreeHands(ColonySnapshot s) => s.Colonists.Count(c => c.Alive && !c.Child && c.PostId == null && c.SeatId == null && c.SiteSeatId == null);

    /// <summary>The card's care row, for a building that goes on without people, slower.</summary>
    static DeckRow? CareRow(BuildingSnap b) => b.Care is not { } care ? null
        : new DeckRow("Looked after", string.Format(Inv, "{0:0}%", care.Level * 100), care.Level < 0.4 ? Tone.Warning : care.Level < 0.7 ? Tone.Notice : Tone.Calm,
            string.Format(Inv, "How much care it had these last few sols. It runs at {0:0}% for it. With nobody at all it slows to {1:0}% and goes on", care.Run * 100, care.Empty * 100)) { Bar = care.Level, Meter = Meter.Level };

    /// <summary>Every workplace, by name, in an order that never moves under the mouse.</summary>
    public static List<WorkRow> WorkRows(ColonySnapshot s, GameData data)
    {
        var rows = new List<WorkRow>();
        int free = FreeHands(s);
        var counts = s.Buildings.Where(b => b.OperateSeats > 0 && b.Work == null).GroupBy(b => b.Name).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
        var nth = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var b in s.Buildings)
        {
            if (b.OperateSeats <= 0 || b.Work != null) continue;
            int k = nth[b.Name] = nth.GetValueOrDefault(b.Name) + 1;
            string name = counts[b.Name] > 1 ? $"{b.Name} {k}" : b.Name;
            string line = Why.Starved(b, s, data) ?? Why.PlantShort(b, null) ?? Why.Line(b, null);
            if (line.StartsWith(b.Name, StringComparison.Ordinal)) line = Sentence(line[b.Name.Length..].TrimStart(' ', ':'));
            var (state, tone) = (line, Tone.Calm);
            if (b.Off) (state, tone) = ("Switched off", Tone.Notice);
            else if (b.Staff > b.Staffed) (state, tone) = (string.Format(Inv, "{0} short: {1}", b.Staff - b.Staffed, b.NoPower ? "no power there now" : !b.PlaceCalls ? "nothing to do there now" : free == 0 ? "no free hands now" : "nobody spare now"), b.PlaceCalls ? Tone.Warning : Tone.Calm);
            else if (b.Rounds is { Busy: true } alone && b.Parts.Any(p => p.Run > 0 || p.Held == HeldWhy.Crew)) (state, tone) = (RoundsWords(alone), alone.SinceH >= alone.StopH - 0.1 ? Tone.Warning : alone.SinceH > alone.SlowH ? Tone.Notice : Tone.Calm);
            else if (b.Care is { } care) (state, tone) = (string.Format(Inv, "Looked after {0:0}%, runs at {1:0}%", care.Level * 100, care.Run * 100), care.Level < 0.4 ? Tone.Warning : care.Level < 0.7 ? Tone.Notice : Tone.Calm);
            rows.Add(new WorkRow(b.Id, name, b.Rounds != null ? Array.Empty<RowKey>() : StaffKeys(b), b.Rounds != null ? "robotics kit" : string.Format(Inv, "{0} at work", b.Operating) + (b.NightStaff > 0 ? string.Format(Inv, ", {0} on nights", b.NightStaffed) : ""), state, tone, b.Rounds is { } since ? Math.Clamp(1 - since.SinceH / since.StopH, 0, 1) : b.Care?.Level, b.Staff > b.Staffed && b.PlaceCalls ? "Who is where" + WhereAll(s, b) : line));
        }
        return rows.OrderBy(r => r.Name, StringComparer.Ordinal).ToList();
    }

    /// <summary>The Workers list's line over the rows: who is left for everything else.</summary>
    public static (string Text, Tone Tone) HandsLine(ColonySnapshot s)
    {
        int grown = s.Colonists.Count(c => c.Alive && !c.Child), free = FreeHands(s);
        return free == 0 && grown > 0 ? ("No free hands: nobody builds, carries or mends. Lower a number.", Tone.Warning)
            : (string.Format(Inv, "{0} free hand{1} of {2}. They build, carry, mend, and fill the places on auto.", free, free == 1 ? "" : "s", grown), Tone.Calm);
    }

    /// <summary>What the console says after a press.</summary>
    public static string StaffToast(ColonySnapshot s, BuildingSnap b, int count)
    {
        if (b.Work is { } w)
            return count < 0 ? $"{b.Name}: on auto, whoever is free builds it" : count == 0 ? $"{b.Name}: nobody. It waits" : string.Format(Inv, "{0}: {1} place{2} open to whoever is spare, {3}", b.Name, count, count == 1 ? "" : "s", SitePace(w, count));
        if (count < 0) return $"{b.Name}: on auto, crew come and go by themselves";
        if (count == 0) return b.Care is { } c ? string.Format(Inv, "{0}: nobody. It slows to {1:0}% over the next sols", b.Name, c.Empty * 100) : $"{b.Name}: nobody. It stops";
        int left = FreeHands(s) - Math.Max(0, count - b.Staffed);
        return left < 0 ? $"{b.Name}: {count} wanted, but nobody is free" : string.Format(Inv, "{0}: {1} place{2} kept filled by whoever is spare, {3} free hand{4} left", b.Name, count, count == 1 ? "" : "s", left, left == 1 ? "" : "s");
    }
}

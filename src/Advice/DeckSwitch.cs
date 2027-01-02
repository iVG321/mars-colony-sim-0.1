using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>One place of the power switch: its id, its name, what it means.</summary>
public sealed record PowerStop(string Id, string Name, string Tip);

/// <summary>The power switch of the whole base: its places from left to right, where it stands, how long the battery lasts there and what comes then. Lit: HALE-9 says it gets dark.</summary>
public sealed record PowerSwitch(int At, IReadOnlyList<PowerStop> Stops, string Line, string More, Tone Tone, bool Lit);

/// <summary>
/// The power switch in words (data/spine.json battery.modes). It says what each place leaves of the battery and reads how long that lasts off the forecast,
/// which runs the same solver ahead with the switch where it stands. Nothing here cuts anything.
/// </summary>
public static partial class Deck
{
    /// <summary>The forecast made with the switch where it stands now: the long one, or the short look taken when it was turned. Null: still running.</summary>
    static ForecastSnapshot? AsSwitched(ColonySnapshot s, ForecastSnapshot? f) => f == null || f.PowerMode == s.PowerMode ? f : f.Look is { } l && l.PowerMode == s.PowerMode ? l : null;

    /// <summary>How far ahead it is talked about (sols from the forecast's start): the next few sols, and a storm the crew know of to its end. Never a storm nobody has been told of.</summary>
    static double SwitchSees(ColonySnapshot s, ForecastSnapshot f, GameData data) => StormNow(s) is { } st ? Math.Max(0, st.EndSol + 1 - f.StartSol)
        : Math.Min(data.Hints.AlarmCriticalWithinSols, s.Storms.Where(x => x.StartSol > s.Sol).Select(x => x.StartSol - f.StartSol).DefaultIfEmpty(double.PositiveInfinity).Min());

    static int HomesAt(ColonySnapshot s) => Array.IndexOf(s.Bands, "homes");
    /// <summary>The switch lets the rooms draw on the battery further than their own rule.</summary>
    static bool Pushes(ColonySnapshot s, GameData data) => s.BandFloors[HomesAt(s)] < data.Spine.ReserveFloor[HomesAt(s)] - 1e-6;

    /// <summary>When the base goes dark but for life support, in sols from the forecast's start: the battery empty, or where the switch lets everything draw on it, down to what it keeps for life support.</summary>
    static double? DarkAt(ColonySnapshot s, ForecastSnapshot f, GameData data)
    {
        double? at = f.BatteryEmptySols;
        if (Pushes(s, data) && Spent(s, f) is { } hit && !(at < hit)) at = hit;
        return at <= SwitchSees(s, f, data) ? at : null;
    }

    /// <summary>On Push: when the battery is down to what it keeps for life support. The machines are the first to feel it, the rooms go on while enough is made for them.</summary>
    static double? Spent(ColonySnapshot s, ForecastSnapshot f) => f.FloorHits.Count > 0 ? f.FloorHits.Min(h => h.Sols) : null;

    static string Comma(string clock) => clock.StartsWith("sol ", StringComparison.Ordinal) && clock.LastIndexOf(' ') is > 4 and var i ? clock[..i] + "," + clock[i..] : clock;

    public static PowerSwitch Switch(ColonySnapshot s, ForecastSnapshot? long1, GameData data)
    {
        int at = Math.Max(0, data.Spine.Modes.ToList().FindIndex(m => m.Id == s.PowerMode));
        var stops = data.Spine.Modes.Select(m => new PowerStop(m.Id, m.Name, StopTip(s, m))).ToList();
        PowerSwitch Say(string line, string more, Tone tone) => new(at, stops, line, more, tone, long1 != null && DarkRow(s, long1, data) != null);
        if (s.BatteryCapacityJ <= 0) return Say("No battery yet", "Everything runs on what is made this minute.", Tone.Notice);
        double keep = s.BandFloors[HomesAt(s)];
        if (s.BatteryFrac < 0.02) return Say("The battery is empty", "Life support runs on what the sun, the reactor and the wind make.", Tone.Critical);
        if (AsSwitched(s, long1) is not { } f) return Say("Working it out…", "", Tone.Calm);
        double sees = SwitchSees(s, f, data);
        string When(double sols) => Comma(ClockAt(s, f, sols));
        var homes = f.FloorHits.FirstOrDefault(h => h.Band == s.Bands[HomesAt(s)] && h.Sols <= sees);
        double? empty = f.BatteryEmptySols is { } e0 && e0 <= sees ? e0 : null;
        string pct = string.Format(Inv, "{0:0}%", keep * 100);
        if (Pushes(s, data) && Spent(s, f) is { } spent && spent <= sees)
        {
            string gone = empty is { } e1 ? $" That is gone {When(e1)}." : "";
            return HoursFromNow(s, f, spent) <= 0.25 ? Say($"The battery is down to {pct}", "It is life support's alone now." + gone, Tone.Critical)
                : Say($"The battery lasts till {When(spent)}", $"Then {pct} is left, for life support alone. The rest gets what is made that minute." + gone, empty != null ? Tone.Critical : Tone.Warning);
        }
        if (empty is { } e2) return Say($"The battery lasts till {When(e2)}", homes != null && homes.Sols < e2 ? $"Lamps and warm rooms wait from {(HoursFromNow(s, f, homes.Sols) <= 0.25 ? "now" : When(homes.Sols))} on. The last {pct} is life support's." : "Then life support has what the reactor and the wind make.", Tone.Critical);
        var low = f.LowestBy.Where(x => x.Sols <= sees).DefaultIfEmpty((Sols: 0.0, Frac: s.BatteryFrac)).Last();
        string span = StormNow(s) != null ? "through the storm" : InSols("in the next {0:0} sols", Math.Max(1, Math.Floor(Math.Min(sees, f.HorizonSols))));
        string lowest = low.Frac >= 0.995 ? "It stays full." : low.Sols < 0.02 ? "It only fills up from here." : string.Format(Inv, "Lowest {0:0}%, {1}.", low.Frac * 100, When(low.Sols));
        return homes != null ? Say($"The battery does not run out {span}", $"{lowest} At {pct} lamps and warm rooms wait: {When(homes.Sols)}.", Tone.Notice) : Say($"The battery does not run out {span}", lowest, Tone.Good);
    }

    /// <summary>What a place of the switch means, off its own numbers.</summary>
    static string StopTip(ColonySnapshot s, PowerMode m)
    {
        string Floors(Func<int, bool> of) => string.Join(", ", Enumerable.Range(1, s.Bands.Length - 1).Where(of).Select(i => string.Format(Inv, "{0} {1:0}%", s.BandNames[i], m.Floor[i] * 100)));
        string what = m.Floor.Skip(1).Any(x => x >= 1) ? $"Saving: only life support, the rooms with their heating and growing food may draw on the battery ({Floors(i => m.Floor[i] < 1)}). Everything else runs while the sun, the wind and the reactor have some over"
            : m.Floor.Skip(1).Distinct().Count() == 1 ? string.Format(Inv, "{0}: everything may draw on the battery, down to {1:0}%. Under that only life support. More gets done, and the nights get thin", m.Name, m.Floor[1] * 100)
            : $"{m.Name}: each priority stops at its own mark ({Floors(_ => true)}), what matters least first";
        return what + ". A building's own priority counts in every place" + (m.Id == s.PowerMode ? ". It stands here now" : ". Click to turn it here");
    }

    public static string SwitchToast(string mode) => mode switch
    {
        "saving" => "Saving. The machines wait for the sun. They were told it is a privilege.",
        "push" => "Push. Everything runs, and I count the kilowatt-hours out loud.",
        _ => "Auto. Each to its own mark. I find it soothing.",
    };

    /// <summary>He states it, he does not ask: when the base goes dark at this rate. The button only shows the switch.</summary>
    static Need? DarkRow(ColonySnapshot s, ForecastSnapshot long1, GameData data)
    {
        bool storm = StormNear(s);
        if (!storm && !Pushes(s, data) || s.BatteryFrac < (Pushes(s, data) ? s.BandFloors[HomesAt(s)] + data.Spine.ResumeOver + 0.01 : 0.02) || AsSwitched(s, long1) is not { } f || DarkAt(s, f, data) is not { } at || HoursFromNow(s, f, at) is var h && h <= 0.25) return null;
        string when = Comma(ClockAt(s, f, at)), till = StormNow(s) is { } st && f.StartSol + at < st.EndSol ? $" The sky clears {Comma(SolClock(s, st.EndSol))}." : "";
        string what = Pushes(s, data) ? string.Format(Inv, "On {0} everything draws on the battery. From {1} on the last {2:0}% is life support's.", data.Spine.Mode(s.PowerMode).Name, when, s.BandFloors[HomesAt(s)] * 100)
            : s.BandFloors[^1] < 1 ? $"The battery is empty {when}. The switch has a place for saving it." : $"The battery is empty {when}, and we save already. A clean reactor is what helps.";
        int day = SolDay(s, f.StartSol + at);
        return new Need(h < 24 && day == SolDay(s, s.Sol) ? "At this rate we're dark tonight" : $"At this rate we're dark on sol {day}", Pushes(s, data) ? what : what + till, f.DeathSols <= SwitchSees(s, f, data) ? Tone.Critical : Tone.Warning, "power", null) { Verb = "Show me the switch", Press = "tab:power", Key = "dark" };
    }

    /// <summary>In the storm with hardly anything left: what it is for now.</summary>
    static Need? StormRow(ColonySnapshot s, ForecastSnapshot? f, GameData data)
    {
        // on Push it swings between what it keeps and a little over it: one state, one row
        double last = Pushes(s, data) ? s.BandFloors[HomesAt(s)] + data.Spine.ResumeOver + 0.01 : 0.115;
        if (StormNow(s) is { } now && s.Sol >= now.StartSol)
        {
            double left = Math.Max(0, Math.Ceiling(now.EndSol - s.Sol)); string sols = string.Format(Inv, "{0:0} {1} of storm to go.", left, left == 1 ? "sol" : "sols");
            if (s.BatteryFrac < 0.02) return new Need("The battery is empty", sols + " What the reactor and the wind make goes to the air first. A clean reactor is all that helps now.", Tone.Warning, "power", null);
            if (s.BatteryFrac < last) return new Need(string.Format(Inv, "Battery {0:0}%: that is for the air", s.BatteryFrac * 100), sols + " The rest lives on what the reactor makes. Keep it clean.", Tone.Warning, "power", null);
        }
        return f != null ? DarkRow(s, f, data) : null;
    }

    /// <summary>One priority higher would give this building power from the battery now: it waits at its mark, and the next one is lower.</summary>
    static double? LiftsTo(ColonySnapshot s, GameData data, string kind)
    {
        if (s.Buildings.FirstOrDefault(b => b.Kind == kind && b.Work == null && !b.Off && !b.OwnGrid && b.BumpedBand != null) is not { } b || b.Bump <= -data.Spine.BumpBands) return null;
        int i = Array.IndexOf(s.Bands, b.BumpedBand!);
        return i > 1 && s.BatteryFrac < Math.Min(1, s.BandFloors[i] + data.Spine.ResumeOver) && s.BandFloors[i - 1] < s.BandFloors[i] && s.BatteryFrac > s.BandFloors[i - 1] + data.Spine.ResumeOver ? s.BandFloors[i - 1] : null;
    }
}

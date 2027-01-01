using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>SKELETON (30 Dec): carrying, jams, hours outside and the three ways to begin, in words.</summary>
public static partial class Deck
{
    static string NameOf(ColonySnapshot s, string id) => s.Buildings.FirstOrDefault(b => b.Id == id) is { } b ? "the " + Low(b.Name) : "its place";

    /// <summary>What a carrier is on: "Bringing 300 kg of dirt to the smelter", or null for anybody else.</summary>
    public static string? LoadWords(ColonySnapshot s, CrewMemberSnap c) => c.Load is not { } l ? null
        : (c.Hands == 1 ? $"Loading {l.Word} at {NameOf(s, l.FromId)}" : c.Hands == 2 ? string.Format(Inv, "Unloading {0:0} kg of {1} at {2}", l.Kg, l.Word, NameOf(s, l.ToId))
        : l.Kg > 0 ? string.Format(Inv, "Bringing {0:0} kg of {1} to {2}", l.Kg, l.Word, NameOf(s, l.ToId))
        : $"Off to fetch {l.Word} from {NameOf(s, l.FromId)}, for {NameOf(s, l.ToId)}") + WhyOnFoot(l.OnFoot);

    /// <summary>A far load is the rover's: whoever carries one on foot says why no rover does.</summary>
    /// <summary>The same for whoever walks out to mend a far machine.</summary>
    internal static string MendOnFoot(ColonySnapshot s, CrewMemberSnap c) => c.Riding || s.Buildings.FirstOrDefault(b => b.Id == c.JobFor) is not { } b ? "" : WhyOnFoot(b.Wear.Select(w => w.Repair?.OnFoot ?? 0).DefaultIfEmpty((byte)0).Max());
    internal static string WhyOnFoot(byte why) => why switch { 0 => "", 1 => ", on foot: no rover goes out in this", 2 => ", on foot: too dark for the rover", 3 => ", on foot: the rover is flat", 4 => ", on foot: no rover here", _ => ", on foot: the rover could not get there" };

    /// <summary>Why a machine stands still over its trays, in one plain sentence; null when that is not it.</summary>
    public static string? TrayLine(ColonySnapshot s, BuildingSnap b)
    {
        if (b.Work != null || b.Off || b.Trays.Count == 0) return null;
        var parts = b.Parts.Where(p => p.Held is HeldWhy.Jam || p.Held == HeldWhy.Tray && !Unmade(s, p.HeldResource)).ToList();
        if (parts.Count == 0 || b.Parts.Any(p => p.Run > 0 && b.Trays.Any(t => p.Out.Any(o => o.Resource == t.Resource)))) return null;
        var hold = parts.FirstOrDefault(p => p.Held == HeldWhy.Jam) ?? parts[0];
        var tray = b.Trays.FirstOrDefault(t => t.Resource == hold.HeldResource && !t.Loose && t.In == (hold.Held == HeldWhy.Tray));
        if (tray == null) return null;
        if (hold.Held == HeldWhy.Jam)
            return tray.Resource is "regolith" or "ice" or "iron_sand" ? $"Resting. Its {tray.Word} tray is full and nobody needs more yet." : Coming(s, b.Id, tray.Resource, false) is { } who
                ? $"Stopped. Its {tray.Word} tray is full. {who} is on the way to clear it." : $"Stopped. Its {tray.Word} tray is full, nobody has cleared it.";
        if (Coming(s, b.Id, tray.Resource, true) is { } bringer) return $"Waits for {tray.Word}. {bringer} is bringing it.";
        double lies = s.Buildings.Where(x => x.Id != b.Id).SelectMany(x => x.Trays).Where(t => !t.In && t.Resource == tray.Resource).Sum(t => t.Kg);
        return lies < 1 ? $"Waits for {tray.Word}. There is none yet." : lies < tray.LeastKg ? string.Format(Inv, "Waits for {0}. Only {1:0} kg so far, a load is {2:0} kg.", tray.Word, lies, tray.LeastKg) : string.Format(Inv, "Waits for {0}. {1:0} kg lies ready, nobody has brought it.", tray.Word, lies);
    }

    static string? Coming(ColonySnapshot s, string id, string res, bool into)
        => s.Colonists.FirstOrDefault(c => c.Load is { } l && (into ? l.ToId : l.FromId) == id && s.Buildings.FirstOrDefault(b => b.Id == id)?.Trays.Any(t => t.Resource == res && t.Word == l.Word) == true) is { } c2 ? FirstName(c2.Name) : null;

    /// <summary>A building's trays as meters.</summary>
    /// <summary>Nothing here makes it yet and none lies about: no word about it till something does.</summary>
    static bool Unmade(ColonySnapshot s, string? res) => !s.Buildings.Any(b => b.Trays.Any(t => t.Resource == res && (!t.In || t.Kg > 0)));

    static DeckColumn? TrayColumn(ColonySnapshot s, BuildingSnap b) => b.Trays.Count == 0 || b.Work != null ? null : new DeckColumn("TRAYS", b.Trays.Where(t => !t.In || !Unmade(s, t.Resource)).Select(t => t.Loose
        ? new DeckRow($"{Cap(t.Word)} lying here", string.Format(Inv, "{0:#,0} kg", t.Kg), Tone.Calm, "In no tray: brought here out of the way, or landed here. Anybody can fetch it")
        : new DeckRow(t.In ? $"{Cap(t.Word)} in" : $"{Cap(t.Word)} out", string.Format(Inv, "{0:0} of {1:0} kg", t.Kg, t.CapKg) + (t.ComingKg > 0 ? " · more coming" : ""),
            t.In ? t.Kg < 1 ? Tone.Warning : Tone.Calm : t.Kg >= t.CapKg - 1 ? Tone.Warning : Tone.Calm,
            t.In ? "It uses only what lies in this tray. Somebody carries it here" : "What it made, till somebody takes it away. Full, it stops") { Bar = t.CapKg > 0 ? Math.Clamp(t.Kg / t.CapKg, 0, 1) : null, Meter = t.In ? Meter.Level : Meter.Progress }).ToList());

    /// <summary>How tired somebody is, and what a night gives back (data/carry.json outside).</summary>
    static IEnumerable<DeckRow> HoursRows(ColonySnapshot s, CrewMemberSnap c)
    {
        if (!c.Alive || c.Child) yield break;
        string has = (c.HasShower, c.OwnBed) switch
        {
            (true, true) => "A shower and a bed of their own: a night makes up for about ten hours outside", (true, false) => "A shower but only a landing bunk: a night makes up for about nine hours outside. A bed in the crew quarters gives more rest",
            (false, true) => "A bed of their own but no shower: a night makes up for about nine hours outside. A wash station gives more rest", _ => "No shower, only a landing bunk: a night makes up for about eight hours outside, not more",
        };
        if (!double.IsNaN(c.OffTillS)) yield return new DeckRow("Day off", c.OffTillS - s.TimeS > 0.45 * s.SolS ? "till tomorrow morning" : "till the morning", Tone.Good, "They rest, eat and wash. Only a broken life support machine calls them. Any order of yours ends it");
        else if (c.Collapsed) yield return new DeckRow("Collapsed", "in bed", Tone.Critical, "They stay in bed till they are rested. If you send them out in this state often enough, they die");
        else if (HoursUp(c)) yield return new DeckRow("Worn out", "stays in", Tone.Warning, "Nobody that tired goes out by themselves. If you send them they go, and pay for it. " + has);
        if (c.SuitFullH > 0)
        {
            double due = c.SuitDueH;
            yield return new DeckRow("Suit", c.AtBench == 1 ? "on the bench" : c.SuitLow ? c.Outside ? "coming in for air" : "filling up" : string.Format(Inv, "{0:0.0} h of air", c.SuitH), c.SuitLow && c.Outside ? Tone.Notice : Tone.Calm,
                string.Format(Inv, "A full suit lasts {0:0} hours. They turn round in time to walk home, and it fills up indoors from the base's oxygen. Riding a rover hardly uses it", c.SuitFullH)) { Bar = Math.Clamp(c.SuitH / c.SuitFullH, 0, 1), Meter = Meter.Level };
            yield return new DeckRow("Suit service", due > 0 ? string.Format(Inv, "in {0:0} h outside", due) : "due", due > 0 ? Tone.Calm : Tone.Notice, "An hour at the workshop's bench, longer at the bench in the main hab. They go by themselves once nothing else is in their hands. Put off, the suit uses more air and tires them more");
        }
        yield return new DeckRow("Outside today", string.Format(Inv, "{0:0.0} h", c.OutsideH), Tone.Calm, "Every hour in a suit takes about 4% off their rest, and what is past eight hours a day costs double. " + has);
    }

    internal static bool HoursUp(CrewMemberSnap c) => c.OutsidePushed;   // worn out (Sim/Carry.cs Spent)

    /// <summary>Rest under this and HALE-9 says so (1 fresh, 0 worn out).</summary>
    internal const double WarnRested = 0.28;

    public static string DayOffToast(CrewMemberSnap c) => !double.IsNaN(c.OffTillS) ? $"{FirstName(c.Name)}: back to work" : $"{FirstName(c.Name)} has the day off. No alarms before breakfast";

    /// <summary>What a night gives somebody back, and by what: the small things in the rooms show here.</summary>
    static DeckRow NightRow(ColonySnapshot s, CrewMemberSnap c)
    {
        bool springs = s.Buildings.FirstOrDefault(b => b.Id == c.HomeId)?.Fits.Contains("spring_beds") == true, cold = c.HomeK < 273.15 + 14;
        var has = new List<string>(); var lacks = new List<string>();
        (c.OwnBed ? has : lacks).Add("a real bed"); (springs ? has : lacks).Add("spring beds"); (c.HasShower ? has : lacks).Add("a shower");
        return new DeckRow("A night gives", string.Format(Inv, "+{0:0}%", c.NightGives * 100), cold ? Tone.Warning : Tone.Calm,
            "How much rest a whole night gives back." + (has.Count > 0 ? $"\nIt counts: {string.Join(", ", has)}" : "") + (lacks.Count > 0 ? $"\nWould help: {string.Join(", ", lacks)}" : "") + (cold ? "\nTheir room is cold: that takes most of it away" : ""));
    }

    /// <summary>A small thing just finished: for half a sol he says what is different now.</summary>
    static IEnumerable<Need> NewThings(ColonySnapshot s, GameData data)
    {
        foreach (var u in data.Upgrades.Values.Where(u => u.People.Count > 0))
        {
            if (!s.Log.Any(x => x.Kind == LogKind.Built && x.What == u.Label && s.Sol - x.Sol < 0.5)) continue;
            double night = s.Colonists.Where(c => c.Alive && !c.Child).Select(c => c.NightGives).DefaultIfEmpty(0).Average() * 100;
            string now = u.People.ContainsKey("sleep") ? string.Format(Inv, "A night gives back {0:0}% now. Nobody will admit they bounced.", night)
                : u.People.TryGetValue("tire", out double t) ? string.Format(Inv, "An hour outside tires them {0:0}% less, and the suits drink less.", (1 - t) * 100)
                : u.People.ContainsKey("meal") ? "They sit down to eat now. Every meal gives back some rest."
                : u.People.ContainsKey("wash") ? "Every wash gives back some rest. The battery has noticed."
                : u.Id == DirtBank ? "A fifth less heat gets out of that room, storm or no storm. Also, it looks lived in."
                : "An evening there gives back some rest. I keep the score.";
            yield return new Need($"{u.Label}: done", now, Tone.Calm, "crew", s.Buildings.FirstOrDefault(b => b.Fits.Contains(u.Id))?.Id);
        }
    }

    /// <summary>What makes a home go cold ahead: in or right after a storm it is the storm, and there is something to do about it.</summary>
    static string ColdWhy(ColonySnapshot s, GameData data, string? what, double inSols)
        => !StormCold(s, what, inSols) ? what ?? ""
            : "In the storm there is no power left to heat every room. " + (StormNow(s) is { Phase: StormPhase.Warned } && s.Buildings.FirstOrDefault(b => b.Kind == "battery_bank" && b.Work != null) is { } next ? NextBattery(s, next) : StormNow(s) is { Phase: StormPhase.Warned } && KitsWaiting(s, data, Stores(s), "battery_bank") > 0 ? "A battery helps, and so does dirt against the walls." : DirtRow(s, data) != null ? "Dirt against the walls helps." : s.Buildings.Any(b => b.Kind == "workshop") ? s.StormKeep == "homes" ? "The battery goes to warm rooms already. What still helps: a clean reactor." : "What still helps: a clean reactor, and warm rooms on the battery." : "One battery more, or one room less to keep warm.");

    /// <summary>The battery that is laid out, and what it waits for: "get it done" is no advice while the workshop still owes it the beams.</summary>
    static string NextBattery(ColonySnapshot s, BuildingSnap site)
    {
        double lacks = site.Work!.Materials.Where(m => m.Resource == "beams").Sum(m => m.NeedKg - m.HaveKg - m.CarriedKg), rack = s.Stores.Where(x => x.Resource == "beams").Sum(x => x.Level);
        return lacks > rack + 0.5 ? string.Format(Inv, "The next battery waits for beams, {0:0} kg more. Keep somebody at the workshop.", Math.Ceiling(lacks - rack)) : "The next battery is laid out. Get it done first.";
    }

    /// <summary>Cold that far off comes from a storm nobody has told them about yet. HALE-9 says it when he has announced the storm, with the reason.</summary>
    static bool ColdUnsaid(ColonySnapshot s, string? what, double inSols)
        => inSols > 5 && what?.Contains("cold", StringComparison.Ordinal) == true && StormNow(s) == null;

    static bool StormCold(ColonySnapshot s, string? what, double inSols)
        => what?.Contains("cold", StringComparison.Ordinal) == true && StormNow(s) is { } st && s.Sol + inSols >= st.StartSol && s.Sol + inSols <= st.EndSol + 1;

    /// <summary>The storm will freeze a room and there is still something to do about it: that is the button.</summary>
    static bool BatteryHelps(ColonySnapshot s, ForecastSnapshot f, GameData data, string? what, double inSols)
        => StormCold(s, what, inSols) && StormNow(s) is { Phase: StormPhase.Warned } && StormLackKwh(s, f, data) >= 1 && StormReadyOffer(s, f, data).Choices.Count > 0;

    /// <summary>In the storm, with the battery on something else: warm rooms are one press away.</summary>
    static bool WarmHelps(ColonySnapshot s, string? what, double inSols)
        => StormCold(s, what, inSols) && StormNow(s) is { } st && s.Sol >= st.StartSol && s.StormKeep != "homes" && s.BatteryFrac > 0.115;

    /// <summary>One plain line for whatever waits for a load or a pair of hands.</summary>
    static IEnumerable<Need> CarryNeeds(ColonySnapshot s, GameData data)
    {
        var able = s.Colonists.Where(c => c.Alive && !c.Child && !c.Sick).ToList();
        // collapsed: loud, with who and how much more they can take. It says so for sols before anybody dies of it
        foreach (var c in able.Where(c => c.Collapsed).OrderByDescending(c => c.Ruin).Take(1))
            yield return c.Ruin <= 0
                ? new Need($"{FirstName(c.Name)} collapsed", "Too many long days outside. They are in bed till they are rested. Leave them there.", Tone.Warning, "crew", null)
                : new Need($"{FirstName(c.Name)} is being worked to death", string.Format(Inv, "Collapsed, and sent out again. About {0:0} more hours outside kill them. Let them sleep.", Math.Max(1, (1 - c.Ruin) * data.Carry.Out("ruin_h"))), Tone.Critical, "crew", null) { Verb = double.IsNaN(c.OffTillS) ? "Day off" : null, Press = double.IsNaN(c.OffTillS) ? "dayoff:" + c.Index.ToString(Inv) : null };
        var worn = able.Where(c => HoursUp(c) && !c.Collapsed).ToList();
        if (worn.Count > 0)
{
            // what would help and lies on the pad: one press from here. A day off is no help, they rest already
            bool shower = worn[0].HasShower, bed = worn[0].OwnBed;
            string? kind = new[] { (bed, "crew_quarters"), (shower, "wash_station") }.Where(x => !x.Item1 && s.Buildings.All(b => b.Kind != x.Item2) && data.Buildings.TryGetValue(x.Item2, out var d) && KitsLeft(s, d) is { Left: > 0 }).Select(x => x.Item2).FirstOrDefault();
            string? going = new[] { (bed, "crew_quarters"), (shower, "wash_station") }.Where(x => !x.Item1 && s.Buildings.Any(b => b.Kind == x.Item2 && b.Work != null)).Select(x => data.Buildings[x.Item2].Name).FirstOrDefault();
            yield return new Need(worn.Count == able.Count ? "Everybody is worn out" : And(worn.Select(c => FirstName(c.Name)).ToList()) + (worn.Count == 1 ? " is" : " are") + " worn out",
                "They lie down till they can go out again, a sol or so. " + (shower && bed ? "Your word still sends them out, slowly." : going != null ? $"The {Low1(going)} will help. It is not finished." : !bed && s.Buildings.Any(b => b.Kind == "crew_quarters" && b.Work == null) ? "Real beds stand ready. They move in when they get up, once the room is warm." : !bed ? "Real beds would help." : "A shower would help."),
                Tone.Notice, "crew", null) { Verb = kind == null ? null : "Place " + Low1(data.Buildings[kind].Name), Press = kind == null ? null : "place:" + kind };
        }
        // well before that: who will be worn out soon, and the one thing to do about it. Never all of them in bed on his word: a base where nobody moves is no advice
        else if (able.Count(c => HoursUp(c) || !double.IsNaN(c.OffTillS)) < Math.Max(1, able.Count - 1) && able.Where(c => c.Rested < WarnRested && double.IsNaN(c.OffTillS)).MinBy(c => c.Rested) is { } soon)
            yield return new Need(string.Format(Inv, "{0} is getting tired: rest {1:0}%", FirstName(soon.Name), soon.Rested * 100), string.Format(Inv, "Works at {0:0}% speed. A day off brings back most of it. If they go on like this they collapse.", soon.WorkSpeed * 100), Tone.Notice, "crew", null) { Verb = "Day off", Press = "dayoff:" + soon.Index.ToString(Inv) };
        foreach (var thing in NewThings(s, data)) yield return thing;
        if (IceRow(s, data) is { } ice) yield return ice;
        if (SandRow(s, data) is { } sand) yield return sand;
        if (DiggersRow(s, data) is { } digs) yield return digs;
        if (DirtRow(s, data) is { } dirt) yield return dirt;
        if (SteelRow(s, data) is { } trade) yield return trade;
        if (GoalRow(s, data) is { } goal) yield return goal;
        if (BrushRow(s, data) is { } brush) yield return brush;
        if (HandsRow(s, data) is { } hands) yield return hands;
        if (StormRow(s) is { } keep) yield return keep;
        if (s.Stores.Where(x => x.Resource == "water_clean").Sum(x => x.Level) is var kg && kg < 80)
            yield return kg <= data.Carry.Out("suit_keep_kg") + 1
                ? new Need("The suits are dry", "No water to cool them. Out there people cook, tire twice as fast and come in thirsty. Ice drill and melter, now.", Tone.Critical, "water", null)
                : new Need(string.Format(Inv, "{0:0} kg of water left", kg), string.Format(Inv, "An hour in a suit boils off half a kilo. At {0:0} kg the suits run dry. The ice drill wants its holes.", data.Carry.Out("suit_keep_kg")), Tone.Warning, "water", null);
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

    static DismantleChoice Pick(string press, string head, string blurb, string verb, params (string L, string R, string Tip)[] rows) => new(head, blurb, rows.Select(r => new DeckRow(r.L, r.R, Tone.Calm, r.Tip)).ToList(), verb, press);


    /// <summary>The way to water, while a free bench holds the one place HALE-9 has for a next step (DeckGoals.cs): it asked for a study, and the last hole or the drill was never spoken of again.</summary>
    static Need? IceRow(ColonySnapshot s, GameData data)
    {
        if (!StepsOn(s, data) || !data.Steps.Steps.Any(d => d.Do == "research" && s.Sol >= d.FromSol && s.Tech!.Nodes.FirstOrDefault(n => n.Id == d.Node) is { Known: false, Research: LabWhy.Ok })) return null;
        StepDef Of(string id) => data.Steps.Steps.First(d => d.Id == id);
        if (!IceKnown(s, data) && IceToProve(s) != null)
            return IceWay(s, data) is { Step: GoalStep.Do, Press: { } go } way ? new Need(Of("holes").Label, way.Why, Tone.Notice, "water", null) { Verb = way.Verb, Press = go } : null;
        if (!IceKnown(s, data)) return null;
        foreach (string id in new[] { "drill", "melter" })
            if (Of(id) is { Place: { } kind } d && s.Buildings.All(b => b.Kind != kind) && KitsWaiting(s, data, Stores(s), kind) > 0) return new Need(d.Label, d.Why, Tone.Notice, "water", null) { Verb = d.Verb, Press = "place:" + kind };
        // ice stands proved: another spot is only worth a word when this one is salty
        if (s.Scout?.Found.FirstOrDefault(x => x.Near && !x.ByRadar && x.IceWords.Length > 0 && x.IceX < 0.8) is { } salty && s.Scout.Found.All(x => !x.Near || x.ByRadar || x.IceX < 0.8) && IceToProve(s) != null && IceWay(s, data) is { Step: GoalStep.Do, Press: { } more } there)
            return new Need("Ice in a second spot", string.Format(Inv, "The drill loses {0:0}% to salt. Ice over there is better three times in four, and the drill can be moved.", (1 - salty.IceX) * 100), Tone.Calm, "water", null) { Verb = there.Verb, Press = more };
        return null;
    }

    const string DirtBank = "dirt_bank";

    /// <summary>In the first evenings what runs out forty sols off is no news: "first death by sol 49" was the first thing a new colony heard. The list leads to the ice and the workshop anyway.</summary>
    static bool FarYet(ColonySnapshot s, GameData data, double inSols) => s.Sol < data.Carry.Out("far_death_from_sol") && StepsOn(s, data) && inSols > data.Carry.Out("far_death_sols");

    /// <summary>A storm is known and a heated room stands bare while the digger's dirt lies about: somebody can shovel it up against the walls. One room at a time, the one that eats the most heat first;
    /// there is not dirt enough for all of them, and it is work in a suit.</summary>
    static Need? DirtRow(ColonySnapshot s, GameData data)
    {
        if (StormNow(s) is not { } st || s.Sol > st.EndSol - 0.5 || !data.Upgrades.TryGetValue(DirtBank, out var u)) return null;
        if (s.Buildings.Any(b => data.Buildings[b.Kind].Fit?.Id == DirtBank && b.Work != null)) return null;   // one is going up: its tag says so
        double kg = s.Stores.Where(x => x.Resource == "regolith").Sum(x => x.Level), need = u.Cost.Local.GetValueOrDefault("regolith");
        if (kg < need) return null;
        double Heat(BuildingSnap b) => s.Volumes.Where(v => v.BuildingId == b.Id && !OnPipe(s, v)).Sum(v => v.WallsW);   // what the reactor warms costs no power: dirt there saves none
        if (s.Buildings.Where(b => b.Work == null && !b.Fits.Contains(DirtBank) && u.Fits.Contains(b.Kind) && UpgradeRows(s, data, b).Any(r => r.Def.Id == DirtBank && r is { No: null, Job: false, Press: not null })
            && !Placement.Enclosed(data, b.Id, s.Buildings.Select(o => new Footprint(o.Id, o.Kind, o.X, o.Y, o.RotDeg)).ToList())).MaxBy(Heat) is not { } bare) return null;
        double w = Heat(bare);
        if (w < 200) return null;
        return new Need($"{bare.Name}: bare walls", string.Format(Inv, "It loses {0:0.0} kW through its walls. Dirt against them saves a fifth. {1:0} kg a room, and we have {2:0}. Two people, half a day in suits.", w / 1000, need, kg), Tone.Notice, "power", bare.Id)
            { Verb = "Pile up the dirt", Press = "fit:" + bare.Id + ":" + DirtBank };
    }

    /// <summary>Steel is the brake and something else has a hand on it: spare parts take it before the beams do, or the ice drill takes the smelter's power while the tanks are full.
    /// Both can be turned the other way, and both cost something. Said only while solar cells still wait for beams.</summary>
    static Need? SteelRow(ColonySnapshot s, GameData data)
    {
        double Kg(string r) => s.Stores.Where(x => x.Resource == r).Sum(x => x.Level);
        double water = Kg("water_clean"), enough = data.Carry.Out("water_enough_kg");
        if (s.Buildings.FirstOrDefault(b => b.Kind == "ice_drill" && b.Work == null) is { Off: true, Switchable: true } rests && water < enough / 2)
            return new Need("The ice drill is still off", string.Format(Inv, "{0:0} kg of water left, and it falls every sol.", water), Tone.Notice, "water", rests.Id) { Verb = "Switch it on", Press = "switch:" + rests.Id };
        if (KitsWaiting(s, data, Stores(s), "regolith_panel") == 0 || Kg("beams") >= 4 || Kg("steel") >= 40 || !s.Buildings.Any(b => b.Kind == "workshop" && b.Work == null)) return null;
        if (s.Stocks.FirstOrDefault(x => x.Resource == "spares") is { } sp && sp.Level < sp.Keep - 1 && sp.Level > sp.Keep / 2 && s.Stocks.FirstOrDefault(x => x.Resource == "beams") is { First: false })
            return new Need("Spare parts eat the steel", string.Format(Inv, "{0:0} kg on the shelf, they want {1:0}. Beams get what is left. Turn that round, and a breakdown finds fewer parts.", sp.Level, sp.Keep), Tone.Notice, "industry", null) { Verb = "Beams first", Press = "first:beams" };
        if (water > enough && s.Buildings.FirstOrDefault(b => b.Kind == "ice_drill" && b.Work == null) is { Off: false, Switchable: true } drill && s.Buildings.Any(b => b.Kind == "smelter" && b.Work == null && !b.Off))
            return new Need("Ice or steel", string.Format(Inv, "{0:0} kg of water in the tanks, and the ice drill goes on. The smelter wants that power.", water), Tone.Notice, "power", drill.Id) { Verb = "Rest the ice drill", Press = "switch:" + drill.Id };
        return null;
    }

    // ---- the goal of the first sols, and what it still waits for, worked backwards

    /// <summary>"16 solar panels lie here without beams": the good the opening is for, and the one link of its chain that is missing now.</summary>
    static Need? GoalRow(ColonySnapshot s, GameData data)
    {
        int kits = KitsWaiting(s, data, Stores(s), "regolith_panel");
        int up = s.Buildings.Count(b => b.Kind == "regolith_panel" && b.Work == null);
        if (kits == 0 && up > 0 && s.Buildings.All(b => b.Kind != "regolith_panel" || b.Work == null)) return null;
        int all = Math.Max(data.Carry?.Goal?.Count ?? 0, kits + s.Buildings.Count(b => b.Kind == "regolith_panel"));
        double Kg(string r) => s.Stores.Where(x => x.Resource == r).Sum(x => x.Level);
        BuildingSnap? One(string kind) => s.Buildings.FirstOrDefault(b => b.Kind == kind && b.Work == null) ?? s.Buildings.FirstOrDefault(b => b.Kind == kind);
        var (dig, smelt, shop) = (One("regolith_digger"), One("smelter"), One("workshop"));
        string next = shop is { Work: null } ? string.Format(Inv, "Beams {0:0} kg, 4 a panel. Steel {1:0} kg.", Kg("beams"), Kg("steel"))
            : shop != null ? string.Format(Inv, "The workshop makes beams. It wants 40 kg of steel: {0:0} so far.", Kg("steel") + (shop.Work?.Materials.Where(m => m.Resource == "steel").Sum(m => m.HaveKg + m.CarriedKg) ?? 0))
            : smelt is { Work: null } ? "Beams come from a workshop. Place it. The steel is on its way."
            : smelt != null ? "Workshop makes beams, of steel. The smelter is going up."
            : dig != null ? "Workshop makes beams, of steel. Steel wants a smelter."
            : "Beams: workshop. Steel: smelter. Iron sand: digger.";
        bool place = kits > 0 && Kg("beams") >= 4 * (1 + s.Buildings.Count(b => b.Kind == "regolith_panel" && b.Work != null));   // beams for one more than what is laid out already
        // the next machine of the chain lies on the pad and nobody has placed it: that is the button
        string? lacks = dig == null ? "regolith_digger" : smelt == null ? "smelter" : shop == null ? "workshop" : null;
        if (lacks != null && KitsWaiting(s, data, Stores(s), lacks) > 0) return new Need($"Goal: beams for {all} solar panels", next, Tone.Calm, "industry", null) { Verb = "Place a " + Low1(data.Buildings[lacks].Name).Replace("regolith ", ""), Press = "place:" + lacks };
        return new Need(up == 0 ? $"Goal: beams for {all} solar panels" : $"Goal: {up} of {all} framed panels up", next, Tone.Calm, "industry", (shop ?? smelt ?? dig)?.Id) { Verb = place ? "Place a panel" : null, Press = place ? "place:regolith_panel" : null };
    }

    // ---- the storm: what the battery pays for

    /// <summary>In a storm dust chokes the reactor's radiator (data/buildings/power.json dust_loss_per_sol): somebody goes out and brushes it, or everything makes do with less.</summary>
    static Need? BrushRow(ColonySnapshot s, GameData data)
    {
        if (s.Buildings.Where(b => b.Work == null && !b.Off && b.Cleaning != null && b.Dust < 0.85 && data.Buildings[b.Kind].Parts.Any(p => p.Law == "fission")).MinBy(b => b.Dust) is not { } pile) return null;
        string at = string.Format(Inv, "{0:0}%", pile.Dust * 100);
        if (s.Colonists.FirstOrDefault(c => c.Alive && (c.JobFor == pile.Id || c.OrderAt is { } o && Math.Abs(o.X - pile.X) + Math.Abs(o.Y - pile.Y) < 0.5)) is { } on)
            return new Need($"{FirstName(on.Name)} brushes off the reactor: {at}", "About three hours out there. They will come back tired.", Tone.Calm, "power", pile.Id);
        var who = s.Colonists.Where(c => c.Alive && !c.Child && !c.Sick && !c.HasOrder).MaxBy(c => c.Rested);
        if (who == null) return null;
        bool spent = who.Rested < WarnRested;
        return new Need(pile.Dust < 0.6 ? $"Dust chokes the reactor: {at}" : $"Dust on the reactor: {at}", spent ? string.Format(Inv, "Nobody is rested. {0} is the best we have, at {1:0}%. A storm tires them twice as fast.", FirstName(who.Name), who.Rested * 100)
            : s.Storms.Any(x => s.Sol >= x.StartSol && s.Sol <= x.EndSol) ? "Somebody has to brush it off. About three hours in the storm, and it tires twice as fast." : "Somebody has to brush it off. The sky is clear now: an easy walk.", pile.Dust < 0.6 ? Tone.Critical : Tone.Warning, "power", pile.Id)
            { Verb = spent ? $"Send {FirstName(who.Name)} all the same" : $"Send {FirstName(who.Name)}", Press = $"brush:{who.Index.ToString(Inv)}:{pile.Id}" };
    }

    static bool StormNear(ColonySnapshot s) => StormNow(s) is { } st && s.Sol >= st.StartSol - 1.5;

    static Need? StormRow(ColonySnapshot s)
    {
        if (!StormNear(s)) return null;
        double kwh = s.BatteryFrac * s.BatteryCapacityJ / 3.6e6;
        var now = StormNow(s)!;
        bool again = s.Sol >= now.StartSol && Math.Floor(s.Sol) > Math.Floor(s.StormKeptSol);
        double left = Math.Max(0, Math.Ceiling(now.EndSol - s.Sol));
        if (again && s.StormKeep.Length > 0 && s.BatteryFrac < 0.02) return new Need("The battery is empty", string.Format(Inv, "{0:0} {1} of storm to go. What the reactor and the wind make goes to the air first. A clean reactor is all that helps now.", left, left == 1 ? "sol" : "sols"), Tone.Warning, "power", null);
        if (again && s.StormKeep.Length > 0 && s.BatteryFrac < 0.115) return new Need(string.Format(Inv, "Battery {0:0}%: that is for the air", s.BatteryFrac * 100), string.Format(Inv, "{0:0} {1} of storm to go. The rest lives on what the reactor makes. Keep it clean.", left, left == 1 ? "sol" : "sols"), Tone.Warning, "power", null) { Verb = "Change", Press = "storm:" };
        if (again && s.StormKeep.Length > 0) return new Need("What gets the battery tonight?", string.Format(Inv, "{0:0}% left, {1:0} {2} of storm to go. It stays with {3} if you say nothing.", s.BatteryFrac * 100, left, left == 1 ? "sol" : "sols", KeepWord(s.StormKeep)), Tone.Warning, "power", null) { Verb = "Choose", Press = "storm:" };
        return s.StormKeep.Length == 0
            ? new Need("What does the battery pay for in the storm?", string.Format(Inv, "{0:0} kWh and hardly any sun. Not enough for everything. You choose.", kwh), Tone.Warning, "power", null) { Verb = "Choose", Press = "storm:" }
            : s.BatteryFrac < 0.35 && s.StormKeep != "nothing" && s.LoadW > s.GenerationW ? new Need(string.Format(Inv, "Battery {0:0}%. Go on with {1}?", s.BatteryFrac * 100, KeepWord(s.StormKeep)), string.Format(Inv, "{0:0} kWh left, {1:0.0} kW more goes out than comes in. At 10% it stops by itself.", kwh, (s.LoadW - s.GenerationW) / 1000), Tone.Warning, "power", null) { Verb = "Change", Press = "storm:" }
            : new Need("In the storm: " + KeepWord(s.StormKeep), string.Format(Inv, "Battery {0:0}%, {1:0} kWh. The rest waits.", s.BatteryFrac * 100, kwh), Tone.Calm, "power", null) { Verb = "Change", Press = "storm:" };
    }

    // ---- idle hands

    /// <summary>Who stands about with nothing to do, fit to do something: not worn out, no day off, no order of the player's.</summary>
    public static List<CrewMemberSnap> IdleHands(ColonySnapshot s)
        => s.Colonists.Where(c => c.Alive && !c.Child && !c.Sick && Idle(c) && c.Doing is CrewDoing.Indoors or CrewDoing.Chore && !HoursUp(c) && double.IsNaN(c.OffTillS)).ToList();

    /// <summary>Two or more of them stand about around the storm: what they could do is a choice, and he says what lies there for it. Never a wait.</summary>
    static Need? HandsRow(ColonySnapshot s, GameData data)
    {
        if (StormNow(s) is not { } st || s.Sol > st.EndSol + 0.2 || IdleHands(s) is not { Count: >= 2 } free) return null;
        var picks = HandsOffer(s, data).Choices;
        if (picks.All(x => x.Press == "hands:off" || x.Press.StartsWith("hands:brush", StringComparison.Ordinal))) return null;   // the brush has a row of its own, and "lie down" alone is no idea
        string who = free.Count == s.Colonists.Count(c => c.Alive && !c.Child) ? "Nobody has anything to do" : And(free.Select(c => FirstName(c.Name)).ToList()) + " have nothing to do";
        var heads = picks.Select(x => Low1(x.Head)).ToList();
        return new Need(who, "They could " + (heads.Count > 1 ? string.Join(", ", heads.Take(heads.Count - 1)) + " or " : "") + heads[^1] + ".", Tone.Notice, "crew", null) { Verb = "Find them something", Press = "hands:" };
    }

    /// <summary>The card "hands:" opens: what idle people could do now, each with what it brings and what it takes. All of it are orders the player could give elsewhere, put side by side.</summary>
    public static DismantleOffer HandsOffer(ColonySnapshot s, GameData data)
    {
        var picks = new List<DismantleChoice>();
        void Add(string press, string head, string blurb, string verb, string gets, string getsWhy, string costs, string costsWhy)
            => picks.Add(Pick("hands:" + press, head, blurb, verb, ("You get", gets, getsWhy), ("It costs", costs, costsWhy)));
        double Kg(string r) => s.Stores.Where(x => x.Resource == r).Sum(x => x.Level);
        bool Has(string kind) => s.Buildings.Any(b => b.Kind == kind && b.Work == null && !b.Off);
        bool storm = StormNow(s) is { } st && s.Sol >= st.StartSol && s.Sol < st.EndSol;
        double kwh = s.BatteryCapacityJ / 3.6e6;
        string Drain(double kw) => kwh > 0 ? string.Format(Inv, "about {0:0}% of the battery a day", kw * 10 / kwh * 100) : "power";
        double tire = data.Carry.Out("tire_per_h") * (storm ? 1 + data.Carry.Out("storm_tire_more") : 1) * 100;
        if (BrushRow(s, data) is { Press: { } brush } && s.Buildings.FirstOrDefault(b => b.Id == brush.Split(':')[2]) is { } pile)
            Add(brush, "Brush the reactor", string.Format(Inv, "It makes {0:0}% of what it could.", pile.Dust * 100), "Send somebody", string.Format(Inv, "+{0:0.0} kW", (1 - pile.Dust) * 7), "It lasts: the dust takes more than a sol to come back. And an hour under the sky helps who feels shut in", string.Format(Inv, "{0:0}% of their rest", tire * 3), "Three hours in a suit, with the way there and back");
        double steel = Kg("steel"), want = s.Buildings.Where(b => b.Work is { Down: false }).SelectMany(b => b.Work!.Materials).Where(m => m.Resource == "beams").Sum(m => Math.Max(0, m.NeedKg - m.HaveKg - m.CarriedKg)) - Kg("beams");
        if (storm && Has("workshop") && steel >= 8 && s.StormKeep is not ("bench" or "works" or "both") && s.BatteryFrac > 0.2)
            Add(s.StormKeep == "lab" ? "storm:both" : "storm:bench", "Light the workshop", string.Format(Inv, "{0:0} kg of steel lie there and the bench is dark.", steel) + (want > 0.5 ? string.Format(Inv, " The sites want {0:0} kg of beams.", want) : ""), "Light the bench", "2 kg of beams an hour", string.Format(Inv, "By day, with somebody at it. A panel wants 4 kg, a battery {0:0}", Beams(data, "battery_bank")), Drain(2.5), s.StormKeep == "lab" ? "The lab stays lit too" : "It gets the battery instead of " + (s.StormKeep.Length > 0 ? KeepWord(s.StormKeep) : "nothing yet"));
        if (storm && Has("science_lab") && s.StormKeep is not ("lab" or "both") && s.BatteryFrac > 0.2 && s.Tech is { } t && (t.Job is { Fetch: null } || t.Nodes.Any(n => !n.Known && n.Research == LabWhy.Ok)))
            Add(s.StormKeep == "bench" ? "storm:both" : "storm:lab", "Study", t.Job is { DoneS: <= 0 } next ? $"{next.Label} is next, and nobody has begun." : t.Job is { } j ? string.Format(Inv, "{0} is {1:0}% done and nobody goes on with it.", j.Label, j.NeedS > 0 ? Math.Min(1, j.DoneS / j.NeedS) * 100 : 0) : "The bench is free. Pick a study on the tech map.", "Light the lab", "a study, sooner", "One person at the bench, by day", Drain(2.5), s.StormKeep == "bench" ? "The workshop stays lit too" : "It gets the battery instead of " + (s.StormKeep.Length > 0 ? KeepWord(s.StormKeep) : "nothing yet"));
        foreach (var u in data.Upgrades.Values.Where(u => u.People.Count > 0 && u.Id != DirtBank && u.Cost.Local.GetValueOrDefault("beams") is var c && c > 0 && Kg("beams") >= c))
            if (s.Buildings.Where(b => b.Work == null && u.Fits.Contains(b.Kind)).SelectMany(b => UpgradeRows(s, data, b)).FirstOrDefault(r => r.Def == u && r is { Fitted: false, Job: false, No: null, Press: not null }) is { } row)
            {
                Add(row.Press!, "Make " + Low(u.Label), u.Gives[0].Says + ".", "Make it", u.Gives.Count > 1 ? Low1(u.Gives[1].Says) : "a better room", u.Blurb, string.Format(Inv, "{0:0} kg of beams", u.Cost.Local["beams"]), "A panel would take 4 of them. Work indoors: nobody gets tired of it");
                break;
            }
        if (DirtRow(s, data) is { Press: { } dirt } wall) Add(dirt, "Pile up dirt", wall.Title + ".", "Pile it up", "a fifth less heat lost", "In that room, for good", string.Format(Inv, "{0:0}% of the rest of two people", tire * 3), "Three hours each in a suit, and the dirt is gone for another room");
        // panels: the beams that no site has a claim on, and the cells that lie on the pad
        double owed = s.Buildings.Where(b => b.Work is { Down: false }).SelectMany(b => b.Work!.Materials).Where(m => m.Resource == "beams").Sum(m => Math.Max(0, m.NeedKg - m.HaveKg - m.CarriedKg));
        if (Math.Min(KitsWaiting(s, data, Stores(s), "regolith_panel"), (int)((Kg("beams") - owed) / 4 + 1e-6)) is > 0 and var panels)
            Add("place:regolith_panel", "Put up panels", panels == 1 ? "There are beams for one." : $"There are beams for {panels}.", "Place a panel", panels == 1 ? "a panel" : $"up to {panels} panels", storm ? "Power once the sky clears" : "Power from the day it stands", "4 kg of beams each", string.Format(Inv, "And {0:0}% of somebody's rest an hour outside", tire));
        double rest = IdleHands(s) is { Count: > 0 } free ? free.Average(c => c.Rested) : 1;
        if (rest < 0.85) Add("off", "Lie down", string.Format(Inv, "They are at {0:0}% rest.", rest * 100), "Day off for them", "rest, twice as fast", "Till tomorrow morning", "nobody for the brush", "Only broken life support gets them up");
        while (picks.Count > 5) picks.RemoveAt(picks.Count - 2);   // five fit on the screen: the first four, and lying down
        return new DismantleOffer("Idle hands", "Nobody has to do any of this." + (storm ? " Sitting inside costs mood while the storm lasts." : ""), picks, "You can come back for another one.", Tone.Calm);
    }

    static double Beams(GameData data, string kind) => data.Buildings[kind].Cost?.Local.GetValueOrDefault("beams") ?? 0;

    /// <summary>The batteries that are being built: how many, and what they will hold (kWh). The forecast knows only what stands.</summary>
    static (int N, double Kwh) BatterySites(ColonySnapshot s, GameData data)
    {
        var up = s.Buildings.Where(b => b.Kind == "battery_bank" && b.Work is { Down: false }).ToList();
        return (up.Count, up.Count * BatteryKwh(data));
    }
    static double BatteryKwh(GameData data) => data.Buildings["battery_bank"].Parts.Where(p => p.Type == PartType.Store).Sum(p => p.Get("capacity_kwh", 0));

    /// <summary>What the storm ahead still lacks for air and warm rooms (kWh), less what the batteries being built will bring.</summary>
    static double StormLackKwh(ColonySnapshot s, ForecastSnapshot f, GameData data) => f.StormSeen ? Math.Max(0, f.StormLackJ / 3.6e6 - BatterySites(s, data).Kwh) : 0;

    /// <summary>How much of what the walls lose now dirt really saves over a storm: the people and the machines in a room warm it too, and by night it is let cool. Measured, not worked out:
    /// four idle people, warm rooms on the battery, with and without the dirt (Main Hab 32 kWh, crew quarters 24).</summary>
    const double DirtTrue = 0.55;

    /// <summary>The card "hands:storm" opens: what brings the storm's missing kWh, side by side, each with what it is worth in the storm and what it takes from something else.</summary>
    public static DismantleOffer StormReadyOffer(ColonySnapshot s, ForecastSnapshot? f, GameData data)
    {
        var picks = new List<DismantleChoice>();
        void Add(string press, string head, string blurb, string verb, string gets, string getsWhy, string costs, string costsWhy)
            => picks.Add(Pick("hands:" + press, head, blurb, verb, ("In the storm", gets, getsWhy), ("It costs", costs, costsWhy)));
        if (StormNow(s) is not { Phase: StormPhase.Warned } st) return new DismantleOffer("The storm", "It is here.", picks, "", Tone.Calm);
        double hours = (st.EndSol - st.StartSol) * s.SolS / 3600, beams = s.Stores.Where(x => x.Resource == "beams").Sum(x => x.Level);
        string Have() => string.Format(Inv, "We have {0:0} kg of beams.", beams);
        int kits = KitsWaiting(s, data, Stores(s), "battery_bank");
        if (BatterySites(s, data).N == 0 && kits > 0)
            Add("place:battery_bank", "A battery", (kits == 1 ? "The last one lies on the pad. " : $"{kits} lie on the pad. ") + Have(), "Place a battery", string.Format(Inv, "{0:0} kWh, once", BatteryKwh(data)), "Only if the sun fills it before the dust comes. After that it carries more of every night",
                string.Format(Inv, "{0:0} kg of beams", Beams(data, "battery_bank")), string.Format(Inv, "As much as {0:0} panels on frames", Beams(data, "battery_bank") / Beams(data, "regolith_panel")));
        if (DirtRow(s, data) is { Press: { } dirt, BuildingId: { } room })
        {
            double w = s.Volumes.Where(v => v.BuildingId == room).Sum(v => v.WallsW), keeps = 1 - data.Upgrades[DirtBank].Gives.SelectMany(g => g.Times).Where(t => t.Key == "wall_u").Select(t => t.Value).DefaultIfEmpty(1).First();
            Add(dirt, "Dirt on a wall", $"{s.Buildings.First(b => b.Id == room).Name} has bare walls. It warms that room only.", "Pile it up", string.Format(Inv, "about {0:0} kWh", w / 1000 * keeps * hours * DirtTrue), "Heat that does not get out. For good, storm or not", "two people, half a day", "Outside in suits, and the dirt is gone for another room. No beams");
        }
        if (picks.Count > 0 && KitsWaiting(s, data, Stores(s), "regolith_panel") > 0)
            Add("place:regolith_panel", "A panel", "No sun, no power. It is for the days before and after. " + Have(), "Place a panel", "about 1 kWh", "About 5 kWh on every sunny sol", string.Format(Inv, "{0:0} kg of beams", Beams(data, "regolith_panel")), "And two hours of somebody outside");
        double lack = f != null ? StormLackKwh(s, f, data) : 0;
        string span = "from " + SolClock(s, st.StartSol) + " to " + SolClock(s, st.EndSol);
        return new DismantleOffer(lack >= 1 ? string.Format(Inv, "The storm is {0:0} kWh short", lack) : f == null ? "Before the storm" : "The storm is covered",
            lack >= 1 ? $"That is what air and warm rooms want {span} and will not get." : f == null ? $"It lasts {span}. I am still working out what is missing." : $"Air and warm rooms get what they want {span}. More would only be more.", picks, "Or nothing: rooms go cold, people sleep badly, and the beams go somewhere else.", Tone.Notice);
    }

    static string KeepWord(string keep) => keep switch { "works" => "the smelters", "bench" => "the workshop", "both" => "bench and lab", "homes" => "warm rooms", "lab" => "the lab", "water" => "the ice drill", _ => "saving the battery" };

    /// <summary>The card "storm:" opens.</summary>
    public static DismantleOffer StormOffer(ColonySnapshot s, GameData data)
    {
        bool Has(string kind) => s.Buildings.Any(b => b.Kind == kind && b.Work == null);
        var picks = new List<DismantleChoice>();
        double Kg(string r) => s.Stores.Where(x => x.Resource == r).Sum(x => x.Level);
        // what is in the battery over the step the choice may draw it down to (the food band's, Sim Colony.cs), and how long these kinds could live on it
        double least = s.BandFloors[Math.Max(0, Array.IndexOf(s.Bands, "food"))], wh = Math.Max(0, s.BatteryFrac - least) * s.BatteryCapacityJ / 3600;
        double Takes(params string[] kinds) => s.PowerDraws.Where(d => !d.Heating && s.Buildings.Any(b => b.Id == d.BuildingId && kinds.Contains(b.Kind))).Sum(d => d.WantW);
        if (Has("smelter") && Takes("smelter", "regolith_digger") is var hot && Math.Max(hot, 6800) is var eats)
            picks.Add(Pick("storm:works", "The smelters", string.Format(Inv, "Digger and smelter go on. What is in the battery lasts {0:0.0} hours.", wh / eats), "Keep them running", ("It makes", string.Format(Inv, "about {0:0} kg of steel", wh / eats * 1.5 * Math.Max(1, eats / 6800)), string.Format(Inv, "Then the battery stands at {0:0}%, and stays there", least * 100)), ("It takes", string.Format(Inv, "{0:0} kW", eats / 1000), "More than anything else we have. They don't wait for the morning either")));
        bool both = Has("workshop") && Has("science_lab");   // one choice for the two of them: five fit on the screen, and a seat with nobody at it hardly draws
        if (Has("workshop") && !both)
            picks.Add(Pick("storm:bench", "The workshop", string.Format(Inv, "One bench and the {0:0} kg of steel that lie here. Hands that can't go far have work.", Kg("steel")), "Light the bench", ("It makes", "2 kg of beams an hour", "By day, with somebody at it. A battery wants 10 kg, a panel 4"), ("It takes", "about 2.5 kW by day", "Bench and heat. At night it rests")));
        if (Has("crew_quarters") || Has("wash_station") || Has("common_room")) picks.Add(Pick("storm:homes", "Warm rooms", s.Volumes.Any(v => OnPipe(s, v)) ? "Beds and a shower. The reactor warms them: the battery only pays for air, light and hot water." : "Beds and a shower. Everybody comes out rested, and by day they have little to do.", "Keep them open", ("Rest now", string.Format(Inv, "{0:0}%", s.Colonists.Where(c => c.Alive && !c.Child).Select(c => c.Rested).DefaultIfEmpty(1).Average() * 100), "On average. A night in a real, warm bed takes off the most"), ("It takes", s.Volumes.Any(v => OnPipe(s, v)) ? "about 1 kW" : "about 3 kW", s.Volumes.Any(v => OnPipe(s, v)) ? "No heat: that comes down the pipe" : "Heat, day and night")));
        if (Has("science_lab") && !both) picks.Add(Pick("storm:lab", "The lab", "A study or two while nobody can go far.", "Run the lab", ("Studies done", (s.Tech?.Nodes.Count(n => n.Known && n.Id is "steel" or "cells" or "suits" or "safe") ?? 0).ToString(Inv), "After the first three: safe water, so the ice drill can go up when the sky clears"), ("It takes", "about 2.5 kW", "Bench, air and heat")));
        if (both) picks.Add(Pick("storm:both", "Bench and lab", "Work indoors for two, while nobody can go far.", "Light both", ("It makes", "beams and a study", "By day, with somebody at each"), ("It takes", "about 5 kW by day", "At night both rest")));
        if (Has("ice_drill")) picks.Add(Pick("storm:water", "The ice drill", "Drill and melter go on. The tanks fill while it is dark.", "Keep it drilling", ("Clean water", string.Format(Inv, "{0:0} kg", s.Stores.Where(x => x.Resource == "water_clean").Sum(x => x.Level)), "Nobody works outside for long in a storm, so the suits use little"), ("It takes", "about 3 kW", "All day and all night")));
        picks.Add(Pick("storm:nothing", "Nothing extra", "Everything waits at its own mark. The battery stays the fullest.", "Save the battery", ("It takes", "nothing", "Life support runs whatever you pick")));
        return new DismantleOffer("What does the battery pay for?", string.Format(Inv, "Air, water and heat for the main hab run whatever you pick. One more thing can use the battery down to {0:0}%.", least * 100), picks, "You can change this at any hour of the storm.", Tone.Calm);
    }

    public static string StormToast(string keep) => keep switch { "works" => "The works go on. I will watch the battery. So should you.", "bench" => "One bench, one lamp. Beams for when the sky clears.", "both" => "Bench and lab, both lit. I will watch the battery.", "homes" => "Warm rooms it is. The machines can wait.", "lab" => "The lab has the battery. Read something.", "water" => "The drill goes on. We will be dry last of all.", _ => "Lights low. We sit on the battery." };

    /// <summary>The steps of the way the player builds along (ColonySnapshot.Way) take the first of the places all three ways' steps have.</summary>
    static List<StepDef> ByWay(List<StepDef> left, string way)
    {
        if (way.Length == 0) return left;
        var mine = new Queue<StepDef>(left.Where(d => d.Path != null).OrderBy(d => d.Path == way ? 0 : 1));
        return left.Select(d => d.Path != null ? mine.Dequeue() : d).ToList();
    }
}

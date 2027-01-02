using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>
/// The selection cards and the Colony tab. A card answers three questions at a glance: is it all right, what does it do, who is on it. A
/// number that only matters now and then sits in a hover; the full card (M) has them all.
/// </summary>
public static partial class Deck
{
    /// <summary>Where a building stands in the queue for power, materials and people, and the step of the battery it runs down to: "Priority: High ▴, uses the battery down to 50%".
    /// The part before the comma says enough where there is no room.</summary>
    static string PriorityWords(ColonySnapshot s, BuildingSnap b, bool step = true)
    {
        string band = b.BumpedBand ?? b.Work?.Band ?? s.Bands[0];
        string mark = b.Bump < 0 ? " ▴" : b.Bump > 0 ? " ▾" : "";
        if (b.Band == s.Bands[0] && band != b.Band) return $"Priority: {Why.Band(s, b.Band)}, its extras {Why.Band(s, band)}{mark}";   // a hab: its life support never moves
        return $"Priority: {Why.Band(s, band)}{mark}"
            + (band == s.Bands[0] ? ", always first" : step && StepAt(s, b) is > 0 and var floor ? floor >= 1 ? ", uses no battery" : string.Format(Inv, ", uses the battery down to {0:0}%", floor * 100) : "");
    }

    /// <summary>The share of the battery it leaves alone, by its priority; 0 when it leaves nothing: life support, or a field building with a battery of its own.</summary>
    static double StepAt(ColonySnapshot s, BuildingSnap b)
        => b.OwnGrid || b.Band == s.Bands[0] ? 0 : s.BandFloors[Math.Max(0, Array.IndexOf(s.Bands, b.BumpedBand ?? b.Work?.Band ?? b.Band))];

    /// <summary>And under what share of the battery that goes into the battery first; "" for a building it never waits for.</summary>
    static string ChargeWords(ColonySnapshot s, BuildingSnap b, GameData? data)
        => data != null && s.BandCharges[Math.Max(0, Array.IndexOf(s.Bands, b.BumpedBand ?? b.Work?.Band ?? b.Band))] is > 0 and var under
            ? string.Format(Inv, ". Under {0:0}% the battery charges first", under * 100) : "";

    /// <summary>A flow as a player reads it: "3.2 kW", or what a day of it comes to: "12 kg".</summary>
    static string Flow(string res, double perS)
    {
        double v = res == "power" ? perS / 1000 : perS * 86400;
        return v.ToString(v >= 100 || res != "power" && v >= 10 ? "0" : v >= 1 ? "0.0" : "0.00", Inv) + (res == "power" ? " kW" : " kg");
    }

    static string Mass(double kg) => kg >= 10000 ? string.Format(Inv, "{0:0.0} t", kg / 1000) : string.Format(Inv, "{0:#,0} kg", kg);

    public static DeckCard Building(ColonySnapshot s, BuildingSnap b, GameData? data = null, ForecastSnapshot? f = null)
    {
        var kind = data?.Buildings.GetValueOrDefault(b.Kind);
        string note = kind?.CardNote ?? "";
        string Noted(string line) => note.Length == 0 ? line : (line.EndsWith('.') || line.Length == 0 ? line : line + ".") + " " + note;
        if (b.Work != null) { var site = Site(s, b, data, f); return site with { Why = Noted(site.Why) }; }
        var cuts = s.Cuts.Where(c => c.BuildingId == b.Id && !c.Spare).ToList();
        var said = s.Cuts.Where(c => c.BuildingId == b.Id && !(c.Spare && OfPower(c))).ToList();   // and a bench that waits though nobody minds: the words say so, no light does
        var tiles = TileColumn(s, data, b, said);
        string? trays = TrayLine(s, b);
        string why = trays ?? Why.Starved(b, s, data) ?? Why.PlantShort(b, said) ?? Why.Line(b, said);
        bool lone = b.Name.Length > 0 && why.StartsWith(b.Name, StringComparison.Ordinal);   // the name stands right beside the line: say it once
        if (trays == null && PlantBrief(s, b, tiles) is { } brief && Why.Starved(b, s, data) == null && Why.PlantShort(b, said) != null) (why, lone) = (brief, false);
        if (lone) why = Sentence(why[b.Name.Length..].TrimStart(' ', ':'));
        if (cuts.Count == 0 && why.StartsWith("Running (", StringComparison.Ordinal)) why = "Running. Each machine takes only what is needed right now.";   // each one's share is in the hover below
        if (b.Lock != null && cuts.Count == 0 && why == "Running") why = "Running. The crew climb into the suits from indoors, so the dust stays out and the air stays in.";
        if (lone && why.StartsWith('(') && why.IndexOf(") ", StringComparison.Ordinal) is var end and > 0) why = why[1..end] + why[(end + 1)..];   // "(Spirulina panels) at 27%"
        if (why.Contains(". ", StringComparison.Ordinal) && !why.EndsWith('.')) why += ".";
        var (status, tone) = trays != null ? (trays.StartsWith("Stopped", StringComparison.Ordinal) ? "Stopped" : trays.StartsWith("Resting", StringComparison.Ordinal) ? "Resting" : "Waiting", trays.StartsWith("Resting", StringComparison.Ordinal) ? Tone.Calm : Tone.Warning) : BuildingState(b, cuts);
        // the lab's bench makes nothing by itself: with no job set it has nothing to do
        if (s.Tech is { Job: null } && tone == Tone.Good && b.OperateSeats > 0 && b.Parts.Any(p => p.Operated && p.Out.Count == 0) && b.Parts.All(p => !p.Operated || p.Out.Count == 0))
            (status, tone, why) = ("Idle", Tone.Notice, "No job set. Pick research or an experiment on the tech map (K).");

        // one bench of several without feed is that tile's business, the shop itself runs
        if (status == "Running short" && PlantBrief(s, b, tiles) != null && tiles!.Tiles!.Any(t => t.Tone == Tone.Good) && !cuts.Any(c => c.Resource == "power" && c.Reason != CutWhy.InputShort)) (status, tone) = ("Running", Tone.Good);
        // a shop that stands still under its marks for want of power is not at rest: the word says what it waits for
        if (trays == null && b.NoPower && status is ("Resting" or "Idle" or "Running short") && tiles?.Tiles is { } made && !made.Any(t => t.Tone == Tone.Good) && made.Any(t => t.State == "Waiting for power")) (status, tone) = ("Waiting for power", Tone.Notice);
        if (DishCard(s, b, data) is { } dc && b is { Off: false } && !b.Wear.Any(w => w.Broken)) (status, tone, why) = dc;
        // a turbine in a dust storm, or with one on its way: the player learns here what it is good for
        if (tone == Tone.Good && data != null && StormNow(s) is { MoreWind: true } && kind != null && kind.Parts.Any(p => p.Type == PartType.Generator && p.Law == "wind"))
            why = (why.EndsWith('.') ? why : why + ".") + " " + data.Hale.Card["storm_wind"];

        bool marked = data != null && data.Buildings.TryGetValue(b.Kind, out var spot) && spot.Marked;
        if (marked) (status, tone, why) = ("Marked", Tone.Good, "");

        var told = tiles?.Tiles!.Select(t => t.Key[(t.Key.LastIndexOf(':') + 1)..]).ToHashSet() ?? new HashSet<string>();
        var cols = new List<DeckColumn>();
        if (s.Link is { } link && link.Dishes.Any(d => d.Id == b.Id) && !b.Indoor) cols.Add(new DeckColumn("LINK TO EARTH", LinkRows(s, link)));
        if (data != null && b.Work == null && NextTierColumn(s, f, data, b) is { } next) cols.Add(next);
        if (WorkersAt(s, b) is { } who) cols.Add(who);
        if (TrayColumn(s, b) is { } trayed) cols.Add(trayed);
        if (b.Pool is { } pool && data != null) cols.Add(new DeckColumn("POOL", PoolRows(s, data, b, pool)));
        if (b.Soil is { } soil) cols.Add(new DeckColumn("SOIL", SoilRows(s, soil)));
        if (b.Lock is { } lk)
            cols.Add(new DeckColumn("SUITPORTS", new List<DeckRow>
            {
                new("In use", $"{lk.Cycling} of {lk.Ports}", Tone.Calm),
                new("Waiting", $"{lk.Waiting}", Tone.Calm),
                new("One trip through", string.Format(Inv, "{0:0} min", lk.CycleS / 60), Tone.Calm),
            }));
        if (FillColumn(s, b) is { } fill) cols.Add(fill);
        bool bank = data != null && !b.OwnGrid && b.Stores.Count == 1 && b.Stores[0].Resource == "power";   // a battery and nothing else
        if (marked) cols.Add(SpotColumn(s, b));
        else if (HoldRows(s, b, told) is { Count: > 0 } holds)
        {
            if (bank) holds.AddRange(BankRows(s, f, data!, b));
            cols.Add(new DeckColumn("HOLDS", holds));
        }
        var state = RoomRows(s, b, data);
        state.AddRange(StateRows(b, cuts));
        if (IceRow(s, b) is { } iceRow) state.Insert(0, iceRow);
        if (StepAt(s, b) is > 0 and var step && !marked && b.Parts.Count > 0) state.Insert(0, new DeckRow("Battery floor", step >= 1 ? "uses none" : string.Format(Inv, "{0:0}%", step * 100), Tone.Calm, PriorityWords(s, b) + (step >= 1 ? ". The power switch stands on Saving: it runs" : ". It uses the battery down to here. Under it, it runs") + " on what the sun, the wind and the reactors have over" + ChargeWords(s, b, data)));
        if (!marked && data != null)
            foreach (var res in b.Parts.SelectMany(p => p.In).Select(i => i.Item1).Distinct())
                if (Why.KeptForCrew(s, b, res, data) is > 0 and var stay)
                    state.Insert(Math.Min(1, state.Count), new DeckRow($"Keeps {Why.Res(s.Labels, res)}", string.Format(Inv, "{0:#,0} kg", stay), s.Stores.Where(x => x.Resource == res).Sum(x => x.Level) <= stay + 0.5 ? Tone.Notice : Tone.Calm,
                        string.Format(Inv, "{0:0} kg for each person here. It takes none of that", stay / Math.Max(1, s.Crew.Alive))));
        if (data != null && b.Work == null && NextDeckRow(s, f, data, b) is { } deck) state.Insert(0, deck);
        // a buffer gas maker lives on spare power: flat out is not what it gets done
        if (data != null && f != null && b.Work == null && !b.OwnGrid && MadeKgS(b, "n2_bottled") * s.SolS is > 0 and var full)
        {
            double got = b.Off ? 0 : Math.Min(full, PaceKg(f, "n2_bottled") * full / Math.Max(full, GasMadeKgSol(s)));
            state.Insert(0, new DeckRow("Really makes", string.Format(Inv, "{0:0.0} kg a sol", got), got < full / 2 ? Tone.Notice : Tone.Good, b.Off ? "Nothing while it is switched off"
                : string.Format(Inv, "Buffer gas in the sol ahead. Flat out it would be {0:0.0} kg, but it only gets power nobody else wants, and rests while the tanks are full", full)));
        }
        if (CareRow(b) is { } cared) state.Add(cared);
        var condition = state.Count > 0 ? new DeckColumn("CONDITION", state) : null;
        // three panels: what goes in and out, what is in it (and who), how it is. One with nothing to say gives its place to the next
        var panels = new List<DeckPanel>();
        if (tiles != null)
        {
            // a plant: its tiles, who works there, and the rest under each other
            panels.Add(new DeckPanel(new[] { tiles }, 3));
            if (b.Rounds != null && data != null && cols.FindIndex(c => c.Head == "VISITS") is var v and >= 0) { var (visits, robot) = VisitsApart(s, b, data, cols[v]); cols[v] = visits; cols.Add(robot); }
            if (cols.FirstOrDefault(c => c.Seats != null) is { } who2) { panels.Add(new DeckPanel(new[] { who2 }, 1.2)); cols.Remove(who2); }
            double draws = -b.Flows.Where(x => x.Resource == "power" && x.PerS < 0).Sum(x => x.PerS);
            if (draws > 0) state.Insert(0, new DeckRow("Power", Flow("power", draws), Tone.Calm, "What it draws now"));
            state.RemoveAll(r => r.Left == "Machines on");   // the tiles say which
            if (state.Count > 0) { cols.Insert(cols.Count > 0 && cols[0].Head == "TRAYS" ? 1 : 0, new DeckColumn("CONDITION", state)); condition = null; }
            if (cols.Count > 0) panels.Add(new DeckPanel(cols.ToList(), 1.2));
            cols.Clear();
        }
        else if (b.Work == null && WindTable(s, b) is { } blows) panels.Add(new DeckPanel(new[] { blows }, 1.3));
        else if (!bank && FlowTable(b) is { } flows) panels.Add(new DeckPanel(new[] { flows }));
        else if (cols.Count > 1) { panels.Add(new DeckPanel(new[] { cols[0] })); cols.RemoveAt(0); }
        if (cols.Count > 0) panels.Add(new DeckPanel(cols, cols.Count > 2 ? 1.9 : 1.45));
        if (condition != null) panels.Add(new DeckPanel(new[] { condition }, 1.45));
        var lever = Lever(s, b, data);
        var notes = new List<string> { marked ? "A spot on the ground" : lever != null ? "" : PriorityWords(s, b) };
        return new DeckCard(b.Name, marked ? "A spot on the ground" : PriorityWords(s, b), status, tone, Noted(why), b.Kind, panels.SelectMany(p => p.Columns).ToList()) { Panels = panels, Notes = notes, Lever = lever, Scratched = ScratchOf(b), Dusty = DustOn(b), Upgrades = data == null ? null : Tiles(s, f, data, b) };
    }

    /// <summary>The card's frame by what the game knows of its worst part: clean down to 85%, well scratched once the crew want to mend it, all of it when it is broken.</summary>
    public static double ScratchOf(BuildingSnap b)
    {
        if (b.Work != null || b.Wear.Count == 0) return 0;
        double s = Math.Clamp((0.85 - b.Wear.Min(w => w.Condition)) / 0.5, 0, 1);
        return b.WornOut || b.Wear.Any(w => w.Broken) ? 1 : b.Wear.Any(w => w.Worn) ? Math.Max(0.75, s) : s;
    }

    /// <summary>And by its dust: none down to 95%, a little once it wants wiping, as much as there is after that.</summary>
    static double DustOn(BuildingSnap b) => b.Work != null ? 0 : Math.Max(b.Cleaning != null ? 0.15 : 0, Math.Clamp((0.95 - b.Dust) / 0.45, 0, 1));

    static (string, Tone) BuildingState(BuildingSnap b, List<CutSnap> cuts)
        => b.Hole is { } hole ? (hole switch { HolePhase.Open => "Hull holed", HolePhase.Shut => "Holed, shut", HolePhase.Curing => "Patch curing", _ => "Filling with air" }, hole <= HolePhase.Shut ? Tone.Critical : Tone.Notice)
            : b.WornOut ? ("Broken", Tone.Critical) : b.Warm is { } up ? (up.CheckDue ? "Wants a check" : up.StepInH > 0 ? "Warming up" : "Settling", Tone.Notice) : b.RampLeftH > 0.05 ? (b.Radiator is { ShedW: < 100 } ? "Cold" : "Warming up", Tone.Notice) : b.Wear.Any(w => w.Broken) ? ("Part broken", Tone.Critical)
            : b.Room is { Stage: not RoomStage.InUse } room ? (RoomWord(room.Stage), Tone.Notice)
            : b.ShutDown ? ("Shut down", Tone.Notice) : b.Off ? (b.Beds > 0 ? "Off, heat stays on" : "Switched off", Tone.Notice)
            : Why.WarmingUp(b) ? ("Warming up", Tone.Good)
            : b.Heat is { } hu && hu.TempK < hu.LifeSupportFloorK - 0.5 && Why.Warms(b, hu) ? ("Warming up", Tone.Notice)
            : b.Heat is { } hv && (hv.TempK < hv.LifeSupportFloorK - 0.5 || hv.TempK > hv.CoolAboveK + 2) ? (hv.TempK < hv.LifeSupportFloorK ? "Cold" : "Hot", Tone.Warning)
            : Why.Crop(b, cuts) is { } crop ? (crop.Status, crop.Tone)
            : Why.RestsAll(cuts) ? (Why.RestWord(b, cuts), Tone.Calm)
            : cuts.Count > 0 ? (cuts.Any(c => c.GotPerS <= 1e-12) && !Why.Makes(b) ? "Stopped" : "Running short", Tone.Warning)
            : b.NoPower && !Why.Makes(b) ? ("Waiting for power", Tone.Calm)
            : b.Parts.Count > 0 && !Why.Makes(b) && !b.Parts.Any(p => p.Operated && p.Run > 0) ? ("Idle", Tone.Calm) : ("Running", Tone.Good);

    /// <summary>A wind turbine: this minute says little about it. What the wind of the night, the day and a whole sol gives it, in clear air and at a storm's peak (WindSnap, worked out by the sim's own wind). Null: no turbine.</summary>
    static DeckColumn? WindTable(ColonySnapshot s, BuildingSnap b)
    {
        if (!s.WindKinds.TryGetValue(b.Kind, out var w)) return null;
        bool blows = StormNow(s) is { MoreWind: true, Phase: not StormPhase.Warned };
        string kW(double x) => x >= 10000 ? string.Format(Inv, "{0:0} kW", x / 1000) : x >= 995 ? string.Format(Inv, "{0:0.0} kW", x / 1000) : string.Format(Inv, "{0:0.00} kW", x / 1000);
        string kWh(double x) => string.Format(Inv, "{0:#,0} kWh", x / 1000);
        string At(double h) => string.Format(Inv, "{0:00}:00", (h % 24 + 24) % 24);
        DeckRow Row(string left, string clear, string storm, string tip) => new(left, storm, Tone.Good, tip) { Mid = clear };
        double now = b.Flows.Where(x => x.Resource == "power").Sum(x => x.PerS);
        return new DeckColumn("POWER IT MAKES", new List<DeckRow>
        {
            Row("Now", blows ? "" : kW(now), blows ? kW(now) : "", b.Off ? "It is switched off" : "This minute's wind"),
            Row($"At night, {At(w.PeakHour)}", kW(w.NightW), kW(w.StormNightW), "The wind is strongest then, when the panels make nothing"),
            Row($"By day, {At(w.PeakHour + 12)}", kW(w.DayW), kW(w.StormDayW), "The wind is weakest then"),
            Row("In a whole sol", kWh(w.SolWh), kWh(w.StormSolWh), string.Format(Inv, "{0:0.00} kW on average in clear air, {1:0.0} kW at the height of a dust storm", w.SolWh / 1000 / (s.SolS / 3600), w.StormSolWh / 1000 / (s.SolS / 3600))),
        }) { Mid = "clear air", Note = "dust storm" };
    }

    /// <summary>What goes in and what comes out in a day, a resource a row, power first; what it makes is green. Gas let out to Mars goes in the hover. Null when nothing does.</summary>
    static DeckColumn? FlowTable(BuildingSnap b)
    {
        var rows = new List<DeckRow>();
        var small = new HashSet<string>(StringComparer.Ordinal);
        foreach (var g in b.Flows.Where(x => !x.Vent && Math.Abs(x.PerS) > 0 && x.Part is not ("Loading" or "Refill")).GroupBy(x => x.Resource).OrderByDescending(g => g.Key == "power").ThenByDescending(g => g.Any(x => x.PerS > 0)).ThenByDescending(g => g.Sum(x => Math.Abs(x.PerS))))
        {
            double takes = -g.Where(x => x.PerS < 0).Sum(x => x.PerS), makes = g.Where(x => x.PerS > 0).Sum(x => x.PerS);
            string tip = string.Join("\n", g.Select(x => $"{x.Part}: {(x.PerS < 0 ? "takes" : "makes")} {Flow(g.Key, Math.Abs(x.PerS))}"));
            if (makes > 0 && g.Key != "power" && b.Labels.TryGetValue(g.Key, out var lab) && lab.Store.Length > 0) tip += $"\nGoes into the {lab.Store}";
            if (g.Key != "power" && Math.Max(takes, makes) * 86400 < 1) small.Add(Cap(Why.Res(b.Labels, g.Key)));
            rows.Add(new DeckRow(g.Key == "power" ? "Power, now" : Cap(Why.Res(b.Labels, g.Key)), makes > 0 ? Flow(g.Key, makes) : "", makes > 0 ? Tone.Good : Tone.Calm, tip) { Mid = takes > 0 ? Flow(g.Key, takes) : "" });
        }
        // a home moves ten things a day: what is under a kilo does not get a row of its own, the heaviest of the long list stays
        if (rows.Count > 7) rows.RemoveAll(r => small.Contains(r.Left));
        return rows.Count == 0 ? null : new DeckColumn("IN A DAY", rows) { Mid = "takes", Note = "makes" };
    }

    static List<DeckRow> RoomRows(ColonySnapshot s, BuildingSnap b, GameData? data)
    {
        var rows = new List<DeckRow>();
        if (b.Beds > 0)
            rows.Add(new DeckRow("Bunks taken", string.Format(Inv, "{0} of {1}", b.BedsTaken, b.Beds), b.BedsTaken > b.Beds ? Tone.Warning : Tone.Calm,
                "Each colonist has a bunk in one home: they sleep there and eat at its galley. A newcomer takes the first free bunk" + (b.BedsTaken > b.Beds ? ". The others crowd in here until a warm bunk is free elsewhere" : "")) { Bar = Math.Min(1, b.BedsTaken / (double)b.Beds) });
        if (b.Heat is { } v)
        {
            rows.Add(new DeckRow("Temperature", Why.C(v.TempK), Why.WarmingUp(b) || IsOpening(b) ? Tone.Calm : TempTone(v.TempK, v), HeatTip(v)));
            if (v.KeptLow == LowHeat.Night)
                rows.Add(new DeckRow("Empty tonight", $"{Why.C(v.ComfortFloorK)} is enough", Tone.Calm, string.Format(Inv, "Nobody is in it at night, so it cools down by itself and saves the battery. It is {0} again when the crew get up, at {1:00}:00. With a night shift in it, it stays warm", Why.C(v.WarmK), v.WarmByH)));
            else if (v.KeptLow == LowHeat.Off)
                rows.Add(new DeckRow("Switched off", $"kept at {Why.C(v.LifeSupportFloorK)}", Tone.Calm, "Only free of frost. Switch it on and it warms up before anyone goes in"));
            if (IsOpening(b) && b.Hole == null && v.TempK < v.LifeSupportFloorK)
                rows.Add(new DeckRow("Opens at", $"{Why.C(v.LifeSupportFloorK)}, {WarmsIn(v)}", v.WarmInH == null ? Tone.Warning : Tone.Calm, "Its hatches open once it is this warm and its air is in. At the heat it gets now"));
            if (v.Piped) rows.Add(new DeckRow("Reactor heat", v.PipeW > 1 ? string.Format(Inv, "{0:0.0} kW", v.PipeW / 1000) : s.Buildings.Any(r => r.Radiator is { PipeW: > 0 }) ? "warm enough" : "pipe is cold", v.PipeW > 1 || s.Buildings.Any(r => r.Radiator is { PipeW: > 0 }) ? Tone.Calm : Tone.Notice,
                "The heat pipe from the reactor reaches this room through the main hab. It costs no power. When the pipe has too little, the electric heater makes up the rest by itself"));
            else if (s.Volumes.Any(x => x.Piped && x.Site == v.Site)) rows.Add(new DeckRow("Not on the heat pipe", "electric only", Tone.Notice, "The reactor's heat reaches every room joined to the main hab by a hatch or a passage. This one stands apart"));
            double got = v.HeaterLsW + v.HeaterComfortW, ask = v.HeaterLsAskW + v.HeaterComfortAskW;
            if (ask > 1) rows.Add(new DeckRow("Electric heater", got < ask * 0.999 ? string.Format(Inv, "{0:0.0} of {1:0.0} kW", got / 1000, ask / 1000) : string.Format(Inv, "{0:0.0} kW", got / 1000), got < ask * 0.999 ? Tone.Warning : Tone.Calm, HeatTip(v)));
        }
        if (!double.IsNaN(b.ViewOpen))
            rows.Add(new DeckRow("View outside", string.Format(Inv, "{0:0}% open", b.ViewOpen * 100), b.ViewOpen < 0.6 ? Tone.Notice : Tone.Calm,
                "What its windows look onto. Under 60% open the crew living here feel shut in, and their mood pays a little. Leave gaps between tall buildings, or let rooms branch out") { Bar = b.ViewOpen, Meter = Meter.Level });
        if (!double.IsNaN(b.ShieldGcm2))
            rows.Add(new DeckRow("Cosmic rays", string.Format(Inv, "{0:0} mSv", b.DoseMsvYr), b.DoseMsvYr > b.OpenDoseMsvYr * 0.5 ? Tone.Notice : Tone.Good,
                (b.CoverM > 0 ? string.Format(Inv, "A year inside, under {0:0.#} m of soil", b.CoverM) : b.BagsM > 0 ? "A year inside. The bags are for storms: against this only metres of soil help" : "A year inside. No soil over it, so little is stopped")
                + string.Format(Inv, ". On the open ground it is {0:0} mSv a year (Curiosity measured it). The career limit is {1:0} mSv", b.OpenDoseMsvYr, s.DoseLimitMsv)));
        if (FlareRow(b, data) is { } fr) rows.Add(fr);
        return rows;
    }

    /// <summary>One line on what a solar flare means for this place: does the work there go on, and how much of it gets in.</summary>
    static DeckRow? FlareRow(BuildingSnap b, GameData? data)
    {
        string gets = double.IsNaN(b.FlareShare) ? "" : string.Format(Inv, b.FlareShare < 0.1 ? "{0:0.#}% gets in" : "{0:0}% gets in", b.FlareShare * 100);
        if (b.WorkInFlare is { } on)
            return new DeckRow("Flare", on ? "work goes on" : "work stops", on ? Tone.Good : Tone.Notice, gets.Length == 0 ? on ? "Life support work goes on outside, whatever the Sun does" : "It is worked outside: at the warning the crew come in"
                : on ? $"{Cap(gets)}: the crew inside stay and work" : $"{Cap(gets)}: at the warning the crew leave for the best cover"
                    + (data != null && data.Upgrades.Values.Any(u => u.Covers != null && u.Fits.Contains(b.Kind)) ? ". Bags of regolith over its walls would let them work on" : ""));
        return gets.Length == 0 ? null : new DeckRow("Flare", gets, b.FlareShare <= data?.Events.Flares?.WorkShare ? Tone.Good : Tone.Calm, "The share of a solar flare's dose that comes through its walls and roof. Only mass stops it: bags of regolith, or soil over it");
    }

    /// <summary>What it holds, the fullest first. Empty shelves are counted in one line: a cargo pad has one for every kit Earth sells.</summary>
    static string Kg1(double kg) => kg is >= 0.05 and < 9.95 ? string.Format(Inv, "{0:0.0} kg", kg) : Mass(kg);

    /// <summary>What lies on a marked spot, beside what the whole colony has of it: "Slag, 795 kg here, 853 kg in the colony". What it has none of is one line.</summary>
    static DeckColumn SpotColumn(ColonySnapshot s, BuildingSnap b)
    {
        var rows = new List<DeckRow>();
        foreach (var st in b.Stores.Where(x => x.Level >= 0.5).OrderByDescending(x => x.Level))
        {
            double all = s.Stores.Where(x => x.Resource == st.Resource).Sum(x => x.Level);
            rows.Add(new DeckRow(st.Name, Mass(all), Tone.Calm, $"{st.Name}: {Mass(st.Level)} here, {Mass(all)} in the colony" + (double.IsPositiveInfinity(st.Capacity) ? "" : $". Room for {Mass(st.Capacity)} here")) { Mid = Mass(st.Level) });
        }
        if (b.Stores.Where(x => x.Level < 0.5).Select(x => Low(x.Name)).ToList() is { Count: > 0 } none)
            rows.Add(new DeckRow(rows.Count == 0 ? "Nothing here yet" : "Room for more", "", Tone.Calm, "It takes " + And(none) + (rows.Count == 0 ? "" : " too")));
        return new DeckColumn("HOLDS", rows) { Mid = "here", Note = "in the colony" };
    }

    /// <summary>"3.2 of 40.0 t"; what lies in the open (a slag heap) has no top: "3.2 t, no limit".</summary>
    static string HeldOf(double level, double room) => double.IsPositiveInfinity(room) ? Kg1(level) + ", no limit" : $"{Kg1(level)} of {Mass(room)}";

    /// <param name="told">What the card says in a line of its own (its stock level): not again here.</param>
    static List<DeckRow> HoldRows(ColonySnapshot s, BuildingSnap b, IReadOnlySet<string> told)
    {
        string Amount(StoreSnap st) => st.Resource == "power" ? string.Format(Inv, "{0:0} of {1:0} kWh", st.Level / 3.6e6, st.Capacity / 3.6e6)
            : double.IsPositiveInfinity(st.Capacity) ? Mass(st.Level) + ", no limit"
            : st.Capacity >= 10000 ? $"{Mass(st.Level)} of {Mass(st.Capacity)}" : string.Format(Inv, "{0:0} of {1:0} kg", st.Level, st.Capacity);
        var rows = new List<DeckRow>();
        bool pad = b.Stores.Count > 8;
        foreach (var st in b.Stores.Where(x => (!pad || x.Level >= 0.5) && !told.Contains(x.Resource)).OrderByDescending(x => pad ? x.Level : 0))
        {
            rows.Add(new DeckRow(st.Name, st.Resource == "power" ? string.Format(Inv, "{0:0} kWh", st.Level / 3.6e6) : Kg1(st.Level), Tone.Calm, $"{st.Name}: {Amount(st)}") { Bar = pad || st.Capacity <= 0 || double.IsPositiveInfinity(st.Capacity) ? null : Math.Clamp(st.Level / st.Capacity, 0, 1), Meter = st.Resource == "power" ? Meter.Level : Meter.Progress });
            // its own tank is one of several on the same pipe: the colony's total is the number that matters
            if (b.Stores.Count <= 3 && st.Resource != "power" && !b.OwnGrid && b.FieldOf == null && s.Stores.FirstOrDefault(x => x.Resource == st.Resource) is { } all && all.Capacity > st.Capacity * 1.001)
                rows.Add(new DeckRow("Colony total", Kg1(all.Level), Tone.Calm, $"{st.Name}: {HeldOf(all.Level, all.Capacity)}, " + (double.IsPositiveInfinity(all.Capacity) ? "in every store together" : "in every tank together. They share one pipe and fill where there is most space, so this one can stand near empty while the others fill")) { Bar = double.IsPositiveInfinity(all.Capacity) ? null : Math.Clamp(all.Level / all.Capacity, 0, 1) });
        }
        if (pad && rows.Count == 0) rows.Add(new DeckRow("Empty: the next ship fills it", ""));
        return rows;
    }

    /// <summary>A drill's row about its ice: what the lab found in it.</summary>
    static DeckRow? IceRow(ColonySnapshot s, BuildingSnap b) => b.Kind != "ice_drill" || s.Scout?.Found.FirstOrDefault(f => f.Near && !f.ByRadar && f.IceWords.Length > 0 && b.Box.Holds(f.X, f.Y, 12)) is not { } ice ? null
        : new DeckRow("Ice here", ice.IceX > 1 ? "nearly pure" : string.Format(Inv, "{0:0}% lost to salt", (1 - ice.IceX) * 100), ice.IceX < 0.8 ? Tone.Notice : Tone.Calm, ice.IceWords);

    static List<DeckRow> StateRows(BuildingSnap b, List<CutSnap> cuts)
    {
        var rows = new List<DeckRow>();
        // what it is short of, once per thing
        if (b.PipeKm > 0 && cuts.FirstOrDefault(c => c.Resource == "water_clean") is { } wet) { rows.Add(new DeckRow("Water", Why.PipeWords(wet), Tone.Calm, "It carries whatever its well makes, and rests in between")); cuts = cuts.Where(c => c.Resource != "water_clean").ToList(); }
        foreach (var g in cuts.Where(c => c.Reason != CutWhy.InputShort && c.AskedPerS > 0).GroupBy(c => c.Resource))
            rows.Add(new DeckRow(g.All(Why.Rests) ? "Saves the battery" : $"Short of {Why.Res(b.Labels, g.Key)}", string.Format(Inv, g.All(Why.Rests) ? "power at {0:0}%" : "gets {0:0}%", g.Sum(c => c.GotPerS) / g.Sum(c => c.AskedPerS) * 100), g.All(Why.Rests) ? Tone.Calm : Tone.Warning,
                string.Join("\n", g.Select(c => $"{c.Part}: {Flow(c.Resource, c.GotPerS)} of {Flow(c.Resource, c.AskedPerS)}"))));
        if (!b.Off && b.Parts.Count > 0)
        {
            // its machines: one line when there is one, the hover lists them all
            string all = string.Join("\n", b.Parts.Select(p => string.Format(Inv, "{0}: {1:0}%", p.Name, p.Run * 100)));
            var on = b.Parts.Where(p => p.Run > 0).ToList();
            rows.Add(b.Parts.Count == 1 ? new DeckRow("Working at", string.Format(Inv, "{0:0}%", b.Parts[0].Run * 100), Tone.Calm, all) { Bar = Math.Clamp(b.Parts[0].Run, 0, 1) }
                : new DeckRow("Machines on", $"{on.Count} of {b.Parts.Count}", Tone.Calm, all));
        }
        if (b.Wear.Count > 0)
        {
            var w = b.Wear.MinBy(x => x.Condition)!;
            string tip = string.Join("\n", b.Wear.OrderBy(x => x.Condition).Select(x => string.Format(Inv, "{0}: {1}{2}", x.Part, x.Broken ? "broken" : string.Format(Inv, "{0:0}%", x.Condition * 100),
                x.Repair != null ? ", " + Why.Repair(x) : WearLeft(x, ", breaks in {0:0} sols") ?? "")));
            rows.Add(new DeckRow(b.Wear.Count > 1 ? "Most worn part" : "Condition", w.Broken ? "broken" : string.Format(Inv, "{0:0}%", w.Condition * 100), w.Broken ? Tone.Critical : w.Worn ? Tone.Warning : Tone.Calm, tip) { Bar = Math.Clamp(w.Condition, 0, 1), Meter = Meter.Level });
            if (w.Repair != null) rows.Add(new DeckRow(Sentence(Why.Repair(w)), "", Tone.Notice));
        }
        if (b.Cleaning != null || b.Dust < 0.995)
            rows.Add(new DeckRow("Clear of dust", string.Format(Inv, "{0:0}%", b.Dust * 100), b.Cleaning != null ? Tone.Notice : Tone.Calm, b.Cleaning != null ? Sentence(Why.Clean(b.Cleaning)) : "The crew wipe it when a tenth of its output is gone") { Bar = Math.Clamp(b.Dust, 0, 1), Meter = Meter.Level });
        if (b.Ground is { } gr)
            rows.Add(new DeckRow(b.Pool != null ? "Ice left" : "In the ground", b.Pool != null ? string.Format(Inv, "{0:#,0} t", gr.LeftKg / 1000) : Mass(gr.LeftKg), gr.LeftKg <= 0 ? Tone.Warning : gr.LeftKg < gr.CapKg * 0.2 ? Tone.Notice : Tone.Calm,
                $"{gr.Name} held {Mass(gr.CapKg)} of {Why.Res(b.Labels, gr.Yield)} at the start; every digger on it shares what is left") { Bar = gr.CapKg > 0 ? Math.Clamp(gr.LeftKg / gr.CapKg, 0, 1) : null });
        if (b.Warm is { } up)
        {
            rows.Add(new DeckRow("First start", up.StepInH > 0 ? string.Format(Inv, "step {0} of {1}, {2:0}%", up.Step, up.Steps, up.Share * 100) : string.Format(Inv, "holds at {0:0}%", up.Share * 100), Tone.Notice, "The very first time it comes up a third at a time, over a few sols, and somebody looks at it before each next step. Every later start takes 6 hours") { Bar = up.Share, Meter = Meter.Progress });
            if (!double.IsNaN(up.CheckInH)) rows.Add(up.CheckDue ? new DeckRow("Next step", "wants a check", Tone.Warning, string.Format(Inv, "Send somebody with Check. Nobody goes: it takes the step by itself in {0:0} h", up.AloneInH)) : new DeckRow("Next check", string.Format(Inv, "in {0:0} h", Math.Ceiling(up.CheckInH)), Tone.Calm, "The metal has to settle first"));
            rows.Add(new DeckRow("Full power", string.Format(Inv, "in {0:0} h", Math.Ceiling(up.FullInH)), Tone.Calm, "If nobody is late with a check"));
        }
        else if (b.RampLeftH > 0.05) rows.Add(new DeckRow("Full power", string.Format(Inv, "in {0:0.0} h", b.RampLeftH), Tone.Notice, "It comes up slowly from cold. While somebody works on its cooling loop it gives nothing"));
        if (b.Radiator is { } rad)
        {
            if (rad.PipeM > 0)
            {
                string tip = string.Format(Inv, "What it throws away while it makes power, {0:0.0} kW now, goes down a pipe to the main hab and on to every room joined to it. {1:0.0} kW are lost on the {2:0} m. What nobody takes leaves by the radiator. No heat while it is cold: then the electric heaters take over", rad.ShedW / 1000, rad.PipeLossW / 1000, rad.PipeM);
                rows.Add(new DeckRow("Heat for the base", string.Format(Inv, "{0:0.0} of {1:0.0} kW", rad.ToBaseW / 1000, rad.PipeW / 1000), rad.PipeW < 1 ? Tone.Notice : Tone.Calm, tip) { Bar = rad.PipeW > 1 ? Math.Clamp(rad.ToBaseW / rad.PipeW, 0, 1) : 0 });
                rows.Add(new DeckRow("Heat left over", string.Format(Inv, "{0:0.0} kW", (rad.PipeW - rad.ToBaseW) / 1000), Tone.Calm, tip));
            }
            if (rad.PanelsFull > 0)
                rows.Add(new DeckRow("Radiator panels", $"{rad.Panels} of {rad.PanelsFull}", rad.Panels < rad.PanelsFull ? Tone.Notice : Tone.Calm,
                    string.Format(Inv, "They let it run up to {0:0} of {1:0} kW. Each one more, close by, lets it run harder", rad.AllowedW / 1000, rad.RatedW / 1000)) { Bar = Math.Clamp(rad.Panels / (double)rad.PanelsFull, 0, 1), Meter = Meter.Level });
            else if (rad.Capped) rows.Add(new DeckRow("Held back by its heat", string.Format(Inv, "{0:0.0} kW", rad.CapacityW / 1000), Tone.Warning, "Its radiator can shed no more, so the output is held to that"));
        }
        return rows;
    }

    public static DeckCard Colonist(ColonySnapshot s, CrewMemberSnap c)
    {
        var card = Cards.Colonist(s, c);   // the why line and where they are come from the one card
        Tone T(double v) => v < 0.25 ? Tone.Critical : v < 0.5 ? Tone.Warning : Tone.Calm;
        DeckRow Need(string name, double v, Tone tone, string tip = "") => new(name, string.Format(Inv, "{0:0}%", v * 100), tone, tip) { Bar = Math.Clamp(v, 0, 1), Meter = Meter.Level, Need = c.Alive ? name.ToLowerInvariant() : null };
        var body = new List<DeckRow>
        {
            Need("Air", c.O2, T(c.O2)), Need("Water", c.Water, T(c.Water)), Need("Food", c.Food, T(c.Food)),
            Need("Rest", c.Rested, c.Rested < 0.15 ? Tone.Critical : c.Rested < WarnRested ? Tone.Warning : c.Rested < 0.5 ? Tone.Notice : Tone.Calm, (c.WorkSpeed < 1 - 1e-9 ? string.Format(Inv, "Works at {0:0}% speed until rested. ", c.WorkSpeed * 100) : "Rested: works at full speed. ") + "Work in a suit takes it, any rest gives it back: bed the most. Near 5% they stay in"),
            NightRow(s, c),
            Need("Warmth", c.Warm, T(c.Warm), double.IsNaN(c.HomeK) ? "" : $"Their home's air: {Cdeg(c.HomeK)}"),
        };
        var life = new List<DeckRow>
        {
            Need("Company", c.Company, Tone.Calm, "Comes back at meals and in free time with others. Low, it weighs on their mood and harms nobody"),
            Need("Comfort", c.Comfort, Tone.Calm, "A bunk of their own, room to live in, a warm home"),
            Need("Clean", c.Clean, Tone.Calm, "Wet wipes keep it at half; somewhere to wash does the rest"),
        };
        if (c.Alive && s.Link is { TextsOnly: true } texts)
            life.Insert(1, new("From home", "texts only", texts.CallsShare < 0.6 ? Tone.Notice : Tone.Calm, "Text messages, a few lines at a time. With the base's own dish it stays half full, and from sol 7 nobody gets past content. A comms mast brings video letters") { Bar = texts.CallsShare, Meter = Meter.Level });
        else if (c.Alive && s.Link is { } full)
            life.Insert(1, new("From home", string.Format(Inv, "{0:0}%", full.CallsShare * 100), Tone.Calm, "Video letters from home, every sol. It takes a few sols to fill") { Bar = full.CallsShare, Meter = Meter.Level });
        DeckRow? bunk = null;
        if (c.Alive)
        {
            string home = s.Buildings.FirstOrDefault(b => b.Id == c.HomeId)?.Name ?? c.HomeId;
            bunk = new DeckRow("Home", c.HasBed ? home : "no bunk", c.HasBed ? Tone.Calm : Tone.Notice, c.HasBed ? "Their own bunk: they sleep here and eat at its galley" : $"No free bunk when they landed: they sleep crowded in {home} until one frees");
            life.Add(new DeckRow("Rays", string.Format(Inv, "{0:0} mSv", c.DoseMsv), c.DoseMsv > s.DoseLimitMsv ? Tone.Warning : Tone.Calm,
                string.Format(Inv, "Cosmic rays since they landed. {0:0.#} mSv a year where they are now; the career limit is {1:0} mSv", c.DoseRateMsvYr, s.DoseLimitMsv)) { Bar = s.DoseLimitMsv > 0 ? Math.Clamp(c.DoseMsv / s.DoseLimitMsv, 0, 1) : null, Meter = Meter.Load, Need = "rays" });
        }
        Tone tone = !c.Alive ? Tone.Critical : card.Why.StartsWith("Low", StringComparison.Ordinal) || card.Why.StartsWith("Stuck", StringComparison.Ordinal) ? Tone.Warning
            : c.ByYou || !double.IsNaN(c.BadDayEndS) ? Tone.Notice : Idle(c) ? Tone.Calm : Tone.Good;

        // now and next: what they do, then the clock of their day
        var now = new List<DeckRow>();
        foreach (var line in card.Lines)
        {
            if (line.StartsWith("O2 ", StringComparison.Ordinal) || line.StartsWith("Home: ", StringComparison.Ordinal)) continue;
            if (!line.StartsWith("Next: ", StringComparison.Ordinal)) { now.Add(new DeckRow(line, "")); continue; }
            foreach (var bit in line[6..].Split(" · "))
                now.Add(bit.IndexOf(" at ", StringComparison.Ordinal) is var k && k > 0 && bit.Length == k + 9 ? new DeckRow(Cap(bit[..k]), bit[(k + 4)..]) : new DeckRow("Then " + bit, ""));
        }
        if (bunk != null) now.Add(bunk);
        var work = new List<DeckRow>();
        for (int w = 0; w < WorkKind.Names.Length && !c.Child; w++)
        {
            int level = c.Priorities.Count > w ? c.Priorities[w] : WorkKind.Normal;
            work.Add(new DeckRow(Cap(WorkKind.Names[w]), LevelWord(level), level == WorkKind.Never ? Tone.Notice : level == 1 ? Tone.Good : Tone.Calm, "How soon they take this work. Set it in the Job order (J)"));
        }
        now.InsertRange(0, HoursRows(s, c));
        if (OrderRows(s, c) is { Count: > 0 } order) now.InsertRange(0, order);
        var mood = c.Alive ? MoodColumn(s, c) : null;
        if (mood != null) mood = mood with { Rows = mood.Rows.Take(1).Select(r => r with { Left = "Mood" }).Concat(life.Where(r => r.Left is "Company" or "Comfort")).Concat(mood.Rows.Skip(1)).ToList(), Note = mood.Rows[0].Left };
        body.AddRange(life.Where(r => r.Left is not ("Company" or "Comfort")));
        if (work.Any(r => r.Right == "never")) now.Add(new DeckRow("Work", $"{work.Count(r => r.Right != "never")} of {work.Count} kinds", Tone.Calm, string.Join("\n", work.Select(r => $"{r.Left}: {r.Right}")) + "\nSet it in the Job order (J)"));
        var panels = new List<DeckPanel> { new(new[] { new DeckColumn("NOW AND NEXT", now) }), new(new[] { new DeckColumn("BODY", body) { Standing = true } }, 1.45) };
        if (mood != null) panels.Add(new DeckPanel(new[] { mood }, 1.45));
        string who = c.Traits.Count > 0 ? string.Join(", ", c.Traits.Select(t => t.Label)) : "Colonist";
        if (c.Child) who = string.Format(Inv, "Child, {0} old · {1}", Sols(s.Sol - c.BornSol), who); else if (!double.IsNaN(c.BornSol)) who = "Mars-born · " + who;
        return new DeckCard(c.Name, c.Outside ? who + " · in a suit outside" : who, Sentence(StatusIn(s, c)), tone, card.Why, "crew", panels.SelectMany(p => p.Columns).ToList()) { Panels = panels, Notes = new[] { who, c.Outside ? "Outside, in a suit" : "" } };
    }

    /// <summary>A work level as a word: a bare 2 says nothing to somebody who has not read the key.</summary>
    public static string LevelWord(int level) => level switch { WorkKind.Never => "never", 1 => "first", 3 => "last", _ => "normal" };

    // ---- the Colony tab -------------------------------------------------------------------------------------------

    /// <summary>The colony at a glance: people first, then what the strip above does not say (each store's fill, the plants' racks).</summary>
    public static IReadOnlyList<DeckColumn> Colony(ColonySnapshot s, ForecastSnapshot? f, GameData data)
    {
        var st = Stores(s);
        int working = 0, asleep = 0, outside = 0;
        foreach (var c in s.Colonists)
        {
            if (!c.Alive) continue;
            if (c.Doing == CrewDoing.Sleeping) asleep++;
            else if (c.Job is not (CrewJob.None or CrewJob.Eat or CrewJob.Rest or CrewJob.Use)) working++;
            if (c.Outside) outside++;
        }
        var crew = new List<DeckRow>
        {
            new("Working", $"{working} of {s.Crew.Alive}", Tone.Calm, $"{asleep} asleep, the rest eat, rest or have time off"),
            new("Outside in suits", outside.ToString(Inv)),
        };
        if (s.Crew.Alive > 0)
        {
            var mood = ColonyMoodRow(s);
            crew.Insert(0, new DeckRow("Mood", MoodName(s.Crew.Feeling), mood.Tone, mood.Right + ". " + mood.Tip) { Bar = Math.Clamp(s.Crew.Mood, 0, 1), Meter = Meter.Level });
            if (ColonyCause(s) is { Length: > 0 } cause) crew.Insert(1, new DeckRow("On their minds: " + cause, "", Tone.Calm, mood.Tip));
        }
        if (s.Crew.Dead > 0) crew.Add(new DeckRow("Dead", s.Crew.Dead.ToString(Inv), Tone.Critical));
        if (s.Colonists.Where(c => c.Alive && !double.IsNaN(c.DueSol)).ToList() is { Count: > 0 } due)
            crew.Add(new DeckRow("Babies on the way", string.Format(Inv, "{0}, sol {1:0}", due.Count, due.Min(c => c.DueSol)), Tone.Good, string.Join(", ", due.OrderBy(c => c.DueSol).Take(6).Select(c => $"{c.Name} sol {c.DueSol:0}"))));
        else if (BabyRow(s) is { } babies && crew.Count < 4) crew.Add(babies);

        var power = new List<DeckRow>
        {
            new("Battery", string.Format(Inv, "{0:0}%", s.BatteryFrac * 100), Tone.Calm, string.Format(Inv, "{0:0.0} of {1:0.0} kWh", s.BatteryFrac * s.BatteryCapacityJ / 3.6e6, s.BatteryCapacityJ / 3.6e6)) { Bar = Math.Clamp(s.BatteryFrac, 0, 1), Meter = Meter.Level },
            new("Made", Kw1(s.GenerationW)),
            new("Used", Kw1(s.LoadW)),
        };
        var rests = Resting(s);
        int shortOf = s.Cuts.Where(c => c.Resource == "power" && !c.Spare && !rests.Contains(c.BuildingId)).Select(c => c.BuildingId).Distinct().Count();
        power.Add(shortOf > 0 ? new DeckRow("Short of power", Plural(shortOf, "building"), Tone.Warning, "The Power tab says which, and why")
            : rests.Count > 0 ? new DeckRow("Saving the battery", Plural(rests.Count, "building"), Tone.Calm, "The battery is at their step: they rest or go slow till the sun and the wind give enough, or it has charged. The Power tab says which") : new DeckRow("Everything has power", "", Tone.Good));

        DeckRow Store(StoreSnap x, string tip = "") => new(x.Name, Mass(x.Level), x.Level >= x.Capacity * 0.995 && x.Capacity > 0 && tip.Length > 0 ? Tone.Notice : Tone.Calm,
            $"{x.Name}: {Mass(x.Level)}{(double.IsInfinity(x.Capacity) ? "" : " of " + Mass(x.Capacity))}" + (tip.Length > 0 ? ". " + tip : "")) { Bar = x.Capacity > 0 ? Math.Clamp(x.Level / x.Capacity, 0, 1) : null };
        var stores = new List<DeckRow>();
        foreach (var l in s.Labels.Values.Where(l => l.Cell is "water" or "food" or "stores").OrderBy(l => l.Cell == "stores").ThenBy(l => l.Order))   // what the crew eat and drink first
        {
            if (!st.TryGetValue(l.Id, out var x) || x.Capacity <= 0) continue;
            // the water cell's two share a row, so the column's five lines reach the tanks and the waste bin
            if (l.Cell == "water" && InCell(s, l.Cell) is { Count: 2 } two && st.TryGetValue(two[1].Id, out var dirty) && dirty.Capacity > 0)
            {
                if (l.Id == two[0].Id) stores.Add(Store(x) with { Left = "Water (dirty)", Right = x.Level < 10000 && dirty.Level < 10000 ? string.Format(Inv, "{0:0} ({1:0}) kg", x.Level, dirty.Level) : $"{Mass(x.Level)} ({Mass(dirty.Level)})",
                    Tip = $"{Store(x).Tip}\n{Store(dirty).Tip}" });
                continue;
            }
            stores.Add(Store(x));
        }
        var plants = new List<DeckRow>();
        foreach (var l in s.Labels.Values.Where(l => l.Tip.Length > 0 && l.PieceKg <= 0))
            if (st.TryGetValue(l.Id, out var x) && x.Capacity > 0) plants.Add(Store(x, l.Tip));

        var cols = new List<DeckColumn> { new("CREW", crew.Concat(Standards(s)).ToList()), new("POWER", power), new("STORES", stores) };
        // what stood in the top strip till 25 Dec: how long without Earth, the line to it, how far the forecast looks
        var earth = new List<DeckRow>();
        if (QuietRow(s, data) is { } quiet) earth.Add(quiet);
        earth.AddRange(LinkLine(s));
        earth.Add(new DeckRow("Forecast", f == null ? "running…" : $"{f.HorizonSols:0} sols ahead", Tone.Calm, "How it goes if you change nothing"));
        foreach (var l in s.Labels.Values.Where(l => l.PieceKg > 0))   // what comes in whole pieces from Earth, while there are any
            if (st.TryGetValue(l.Id, out var x) && Math.Floor(x.Level / l.PieceKg + 1e-6) is var n && n >= 1)
                earth.Add(new DeckRow(Cap(l.Pieces), n.ToString("0", Inv), Tone.Calm, $"{Cap(Why.Amount(s.Labels, l.Id, x.Level))}. {l.Tip}"));
        cols.Add(new DeckColumn("EARTH AND AHEAD", earth));
        if (plants.Count > 0) cols.Add(new DeckColumn("MARS-MADE", plants));
        var closed = s.Buildings.Where(b => b.Room is { Stage: not RoomStage.InUse }).Select(b => b.Name).ToHashSet(StringComparer.Ordinal);
        if (StormColumn(s, f) is { } storm) cols.Add(storm);
        else if (s.Volumes.Count > 0)
            cols.Add(new DeckColumn("COLDEST ROOMS", s.Volumes.Where(v => v.KeptLow == LowHeat.No && !closed.Contains(v.Name)).OrderBy(v => v.TempK).Take(3).Select(v => new DeckRow(v.Name, string.Format(Inv, "{0:0} °C", v.TempK - 273.15), TempTone(v.TempK, null), HeatTip(v)))
                .Append(new DeckRow("Outside", string.Format(Inv, "{0:0} °C", s.OutsideK - 273.15))).ToList()));
        return cols;
    }

    static string Kw1(double w) => string.Format(Inv, "{0:0.0} kW", w / 1000);
}

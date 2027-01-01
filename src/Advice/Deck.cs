using System.Globalization;
using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>How loud a word is: the console colours by it (calm ink, notice blue, warning amber, critical red).</summary>
public enum Tone { Calm, Good, Notice, Warning, Critical }

/// <summary>How a row's meter is read. Progress (and any plain amount): one calm colour. Level: a low one is bad. Load: a high one is.</summary>
public enum Meter { Progress, Level, Load }

/// <summary>One line of a console column: what, how much, its tone, and its hover.</summary>
public sealed record DeckRow(string Left, string Right, Tone Tone = Tone.Calm, string Tip = "", string? Pick = null)
{
    /// <summary>How full it is, 0 to 1: the lights of its meter. Null: no meter.</summary>
    public double? Bar { get; init; }
    public Meter Meter { get; init; }
    /// <summary>The need whose own lines its lights turn at (data/console.json led.needs). Null: the lines of its kind of meter.</summary>
    public string? Need { get; init; }
    /// <summary>Small keys at the row's right end, in place of its number (the worker number: − 3 of 8 + Auto). Null: none.</summary>
    public IReadOnlyList<RowKey>? Keys { get; init; }
    /// <summary>In a column with a middle one (what it takes and what it makes): the amount there.</summary>
    public string Mid { get; init; } = "";
}

/// <summary>One column of the console's centre card: a small-caps head and its lines.</summary>
public sealed record DeckColumn(string Head, IReadOnlyList<DeckRow> Rows)
{
    /// <summary>What the panel remembers its lamps by from one second to the next: the head, unless a number stands in that, for then it is another one each time.</summary>
    public string Key { get; init; } = Head;
    /// <summary>The places of a building or a site, each a key: they stand where the rows would. Null: none.</summary>
    public SeatPlan? Seats { get; init; }
    /// <summary>What a plant makes, a tile an item: they stand where the rows would. Null: none.</summary>
    public IReadOnlyList<ItemTile>? Tiles { get; init; }
    /// <summary>A few words at the right end of the head.</summary>
    public string Note { get; init; } = "";
    /// <summary>Its meters stand up side by side, each with its number beside it and its name under it, where the panel has the room.</summary>
    public bool Standing { get; init; }
    /// <summary>The head of a middle column of amounts (DeckRow.Mid); empty: there is none.</summary>
    public string Mid { get; init; } = "";
}

/// <summary>One of a card's three sunk panels: its columns side by side, and how wide it is against the others.</summary>
public sealed record DeckPanel(IReadOnlyList<DeckColumn> Columns, double Wide = 1);

/// <summary>The selection card: the name, what it is, its state in a pill, the why line, and its columns. Kind picks the picture.</summary>
public sealed record DeckCard(string Title, string Sub, string Status, Tone StatusTone, string Why, string Kind, IReadOnlyList<DeckColumn> Columns)
{
    /// <summary>Up to three panels. A card that does not say how gets a column in each, the rest beside each other in the last.</summary>
    public IReadOnlyList<DeckPanel> Panels
    {
        get => _panels ?? (Columns.Count <= 3 ? Columns.Select(c => new DeckPanel(new[] { c })).ToList()
            : Columns.Take(2).Select(c => new DeckPanel(new[] { c })).Append(new DeckPanel(Columns.Skip(2).ToList(), Math.Min(2, Columns.Count - 2))).ToList());
        init => _panels = value;
    }
    readonly IReadOnlyList<DeckPanel>? _panels;
    /// <summary>The picture tiles of what can be fitted to it, at the card's right end. Null: nothing can.</summary>
    public UpgradeTiles? Upgrades { get; init; }
    /// <summary>Its priority lever, at the right of its name and state. Null: it has none.</summary>
    public PriorityLever? Lever { get; init; }
    /// <summary>Small words at the right of its name and of its state (its place in the queue).</summary>
    public IReadOnlyList<string> Notes { get; init; } = Array.Empty<string>();
    /// <summary>How scratched and how dusty its frame looks, 0 to 1: a building that wants its parts or a wipe. 0: it is fine.</summary>
    public double Scratched { get; init; }
    public double Dusty { get; init; }
}

/// <summary>
/// One thing that needs the player, most urgent first. Cell: the top strip cell it lights (power, battery, o2, co2, water, food, crew).
/// BuildingId: the building a click goes to, if there is one.
/// </summary>
public sealed record Need(string Title, string Detail, Tone Tone, string Cell, string? BuildingId)
{
    /// <summary>A hint's button: its verb ("Place crew quarters") and the press id it sends ("place:crew_quarters", "depot:spares_crate").
    /// Only a row with one may be a warning born of a hint (but for a full store); without one it is a notice.</summary>
    public string? Verb { get; init; }
    public string? Press { get; init; }
    /// <summary>The full store row: it moves up in its tone, past everything that is not life support (hints.json full_store_under).</summary>
    public bool Lift { get; init; }
    /// <summary>The offer to close a home that is heated for nobody: it has the card before a goal does (PutGoal).</summary>
    public bool Idle { get; init; }
    /// <summary>The deaths ahead: of the loudest rows HALE-9 speaks this one first, button or not.</summary>
    public bool Doom { get; init; }
    /// <summary>It is happening this minute (a hole in the hull): of the loudest rows HALE-9 speaks of this before anything with a clock.</summary>
    public bool Now { get; init; }
    /// <summary>A storm or a flare, on its way or on: with nothing louder to say HALE-9 speaks of it, button or not.</summary>
    public bool Event { get; init; }
    /// <summary>The trouble it comes from ("power", "spares", "bunks", "lead:KIND"): the rows of one trouble become one (DeckFold.cs). Null: it stands alone.</summary>
    public string? Of { get; init; }
    /// <summary>What kind of consequence it is (hints.json follows: "cold", "dark"...) and of how many; "" is not counted out loud.</summary>
    public string As { get; init; } = "";
    public int N { get; init; } = 1;
    /// <summary>It goes under its trouble when there is one, and is none by itself (a dusty panel, a storm).</summary>
    public bool Joins { get; init; }
    /// <summary>The rest of the plan: what else to do about it, in order, each with its own button.</summary>
    public IReadOnlyList<Need> Steps { get; init; } = Array.Empty<Need>();
    /// <summary>The rows it stands for, shown when the player opens it, and the line that counts them.</summary>
    public IReadOnlyList<Need> Under { get; init; } = Array.Empty<Need>();
    public string Follows { get; init; } = "";
    /// <summary>A step towards something far ahead on the tech map: a row only when that is the goal that counts now.</summary>
    public bool Far { get; init; }
    /// <summary>The goal it is also about: Earth pays for it.</summary>
    public GoalSnap? Goal { get; init; }
    /// <summary>The people it is about ("crew:4"), the worst off first: a click goes to them one after another.</summary>
    public IReadOnlyList<string> Who { get; init; } = Array.Empty<string>();
    /// <summary>A trouble with a clock: how many sols are left, and what kind it is (hale.json heads, ends and remarks: "water", "food", "battery"...).</summary>
    public double? Left { get; init; }
    public string Key { get; init; } = "";
    /// <summary>Good to know, once: he does not go on about it (Heard.cs).</summary>
    public bool Once { get; init; }
}

/// <summary>One top strip cell: a small-caps label, the amount and its unit, and its hover: a row a line.</summary>
public sealed record StripCell(string Id, string Label, string Value, string Unit, IReadOnlyList<DeckRow> Tip)
{
    /// <summary>A plain sentence under the hover's rows.</summary>
    public DeckRow? Note { get; init; }
    /// <summary>The weather display's left part: the sky now.</summary>
    public SkyWords? Sky { get; init; }
    /// <summary>Several amounts side by side in one display (cabin air: O₂, CO₂, N₂). A need that names one of them lights that one.</summary>
    public IReadOnlyList<StripPart> Parts { get; init; } = Array.Empty<StripPart>();
}

/// <summary>The sky now: its state (data/console.json weather.states has the word, the sign and the colour of each) and how long till or
/// how long left, empty when there is nothing to count.</summary>
public sealed record SkyWords(string State, string Small);

/// <summary>One of the amounts of a cell that shows several.</summary>
public sealed record StripPart(string Id, string Sign, string Value, string Unit);

/// <summary>
/// The words of the console (the mission control HUD): read from a snapshot and the forecast, never from anything that writes.
/// Every list here is bounded: a 1000-colonist colony gives the same number of rows as a 4-person one.
/// </summary>
public static partial class Deck
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    public const int MaxNeeds = 24;

    // ---- the top strip ------------------------------------------------------------------------------------------

    /// <summary>How loud a forecast harm is by how far ahead it falls (hints.json alarm_*_within_sols): far off it is something to plan
    /// for (a notice, no slowdown), near it a warning, close a critical. Null: no harm ahead.</summary>
    public static Tone LeadTone(double? sols, GameData data)
        => sols is not { } v ? Tone.Calm : v <= data.Hints.AlarmCriticalWithinSols ? Tone.Critical : v <= data.Hints.AlarmWarningWithinSols ? Tone.Warning : Tone.Notice;

    /// <summary>When the forecast's first death falls, as the strip's day: "by sol 115" ("today" when it is).</summary>
    static string DeathWhen(ColonySnapshot s, ForecastSnapshot f)
    {
        double sol = f.StartSol + (f.DeathSols ?? f.HorizonSols);
        int day = SolDay(s, sol);
        return day == CalendarSol(s.Sol, s.LocalHour) ? "today" : $"by sol {day}";
    }

    /// <summary>A forecast harm close enough to be a row in what needs you (inside hints.json alarm_warning_within_sols).</summary>
    static bool Near(double sols, GameData data) => sols <= data.Hints.AlarmWarningWithinSols;

    /// <summary>A crowded crew ship lands before the first death: its row carries the deaths and the fix.</summary>
    static bool CrowdedExplains(ForecastSnapshot f) => f.CrowdedSols is { } cs && f.DeathSols is { } ds && cs <= ds;

    /// <summary>What the pointer on the clock says: how long a sol is for the player, when it goes by faster, and how fast it runs now (pace: the picked
    /// speed with the hour's own share in it; night: that share; held: an alarm slowed the game and this night stays slow).</summary>
    public static StripCell ClockCell(ColonySnapshot s, GameData data, double pace, double night, bool held)
    {
        var c = data.Clock;
        var rows = new List<DeckRow> { new("Runs now at", pace > 0 ? string.Format(Inv, "{0:0.#}×", pace) : "stopped") };
        if (c.NightTimes > 1) rows.Add(new DeckRow($"{Cards.Clock(c.NightFromH)} to {Cards.Clock(c.NightToH)}", held ? "off since the alarm" : string.Format(Inv, "{0:0.#}× your speed", c.NightTimes), night > 1 ? Tone.Good : Tone.Calm));
        rows.Add(new DeckRow("A sol at 1×", string.Format(Inv, "{0:0} minutes", c.SolRealS(s.SolS) / 60)));
        return new StripCell("clock", "CLOCK", "", "", rows);
    }

    static readonly string[] StripOrder = { "power", "battery", "air", "water", "food", "industry", "spares", "money", "crew", "temp", "weather" };

    /// <param name="goal">The goal that counts now (OneCard.GoalId), for the money's hover.</param>
    public static IReadOnlyList<StripCell> Strip(ColonySnapshot s, ForecastSnapshot? f, GameData data, string? goal = null)
    {
        var cells = new List<StripCell>(8);
        var st = Stores(s);
        // the cells' resources and words come from data/resources.json ("cell", "name", "store")
        var water = InCell(s, "water"); var food = InCell(s, "food"); var spares = InCell(s, "spares"); var industry = InCell(s, "industry");
        // a clock far ahead is a plan, not an alarm (a far one at Warning read as "ALERT" from sol 0)
        Tone ClockTone(double? sols) => f == null ? Tone.Calm : sols != null ? (Tone)Math.Min((int)Tone.Warning, (int)LeadTone(sols, data)) : Tone.Good;

        // made less used, so it is plus while the battery fills; what the machines go without is no use of power, it stands in the hover in words
        double lack = PowerLackW(s), net = s.GenerationW - s.LoadW;
        bool shortNow = ShortNow(s, data);
        int waits = s.PowerDraws.Where(d => d.WantW - d.GotW > 1).Select(d => d.BuildingId).Distinct(StringComparer.Ordinal).Count();
        cells.Add(new StripCell("power", "POWER", Signed(net / 1000, "0.0"), "kW", new[]
        {
            new DeckRow("Generating", Kw(s.GenerationW)),
            new DeckRow("Using", Kw(s.LoadW)),
            net >= 0 ? new DeckRow(s.BatteryFrac < 0.999 && s.BatteryCapacityJ > 0 ? "Over, for the battery" : "Over", Kw(net)) : new DeckRow("Out of the battery", Kw(-net), Tone.Warning),
        }.Concat(shortNow ? new[] { new DeckRow(waits == 1 ? "One machine waits for power" : $"{waits} machines wait for power", Kw(lack) + " more", Tone.Warning, "What they would use if there were enough for everybody") } : Array.Empty<DeckRow>()).ToList()));

        double kwh = s.BatteryFrac * s.BatteryCapacityJ / 3.6e6, capKwh = s.BatteryCapacityJ / 3.6e6;
        cells.Add(new StripCell("battery", "BATTERY", capKwh > 0 ? string.Format(Inv, "{0:0}%", s.BatteryFrac * 100) : "–", "", new[]
            {
                new DeckRow("Holds", string.Format(Inv, "{0:0.0} of {1:0.0} kWh", kwh, capKwh)),
                new DeckRow("Forecast lowest", f == null ? "running…" : string.Format(Inv, "{0:0}%", f.BatteryMinFrac * 100)),
                new DeckRow("Forecast empty", f == null ? "running…" : f.BatteryEmptySols is { } e ? $"in {Sols(e)}" : $"not within {f.HorizonSols:0} sols", ClockTone(f?.BatteryEmptySols), f?.BatteryEmptySols is { } be && InStorm(s, f, be) != null ? "The storm empties it" : ""),
                new DeckRow("By dawn", f?.NightMinBatteryFrac is { } night ? string.Format(Inv, "{0:0}%", night * 100) : f == null ? "running…" : "–"),
            }));

        var (o2, co2, total, rooms) = Air(s);
        double? n2 = null;
        foreach (var a in s.Air) if (a.VolumeM3 > 0 && (n2 == null || a.N2Kpa < n2)) n2 = a.N2Kpa;
        bool airCo2 = f?.AirCell == "co2";
        cells.Add(new StripCell("air", "CABIN AIR", "", "kPa", new List<DeckRow>
        {
            new DeckRow("Lowest room O₂", o2 is { } lo ? string.Format(Inv, "{0:0.0} kPa", lo) : "no rooms"),
            new DeckRow("Highest room CO₂", co2 is { } hi ? string.Format(Inv, "{0:0.00} kPa", hi) : "no rooms"),
            new DeckRow("Lowest room N₂", n2 is { } nl ? string.Format(Inv, "{0:0.0} kPa", nl) : "no rooms"),
            new DeckRow("Cabin pressure", total is { } p ? string.Format(Inv, "{0:0.0} kPa", p) : "–"),
            new DeckRow("Pressurised rooms", rooms.ToString(Inv)),
            new DeckRow(airCo2 ? "CO₂ clock" : "Air clock", f == null ? "running…" : f.AirSols is { } av ? $"{Sols(av)}: {f.AirWhat}" : $"clear for {f.HorizonSols:0} sols", ClockTone(f?.AirSols)),
        }.Concat(O2Rows(s, f, st)).Concat(ToppedUpRows(s, f, data)).ToList())
        {
            Note = O2Note(s, f, st),
            Parts = new StripPart[] { new("o2", "O₂", o2 is { } a2 ? Num(a2, "0.0") : "–", "kPa"), new("co2", "CO₂", co2 is { } c2 ? Num(c2, "0.00") : "–", "kPa"), new("n2", "N₂", n2 is { } n3 ? Num(n3, "0.0") : "–", "kPa") },
        });

        // every room's own temperature: the coldest in the cell, all of them in its tip (never an average)
        if (s.Volumes.Count > 0)
        {
            // shut down by the player (meant to be cold), a new home nobody has moved into, or a room empty tonight: none of them is the room the crew are cold in
            var shut = s.Buildings.Where(b => PutAway(b) || (b.Beds > 0 && b.BedsTaken == 0)).Select(b => b.Id).ToHashSet();
            var cold = s.Volumes.Where(v => v.KeptLow == LowHeat.No && !shut.Contains(v.BuildingId)).DefaultIfEmpty(s.Volumes[0]).MinBy(v => v.TempK)!;
            var hot = s.Volumes.MaxBy(v => v.TempK)!;
            var tip = new List<DeckRow> { new("Outside air", Cdeg(s.OutsideK)) };
            if (f?.TempSols is { } ts) tip.Insert(0, new DeckRow("Cold or heat harms somebody", ts < 0.05 ? "now" : $"in {Sols(ts)}", Tone.Warning));
            foreach (var v in s.Volumes.OrderBy(v => v.TempK).Take(8)) tip.Add(new DeckRow(v.Name + (s.Volumes.Count(x => x.Name == v.Name) > 1 ? $" ({v.Site})" : ""), Cdeg(v.TempK) + (v.KeptLow == LowHeat.No ? "" : ", empty"), TempTone(v.TempK, v)));
            if (s.Volumes.Count > 8) tip.Add(new DeckRow($"… and {s.Volumes.Count - 8} more rooms; hottest {hot.Name}", Cdeg(hot.TempK), TempTone(hot.TempK, null)));
            if (f != null) tip.Add(new DeckRow("Forecast homes", double.IsNaN(f.MinHomeK) ? "–" : $"{Cdeg(f.MinHomeK)} to {Cdeg(f.MaxHomeK)}", f.TempSols != null ? Tone.Warning : Tone.Calm));
            cells.Add(new StripCell("temp", "COLDEST ROOM", Num(cold.TempK - 273.15, "0"), "°C", tip));
        }
        if (s.SparesPerRepairKg > 0)
        {
            int repairs = (int)Math.Floor(s.SparesKg / s.SparesPerRepairKg + 1e-9);
            var (outAt, noneMade) = SparesOut(s, f, data);
            cells.Add(new StripCell("spares", "SPARES", Num(s.SparesKg, "#,0"), "kg",
                [
                    new DeckRow($"{NameOf(spares, 0)} on the pads", st.GetValueOrDefault("spares") is { Capacity: > 0 and < double.PositiveInfinity } shelf ? string.Format(Inv, "{0:0} of {1:0} kg", s.SparesKg, shelf.Capacity) : string.Format(Inv, "{0:0} kg", s.SparesKg)),
                    .. FlowRows(f, "spares", "Used"),
                    new DeckRow("Repairs that leaves", string.Format(Inv, "{0} (at {1:0} kg each)", repairs, s.SparesPerRepairKg), repairs == 0 ? Tone.Warning : Tone.Calm),
                    new DeckRow("Worn parts waiting", s.RepairsOpen.ToString(Inv), s.RepairsOpen > 0 ? Tone.Notice : Tone.Calm),
                    new DeckRow("Broken parts", s.PartsBroken.ToString(Inv), s.PartsBroken > 0 ? Tone.Warning : Tone.Calm),
                    new DeckRow("Dusty panels waiting", s.CleaningsOpen.ToString(Inv)),
                    .. (spares.Count > 0 ? ShipsBringing(s, spares[0].Id) : Array.Empty<DeckRow>()),
                    new DeckRow("No spares", f == null ? "running…" : outAt is { } oq ? (f.SparesOutSols != null ? $"in {Sols(oq)}" : noneMade ? $"in about {Sols(oq)}, none made" : $"in about {Sols(oq)} at this rate") : f.SparesGrowing ? "never, at this rate" : $"none used in {f.HorizonSols:0} sols",
                        outAt is { } o3 && o3 < f!.HorizonSols ? Tone.Warning : outAt != null ? Tone.Notice : Tone.Good,
                        f == null ? "" : InSols("The run ahead: {0:0} kg now, {1:0} kg in {2:0} sols, repairs and the workshop's spares lathe included. ", f.SparesStartKg, f.SparesEndKg, f.HorizonSols) +
                        (f.SparesOutSols != null ? "Under one repair's worth inside the forecast"
                            : noneMade && outAt != null ? "Past the forecast: nobody makes any, and every part wears on as it does now" : outAt != null ? "Past the forecast: its net loss carried on" : f.SparesGrowing ? "The stock grows: the chain makes more than the wear takes" : "No repair falls due in the forecast")),
                    new DeckRow("Forecast first break", f == null ? "running…" : f.BreakSols is { } b2 ? $"{f.BreakPart} in {Sols(b2)}{(f.BreakNoSpares ? ", no spares" : "")}" : $"none in {f.HorizonSols:0} sols", f?.BreakSols != null ? Tone.Warning : Tone.Calm,
                        f?.BreakSols != null ? $"{f.BreakPart} breaks in {Sols(f.BreakSols.Value)}, {(f.BreakNoSpares ? "no spares" : "repair not in time")}{BreakThen(f)}" : ""),
                ]));
        }

        StripCell? steel = null;
        if (IndustryRows(s, st) is { Count: > 0 } ind)
        {
            // the rack in the cell; the rate, and the chain's wall if any (a heap or stack full), in its hover
            StoreSnap? stl = industry.Count > 0 ? st.GetValueOrDefault(industry[0].Id) : null;
            string made = industry.Count > 0 ? industry[0].Id : "";
            // steel being made this tick (kg a sol): the workshop takes it as it comes, so the rate says more than the rack
            double steelKgSol = s.Buildings.SelectMany(b => b.Flows).Where(x => x.Resource == made && x.PerS > 0).Sum(x => x.PerS) * s.SolS;
            var tip = new List<DeckRow> { new($"{NameOf(industry, 0)} being made now", string.Format(Inv, "{0:0.0} kg a sol", steelKgSol), steelKgSol > 0 ? Tone.Good : Tone.Calm,
                $"At the pace of right now, over a whole sol") };
            tip.AddRange(ind);
            foreach (var l in s.Labels.Values.Where(l => l.Tip.Length > 0).OrderBy(l => l.Order))
                if (st.TryGetValue(l.Id, out var full) && full.Capacity > 0 && full.Level >= full.Capacity * 0.995) { tip.Add(new DeckRow($"{Cap(l.Store)} full", "", Tone.Notice)); break; }
            steel = new StripCell("industry", "STEEL", Num(stl?.Level ?? 0, "#,0"), "kg", tip);
        }

        cells.Add(StoreCell(s, "water", "WATER", water.Count > 0 ? st.GetValueOrDefault(water[0].Id) : null, water.Count > 1 ? st.GetValueOrDefault(water[1].Id) : null, NameOf(water, 1), ClockTone(f?.WaterSols), f, f?.WaterSols));
        cells.Add(StoreCell(s, "food", "FOOD", food.Count > 0 ? st.GetValueOrDefault(food[0].Id) : null, null, "", ClockTone(f?.FoodSols), f, f?.FoodSols));

        var crew = s.Crew;
        cells.Add(new StripCell("crew", "CREW", crew.Alive.ToString("#,0", Inv), "", new[]
            {
                new DeckRow("Alive", AliveWords(crew)),
                new DeckRow("Dead", crew.Dead.ToString(Inv), crew.Dead > 0 ? Tone.Critical : Tone.Calm),
                new DeckRow("Lowest O₂ / water / food", string.Format(Inv, "{0:0}% / {1:0}% / {2:0}%", crew.MinO2 * 100, crew.MinWater * 100, crew.MinFood * 100)),
                ColonyMoodRow(s),
                new DeckRow("Rest: lowest, mean", string.Format(Inv, "{0:0}%, {1:0}%", s.Colonists.Where(c => c.Alive).Select(c => c.Rested).DefaultIfEmpty(1).Min() * 100, s.Colonists.Where(c => c.Alive).Select(c => c.Rested).DefaultIfEmpty(1).Average() * 100)),
                new DeckRow("Deaths in the forecast", f == null ? "running…" : f.DeathsAhead > 0 ? $"{f.DeathsAhead}, the first {DeathWhen(s, f)}" : "0",
                    f?.DeathsAhead > 0 ? LeadTone(f.DeathSols ?? f.HorizonSols, data) : Tone.Calm),
            }));

        cells.Add(new StripCell("weather", "WEATHER", Whole(s.OutsideK - 273.15), "°C", WeatherTip(s, f)) { Sky = Sky(s) });
        // the player's order, the same at every size (Ivo, 25 Dec)
        if (steel != null) cells.Add(steel);
        if (MoneyCell(s, data, goal) is { } money) cells.Add(money);
        return cells.OrderBy(x => Array.IndexOf(StripOrder, x.Id)).ToList();
    }

    static StripCell StoreCell(ColonySnapshot s, string id, string label, StoreSnap? store, StoreSnap? second, string secondName, Tone auxTone, ForecastSnapshot? f, double? clock)
    {
        var tip = new List<DeckRow>
        {
            new("Holds", store != null ? string.Format(Inv, "{0:0.0} of {1:0} kg", store.Level, store.Capacity) : "no store"),
        };
        if (second != null) tip.Add(new DeckRow(secondName, string.Format(Inv, "{0:0.0} of {1:0} kg", second.Level, second.Capacity)));
        if (store != null) tip.AddRange(FlowRows(f, store.Resource, store.Resource == "food" ? "Eaten" : "Used"));
        tip.Add(new DeckRow("Forecast", f == null ? "running…" : clock is { } v ? $"runs out in {Sols(v)}" : $"lasts past {f.HorizonSols:0} sols", auxTone,
            "The cargo of the ships on their way is counted in"));
        if (store != null) tip.AddRange(ShipsBringing(s, store.Resource));
        return new StripCell(id, label, store != null ? Num(store.Level, "#,0") : "–", "kg", tip);
    }

    /// <summary>The player shut it: switched off, or closed up (and what is being opened up again is still on its way).</summary>
    static bool PutAway(BuildingSnap b) => b.ShutDown || b.Off || b.Room is { Stage: not RoomStage.InUse };

    // ---- what needs you -----------------------------------------------------------------------------------------

    /// <summary>What needs the player now, most urgent first, at most <see cref="MaxNeeds"/> rows (big groups fold into one row each).</summary>
    public static IReadOnlyList<Need> Needs(ColonySnapshot s, ForecastSnapshot? f, GameData data) => Speak(s, f, data).Needs;

    /// <summary>Everything HALE-9 has to say now, from one look: the rows of what needs you, the goals as they stand, and the one card (DeckVoice.cs).</summary>
    public static Voice Speak(ColonySnapshot s, ForecastSnapshot? f, GameData data, bool everyGoal = false, Heard? heard = null)
    {
        var needs = new List<Need>();
        double hypoxia = data.Crew.Need("hypoxia_kpa"), co2Danger = data.Crew.Need("co2_danger_kpa");
        // somebody died: who, of what and where, for a sol. After that it is in the log and on the memorial, not something to be done
        if (s.Crew.Dead > 0 && s.Colonists.Where(c => c.Death is { } x && s.Sol - x.Sol < data.Hale.DeadSaySols).OrderByDescending(c => c.Death!.Sol).ToList() is { Count: > 0 } lost)
            needs.Add(new Need(lost.Count == 1 ? $"{lost[0].Name} is dead" : lost.Count <= 3 ? $"{And(lost.Select(c => FirstName(c.Name)).ToList())} are dead" : $"{lost.Count} people are dead",
                $"{Cause(lost[0].Death!)}{(lost[0].Death!.Place.Length > 0 ? ", in the " + Low(lost[0].Death!.Place) : "")}", Tone.Critical, "crew", null) { Key = LostKey, Who = lost.Select(c => "crew:" + c.Index.ToString(Inv)).ToList(), Verb = "Show " + FirstName(lost[0].Name) });
        // deaths ahead: never silent, as loud as they are near, with their real cause (DeckDoom.cs); a crowded crew ship that leads to them says so
        // on its own row (a ship far out is a plan, not an alarm: Ivo, 2026-12-19)
        if (f is { DeathsAhead: > 0 } && !CrowdedExplains(f) && !FarYet(s, data, f.DeathSols ?? f.HorizonSols)) needs.Add(DoomNeed(s, f, data));
        var (o2, co2, _, _) = Air(s);
        if (o2 is { } lo && lo < hypoxia) needs.Add(new Need(string.Format(Inv, "Cabin O₂ {0:0.0} kPa", lo), string.Format(Inv, "under the hypoxia line ({0:0} kPa): the crew's O₂ is draining", hypoxia), Tone.Critical, "o2", null));
        if (co2 is { } hi && hi > co2Danger) needs.Add(new Need(string.Format(Inv, "Cabin CO₂ {0:0.0} kPa", hi), string.Format(Inv, "over the danger line ({0:0} kPa)", co2Danger), Tone.Critical, "co2", null));
        needs.AddRange(TroubleNeeds(s, data));
        PoolNeeds(s, needs);
        needs.AddRange(CarryNeeds(s, data));
        // every room past an alarm line, each by its own temperature (a few by name, the rest counted)
        double coldHarm = data.Crew.Need("cold_harm_k"), hotHarm = data.Crew.Need("hot_harm_k"), coldAlarm = data.Crew.Need("cold_alarm_k"), hotAlarm = data.Crew.Need("hot_alarm_k");
        int tempRows = 0, tempMore = 0, unpowered = 0, unpoweredMore = 0;
        foreach (var v in s.Volumes.OrderBy(v => Math.Min(v.TempK - coldAlarm, hotAlarm - v.TempK)))
        {
            bool harm = v.TempK < coldHarm || v.TempK > hotHarm;
            if (!harm && v.TempK >= coldAlarm && v.TempK <= hotAlarm) break;
            var b = s.Buildings.FirstOrDefault(x => x.Id == v.BuildingId);
            // a site still being raised (or taken down) with nobody living in it is not an alarm: it is not a room yet
            if (b?.Work != null && !v.CrewHome) continue;
            // shut down, switched off or closed up by the player: it is meant to be cold, unless somebody is still in there
            if (b != null && (b.ShutDown || !v.CrewHome && v.Crew == 0 && PutAway(b))) continue;
            if (b != null && Why.WarmingUp(b)) continue; // a new home on its way to warm: its card and label say how long
            // cold because its heater is cut: that is the power's trouble, not the room's
            bool dark = v.TempK < coldAlarm && v.HeaterLsW + v.HeaterComfortW < (v.HeaterLsAskW + v.HeaterComfortAskW) * 0.999 - 1;
            if ((dark ? unpowered++ : tempRows++) >= 4) { if (dark) unpoweredMore++; else tempMore++; continue; }
            string line = b != null ? Why.Heat(b, v, s.Cuts.Where(c => c.BuildingId == b.Id).ToList()) ?? $"{v.Name} {Why.C(v.TempK)}" : $"{v.Name} {Why.C(v.TempK)}";
            int colon = line.IndexOf(": ", StringComparison.Ordinal);
            string what = v.TempK < coldHarm ? "under the cold harm line" : v.TempK > hotHarm ? "over the heat harm line" : v.TempK < coldAlarm ? "cold" : "hot";
            // a room nobody lives in and nobody is in (a new room warming up, an empty workshop) harms no one yet: a notice, not an alarm
            needs.Add(new Need(colon > 0 ? line[..colon] : line, (colon > 0 ? line[(colon + 2)..] + "; " : "") + what + (v.CrewHome && harm ? ": the crew's warmth is draining" : ""),
                harm && v.CrewHome ? Tone.Critical : !v.CrewHome && v.Crew == 0 ? Tone.Notice : Tone.Warning, "temp", v.BuildingId) { Of = dark ? "power" : "room:" + v.BuildingId, As = "cold", Joins = !dark });
        }
        if (unpoweredMore > 0) needs.Add(new Need($"{Plural(unpoweredMore, "more room")} cold for want of power", "the coldest room's tip in the strip lists them", Tone.Notice, "temp", null) { Of = "power", As = "cold", N = unpoweredMore });
        if (tempMore > 0) needs.Add(new Need($"{Plural(tempMore, "more room")} past a temperature alarm", "the coldest room's tip in the strip lists them", Tone.Warning, "temp", null));
        // broken parts and worn ones the pad has no spares for
        int brokenRows = 0, wornNoSpares = 0;
        foreach (var b in s.Buildings)
            foreach (var w in b.Wear)
            {
                if (w.Broken)
                {
                    if (brokenRows++ < 4) needs.Add(new Need($"{w.Part}{(w.Part == b.Name ? "" : $" ({b.Name})")} broken", Why.Repair(w), b.Band == "life_support" ? Tone.Critical : Tone.Warning, "spares", b.Id) { Of = Unmended(w) ? "spares" : null, As = "broken" });
                }
                else if (w.Worn && w.Repair is { } j && j.SparesHereKg < j.SparesNeedKg - 1e-6 && j.PadSparesKg < j.SparesNeedKg - j.SparesHereKg - 1e-6 && j.Fetching == 0)
                    if (wornNoSpares++ < 3) needs.Add(new Need($"{w.Part}{(w.Part == b.Name ? "" : $" ({b.Name})")} worn", string.Format(Inv, "{0}; at {1:0}% output, breaks in {2}", Why.Repair(w), w.Output * 100, WearLeft(w, "{0:0.0} sols") ?? "a while"), Tone.Warning, "spares", b.Id) { Of = "spares", As = "worn" });
            }
        if (brokenRows > 4) needs.Add(new Need($"{brokenRows - 4} more parts broken", "each building's card says what its repair waits on", Tone.Warning, "spares", null));
        if (s.CleaningsOpen > 0 && s.Buildings.FirstOrDefault(b => b.Cleaning != null) is { } dusty)
            needs.Add(new Need(s.CleaningsOpen == 1 ? $"{dusty.Name} dusty" : $"{s.CleaningsOpen} panels dusty", string.Format(Inv, "at {0:0}% output: {1}", dusty.Dust * 100, Why.Clean(dusty.Cleaning!)), Tone.Calm, "power", dusty.Id) { Of = "power", As = "dust", N = s.CleaningsOpen, Joins = true });

        // cuts: one row per building while there are few, one row per band and reason when there are many
        var cutsBy = new Dictionary<string, List<CutSnap>>(StringComparer.Ordinal);
        foreach (var c in s.Cuts)
        {
            if (c.Spare) continue;
            if (!cutsBy.TryGetValue(c.BuildingId, out var l)) cutsBy[c.BuildingId] = l = new List<CutSnap>();
            l.Add(c);
        }
        var perBuilding = new List<Need>();
        var dry = new Dictionary<string, string>(StringComparer.Ordinal);   // a clocked stock (resources.json runs_out) that has run out, and the first building that feels it: one row for the stock, not one a valve
        var folded = new Dictionary<(string Band, CutWhy Why, bool Power), (int Count, string First, string Res)>();
        int worn = 0, off = 0, offSources = 0;
        string? firstWorn = null, firstOff = null;
        foreach (var b in s.Buildings)
        {
            if (b.WornOut) { worn++; firstWorn ??= b.Id; continue; }
            if (b.Off) { off++; firstOff ??= b.Id; if (data.Buildings.TryGetValue(b.Kind, out var od) && od.IsPowerSource) offSources++; continue; }
            if (b.Hole != null || IsFilling(b)) continue; // a holed room has its own row (DeckTrouble.cs); a new one filling with air is on its way, and says so if it waits (DeckGas.cs)
            if (!cutsBy.TryGetValue(b.Id, out var cuts)) continue;
            if (b.Heat != null) cuts = cuts.Where(c => c.Part is not ("Heater (life support)" or "Heater (comfort)" or "Radiator pump")).ToList(); // a room's heat speaks by its temperature above
            if (cuts.Any(c => c.Reason == CutWhy.InputShort)) cuts = cuts.Where(c => !(c.Reason == CutWhy.InputShort && TopsUpFullCabin(s, data, b, c.Part))).ToList();
            // a field building on its own panels slows with the sun every evening: its label and card say so, it needs nobody
            if (b.OwnGrid) cuts = cuts.Where(c => c.Resource != "power").ToList();
            if (cuts.Count == 0) continue;
            var main = cuts[0];
            foreach (var c in cuts) if (main.Reason == CutWhy.InputShort && c.Reason != CutWhy.InputShort) main = c;
            bool power = OfPower(main);
            if (main.Reason is CutWhy.InputShort or CutWhy.Short && (main.Reason == CutWhy.InputShort ? main.LimitResource : main.Resource) is { } lacks && data.Resources.TryGetValue(lacks, out var lr) && lr.RunsOut.Length > 0) { dry.TryAdd(lacks, b.Id); continue; }
            // a plant that waits its turn for steel, scrap or a pair of hands is an ordinary day: its card says so, and the plan that needs it does
            if (!power && data.Hints.QuietBands.Contains(b.Band)) continue;
            if (power && b.OperateSeats > 0 && b.Care == null) { if (perBuilding.Count < 6) perBuilding.Add(new Need(b.Name, Why.Rests(main) ? Why.Rest(b, main) : $"waits for power: {Reason(s.Labels, main.Reason, main.Band, "power")}", BandTone(main.Band), "power", b.Id) { Of = "power", As = "dark" }); }
            else if (perBuilding.Count < 6)
            {
                string line = Why.Line(b, cuts, heat: false);
                if (Why.PlantShort(b, cuts) is { } brief) line = $"{b.Name}: {brief.TrimEnd('.')}";
                int colon = line.IndexOf(": ", StringComparison.Ordinal);
                perBuilding.Add(new Need(colon > 0 ? line[..colon] : line, colon > 0 ? line[(colon + 2)..] : "", BandTone(main.Band), CellOf(s, main.Resource), b.Id) { Of = power ? "power" : null, As = "dark" });
            }
            var key = (main.Band, main.Reason, power);
            folded[key] = folded.TryGetValue(key, out var v) ? (v.Count + 1, v.First, v.Res) : (1, b.Id, main.Resource);
        }
        int cutBuildings = folded.Values.Sum(v => v.Count);
        if (cutBuildings <= 6) needs.AddRange(perBuilding);
        else
            foreach (var ((band, why, power), (count, first, res)) in folded.OrderBy(k => Array.IndexOf(s.Bands, k.Key.Band)))
                needs.Add(new Need($"{Plural(count, Why.Band(s, band) + " priority building")} {(power && why == CutWhy.BatteryFloor && BandTone(band) < Tone.Warning ? "saving the battery" : "short")}", Reason(s.Labels, why, band, res), BandTone(band), CellOf(s, res), first) { Of = power ? "power" : null, As = "dark", N = count });
        foreach (var (res, dryAt) in dry)
        {
            if (f?.StockOuts.Any(o => o.Resource == res && Near(o.Sols, data)) == true) continue;   // its clock says it below
            var row = new Need($"{data.Resources[res].Name}: none left", data.Resources[res].RunsOutThen, Tone.Warning, data.Resources[res].RunsOutCell is { Length: > 0 } dc ? dc : CellOf(s, res), dryAt);
            needs.Add(res == "n2_bottled" ? GasOffer(s, data, Stores(s), 1).On(row) : row);
        }
        if (worn > 0) needs.Add(new Need(worn == 1 ? $"{Name(s, firstWorn!)} broken" : $"{worn} buildings broken", "off until repaired", Tone.Warning, "spares", firstWorn));
        if (off > 0) needs.Add(new Need(off == 1 ? $"{Name(s, firstOff!)} switched off" : $"{off} buildings switched off", "by you. Click it and switch it on again", offSources == off ? Tone.Notice : Tone.Calm, "power", firstOff) { Of = offSources == off ? "power" : null, Joins = true });

        // the forecast's clocks: after what is cut now
        if (f != null)
        {
            // a clock far ahead is a plan (notice), near it a warning; the one a crowded crew ship leads to sits on that ship's row
            // a clock with no button further off than the warning lead is no row at all (its strip cell and tip still show it): beat 5,
            // what needs you is hints with buttons and harms close enough to act on
            Tone Clock(double sols) => (Tone)Math.Min((int)Tone.Warning, (int)LeadTone(sols, data));
            bool OnShipRow(double sols) => f.CrowdedThenSols is { } ct && Math.Abs(ct - sols) < 1e-9;
            bool Show(double sols) => Near(sols, data) && !OnShipRow(sols);
            if (f.AirSols is { } a && Show(a)) needs.Add(new Need($"Air runs out in {Sols(a)}", f.AirWhat ?? "", Clock(a), f.AirCell ?? "o2", null) { Of = "air", Joins = true, Left = a, Key = "air" });
            // food and water: said with what answers it as far ahead as the forecast sees (a plant takes tens of sols to pay for, bring and raise);
            // deaths of it ahead carry the button on their own row. A short forecast (a big colony's) is carried on at its own rate, ships' cargo counted
            void Supply(string cell, string res, string verb, DeathCause of)
            {
                var (at, carried) = StockOutSols(s, f, data, res);
                if (at is not { } sols || OnShipRow(sols) || FarYet(s, data, sols)) return;
                var offer = f.DeathCause == of ? new Offer(null, null, "") : SupplyOffer(s, f, data, Stores(s), res);
                if (offer.Press != null || !carried && Near(sols, data))
                    needs.Add(offer.On(new Need($"{NameOf(InCell(s, cell), 0)} {verb} in {(carried ? "about " : "")}{Sols(sols)}",
                        string.Format(Inv, "sol {0}{1}", SolDay(s, f.StartSol + sols), carried ? " at the present rate" : ""), Clock(sols), cell, null) { Left = sols, Key = cell }));
            }
            Supply("water", "water_clean", "runs dry", DeathCause.Thirst);
            Supply("food", "food", "runs out", DeathCause.Hunger);
            // a full battery that empties later does it in the storm on its way: say so, or it reads as wrong
            // further off than the red lead it is said only with its reason: "empty in 14 sols" on sol 2 was the storm nobody had been told of (SKELETON 18e)
            if (f.BatteryEmptySols is { } be && (be <= data.Hints.AlarmCriticalWithinSols || InStorm(s, f, be) != null)) needs.Add(new Need(InStorm(s, f, be) is { } dusty1 ? $"The {dusty1.Label.ToLowerInvariant()} empties the battery {ClockAt(s, f, be)}" : $"Battery empty in {Sols(be)}",
                (InStorm(s, f, be) != null ? string.Format(Inv, "it holds {0:0}% now; ", s.BatteryFrac * 100) : "") + "everything but life support goes dark first", Clock(be), "battery", null) { Of = "power", Left = be, Key = "battery" });
            needs.AddRange(FloorNeeds(s, f));
            // a dug patch running out: loud inside the forecast, a quiet heads-up within twice its length (carried on at this rate)
            if (f.GroundOutSols is { } go && go <= 1e-9)
                needs.Add(new Need($"{f.GroundName} dug out", "its drills stand idle: water now rests on the recyclers and Earth", Tone.Notice, "water", null));
            else if (f.GroundOutSols is { } go2 && Near(go2, data))
                needs.Add(new Need($"{f.GroundName} dug out in {Sols(go2)}", string.Format(Inv, "sol {0}: its drills stop", SolDay(s, f.StartSol + go2)), Clock(go2), "water", null));
            // a clocked stock (resources.json runs_out): loud inside the forecast, a quiet heads-up within twice its length
            foreach (var so in f.StockOuts)
            {
                string what = char.ToUpperInvariant(so.What[0]) + so.What[1..];
                Need? row = so.Sols <= 1e-9 ? new Need($"{what}: none left", so.Then, Tone.Warning, so.Cell, null)
                    : Show(so.Sols) ? new Need($"{what} in {Sols(so.Sols)}", string.Format(Inv, "sol {0}{1}", SolDay(s, f.StartSol + so.Sols), so.Then.Length > 0 ? ": " + so.Then : ""), Clock(so.Sols), so.Cell, null) { Left = so.Sols } : null;
                if (row != null) needs.Add(so.Resource == "n2_bottled" ? GasOffer(s, data, Stores(s), 1).On(row) : row);
            }
            if (f.TempSols is { } ts && Show(ts) && !ColdUnsaid(s, f.TempWhat, ts)) needs.Add(new Need($"{(f.TempWhat?.Contains("cold") == true ? "Cold" : "Heat")} harm {(ts < 0.05 ? "now" : "in " + Sols(ts))}", ColdWhy(s, data, f.TempWhat, ts), Clock(ts), "temp", null) { Of = f.TempWhat?.Contains("cold") == true && unpowered > 0 ? "power" : null, Key = "harm", Verb = BatteryHelps(s, f, data, f.TempWhat, ts) ? "What helps?" : WarmHelps(s, f.TempWhat, ts) ? "Warm the rooms" : null, Press = BatteryHelps(s, f, data, f.TempWhat, ts) ? "hands:storm" : WarmHelps(s, f.TempWhat, ts) ? "storm:homes" : null });
            if (f.BreakSols is { } bk && Near(bk, data))
            {
                // "CO2 scrubber rack breaks in 26.0 sols: no spares -> CO2 over the danger line sol 41"
                needs.Add(new Need($"{f.BreakPart} breaks in {Sols(bk)}", (f.BreakNoSpares ? "no spares" : "its repair does not come in time") + BreakThen(f),
                    f.BreakNoSpares ? (Tone)Math.Min((int)Tone.Warning, (int)LeadTone(bk, data)) : Tone.Notice, "spares", f.BreakBuildingId) { Of = f.BreakNoSpares ? "spares" : null, Left = bk, Key = "break" });
            }
        }

        needs.AddRange(PeopleNeeds(s, f, data));   // by name, where they are (DeckWho.cs)
        if (needs.Any(n => n.As == "chilled")) needs.RemoveAll(n => n.Key == "harm");   // the people it warns of are in it already, by name
        needs.AddRange(MoodNeeds(s, data));
        needs.AddRange(EarthNeeds(s, f, data));
        needs.AddRange(StormNeeds(s, f, data));
        needs.AddRange(PipeNeeds(s, data));
        needs.AddRange(LinkNeeds(s));
        needs.AddRange(QuietNeeds(s, data));
        var at = new Look(s, f, data);
        var purse = NeedList(at);
        needs.AddRange(Hints(at, purse));
        needs.AddRange(TroubleHints(s, data));
        var sorted = Fold(needs, s, f, data).OrderByDescending(n => n.Tone).ToList();   // a stable sort: same tone keeps its order
        LiftRow(sorted, data.Hints);
        var board = Board(at, purse, sorted, everyGoal);
        PutGoal(sorted, board, data);
        // SKELETON 18d: what is left to build before the storm goes over the next nice thing to have
        if (StormNow(s) is { Phase: StormPhase.Warned } && sorted.FindIndex(n => n.Of == "power" && n.Press == "hands:storm") is > 0 and var up && sorted[up] is var urgent && sorted[0].Tone <= urgent.Tone) { sorted.RemoveAt(up); sorted.Insert(0, urgent); }
        var rows = sorted.Take(MaxNeeds).Select(Said).ToList();
        var left = heard?.Left(rows, s, data) ?? rows;
        return new Voice(left, CardOf(s, f, data, left, board), board.Open.Where(g => !IsStep(g.Goal)).ToList()) { All = rows, Bought = JustBought(s, data).ToList() };

        Need Said(Need n) => Unheard(n, s.Link is { Down: true }) is var u && u.Steps.Count + u.Under.Count == 0 ? u with { Detail = Sentence(u.Detail) }
            : u with { Detail = Sentence(u.Detail), Steps = u.Steps.Select(Said).ToList(), Under = u.Under.Select(Said).ToList() };
    }

    /// <summary>Move the full store row up so the small rows do not hide it: within its tone, to just under the last life support row
    /// (a cell of hints.json full_store_under, or the home to build), or to the tone's top when there is none. No other row moves.</summary>
    static void LiftRow(List<Need> rows, HintsDef h)
    {
        int from = rows.FindIndex(n => n.Lift);
        if (from < 0) return;
        var row = rows[from];
        rows.RemoveAt(from);
        int to = rows.FindIndex(n => n.Tone <= row.Tone);
        if (to < 0) to = rows.Count;
        for (int i = to; i < rows.Count && rows[i].Tone == row.Tone; i++)
            if (h.FullStoreUnder.Contains(rows[i].Cell) || rows[i].Press is { } pr && pr.StartsWith("place:", StringComparison.Ordinal) && h.HomeKinds.Contains(pr[6..])) to = i + 1;
        rows.Insert(to, row);
    }

    // ---- the Colony tab -------------------------------------------------------------------------------------------

    /// <summary>The Mars chain's stores, dirt to spares: what each holds of its room, a full heap or stack marked. Empty with no industry built.</summary>
    static List<DeckRow> IndustryRows(ColonySnapshot s, Dictionary<string, StoreSnap> st)
    {
        var rows = new List<DeckRow>();
        // the chain's resources are the ones data gives a tip (data/resources.json), in data order
        foreach (var (id, tip) in s.Labels.Values.Where(l => l.Tip.Length > 0).Select(l => (l.Id, l.Tip)))
        {
            if (!st.TryGetValue(id, out var x) || x.Capacity <= 0) continue;
            bool full = x.Level >= x.Capacity * 0.995;   // a store eases off just short of full
            string held = double.IsPositiveInfinity(x.Capacity) ? Mass(x.Level) : OfRoom(x.Level, x.Capacity);
            rows.Add(new DeckRow(x.Name, held,
                full ? Tone.Notice : Tone.Calm, tip + (full ? " (full)" : "")));
        }
        return rows;
    }

    /// <summary>What a store has of what it can take, in kilos until there is a tonne: "11 kg / 3.0 t", "1.2 / 3.0 t", "20 / 800 kg".</summary>
    static string OfRoom(double kg, double room)
    {
        const double Tonne = 1000;
        return string.Format(Inv, room < Tonne ? "{0:0} / {1:0} kg" : kg < Tonne ? "{0:0} kg / {3:0.0} t" : "{2:0.0} / {3:0.0} t", kg, room, kg / Tonne, room / Tonne);
    }

    // ---- the selection card ---------------------------------------------------------------------------------------

    /// <summary>A wear part's sols to its break at the run it has now, in words; null when it stands or barely turns (a clock past any
    /// colony's life says nothing: an idling lathe read 86954408264700 sols).</summary>
    public static string? WearLeft(WearSnap w, string words) => w.SolsToBreak is { } t && t <= LongestClockSols ? InSols(words, t) : null;
    const double LongestClockSols = 2000;   // three Mars years: the words' limit, not the sim's

    /// <summary>A site (or a building coming down): what it waits on, its kit, its work, who is on it.</summary>
    public static DeckCard Site(ColonySnapshot s, BuildingSnap b, GameData? data = null, ForecastSnapshot? f = null)
    {
        var w = b.Work!;
        string why = Why.Site(b, s);
        bool waiting = why.StartsWith("waiting", StringComparison.Ordinal);
        if (waiting && data != null && SiteMade(s, f, data, w) is { } made) why = "waiting: " + made.Words;
        var (status, tone) = w.Down ? (w.Strip ? "being stripped" : "coming down", Tone.Notice) : Why.AirIn(b) != null ? ("filling with air", Tone.Notice) : waiting ? ("waiting", Tone.Notice) : ("being built", Tone.Good);
        var kit = new List<DeckRow>();
        if (!w.Down)
            foreach (var mt in w.Materials)
            {
                if (mt.Piped)
                {
                    bool gas = mt.Resource == "n2_bottled";
                    kit.Add(new DeckRow(gas ? "Buffer gas in" : "Oxygen in", string.Format(Inv, "{0:0} / {1:0} kg", mt.HaveKg, mt.NeedKg), mt.HaveKg >= mt.NeedKg - 1e-6 ? Tone.Good : mt.SourceKg <= 1e-6 && gas ? Tone.Warning : Tone.Calm,
                        (gas ? "The bigger room's share of the colony's buffer gas, piped from the tanks" : "The bigger room's oxygen, piped from the cabin a little at a time while the O2 machines make it good")
                        + string.Format(Inv, ". The work goes on meanwhile, but it opens only with its air in. {0:0} kg to draw on now", mt.SourceKg)));
                    continue;
                }
                string label = Cap(mt.Word) + " here";
                string src = mt.IsKit ? "on the cargo pad" : mt.HasSource ? $"in the {Why.StoreName(b.Labels, mt.Resource)} ({mt.SourceName})" : $"none: no {Why.StoreName(b.Labels, mt.Resource)} at this site";
                kit.Add(new DeckRow(label, string.Format(Inv, "{0:0} / {1:0} kg", mt.HaveKg, mt.NeedKg), mt.HaveKg < mt.NeedKg - 1e-6 ? Tone.Calm : Tone.Good,
                    (mt.IsKit ? "The site's store for what Earth sends, carried crate by crate from the cargo pad"
                              : $"The site's store for its {Low(mt.Name)}, {(data == null || data.Buildings.Values.Any(d => Makes(d, mt.Resource)) ? "made on Mars" : "sent from Earth")} and carried from the {Why.StoreName(b.Labels, mt.Resource)}") +
                    string.Format(Inv, ". The work goes only as far as the scarcest material here lets it. {0:0} kg {1}; {2:0} kg a trip", mt.SourceKg, src, w.CrateKg)));
                if (mt.HaveKg < mt.NeedKg - 1e-6)
                    kit.Add(new DeckRow(mt.IsKit ? "On the pad" : $"In the {Why.StoreName(b.Labels, mt.Resource)}", mt.HasSource ? string.Format(Inv, "{0:0} kg", mt.SourceKg) : "none here",
                        mt.SourceKg <= 0 ? Tone.Warning : Tone.Calm, mt.IsKit ? $"{mt.Name}: how much is still on the cargo pad" : $"{mt.Name} at this site the crew can carry over"));
            }
        if (waiting && data != null && SiteMade(s, f, data, w) is { Row: { } maker }) kit.Add(maker);
        kit.Add(new DeckRow(w.Down ? "Taken down" : "Done", string.Format(Inv, "{0:0}%", Math.Floor(w.Done * 100)), Tone.Calm,
            string.Format(Inv, "{0:0.0} of {1:0.0} crew-hours", w.DoneS / 3600, w.NeedS / 3600) + (w.LevelS > 0 ? ", the levelling and the building together" : "")));
        if (w.LevelS > 0)
            kit.Add(new DeckRow("Levelling", string.Format(Inv, "{0:0}%", Math.Floor(100 * w.Level)), Tone.Calm,
                string.Format(Inv, "{0:0.0} of {1:0.0} crew-hours: the ground is cut and filled to one level and its rocks are cleared before anything stands on it. It needs no materials, so it can go on while the kit is still coming", Math.Min(w.DoneS, w.LevelS) / 3600, w.LevelS / 3600)));
        if (w.DigM3 > 0)
        {
            kit.Add(new DeckRow("Digging", string.Format(Inv, "{0:0} of {1:0} m³", w.DigM3 * Math.Clamp((w.DoneS - w.LevelS) / Math.Max(1, w.DigS), 0, 1), w.DigM3), Tone.Calm,
                string.Format(Inv, "{0:0} crew-hours of the work are digging; the work goes only as far as the materials in let it", w.DigS / 3600)));
            if (w.SpoilKg > 0)
                kit.Add(new DeckRow("Spoil", string.Format(Inv, "{0:0.0} of {1:0.0} t", w.SpoilDoneKg / 1000, w.SpoilKg / 1000), Tone.Calm,
                    "The dug ground not put back as cover: it goes into the site's regolith heap as the work goes, and what the heap cannot hold is tipped beside the site"));
        }
        if (w.Down && b.Stores.Any(x => x.Capacity > 0)) kit.Add(new DeckRow("What it stores", "in use till it is down", Tone.Calm, "It goes on storing until the work is done; then what is in it moves to the others"));
        kit.AddRange(BackRows(s, w));
        var crew = new List<DeckRow>
        {
            w.Place > 0 ? new("In the queue", (w.Queue > 1 ? $"{w.Place} of {w.Queue}" : "the only one") + (w.First ? ", first" : ""), w.First ? Tone.Good : Tone.Calm,
                "The crew carry to and work at the first site that has something for them to do. Build first (F) puts this one in front of the others; Priority up and down move it too; else the oldest goes first. Repairs come before any of them")
                : new("In the queue", "a driver's", Tone.Calm, "Too far to walk to: whoever drives takes the kit out by rover"),
            SiteSeats(b) ? PaceRow(b) : new("At the site", $"{w.Crew} of {w.Seats}", Tone.Calm, "Crew working on it now, of the most who fit"),
            SiteSeats(b) ? new("", "", Tone.Calm) : new("Carrying", $"{w.Haulers + w.Waiting}", Tone.Calm, "Crew on their way to the pad or a store, waiting there for a load, or carrying one here"),
            new("Power for tools", w.ToolsAskedW > 0 ? string.Format(Inv, "{0:0.0} of {1:0.0} kW", w.ToolsGotW / 1000, w.ToolsAskedW / 1000) : "none now",
                w.ToolsGotW < w.ToolsAskedW * 0.999 ? Tone.Warning : Tone.Calm, "The crew's tools draw this while they work"),
        };
        string sub = PriorityWords(s, b, false);
        var siteCols = new List<DeckColumn> { new(w.Strip ? "STRIPPING" : w.Down ? "TEARDOWN" : "KIT AND WORK", kit), new("CREW", crew) };
        if (SiteSeats(b)) { crew.RemoveAll(r => r.Left.Length == 0); (crew[0], crew[1]) = (crew[1], crew[0]); crew.InsertRange(1, Short(w).Select(x => new DeckRow("Still short", string.Format(Inv, "{0:#,0} kg {1}", x.Kg, x.Word), Tone.Notice, "The work stops there until the stores have it. More people on the site do not help with that"))); siteCols[1] = new("WORK", crew); }
        if (WorkersAt(s, b) is { } who) siteCols.Add(who);
        return new DeckCard(b.Name, sub, status, tone, why, b.Kind, siteCols) { Lever = Lever(s, b, data) };
    }

    /// <summary>What a site waits for that has to be made here first, who makes it and about how long that takes, in the two lines the card has for it, and the pace as a row. Null: it waits for something else.</summary>
    static (string Words, DeckRow? Row)? SiteMade(ColonySnapshot s, ForecastSnapshot? f, GameData data, WorkSnap w)
    {
        if (w.Down || w.Levelling) return null;
        // the material the work has run into, with none of it left to carry over
        if (w.Materials.Where(m => m.NeedKg > 0 && !m.Piped).MinBy(m => m.HaveKg / m.NeedKg) is not { IsKit: false } m || w.Built < m.HaveKg / m.NeedKg - 1e-6 || m.Haulers + m.Waiting > 0 || m.CarriedKg > 0 || m.SourceKg >= Math.Max(m.LoadKg, 1e-6)) return null;
        double kg = Math.Max(0, m.NeedKg - m.HaveKg - m.SourceKg), sol = PaceKg(f, m.Resource);
        string who = WhoMakes(s, f, data, m.Resource, kg);
        if (who.Length == 0) return null;
        if (MakerOf(s, data, m.Resource) is not { } by) return ($"{m.Word}. {who}", null);
        string says = f == null ? "makes it" : sol > LeastPaceKg ? string.Format(Inv, "needs about {0:0} {1}", Math.Max(1, Math.Ceiling(kg / sol)), kg <= sol ? "sol" : "sols") : by.Off ? "is switched off" : "makes none now";
        return ($"{m.Word}: the {Low(by.Name)} {says}", f == null ? null : new DeckRow($"The {Low(by.Name)} makes", string.Format(Inv, "{0:0.0} kg a sol", sol), sol > LeastPaceKg ? Tone.Calm : Tone.Warning, who));
    }

    /// <summary>The "Build first" key on these sites' pad: is it lit, can it be pressed, and its hover.</summary>
    public static (bool On, bool Can, string Tip) FirstKey(IReadOnlyList<BuildingSnap> sites)
    {
        var works = sites.Select(b => b.Work).OfType<WorkSnap>().Where(w => w.Place > 0).ToList();
        if (works.Count == 0) return (false, false, "Too far to walk to: whoever drives takes the kit out by rover");
        bool on = works.All(w => w.First);
        string what = works.Count > 1 ? "them" : "it", now = works[0].Queue > 1 ? $" It is number {works[0].Place} of {works[0].Queue} now." : "";
        return (on, true, on ? $"On: the crew carry to and work at {what} before the other sites. Press to put {what} back in the queue"
            : $"The crew carry to and work at {what} before every other site.{(works.Count > 1 ? "" : now)} Repairs and life support still come first");
    }

    /// <summary>What the toast says once it is pressed.</summary>
    public static string FirstToast(IReadOnlyList<BuildingSnap> sites, bool on)
        => (sites.Count > 1 ? $"{sites.Count} × {sites[0].Name}" : sites[0].Name) + (on ? ": first in the building queue" : ": back in its place in the queue");

    /// <summary>The vehicle colonist c sits in now, or null.</summary>
    public static VehicleSnap? VehicleOf(ColonySnapshot s, CrewMemberSnap c)
        => c.Doing == CrewDoing.Driving ? s.Vehicles.FirstOrDefault(v => v.Aboard && (v.DriverIndex == c.Index || Array.IndexOf(v.Riders, c.Index) >= 0)) : null;

    /// <summary>The small tag over the thing under the mouse: who or what it is, and in a few words what it is doing.</summary>
    public static string HoverTag(ColonySnapshot s, CrewMemberSnap c) => $"{c.Name} · {LoadWords(s, c) ?? StatusIn(s, c)}";

    public static string HoverTag(ColonySnapshot s, BuildingSnap b) => b.Work is { } w
        ? string.Format(Inv, "{0} · {1} {2:0}%", b.Name, w.Strip ? "being stripped" : w.Down ? "coming down" : w.Levelling ? "levelling" : "site", Math.Floor(w.Done * 100))
        : b.Off ? $"{b.Name} · switched off" : TrayLine(s, b) is { } tray ? $"{b.Name} · {tray[..tray.IndexOf('.')].ToLowerInvariant()}" : b.Name;

    /// <summary>The colonist's order from the player: what it is and that it is live (Stop order puts it down).</summary>
    public static List<DeckRow> OrderRows(ColonySnapshot s, CrewMemberSnap c)
    {
        var rows = new List<DeckRow>();
        if (!c.Alive) return rows;
        if (c.OrderWaiting) rows.Add(new DeckRow("Taken at their next step", "waiting", Tone.Notice, "The order reached them; they take it at once, or after the load in their hands is put down"));
        else if (c.ByYou)
        {
            string why = Cards.OrderLine(s, c);
            const string head = "Ordered by you: ";
            rows.Add(new DeckRow(Cap(why.StartsWith(head, StringComparison.Ordinal) ? why[head.Length..] : why), "live", Tone.Notice, "Your order: they keep at it until it is done. X or Stop order puts it down"));
        }
        else if (c.OrderForId != null)
        {
            string name = s.Buildings.FirstOrDefault(b => b.Id == c.OrderForId)?.Name ?? c.OrderForId;
            string pause = c.Job == CrewJob.Eat ? "after their meal" : c.Doing == CrewDoing.Sleeping || c.Job == CrewJob.None && c.Doing == CrewDoing.Indoors ? "in the morning" : "next";
            rows.Add(new DeckRow($"Work on {name}", $"back to it {pause}", Tone.Notice, "Your order stands: they eat and sleep, then go back to it until it is done. X or Stop order puts it down"));
        }
        if (c.SiteSeatId != null)
        {
            string name = s.Buildings.FirstOrDefault(b => b.Id == c.SiteSeatId)?.Name ?? c.SiteSeatId;
            rows.Add(new DeckRow($"Builds {name}", c.JobFor == c.SiteSeatId ? "at it" : c.Doing == CrewDoing.Sleeping ? "asleep" : c.Job == CrewJob.Eat ? "at a meal" : "next", Tone.Notice,
                "A place you gave them: they carry for it and build on it by turns until it stands. They break for meals, bed, danger and a broken life support part, never for dust. X or Stop order takes it away", c.SiteSeatId));
        }
        if (c.SeatId != null)
        {
            var seat = s.Buildings.FirstOrDefault(b => b.Id == c.SeatId);
            string name = seat?.Name ?? c.SeatId;
            rows.Add(new DeckRow($"Seat at {name}", SeatState(c, seat), Tone.Notice,
                $"Given by you: they work {name}'s seat every day, before anything else. While it has nothing to do they help elsewhere, and it stays theirs. They break for meals, bed, air and a broken life support part. X or Stop order takes it away"));
        }
        else if (c.PostId != null)
        {
            var post = s.Buildings.FirstOrDefault(b => b.Id == c.PostId);
            if (post?.Work != null) rows.Add(new DeckRow($"Builds {post.Name}", SeatState(c, post), Tone.Calm, "In an open place there for now: they carry for it and build on it by turns. When they eat or sleep the next spare one steps in", c.PostId));
            else rows.Add(new DeckRow($"Works at {post?.Name ?? c.PostId}", SeatState(c, post), Tone.Calm, c.ShiftH > 0 ? "On the night shift there. When the day's people have taken over they help elsewhere till bed" : "In an open place there for now. When they eat or sleep the next spare one steps in", c.PostId));
        }
        if (!c.HasOrder && c.LastOrder is { } last && s.Sol - last.Sol < 1)
        {
            var (words, tone) = EndWords(last);
            rows.Add(new DeckRow(Cap(OrderName(last)), ShortEnd(last), tone, Cap(words) + ". Ended at " + Cards.Clock(((s.LocalHour - (s.Sol - last.Sol) * 24) % 24 + 24) % 24)));
        }
        return rows;
    }

    /// <summary>Where a colonist with a seat of their own is against it: at it, or why not.</summary>
    /// <summary>A colonist's order on a row of a list: taken, waiting to be taken (a load in hand, the lock cycling), or a seat.</summary>
    static string OrderMark(CrewMemberSnap c) => c.OrderWaiting ? " · your order next" : c.ByYou || c.OrderForId != null ? " · your order" : c.SeatId != null || c.SiteSeatId != null ? " · seat" : "";

    static string SeatState(CrewMemberSnap c, BuildingSnap? seat)
    {
        if (seat == null) return "the plant is gone";
        if (seat.Off) return "plant switched off";
        if (c.Job == CrewJob.Operate && c.JobFor == seat.Id) return c.AtId == seat.Id && c.Doing != CrewDoing.Walking ? "at it" : "on the way";
        if (c.Job == CrewJob.Eat) return "at a meal";
        if (c.Doing == CrewDoing.Sleeping) return "asleep";
        if (c.ByYou || c.OrderForId != null) return "your order first";
        if (c.Job == CrewJob.Haul && c.CarryKg > 0) return "putting a load down";
        return seat.Work == null && !seat.PlaceCalls ? "nothing to do there now" : "coming";
    }

    static string OrderName(OrderEndSnap e)
    {
        string n = e.BuildingName.Length > 0 ? e.BuildingName : "there";
        return e.Job switch
        {
            CrewJob.Build => $"build {n}", CrewJob.Haul => e.BuildingName == "" ? "carry kit" : $"carry kit from {n}", CrewJob.Repair or CrewJob.Spares => $"fix {n}",
            CrewJob.Operate => $"work at {n}", CrewJob.Rest => "rest", CrewJob.Tend => $"tend {n}",
            CrewJob.Go => e.BuildingName == "" ? "go to the spot" : $"go to {n}", _ => n,
        };
    }

    /// <summary>Why the player's order ended, in a few words, and how loud: done is calm, a refusal a warning.</summary>
    public static (string Words, Tone Tone) EndWords(OrderEndSnap e) => e.Why switch
    {
        OrderEndWhy.Done => ("done", Tone.Good),
        OrderEndWhy.Stopped => ("stopped by you", Tone.Calm),
        OrderEndWhy.NoKit => ("can't go on: no kit or material here or at its source", Tone.Warning),
        OrderEndWhy.NothingToCarry => ("can't: nothing on the pad for a site", Tone.Warning),
        OrderEndWhy.PlantIdle => ("can't: the plant has no work now", Tone.Warning),
        OrderEndWhy.Gone => ("can't: the building is gone", Tone.Warning),
        OrderEndWhy.TooYoung => ("can't: a child, too young to work", Tone.Warning),
        OrderEndWhy.ClosedUp => ("can't: the room is closed up", Tone.Warning),
        OrderEndWhy.Holed => ("can't: a hole in its hull, nobody goes in till it is mended", Tone.Warning),
        _ => ("", Tone.Calm),
    };

    static string ShortEnd(OrderEndSnap e) => e.Why switch
    {
        OrderEndWhy.Done => "done", OrderEndWhy.Stopped => "stopped", OrderEndWhy.NoKit => "can't: no kit",
        OrderEndWhy.NothingToCarry => "can't: pad empty", OrderEndWhy.PlantIdle => "can't: no work", OrderEndWhy.Gone => "can't: gone", OrderEndWhy.Holed => "can't: holed", OrderEndWhy.ClosedUp => "can't: closed up", OrderEndWhy.TooYoung => "can't: too young", _ => "",
    };

    /// <summary>The toast after a Jobs cell click: who, which work, the new level and what it does to them.</summary>
    public static string PriorityToast(CrewMemberSnap c, string work, int level) => level switch
    {
        0 => $"{c.Name}: never {work}; they put it down and look again now",
        1 => $"{c.Name}: {work} first; they look again at their work now",
        3 => $"{c.Name}: {work} last; they look again at their work now",
        _ => $"{c.Name}: {work} normal; they look again at their work now",
    };

    /// <summary>The toast when an order ends: "Ada Abara: build Grow module done" / "...: can't go on: no kit ...".</summary>
    public static string OrderEnded(CrewMemberSnap c, OrderEndSnap e) => $"{c.Name}: {OrderName(e)}, {EndWords(e).Words}";

    public static string Level(int v) => v == WorkKind.Never ? "–" : v.ToString(Inv);

    /// <summary>A colonist's state in two words, for the card's pill and the crew lists.</summary>
    /// <summary>A colonist's state in two words. With the snapshot's time, a hauler standing still says which step it is at.</summary>
    public static string Status(CrewMemberSnap c, double nowS = double.NaN) => !c.Alive ? "dead"
        : !double.IsNaN(c.OffTillS) && (c.Doing is CrewDoing.Indoors or CrewDoing.Chore) ? "day off"
        : Idle(c) && c.Doing is CrewDoing.Indoors or CrewDoing.Chore ? "nothing to do"
        : c.Doing == CrewDoing.Hauling && nowS >= c.T1 ? (c.CarryKg <= 0 ? "waiting for a load" : c.AtId == c.JobFor ? "unloading kit" : "loading the cart")
        : c.Doing switch
    {
        CrewDoing.Sleeping => "asleep", CrewDoing.Chore or CrewDoing.Indoors when c.WaitsForLoad => "waiting for the next load",
        CrewDoing.Chore or CrewDoing.Indoors when c.Job == CrewJob.Go && c.Checks != null => $"checking {c.Checks}",
        CrewDoing.Chore => c.Job == CrewJob.Go ? "sent out" : c.Job == CrewJob.Patch ? "fetching a patch kit" : "on a chore", CrewDoing.Walking => c.Job == CrewJob.Eat ? "to a meal" : "walking",
        CrewDoing.WaitingLock => "in the airlock", CrewDoing.Hauling => c.Load != null ? "pushing a cart" : "hauling kit", CrewDoing.Building => "building", CrewDoing.Tending => "tending",
        CrewDoing.FetchingSpares => "fetching spares", CrewDoing.Repairing => "repairing", CrewDoing.Cleaning => c.AtId?.StartsWith("kilopower", StringComparison.Ordinal) == true ? "brushing the reactor" : "cleaning panels", CrewDoing.Operating => "running a plant",
        CrewDoing.Eating => "eating", CrewDoing.Resting => c.AtBench == 1 ? "servicing the suit" : c.AtBench == 2 ? "cleaning seals" : "resting", CrewDoing.Sheltering => "sheltering", CrewDoing.Patching => "patching the hull", CrewDoing.Washing => "washing", CrewDoing.Meeting => "with the others", CrewDoing.Exercising => "working out", CrewDoing.Driving => "aboard", _ => c.Job == CrewJob.Go ? "sent there" : !double.IsNaN(c.BadDayEndS) ? "having a bad day" : "off duty",
    };

    /// <summary>Several colonists picked at once (a box): each one's name and state, and what they share.</summary>
    public static DeckCard Group(ColonySnapshot s, IReadOnlyList<CrewMemberSnap> crew)
    {
        var cols = new List<DeckColumn>();
        // only the rows shown are worded (a box over hundreds of crew must stay cheap: a colonist's why reads the buildings)
        const int per = 5;
        var rows = crew.Take(per * 3).Select(c => new DeckRow(c.Name, Status(c, s.TimeS) + OrderMark(c), c.HasOrder ? Tone.Notice : Tone.Calm, Cards.Colonist(s, c).Why)).ToList();
        for (int k = 0; k < rows.Count && cols.Count < 3; k += per) cols.Add(new DeckColumn(k == 0 ? "CREW" : "", rows.Skip(k).Take(per).ToList()));
        if (crew.Count > per * 3) cols[^1] = cols[^1] with { Rows = cols[^1].Rows.Append(new DeckRow($"+{crew.Count - per * 3} more", "")).ToList() };
        int working = crew.Count(c => c.Job is not (CrewJob.None or CrewJob.Eat or CrewJob.Rest or CrewJob.Use));
        string why = $"{crew.Count} colonists: {working} on colony work, {crew.Count(c => c.Doing == CrewDoing.Sleeping)} asleep, {crew.Count(c => c.HasOrder)} on your orders. Right click a building, site or the pad: they all go";
        return new DeckCard($"{crew.Count} colonists", "Selected", "group", Tone.Calm, why, "crew", cols);
    }

    static string HeatTip(VolumeSnap v) => string.Format(Inv,
        "{0}: {1}. Heaters hold {2} (life support) and {3} (homes); the radiator sheds over {4}. In: machines {5:0.00}, crew {6:0.00}, electric heaters {7:0.00}, reactor {10:0.00} kW. Out: walls {8:0.00}, radiator {9:0.00} kW",
        v.Name, Cdeg(v.TempK), Cdeg(v.LifeSupportFloorK), Cdeg(v.ComfortFloorK), Cdeg(v.CoolAboveK), v.MachinesW / 1000, v.CrewW / 1000, (v.HeaterLsW + v.HeaterComfortW) / 1000, v.WallsW / 1000, v.RadiatorW / 1000, v.PipeW / 1000);

    /// <summary>Under the life support floor or well over the cooling line: warning; under comfort: notice.</summary>
    static Tone TempTone(double k, VolumeSnap? v)
    {
        double ls = v?.LifeSupportFloorK ?? 285.15, cf = v?.ComfortFloorK ?? 293.15, cool = v?.CoolAboveK ?? 297.15;
        return k < ls - 0.5 || k > cool + 3 ? Tone.Warning : k < cf - 0.5 ? Tone.Notice : Tone.Calm;
    }

    public static string Cdeg(double k) => string.Format(Inv, "{0:0.0} °C", k - 273.15);

    // ---- helpers ----------------------------------------------------------------------------------------------------

    /// <summary>The stock (resources.json runs_out_cell "o2": the buffer gas) the cabin air is topped up with, all tanks together, and which way it goes.</summary>
    static IEnumerable<DeckRow> ToppedUpRows(ColonySnapshot s, ForecastSnapshot? f, GameData data)
    {
        if (s.Stores.FirstOrDefault(y => y.Capacity > 0 && data.Resources.TryGetValue(y.Resource, out var rd) && rd.RunsOutCell == "o2") is not { } x) yield break;
        var t = f?.StockTrends.FirstOrDefault(y => y.Resource == x.Resource);
        Tone tone = t?.OutSols is { } at ? (Tone)Math.Min((int)Tone.Warning, (int)LeadTone(at, data)) : Tone.Calm;
        yield return new DeckRow($"{x.Name} in tanks", HeldOf(x.Level, x.Capacity), tone);
        yield return new DeckRow($"{x.Name} trend, ships too", t == null ? "running…" : t.OutSols is <= 1e-9 ? "none left" : t.OutSols is { } left ? $"runs out in {Sols(left)}"
            : Math.Abs(t.KgSol) < 0.05 ? "steady" : string.Format(Inv, "{0:+0.0;−0.0} kg a sol", t.KgSol), tone);
        yield return new DeckRow($"{x.Name} made, used", f?.SolFlows.GetValueOrDefault(x.Resource) is { } w ? string.Format(Inv, "{0:0.0}, {1:0.0} kg a sol", w.MadeKg, w.UsedKg) : "running…");
    }

    /// <summary>What the sol ahead makes and uses of a stored thing, for its cell's hover.</summary>
    static IEnumerable<DeckRow> FlowRows(ForecastSnapshot? f, string resource, string used)
    {
        var w = f?.SolFlows.GetValueOrDefault(resource);
        yield return new DeckRow("Made", w == null ? "running…" : KgSol(w.MadeKg));
        yield return new DeckRow(used, w == null ? "running…" : KgSol(w.UsedKg));
    }
    static string KgSol(double kg) => string.Format(Inv, kg < 100 ? "{0:0.0} kg a sol" : "{0:0} kg a sol", kg);

    // the O₂ the crew live on: the tanks (o2_bottled) and what is made, into the tanks or straight into the cabin air (o2)
    static double O2Made(ForecastSnapshot f) => (f.SolFlows.GetValueOrDefault("o2")?.MadeKg ?? 0) + (f.SolFlows.GetValueOrDefault(O2Tank)?.MadeKg ?? 0);
    const string O2Tank = "o2_bottled";

    static IEnumerable<DeckRow> O2Rows(ColonySnapshot s, ForecastSnapshot? f, Dictionary<string, StoreSnap> st)
    {
        if (st.TryGetValue(O2Tank, out var x) && x.Capacity > 0) yield return new DeckRow(x.Name, string.Format(Inv, "{0} of {1}", Kg1(x.Level), Mass(x.Capacity)));
        yield return new DeckRow("O₂ made", f == null ? "running…" : KgSol(O2Made(f)));
        yield return new DeckRow("O₂ breathed", f == null ? "running…" : KgSol(f.BreathedKgSol));
    }

    /// <summary>What those numbers come to: empty tanks are no trouble while the machines keep up, and when they do not, how long the air lasts.</summary>
    static DeckRow? O2Note(ColonySnapshot s, ForecastSnapshot? f, Dictionary<string, StoreSnap> st)
    {
        if (f == null || s.Crew.Alive == 0) return null;
        if (f.AirCell == "o2" && f.AirSols is { } at) return new DeckRow($"{(O2Made(f) < f.BreathedKgSol ? "The crew breathe more than is made" : "Enough is made today, but not for long")}:\nthe air lasts {Sols(at)}.", "", Tone.Warning);
        bool empty = !st.TryGetValue(O2Tank, out var x) || x.Level < 0.5;   // reads as 0 kg
        if (O2Made(f) >= f.BreathedKgSol * 0.98) return empty ? new DeckRow("Empty is normal: the generators\nmake what the crew breathe.", "", Tone.Good) : null;
        // a CO₂ clock says nothing about how long the O₂ lasts: the CO₂ cell carries it
        return new DeckRow($"The crew breathe more than is made now{(empty ? "" : ",\nthe tanks give the rest")}{(f.AirSols == null ? $": the air lasts\npast {f.HorizonSols:0} sols." : ":\nCO₂ runs out of room before O₂ does.")}", "");
    }

    static Dictionary<string, StoreSnap> Stores(ColonySnapshot s)
    {
        var d = new Dictionary<string, StoreSnap>(StringComparer.Ordinal);
        foreach (var x in s.Stores) d[x.Resource] = x;
        return d;
    }

    /// <summary>The worst room: lowest O₂, highest CO₂, and the pressure of the lowest-O₂ room, over rooms that hold air.</summary>
    public static (double? O2, double? Co2, double? Total, int Rooms) Air(ColonySnapshot s)
    {
        double? o2 = null, co2 = null, total = null;
        int rooms = 0;
        foreach (var a in s.Air)
        {
            if (a.VolumeM3 <= 0) continue;
            rooms++;
            if (o2 == null || a.O2Kpa < o2) { o2 = a.O2Kpa; total = a.O2Kpa + a.Co2Kpa + a.N2Kpa; }
            if (co2 == null || a.Co2Kpa > co2) co2 = a.Co2Kpa;
        }
        return (o2, co2, total, rooms);
    }

    /// <summary>A part that only feeds cabin gases (a regulator from the bottles) while every room holds them near their target: idle or empty, it is no harm.</summary>
    static bool TopsUpFullCabin(ColonySnapshot s, GameData data, BuildingSnap b, string part)
    {
        var p = b.Parts.FirstOrDefault(x => x.Name == part);
        return p != null && p.Out.Count > 0 && p.Out.All(o => data.Spine.StoreTargets.TryGetValue(o.Item1, out var t) && t.FillToKpa is { } kpa
            && s.Air.All(a => a.VolumeM3 <= 0 || (o.Item1 == "o2" ? a.O2Kpa : o.Item1 == "n2" ? a.N2Kpa : 0) >= kpa * data.Hints.CabinTopShare));
    }

    static string Reason(IReadOnlyDictionary<string, ResourceLabel> L, CutWhy why, string band, string res) => why switch
    {
        CutWhy.BatteryFloor => BandTone(band) >= Tone.Warning || res != "power" ? $"{(res == "power" ? "the battery is low, what is" : "the " + Why.Res(L, res))} left is kept for life support" : "the battery is low, what is left is for what matters more",
        CutWhy.Short => $"not enough {Why.Res(L, res)}",
        CutWhy.StoreRate => "the battery can't discharge any faster",
        CutWhy.MinLoad => "what is left is too little for them to run at all",
        CutWhy.InputShort => "something it works with has run out",
        _ => "cut",
    };

    static Tone BandTone(string band) => band is "life_support" or "homes" ? Tone.Warning : Tone.Notice;

    /// <summary>The strip cell a resource lights (data/resources.json "cell"); power when it has none.</summary>
    static string CellOf(ColonySnapshot s, string resource) => s.Labels.TryGetValue(resource, out var l) && l.Cell is { Length: > 0 } c && c != "stores" ? c : "power";

    /// <summary>A strip cell's resources, in data order: the first is its number, the next its second.</summary>
    static List<ResourceLabel> InCell(ColonySnapshot s, string cell) => s.Labels.Values.Where(l => l.Cell == cell).OrderBy(l => l.Order).ToList();
    static string NameOf(List<ResourceLabel> cell, int i) => i < cell.Count ? cell[i].Name : "";
    static string Up(List<ResourceLabel> cell, int i, string none) => i < cell.Count ? cell[i].Name.ToUpperInvariant() : none;

    static string Name(ColonySnapshot s, string id) => s.Buildings.FirstOrDefault(b => b.Id == id)?.Name ?? id;

    public static string Sols(double sols) => string.Format(Inv, "{0:0.0} sols", sols);

    /// <summary>" -> CO2 over the danger line sol 41": what a forecast break leads to, by the sol it happens; empty when nothing follows in the horizon.</summary>
    public static string BreakThen(ForecastSnapshot f)
        => f.BreakThenSols is { } t ? string.Format(Inv, " → {0} sol {1:0}", f.BreakThenWhat, Math.Floor(f.StartSol + t)) : "";

    /// <summary>string.Format for words with whole sols in them: "1 sol", never "1 sols".</summary>
    internal static string InSols(string words, params object?[] with) => OneSol().Replace(string.Format(Inv, words, with), "1 sol");
    [System.Text.RegularExpressions.GeneratedRegex(@"(?<![\d.,])1 sols\b")]
    private static partial System.Text.RegularExpressions.Regex OneSol();

    static string Plural(int n, string word) => n == 1 ? $"1 {word}" : $"{n} {word}s";

    static string Kw(double w) => string.Format(Inv, "{0:0.00} kW", w / 1000);

    static string Num(double v, string fmt) => v.ToString(fmt, Inv);

    static string Signed(double v, string fmt) => (v >= 0 ? "+" : "−") + Math.Abs(v).ToString(fmt, Inv);

    static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}

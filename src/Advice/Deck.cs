using System.Globalization;
using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>How loud a word is: the console colours by it (calm ink, notice blue, warning amber, critical red).</summary>
public enum Tone { Calm, Good, Notice, Warning, Critical }

/// <summary>One line of a console column: what, how much, its tone, and its hover.</summary>
public sealed record DeckRow(string Left, string Right, Tone Tone = Tone.Calm, string Tip = "", string? Pick = null);

/// <summary>One column of the console's centre card: a small-caps head and its lines.</summary>
public sealed record DeckColumn(string Head, IReadOnlyList<DeckRow> Rows);

/// <summary>The selection card: the name, what it is, its state in a pill, the why line, and its columns. Kind picks the picture.</summary>
public sealed record DeckCard(string Title, string Sub, string Status, Tone StatusTone, string Why, string Kind, IReadOnlyList<DeckColumn> Columns);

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
    /// <summary>The deaths ahead: of the loudest rows HALE-9 speaks this one first, button or not.</summary>
    public bool Doom { get; init; }
}

/// <summary>One top strip cell: a small-caps label, the amount and its unit, an optional second amount, and the forecast words beside it.</summary>
public sealed record StripCell(string Id, string Label, string Value, string Unit, string Value2, string Unit2, string Aux, Tone AuxTone, IReadOnlyList<DeckRow> Tip);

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

    public static IReadOnlyList<StripCell> Strip(ColonySnapshot s, ForecastSnapshot? f, GameData data)
    {
        var cells = new List<StripCell>(8);
        var st = Stores(s);
        // the cells' resources and words come from data/resources.json ("cell", "name", "store")
        var water = InCell(s, "water"); var food = InCell(s, "food"); var spares = InCell(s, "spares"); var industry = InCell(s, "industry");
        string Clock(double? sols, string what) => f == null ? "" : sols is { } v ? string.Format(Inv, "{0} in {1}", what, Sols(v)) : string.Format(Inv, "> {0:0} sols", f.HorizonSols);
        // a clock far ahead is a plan, not an alarm (a far one at Warning read as "ALERT" from sol 0)
        Tone ClockTone(double? sols) => f == null ? Tone.Calm : sols != null ? (Tone)Math.Min((int)Tone.Warning, (int)LeadTone(sols, data)) : Tone.Good;

        double net = s.GenerationW - s.LoadW;
        cells.Add(new StripCell("power", "POWER", Signed(net / 1000, "0.0"), "kW", "", "", net >= 0 ? "spare" : "from battery", net >= 0 ? Tone.Calm : Tone.Warning, new[]
        {
            new DeckRow("Generating", Kw(s.GenerationW)),
            new DeckRow("Using", Kw(s.LoadW)),
            new DeckRow(net >= 0 ? "Spare" : "Short (battery covers)", Kw(Math.Abs(net)), net >= 0 ? Tone.Calm : Tone.Warning),
        }));

        double kwh = s.BatteryFrac * s.BatteryCapacityJ / 3.6e6, capKwh = s.BatteryCapacityJ / 3.6e6;
        string batAux = f == null ? "" : f.BatteryEmptySols is { } be ? $"empty in {Sols(be)}" : string.Format(Inv, "lowest {0:0}%", f.BatteryMinFrac * 100);
        cells.Add(new StripCell("battery", "BATTERY", Num(kwh, "0.0"), string.Format(Inv, "of {0:0} kWh", capKwh), "", "", batAux,
            f?.BatteryEmptySols != null ? Tone.Warning : Tone.Calm, new[]
            {
                new DeckRow("Charge", string.Format(Inv, "{0:0}%", s.BatteryFrac * 100)),
                new DeckRow("Holds", string.Format(Inv, "{0:0.0} of {1:0.0} kWh", kwh, capKwh)),
                new DeckRow("Forecast lowest", f == null ? "running…" : string.Format(Inv, "{0:0}%", f.BatteryMinFrac * 100)),
                new DeckRow("Forecast empty", f == null ? "running…" : f.BatteryEmptySols is { } e ? $"in {Sols(e)}" : $"not within {f.HorizonSols:0} sols", ClockTone(f?.BatteryEmptySols)),
            }));

        var (o2, co2, total, rooms) = Air(s);
        bool airO2 = f?.AirCell != "co2", airCo2 = f?.AirCell == "co2";   // the clock sits on the cell that tripped it
        string airAux = airO2 ? Clock(f?.AirSols, "out") : "";
        cells.Add(new StripCell("o2", Up(InCell(s, "o2"), 0, "CABIN O₂"), o2 is { } a ? Num(a, "0.0") : "–", "kPa", "", "", airAux, airO2 ? ClockTone(f?.AirSols) : Tone.Calm, new[]
        {
            new DeckRow("Lowest room O₂", o2 is { } lo ? string.Format(Inv, "{0:0.0} kPa", lo) : "no rooms"),
            new DeckRow("Cabin pressure", total is { } p ? string.Format(Inv, "{0:0.0} kPa", p) : "–"),
            new DeckRow("Pressurised rooms", rooms.ToString(Inv)),
            new DeckRow("Air clock", f == null ? "running…" : airO2 && f.AirSols is { } av ? $"{Sols(av)}: {f.AirWhat}" : $"clear for {f.HorizonSols:0} sols", airO2 ? ClockTone(f?.AirSols) : Tone.Calm),
        }));
        cells.Add(new StripCell("co2", Up(InCell(s, "co2"), 0, "CABIN CO₂"), co2 is { } c ? Num(c, "0.00") : "–", "kPa", "", "", airCo2 ? Clock(f?.AirSols, "over the line") : "", airCo2 ? ClockTone(f?.AirSols) : Tone.Calm, new[]
        {
            new DeckRow("Highest room CO₂", co2 is { } hi ? string.Format(Inv, "{0:0.00} kPa", hi) : "no rooms"),
            new DeckRow("CO₂ clock", f == null ? "running…" : airCo2 && f.AirSols is { } cv ? $"{Sols(cv)}: {f.AirWhat}" : $"clear for {f.HorizonSols:0} sols", airCo2 ? ClockTone(f?.AirSols) : Tone.Calm),
        }));

        // every room's own temperature: the coldest in the cell, all of them in its tip (never an average)
        if (s.Volumes.Count > 0)
        {
            // shut down by the player (meant to be cold), or a new home nobody has moved into: neither is the room the crew are cold in
            var shut = s.Buildings.Where(b => b.ShutDown || (b.Beds > 0 && b.BedsTaken == 0)).Select(b => b.Id).ToHashSet();
            var cold = s.Volumes.Where(v => !shut.Contains(v.BuildingId)).DefaultIfEmpty(s.Volumes[0]).MinBy(v => v.TempK)!;
            var hot = s.Volumes.MaxBy(v => v.TempK)!;
            string tempAux = f?.TempSols is { } ts ? (ts < 0.05 ? "harm now" : $"harm in {Sols(ts)}") : cold.Name;
            var tip = new List<DeckRow> { new("Outside air", Cdeg(s.OutsideK)) };
            foreach (var v in s.Volumes.OrderBy(v => v.TempK).Take(8)) tip.Add(new DeckRow(v.Name + (s.Volumes.Count(x => x.Name == v.Name) > 1 ? $" ({v.Site})" : ""), Cdeg(v.TempK), TempTone(v.TempK, null)));
            if (s.Volumes.Count > 8) tip.Add(new DeckRow($"… and {s.Volumes.Count - 8} more rooms; hottest {hot.Name}", Cdeg(hot.TempK), TempTone(hot.TempK, null)));
            if (f != null) tip.Add(new DeckRow("Forecast homes", double.IsNaN(f.MinHomeK) ? "–" : $"{Cdeg(f.MinHomeK)} to {Cdeg(f.MaxHomeK)}", f.TempSols != null ? Tone.Warning : Tone.Calm));
            cells.Add(new StripCell("temp", "COLDEST ROOM", Num(cold.TempK - 273.15, "0.0"), "°C", s.Volumes.Count > 1 ? Num(hot.TempK - 273.15, "0") : "", s.Volumes.Count > 1 ? "°C hottest" : "",
                tempAux, f?.TempSols != null ? Tone.Warning : Tone.Calm, tip));
        }
        if (s.SparesPerRepairKg > 0)
        {
            int repairs = (int)Math.Floor(s.SparesKg / s.SparesPerRepairKg + 1e-9);
            double? outAt = f?.SparesOutAtRateSols;
            string spAux = f?.BreakSols is { } bs ? $"break in {Sols(bs)}" : s.PartsBroken > 0 ? $"{s.PartsBroken} broken"
                : f == null ? Plural(repairs, "repair") : outAt is { } oa ? (f.SparesOutSols != null ? $"out in {Sols(oa)}" : string.Format(Inv, "lasts {0:0} sols", oa)) : f.SparesGrowing ? "never out" : $"holds {f.HorizonSols:0} sols";
            cells.Add(new StripCell("spares", Up(spares, 0, "SPARES"), Num(s.SparesKg, "0"), "kg", "", "", spAux,
                s.PartsBroken > 0 ? Tone.Warning : f?.BreakSols is { } fb ? ClockTone(fb) : repairs == 0 ? Tone.Notice : Tone.Calm,
                [
                    new DeckRow($"{NameOf(spares, 0)} on the pads", string.Format(Inv, "{0:0} kg", s.SparesKg)),
                    new DeckRow("Repairs that leaves", string.Format(Inv, "{0} (at {1:0} kg each)", repairs, s.SparesPerRepairKg), repairs == 0 ? Tone.Warning : Tone.Calm),
                    new DeckRow("Worn parts waiting", s.RepairsOpen.ToString(Inv), s.RepairsOpen > 0 ? Tone.Notice : Tone.Calm),
                    new DeckRow("Broken parts", s.PartsBroken.ToString(Inv), s.PartsBroken > 0 ? Tone.Warning : Tone.Calm),
                    new DeckRow("Dusty panels waiting", s.CleaningsOpen.ToString(Inv)),
                    .. (spares.Count > 0 ? ShipsBringing(s, spares[0].Id) : Array.Empty<DeckRow>()),
                    new DeckRow("No spares", f == null ? "running…" : outAt is { } oq ? (f.SparesOutSols != null ? $"in {Sols(oq)}" : $"in about {Sols(oq)} at this rate") : f.SparesGrowing ? "never, at this rate" : $"none used in {f.HorizonSols:0} sols",
                        outAt is { } o3 && o3 < f!.HorizonSols ? Tone.Warning : outAt != null ? Tone.Notice : Tone.Good,
                        f == null ? "" : string.Format(Inv, "The run ahead: {0:0} kg now, {1:0} kg in {2:0} sols, repairs and the workshop's spares lathe included. ", f.SparesStartKg, f.SparesEndKg, f.HorizonSols) +
                        (f.SparesOutSols != null ? "Under one repair's worth inside the forecast"
                            : outAt != null ? "Past the forecast: its net loss carried on" : f.SparesGrowing ? "The stock grows: the chain makes more than the wear takes" : "No repair falls due in the forecast")),
                    new DeckRow("Forecast first break", f == null ? "running…" : f.BreakSols is { } b2 ? $"{f.BreakPart} in {Sols(b2)}{(f.BreakNoSpares ? ", no spares" : "")}" : $"none in {f.HorizonSols:0} sols", f?.BreakSols != null ? Tone.Warning : Tone.Calm,
                        f?.BreakSols != null ? $"{f.BreakPart} breaks in {Sols(f.BreakSols.Value)}, {(f.BreakNoSpares ? "no spares" : "repair not in time")}{BreakThen(f)}" : ""),
                ]));
        }

        if (IndustryRows(s, st) is { Count: > 0 } ind)
        {
            // the chain's wall, if any: a heap or stack full, or the steel the workshop waits on
            string indAux = ""; Tone indTone = Tone.Calm;
            foreach (var l in s.Labels.Values.Where(l => l.Tip.Length > 0).OrderBy(l => l.Order))
                if (st.TryGetValue(l.Id, out var full) && full.Capacity > 0 && full.Level >= full.Capacity * 0.995) { indAux = $"{l.Store} full"; indTone = Tone.Notice; break; }

            StoreSnap? stl = industry.Count > 0 ? st.GetValueOrDefault(industry[0].Id) : null, pol = industry.Count > 1 ? st.GetValueOrDefault(industry[1].Id) : null;
            string made = industry.Count > 0 ? industry[0].Id : "";
            // steel being made this tick (kg a sol): the workshop takes it as it comes, so the rate says more than the rack
            double steelKgSol = s.Buildings.SelectMany(b => b.Flows).Where(x => x.Resource == made && x.PerS > 0).Sum(x => x.PerS) * s.SolS;
            var tip = new List<DeckRow> { new($"{NameOf(industry, 0)} being made now", string.Format(Inv, "{0:0.0} kg a sol", steelKgSol), steelKgSol > 0 ? Tone.Good : Tone.Calm,
                $"What the plants made this tick, as a sol's worth") };
            tip.AddRange(ind);
            cells.Add(new StripCell("industry", "INDUSTRY", Num(steelKgSol, "0"), $"kg/sol {WordOf(industry, 0)}", pol != null ? Num(pol.Level, "0") : "", pol != null ? $"kg {WordOf(industry, 1)}" : "",
                indAux.Length > 0 ? indAux : string.Format(Inv, "{0:0} kg in the racks", stl?.Level ?? 0), indTone, tip));
        }

        cells.Add(StoreCell(s, "water", Up(water, 0, "WATER"), water.Count > 0 ? st.GetValueOrDefault(water[0].Id) : null, water.Count > 1 ? st.GetValueOrDefault(water[1].Id) : null, NameOf(water, 1), Clock(f?.WaterSols, "dry"), ClockTone(f?.WaterSols), f, f?.WaterSols));
        cells.Add(StoreCell(s, "food", Up(food, 0, "FOOD"), food.Count > 0 ? st.GetValueOrDefault(food[0].Id) : null, null, "", Clock(f?.FoodSols, "gone"), ClockTone(f?.FoodSols), f, f?.FoodSols));

        var crew = s.Crew;
        // deaths far off read as how long everyone is safe for (the tip still counts them); near, the count and when
        double? deathAt = f is { DeathsAhead: > 0 } ? f.DeathSols ?? f.HorizonSols : null;
        bool deathNear = deathAt is { } dn && Near(dn, data);
        string crewAux = f == null ? "" : deathNear ? $"{f.DeathsAhead} {(f.DeathsAhead == 1 ? "death" : "deaths")} {DeathWhen(s, f)}"
            : deathAt is { } df ? string.Format(Inv, "safe {0:0} sols", Math.Floor(df)) : "safe";
        cells.Add(new StripCell("crew", "CREW", crew.Alive.ToString(Inv), crew.Dead > 0 ? "alive" : "", crew.Dead > 0 ? crew.Dead.ToString(Inv) : "", crew.Dead > 0 ? "dead" : "",
            crewAux, f == null ? Tone.Calm : deathNear ? LeadTone(deathAt, data) : Tone.Good, new[]
            {
                new DeckRow("Alive", AliveWords(crew)),
                new DeckRow("Dead", crew.Dead.ToString(Inv), crew.Dead > 0 ? Tone.Critical : Tone.Calm),
                new DeckRow("Lowest O₂ / water / food", string.Format(Inv, "{0:0}% / {1:0}% / {2:0}%", crew.MinO2 * 100, crew.MinWater * 100, crew.MinFood * 100)),
                ColonyMoodRow(s),
                new DeckRow("Rest: lowest, mean", string.Format(Inv, "{0:0}%, {1:0}%", crew.MinSleep * 100, crew.MeanSleep * 100)),
                new DeckRow("Deaths in the forecast", f == null ? "running…" : f.DeathsAhead > 0 ? $"{f.DeathsAhead}, the first {DeathWhen(s, f)}" : "0",
                    f?.DeathsAhead > 0 ? LeadTone(f.DeathSols ?? f.HorizonSols, data) : Tone.Calm),
            }));

        bool day = s.SunElevationDeg > 0;
        var (stormAux, stormTone) = StormAux(s);
        cells.Add(new StripCell("sun", "SUN", day ? Num(s.SunlightWm2, "0") : "Night", day ? "W/m²" : "", "", "", stormAux, stormTone, new[]
        {
            new DeckRow("Sunlight on flat ground", string.Format(Inv, "{0:0} W/m²", s.SunlightWm2)),
            new DeckRow("Sun elevation", string.Format(Inv, "{0:0.0}°", s.SunElevationDeg)),
        }.Concat(StormTip(s, f)).ToList()));
        cells.Add(new StripCell("forecast", "FORECAST", f == null ? "…" : f.HorizonSols.ToString("0", Inv), f == null ? "running" : "sols ahead", "", "", "", Tone.Calm, new[]
        {
            new DeckRow("The same solver, run ahead on a copy", ""),
            new DeckRow("Horizon", f == null ? "running…" : $"{f.HorizonSols:0} sols"),
        }));
        return cells;
    }

    static StripCell StoreCell(ColonySnapshot s, string id, string label, StoreSnap? store, StoreSnap? second, string secondName, string aux, Tone auxTone, ForecastSnapshot? f, double? clock)
    {
        var tip = new List<DeckRow>
        {
            new("Holds", store != null ? string.Format(Inv, "{0:0.0} of {1:0} kg", store.Level, store.Capacity) : "no store"),
        };
        if (second != null) tip.Add(new DeckRow(secondName, string.Format(Inv, "{0:0.0} of {1:0} kg", second.Level, second.Capacity)));
        tip.Add(new DeckRow("Forecast", f == null ? "running…" : clock is { } v ? $"runs out in {Sols(v)}" : $"lasts past {f.HorizonSols:0} sols", auxTone,
            "The copy run ahead lands the ships on the way, so their cargo is in this clock"));
        if (store != null) tip.AddRange(ShipsBringing(s, store.Resource));
        return new StripCell(id, label, store != null ? Num(store.Level, "0") : "–", "kg", "", "", aux, auxTone, tip);
    }

    // ---- what needs you -----------------------------------------------------------------------------------------

    /// <summary>What needs the player now, most urgent first, at most <see cref="MaxNeeds"/> rows (big groups fold into one row each).</summary>
    public static IReadOnlyList<Need> Needs(ColonySnapshot s, ForecastSnapshot? f, GameData data)
    {
        var needs = new List<Need>();
        double hypoxia = data.Crew.Need("hypoxia_kpa"), co2Danger = data.Crew.Need("co2_danger_kpa");
        if (s.Crew.Dead > 0) needs.Add(new Need($"{Plural(s.Crew.Dead, "colonist")} dead", "the why card of each one says where and how", Tone.Critical, "crew", null));
        // deaths ahead: never silent, as loud as they are near, with their real cause (DeckDoom.cs); a crowded crew ship that leads to them says so
        // on its own row (a ship far out is a plan, not an alarm: Ivo, 2026-12-19)
        if (f is { DeathsAhead: > 0 } && !CrowdedExplains(f)) needs.Add(DoomNeed(s, f, data));
        var (o2, co2, _, _) = Air(s);
        if (o2 is { } lo && lo < hypoxia) needs.Add(new Need(string.Format(Inv, "Cabin O₂ {0:0.0} kPa", lo), string.Format(Inv, "under the hypoxia line ({0:0} kPa): the crew's O₂ is draining", hypoxia), Tone.Critical, "o2", null));
        if (co2 is { } hi && hi > co2Danger) needs.Add(new Need(string.Format(Inv, "Cabin CO₂ {0:0.0} kPa", hi), string.Format(Inv, "over the danger line ({0:0} kPa)", co2Danger), Tone.Critical, "co2", null));
        needs.AddRange(TroubleNeeds(s, data));
        PoolNeeds(s, needs);
        // every room past an alarm line, each by its own temperature (a few by name, the rest counted)
        double coldHarm = data.Crew.Need("cold_harm_k"), hotHarm = data.Crew.Need("hot_harm_k"), coldAlarm = data.Crew.Need("cold_alarm_k"), hotAlarm = data.Crew.Need("hot_alarm_k");
        int tempRows = 0, tempMore = 0;
        foreach (var v in s.Volumes.OrderBy(v => Math.Min(v.TempK - coldAlarm, hotAlarm - v.TempK)))
        {
            bool harm = v.TempK < coldHarm || v.TempK > hotHarm;
            if (!harm && v.TempK >= coldAlarm && v.TempK <= hotAlarm) break;
            var b = s.Buildings.FirstOrDefault(x => x.Id == v.BuildingId);
            // a site still being raised (or taken down) with nobody living in it is not an alarm: it is not a room yet
            if (b?.Work != null && !v.CrewHome) continue;
            if (b is { ShutDown: true }) continue; // shut down by the player: it is meant to be cold
            if (b != null && Why.WarmingUp(b)) continue; // a new home on its way to warm: its card and label say how long
            if (tempRows++ >= 4) { tempMore++; continue; }
            string line = b != null ? Why.Heat(b, v, s.Cuts.Where(c => c.BuildingId == b.Id).ToList()) ?? $"{v.Name} {Why.C(v.TempK)}" : $"{v.Name} {Why.C(v.TempK)}";
            int colon = line.IndexOf(": ", StringComparison.Ordinal);
            string what = v.TempK < coldHarm ? "under the cold harm line" : v.TempK > hotHarm ? "over the heat harm line" : v.TempK < coldAlarm ? "cold" : "hot";
            // a room nobody lives in and nobody is in (a new room warming up, an empty workshop) harms no one yet: a notice, not an alarm
            needs.Add(new Need(colon > 0 ? line[..colon] : line, (colon > 0 ? line[(colon + 2)..] + "; " : "") + what + (v.CrewHome && harm ? ": the crew's warmth is draining" : ""),
                harm && v.CrewHome ? Tone.Critical : !v.CrewHome && v.Crew == 0 ? Tone.Notice : Tone.Warning, "temp", v.BuildingId));
        }
        if (tempMore > 0) needs.Add(new Need($"{Plural(tempMore, "more room")} past a temperature alarm", "the coldest room's tip in the strip lists them", Tone.Warning, "temp", null));
        // broken parts and worn ones the pad has no spares for
        int brokenRows = 0, wornNoSpares = 0;
        foreach (var b in s.Buildings)
            foreach (var w in b.Wear)
            {
                if (w.Broken)
                {
                    if (brokenRows++ < 4) needs.Add(new Need($"{w.Part}{(w.Part == b.Name ? "" : $" ({b.Name})")} broken", Why.Repair(w), b.Band == "life_support" ? Tone.Critical : Tone.Warning, "spares", b.Id));
                }
                else if (w.Worn && w.Repair is { } j && j.SparesHereKg < j.SparesNeedKg - 1e-6 && j.PadSparesKg < j.SparesNeedKg - j.SparesHereKg - 1e-6 && j.Fetching == 0)
                    if (wornNoSpares++ < 3) needs.Add(new Need($"{w.Part}{(w.Part == b.Name ? "" : $" ({b.Name})")} worn", string.Format(Inv, "{0}; at {1:0}% output, breaks in {2}", Why.Repair(w), w.Output * 100, WearLeft(w, "{0:0.0} sols") ?? "a while"), Tone.Warning, "spares", b.Id));
            }
        if (brokenRows > 4) needs.Add(new Need($"{brokenRows - 4} more parts broken", "each building's card says what its repair waits on", Tone.Warning, "spares", null));
        if (s.CleaningsOpen > 0 && s.Buildings.FirstOrDefault(b => b.Cleaning != null) is { } dusty)
            needs.Add(new Need(s.CleaningsOpen == 1 ? $"{dusty.Name} dusty" : $"{s.CleaningsOpen} panels dusty", string.Format(Inv, "at {0:0}% output: {1}", dusty.Dust * 100, Why.Clean(dusty.Cleaning!)), Tone.Calm, "power", dusty.Id));

        // cuts: one row per building while there are few, one row per band and reason when there are many
        var cutsBy = new Dictionary<string, List<CutSnap>>(StringComparer.Ordinal);
        foreach (var c in s.Cuts)
        {
            if (!cutsBy.TryGetValue(c.BuildingId, out var l)) cutsBy[c.BuildingId] = l = new List<CutSnap>();
            l.Add(c);
        }
        var perBuilding = new List<Need>();
        var folded = new Dictionary<(string Band, CutWhy Why), (int Count, string First, string Res)>();
        int worn = 0, off = 0;
        string? firstWorn = null, firstOff = null;
        foreach (var b in s.Buildings)
        {
            if (b.WornOut) { worn++; firstWorn ??= b.Id; continue; }
            if (b.Off) { off++; firstOff ??= b.Id; continue; }
            if (b.Hole != null) continue; // a holed room has its own row (DeckTrouble.cs)
            if (!cutsBy.TryGetValue(b.Id, out var cuts)) continue;
            if (b.Heat != null) cuts = cuts.Where(c => c.Part is not ("Heater (life support)" or "Heater (comfort)" or "Radiator pump")).ToList(); // a room's heat speaks by its temperature above
            if (cuts.Any(c => c.Reason == CutWhy.InputShort)) cuts = cuts.Where(c => !(c.Reason == CutWhy.InputShort && TopsUpFullCabin(s, data, b, c.Part))).ToList();
            // a field building on its own panels slows with the sun every evening: its label and card say so, it needs nobody
            if (b.OwnGrid) cuts = cuts.Where(c => c.Resource != "power").ToList();
            if (cuts.Count == 0) continue;
            var main = cuts[0];
            foreach (var c in cuts) if (main.Reason == CutWhy.InputShort && c.Reason != CutWhy.InputShort) main = c;
            if (perBuilding.Count < 6)
            {
                string line = Why.Line(b, cuts, heat: false);
                int colon = line.IndexOf(": ", StringComparison.Ordinal);
                perBuilding.Add(new Need(colon > 0 ? line[..colon] : line, colon > 0 ? line[(colon + 2)..] : "", BandTone(main.Band), CellOf(s, main.Resource), b.Id));
            }
            var key = (main.Band, main.Reason);
            folded[key] = folded.TryGetValue(key, out var v) ? (v.Count + 1, v.First, v.Res) : (1, b.Id, main.Resource);
        }
        int cutBuildings = folded.Values.Sum(v => v.Count);
        if (cutBuildings <= 6) needs.AddRange(perBuilding);
        else
            foreach (var ((band, why), (count, first, res)) in folded.OrderBy(k => Array.IndexOf(s.Bands, k.Key.Band)))
                needs.Add(new Need($"{Plural(count, "building")} cut in {Why.Band(band)}", Reason(s.Labels, why, band, res), BandTone(band), CellOf(s, res), first));
        if (worn > 0) needs.Add(new Need(worn == 1 ? $"{Name(s, firstWorn!)} broken" : $"{worn} buildings broken", "off until repaired", Tone.Warning, "spares", firstWorn));
        if (off > 0) needs.Add(new Need(off == 1 ? $"{Name(s, firstOff!)} switched off" : $"{off} buildings switched off", "by you: Switch on is on its card", Tone.Notice, "power", firstOff));

        // the forecast's clocks: after what is cut now
        if (f != null)
        {
            // a clock far ahead is a plan (notice), near it a warning; the one a crowded crew ship leads to sits on that ship's row
            // a clock with no button further off than the warning lead is no row at all (its strip cell and tip still show it): beat 5,
            // what needs you is hints with buttons and harms close enough to act on
            Tone Clock(double sols) => (Tone)Math.Min((int)Tone.Warning, (int)LeadTone(sols, data));
            bool OnShipRow(double sols) => f.CrowdedThenSols is { } ct && Math.Abs(ct - sols) < 1e-9;
            bool Show(double sols) => Near(sols, data) && !OnShipRow(sols);
            if (f.AirSols is { } a && Show(a)) needs.Add(new Need($"Air runs out in {Sols(a)}", f.AirWhat ?? "", Clock(a), f.AirCell ?? "o2", null));
            // food and water: said with what answers it as far ahead as the forecast sees (a plant takes tens of sols to pay for, bring and raise);
            // deaths of it ahead carry the button on their own row. A short forecast (a big colony's) is carried on at its own rate, ships' cargo counted
            void Supply(double? at, double endKg, double fall, string cell, string res, string verb, DeathCause of)
            {
                bool carried = at == null;
                if (carried && fall > 1e-9)
                {
                    double x = f.HorizonSols + endKg / fall;
                    foreach (var sh in s.Earth?.Ships.Where(z => z.State != ShipState.Down && !z.CargoDown).OrderBy(z => z.LandSol) ?? Enumerable.Empty<ShipSnap>())
                        if (sh.LandSol - f.StartSol is var land && land > f.HorizonSols && land <= x) x += sh.Cargo.Where(c => c.Resource == res).Sum(c => c.Kg) / fall;
                    if (x <= data.Hints.StockLeadSols) at = x;
                }
                if (at is not { } sols || OnShipRow(sols)) return;
                var offer = f.DeathCause == of ? new Offer(null, null, "") : SupplyOffer(s, data, Stores(s), res);
                if (offer.Press != null || !carried && Near(sols, data))
                    needs.Add(offer.On(new Need($"{NameOf(InCell(s, cell), 0)} {verb} in {(carried ? "about " : "")}{Sols(sols)}",
                        string.Format(Inv, "sol {0}{1}", SolDay(s, f.StartSol + sols), carried ? " at the present rate" : ""), Clock(sols), cell, null)));
            }
            Supply(f.WaterSols, f.WaterEndKg, f.WaterFallKgSol, "water", "water_clean", "runs dry", DeathCause.Thirst);
            Supply(f.FoodSols, f.FoodEndKg, f.FoodFallKgSol, "food", "food", "runs out", DeathCause.Hunger);
            if (f.BatteryEmptySols is { } be && Near(be, data)) needs.Add(new Need($"Battery empty in {Sols(be)}", "everything above the life support floor gets cut first", Clock(be), "battery", null));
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
                if (so.Sols <= 1e-9) needs.Add(new Need($"{what}: none left", so.Then, Tone.Warning, so.Cell, null));
                else if (Show(so.Sols)) needs.Add(new Need($"{what} in {Sols(so.Sols)}",
                    string.Format(Inv, "sol {0}{1}", SolDay(s, f.StartSol + so.Sols), so.Then.Length > 0 ? ": " + so.Then : ""), Clock(so.Sols), so.Cell, null));
            }
            if (f.TempSols is { } ts && Show(ts)) needs.Add(new Need($"{(f.TempWhat?.Contains("cold") == true ? "Cold" : "Heat")} harm in {Sols(ts)}", f.TempWhat ?? "", Clock(ts), "temp", null));
            if (f.BreakSols is { } bk && Near(bk, data))
            {
                // "CO2 scrubber rack breaks in 26.0 sols: no spares -> CO2 over the danger line sol 41"
                needs.Add(new Need($"{f.BreakPart} breaks in {Sols(bk)}", (f.BreakNoSpares ? "no spares" : "its repair does not come in time") + BreakThen(f),
                    f.BreakNoSpares ? (Tone)Math.Min((int)Tone.Warning, (int)LeadTone(bk, data)) : Tone.Notice, "spares", f.BreakBuildingId));
            }
        }

        // the crew's own needs, counted, never listed one by one
        int lowO2 = 0, lowWater = 0, lowFood = 0, lowRest = 0, floorSleep = 0; double slowest = 1;
        foreach (var c in s.Colonists)
        {
            if (!c.Alive) continue;
            if (c.O2 < 0.5) lowO2++;
            if (c.Water < 0.5) lowWater++;
            if (c.Food < 0.5) lowFood++;
            if (c.WorkSpeed < 1 - 1e-9) { lowRest++; slowest = Math.Min(slowest, c.WorkSpeed); if (!c.HasBed) floorSleep++; }
        }
        if (lowO2 > 0) needs.Add(new Need($"{Plural(lowO2, "colonist")} short of breath", "their O₂ is under half", Tone.Critical, "o2", null));
        if (lowWater > 0) needs.Add(new Need($"{Plural(lowWater, "colonist")} thirsty", "their water is under half", Tone.Warning, "water", null));
        if (lowFood > 0) needs.Add(new Need($"{Plural(lowFood, "colonist")} hungry", "their food is under half", Tone.Warning, "food", null));
        if (lowRest > 0) needs.Add(new Need($"{Plural(lowRest, "colonist")} tired", string.Format(Inv, "they work at {0:0}% speed: {1}", slowest * 100,
            floorSleep * 2 > lowRest ? "no bunk to sleep in" : f is { NearShortNights: > 0 } ? $"their bunks lose power on {f.NearShortNights} of the next {f.NearNights} nights" : "they are catching up on sleep"), slowest < 0.8 ? Tone.Warning : Tone.Notice, "crew", null));
        int chilled = s.Colonists.Count(c => c.Alive && c.Warm < 0.75);
        if (chilled > 0) needs.Add(new Need($"{Plural(chilled, "colonist")} {(s.Colonists.Where(c => c.Alive && c.Warm < 0.75).All(c => c.HomeK > hotHarm) ? "overheating" : "chilled")}", "their warmth is under three quarters: their home is past a harm line", Tone.Critical, "temp", null));

        needs.AddRange(MoodNeeds(s, data));
        needs.AddRange(EarthNeeds(s, f, data));
        needs.AddRange(StormNeeds(s, f));
        needs.AddRange(Hints(s, f, data));
        needs.AddRange(TroubleHints(s, data));
        var sorted = needs.OrderByDescending(n => n.Tone).ToList();   // a stable sort: same tone keeps its order
        LiftRow(sorted, data.Hints);
        return sorted.Take(MaxNeeds).ToList();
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

    /// <summary>HALE-9's one line: a warning or worse first; then a goal just met; then the most urgent need; else the forecast's
    /// all-clear with the next goal on Earth's checklist.
    /// The third value is the need the line speaks for (its button, if it is a hint), or null.</summary>
    public static (string Line, Tone Tone, Need? From) Hale(IReadOnlyList<Need> needs, ForecastSnapshot? f, ColonySnapshot s, GameData data)
    {
        static string Say(Need n) => n.Detail.Length > 0 ? $"{n.Title}: {n.Detail}" : n.Title;
        // of the loudest rows, the first with a button: HALE-9 speaks for the one the player can act on
        var top = needs.Count > 0 && needs[0].Tone >= Tone.Warning ? needs.TakeWhile(n => n.Tone == needs[0].Tone).FirstOrDefault(n => n.Doom || n.Press != null && !n.Lift) ?? needs[0]
            : needs.Count > 0 ? needs[0] : null;
        if (top != null && top.Tone >= Tone.Warning) return (Say(top), top.Tone, top);
        if (GoalNews(s, data.Earth.GoalNewsSols) is { } met) return (GoalPaid(s, met), Tone.Good, null);
        if (top != null) return (Say(top), top.Tone, top);
        string next = NextGoal(s) is { } g ? string.Format(Inv, " Next goal: {0} ({1:0} {2}).", g.Label, g.Pays, s.Earth!.Unit) : "";
        if (f == null) return ("Running the forecast: the same solver, played ahead on a copy of the colony." + next, Tone.Calm, null);
        return ($"All quiet: no shortfall and no deaths in the next {f.HorizonSols:0} sols." + next, Tone.Good, null);
    }


    // ---- the Colony tab -------------------------------------------------------------------------------------------

    public static IReadOnlyList<DeckColumn> Colony(ColonySnapshot s, ForecastSnapshot? f)
    {
        var st = Stores(s);
        var (o2, co2, total, rooms) = Air(s);
        var power = new List<DeckRow>
        {
            new("Generating", Kw(s.GenerationW)),
            new("Using", Kw(s.LoadW)),
            new("Battery", string.Format(Inv, "{0:0}%  {1:0.0} kWh", s.BatteryFrac * 100, s.BatteryFrac * s.BatteryCapacityJ / 3.6e6)),
            new("Cut this tick", Plural(s.Cuts.Count, "demand"), s.Cuts.Count > 0 ? Tone.Warning : Tone.Calm),
        };
        var air = new List<DeckRow>
        {
            new("O₂ (lowest room)", o2 is { } a ? string.Format(Inv, "{0:0.0} kPa", a) : "–"),
            new("CO₂ (highest room)", co2 is { } c ? string.Format(Inv, "{0:0.00} kPa", c) : "–"),
            new("Cabin pressure", total is { } p ? string.Format(Inv, "{0:0.0} kPa", p) : "–"),
            new("Rooms", rooms.ToString(Inv)),
        };
        var stores = new List<DeckRow>();
        foreach (var l in s.Labels.Values.Where(l => l.Cell is "water" or "food" or "stores").OrderBy(l => l.Order))
            if (st.TryGetValue(l.Id, out var x)) stores.Add(new DeckRow(x.Name, string.Format(Inv, "{0:0} / {1:0} kg", x.Level, x.Capacity)));
        var crew = new List<DeckRow>
        {
            new("Alive", AliveWords(s.Crew)),
            new("Dead", s.Crew.Dead.ToString(Inv), s.Crew.Dead > 0 ? Tone.Critical : Tone.Calm),
            new("Asleep now", s.Colonists.Count(c => c.Doing == CrewDoing.Sleeping).ToString(Inv)),
            new("Outside now", s.Colonists.Count(c => c.Alive && c.Outside).ToString(Inv)),
            new("Rest (mean)", string.Format(Inv, "{0:0}%", s.Crew.MeanSleep * 100)),
        };
        if (s.Crew.Alive > 0) crew.Insert(0, ColonyMoodRow(s) is var mr && mr.Right.Contains(':') ? mr with { Left = "Mood: " + mr.Right, Right = "" } : mr); // a long line wraps only with nothing beside it
        if (s.Colonists.Where(c => c.Alive && !double.IsNaN(c.DueSol)).ToList() is { Count: > 0 } due)
            crew.Insert(2, new DeckRow("Babies on the way", string.Format(Inv, "{0}, sol {1:0}", due.Count, due.Min(c => c.DueSol)), Tone.Good, string.Join(", ", due.OrderBy(c => c.DueSol).Take(6).Select(c => $"{c.Name} sol {c.DueSol:0}"))));
        else if (BabyRow(s) is { } babies) crew.Add(babies);
        // the air column carries the heat: every room's own temperature, coldest first (a few by name)
        air.Add(new DeckRow("Outside air", Cdeg(s.OutsideK)));
        foreach (var v in s.Volumes.OrderBy(v => v.TempK).Take(4))
            air.Add(new DeckRow(v.Name, Cdeg(v.TempK), TempTone(v.TempK, null), HeatTip(v)));
        if (s.SparesPerRepairKg > 0)
        {
            stores.Insert(0, new DeckRow(NameOf(InCell(s, "spares"), 0), string.Format(Inv, "{0:0} kg", s.SparesKg), s.SparesKg < s.SparesPerRepairKg ? Tone.Warning : Tone.Calm,
                string.Format(Inv, "{0} repairs at {1:0} kg each; {2} worn parts waiting, {3} broken", Math.Floor(s.SparesKg / s.SparesPerRepairKg + 1e-9), s.SparesPerRepairKg, s.RepairsOpen, s.PartsBroken)));
        }
        var cols = new List<DeckColumn> { new("POWER", power), new("AIR AND HEAT", air), new("STORES", stores) };
        if (IndustryRows(s, st) is { Count: > 0 } ind) cols.Add(new DeckColumn("INDUSTRY", ind));
        cols.Add(new DeckColumn("CREW", crew));
        return cols;
    }

    /// <summary>The Mars chain's stores, dirt to spares: what each holds of its room, a full heap or stack marked. Empty with no industry built.</summary>
    static List<DeckRow> IndustryRows(ColonySnapshot s, Dictionary<string, StoreSnap> st)
    {
        var rows = new List<DeckRow>();
        // the chain's resources are the ones data gives a tip (data/resources.json), in data order
        foreach (var (id, tip) in s.Labels.Values.Where(l => l.Tip.Length > 0).Select(l => (l.Id, l.Tip)))
        {
            if (!st.TryGetValue(id, out var x) || x.Capacity <= 0) continue;
            bool full = x.Level >= x.Capacity * 0.995;   // a store eases off just short of full
            rows.Add(new DeckRow(x.Name, string.Format(Inv, x.Capacity >= 2000 ? "{0:0.0} / {1:0.0} t" : "{0:0} / {1:0} kg", x.Capacity >= 2000 ? x.Level / 1000 : x.Level, x.Capacity >= 2000 ? x.Capacity / 1000 : x.Capacity),
                full ? Tone.Notice : Tone.Calm, tip + (full ? " (full)" : "")));
        }
        return rows;
    }


    // ---- the selection card ---------------------------------------------------------------------------------------

    public static DeckCard Building(ColonySnapshot s, BuildingSnap b, GameData? data = null)
    {
        if (b.Work != null) return Site(s, b);
        var cuts = s.Cuts.Where(c => c.BuildingId == b.Id).ToList();
        string why = Why.Line(b, cuts);
        bool anyBroken = b.Wear.Any(w => w.Broken);
        var (status, tone) = b.Hole is { } hole ? (hole switch { HolePhase.Open => "holed", HolePhase.Shut => "holed, shut", HolePhase.Curing => "patch curing", _ => "refilling" }, hole <= HolePhase.Shut ? Tone.Critical : Tone.Notice)
            : b.WornOut ? ("broken", Tone.Critical) : anyBroken ? ("part broken", Tone.Critical) : b.ShutDown ? ("shut down", Tone.Notice) : b.Off ? (b.Beds > 0 ? "off, heat stays on" : "switched off", Tone.Notice)
            : Why.WarmingUp(b) ? ("warming up", Tone.Good)
            : b.Heat is { } hv && (hv.TempK < hv.LifeSupportFloorK - 0.5 || hv.TempK > hv.CoolAboveK + 2) ? (hv.TempK < hv.LifeSupportFloorK ? "cold" : "hot", Tone.Warning)
            : cuts.Count > 0 ? (cuts.Any(c => c.GotPerS <= 1e-12) ? "cut" : "cut back", Tone.Warning)
            : b.Parts.Count > 0 && b.Parts.All(p => p.Run <= 0) ? ("idle", Tone.Calm) : ("running", Tone.Good);

        // in and out: summed per resource, power first
        var takes = new Dictionary<string, double>(StringComparer.Ordinal);
        var gives = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var fl in b.Flows)
        {
            if (fl.Part == "Loading") continue;   // what a trailer takes away here is no intake: the well's and the drill's pickup rows say it
            string key = fl.Vent ? fl.Resource + "|vent" : fl.Resource;
            var d = fl.PerS < 0 ? takes : gives;
            d[key] = d.GetValueOrDefault(key) + Math.Abs(fl.PerS);
        }
        DeckColumn FlowCol(string head, Dictionary<string, double> d) => new(head, d.OrderByDescending(kv => kv.Key == "power").ThenByDescending(kv => kv.Value * (kv.Key == "power" ? 0 : 1))
            .Select(kv =>
            {
                bool vent = kv.Key.EndsWith("|vent", StringComparison.Ordinal);
                string res = vent ? kv.Key[..^5] : kv.Key;
                string tip = string.Join("\n", b.Flows.Where(x => x.Resource == res && x.Vent == vent && (head == "TAKES IN" ? x.PerS < 0 : x.PerS > 0)).Select(x => $"{x.Part}: {Cards.Rate(res, Math.Abs(x.PerS))}"));
                // what a made thing goes into: its store (data/resources.json "store"), so "Bottled O2" reads as bound for the O2 tanks and the reserve, never the cabin
                if (head != "TAKES IN" && !vent && res != "power" && b.Stores.Any(x => x.Resource == res) && b.Labels.TryGetValue(res, out var lab) && lab.Store.Length > 0) tip += $"\nGoes into the {lab.Store}, shared with every tank of it on the site";
                return new DeckRow(vent ? $"{Cap(Why.Res(b.Labels, res))} (vented)" : Cap(Why.Res(b.Labels, res)), Cards.Rate(res, kv.Value), Tone.Calm, tip);
            }).ToList());

        var state = new List<DeckRow>();
        state.Add(b.BumpedBand is { } bb
            ? new DeckRow("Band", Cap(Why.Band(bb)) + (b.Bump == 0 ? "" : b.Bump < 0 ? " ▲" : " ▼"), Tone.Calm,
                b.Band == "life_support" ? $"Life support parts are locked on top; its other parts sit in {Why.Band(bb)}" : "")
            : new DeckRow("Band", "Life support", Tone.Calm, "Locked on top: no bump"));
        // wear: each worn part's condition, when it breaks at today's run, the spares a repair takes
        foreach (var w in b.Wear.OrderBy(w => w.Condition))
            state.Add(new DeckRow(w.Part == b.Name ? "Condition" : w.Part, w.Broken ? "broken" : string.Format(Inv, "{0:0}%{1}", w.Condition * 100, WearLeft(w, " · {0:0} sols") ?? ""),
                w.Broken ? Tone.Critical : w.Worn ? Tone.Warning : Tone.Calm,
                string.Format(Inv, "{0}: condition {1:0}%, output {2:0}%. {3}. A repair takes {4:0} kg of spares{5}", w.Part, w.Condition * 100, w.Output * 100,
                    WearLeft(w, "Breaks in {0:0.0} sols at today's run") is { } left ? string.Format(Inv, "{0} ({1:0}%)", left, w.RunShare * 100) : w.RunShare > 0 ? "Barely running now: it hardly wears" : "Not running: it does not wear",
                    w.SparesKg, w.Repair != null ? $"; repair: {Why.Repair(w)}" : "")));
        if (b.Pool is { } pool && data != null) PoolRows(s, data, b, pool, state);
        if (b.Ground is { } gr)
            state.Add(new DeckRow(b.Pool != null ? "Ice left" : gr.Name, b.Pool != null ? string.Format(Inv, "{0:#,0} t", gr.LeftKg / 1000) : string.Format(Inv, "{0:0.0} t {1} left", gr.LeftKg / 1000, Why.Res(b.Labels, gr.Yield)),
                gr.LeftKg <= 0 ? Tone.Warning : gr.LeftKg < gr.CapKg * 0.2 ? Tone.Notice : Tone.Calm,
                string.Format(Inv, "The patch it digs held {0:0.0} t of {1} at the start; every digger on it shares what is left. Dug out, the drill stops", gr.CapKg / 1000, Why.Res(b.Labels, gr.Yield))));
        if (b.Cleaning != null || b.Dust < 1)
            state.Add(new DeckRow("Dust", string.Format(Inv, "{0:0}% output", b.Dust * 100), b.Cleaning != null ? Tone.Notice : Tone.Calm, b.Cleaning != null ? Why.Clean(b.Cleaning) : "Cleaned when the dust takes a tenth (spine wear.clean_below)"));
        if (b.Radiator is { PanelsFull: > 0 } pn)
            state.Add(new DeckRow("Panels", string.Format(Inv, "{0} of {1}: up to {2:0} kW", pn.Panels, pn.PanelsFull, pn.AllowedW / 1000), pn.Panels < pn.PanelsFull ? Tone.Notice : Tone.Calm,
                "Panels standing within reach of the plant; build more from Mars steel to raise its output"));
        if (b.Radiator is { } rad)
            state.Add(new DeckRow(rad.PanelsFull > 0 ? "Heat" : "Radiator", string.Format(Inv, "{0:0.0} of {1:0.0} kW", rad.ShedW / 1000, rad.CapacityW / 1000), rad.Capped ? Tone.Warning : Tone.Calm,
                rad.PanelsFull > 0 ? string.Format(Inv, "{0} radiator panels shed its waste heat; {1} carry all {2:0} kW. Each one more lets it run harder", rad.Panels, rad.PanelsFull, rad.RatedW / 1000)
                : rad.Capped ? "Its waste heat is at the radiator's limit: the output is held to what it can shed" : "Waste heat shed to the sky, of what the radiator can shed"));
        foreach (var c in cuts)
            state.Add(new DeckRow($"{c.Part}: {Why.Res(b.Labels, c.Resource)}", $"{Cards.Rate(c.Resource, c.GotPerS)} of {Cards.Rate(c.Resource, c.AskedPerS)}", Tone.Warning, Why.Line(b, new[] { c })));
        foreach (var p in b.Parts)
            if (p.Want > 0 && !cuts.Any(c => c.Part == p.Name)) state.Add(new DeckRow(p.Name, string.Format(Inv, "{0:0}%", p.Run * 100), Tone.Calm, string.Format(Inv, "Running at {0:0}% of rated; wanted {1:0}%", p.Run * 100, p.Want * 100)));
        if (b.Beds > 0)
            state.Add(new DeckRow("Bunks", string.Format(Inv, "{0} of {1} taken", b.BedsTaken, b.Beds), b.BedsTaken > b.Beds ? Tone.Warning : Tone.Calm,
                "Each colonist has a bunk in one home: they sleep there and eat at its galley. A newcomer takes the first free bunk on the site"));
        if (!double.IsNaN(b.ShieldGcm2))
            state.Add(new DeckRow("Cosmic rays", string.Format(Inv, "{0:0.#} mSv a year", b.DoseMsvYr), b.DoseMsvYr > b.OpenDoseMsvYr * 0.5 ? Tone.Notice : Tone.Good,
                b.CoverM > 0
                    ? string.Format(Inv, "Under {0:0.#} m of soil ({1:0} g/cm² over the crew): {2:0.#} mSv a year inside against {3:0} on the open ground (Curiosity's RAD, Hassler 2014). The career limit is {4:0} mSv (NASA-STD-3001)", b.CoverM, b.ShieldGcm2, b.DoseMsvYr, b.OpenDoseMsvYr, s.DoseLimitMsv)
                    : string.Format(Inv, "No soil over it: its skin ({0:0} g/cm²) stops little of the cosmic rays, {1:0.#} mSv a year inside against {2:0} on the open ground. The career limit is {3:0} mSv (NASA-STD-3001); under soil a year costs a few", b.ShieldGcm2, b.DoseMsvYr, b.OpenDoseMsvYr, s.DoseLimitMsv)));
        foreach (var st in b.Stores)
            state.Add(new DeckRow(st.Name, st.Resource == "power"
                ? string.Format(Inv, "{0:0.0} / {1:0} kWh", st.Level / 3.6e6, st.Capacity / 3.6e6)
                : string.Format(Inv, "{0:0} / {1:0} kg", st.Level, st.Capacity)));

        var cols = new List<DeckColumn> { FlowCol("TAKES IN", takes), FlowCol("GIVES OUT", gives) };
        if (b.Heat is { } v) cols.Add(new DeckColumn("HEAT", HeatRows(v, Why.WarmingUp(b))));
        cols.Add(new DeckColumn("BAND AND STATE", state));
        if (CrewAt(s, b) is { } who) cols.Insert(0, who);
        string sub = $"{Cap(b.Kind.Replace('_', ' '))} · {b.Id}";
        return new DeckCard(b.Name, sub, status, tone, why, b.Kind, cols);
    }

    /// <summary>A wear part's sols to its break at the run it has now, in words; null when it stands or barely turns (a clock past any
    /// colony's life says nothing: an idling lathe read 86954408264700 sols).</summary>
    public static string? WearLeft(WearSnap w, string words) => w.SolsToBreak is { } t && t <= LongestClockSols ? string.Format(Inv, words, t) : null;
    const double LongestClockSols = 2000;   // three Mars years: the words' limit, not the sim's

    /// <summary>A site (or a building coming down): what it waits on, its kit, its work, who is on it.</summary>
    public static DeckCard Site(ColonySnapshot s, BuildingSnap b)
    {
        var w = b.Work!;
        string why = Why.Site(b, s);
        bool waiting = why.StartsWith("waiting", StringComparison.Ordinal);
        var (status, tone) = w.Down ? ("coming down", Tone.Notice) : waiting ? ("waiting", Tone.Notice) : ("being built", Tone.Good);
        var kit = new List<DeckRow>();
        if (!w.Down)
            foreach (var mt in w.Materials)
            {
                string label = mt.IsKit ? "Kit here" : $"{mt.Name} here";
                string src = mt.IsKit ? "on the cargo pad" : mt.HasSource ? $"in the {Why.StoreName(b.Labels, mt.Resource)} ({mt.SourceName})" : $"none: no {Why.StoreName(b.Labels, mt.Resource)} at this site";
                kit.Add(new DeckRow(label, string.Format(Inv, "{0:0} / {1:0} kg", mt.HaveKg, mt.NeedKg), mt.HaveKg < mt.NeedKg - 1e-6 ? Tone.Calm : Tone.Good,
                    (mt.IsKit ? "The site's store for its Earth kit, carried crate by crate from the cargo pad"
                              : $"The site's store for its {mt.Name.ToLowerInvariant()}, made on Mars and carried from the {Why.StoreName(b.Labels, mt.Resource)}") +
                    string.Format(Inv, ". The work goes only as far as the scarcest material here lets it. {0:0} kg {1}; {2:0} kg a trip", mt.SourceKg, src, w.CrateKg)));
                if (mt.HaveKg < mt.NeedKg - 1e-6)
                    kit.Add(new DeckRow(mt.IsKit ? "On the pad" : $"In the {Why.StoreName(b.Labels, mt.Resource)}", mt.HasSource ? string.Format(Inv, "{0:0} kg", mt.SourceKg) : "none here",
                        mt.SourceKg <= 0 ? Tone.Warning : Tone.Calm, mt.IsKit ? "This kind's kit still on the cargo pad" : $"{mt.Name} at this site the crew can carry over"));
            }
        kit.Add(new DeckRow(w.Down ? "Taken down" : "Built", string.Format(Inv, "{0:0}%", Math.Floor((w.Down ? w.Done : w.Built) * 100)), Tone.Calm,
            string.Format(Inv, "{0:0.0} of {1:0.0} crew-hours", Math.Max(0, w.DoneS - w.LevelS) / 3600, (w.NeedS - w.LevelS) / 3600)));
        if (w.LevelS > 0)
            kit.Add(new DeckRow("Levelling", string.Format(Inv, "{0:0}%", Math.Floor(100 * w.Level)), Tone.Calm,
                string.Format(Inv, "{0:0.0} of {1:0.0} crew-hours: the ground is cut and filled to one level and its rocks are cleared before anything stands on it. It needs no materials, so it can go on while the kit is still coming", Math.Min(w.DoneS, w.LevelS) / 3600, w.LevelS / 3600)));
        if (w.DigM3 > 0)
        {
            kit.Add(new DeckRow("Digging", string.Format(Inv, "{0:0} of {1:0} m³", w.DigM3 * Math.Clamp((w.DoneS - w.LevelS) / Math.Max(1, w.DigS), 0, 1), w.DigM3), Tone.Calm,
                string.Format(Inv, "{0:0} crew-hours of the work are digging (crew.json dig_m3_per_crew_h); the work goes only as far as the materials in let it", w.DigS / 3600)));
            if (w.SpoilKg > 0)
                kit.Add(new DeckRow("Spoil", string.Format(Inv, "{0:0.0} of {1:0.0} t", w.SpoilDoneKg / 1000, w.SpoilKg / 1000), Tone.Calm,
                    "The dug ground not put back as cover: it goes into the site's regolith heap as the work goes, and what the heap cannot hold is tipped beside the site"));
        }
        var crew = new List<DeckRow>
        {
            new("At the site", $"{w.Crew} of {w.Seats}", Tone.Calm, "Crew working it now, of the seats it has (its header's build_cost.crew)"),
            new("Carrying", $"{w.Haulers + w.Waiting}", Tone.Calm, "Crew on their way to the pad or a store, waiting there for a load, or carrying one here"),
            new("Tools", w.ToolsAskedW > 0 ? string.Format(Inv, "{0:0.0} of {1:0.0} kW", w.ToolsGotW / 1000, w.ToolsAskedW / 1000) : "-",
                w.ToolsGotW < w.ToolsAskedW * 0.999 ? Tone.Warning : Tone.Calm, $"Power for the crew's tools, in the {Why.Band(w.Band)} band"),
            new("Band", Cap(Why.Band(w.Band)), Tone.Calm, "Building sits in this band: Band up puts its crates and tools ahead of the rest"),
        };
        string sub = $"{(w.Down ? "Coming down" : "Site")} · {b.Id}";
        var siteCols = new List<DeckColumn> { new(w.Down ? "TEARDOWN" : "KIT AND WORK", kit), new("CREW", crew) };
        if (CrewAt(s, b) is { } who) siteCols.Add(who);
        return new DeckCard(b.Name, sub, status, tone, why, b.Kind, siteCols);
    }

    /// <summary>The vehicle colonist c sits in now, or null.</summary>
    public static VehicleSnap? VehicleOf(ColonySnapshot s, CrewMemberSnap c)
        => c.Doing == CrewDoing.Driving ? s.Vehicles.FirstOrDefault(v => v.Aboard && v.DriverIndex == c.Index) : null;

    public static DeckCard Colonist(ColonySnapshot s, CrewMemberSnap c)
    {
        var card = Cards.Colonist(s, c);   // the why line and where they are come from the one card
        Tone T(double v) => v < 0.25 ? Tone.Critical : v < 0.5 ? Tone.Warning : Tone.Calm;
        var needs = new List<DeckRow>
        {
            new("O₂", string.Format(Inv, "{0:0}%", c.O2 * 100), T(c.O2)),
            new("Water", string.Format(Inv, "{0:0}%", c.Water * 100), T(c.Water)),
            new("Food", string.Format(Inv, "{0:0}%", c.Food * 100), T(c.Food)),
            new("Rest", string.Format(Inv, "{0:0}%", c.Sleep * 100), c.WorkSpeed < 0.8 ? Tone.Warning : c.WorkSpeed < 1 - 1e-9 ? Tone.Notice : Tone.Calm,
                c.WorkSpeed < 1 - 1e-9 ? string.Format(Inv, "Works at {0:0}% speed until rested. A powered bunk brings rest back to 100%, the floor or a dark bunk only part of the way", c.WorkSpeed * 100) : "Rested: works at full speed"),
            new("Company", string.Format(Inv, "{0:0}%", c.Company * 100), Tone.Calm, "Comes back at meals and in free time with others in the room, fades alone. Low, it weighs on their mood and harms nobody"),
            new("Comfort", string.Format(Inv, "{0:0}%", c.Comfort * 100), Tone.Calm, "A bunk of their own, room to live in, a warm home"),
            new("Clean", string.Format(Inv, "{0:0}%", c.Clean * 100), Tone.Calm, "Wet wipes at the bunk keep it at half; somewhere to wash does the rest"),
            new("Warmth", string.Format(Inv, "{0:0}%", c.Warm * 100), T(c.Warm), double.IsNaN(c.HomeK) ? "" : $"Their home's air: {Cdeg(c.HomeK)}"),
        };
        string homeName = s.Buildings.FirstOrDefault(b => b.Id == c.HomeId)?.Name ?? c.HomeId;
        if (c.Alive)
        {
            needs.Add(new DeckRow("Home", c.HasBed ? homeName : $"{homeName} (no bunk)", c.HasBed ? Tone.Calm : Tone.Notice,
                c.HasBed ? "Their own bunk: they sleep here and eat at its galley" : "Landed with no free bunk: they sleep crowded in the site's first home until one frees"));
            needs.Add(new DeckRow("Cosmic rays", string.Format(Inv, "{0:0.0} mSv", c.DoseMsv), c.DoseMsv > s.DoseLimitMsv ? Tone.Warning : Tone.Calm,
                string.Format(Inv, "Taken since they landed; {0:0.#} mSv a year where they are now. The career limit is {1:0} mSv (NASA-STD-3001)", c.DoseRateMsvYr, s.DoseLimitMsv)));
        }
        var where = card.Lines.Where(l => !l.StartsWith("O2 ", StringComparison.Ordinal)).Select(l => new DeckRow(l, "")).ToList();
        Tone tone = !c.Alive ? Tone.Critical : card.Why.StartsWith("Low", StringComparison.Ordinal) || card.Why.StartsWith("Stuck", StringComparison.Ordinal) ? Tone.Warning
            : c.ByYou || !double.IsNaN(c.BadDayEndS) ? Tone.Notice : Tone.Good;
        var work = new List<DeckRow>();
        for (int w = 0; w < WorkKind.Names.Length; w++)
            work.Add(new DeckRow(Cap(WorkKind.Names[w]), c.Child ? "–" : Level(c.Priorities.Count > w ? c.Priorities[w] : WorkKind.Normal), Tone.Calm,
                c.Child ? string.Format(Inv, "A child does no work; grown sol {0:0}", c.GrownSol) : "Their priority for this work: 1 first, 2 normal, 3 last, – never. Set it in the Jobs tab (J)"));
        var cols = new List<DeckColumn> { new("DOING", where) };
        if (c.Alive) cols.Add(MoodColumn(s, c));
        cols.Add(new("NEEDS", needs)); cols.Add(new("WORK", work));
        if (OrderRows(s, c) is { Count: > 0 } order) cols.Insert(0, new DeckColumn("YOUR ORDER", order));
        string who = c.Traits.Count > 0 ? string.Join(", ", c.Traits.Select(t => t.Label)) : "Colonist";
        if (c.Child) who = string.Format(Inv, "Child, {0} old · {1}", Sols(s.Sol - c.BornSol), who); else if (!double.IsNaN(c.BornSol)) who = "Mars-born · " + who;
        return new DeckCard(c.Name, c.Outside ? who + " · outside, suited" : who, Status(c, s.TimeS), tone, card.Why, "crew", cols);
    }

    /// <summary>The small tag over the thing under the mouse: who or what it is, and in a few words what it is doing.</summary>
    public static string HoverTag(ColonySnapshot s, CrewMemberSnap c) => $"{c.Name} · {Status(c, s.TimeS)}";

    public static string HoverTag(ColonySnapshot s, BuildingSnap b) => b.Work is { } w
        ? string.Format(Inv, "{0} · {1} {2:0}%", b.Name, w.Down ? "coming down" : w.Levelling ? "levelling" : "site", Math.Floor((w.Down ? w.Done : w.Levelling ? w.Level : w.Built) * 100))
        : b.Off ? $"{b.Name} · switched off" : b.Name;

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
        if (c.SeatId != null)
        {
            var seat = s.Buildings.FirstOrDefault(b => b.Id == c.SeatId);
            string name = seat?.Name ?? c.SeatId;
            rows.Add(new DeckRow($"Seat at {name}", SeatState(c, seat), Tone.Notice,
                $"Given by you: they work {name}'s seat every day, whatever else there is to do; they break for meals, bed and air. X or Stop order takes it away"));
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
    static string OrderMark(CrewMemberSnap c) => c.OrderWaiting ? " · your order next" : c.ByYou || c.OrderForId != null ? " · your order" : c.SeatId != null ? " · seat" : "";

    static string SeatState(CrewMemberSnap c, BuildingSnap? seat)
    {
        if (seat == null) return "the plant is gone";
        if (seat.Off) return "plant switched off";
        if (c.Job == CrewJob.Operate && c.JobFor == seat.Id) return c.AtId == seat.Id && c.Doing != CrewDoing.Walking ? "at it" : "on the way";
        if (c.Job == CrewJob.Eat) return "at a meal";
        if (c.Doing == CrewDoing.Sleeping) return "asleep";
        if (c.ByYou || c.OrderForId != null) return "your order first";
        if (c.Job == CrewJob.Haul && c.CarryKg > 0) return "putting a load down";
        return "back at their next look";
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
        OrderEndWhy.Holed => ("can't: a hole in its hull, nobody goes in till it is mended", Tone.Warning),
        _ => ("", Tone.Calm),
    };

    static string ShortEnd(OrderEndSnap e) => e.Why switch
    {
        OrderEndWhy.Done => "done", OrderEndWhy.Stopped => "stopped", OrderEndWhy.NoKit => "can't: no kit",
        OrderEndWhy.NothingToCarry => "can't: pad empty", OrderEndWhy.PlantIdle => "can't: no work", OrderEndWhy.Gone => "can't: gone", OrderEndWhy.Holed => "can't: holed", OrderEndWhy.TooYoung => "can't: too young", _ => "",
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
        : c.Doing == CrewDoing.Hauling && nowS >= c.T1 ? (c.CarryKg <= 0 ? "waiting for a load" : c.AtId == c.JobFor ? "unloading kit" : "loading the cart")
        : c.Doing switch
    {
        CrewDoing.Sleeping => "asleep", CrewDoing.Chore => c.Job == CrewJob.Go ? "sent out" : c.Job == CrewJob.Patch ? "fetching a patch kit" : "on a chore", CrewDoing.Walking => c.Job == CrewJob.Eat ? "to a meal" : "walking",
        CrewDoing.WaitingLock => "in the airlock", CrewDoing.Hauling => "hauling kit", CrewDoing.Building => "building", CrewDoing.Tending => "tending",
        CrewDoing.FetchingSpares => "fetching spares", CrewDoing.Repairing => "repairing", CrewDoing.Cleaning => "cleaning panels", CrewDoing.Operating => "running a plant",
        CrewDoing.Eating => "eating", CrewDoing.Resting => "resting", CrewDoing.Sheltering => "sheltering", CrewDoing.Patching => "patching the hull", CrewDoing.Washing => "washing", CrewDoing.Exercising => "working out", CrewDoing.Driving => "aboard", _ => c.Job == CrewJob.Go ? "sent there" : !double.IsNaN(c.BadDayEndS) ? "having a bad day" : "off duty",
    };

    /// <summary>Who works at a building and who is on the way to it (or busy for it elsewhere: at the pad for its kit), by name.</summary>
    public static DeckColumn? CrewAt(ColonySnapshot s, BuildingSnap b)
    {
        var here = new List<DeckRow>();
        var coming = new List<DeckRow>();
        foreach (var c in s.Colonists)
        {
            if (!c.Alive || c.Job is CrewJob.None or CrewJob.Eat or CrewJob.Rest) continue;
            if (c.JobFor != b.Id) continue;
            bool at = c.AtId == b.Id && c.Doing != CrewDoing.Walking;
            string what = Status(c, s.TimeS) + OrderMark(c) + (c.CarryKg > 0 ? string.Format(Inv, " · {0:0} kg", c.CarryKg) : "");
            (at ? here : coming).Add(new DeckRow(c.Name, what, c.HasOrder ? Tone.Notice : Tone.Calm, Cards.Colonist(s, c).Why));
        }
        var rows = new List<DeckRow>();
        if (b.OperateSeats > 0)
        {
            var given = s.Colonists.Where(c => c.Alive && c.SeatId == b.Id).ToList();
            string work = b.OperateWork == "dig" ? "Dig" : "Operate";
            string seatsWord = string.Format(Inv, "{0} of {1}", b.Operating, b.OperateSeats);
            string tip = given.Count == 0
                ? $"Nobody has a seat here: crew take it when it has work and their {work} level is the highest they have free. Pick a colonist and right click it to give them a seat of their own"
                : "Seats you gave: they keep them, breaking for meals, bed and air";
            rows.Add(new DeckRow("Seats manned", seatsWord, b.Operating < b.OperateSeats ? Tone.Notice : Tone.Good, tip));
            foreach (var c in given) rows.Add(new DeckRow(c.Name, "seat · " + SeatState(c, b), Tone.Notice, "Given by you"));
            if (b.Operating == 0 && given.Count == 0 && here.Count == 0 && coming.Count == 0)
                rows.Add(new DeckRow("Empty", b.Off ? "switched off" : $"nobody given it ({work})", Tone.Calm, tip));
        }
        if (here.Count == 0 && coming.Count == 0 && rows.Count == 0) return null;
        if (here.Count > 0) { rows.Add(new DeckRow($"Here ({here.Count})", "", Tone.Calm)); rows.AddRange(here.Take(4)); }
        if (coming.Count > 0) { rows.Add(new DeckRow($"On the way ({coming.Count})", "", Tone.Calm)); rows.AddRange(coming.Take(4)); }
        return new DeckColumn("WHO", rows);
    }

    /// <summary>Several colonists picked at once (a box): each one's name and state, and what they share.</summary>
    public static DeckCard Group(ColonySnapshot s, IReadOnlyList<CrewMemberSnap> crew)
    {
        var cols = new List<DeckColumn>();
        // only the rows shown are worded (a box over hundreds of crew must stay cheap: a colonist's why reads the buildings)
        const int per = 5;
        var rows = crew.Take(per * 3).Select(c => new DeckRow(c.Name, Status(c, s.TimeS) + OrderMark(c), c.HasOrder ? Tone.Notice : Tone.Calm, Cards.Colonist(s, c).Why)).ToList();
        for (int k = 0; k < rows.Count && cols.Count < 3; k += per) cols.Add(new DeckColumn(k == 0 ? "CREW" : "", rows.Skip(k).Take(per).ToList()));
        if (crew.Count > per * 3) cols[^1] = cols[^1] with { Rows = cols[^1].Rows.Append(new DeckRow($"+{crew.Count - per * 3} more", "")).ToList() };
        int working = crew.Count(c => c.Job is not (CrewJob.None or CrewJob.Eat or CrewJob.Rest or CrewJob.Go or CrewJob.Use));
        string why = $"{crew.Count} colonists: {working} on colony work, {crew.Count(c => c.Doing == CrewDoing.Sleeping)} asleep, {crew.Count(c => c.HasOrder)} on your orders. Right click a building, site or the pad: they all go";
        return new DeckCard($"{crew.Count} colonists", "Selected", "group", Tone.Calm, why, "crew", cols);
    }

    // ---- overlay tags -----------------------------------------------------------------------------------------------

    /// <summary>The power overlay's tag over a building: what it makes or draws now.</summary>
    public static string PowerTag(BuildingSnap b)
    {
        if (b.WornOut) return $"{b.Name}: worn out";
        if (b.Off) return $"{b.Name}: off";
        double made = 0, used = 0;
        foreach (var fl in b.Flows) if (fl.Resource == "power") { if (fl.PerS > 0) made += fl.PerS; else used -= fl.PerS; }
        if (made > 0 && made >= used) return string.Format(Inv, "{0}: +{1:0.00} kW", b.Name, (made - used) / 1000);
        if (used < 5) return $"{b.Name}: 0.00 kW";   // nothing drawn: not "-0.00 kW"
        return string.Format(Inv, "{0}: {1:0.00} kW", b.Name, -used / 1000);
    }

    /// <summary>The air overlay's tag over a pressurised building: its room's O₂ and CO₂.</summary>
    public static string? AirTag(ColonySnapshot s, BuildingSnap b, IReadOnlyDictionary<string, AirSnap> airBySite)
    {
        if (!b.Indoor || !airBySite.TryGetValue(b.Site, out var a) || a.VolumeM3 <= 0) return null;
        if (b.Hole is not null and not HolePhase.Open && HoleIn(s, b.Id) is { } ho) return string.Format(Inv, "{0}: shut, {1:0} kPa of air", b.Name, ho.RoomKpa);
        return string.Format(Inv, "{0}: {3}  O₂ {1:0.0}  CO₂ {2:0.00} kPa", b.Name, a.O2Kpa, a.Co2Kpa, b.Heat is { } v ? Cdeg(v.TempK) : "");
    }

    /// <summary>A room's heat card column: its temperature, where its heat comes from and where it goes (kW).</summary>
    public static List<DeckRow> HeatRows(VolumeSnap v, bool warmingUp = false)
    {
        string Kw2(double w) => string.Format(Inv, "{0:0.00} kW", w / 1000);
        var rows = new List<DeckRow>
        {
            new("Temperature", Cdeg(v.TempK), warmingUp ? Tone.Calm : TempTone(v.TempK, v), HeatTip(v)),
        };
        rows.Add(new DeckRow("+ Heater", Kw2(v.HeaterLsW + v.HeaterComfortW), v.HeaterLsW < v.HeaterLsAskW * 0.999 || v.HeaterComfortW < v.HeaterComfortAskW * 0.999 ? Tone.Warning : Tone.Calm,
            string.Format(Inv, "Life support band: {0:0.00} of {1:0.00} kW asked (holds {2}). Homes band: {3:0.00} of {4:0.00} kW asked (holds {5}). Rated {6:0.0} kW",
                v.HeaterLsW / 1000, v.HeaterLsAskW / 1000, Cdeg(v.LifeSupportFloorK), v.HeaterComfortW / 1000, v.HeaterComfortAskW / 1000, Cdeg(v.ComfortFloorK), v.HeaterRatedW / 1000)));
        bool buried = !double.IsNaN(v.WallsSeeK) && Math.Abs(v.WallsSeeK - v.OutsideK) > 0.5;
        rows.Add(new DeckRow("− Walls", Kw2(v.WallsW), Tone.Calm, buried
            ? string.Format(Inv, "U x A = {0:0.0} W/K through its soil, against the ground at {1} (the year's mean, barely moved by the outside air at {2})", v.UaWPerK, Cdeg(v.WallsSeeK), Cdeg(v.OutsideK))
            : string.Format(Inv, "U x A = {0:0.0} W/K against the outside air at {1}", v.UaWPerK, Cdeg(v.OutsideK))));
        rows.Add(new DeckRow("+ Machines", Kw2(v.MachinesW), Tone.Calm, "The power its parts used, as heat (less what a part keeps as chemistry: data heat_share)"));
        if (v.CrewW > 0) rows.Add(new DeckRow($"+ Crew ({v.Crew})", Kw2(v.CrewW), Tone.Calm, "Body heat, 120 W each (data/crew.json heat_w)"));
        if (v.RadiatorCapW > 0 || v.RadiatorWantW > 0)
            rows.Add(new DeckRow("− Radiator", Kw2(v.RadiatorW), v.RadiatorW < v.RadiatorWantW * 0.999 || (v.RadiatorWantW > 0 && v.RadiatorWantW >= v.RadiatorCapW - 1) ? Tone.Warning : Tone.Calm,
                string.Format(Inv, "Sheds heat over {0} to the sky: {1:0.00} kW wanted, {2:0.00} kW at most at this temperature (its pump is life support)", Cdeg(v.CoolAboveK), v.RadiatorWantW / 1000, v.RadiatorCapW / 1000)));
        rows.Add(new DeckRow("Outside air", Cdeg(v.OutsideK)));
        if (buried) rows.Add(new DeckRow("Ground round it", Cdeg(v.WallsSeeK), Tone.Calm, "Under soil the walls see the ground, which holds near the year's mean temperature (the annual swing dies away within a metre or so)"));
        return rows;
    }

    static string HeatTip(VolumeSnap v) => string.Format(Inv,
        "{0}: {1}. Heaters hold {2} (life support) and {3} (homes); the radiator sheds over {4}. In: machines {5:0.00}, crew {6:0.00}, heaters {7:0.00} kW. Out: walls {8:0.00}, radiator {9:0.00} kW",
        v.Name, Cdeg(v.TempK), Cdeg(v.LifeSupportFloorK), Cdeg(v.ComfortFloorK), Cdeg(v.CoolAboveK), v.MachinesW / 1000, v.CrewW / 1000, (v.HeaterLsW + v.HeaterComfortW) / 1000, v.WallsW / 1000, v.RadiatorW / 1000);

    /// <summary>Under the life support floor or well over the cooling line: warning; under comfort: notice.</summary>
    static Tone TempTone(double k, VolumeSnap? v)
    {
        double ls = v?.LifeSupportFloorK ?? 285.15, cf = v?.ComfortFloorK ?? 293.15, cool = v?.CoolAboveK ?? 297.15;
        return k < ls - 0.5 || k > cool + 3 ? Tone.Warning : k < cf - 0.5 ? Tone.Notice : Tone.Calm;
    }

    public static string Cdeg(double k) => string.Format(Inv, "{0:0.0} °C", k - 273.15);

    // ---- helpers ----------------------------------------------------------------------------------------------------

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
        CutWhy.BatteryFloor => res == "power" ? $"battery under the {Why.Band(band)} floor" : $"{Why.Res(L, res)} under the {Why.Band(band)} floor",
        CutWhy.Short => $"not enough {Why.Res(L, res)}",
        CutWhy.StoreRate => "the battery can't discharge any faster",
        CutWhy.MinLoad => "their share fell under their minimum load",
        CutWhy.InputShort => $"short of an input",
        _ => "cut",
    };

    static Tone BandTone(string band) => band is "life_support" or "homes" ? Tone.Warning : Tone.Notice;

    /// <summary>The strip cell a resource lights (data/resources.json "cell"); power when it has none.</summary>
    static string CellOf(ColonySnapshot s, string resource) => s.Labels.TryGetValue(resource, out var l) && l.Cell is { Length: > 0 } c && c != "stores" ? c : "power";

    /// <summary>A strip cell's resources, in data order: the first is its number, the next its second.</summary>
    static List<ResourceLabel> InCell(ColonySnapshot s, string cell) => s.Labels.Values.Where(l => l.Cell == cell).OrderBy(l => l.Order).ToList();
    static string NameOf(List<ResourceLabel> cell, int i) => i < cell.Count ? cell[i].Name : "";
    static string WordOf(List<ResourceLabel> cell, int i) => i < cell.Count ? cell[i].Word : "";
    static string Up(List<ResourceLabel> cell, int i, string none) => i < cell.Count ? cell[i].Name.ToUpperInvariant() : none;

    static string Name(ColonySnapshot s, string id) => s.Buildings.FirstOrDefault(b => b.Id == id)?.Name ?? id;

    public static string Sols(double sols) => string.Format(Inv, "{0:0.0} sols", sols);

    /// <summary>" -> CO2 over the danger line sol 41": what a forecast break leads to, by the sol it happens; empty when nothing follows in the horizon.</summary>
    public static string BreakThen(ForecastSnapshot f)
        => f.BreakThenSols is { } t ? string.Format(Inv, " → {0} sol {1:0}", f.BreakThenWhat, Math.Floor(f.StartSol + t)) : "";

    static string Plural(int n, string word) => n == 1 ? $"1 {word}" : $"{n} {word}s";

    static string Kw(double w) => string.Format(Inv, "{0:0.00} kW", w / 1000);

    static string Num(double v, string fmt) => v.ToString(fmt, Inv);

    static string Signed(double v, string fmt) => (v >= 0 ? "+" : "−") + Math.Abs(v).ToString(fmt, Inv);

    static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}

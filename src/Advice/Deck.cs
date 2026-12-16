using System.Globalization;
using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>How loud a word is: the console colours by it (calm ink, notice blue, warning amber, critical red).</summary>
public enum Tone { Calm, Good, Notice, Warning, Critical }

/// <summary>One line of a console column: what, how much, its tone, and its hover.</summary>
public sealed record DeckRow(string Left, string Right, Tone Tone = Tone.Calm, string Tip = "");

/// <summary>One column of the console's centre card: a small-caps head and its lines.</summary>
public sealed record DeckColumn(string Head, IReadOnlyList<DeckRow> Rows);

/// <summary>The selection card: the name, what it is, its state in a pill, the why line, and its columns. Kind picks the picture.</summary>
public sealed record DeckCard(string Title, string Sub, string Status, Tone StatusTone, string Why, string Kind, IReadOnlyList<DeckColumn> Columns);

/// <summary>
/// One thing that needs the player, most urgent first. Cell: the top strip cell it lights (power, battery, o2, co2, water, food, crew).
/// BuildingId: the building a click goes to, if there is one.
/// </summary>
public sealed record Need(string Title, string Detail, Tone Tone, string Cell, string? BuildingId);

/// <summary>One top strip cell: a small-caps label, the amount and its unit, an optional second amount, and the forecast words beside it.</summary>
public sealed record StripCell(string Id, string Label, string Value, string Unit, string Value2, string Unit2, string Aux, Tone AuxTone, IReadOnlyList<DeckRow> Tip);

/// <summary>
/// The words of the console (the mission control HUD): read from a snapshot and the forecast, never from anything that writes.
/// Every list here is bounded: a 1000-colonist colony gives the same number of rows as a 4-person one.
/// </summary>
public static class Deck
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    public const int MaxNeeds = 24;

    // ---- the top strip ------------------------------------------------------------------------------------------

    public static IReadOnlyList<StripCell> Strip(ColonySnapshot s, ForecastSnapshot? f)
    {
        var cells = new List<StripCell>(8);
        var st = Stores(s);
        string Clock(double? sols, string what) => f == null ? "" : sols is { } v ? string.Format(Inv, "{0} in {1}", what, Sols(v)) : string.Format(Inv, "> {0:0} sols", f.HorizonSols);
        Tone ClockTone(double? sols) => f == null ? Tone.Calm : sols != null ? Tone.Warning : Tone.Good;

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
        string airAux = Clock(f?.AirSols, "out");
        cells.Add(new StripCell("o2", "CABIN O₂", o2 is { } a ? Num(a, "0.0") : "–", "kPa", "", "", airAux, ClockTone(f?.AirSols), new[]
        {
            new DeckRow("Lowest room O₂", o2 is { } lo ? string.Format(Inv, "{0:0.0} kPa", lo) : "no rooms"),
            new DeckRow("Cabin pressure", total is { } p ? string.Format(Inv, "{0:0.0} kPa", p) : "–"),
            new DeckRow("Pressurised rooms", rooms.ToString(Inv)),
            new DeckRow("Air clock", f == null ? "running…" : f.AirSols is { } v ? $"{Sols(v)}: {f.AirWhat}" : $"clear for {f.HorizonSols:0} sols", ClockTone(f?.AirSols)),
        }));
        cells.Add(new StripCell("co2", "CABIN CO₂", co2 is { } c ? Num(c, "0.00") : "–", "kPa", "", "", "", Tone.Calm, new[]
        {
            new DeckRow("Highest room CO₂", co2 is { } hi ? string.Format(Inv, "{0:0.00} kPa", hi) : "no rooms"),
        }));

        cells.Add(StoreCell("water", "WATER · CLEAN", st.GetValueOrDefault("water_clean"), st.GetValueOrDefault("water_dirty"), "Dirty water", Clock(f?.WaterSols, "dry"), ClockTone(f?.WaterSols), f, f?.WaterSols));
        cells.Add(StoreCell("food", "FOOD", st.GetValueOrDefault("food"), null, "", Clock(f?.FoodSols, "gone"), ClockTone(f?.FoodSols), f, f?.FoodSols));

        var crew = s.Crew;
        string crewAux = f == null ? "" : f.DeathsAhead > 0 ? $"{f.DeathsAhead} deaths ahead" : "safe";
        cells.Add(new StripCell("crew", "CREW", crew.Alive.ToString(Inv), crew.Dead > 0 ? "alive" : "", crew.Dead > 0 ? crew.Dead.ToString(Inv) : "", crew.Dead > 0 ? "dead" : "",
            crewAux, f == null ? Tone.Calm : f.DeathsAhead > 0 ? Tone.Critical : Tone.Good, new[]
            {
                new DeckRow("Alive", crew.Alive.ToString(Inv)),
                new DeckRow("Dead", crew.Dead.ToString(Inv), crew.Dead > 0 ? Tone.Critical : Tone.Calm),
                new DeckRow("Lowest O₂ / water / food", string.Format(Inv, "{0:0}% / {1:0}% / {2:0}%", crew.MinO2 * 100, crew.MinWater * 100, crew.MinFood * 100)),
                new DeckRow("Rest: lowest, mean", string.Format(Inv, "{0:0}%, {1:0}%", crew.MinSleep * 100, crew.MeanSleep * 100)),
                new DeckRow("Deaths in the forecast", f == null ? "running…" : f.DeathsAhead.ToString(Inv), f?.DeathsAhead > 0 ? Tone.Critical : Tone.Calm),
            }));

        bool day = s.SunElevationDeg > 0;
        cells.Add(new StripCell("sun", "SUN", day ? Num(s.SunlightWm2, "0") : "Night", day ? "W/m²" : "", "", "", "", Tone.Calm, new[]
        {
            new DeckRow("Sunlight on flat ground", string.Format(Inv, "{0:0} W/m²", s.SunlightWm2)),
            new DeckRow("Sun elevation", string.Format(Inv, "{0:0.0}°", s.SunElevationDeg)),
        }));
        cells.Add(new StripCell("forecast", "FORECAST", f == null ? "…" : f.HorizonSols.ToString("0", Inv), f == null ? "running" : "sols ahead", "", "", "", Tone.Calm, new[]
        {
            new DeckRow("The same solver, run ahead on a copy", ""),
            new DeckRow("Horizon", f == null ? "running…" : $"{f.HorizonSols:0} sols"),
        }));
        return cells;
    }

    static StripCell StoreCell(string id, string label, StoreSnap? store, StoreSnap? second, string secondName, string aux, Tone auxTone, ForecastSnapshot? f, double? clock)
    {
        var tip = new List<DeckRow>
        {
            new("Holds", store != null ? string.Format(Inv, "{0:0.0} of {1:0} kg", store.Level, store.Capacity) : "no store"),
        };
        if (second != null) tip.Add(new DeckRow(secondName, string.Format(Inv, "{0:0.0} of {1:0} kg", second.Level, second.Capacity)));
        tip.Add(new DeckRow("Forecast", f == null ? "running…" : clock is { } v ? $"runs out in {Sols(v)}" : $"lasts past {f.HorizonSols:0} sols", auxTone));
        return new StripCell(id, label, store != null ? Num(store.Level, "0") : "–", "kg", "", "", aux, auxTone, tip);
    }

    // ---- what needs you -----------------------------------------------------------------------------------------

    /// <summary>What needs the player now, most urgent first, at most <see cref="MaxNeeds"/> rows (big groups fold into one row each).</summary>
    public static IReadOnlyList<Need> Needs(ColonySnapshot s, ForecastSnapshot? f, GameData data)
    {
        var needs = new List<Need>();
        double hypoxia = data.Crew.Need("hypoxia_kpa"), co2Danger = data.Crew.Need("co2_danger_kpa");
        if (s.Crew.Dead > 0) needs.Add(new Need($"{Plural(s.Crew.Dead, "colonist")} dead", "the why card of each one says where and how", Tone.Critical, "crew", null));
        if (f is { DeathsAhead: > 0 }) needs.Add(new Need($"{Plural(f.DeathsAhead, "death")} ahead", $"the forecast loses them within {f.HorizonSols:0} sols if nothing changes", Tone.Critical, "crew", null));
        var (o2, co2, _, _) = Air(s);
        if (o2 is { } lo && lo < hypoxia) needs.Add(new Need(string.Format(Inv, "Cabin O₂ {0:0.0} kPa", lo), string.Format(Inv, "under the hypoxia line ({0:0} kPa): the crew's O₂ is draining", hypoxia), Tone.Critical, "o2", null));
        if (co2 is { } hi && hi > co2Danger) needs.Add(new Need(string.Format(Inv, "Cabin CO₂ {0:0.0} kPa", hi), string.Format(Inv, "over the danger line ({0:0} kPa)", co2Danger), Tone.Critical, "co2", null));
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
            if (!cutsBy.TryGetValue(b.Id, out var cuts)) continue;
            var main = cuts[0];
            foreach (var c in cuts) if (main.Reason == CutWhy.InputShort && c.Reason != CutWhy.InputShort) main = c;
            if (perBuilding.Count < 6)
            {
                string line = Why.Line(b, cuts);
                int colon = line.IndexOf(": ", StringComparison.Ordinal);
                perBuilding.Add(new Need(colon > 0 ? line[..colon] : line, colon > 0 ? line[(colon + 2)..] : "", BandTone(main.Band), CellOf(main.Resource), b.Id));
            }
            var key = (main.Band, main.Reason);
            folded[key] = folded.TryGetValue(key, out var v) ? (v.Count + 1, v.First, v.Res) : (1, b.Id, main.Resource);
        }
        int cutBuildings = folded.Values.Sum(v => v.Count);
        if (cutBuildings <= 6) needs.AddRange(perBuilding);
        else
            foreach (var ((band, why), (count, first, res)) in folded.OrderBy(k => Array.IndexOf(s.Bands, k.Key.Band)))
                needs.Add(new Need($"{Plural(count, "building")} cut in {Why.Band(band)}", Reason(why, band, res), BandTone(band), CellOf(res), first));
        if (worn > 0) needs.Add(new Need(worn == 1 ? $"{Name(s, firstWorn!)} worn out" : $"{worn} buildings worn out", "off until repaired", Tone.Warning, "power", firstWorn));
        if (off > 0) needs.Add(new Need(off == 1 ? $"{Name(s, firstOff!)} switched off" : $"{off} buildings switched off", "by you: Switch on is on its card", Tone.Notice, "power", firstOff));

        // the forecast's clocks: after what is cut now
        if (f != null)
        {
            if (f.AirSols is { } a) needs.Add(new Need($"Air runs out in {Sols(a)}", f.AirWhat ?? "", Tone.Warning, f.AirWhat?.StartsWith("CO2", StringComparison.Ordinal) == true ? "co2" : "o2", null));
            if (f.WaterSols is { } w) needs.Add(new Need($"Clean water runs dry in {Sols(w)}", "the forecast's store hits zero", Tone.Warning, "water", null));
            if (f.FoodSols is { } fd) needs.Add(new Need($"Food runs out in {Sols(fd)}", "the forecast's store hits zero", Tone.Warning, "food", null));
            if (f.BatteryEmptySols is { } be) needs.Add(new Need($"Battery empty in {Sols(be)}", "everything above the life support floor gets cut first", Tone.Warning, "battery", null));
        }

        // the crew's own needs, counted, never listed one by one
        int lowO2 = 0, lowWater = 0, lowFood = 0, lowRest = 0;
        foreach (var c in s.Colonists)
        {
            if (!c.Alive) continue;
            if (c.O2 < 0.5) lowO2++;
            if (c.Water < 0.5) lowWater++;
            if (c.Food < 0.5) lowFood++;
            if (c.Sleep < 0.25) lowRest++;
        }
        if (lowO2 > 0) needs.Add(new Need($"{Plural(lowO2, "colonist")} short of breath", "their O₂ is under half", Tone.Critical, "o2", null));
        if (lowWater > 0) needs.Add(new Need($"{Plural(lowWater, "colonist")} thirsty", "their water is under half", Tone.Warning, "water", null));
        if (lowFood > 0) needs.Add(new Need($"{Plural(lowFood, "colonist")} hungry", "their food is under half", Tone.Warning, "food", null));
        if (lowRest > 0) needs.Add(new Need($"{Plural(lowRest, "colonist")} exhausted", "their rest is under a quarter: are the beds powered?", Tone.Notice, "crew", null));

        return needs.OrderByDescending(n => n.Tone).Take(MaxNeeds).ToList();   // a stable sort: same tone keeps its order
    }

    /// <summary>HALE-9's one line: the most urgent need, or the forecast's all-clear.</summary>
    public static (string Line, Tone Tone) Hale(IReadOnlyList<Need> needs, ForecastSnapshot? f)
    {
        if (needs.Count > 0)
        {
            var n = needs[0];
            return (n.Detail.Length > 0 ? $"{n.Title}: {n.Detail}" : n.Title, n.Tone);
        }
        if (f == null) return ("Running the forecast: the same solver, played ahead on a copy of the colony.", Tone.Calm);
        return ($"All quiet. The forecast sees no shortfall and no deaths in the next {f.HorizonSols:0} sols.", Tone.Good);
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
        foreach (var id in new[] { "water_clean", "water_dirty", "food", "n2_bottled", "waste" })
            if (st.TryGetValue(id, out var x)) stores.Add(new DeckRow(x.Name, string.Format(Inv, "{0:0} / {1:0} kg", x.Level, x.Capacity)));
        var crew = new List<DeckRow>
        {
            new("Alive", s.Crew.Alive.ToString(Inv)),
            new("Dead", s.Crew.Dead.ToString(Inv), s.Crew.Dead > 0 ? Tone.Critical : Tone.Calm),
            new("Asleep now", s.Colonists.Count(c => c.Doing == CrewDoing.Sleeping).ToString(Inv)),
            new("Outside now", s.Colonists.Count(c => c.Alive && c.Outside).ToString(Inv)),
            new("Rest (mean)", string.Format(Inv, "{0:0}%", s.Crew.MeanSleep * 100)),
        };
        return new[] { new DeckColumn("POWER", power), new DeckColumn("AIR", air), new DeckColumn("STORES", stores), new DeckColumn("CREW", crew) };
    }

    /// <summary>The Goals tab: there is no goal system yet, so it says so instead of inventing one.</summary>
    public static IReadOnlyList<DeckColumn> Goals() => new[]
    {
        new DeckColumn("EARTH'S GOALS", new[] { new DeckRow("No goals yet: they arrive with a later milestone", "", Tone.Notice) }),
    };

    // ---- the selection card ---------------------------------------------------------------------------------------

    public static DeckCard Building(ColonySnapshot s, BuildingSnap b)
    {
        if (b.Work != null) return Site(s, b);
        var cuts = s.Cuts.Where(c => c.BuildingId == b.Id).ToList();
        string why = Why.Line(b, cuts);
        var (status, tone) = b.WornOut ? ("worn out", Tone.Critical) : b.Off ? ("switched off", Tone.Notice)
            : cuts.Count > 0 ? (cuts.Any(c => c.GotPerS <= 1e-12) ? "cut" : "cut back", Tone.Warning)
            : b.Parts.Count > 0 && b.Parts.All(p => p.Run <= 0) ? ("idle", Tone.Calm) : ("running", Tone.Good);

        // in and out: summed per resource, power first
        var takes = new Dictionary<string, double>(StringComparer.Ordinal);
        var gives = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var fl in b.Flows)
        {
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
                return new DeckRow(vent ? $"{res.Replace('_', ' ')} (vented)" : Cap(Why.Res(res)), Cards.Rate(res, kv.Value), Tone.Calm, tip);
            }).ToList());

        var state = new List<DeckRow>();
        state.Add(b.BumpedBand is { } bb
            ? new DeckRow("Band", Cap(Why.Band(bb)) + (b.Bump == 0 ? "" : b.Bump < 0 ? " ▲" : " ▼"), Tone.Calm,
                b.Band == "life_support" ? $"Life support parts are locked on top; its other parts sit in {Why.Band(bb)}" : "")
            : new DeckRow("Band", "Life support", Tone.Calm, "Locked on top: no bump"));
        foreach (var c in cuts)
            state.Add(new DeckRow($"{c.Part}: {Why.Res(c.Resource)}", $"{Cards.Rate(c.Resource, c.GotPerS)} of {Cards.Rate(c.Resource, c.AskedPerS)}", Tone.Warning, Why.Line(b, new[] { c })));
        foreach (var p in b.Parts)
            if (p.Want > 0 && !cuts.Any(c => c.Part == p.Name)) state.Add(new DeckRow(p.Name, string.Format(Inv, "{0:0}%", p.Run * 100), Tone.Calm, string.Format(Inv, "Running at {0:0}% of rated; wanted {1:0}%", p.Run * 100, p.Want * 100)));
        foreach (var st in b.Stores)
            state.Add(new DeckRow(st.Name, st.Resource == "power"
                ? string.Format(Inv, "{0:0.0} / {1:0} kWh", st.Level / 3.6e6, st.Capacity / 3.6e6)
                : string.Format(Inv, "{0:0} / {1:0} kg", st.Level, st.Capacity)));
        state.Add(new DeckRow("Condition", string.Format(Inv, "{0:0}%", b.Condition * 100), b.Condition < 0.25 ? Tone.Warning : Tone.Calm));

        var cols = new List<DeckColumn> { FlowCol("TAKES IN", takes), FlowCol("GIVES OUT", gives), new DeckColumn("BAND AND STATE", state) };
        string sub = $"{Cap(b.Kind.Replace('_', ' '))} · {b.Id}";
        return new DeckCard(b.Name, sub, status, tone, why, b.Kind, cols);
    }

    /// <summary>A site (or a building coming down): what it waits on, its kit, its work, who is on it.</summary>
    public static DeckCard Site(ColonySnapshot s, BuildingSnap b)
    {
        var w = b.Work!;
        string why = Why.Site(b, s);
        bool waiting = why.StartsWith("waiting", StringComparison.Ordinal);
        var (status, tone) = w.Down ? ("coming down", Tone.Notice) : waiting ? ("waiting", Tone.Notice) : ("being built", Tone.Good);
        var kit = new List<DeckRow>();
        if (!w.Down)
        {
            kit.Add(new DeckRow("Kit here", string.Format(Inv, "{0:0} / {1:0} kg", w.KitKg, w.KitNeedKg), w.KitKg < w.KitNeedKg ? Tone.Calm : Tone.Good,
                "The site's store: its kit, carried crate by crate from the cargo pad. The work goes only as far as the kit here lets it"));
            kit.Add(new DeckRow("On the pad", string.Format(Inv, "{0:0} kg", w.PadKitKg), w.PadKitKg <= 0 && w.KitKg < w.KitNeedKg ? Tone.Warning : Tone.Calm, "This kind's kit still on the cargo pad"));
            kit.Add(new DeckRow("Per trip", string.Format(Inv, "{0:0} kg", w.CrateKg), Tone.Calm, "What one colonist carries per trip (data/crew.json carry_kg)"));
        }
        kit.Add(new DeckRow(w.Down ? "Taken down" : "Built", string.Format(Inv, "{0:0}%", Math.Floor(w.Done * 100)), Tone.Calm,
            string.Format(Inv, "{0:0.0} of {1:0.0} crew-hours", w.DoneS / 3600, w.NeedS / 3600)));
        var crew = new List<DeckRow>
        {
            new("At the site", $"{w.Crew} of {w.Seats}", Tone.Calm, "Crew working it now, of the seats it has (its header's build_cost.crew)"),
            new("Carrying kit", $"{w.Haulers + w.Waiting}", Tone.Calm, "Crew on their way to the pad, waiting there for a crate, or carrying one here"),
            new("Tools", w.ToolsAskedW > 0 ? string.Format(Inv, "{0:0.0} of {1:0.0} kW", w.ToolsGotW / 1000, w.ToolsAskedW / 1000) : "-",
                w.ToolsGotW < w.ToolsAskedW * 0.999 ? Tone.Warning : Tone.Calm, $"Power for the crew's tools, in the {Why.Band(w.Band)} band"),
            new("Band", Cap(Why.Band(w.Band)), Tone.Calm, "Building sits in this band: Band up puts its crates and tools ahead of the rest"),
        };
        string sub = $"{(w.Down ? "Coming down" : "Site")} · {b.Id}";
        return new DeckCard(b.Name, sub, status, tone, why, b.Kind, new[] { new DeckColumn(w.Down ? "TEARDOWN" : "KIT AND WORK", kit), new DeckColumn("CREW", crew) });
    }

    public static DeckCard Colonist(ColonySnapshot s, CrewMemberSnap c)
    {
        var card = Cards.Colonist(s, c);   // the why line and where they are come from the one card
        Tone T(double v) => v < 0.25 ? Tone.Critical : v < 0.5 ? Tone.Warning : Tone.Calm;
        var needs = new List<DeckRow>
        {
            new("O₂", string.Format(Inv, "{0:0}%", c.O2 * 100), T(c.O2)),
            new("Water", string.Format(Inv, "{0:0}%", c.Water * 100), T(c.Water)),
            new("Food", string.Format(Inv, "{0:0}%", c.Food * 100), T(c.Food)),
            new("Rest", string.Format(Inv, "{0:0}%", c.Sleep * 100), c.Sleep < 0.25 ? Tone.Warning : Tone.Calm),
        };
        var where = card.Lines.Where(l => !l.StartsWith("O2 ", StringComparison.Ordinal)).Select(l => new DeckRow(l, "")).ToList();
        string status = !c.Alive ? "dead" : c.Doing switch
        {
            CrewDoing.Sleeping => "asleep", CrewDoing.Chore => "on a chore", CrewDoing.Walking => "walking", CrewDoing.WaitingLock => "in the airlock",
            CrewDoing.Hauling => "hauling kit", CrewDoing.Building => "building", CrewDoing.Tending => "tending", _ => "indoors",
        };
        Tone tone = !c.Alive ? Tone.Critical : card.Why == "Fine" ? Tone.Good : Tone.Warning;
        return new DeckCard(c.Name, c.Outside ? "Colonist · outside, suited" : "Colonist", status, tone, card.Why, "crew",
            new[] { new DeckColumn("NEEDS", needs), new DeckColumn("WHERE", where) });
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
        return string.Format(Inv, "{0}: {1:0.00} kW", b.Name, -used / 1000);
    }

    /// <summary>The air overlay's tag over a pressurised building: its room's O₂ and CO₂.</summary>
    public static string? AirTag(ColonySnapshot s, BuildingSnap b, IReadOnlyDictionary<string, AirSnap> airBySite)
    {
        if (!b.Indoor || !airBySite.TryGetValue(b.Site, out var a) || a.VolumeM3 <= 0) return null;
        return string.Format(Inv, "{0}: O₂ {1:0.0}  CO₂ {2:0.00} kPa", b.Name, a.O2Kpa, a.Co2Kpa);
    }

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

    static string Reason(CutWhy why, string band, string res) => why switch
    {
        CutWhy.BatteryFloor => $"battery under the {Why.Band(band)} floor",
        CutWhy.Short => $"not enough {Why.Res(res)}",
        CutWhy.StoreRate => "the battery can't discharge any faster",
        CutWhy.MinLoad => "their share fell under their minimum load",
        CutWhy.InputShort => $"short of an input",
        _ => "cut",
    };

    static Tone BandTone(string band) => band is "life_support" or "homes" ? Tone.Warning : Tone.Notice;

    static string CellOf(string resource) => resource switch
    {
        "power" => "power", "o2" => "o2", "co2" => "co2", "water_clean" or "water_dirty" => "water", "food" => "food", _ => "power",
    };

    static string Name(ColonySnapshot s, string id) => s.Buildings.FirstOrDefault(b => b.Id == id)?.Name ?? id;

    public static string Sols(double sols) => string.Format(Inv, "{0:0.0} sols", sols);

    static string Plural(int n, string word) => n == 1 ? $"1 {word}" : $"{n} {word}s";

    static string Kw(double w) => string.Format(Inv, "{0:0.00} kW", w / 1000);

    static string Num(double v, string fmt) => v.ToString(fmt, Inv);

    static string Signed(double v, string fmt) => (v >= 0 ? "+" : "−") + Math.Abs(v).ToString(fmt, Inv);

    static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}

using System.Globalization;
using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>One plain line per building, read from the solver's cut record: "Lab off: battery under research floor".</summary>
public static partial class Why
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Why lines for every building, in building order.</summary>
    public static IReadOnlyList<(BuildingSnap Building, string Line)> Lines(ColonySnapshot s)
    {
        var byBuilding = new Dictionary<string, List<CutSnap>>(StringComparer.Ordinal);
        foreach (var c in s.Cuts)
        {
            if (!byBuilding.TryGetValue(c.BuildingId, out var list)) byBuilding[c.BuildingId] = list = new List<CutSnap>();
            list.Add(c);
        }
        var lines = new List<(BuildingSnap, string)>(s.Buildings.Count);
        foreach (var b in s.Buildings)
            lines.Add((b, Line(b, byBuilding.TryGetValue(b.Id, out var cuts) ? cuts : null)));
        return lines;
    }

    /// <summary>What a pipe is doing when its well makes less than it could carry: that is its ordinary day.</summary>
    public static string PipeWords(CutSnap c) => c.GotPerS * 3600 >= 0.5 ? string.Format(Inv, "{0:0} kg/h coming home", c.GotPerS * 3600) : "waiting for the well";

    public static string Line(BuildingSnap b, IReadOnlyList<CutSnap>? cuts) => Line(b, cuts, heat: true);

    /// <summary>The why line; heat: false leaves a room's temperature out (when a list already shows it on its own row).</summary>
    public static string Line(BuildingSnap b, IReadOnlyList<CutSnap>? cuts, bool heat)
    {
        if (b.Work != null) return $"{b.Name} {(b.Work.Down ? "coming down" : "site")}: {SiteState(b, cuts, null)}";
        if (b.PipeKm > 0 && !b.Off && cuts is { Count: > 0 } && cuts.All(c => c.Resource == "water_clean")) return $"{b.Name}: {PipeWords(cuts[0])}";
        if (b.Hole is { } hole)
            return b.Name + hole switch
            {
                HolePhase.Open => " holed: air goes out to Mars; everyone leaves, then its hatches shut",
                HolePhase.Shut => " holed and shut: its hatches keep the rest of the colony's air in; it is patched from outside",
                HolePhase.Curing => " patched: the patch cures before it takes pressure",
                _ => " filling with air again, from the tanks first: it opens when the pressures match",
            };
        if (Deck.RoomLine(b) is { } room) return room;
        // a home switched off: shut down once nobody lives in it; till then its heat stays on, and the line says what that costs
        if (b.ShutDown) return $"{b.Name} shut down: switched off by you, nobody in it, no heat and no bunks till it is on again";
        if (b.Off && b.Beds > 0 && b.Heat is { } oh)
            return string.Format(Inv, "{0} switched off, but {1} live in it and no bunk is free elsewhere: its heater still draws {2:0.0} kW so nobody freezes", b.Name, b.BedsTaken, (oh.HeaterLsW + oh.HeaterComfortW) / 1000);
        if (b.Off && b.Heat is { HeaterRatedW: > 0 } rh && rh.HeaterLsW + rh.HeaterComfortW > 1)
            return string.Format(Inv, "{0} off: switched off by you; its heater still draws {1:0.0} kW to keep the room from freezing", b.Name, (rh.HeaterLsW + rh.HeaterComfortW) / 1000);
        // a room too cold or too hot speaks first: it is the one that harms the crew
        if (heat && b.Heat is { } v && Heat(b, v, cuts) is { } hl) return hl;
        if (b.Wear.FirstOrDefault(w => w.Broken) is { } br)
            return b.WornOut ? $"{b.Name} off: broken, {Repair(br)}" : $"{b.Name} ({br.Part}) off: broken, {Repair(br)}";
        if (b.Off) return $"{b.Name} off: switched off by you";
        if (b.FlareStopped && b.OperateSeats > 0 && b.Operating == 0) return $"{b.Name} stopped for the solar flare: its walls are too thin to work behind";
        if (Crop(b, cuts) is { } crop) return $"{b.Name}: {crop.Line}";
        if (b.OperateSeats > 0 && b.Care == null) return Plant(b, cuts);
        var machineCuts = cuts?.Where(c => !IsHeatPart(c.Part) || b.Heat == null).ToList();
        if (machineCuts == null || machineCuts.Count == 0)
        {
            if (b.Wear.Where(w => w.Worn).MinBy(w => w.Condition) is { } worn)
                return string.Format(Inv, "{0} worn: {1:0}% left, output {2:0}%, {3}", worn.Part == b.Name ? b.Name : $"{b.Name} ({worn.Part})", worn.Condition * 100, worn.Output * 100, Repair(worn));
            if (b.Cools is { } plant) return plant.Length > 0 ? $"{b.Name} running: sheds heat for the {plant.ToLowerInvariant()}" : $"{b.Name} idle: no plant stands in its reach";
            if (b.Radiator is { Panels: 0, PanelsFull: > 0 } bare)
                return string.Format(Inv, "{0} held at zero: no radiator panel stands by it, {1} carry its {2:0} kW", b.Name, bare.PanelsFull, bare.RatedW / 1000);
            if (b.Radiator is { Capped: true, PanelsFull: > 0 } few)
                return string.Format(Inv, "{0} held to {1:0} of {2:0} kW: {3} of {4} radiator panels stand", b.Name, few.AllowedW / 1000, few.RatedW / 1000, few.Panels, few.PanelsFull);
            if (b.Warm is { } up) return up.CheckDue ? string.Format(Inv, "{0} holds at {1:0}%: a check starts the next step", b.Name, up.Share * 100)
                : up.StepInH > 0 ? string.Format(Inv, "{0} warming up, step {1} of {2}", b.Name, up.Step, up.Steps) : string.Format(Inv, "{0} holds at {1:0}% and settles: next check in {2:0} h", b.Name, up.Share * 100, Math.Ceiling(up.CheckInH));
            if (b.RampLeftH > 0.05) return b.Radiator is { ShedW: < 100 } ? $"{b.Name} cold: they are working on its cooling loop" : string.Format(Inv, "{0} warming up: full power in {1:0} h", b.Name, Math.Ceiling(b.RampLeftH));
            if (b.Radiator is { Capped: true } rad)
                return string.Format(Inv, "{0} held back: radiator undersized (sheds {1:0.0} kW at most)", b.Name, rad.CapacityW / 1000);
            if (b.Cleaning is { } cl)
                return string.Format(Inv, "{0} at {1:0}%: dusty, {2}", b.Name, b.Dust * 100, Clean(cl));
            if (b.Parts.Count == 0) return b.Care is { Run: < 0.97 } c0 ? string.Format(Inv, "{0} throttled to {1:0}%: too few workers", b.Name, c0.Run * 100) : $"{b.Name} running";
            // crops held by the sky (the food ladder) say so, not "at target"
            var sky = b.Parts.Where(p => p.Held is HeldWhy.Dark or HeldWhy.Sunlit && p.Run < 0.999).ToList();
            var rest = b.Parts.Where(p => !sky.Contains(p)).ToList();
            // short of people (Sim/Staff.cs): the crew's share is what holds it, not a full tank
            var hands = b.Care != null ? rest.Where(p => p.Held == HeldWhy.Crew && p.Run > 0).ToList() : new List<PartRunSnap>();
            rest.RemoveAll(hands.Contains);
            // the composter and the beds take what comes: no tank of theirs is full, and an empty bin is a slow day
            var fed = rest.Where(p => p.HeldResource is "waste" or "compost" && p.Held == HeldWhy.Target || p.Held == HeldWhy.Soil).ToList();
            if (fed.Count == b.Parts.Count) return fed.All(p => p.Run <= 0) ? $"{b.Name} waiting for more waste" : $"{b.Name} running, as fast as the waste comes in";
            rest.RemoveAll(fed.Contains);
            var idle = rest.Where(p => p.Run <= 0).Select(p => p.Name).ToList();
            var eased = rest.Where(p => p.Run > 0 && p.Run < 1).Select(p => string.Format(Inv, "{0} {1}%", p.Name, (p.Run * 100).ToString(p.Run < 0.01 ? "0.##" : "0", Inv))).ToList();
            if (b.UseSpots > 0 && (b.Using == 0 && b.UseHeld != PlaceHold.None || b.Parts.All(p => p.Held is HeldWhy.Use or HeldWhy.None && p.Run >= p.Want * 0.999)))
                return b.Using > 0 ? $"{b.Name}: {b.Using} of {b.UseSpots} spots taken"
                    : b.UseHeld != PlaceHold.None ? $"{b.Name} is kept empty: " + (b.UseHeld switch { PlaceHold.Water => "clean water is low, drinking comes first", PlaceHold.Dirty => "the recycler is behind, the dirty tank is over half full", _ => "the air is stale, a workout would make it worse" })
                    : $"{b.Name} is free: the crew come in their own time, after a meal or off duty";
            string? few1 = b.Care is { Run: < 0.97 } c1 && (hands.Count > 0 || b.Parts.Count == 0) ? string.Format(Inv, "slowed to {0:0}% by too few workers", c1.Run * 100) : null;
            if (few1 != null && sky.Count == 0) return $"{b.Name} {few1}";
            if (sky.Count == 0 && idle.Count == b.Parts.Count) return $"{b.Name} idle: its tanks are full enough";
            if (sky.Count == 0 && idle.Count == 0 && eased.Count == 0) return $"{b.Name} running";
            var bits = new List<string>();
            foreach (var p in sky)
                bits.Add(p.Held == HeldWhy.Dark ? (p.Run <= 1e-9 ? $"{p.Name} waiting for the sun" : string.Format(Inv, "{0} {1:0}% in the sun through its glass{2}", p.Name, p.Run * 100, OnSoil(b)))
                    : p.Run <= 1e-9 ? $"{p.Name} off, the sun lights the crop" : string.Format(Inv, "{0} {1:0}%, filling the sun's gap{2}", p.Name, p.Run * 100, OnSoil(b)));
            if (few1 != null) bits.Add(few1);
            if (eased.Count > 0) bits.Add("slowed down, its tanks are nearly full: " + string.Join(", ", eased));
            if (idle.Count > 0) bits.Add("not needed now: " + string.Join(", ", idle));
            return $"{b.Name} running ({string.Join("; ", bits)})";
        }
        cuts = machineCuts;
        // The cause, not the knock-on: a cut on the building's own net beats "held back by another input".
        CutSnap main = cuts[0];
        foreach (var c in cuts)
            if (main.Reason == CutWhy.InputShort && c.Reason != CutWhy.InputShort) main = c;
        double share = main.AskedPerS > 0 ? main.GotPerS / main.AskedPerS : 0;
        string state = share <= 1e-9 ? "off" : string.Format(Inv, "at {0:0}%", share * 100);
        // every cut on one part (a greenhouse's fill lights): name that part, so "off" is not read as the whole building
        string who = main.Part == b.Name || b.Parts.Count <= 1 || cuts.Any(c => c.Part != main.Part) ? b.Name : $"{b.Name} ({main.Part})";
        // a machine starved of a material (the melter with an empty ice bin) waits on it, as a plant does: "waiting: ice (ice bin empty)"
        if (main.Reason is CutWhy.Short or CutWhy.InputShort && (main.Reason == CutWhy.InputShort ? main.LimitResource ?? main.Resource : main.Resource) != "power"
            && b.Parts.FirstOrDefault(p => p.Name == main.Part) is { } part && PartState(b, part, cuts) is { } waits)
            return $"{(main.Part == b.Name || b.Parts.Count == 1 ? b.Name : $"{b.Name} ({main.Part})")} {waits}";
        if (b.OwnGrid && main.Resource == "power" && b.Pool is { Frozen: true } ice)
            return $"{b.Name} {(ice.First ? "waiting: its first pool is still melting" : "off: the pool froze")}, it needs power beside it";
        if (b.OwnGrid && main.Resource == "power" && main.Reason is (CutWhy.BatteryFloor or CutWhy.Short or CutWhy.StoreRate))
            return $"{who} {state}: its battery is down to its reserve, it goes with the power beside it";
        if (Rests(main)) return $"{who} {Rest(b, main)}";
        return $"{who} {state}: {Reason(b.Labels, main.Reason, main.Cause, main.Band, main.Resource, main.LimitResource)}";
    }

    /// <summary>A plant's line: what it makes, or what it waits on. "Regolith smelter running: 0.25 kg/h steel", "Regolith smelter waiting: crew",
    /// "Regolith smelter off: slag heap full", "Regolith smelter waiting: regolith (heap empty)", "Workshop waiting: power, industry band".
    /// With more than one recipe, each that is not running says why.</summary>
    public static string Plant(BuildingSnap b, IReadOnlyList<CutSnap>? cuts)
    {
        if (RestsAll(cuts) && !Makes(b)) return $"{b.Name} {Rest(b, cuts!.First(Rests))}";
        var states = b.Parts.Where(p => p.Operated).Select(p => (Part: p, State: PartState(b, p, cuts))).ToList();
        var running = states.Where(x => x.State == null).ToList();
        if (states.Count == 1)
        {
            var (p, st) = states[0];
            return st == null ? $"{b.Name} running: {Makes(b.Labels, p)}" : $"{b.Name} {st}";
        }
        if (running.Count == states.Count) return $"{b.Name} running: {string.Join(", ", running.Select(x => Makes(b.Labels, x.Part)))}";
        if (running.Count == 0)
        {
            // all wait: on one thing, say it once
            var distinct = states.Select(x => x.State).Distinct().ToList();
            if (distinct.Count == 1) return $"{b.Name} {distinct[0]}";
            return $"{b.Name}: {string.Join("; ", states.Select(x => $"{x.Part.Name} {x.State}"))}";
        }
        // some run, some wait: each recipe by name, the running ones first
        return $"{b.Name}: {string.Join("; ", running.Select(x => $"{x.Part.Name} running, {Makes(b.Labels, x.Part)}").Concat(states.Where(x => x.State != null).Select(x => $"{x.Part.Name} {x.State}")))}";
    }

    /// <summary>A plant nobody works at because there is nothing to work with: "Waiting for steel, the smelter makes it." The crew are not sent to an empty bin, so
    /// "waiting for crew" would send the player after the wrong thing. Stock the shops leave for a building site, or too little of it for the walk (spine batch_h),
    /// is no feed either, and speaks first: it is the recipe nearest to starting. Null while any recipe of it has what it takes.</summary>
    public static string? Starved(BuildingSnap b, ColonySnapshot s, GameData? data)
    {
        if (b.OperateSeats <= 0 || b.Operating > 0 || b.OperateComing > 0 || b.Care != null || b.Off || b.WornOut || b.Work != null || b.FlareStopped) return null;
        string? first = null;
        (string Res, double Level, double Need, double ForSites)? kept = null;
        (string Res, double Level, double Keep)? crews = null;   // what is here stays for the crew
        double Here(string res) => s.Stores.Where(x => x.Resource == res).Sum(x => x.Level);
        foreach (var p in b.Parts)
        {
            if (!p.Operated || p.Held is not (HeldWhy.Crew or HeldWhy.Kept)) continue;
            string? empty = null;
            bool waits = false, side = false;
            foreach (var (res, perS) in p.In)
            {
                if (res == "power" || !s.Stores.Any(x => x.Resource == res)) continue;
                double level = Here(res);
                if (data != null && KeptForCrew(s, b, res, data) is > 0 and var stay && level <= stay + 0.5) { crews ??= (res, level, stay); continue; }
                if (data != null && data.Spine.StoreTargets.TryGetValue(res, out var t) && s.Stocks.FirstOrDefault(x => x.Resource == res) is { } left && level >= perS * StarvedS)
                {
                    double sites = p.Out.Any(o => s.Stocks.Any(x => x.Resource == o.Resource && x.SitesShort)) ? 0 : left.ForSites;   // for a site the shops take all there is
                    double need = sites + perS * t.BatchH * 3600;
                    if (level < need) { waits = true; if (kept == null || need < kept.Value.Need) kept = (res, level, need, sites); continue; }
                }
                if (level < perS * StarvedS) { if (data?.Spine.StoreTargets.GetValueOrDefault(res)?.SideLine == true) side = true; else empty ??= res; }
            }
            if (crews != null) continue;
            if (side && empty == null && !waits) continue;   // nothing to work off (scrap) is no shortage
            if (empty == null && !waits) return null;
            first ??= empty;
        }
        if (crews is { } full && data != null && TanksHold(s, full.Res, data) is var most && most <= full.Keep)
            return string.Format(Inv, "Waiting for {0}: {1:#,0} kg stay for the crew, and the tanks fill to {2:#,0} kg. It needs more tanks.", Res(b.Labels, full.Res), full.Keep, most);
        if (crews is { } c)
            return string.Format(Inv, "Waiting for {0}: {1:#,0} kg stay for the crew, {2:#,0} kg is here.", Res(b.Labels, c.Res), c.Keep, Math.Floor(c.Level));
        if (kept is { } k)
            return string.Format(Inv, k.ForSites > 0.5 ? "The {0} goes to the building sites first: they want {3:0} kg, {1:0} kg is here." : "Waiting for more {0}: {1:0} kg here, work starts at {2:0} kg.", Res(b.Labels, k.Res), Math.Floor(k.Level), Math.Ceiling(k.Need - 1e-6), Math.Ceiling(k.ForSites - 1e-6));
        if (first == null) return null;
        string what = Res(b.Labels, first);
        bool Gives(BuildingSnap x) => x.Id != b.Id && x.Parts.Any(p => p.Out.Any(o => o.Resource == first));
        var maker = s.Buildings.FirstOrDefault(x => x.Work == null && Gives(x));
        string? by = maker != null ? "the " + Deck.Low(maker.Name)
            : data?.Buildings.Values.Where(d => d.Menu != null && d.Id != b.Kind && d.Parts.Any(p => p.Type == PartType.Converter && p.Out.Any(o => o.Resource == first))).Select(d => d.Name).FirstOrDefault() is { } word ? "a " + Deck.Low(word) : null;
        return $"Waiting for {what}{(by != null ? $", {by} makes it" : "")}.";
    }

    /// <summary>How much of a resource building b leaves in the stores for the people here, by its band (kg; spine store_targets keep_per_person_kg).</summary>
    public static double KeptForCrew(ColonySnapshot s, BuildingSnap b, string res, GameData data)
        => b.OwnGrid || !data.Spine.StoreTargets.TryGetValue(res, out var t) || t.KeepPerPersonKg is not { } each ? 0 : each[Math.Max(0, Array.IndexOf(s.Bands, b.BumpedBand ?? b.Band))] * s.Crew.Alive;

    /// <summary>How full its makers fill the stores of a resource (kg): the lowest mark any band of them stops at (spine store_targets fill_to_frac_by_band).</summary>
    static double TanksHold(ColonySnapshot s, string res, GameData data)
        => s.Stores.Where(x => x.Resource == res).Sum(x => x.Capacity) * (data.Spine.StoreTargets.GetValueOrDefault(res)?.FillToFracByBand?.Where(x => !double.IsNaN(x)).DefaultIfEmpty(1).Min() ?? 1);

    const double StarvedS = 60;   // less than a minute of its feed in store: nothing to work with (display only)

    /// <summary>A plant of several recipes, said short: "Scrap crucible running. Waiting for steel: Spares lathe, Beam bench." Null for any other line.</summary>
    public static string? PlantShort(BuildingSnap b, IReadOnlyList<CutSnap>? cuts)
    {
        if (b.OperateSeats <= 0 || b.Care != null || b.Off || b.WornOut || b.FlareStopped && b.Operating == 0) return null;   // a flare that stopped the room is the one reason: Line says it
        var states = b.Parts.Where(p => p.Operated).Select(p => (p.Name, State: PartState(b, p, cuts))).ToList();
        if (states.Count < 2) return null;
        static string Short(string st) => st.IndexOf(" (", StringComparison.Ordinal) is var k && k > 0 ? st[..k] : st;
        var said = new List<string>();
        var on = states.Where(x => x.State == null).Select(x => x.Name).ToList();
        if (on.Count > 0) said.Add($"{string.Join(", ", on)} running.");
        foreach (var g in states.Where(x => x.State != null).GroupBy(x => Short(x.State!)))
        {
            if (g.Key.StartsWith("idle", StringComparison.Ordinal)) continue;   // it has made enough: nothing to say
            string why = g.Key.StartsWith("waiting: ", StringComparison.Ordinal) ? "Waiting for " + g.Key[9..] : Deck.Sentence(g.Key).Replace(": ", ", ");
            said.Add(states.Count == g.Count() ? why + "." : $"{why}: {string.Join(", ", g.Select(x => x.Name))}.");
        }
        return said.Count > 0 ? string.Join(" ", said) : "It has made enough for now.";
    }

    /// <summary>What holds a greenhouse's crop besides the light.</summary>
    static string OnSoil(BuildingSnap b) => b.Soil is { Share: < Deck.BlackSoil } s ? string.Format(Inv, ", on soil at {0:0}%", s.Share * 100) : "";

    /// <summary>What one recipe of a plant waits on, or null while it runs as hard as it wants.</summary>
    internal static string? PartState(BuildingSnap b, PartRunSnap p, IReadOnlyList<CutSnap>? cuts)
    {
        var L = b.Labels;
        // a cut first: the inputs it asked for and did not get (an empty store, or power by band)
        var mine = cuts?.Where(c => c.Part == p.Name && c.GotPerS < c.AskedPerS * 0.999).ToList();
        if (mine is { Count: > 0 })
        {
            var main = mine.FirstOrDefault(c => c.Reason != CutWhy.InputShort) ?? mine[0];
            string res = main.Reason == CutWhy.InputShort ? main.LimitResource ?? main.Resource : main.Resource;
            if (res == "power")
            {
                if (Rests(main)) return Rest(b, main);
                var why = main.Reason == CutWhy.InputShort ? main.Cause : main.Reason == CutWhy.MinLoad ? main.Cause : main.Reason;
                return why == CutWhy.BatteryFloor ? "waiting: power (the battery is low, what is left is kept for life support)" : "waiting: power";
            }
            var cause = main.Reason is CutWhy.InputShort or CutWhy.MinLoad ? main.Cause : main.Reason;
            if (cause == CutWhy.BatteryFloor) return $"waiting: {Res(L, res)} ({Kept(main)})";
            return $"waiting: {Res(L, res)} ({StoreName(L, res)} empty)";
        }
        if (p.Want <= 1e-9 || p.Run < p.Want * 0.999 || p.Want < 0.999)
        {
            string res = p.HeldResource ?? "";
            switch (p.Held)
            {
                case HeldWhy.Off: return "off: switched off by you";
                case HeldWhy.Use: return p.Want <= 1e-9 ? "free: nobody is using it now" : string.Format(Inv, "at {0:0}%: some of its spots are free", p.Run * 100);
                case HeldWhy.Crew when b.Rounds is { } alone:   // a robotics kit: at its own pace there is nothing to say
                    if (alone.SinceH <= alone.SlowH && p.Run >= alone.Best * 0.999) return null;
                    if (alone.SinceH <= alone.SlowH) break;
                    return p.Want <= 1e-9 ? string.Format(Inv, "stopped: nobody has come by for {0:0} hours", Math.Floor(alone.SinceH)) : string.Format(Inv, "at {0:0}%: nobody has come by for {1:0} hours", p.Run * 100, Math.Floor(alone.SinceH));
                case HeldWhy.Tray: return $"waiting: {Res(L, res)} (nothing in its tray)";
                case HeldWhy.Jam: return $"stopped: its {Res(L, res)} tray is full";
                case HeldWhy.Kept: return p.Want <= 1e-9 ? $"waiting: {Res(L, res)} (what is here is for a building site)" : $"working off the {Res(L, res)} as it comes in";
                case HeldWhy.Crew:
                    if (b.OperateComing > 0 && p.Want <= 1e-9) return "waiting: crew on the way";
                    if (b.NoPower && p.Want <= 1e-9) return "resting till there is power for it: its people help elsewhere";
                    return p.Want <= 1e-9 ? $"waiting: crew (nobody is working here)"
                        : string.Format(Inv, "at {0:0}%: {1} of {2} workers here", p.Run * 100, b.Operating, b.OperateSeats);
                case HeldWhy.Full: return p.Want <= 1e-9 ? $"off: {StoreName(L, res)} full" : string.Format(Inv, "at {0:0}%: {1} nearly full", p.Run * 100, StoreName(L, res));
                case HeldWhy.NoStore: return $"off: nowhere to put the {Res(L, res)} (no {StoreName(L, res)})";
                case HeldWhy.Target when res is "waste" or "compost": return p.Want <= 1e-9 ? $"waiting: {Res(L, res)}" : $"working as the {Res(L, res)} comes in";
                case HeldWhy.Target: return p.Want <= 1e-9 ? $"idle: enough {Res(L, res)} for now" : string.Format(Inv, "at {0:0}%: nearly enough {1}", p.Run * 100, Res(L, res));
                case HeldWhy.Waits: return $"waiting: the {Res(L, res)} come first";
                case HeldWhy.Worn: return string.Format(Inv, "at {0:0}%: worn", p.Run * 100);
                case HeldWhy.Dark: return p.Want <= 1e-9 ? "waiting: sun (dark)" : string.Format(Inv, "at {0:0}%: the sun through its glass{1}", p.Run * 100, OnSoil(b));
                case HeldWhy.Sunlit: return p.Want <= 1e-9 ? "off: the sun lights the crop" : string.Format(Inv, "at {0:0}%: filling the sun's gap{1}", p.Run * 100, OnSoil(b));
                case HeldWhy.Soil: return p.Want <= 1e-9 ? "idle: the soil holds all it can use" : string.Format(Inv, "at {0:0}%: held by its soil", p.Run * 100);
                case HeldWhy.Frozen: return b.Pool is { First: true } ? "waiting: its first pool is still melting" : "off: the pool froze";
                case HeldWhy.Sky: return "silent: nothing gets through the sky";
                case HeldWhy.DugOut: return p.Want <= 1e-9 ? $"off: {b.Ground?.Name.ToLowerInvariant() ?? "its ground"} dug out" : string.Format(Inv, "at {0:0}%: the last of the {1}", p.Run * 100, b.Ground?.Name.ToLowerInvariant() ?? "ground");
            }
        }
        return null;
    }

    /// <summary>A recipe's main product at its run: "60 kg/h regolith".</summary>
    static string Makes(IReadOnlyDictionary<string, ResourceLabel> L, PartRunSnap p)
    {
        var o = p.Out.FirstOrDefault(x => !x.Resource.StartsWith("vent_", StringComparison.Ordinal));
        if (o.Resource == null) return string.Format(Inv, "{0} {1:0}%", p.Name, p.Run * 100);
        return string.Format(Inv, "{0} kg/h {1}", Rate(o.PerS * p.Run * 3600), Res(L, o.Resource));
    }

    static string Rate(double kgH) => kgH.ToString(kgH >= 10 ? "0" : kgH >= 1 ? "0.0" : "0.00", Inv);

    /// <summary>The store a resource sits in, as the crew would call it (data/resources.json "store"): "regolith heap", "steel rack".</summary>
    public static string StoreName(IReadOnlyDictionary<string, ResourceLabel> labels, string resource)
        => labels.TryGetValue(resource, out var l) ? l.Store : resource.Replace('_', ' ') + " store";

    static bool IsHeatPart(string part) => part is "Heater (life support)" or "Heater (comfort)" or "Radiator pump";

    /// <summary>A finished home nobody has moved into, still under the temperature that lets a crew in.</summary>
    static bool NewHomeCold(BuildingSnap b) => b is { Work: null, Off: false, Beds: > 0, BedsTaken: 0, Heat: { } v } && v.TempK < v.LifeSupportFloorK - 0.5;

    /// <summary>A finished home warming up for its first crew, with the power to get there: progress, not a problem.</summary>
    public static bool WarmingUp(BuildingSnap b) => NewHomeCold(b) && b.Heat!.WarmInH != null;

    /// <summary>A cold room on its way up: a new home (WarmingUp), or any room whose heater gets all it asks for and that gains by it, or is not yet flat out. In step with Heat's words.</summary>
    public static bool Warms(BuildingSnap b, VolumeSnap v)
    {
        if (v.TempK >= v.ComfortFloorK || NewHomeCold(b)) return WarmingUp(b);
        double got = v.HeaterLsW + v.HeaterComfortW, asked = v.HeaterLsAskW + v.HeaterComfortAskW;
        return got >= asked * 0.999 - 1 && (NetHeatW(v) > 1 || asked < v.HeaterRatedW - 1);
    }

    static double NetHeatW(VolumeSnap v) => v.HeaterLsW + v.HeaterComfortW + v.PipeW + v.MachinesW + v.CrewW - v.WallsW - v.RadiatorW;

    /// <summary>A room's temperature as a why line when it is off its setpoints: "Main Hab 9 °C: heater cut, battery under life support floor",
    /// "Main Hab 31 °C: radiator undersized". Null while it sits between its comfort floor and its cooling line.</summary>
    public static string? Heat(BuildingSnap b, VolumeSnap v, IReadOnlyList<CutSnap>? cuts)
    {
        const double slack = 0.5; // the heater lands on its floor each tick; half a kelvin under it is a real shortfall
        string t = $"{b.Name} {C(v.TempK)}";
        CutSnap? Cut(string part) => cuts?.FirstOrDefault(c => c.Part == part && c.GotPerS < c.AskedPerS * 0.999);
        if (v.TempK < v.ComfortFloorK - slack)
        {
            // what the heaters got against what they asked: a cut heater says so and why, a full one is too small
            string cold = v.TempK < v.LifeSupportFloorK - slack ? "still cold" : "still cool";
            double got = v.HeaterLsW + v.HeaterComfortW, asked = v.HeaterLsAskW + v.HeaterComfortAskW;
            if (NewHomeCold(b))
            {
                // a home nobody has moved into yet: when it is ready, or that it never will be on this much power
                var cut = got < asked * 0.999 - 1 ? Cut("Heater (life support)") ?? Cut("Heater (comfort)") : null;
                string gets = asked < 1 && v.PipeW > 1 ? string.Format(Inv, "{0:0.0} kW from the reactor", v.PipeW / 1000) : string.Format(Inv, "heater gets {0:0.0} of {1:0.0} kW{2}", got / 1000, asked / 1000, cut != null ? ", " + Reason(b.Labels, cut.Reason, cut.Cause, cut.Band, cut.Resource, cut.LimitResource) : "");
                return v.WarmInH is { } h ? string.Format(Inv, "{0}: built and warming up, ready for crew in about {1:0} h ({2})", t, Math.Ceiling(h), gets)
                    : $"{t}: built, but not getting enough power to warm up, {gets}. More power fixes it";
            }
            if (got < asked * 0.999 - 1)
            {
                var c = Cut("Heater (life support)") ?? Cut("Heater (comfort)");
                string why = c != null ? Reason(b.Labels, c.Reason, c.Cause, c.Band, c.Resource, c.LimitResource)
                    : v.HeaterLsW < v.HeaterLsAskW * 0.999 - 1 ? "not enough power" : "not enough power left for homes";
                return string.Format(Inv, "{0}: heater {1:0.0} of {2:0.0} kW, power cut: {3}", t, got / 1000, asked / 1000, why);
            }
            // a heater at full power is "too small" only while the room still loses more than it gains; a cold room that gains is warming up
            double netW = NetHeatW(v);
            if (netW > 1 && v.PipeW > 1) return string.Format(Inv, "{0}: warming up on the reactor's heat, {1:0.0} kW{2}", t, v.PipeW / 1000, got > 1 ? string.Format(Inv, " and {0:0.0} kW from its heater", got / 1000) : "");
            if (netW > 1) return string.Format(Inv, "{0}: warming up, heater at its full {1:0.0} kW and gaining {2:0.0} kW", t, v.HeaterRatedW / 1000, netW / 1000);
            if (asked >= v.HeaterRatedW - 1) return string.Format(Inv, "{0}: heater at its full {1:0.0} kW, {2}: too small for the night", t, v.HeaterRatedW / 1000, cold);
            return $"{t}: warming up";
        }
        if (v.TempK > v.CoolAboveK + slack)
        {
            if (v.RadiatorCapW <= 0) return $"{t}: no radiator to shed its heat";
            if (Cut("Radiator pump") is { } c) return $"{t}: radiator pump cut, {Reason(b.Labels, c.Reason, c.Cause, c.Band, c.Resource, c.LimitResource)}";
            if (v.RadiatorWantW >= v.RadiatorCapW - 1) return string.Format(Inv, "{0}: radiator undersized (sheds {1:0.0} kW at most)", t, v.RadiatorCapW / 1000);
            return $"{t}: cooling down";
        }
        return null;
    }

    /// <summary>Where a worn or broken part's repair stands: "repair under way, 40%", "crew fetching spares", "no spares on the pad".</summary>
    public static string Repair(WearSnap w)
    {
        var j = w.Repair;
        if (j == null) return "no repair posted";
        if (j.Working > 0) return string.Format(Inv, "repair under way, {0:0}%", Math.Floor(j.Done * 100));
        if (j.SparesHereKg < j.SparesNeedKg - 1e-6)
        {
            if (j.Fetching > 0) return "crew fetching spares";
            if (j.PadSparesKg < j.SparesNeedKg - j.SparesHereKg - 1e-6) return string.Format(Inv, "no spares on the pad (a repair takes {0:0} kg)", j.SparesNeedKg);
            return "repair waits for crew";
        }
        return j.Crew > 0 ? "crew on the way with the spares" : "spares here, repair waits for crew";
    }

    public static string Clean(JobSnap j)
        => j.Working > 0 ? string.Format(Inv, "being cleaned, {0:0}%", Math.Floor(j.Done * 100)) : j.Crew > 0 ? "crew on the way to clean it"
            : j.StormHeld ? "cleaning waits: the storm would only dust it again" : "cleaning waits for crew";

    /// <summary>A temperature in Celsius: "21 °C".</summary>
    public static string C(double k) => string.Format(Inv, "{0:0} °C", Math.Round(k - 273.15) + 0.0);   // + 0.0: no "-0"

    /// <summary>What a site (or a building coming down) waits on, or how far it is: "waiting: crew busy", "waiting: power, industry band".</summary>
    public static string Site(BuildingSnap b, ColonySnapshot s)
        => SiteState(b, s.Cuts.Where(c => c.BuildingId == b.Id).ToList(), s);

    /// <summary>A site nobody can walk to (WorkSnap.Ride): the rover on its way there, or why none is.</summary>
    static string FarSite(BuildingSnap b, ColonySnapshot s, string done)
    {
        if (s.Vehicles.FirstOrDefault(v => v.HaulTo == b.Id) is { } on) return $"{Deck.Low(on.Name)} on the job: {on.Status.Replace("field work: ", "", StringComparison.Ordinal)} ({done})";
        var hub = s.Buildings.Where(x => x.Indoor && x.Work == null).MinBy(x => (x.X - b.X) * (x.X - b.X) + (x.Y - b.Y) * (x.Y - b.Y));
        string far = hub != null && Math.Sqrt((hub.X - b.X) * (hub.X - b.X) + (hub.Y - b.Y) * (hub.Y - b.Y)) < 500 ? "a ride away" : "too far to walk";
        bool kit = b.Work!.Down || b.Work.Materials.Where(x => !x.Piped).All(x => x.HaveKg >= x.NeedKg - 0.5);   // all of it lies there: any rover takes the people
        var drivers = s.Vehicles.Where(v => v.HasSeat && (kit || v.CargoCapKg > 0)).ToList();
        if (drivers.Count == 0) return $"waiting: {far}, and no rover with a seat and a trailer to take the kit out ({done})";
        // the work has used what is out there and the base has nothing more of it: say what is short, not how far it is
        var mats = b.Work!.Materials.Where(x => x.NeedKg > 0).ToList();
        var lacking = mats.Where(x => x.NeedKg - x.HaveKg - x.CarriedKg > 1e-6).ToList();
        if (!b.Work.Down && lacking.Count > 0 && lacking.All(x => x.SourceKg < 1e-6) && b.Work.Built >= mats.Min(x => x.HaveKg / x.NeedKg) - 1e-6)
            return $"waiting: short of {string.Join(" and ", lacking.Select(x => string.Format(Inv, "{0} ({1:0} of {2:0} kg there)", x.Word, x.HaveKg, x.NeedKg)))}, none in store to take out ({done})";
        if (drivers.FirstOrDefault(v => v.Waits != null) is { } w) return $"waiting: {far}; {w.Waits} ({done})";
        // a rover that is out on another job comes for them after it; else it waits for the morning
        if (drivers.FirstOrDefault(v => v.ToDarkS > 2 * 3600 && v.Trip != VehicleTrip.None && v.HaulTo != b.Id) is { } busy) return $"waiting: {far}, once the {Deck.Low(busy.Name)} is back ({done})";
        return kit ? $"waiting: {far}, its people drive out by rover in the morning ({done})" : $"waiting: {far}, a driver takes the kit out by rover in the morning ({done})";
    }

    /// <summary>A bigger room whose work is done and that still takes in its air: how much of it is in, and all of it (kg). Null: it is not that far, or it takes none.</summary>
    public static (double Have, double Need)? AirIn(BuildingSnap b)
    {
        if (b.Work is not { Down: false } w || w.Built < 1 - 1e-6) return null;
        double have = 0, need = 0; bool lacks = false;
        foreach (var x in w.Materials)
            if (x.Piped) { have += x.HaveKg; need += x.NeedKg; lacks |= x.HaveKg < x.NeedKg - 1e-6; }
        return lacks ? (have, need) : null;
    }

    static string SiteState(BuildingSnap b, IReadOnlyList<CutSnap>? cuts, ColonySnapshot? s)
    {
        var w = b.Work!;
        string pct = string.Format(Inv, "{0:0}%", Math.Floor(w.Done * 100));
        string done = w.Levelling ? $"levelling, {pct} done" : w.Down ? $"{pct} taken down" : $"{pct} built";   // a building coming down is not "0% built"
        var tools = cuts?.FirstOrDefault(c => c.Part == "Tools" && c.GotPerS < c.AskedPerS * 0.999);
        bool asleep = s != null && s.Crew.Alive > 0 && s.Colonists.Count(c => c.Alive && c.Doing == CrewDoing.Sleeping) * 2 > s.Crew.Alive;
        // its work is done and only its air is missing: that holds it up, whatever goes on outside
        if (AirIn(b) is { } air)
            return string.Format(Inv, "filling with air, {0:0} of {1:0} kg ({2})", Math.Floor(air.Have), air.Need, string.Join(", ", w.Materials.Where(x => x.Piped && x.HaveKg < x.NeedKg - 1e-6)
                .Select(x => string.Format(Inv, "{0:0} kg {1} still to come", Math.Ceiling(x.NeedKg - x.HaveKg), x.Resource == "n2_bottled" ? "buffer gas" : "oxygen"))));
        if (w.Crew > 0)
        {
            if (tools != null) return $"waiting: power ({done})";
            string slow = !b.Indoor && s?.Storms.Min(x => (double?)x.WorkPace) is < 0.95 ? ", slower in the dust storm" : "";
            if (w.Levelling) return $"levelling its ground, {pct} done{slow}";
            if (w.OnFoot != 0) slow += Deck.WhyOnFoot(w.OnFoot);
            return w.Down ? $"being taken down, {pct}{slow}" : $"being built, {pct}{slow}";
        }
        if (s?.Flare is { Active: true } && !b.Indoor) return $"waiting: nobody goes outside in the solar flare ({done})";
        if (w.Ride && s != null) return s.Storms.Any(x => x.OutsideHold) ? $"waiting: nobody drives out in the dust storm ({done})" : FarSite(b, s, done);
        if (b.Staff == 0) return $"waiting: you sent nobody to build it ({done})";
        if (w.Down && w.Done >= 1 && s?.Vehicles.FirstOrDefault(v => v.HomePad == b.Id) is { } its) return $"waiting for its {Deck.Low(its.Name)} to come home: it goes back in the crate";
        // the material furthest behind is the wall: the work goes only as far as it lets it
        MaterialSnap? wall = null;
        foreach (var mt in w.Materials)
            if (mt.NeedKg > 0 && !mt.Piped && (wall == null || mt.HaveKg / mt.NeedKg < wall.HaveKg / wall.NeedKg)) wall = mt;
        bool kitWall = !w.Down && !w.Levelling && wall != null && w.Built >= wall.HaveKg / wall.NeedKg - (w.Builders > 0 || wall.HaveKg >= wall.NeedKg - 1e-6 ? 1e-6 : 0.2);   // nobody walks over for less than a fifth of the work (site_chunk_share): it waits for the stuff, not for people

        if (kitWall)
        {
            string what = wall!.Word;
            // the work goes only as far as the kit here lets it: say both, so 1400 of 2500 kg is not read as the progress
            string here = string.Format(Inv, "{0:0} of {1:0} kg here, {2} built", wall.HaveKg, wall.NeedKg, pct);
            var cut = cuts?.FirstOrDefault(c => c.Part == (wall.IsKit ? "Kit" : wall.Name) && c.GotPerS < c.AskedPerS * 0.999);
            if (cut != null) return $"waiting: {what} ({here})";
            if (wall.Haulers + wall.Waiting > 0 || wall.CarriedKg > 0) return $"crew carrying the {what} ({here})";
            if (!wall.HasSource) return $"waiting: {what} (no {StoreName(b.Labels, wall.Resource)} at this site; {here})";
            if (wall.KitClaimed) return $"waiting: {what} (the one on the pad goes to a site before it in the queue; {here})";
            if (wall.SourceKg < 1e-6) return wall.IsKit ? $"waiting: {what} (none on the pad; {here})" : $"waiting: {what} ({StoreName(b.Labels, wall.Resource)} empty{NothingToMakeItOf(s, b.Labels, wall.Resource)}; {here})";
            if (wall.SourceKg < wall.LoadKg - 1e-6)
                return string.Format(Inv, "waiting: {0} ({1:0} kg in the {2}, a load is {3:0} kg{5}; {4})", what, wall.SourceKg, StoreName(b.Labels, wall.Resource), wall.LoadKg, here, NothingToMakeItOf(s, b.Labels, wall.Resource));
        }
        else if (w.Builders > 0) return $"crew on the way ({done})";
        if (asleep) return $"waiting: crew asleep ({done})";
        if (!b.Indoor && s != null && s.Colonists.Any(c => c.Alive && !c.Child) && s.Colonists.Where(c => c.Alive && !c.Child && !c.Sick).All(Deck.HoursUp)) return $"waiting: somebody rested (all worn out; {done})";
        return $"waiting: crew busy ({done})";
    }

    /// <summary>What a site waits for is made here, but its maker has nothing to make it of: ", no polymer to make it of". Panels stand still for the plastic in them, not for a bench. "": that is not it.</summary>
    static string NothingToMakeItOf(ColonySnapshot? s, IReadOnlyDictionary<string, ResourceLabel> labels, string res)
    {
        if (s == null) return "";
        foreach (var maker in s.Buildings)
            if (maker.Work == null)
                foreach (var p in maker.Parts)
                    if (p.Out.Any(o => o.Resource == res))
                        foreach (var (input, perS) in p.In)
                            if (input != "power" && labels.ContainsKey(input) && s.Stores.Any(x => x.Resource == input) && s.Stores.Where(x => x.Resource == input).Sum(x => x.Level) < perS * StarvedS) return $", no {Res(labels, input)} to make it of";
        return "";
    }

    /// <summary>Why a hatch cannot take the room in the player's hand.</summary>
    public static string BoxedIn(IReadOnlyList<Footprint> shut, string kind, GameData data)
    {
        if (shut.Count == 0) return "";
        // the one that needs its wall comes first: goods are handed into a machine room from outside
        var worst = shut.FirstOrDefault(f => data.Buildings[f.Kind].Family == "industry") is { Kind: not null } shop ? shop : shut[0];
        string who = worst.Id.Length == 0 ? "this room" : "the " + Deck.Low(data.Buildings[worst.Kind].Name);
        string more = shut.Count > 1 ? $" (and {shut.Count - 1} more)" : "";
        return data.Buildings[worst.Kind].Family == "industry" ? $"boxes in {who}{more}: no wall left to the outside, so its goods come in through the airlock"
            : $"boxes in {who}{more}: no wall left to the outside";
    }

    /// <summary>Why a hatch cannot take the room in hand.</summary>
    public static string ShutHatch(PlaceCheck c, GameData data)
    {
        string name = c.BlockerKind != null && data.Buildings.TryGetValue(c.BlockerKind, out var d) ? d.Name : "something";
        return "not on this hatch: " + (c.Problem switch
        {
            PlaceProblem.Overlap => $"the {Deck.Low(name)} is in the way",
            PlaceProblem.Clearance => string.Format(Inv, "it would stand too close to the {0} (needs {1:0.#} m)", Deck.Low(name), c.NeedM),
            PlaceProblem.NoDoor => c.GapM < 0.05 ? $"its wall would stand flat against the {Deck.Low(name)} with no door between them" : $"it would leave a crack beside the {Deck.Low(name)} that nobody fits through",
            PlaceProblem.LockDoor => string.Format(Inv, "it would stand before an airlock's outer door ({0:0} m there stay clear)", c.NeedM),
            _ => Placement(c, data),
        });
    }

    /// <summary>The placement rule's answer as words: "too close to Wind turbine: move it 3 m off (needs 12 m)".</summary>
    public static string Placement(PlaceCheck c, GameData data, string? holes = null)
    {
        string name = c.BlockerKind != null && data.Buildings.TryGetValue(c.BlockerKind, out var d) ? d.Name : c.BlockerKind ?? "something";
        return c.Problem switch
        {
            PlaceProblem.None => c.Level.WorkS > 0 ? $"fits here once the ground is levelled: {Levelling(c.Level)}" : "fits here",
            PlaceProblem.Overlap => $"on top of {name}",
            PlaceProblem.Clearance => string.Format(Inv, "too close to {0}: move it {2:0.#} m off (needs {1:0.#} m)", name, c.NeedM, Math.Max(0.5, Math.Ceiling((c.NeedM - Math.Max(0, c.GapM)) * 2) / 2)),
            PlaceProblem.Yard => string.Format(Inv, "its open end faces {0}: vehicles need {1:0} m clear there to drive out. Turn it (R) or move it", name, c.NeedM),
            PlaceProblem.InYard => string.Format(Inv, "in the way of {0}: vehicles need {1:0} m clear at its open end", name, c.NeedM),
            PlaceProblem.NoDoor => c.GapM < 0.05 ? $"flat against {name} with no door between them: slide it along, or turn it" : string.Format(Inv, "a crack beside {0} that nobody fits through: up against it, or {1:0.#} m off", name, c.NeedM),
            PlaceProblem.LockDoor => string.Format(Inv, "in front of an airlock's outer door: {0:0} m there stay clear", c.NeedM),
            PlaceProblem.Terrain => c.BlockerKind ?? "on rough ground",
            PlaceProblem.TooFar => string.Format(Inv, "must stand within {0:0.#} m of a {1}", c.NeedM, name.ToLowerInvariant()),
            PlaceProblem.NotOver => c.BlockerId != null ? "it is being upgraded already" : $"goes on top of a {(c.BlockerKind is { } uk && data.Buildings.TryGetValue(uk, out var ud) ? ud.Name : "building")}: point at one that stands",
            PlaceProblem.MustDock => "must join the base: move it next to a free hatch and it snaps on",
            PlaceProblem.NoGround when holes is { Length: > 0 } => holes + " so far. At all of them this can stand on the ice",
            PlaceProblem.NoGround => "no ice found yet: a rover surveys for it, then somebody drills an ice core and the lab looks at it. After that this can stand on it",
            PlaceProblem.OffGround => $"must stand on {(c.BlockerKind != null && data.Ground.TryGetValue(c.BlockerKind, out var g) ? Deck.Low(g.Name) : "its ground")}: move it inside the marked patch",
            _ => "not a building this game has",
        };
    }

    /// <summary>What a digger gives where the ghost stands, from the data: the whole rate on black sand, half of it on ordinary dirt. Poor: the player knows of black sand
    /// and this is not it. "" for every other building.</summary>
    public static (string Words, bool Poor) Dirt(BuildingDef def, double x, double y, double rot, ColonySnapshot s, GameData data)
    {
        if (def.RichOn is not { } rich || def.Parts.FirstOrDefault(p => p.Get("rich_iron_sand_kg_h", 0) > 0) is not { } part) return ("", false);
        double best = part.Get("rich_iron_sand_kg_h", 0), plain = part.Out.Where(o => o.Resource == "iron_sand").Sum(o => o.PerSecond) * 3600;
        string name = Deck.Low(data.Ground.TryGetValue(rich, out var g) ? g.Name : rich);
        if (Data.Placement.Under(def, rich, x, y, rot, s.Ground) >= 0) return (string.Format(Inv, "On {0}: {1:0.0} kg of iron sand an hour", name, best), false);
        bool known = s.Ground.Any(p => p.Kind == rich);
        string share = Math.Abs(plain / best - 0.5) < 0.02 ? "half of what" : string.Format(Inv, "{0:0}% of what", plain / best * 100);
        return (string.Format(Inv, "Ordinary dirt: {0:0.0} kg of iron sand an hour, {1} {2} gives", plain, share, name), known);
    }

    /// <summary>What a building out in the field asks of the crew before it is placed: how far it is, who can get there and how (rules.ride_beyond_m),
    /// and what it still wants beside it. Empty for a spot on the base.</summary>
    public static string FarPlace(BuildingDef def, double x, double y, PlaceCheck c, ColonySnapshot s, GameData data)
    {
        if (c.Ok && !def.OwnGrid && c.Field == null && data.Carry is { RideFromM: > 0 } cr && s.Vehicles.FirstOrDefault(v => v.HasSeat && v.CargoCapKg > 0) is { } big
            && s.Buildings.FirstOrDefault(b => b.Kind.StartsWith("base_t", StringComparison.Ordinal)) is { } main && Math.Sqrt((main.X - x) * (main.X - x) + (main.Y - y) * (main.Y - y)) is var away && away > cr.RideFromM)
            return string.Format(Inv, "{0:0} m out: the {1} takes the kit and its builders", away, Deck.Low(big.Name));
        if (!c.Ok || !def.OwnGrid && c.Field == null || data.VehicleRules is not { } vr) return "";
        var home = s.Buildings.Where(b => b.Indoor).OrderBy(b => (b.X - x) * (b.X - x) + (b.Y - y) * (b.Y - y)).FirstOrDefault();
        if (home == null) return "";
        double d = Math.Sqrt((home.X - x) * (home.X - x) + (home.Y - y) * (home.Y - y));
        var words = new List<string>();
        if (d <= vr.Need("ride_beyond_m")) words.Add(string.Format(Inv, "{0:0} m out: the crew walk there", d));
        else if (s.Vehicles.FirstOrDefault(v => v.HasSeat && v.CargoCapKg > 0) is { } v)
            words.Add(string.Format(Inv, "{0:0.0} km out, too far to walk: a driver takes it out on the {1}, home before dark", d / 1000, Deck.Low(v.Name)));
        else words.Add(string.Format(Inv, "{0:0.0} km out, too far to walk, and no rover here has a trailer: nobody can build it", d / 1000));
        if (def.PipesHome && s.Buildings.FirstOrDefault(b => b.Indoor) != null)
            words.Add(string.Format(Inv, "{0:0.0} km of pipe takes {1:0.0} t of steel, and {2:0.0} kW while it carries water", d / 1000, def.Cost.PerKm.GetValueOrDefault("steel") * d / 1e6, def.Parts.Sum(p => p.Get("power_kw_per_km", 0)) * d / 1000));
        if (c.Field is { } f && s.Buildings.FirstOrDefault(b => b.Id == f) is { } host) words.Add($"feeds the {Deck.Low(host.Name)}");
        else if (def.PowerReachM > 0) words.Add(string.Format(Inv, "no power of its own: put panels, a battery or a reactor within {0:0} m of it", def.PowerReachM));
        return string.Join("; ", words);
    }

    /// <summary>What levelling a spot takes: "12 m³ to move, 2 rocks to clear, 5 crew-hours".</summary>
    public static string Levelling(LevelWork l)
    {
        var parts = new List<string>();
        if (l.SoilM3 > 0) parts.Add(string.Format(Inv, l.SoilM3 < 10 ? "{0:0.0} m³ to move" : "{0:0} m³ to move", l.SoilM3));
        if (l.Rocks > 0) parts.Add(l.Rocks == 1 ? "1 rock to clear" : $"{l.Rocks} rocks to clear");
        parts.Add(string.Format(Inv, l.WorkS < 36000 ? "{0:0.0} more crew-hours" : "{0:0} more crew-hours", l.WorkS / 3600));
        return string.Join(", ", parts);
    }

    /// <summary>An ordinary rest at the battery's step: a band that may wait (not the homes, not life support) leaves what is stored to those that may not.</summary>
    public static bool Rests(CutSnap c) => !double.IsNaN(c.StepAt) && c.Band is not ("life_support" or "homes");

    /// <summary>Every cut on it is such a rest, or what that rest does to its other inputs.</summary>
    public static bool RestsAll(IReadOnlyList<CutSnap>? cuts) => cuts is { Count: > 0 } && cuts.All(c => c.Spare || Rests(c)) && cuts.Any(Rests);

    /// <summary>The share of its power a machine at its step still works with, on what the sun, the wind and the reactors have over; 0 when it stands still (a trickle too small to start it is nothing).</summary>
    public static double RestShare(BuildingSnap b, IEnumerable<CutSnap> cuts)
    {
        double got = 0, asked = 0;
        foreach (var c in cuts)
            if (c.Resource == "power" && Rests(c)) { asked += c.AskedPerS; if (b.Parts.FirstOrDefault(p => p.Name == c.Part) is not { Run: <= 1e-9 }) got += c.GotPerS; }
        return asked > 0 ? got / asked : 0;
    }

    /// <summary>"Resting" for one that stands still, "Slow, 36%" for one that goes on with less. One with another machine still running is slow too.</summary>
    public static string RestWord(BuildingSnap b, IEnumerable<CutSnap> cuts) => RestShare(b, cuts) is >= 0.005 and var share ? string.Format(Inv, "Slow, {0:0}%", share * 100) : Makes(b) ? "Slow" : "Resting";

    /// <summary>"resting, battery under 75%"; just over the step it says how far it has to go; still running, "slow, 36%: saving the battery (under 75%)"; by day, with little in it: "resting: the battery charges first, to 45%".</summary>
    public static string Rest(BuildingSnap b, CutSnap c)
    {
        if (!double.IsNaN(c.ChargesTo))
        {
            string first = string.Format(Inv, "the battery charges first, to {0:0}%", c.ChargesTo * 100);
            return RestShare(b, new[] { c }) is >= 0.005 and var some ? string.Format(Inv, "slow, {0:0}%: {1}", some * 100, first) : "resting: " + first;
        }
        if (c.StepAt >= 1) return RestShare(b, new[] { c }) is >= 0.005 and var sun ? string.Format(Inv, "slow, {0:0}%: the power switch is on Saving", sun * 100) : "resting: the power switch is on Saving";
        bool back = !double.IsNaN(c.BackAt);   // the battery is over the step again, but not far enough yet
        string pct = string.Format(Inv, "{0:0}%", (back ? c.BackAt : c.StepAt) * 100);
        return RestShare(b, new[] { c }) is >= 0.005 and var share ? string.Format(Inv, "slow, {0:0}%: saving the battery ({1})", share * 100, back ? "until it is at " + pct : "under " + pct)
            : back ? $"resting until the battery is at {pct}" : $"resting, battery under {pct}";
    }

    /// <summary>What stays in the stores for the people here: "400 kg stay for the crew".</summary>
    static string Kept(CutSnap c) => c.KeptKg > 0 ? string.Format(Inv, "{0:#,0} kg stay for the crew", c.KeptKg) : "what is left is kept for life support";

    static string Reason(IReadOnlyDictionary<string, ResourceLabel> L, CutWhy reason, CutWhy cause, string band, string resource, string? limit) => reason switch
    {
        CutWhy.BatteryFloor => resource == "power" ? "the battery is low, what is left is kept for life support" : $"the {Res(L, resource)} left is kept for life support",
        CutWhy.Short => $"not enough {Res(L, resource)}",
        CutWhy.StoreRate => "battery can't discharge any faster",
        CutWhy.MinLoad => $"{Reason(L, cause, CutWhy.None, band, resource, null)} (too little to start it)",
        CutWhy.InputShort => $"short of {Res(L, limit ?? resource)}" + (cause is CutWhy.None or CutWhy.InputShort ? "" : $" ({Reason(L, cause, CutWhy.None, band, limit ?? resource, null)})"),
        _ => "cut",
    };

    /// <summary>A band as the player reads it (data/spine.json band_names): "High".</summary>
    internal static string Band(ColonySnapshot s, string band) => Array.IndexOf(s.Bands, band) is >= 0 and var i ? s.BandNames[i] : band.Replace('_', ' ');

    /// <summary>A resource mid-sentence (data/resources.json "name", first letter lowered): "clean water", "cabin O2", "buffer gas".</summary>
    /// <summary>So much of it: "60 kg steel", or by the piece for what comes in pieces: "2 robotics kits".</summary>
    public static string Amount(IReadOnlyDictionary<string, ResourceLabel> labels, string resource, double kg)
        => labels.TryGetValue(resource, out var l) && l.PieceKg > 0 ? Pieces(l, kg) : string.Format(Inv, "{0:0} kg {1}", kg, Res(labels, resource));
    static string Pieces(ResourceLabel l, double kg) => Math.Floor(kg / l.PieceKg + 1e-6) is var n && n == 1 ? "1 " + l.Word : string.Format(Inv, "{0:0} {1}", n, l.Pieces);

    public static string Res(IReadOnlyDictionary<string, ResourceLabel> labels, string resource)
        => labels.TryGetValue(resource, out var l) ? l.Word : resource.Replace('_', ' ');
}

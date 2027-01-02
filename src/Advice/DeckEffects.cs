using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>One thing an upgrade changes, as a line of numbers (Ivo, 2027-01-01: "I wish i would see some +- numbers on hover instead of long text"). Sign: a sign of the console, or
/// "items/NAME" for a good's picture. Delta: by how much, with its unit; Name: of what, three words at most; Was and Is: the amount at this building without it and with it, or empty.</summary>
public sealed record EffectRow(string Sign, string Delta, string Name, string Was, string Is, bool Better, string Tip);

/// <summary>Everything in here comes from the building as it stands and from what upgrades.json changes about it; no amount is written down here.</summary>
public static partial class Deck
{
    static string Num(double v) => Math.Abs(v).ToString(Math.Abs(v) >= 100 ? "0" : Math.Abs(v) >= 10 ? "0.#" : "0.##", Inv);

    /// <summary>"+1.4 kW" from what it was and what it is, and both of them.</summary>
    static EffectRow Row(string sign, string name, double was, double now, string unit, bool moreIsBetter, string tip)
    {
        string u = unit.Length == 0 ? "" : unit == "%" ? "%" : " " + unit;
        if (unit == "%") (was, now) = (Math.Round(was, 1), Math.Round(now, 1));
        return new EffectRow(sign, (now < was ? "−" : "+") + Num(now - was) + u, name, Num(was), Num(now) + u, now > was == moreIsBetter, tip);
    }

    /// <summary>What an upgrade does to this building, what is better first. On it already: what it does now.</summary>
    public static IReadOnlyList<EffectRow> Effects(ColonySnapshot s, GameData data, BuildingSnap b, UpgradeDef u)
    {
        bool on = (u.Global ? s.Upgrades : b.Fits).Contains(u.Id);
        var rest = b.Fits.Concat(s.Upgrades.Where(x => data.Upgrades[x].Fits.Contains(b.Kind))).Where(x => x != u.Id && data.Upgrades.ContainsKey(x)).Distinct().Select(x => data.Upgrades[x]).ToList();
        var without = Upgrading.Apply(data.Buildings[b.Kind], rest);
        // one that shares its place (an arm where a robot stands) comes off for it, so this one is never counted on top of that
        var with = Upgrading.Apply(data.Buildings[b.Kind], rest.Where(x => u.Group == null || x.Group != u.Group).Append(u));
        var rows = new List<EffectRow>();
        // what is measured at the building now is its amount with the upgrade on, or without it
        (double Was, double Is) By(double now, double times) => on ? (now / times, now) : (now, now * times);
        foreach (var c in u.Gives.Concat(u.Costs))
        {
            if (c.Says.Contains('{') || c.Part.Length == 0 && c.Put == null && c.Shows == null) continue;   // below
            if (c.Put is { } put)
            {
                if (put.Type == PartType.WorkSeat) rows.Add(Row("people", "worker needed", 0, put.Get("seats", 1), "", false, c.Says));
                else if (put.In.Where(x => x.Resource == "power").Sum(x => x.PerSecond) / 1000 is > 0 and var kw)
                {
                    double now = MachineKw(b, null, out _);
                    rows.Add(Row("power", "power", on ? now : now, now + kw, "kW", false, c.Says));
                }
                continue;
            }
            if (c.Shows is { } f) { var (w, n) = By(MachineKw(b, "Fill lights", out _), f); if (n > 0) rows.Add(Row("power", "lamp power", w, n, "kW", false, "While the lamps are on")); continue; }
            if (c.Shift is { } sh)
            {
                double Clean(BuildingDef d) => d.Parts.Where(c.Meets).SelectMany(p => p.Out).Where(x => x.Resource == sh.To).Sum(x => x.PerSecond) * s.SolS;
                rows.Add(Row("items/" + data.Resources[sh.To].Picture, Why.Res(s.Labels, sh.To), Clean(without), Clean(with), "kg a sol", true, "With the machine running all sol: " + c.Words));
                continue;
            }
            foreach (var (key, times) in c.Times.Select(t => (t.Key, t.Value)).Concat(c.Add.Select(a => (a.Key, 1.0))))
            {
                if (key == "power")
                {
                    double now = MachineKw(b, c.Of.Count > 0 ? c.Of[0] : null, out bool many);
                    if (now > 0) { var (w, n) = By(now, times); rows.Add(Row("power", many ? "power at most" : "power", w, n, "kW", false, many ? "The machine in here that draws most; the others change by as much of theirs" : "While it runs")); }
                    continue;
                }
                if (key == "flow")
                {
                    var made = Machines(b).SelectMany(p => p.Out.Where(o => !o.Resource.StartsWith("vent", StringComparison.Ordinal) && data.Resources.ContainsKey(o.Resource)).Take(1)).GroupBy(o => o.Resource).Select(g => (Res: g.Key, KgH: g.Max(o => o.PerS) * 3600)).ToList();
                    if (made.Count == 0) continue;
                    var (w, n) = By(made[0].KgH, times);
                    string others = made.Count < 2 ? "" : ". The same for all it makes: " + string.Join(", ", made.Skip(1).Select(m => { var (a, z) = By(m.KgH, times); return $"{Why.Res(s.Labels, m.Res)} {Num(a)} > {Num(z)}"; }));
                    rows.Add(Row("items/" + data.Resources[made[0].Res].Picture, Why.Res(s.Labels, made[0].Res), w, n, "kg/h", true, "With everybody it needs at work" + others));
                    continue;
                }
                if (key == "wall_u")
                {
                    double lost = s.Volumes.Where(v => v.BuildingId == b.Id).Sum(v => v.WallsW) / 1000;
                    if (lost > 0.01) { var (w, n) = By(lost, times); rows.Add(Row("heat", "heat lost", w, n, "kW", false, "Through the walls, as cold as it is outside now")); }
                    continue;
                }
                double Of(BuildingDef d) => c.Part == "special" ? d.Special!.Num.GetValueOrDefault(key) : Least(d.Parts.Where(c.Meets).Where(p => p.Num.ContainsKey(key)).Select(p => p.Num[key]), key);
                double was = Of(without), now2 = Of(with);
                switch (key)
                {
                    case "life_run_h": rows.Add(Row("clock", "between repairs", was, now2, "h", true, "Hours it runs till it wants its parts")); break;
                    case "repair_h": rows.Add(Row("wrench", "every repair", was, now2, "h", false, "Work in one repair")); break;
                    case "spares_kg": rows.Add(Row("items/" + data.Resources["spares"].Picture, "every repair", was, now2, "kg", false, "Spares in one repair")); break;
                    case "seats": rows.Add(c.Part == "place" ? Row("habitat", "bunks", was, now2, "", true, "People who can sleep in here") : Row("people", "workers needed", was, now2, "", false, "To run it flat out")); break;
                    case "room_m3":
                    {
                        double air = data.Buildings[b.Kind].AirM3;
                        double sum(BuildingDef d) => d.Parts.Where(p => p.Type == PartType.Place).Sum(p => p.Get("room_m3", 0));
                        rows.Add(Row("habitat", "room to live", air + sum(without), air + sum(with), "m³", true, "For everybody who sleeps in here")); break;
                    }
                    case "power_kw": rows.Add(Row("power", "cabin power", was, now2, "kW", false, "Lamps and small things at the bunks")); break;
                    case "ppfd_umol": rows.Add(Row("sky_sun", "lamp light", was, now2, "", true, "µmol on every m² of the crop, each second")); break;
                    case "rated_kw":
                        was = Math.Min(was, MostKw(without)); now2 = Math.Min(now2, MostKw(with));
                        rows.Add(Row("power", "day and night", was, now2, "kW", true, c.Words)); break;
                    case "radiator_m2": rows.Add(Row("heat", "radiator", was, now2, "m²", true, "It has to get rid of that much more heat")); break;
                    case "dust_loss_per_sol": rows.Add(Row("sky_haze", "lost to dust", was * 100, now2 * 100, "% a sol", false, "Of what every panel makes, until somebody wipes it")); break;
                    case "cycle_min": rows.Add(Row("clock", "in the lock", was, now2, "min", false, "Every time somebody goes out or comes in")); break;
                    default: rows.Add(Row("gear", key.Replace('_', ' '), was, now2, "", u.Gives.Contains(c), c.Words)); break;
                }
            }
        }
        if (u.Covers != null && s.Covers.TryGetValue(u.Id + "/" + b.Kind, out var v2))
        {
            rows.Add(Row("sky_flare", "flare gets in", v2.FlareNow * 100, v2.FlareThen * 100, "%", false, "The share of a solar flare that comes through the walls"));
            double lost = s.Volumes.Where(v => v.BuildingId == b.Id).Sum(v => v.WallsW) / 1000;
            if (lost > 0.01 && v2.HeatKept < 1) { var (w, n) = By(lost, 1 - v2.HeatKept); rows.Add(Row("heat", "heat lost", w, n, "kW", false, "Through the walls, as cold as it is outside now")); }
            if (Math.Abs(v2.DoseThen - v2.DoseNow) >= 0.5) rows.Add(Row("sky_sun", "cosmic rays", v2.DoseNow, v2.DoseThen, "mSv/y", false, "Soil this thin does not stop them: they knock loose more in it"));
        }
        if (u.Rounds is { } r)
        {
            double seats = without.Parts.Where(p => p.Type == PartType.WorkSeat && p.Serves == "operate").Sum(p => p.Get("seats", 0));
            rows.Add(Row("people", "workers needed", seats, 0, "", false, "It runs alone, day and night"));
            rows.Add(Row("gauge", "speed", 100, r.Speed * 100, "%", true, "Of what it does with somebody at it"));
            rows.Add(new EffectRow("clock", $"{Num(r.VisitMin)} min", $"every {Num(r.EveryH)} h", "", "", false, $"Somebody drops by. After {Num(r.SlowH)} h without a visit it slows down, after {Num(r.StopH)} h it stops"));
        }
        foreach (var (key, x) in u.People)
        {
            if (x == 0) continue;
            double O(string k) => data.Carry.Out(k);
            switch (key)
            {
                case "sleep": { double night = (O("sleep_gives") + O("sleep_bed") + O("sleep_wash")) * 100; rows.Add(Row("tired", "rest a night", night, night + x * 100, "%", true, "Tiredness a night takes off, in a bunk of their own and after a wash")); break; }
                case "meal": rows.Add(new EffectRow("tired", $"−{Num(x * 100)}%", "tired, a meal", "", "", true, "Every meal at it takes that off their tiredness")); break;
                case "wash": rows.Add(new EffectRow("tired", $"−{Num(x * 100)}%", "tired, a wash", "", "", true, "Every wash takes that off their tiredness")); break;
                case "play": rows.Add(new EffectRow("tired", $"−{Num(x * 100)}%", "tired, an evening", "", "", true, "An evening in here with somebody else takes that off their tiredness")); break;
                case "tire": rows.Add(Row("tired", "tired, hour outside", O("tire_per_h") * 100, O("tire_per_h") * x * 100, "%", false, "What an hour in the suit tires them")); break;
                case "suit_water": rows.Add(Row("water", "suit, an hour", O("suit_water_kg_h"), O("suit_water_kg_h") * x, "kg", false, "Water a suit boils off to keep them cool")); break;
                case "mood": rows.Add(new EffectRow("mood", $"+{Num(x * 100)}%", "mood", "", "", true, "Of everybody it is there for")); break;
            }
        }
        if (u.Stops && !on)
        {
            var (_, ramp, cover, heat, kwh) = StopNow(s, data, b, u);
            double has = s.BatteryFrac * s.BatteryCapacityJ / 3.6e6;
            if (ramp > 0) rows.Add(new EffectRow("clock", $"{Num(ramp)} h", "back to full", "", "", false, "After the work it starts from cold and climbs back to full power"));
            rows.Add(new EffectRow("battery", $"−{kwh:0} kWh", "while it is off", $"{has:0}", $"{Math.Max(0, has - kwh):0} kWh", false,
                string.Format(Inv, "What is missing in those {0:0} hours{1}. The battery holds {2:0} kWh now; whatever the sun and the wind give helps", cover, heat >= 1 ? string.Format(Inv, ", {0:0} of it to warm the rooms", heat) : "", has)));
        }
        return rows.Where(x => x.Was != x.Is || x.Was.Length == 0).OrderByDescending(x => x.Better).ToList();

        static double MostKw(BuildingDef d) => d.Parts.Where(p => p.Type == PartType.Generator).Select(p => p.Get("most_kw", double.PositiveInfinity)).DefaultIfEmpty(double.PositiveInfinity).Min();
        // several parts of a kind: the one that wears out first, else the largest
        static double Least(IEnumerable<double> all, string key) => key == "life_run_h" ? all.DefaultIfEmpty(0).Min() : all.DefaultIfEmpty(0).Max();
    }

    /// <summary>What does the work in here: what people run, else every machine that makes something (no valve, and nothing that only lets go of what is too much).</summary>
    static IEnumerable<PartRunSnap> Machines(BuildingSnap b) => b.Parts.Any(p => p.Operated) ? b.Parts.Where(p => p.Operated)
        : b.Parts.Where(p => p.In.Any(x => x.Resource == "power" && x.PerS > 0) && p.Out.Any(o => !o.Resource.StartsWith("vent", StringComparison.Ordinal)));

    /// <summary>What a machine of this building draws at full run (kW): the named one, or the one people run that draws most.</summary>
    static double MachineKw(BuildingSnap b, string? name, out bool many)
    {
        var run = (name != null ? b.Parts.Where(p => p.Name == name) : Machines(b)).Select(p => p.In.Where(x => x.Resource == "power").Sum(x => x.PerS) / 1000).Where(x => x > 0).ToList();
        many = run.Count > 1;
        return run.DefaultIfEmpty(0).Max();
    }

    /// <summary>And what the next tier brings.</summary>
    static IReadOnlyList<EffectRow> NextEffects(GameData data, BuildingDef now, BuildingDef to)
    {
        static double Bunks(BuildingDef d) => d.Parts.Where(p => p.Serves == "sleep").Sum(p => p.Get("seats", 0));
        var rows = new List<EffectRow>();
        if (Math.Abs(Bunks(to) - Bunks(now)) > 0.5) rows.Add(Row("people", "bunks", Bunks(now), Bunks(to), "", true, "People who can sleep in here"));
        if (Math.Abs(to.AirM3 - now.AirM3) > 0.5) rows.Add(Row("habitat", "room to live", now.AirM3, to.AirM3, "m³", true, "For everybody who sleeps in here"));
        static double Kwh(BuildingDef d) => d.Parts.Where(p => p.Type == PartType.Store && p.Resource == "power").Sum(p => p.Get("capacity_kwh", 0));
        if (Math.Abs(Kwh(to) - Kwh(now)) > 0.5) rows.Add(Row("battery", "it holds", Kwh(now), Kwh(to), "kWh", true, "When it is full"));
        if (to.Slots != now.Slots) rows.Add(Row("gear", "upgrade slots", now.Slots, to.Slots, "", true, "For what is fitted to it"));
        return rows;
    }
}

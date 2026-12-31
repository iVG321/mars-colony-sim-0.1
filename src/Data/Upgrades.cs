using System.Globalization;
using System.Text.Json;

namespace MarsColony.Data;

/// <summary>
/// One thing an upgrade changes about a building (data/upgrades.json, a line of "gives" or "costs"): which part (Type and Of, or the header's
/// special), and what happens to its numbers. Times multiplies a number by its key ("flow": everything a converter takes and makes but power;
/// "power": what it draws). Add adds to one. Shift sends a share of one output to another (brine to clean water). Put is a part the
/// building did not have. Shows is a number to say and nothing more (the other half of a change that is written once). Says: the words after the number.
/// </summary>
public sealed record UpgradeChange(string Part, IReadOnlyList<string> Of, IReadOnlyDictionary<string, double> Times, IReadOnlyDictionary<string, double> Add,
    (string From, string To, double Share)? Shift, PartDef? Put, double? Shows, string Says)
{
    /// <summary>The line the player reads, its number taken from what it does: "+40% steel an hour", "−1 worker", "60% of the brine back".</summary>
    public string Words
    {
        get
        {
            if (Says.Contains('{')) return Says;   // its numbers are worked out for the building it is read at (Deck.CoverWords)
            string n = Shift is { } sh ? Pct(sh.Share) : Times.Count > 0 ? Factor(Times.Values.First()) : Shows is { } f ? Factor(f) : Add.Count > 0 ? Signed(Add.Values.First()) : "";
            return n.Length > 0 ? n + " " + Says : Says;
        }
    }

    static string Pct(double x) => (x * 100).ToString("0", CultureInfo.InvariantCulture) + "%";
    static string Signed(double x) => (x < 0 ? "−" : "+") + Math.Abs(x).ToString("0.#", CultureInfo.InvariantCulture);
    static string Factor(double f) => f >= 2 ? "×" + f.ToString("0.#", CultureInfo.InvariantCulture) : (f < 1 ? "−" : "+") + Pct(Math.Abs(f - 1));

    public bool Meets(PartDef p) => p.Type.ToString().Equals(Part.Replace("_", ""), StringComparison.OrdinalIgnoreCase)
        && (Of.Count == 0 || p.Name != null && Of.Contains(p.Name) || p.Serves != null && Of.Contains(p.Serves) || p.OfAll.Any(Of.Contains) || p.Law != null && Of.Contains(p.Law));
}

/// <summary>
/// An upgrade (data/upgrades.json): Mars-made parts the crew carry over and fit to a standing building. One for a building (Global false) takes one of its
/// slots (header slots), gives something and costs something, and comes out again. One for a kind (Global) is fitted once, at any building of the
/// kind, and then all of them have it: no slot, no price beyond its parts.
/// </summary>
public sealed class UpgradeDef
{
    public required string Id { get; init; }
    public required string Label { get; init; }
    public required bool Global { get; init; }
    /// <summary>The kinds it goes on, in data order.</summary>
    public required IReadOnlyList<string> Fits { get; init; }
    public required string Blurb { get; init; }
    /// <summary>Of the upgrades of one group a building takes one at most (a fast gearbox or a slow one).</summary>
    public string? Group { get; init; }
    public required string Unlock { get; init; }
    /// <summary>What it takes, the same on every kind it fits; one that is priced by the area it covers (Covers) has a cost of its own on each: CostOn.</summary>
    public required BuildCost Cost { get; init; }
    /// <summary>Laid over a room's walls and roof, so that a big room takes more of it than a small one; null for all others.</summary>
    public UpgradeCover? Covers { get; init; }
    /// <summary>It runs the machine by itself, with somebody dropping by now and then; null for all others.</summary>
    public UpgradeRounds? Rounds { get; init; }
    /// <summary>Its parts were made on Earth and there are only so many (data "from_earth"): it is no goal's Mars-made upgrade.</summary>
    public bool FromEarth { get; init; }
    /// <summary>Per kind, for one that Covers: worked out by the loader from the room's own size.</summary>
    internal readonly Dictionary<string, BuildCost> CostBy = new(StringComparer.Ordinal);
    public BuildCost CostOn(string hostKind) => CostBy.TryGetValue(hostKind, out var c) ? c : Cost;
    /// <summary>The building's generator stands still while somebody works at this, and comes up from cold after that (data "stops"): fitting it and taking it out.</summary>
    public bool Stops { get; init; }
    /// <summary>Its tile's picture (game/art), where it is not upgrades/ID.</summary>
    public string? Picture { get; init; }
    /// <summary>It takes one of the building's slots (all do but what lies on the outside of it, data "slot": 0).</summary>
    public bool TakesSlot { get; init; } = true;
    public required IReadOnlyList<UpgradeChange> Gives { get; init; }
    public required IReadOnlyList<UpgradeChange> Costs { get; init; }
    /// <summary>What comes along where the building has such a part, and is left out where it has none: the bigger radiator of a machine that stands indoors.</summary>
    public IReadOnlyList<UpgradeChange> With { get; init; } = Array.Empty<UpgradeChange>();
    /// <summary>The troubles HALE-9 offers it for (HintsDef.Troubles), and those it would make worse.</summary>
    public IReadOnlyList<string> Helps { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> NotIn { get; init; } = Array.Empty<string>();
    /// <summary>HALE-9's line when he offers it ({building} is the building's name).</summary>
    public string Hale { get; init; } = "";
    /// <summary>And his line for a home, where it is one for a workplace (a covering).</summary>
    public string HaleHome { get; init; } = "";
    /// <summary>What it looks like on the building (the view reads it, the sim never does).</summary>
    public required UpgradeLook Look { get; init; }
    /// <summary>The family whose band the work on it asks in (data "work_as"); null: its building's own. A long job at a home must not stand before the colony's daily work.</summary>
    public string? WorkAs { get; init; }
    /// <summary>SKELETON 18b: a small thing for the people in a room (data "people"): what it does to those who use the room, by name (Sim/RoomThings.cs). It takes no slot and costs nothing but its parts.</summary>
    public IReadOnlyDictionary<string, double> People { get; init; } = new Dictionary<string, double>();
    /// <summary>Its place in the file: what fits are kept in order by.</summary>
    public int Order { get; init; }

    /// <summary>The kind its fitting job is while the crew work on it: a site over the building (Loader makes one per kind it fits).</summary>
    public string JobKind(string hostKind) => $"fit_{Id}_on_{hostKind}";
}

/// <summary>What an upgrade looks like (data/upgrades.json, "look"): the model the view builds, how many times a minute what moves on it goes round while
/// the building runs, and per kind it fits where that stands in the building's own frame (m: x along its width, z toward its front, y up; turn in degrees) and
/// the sizes the model asks for.</summary>
public sealed record UpgradeLook(string Model, double PerMin, IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>> On);

/// <summary>Regolith laid over a room (upgrades.json "covers"): how thick (m), what share of it is dug by the digger and carried over (the rest is shovelled up beside the wall), and the
/// crew time to fill and stack a tonne of it (h).</summary>
public sealed record UpgradeCover(string Resource, double ThickM, double HeapShare, double CrewHoursPerT);

/// <summary>A robotics kit (upgrades.json "rounds"): the machine runs alone at Speed of its full rate, day and night, as long as somebody comes by. EveryH: a visit is due this long after
/// the last one (VisitMin of work, and the clock stands at nothing again); from SlowH without one it slows, and at StopH it stands still. The clock runs only while the machine has work.</summary>
public sealed record UpgradeRounds(double Speed, double EveryH, double SlowH, double StopH, double VisitMin);

/// <summary>Why an upgrade cannot be fitted (the building's side of it; materials and the tech map are asked elsewhere).</summary>
public enum FitWhy { Ok, NotForThis, Fitted, NoSlot, Clash }

public static class Upgrading
{
    /// <summary>May this building take that upgrade: is it for its kind, not on it yet, a slot free, none of its group in the way?</summary>
    public static FitWhy Check(GameData data, string kind, IReadOnlyList<string> fits, IReadOnlyList<string> globals, UpgradeDef u)
    {
        if (!u.Fits.Contains(kind)) return FitWhy.NotForThis;
        if (u.Global) return globals.Contains(u.Id) ? FitWhy.Fitted : FitWhy.Ok;
        if (fits.Contains(u.Id)) return FitWhy.Fitted;
        if (u.Group != null && fits.Any(f => data.Upgrades.TryGetValue(f, out var o) && o.Group == u.Group)) return FitWhy.Clash;
        return u.TakesSlot && SlotsUsed(data, fits) >= data.Buildings[kind].Slots ? FitWhy.NoSlot : FitWhy.Ok;
    }

    /// <summary>How many of a building's slots these fits take.</summary>
    public static int SlotsUsed(GameData data, IReadOnlyList<string> fits) => fits.Count(f => !data.Upgrades.TryGetValue(f, out var u) || u.TakesSlot);

    /// <summary>What of these fits a building of another kind keeps (the next step of its ladder): what goes on it, as many as it has slots.</summary>
    public static List<string> Kept(GameData data, string kind, IReadOnlyList<string> fits)
    {
        var on = fits.Where(f => data.Upgrades.TryGetValue(f, out var u) && u.Fits.Contains(kind) && u.Covers == null).ToList();   // what lies over the old walls comes off as they grow (Sim/Upgrades.cs FitsCarried)
        return on.Where(f => data.Upgrades[f].TakesSlot).Take(data.Buildings[kind].Slots).Concat(on.Where(f => !data.Upgrades[f].TakesSlot)).ToList();
    }

    /// <summary>The building as it is with these upgrades: the same header, the parts changed. The base definition itself when none applies.</summary>
    public static BuildingDef Apply(BuildingDef def, IEnumerable<UpgradeDef> ups)
    {
        List<PartDef>? parts = null;
        var special = def.Special;
        foreach (var u in ups)
        {
            if (u.Covers is { } over)   // soil over its walls: a number of its shield part's own, for the floor stays bare and it is no buried room
            {
                parts ??= def.Parts.ToList();
                int at = parts.FindIndex(p => p.Type == PartType.Shield);
                if (at < 0) throw new DataException($"upgrade {u.Id}: {def.Id} has no shield part to lay it over");
                var sh = parts[at];
                parts[at] = new PartDef { Type = sh.Type, Name = sh.Name, Was = sh.Was, Law = sh.Law, Band = sh.Band, Resource = sh.Resource, Serves = sh.Serves, Work = sh.Work, Of = sh.Of, OfAll = sh.OfAll,
                    Num = new Dictionary<string, double>(sh.Num, StringComparer.Ordinal) { ["bags_m"] = over.ThickM }, In = sh.In, Out = sh.Out };
            }
            if (u.Rounds is { } rd)   // its seat is no longer sat at: one visitor at a time, and how it does without
            {
                parts ??= def.Parts.ToList();
                int at = parts.FindIndex(p => p.Type == PartType.WorkSeat && p.Serves == "operate");
                if (at < 0) throw new DataException($"upgrade {u.Id}: {def.Id} has no operate seat to take the crew from");
                var seat = parts[at];
                if (seat.Get("empty_run", 0) > 0) throw new DataException($"upgrade {u.Id}: {def.Id} goes on without crew already (empty_run)");
                parts[at] = new PartDef { Type = seat.Type, Name = seat.Name, Was = seat.Was, Law = seat.Law, Band = seat.Band, Resource = seat.Resource, Serves = seat.Serves, Work = seat.Work, Of = seat.Of, OfAll = seat.OfAll,
                    Num = new Dictionary<string, double>(seat.Num, StringComparer.Ordinal) { ["seats"] = 1, ["alone_run"] = rd.Speed, ["visit_every_h"] = rd.EveryH, ["visit_slow_h"] = rd.SlowH, ["visit_stop_h"] = rd.StopH, ["visit_min"] = rd.VisitMin }, In = seat.In, Out = seat.Out };
            }
            foreach (var c in u.Gives.Concat(u.Costs).Concat(u.With))
            {
                if (c.Shows != null || c.Part.Length == 0 && c.Put == null) continue;
                parts ??= def.Parts.ToList();
                if (c.Put != null) { parts.Add(c.Put); continue; }
                if (c.Part == "special")
                {
                    if (special == null) throw new DataException($"upgrade {u.Id}: {def.Id} has no special");
                    special = new SpecialDef { Kind = special.Kind, Brings = special.Brings, Num = Changed(special.Num, c, $"upgrade {u.Id}: {def.Id}'s special") };
                    continue;
                }
                bool any = false;
                for (int i = 0; i < parts.Count; i++)
                    if (c.Meets(parts[i])) { parts[i] = Changed(parts[i], c, $"upgrade {u.Id}: {def.Id}'s {c.Part}"); any = true; }
                if (!any && !u.With.Contains(c)) throw new DataException($"upgrade {u.Id}: {def.Id} has no {c.Part} part '{string.Join("' or '", c.Of)}'");
            }
        }
        return parts == null ? def : def.WithParts(parts, special);
    }

    static Dictionary<string, double> Changed(IReadOnlyDictionary<string, double> num, UpgradeChange c, string where)
    {
        var n = new Dictionary<string, double>(num, StringComparer.Ordinal);
        foreach (var (k, f) in c.Times)
            if (k is not ("flow" or "power")) n[k] = n.TryGetValue(k, out double v) ? v * f : throw new DataException($"{where} has no '{k}'");
        foreach (var (k, a) in c.Add) n[k] = n.GetValueOrDefault(k) + a;
        return n;
    }

    static PartDef Changed(PartDef p, UpgradeChange c, string where)
    {
        var num = Changed(p.Num, c, where);
        if (num.TryGetValue("most_kw", out double most) && num.TryGetValue("rated_kw", out double rated) && rated > most) num["rated_kw"] = most;   // what the type is built for, whatever is fitted to it
        IReadOnlyList<Flow> ins = p.In, outs = p.Out;
        if (c.Times.TryGetValue("flow", out double q))
        {
            ins = ins.Select(f => f.Resource == "power" ? f : f with { PerSecond = f.PerSecond * q }).ToArray();
            outs = outs.Select(f => f with { PerSecond = f.PerSecond * q }).ToArray();
            foreach (var k in new[] { "o2_kg_d", "o2_kg_h" }) if (num.ContainsKey(k)) num[k] *= q;   // a law's own size
        }
        if (c.Times.TryGetValue("power", out double w))
        {
            ins = ins.Select(f => f.Resource == "power" ? f with { PerSecond = f.PerSecond * w } : f).ToArray();
            if (num.ContainsKey("power_kw")) num["power_kw"] *= w;
        }
        if (c.Shift is { } s)
        {
            bool Is(Flow f, string name) => f.Resource == name || f.Vent != null && "vent_" + f.Vent == name;
            double moved = outs.Where(f => Is(f, s.From)).Sum(f => f.PerSecond) * s.Share;
            if (moved <= 0 || !outs.Any(f => Is(f, s.To))) throw new DataException($"{where}: it does not put out both '{s.From}' and '{s.To}'");
            outs = outs.Select(f => Is(f, s.From) ? f with { PerSecond = f.PerSecond * (1 - s.Share) } : Is(f, s.To) ? f with { PerSecond = f.PerSecond + moved } : f).ToArray();
        }
        if (p.Type is PartType.WorkSeat or PartType.Place && num.TryGetValue("seats", out double seats) && (seats < 1 || Math.Abs(seats - Math.Round(seats)) > 1e-9))
            throw new DataException($"{where}: {seats} seats");
        return new PartDef { Type = p.Type, Name = p.Name, Was = p.Was, Law = p.Law, Band = p.Band, Resource = p.Resource, Serves = p.Serves, Work = p.Work, Of = p.Of, OfAll = p.OfAll, Num = num, In = ins, Out = outs };
    }
}

public static partial class Loader
{
    /// <summary>data/upgrades.json, checked: each names kinds that are there, a building's own has a give and a cost, a kind's has no cost, none touches air or the order of the
    /// stores, and every kind it fits can be worked out with it on.</summary>
    static Dictionary<string, UpgradeDef> LoadUpgrades(string path, Dictionary<string, BuildingDef> buildings, IReadOnlyDictionary<string, ResourceDef> res, double day, double sol, double soilKgM3, string? asBefore = null)
    {
        var ups = new Dictionary<string, UpgradeDef>(StringComparer.Ordinal);
        using var doc = JsonDocument.Parse(File.ReadAllText(path), Opts);
        // on the rooms of an older colony they stand where they always did (old_rooms.json)
        using var was = asBefore != null ? JsonDocument.Parse(File.ReadAllText(asBefore), Opts) : null;
        Dictionary<string, double> PlaceOn(string upgrade, JsonProperty kind) =>
            was != null && was.RootElement.GetProperty("_upgrade_looks").TryGetProperty(upgrade, out var ks) && ks.TryGetProperty(kind.Name, out var there) ? Numbers(there) : Numbers(kind.Value);
        foreach (var x in doc.RootElement.GetProperty("upgrades").EnumerateObject())
        {
            if (x.Name.StartsWith('_')) continue;
            string id = x.Name; var e = x.Value;
            string Text(string k) => e.TryGetProperty(k, out var t) && t.ValueKind == JsonValueKind.String ? t.GetString()! : "";
            string[] Names(JsonElement o, string k) => !o.TryGetProperty(k, out var a) ? Array.Empty<string>()
                : a.ValueKind == JsonValueKind.Array ? a.EnumerateArray().Select(y => y.GetString()!).ToArray() : new[] { a.GetString()! };
            List<UpgradeChange> Changes(string k)
            {
                var list = new List<UpgradeChange>();
                if (e.TryGetProperty(k, out var a))
                    foreach (var c in a.EnumerateArray())
                    {
                        (string, string, double)? shift = c.TryGetProperty("shift", out var s) ? (Str(s, "from"), Str(s, "to"), Num(s, "share", 0)) : null;
                        if (shift is { Item3: <= 0 or > 1 }) throw new DataException($"{path}: {id}: a shift's share is over 0 and up to 1");
                        PartDef? put = null;
                        if (c.TryGetProperty("put", out var pu)) { using var one = JsonDocument.Parse("[" + pu.GetRawText() + "]"); put = ParseParts("upgrade " + id, one.RootElement, res, day, sol)[0]; }
                        var ch = new UpgradeChange(c.TryGetProperty("part", out var pt) ? pt.GetString()! : "", Names(c, "of"), c.TryGetProperty("times", out var ti) ? Numbers(ti) : new Dictionary<string, double>(),
                            c.TryGetProperty("add", out var ad) ? Numbers(ad) : new Dictionary<string, double>(), shift, put, c.TryGetProperty("shows", out var sw) ? sw.GetDouble() : null, k == "with" ? "" : Str(c, "says"));
                        if (ch.Part is "air_volume" or "drive" or "sensor") throw new DataException($"{path}: {id}: an upgrade leaves the {ch.Part} alone");
                        if (put?.Type is PartType.Store or PartType.AirVolume) throw new DataException($"{path}: {id}: an upgrade puts in no store (what it held would have nowhere to go when it comes out)");
                        if (ch.Times.Values.Any(f => f <= 0)) throw new DataException($"{path}: {id}: times is a factor over 0");
                        if (ch.Part.Length == 0 && put == null && ch.Shows == null && !ch.Says.Contains('{') && !e.TryGetProperty("rounds", out _) && !e.TryGetProperty("people", out _)) throw new DataException($"{path}: {id}: '{ch.Says}' changes nothing: a part, a put or a shows");
                        list.Add(ch);
                    }
                return list;
            }
            var u = new UpgradeDef
            {
                Id = id, Label = Str(e, "label"), Global = Str(e, "scope") switch { "building" => false, "kind" => true, var o => throw new DataException($"{path}: {id}: scope '{o}': building or kind") },
                Fits = Names(e, "fits"), Blurb = Text("blurb"), Group = e.TryGetProperty("group", out var gr) ? gr.GetString() : null, Unlock = Str(e, "unlock"),
                TakesSlot = Num(e, "slot", 1) > 0, Stops = e.TryGetProperty("stops", out var st) && st.ValueKind == JsonValueKind.True, Picture = e.TryGetProperty("picture", out var pic) ? pic.GetString() : null,
                People = e.TryGetProperty("people", out var pp) ? Numbers(pp) : new Dictionary<string, double>(),
                Covers = e.TryGetProperty("covers", out var cv) ? new UpgradeCover(Str(cv, "with"), Num(cv, "thick_m", 0), Num(cv, "heap_share", 1), Num(cv, "crew_hours_t", 0)) : null,
                Rounds = e.TryGetProperty("rounds", out var rv) ? new UpgradeRounds(Num(rv, "speed", 0), Num(rv, "every_h", 0), Num(rv, "slow_h", 0), Num(rv, "stop_h", 0), Num(rv, "visit_min", 0)) : null,
                FromEarth = e.TryGetProperty("from_earth", out var fe) && fe.ValueKind == JsonValueKind.True,
                Cost = ParseCost("upgrade " + id, e), Gives = Changes("gives"), Costs = Changes("costs"), With = Changes("with"),
                WorkAs = e.TryGetProperty("work_as", out var wa) ? wa.GetString() : null, Helps = Names(e, "helps"), NotIn = Names(e, "not_in"), Hale = Text("hale"), HaleHome = Text("hale_home"), Order = ups.Count,
                Look = !e.TryGetProperty("look", out var lo) ? throw new DataException($"{path}: {id} has no look")
                    : new UpgradeLook(Str(lo, "model"), Num(lo, "per_min", 0), lo.GetProperty("on").EnumerateObject().ToDictionary(o => o.Name, o => (IReadOnlyDictionary<string, double>)PlaceOn(id, o))),
            };
            if (u.Fits.FirstOrDefault(k => !u.Look.On.ContainsKey(k)) is { } bare) throw new DataException($"{path}: {id}: its look does not say where it goes on '{bare}'");
            if (u.Fits.Count == 0 || u.Gives.Count == 0) throw new DataException($"{path}: {id}: needs fits and gives");
            if (u.People.Count == 0 && u.Global == u.Costs.Count > 0) throw new DataException($"{path}: {id}: " + (u.Global ? "one for a kind is only better: no costs" : "one for a building is a trade: it needs costs"));
            if (u.Helps.Concat(u.NotIn).FirstOrDefault(h => !HintsDef.Troubles.Contains(h)) is { } odd) throw new DataException($"{path}: {id}: '{odd}' is no trouble HALE-9 knows ({string.Join(", ", HintsDef.Troubles)})");
            if (u.Covers is { } lay && (lay.ThickM <= 0 || lay.HeapShare is <= 0 or > 1 || lay.CrewHoursPerT <= 0)) throw new DataException($"{path}: {id}: covers needs thick_m, crew_hours_t and heap_share (over 0, up to 1)");
            if (u.Rounds is { } ro && (ro.Speed is <= 0 or > 1 || ro.VisitMin <= 0 || !(0 < ro.EveryH && ro.EveryH < ro.SlowH && ro.SlowH < ro.StopH))) throw new DataException($"{path}: {id}: rounds needs speed (over 0, up to 1), visit_min, and every_h < slow_h < stop_h");
            if (u.Cost.KitKg > 0 || u.Cost.Local.Count == 0 && u.Covers == null) throw new DataException($"{path}: {id}: an upgrade is made on Mars: its build_cost is Mars materials");
            foreach (var k in u.Fits)
            {
                if (!buildings.TryGetValue(k, out var b)) throw new DataException($"{path}: {id}: fits '{k}', which is no building");
                if (!u.Global && u.TakesSlot && b.Slots < 1) throw new DataException($"{path}: {id}: {k} has no slots (header slots)");
                Upgrading.Apply(b, new[] { u });
                if (u.Covers is { } over)
                {
                    double m3 = b.OutsideM2 * over.ThickM, t = m3 * soilKgM3 / 1000;
                    if (t <= 0) throw new DataException($"{path}: {id}: {k} has no walls to cover (its heat part's wall_m2)");
                    // the ledger counts what comes off the heap, as it does for every building; what is shovelled up beside the wall is crew time (dig_m3), as for the homes under the ground
                    u.CostBy[k] = u.Cost with { CrewHours = Math.Round(u.Cost.CrewHours + t * over.CrewHoursPerT), DigM3 = m3 * (1 - over.HeapShare),
                        Local = new Dictionary<string, double>(u.Cost.Local, StringComparer.Ordinal) { [over.Resource] = Math.Round(t * over.HeapShare * 10) * 100 } };
                }
                string job = u.JobKind(k);
                buildings[job] = new BuildingDef
                {
                    Id = job, Family = u.WorkAs ?? b.Family, Name = u.Label, FootprintW = b.FootprintW, FootprintD = b.FootprintD, Model = b.Model, Clearance = b.Clearance, Docks = b.Docks,
                    Cost = u.CostOn(k), Unlock = u.Unlock, Blurb = u.Blurb, Parts = Array.Empty<PartDef>(), Pressurised = b.Pressurised, Low = b.Low, Upgrades = k, Fit = u,
                };
            }
            ups[id] = u;
        }
        return ups;
    }
}

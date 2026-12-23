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
    public required BuildCost Cost { get; init; }
    public required IReadOnlyList<UpgradeChange> Gives { get; init; }
    public required IReadOnlyList<UpgradeChange> Costs { get; init; }
    /// <summary>What comes along where the building has such a part, and is left out where it has none: the bigger radiator of a machine that stands indoors.</summary>
    public IReadOnlyList<UpgradeChange> With { get; init; } = Array.Empty<UpgradeChange>();
    /// <summary>The troubles HALE-9 offers it for (HintsDef.Troubles), and those it would make worse.</summary>
    public IReadOnlyList<string> Helps { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> NotIn { get; init; } = Array.Empty<string>();
    /// <summary>HALE-9's line when he offers it ({building} is the building's name).</summary>
    public string Hale { get; init; } = "";
    /// <summary>What it looks like on the building (the view reads it, the sim never does).</summary>
    public required UpgradeLook Look { get; init; }
    /// <summary>Its place in the file: what fits are kept in order by.</summary>
    public int Order { get; init; }

    /// <summary>The kind its fitting job is while the crew work on it: a site over the building (Loader makes one per kind it fits).</summary>
    public string JobKind(string hostKind) => $"fit_{Id}_on_{hostKind}";
}

/// <summary>What an upgrade looks like (data/upgrades.json, "look"): the model the view builds, how many times a minute what moves on it goes round while
/// the building runs, and per kind it fits where that stands in the building's own frame (m: x along its width, z toward its front, y up; turn in degrees) and
/// the sizes the model asks for.</summary>
public sealed record UpgradeLook(string Model, double PerMin, IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>> On);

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
        return fits.Count >= data.Buildings[kind].Slots ? FitWhy.NoSlot : FitWhy.Ok;
    }

    /// <summary>What of these fits a building of another kind keeps (the next step of its ladder): what goes on it, as many as it has slots.</summary>
    public static List<string> Kept(GameData data, string kind, IReadOnlyList<string> fits)
        => fits.Where(f => data.Upgrades.TryGetValue(f, out var u) && u.Fits.Contains(kind)).Take(data.Buildings[kind].Slots).ToList();

    /// <summary>The building as it is with these upgrades: the same header, the parts changed. The base definition itself when none applies.</summary>
    public static BuildingDef Apply(BuildingDef def, IEnumerable<UpgradeDef> ups)
    {
        List<PartDef>? parts = null;
        var special = def.Special;
        foreach (var u in ups)
            foreach (var c in u.Gives.Concat(u.Costs).Concat(u.With))
            {
                if (c.Shows != null) continue;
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
        return new PartDef { Type = p.Type, Name = p.Name, Law = p.Law, Band = p.Band, Resource = p.Resource, Serves = p.Serves, Work = p.Work, Of = p.Of, OfAll = p.OfAll, Num = num, In = ins, Out = outs };
    }
}

public static partial class Loader
{
    /// <summary>data/upgrades.json, checked: each names kinds that are there, a building's own has a give and a cost, a kind's has no cost, none touches air or the order of the
    /// stores, and every kind it fits can be worked out with it on.</summary>
    static Dictionary<string, UpgradeDef> LoadUpgrades(string path, Dictionary<string, BuildingDef> buildings, IReadOnlyDictionary<string, ResourceDef> res, double day, double sol)
    {
        var ups = new Dictionary<string, UpgradeDef>(StringComparer.Ordinal);
        using var doc = JsonDocument.Parse(File.ReadAllText(path), Opts);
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
                        if (ch.Part.Length == 0 && put == null && ch.Shows == null) throw new DataException($"{path}: {id}: '{ch.Says}' changes nothing: a part, a put or a shows");
                        list.Add(ch);
                    }
                return list;
            }
            var u = new UpgradeDef
            {
                Id = id, Label = Str(e, "label"), Global = Str(e, "scope") switch { "building" => false, "kind" => true, var o => throw new DataException($"{path}: {id}: scope '{o}': building or kind") },
                Fits = Names(e, "fits"), Blurb = Text("blurb"), Group = e.TryGetProperty("group", out var gr) ? gr.GetString() : null, Unlock = Str(e, "unlock"),
                Cost = ParseCost("upgrade " + id, e), Gives = Changes("gives"), Costs = Changes("costs"), With = Changes("with"),
                Helps = Names(e, "helps"), NotIn = Names(e, "not_in"), Hale = Text("hale"), Order = ups.Count,
                Look = !e.TryGetProperty("look", out var lo) ? throw new DataException($"{path}: {id} has no look")
                    : new UpgradeLook(Str(lo, "model"), Num(lo, "per_min", 0), lo.GetProperty("on").EnumerateObject().ToDictionary(o => o.Name, o => (IReadOnlyDictionary<string, double>)Numbers(o.Value))),
            };
            if (u.Fits.FirstOrDefault(k => !u.Look.On.ContainsKey(k)) is { } bare) throw new DataException($"{path}: {id}: its look does not say where it goes on '{bare}'");
            if (u.Fits.Count == 0 || u.Gives.Count == 0) throw new DataException($"{path}: {id}: needs fits and gives");
            if (u.Global == u.Costs.Count > 0) throw new DataException($"{path}: {id}: " + (u.Global ? "one for a kind is only better: no costs" : "one for a building is a trade: it needs costs"));
            if (u.Helps.Concat(u.NotIn).FirstOrDefault(h => !HintsDef.Troubles.Contains(h)) is { } odd) throw new DataException($"{path}: {id}: '{odd}' is no trouble HALE-9 knows ({string.Join(", ", HintsDef.Troubles)})");
            if (u.Cost.KitKg > 0 || u.Cost.Local.Count == 0) throw new DataException($"{path}: {id}: an upgrade is made on Mars: its build_cost is Mars materials");
            foreach (var k in u.Fits)
            {
                if (!buildings.TryGetValue(k, out var b)) throw new DataException($"{path}: {id}: fits '{k}', which is no building");
                if (!u.Global && b.Slots < 1) throw new DataException($"{path}: {id}: {k} has no slots (header slots)");
                Upgrading.Apply(b, new[] { u });
                string job = u.JobKind(k);
                buildings[job] = new BuildingDef
                {
                    Id = job, Family = b.Family, Name = u.Label, FootprintW = b.FootprintW, FootprintD = b.FootprintD, Model = b.Model, Clearance = b.Clearance, Docks = b.Docks,
                    Cost = u.Cost, Unlock = u.Unlock, Blurb = u.Blurb, Parts = Array.Empty<PartDef>(), Pressurised = b.Pressurised, Low = b.Low, Upgrades = k, Fit = u,
                };
            }
            ups[id] = u;
        }
        return ups;
    }
}

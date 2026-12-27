using System.Text.Json;

namespace MarsColony.Data;

/// <summary>A small machine a bigger one outgrows (data/salvage.json outgrown.rows): what the big one must make so much more of, how many other
/// machines of that work stay, and HALE-9's line.</summary>
public sealed record OutgrownRow(IReadOnlyList<string> Old, IReadOnlyList<string> Makes, int Keep, string Hale, string? From = null);

/// <summary>What comes back from a building taken apart (kg by resource, its kit among them when that is kept), and what is junk.</summary>
public sealed record Dismantled(IReadOnlyDictionary<string, double> Back, double JunkKg)
{
    public double TotalKg => Back.Values.Sum() + JunkKg;
}

/// <summary>
/// Taking buildings apart (data/salvage.json): keep the kit, or strip it for material and spares. The one sum of what comes back: the sim pays it
/// out when the crew are done, and the card quotes it before the player says yes.
/// </summary>
public sealed class SalvageDef
{
    public double WorkShare { get; init; } = 0.75;
    public double SparesShare { get; init; }
    public double SparesMost { get; init; }
    public IReadOnlyDictionary<string, double> Kit { get; init; } = new Dictionary<string, double>();
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>> KitByKind { get; init; } = new Dictionary<string, IReadOnlyDictionary<string, double>>();
    public IReadOnlySet<string> Never { get; init; } = new HashSet<string>();
    public IReadOnlySet<string> Dirt { get; init; } = new HashSet<string>();
    public double OutgrownTimes { get; init; } = double.PositiveInfinity;
    public double OutgrownFromKg { get; init; }
    public IReadOnlyList<string> OutgrownWorth { get; init; } = Array.Empty<string>();
    /// <summary>Building materials used up by the building of it: they never come back.</summary>
    public IReadOnlySet<string> Gone { get; init; } = new HashSet<string>();
    public IReadOnlyList<OutgrownRow> Outgrown { get; init; } = Array.Empty<OutgrownRow>();
    public string HomesHale { get; init; } = "";

    /// <summary>What a standing building of this kind gives back. Km: how far a pipe runs. Wear: its working parts, the spares each takes and the life
    /// left in it. A building made over from a smaller one gives back what that one was built of too.</summary>
    public static Dismantled Of(GameData data, string kind, IReadOnlyList<string> fits, double km, bool strip, IEnumerable<(double SparesKg, double Condition)> wear)
    {
        var rules = data.Salvage;
        var back = new Dictionary<string, double>(StringComparer.Ordinal);
        double junk = 0, parts = strip ? wear.Sum(w => w.SparesKg * Math.Clamp(w.Condition, 0, 1)) * rules.SparesShare : 0;
        void Put(string res, double kg) { if (kg > 0) back[res] = back.GetValueOrDefault(res) + kg; }
        foreach (var f in fits) foreach (var (res, kg) in data.Upgrades[f].CostOn(kind).Local) Put(res, kg);
        for (var d = data.Buildings[kind]; d != null; d = d.Upgrades != null ? data.Buildings[d.Upgrades] : null)
        {
            var cost = d.Cost.At(km);
            foreach (var (res, kg) in cost.Local) if (rules.Gone.Contains(res)) junk += kg; else Put(res, kg);
            if (d.KitResource == null) continue;
            if (!strip) { Put(d.KitResource, cost.KitKg); continue; }
            double spares = Math.Min(parts, rules.SparesMost * cost.KitKg), rest = cost.KitKg - spares, used = 0;
            parts -= spares;
            Put("spares", spares);
            foreach (var (res, share) in rules.KitByKind.GetValueOrDefault(d.Id) ?? rules.Kit) { Put(res, share * rest); used += share * rest; }
            junk += rest - used;
        }
        return new Dismantled(back, junk);
    }

    /// <summary>Is there a kit in it, so that keeping and stripping differ?</summary>
    public static bool HasKit(GameData data, string kind)
    {
        for (var d = data.Buildings[kind]; d != null; d = d.Upgrades != null ? data.Buildings[d.Upgrades] : null) if (d.KitResource != null) return true;
        return false;
    }

    public static SalvageDef Load(string path, IReadOnlyDictionary<string, BuildingDef> buildings, IReadOnlyDictionary<string, ResourceDef> resources)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var r = doc.RootElement;
        DataException Bad(string what) => new($"salvage.json: {what}");
        double Num(JsonElement e, string k) => e.TryGetProperty(k, out var x) && x.TryGetProperty("value", out var v) ? v.GetDouble() : throw Bad($"missing {{ \"value\" }} for '{k}'");
        double Share(JsonElement e, string k) => Num(e, k) is >= 0 and <= 1 and var v ? v : throw Bad($"'{k}' is a share, 0 to 1");
        string Kind(string k) => buildings.ContainsKey(k) ? k : throw Bad($"'{k}' is not a building kind");
        List<string> Names(JsonElement e, string k) => e.GetProperty(k).EnumerateArray().Select(x => x.GetString()!).ToList();
        IReadOnlyDictionary<string, double> Shares(JsonElement e, string of, Func<JsonElement, double> read)
        {
            var d = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var p in e.EnumerateObject())
            {
                if (p.Name is "note" or "_note") continue;
                if (!resources.TryGetValue(p.Name, out var rd) || rd.Kind != ResourceKind.Mass || rd.IsKit) throw Bad($"{of}: '{p.Name}' is not a material");
                d[p.Name] = read(p.Value);
            }
            return d.Values.All(v => v >= 0) && d.Values.Sum() <= 1 ? d : throw Bad($"{of}: the shares are 0 or more and add up to 1 at most");
        }
        var og = r.GetProperty("outgrown");
        if (!resources.ContainsKey("spares")) throw Bad("needs the resource 'spares'");
        return new SalvageDef
        {
            WorkShare = Num(r, "work_share"), SparesShare = Share(r, "spares_share"), SparesMost = Share(r, "spares_most"),
            Kit = Shares(r.GetProperty("kit"), "kit", x => x.GetProperty("value").GetDouble()),
            KitByKind = r.GetProperty("kit_by_kind").EnumerateObject().ToDictionary(p => Kind(p.Name), p => Shares(p.Value, p.Name, x => x.GetDouble()), StringComparer.Ordinal),
            Never = Names(r.GetProperty("never"), "value").Select(Kind).ToHashSet(StringComparer.Ordinal),
            Dirt = Names(r.GetProperty("dirt"), "value").Select(x => resources.ContainsKey(x) ? x : throw Bad($"dirt: '{x}' is not a resource")).ToHashSet(StringComparer.Ordinal),
            Gone = Names(r.GetProperty("gone"), "value").Select(x => resources.ContainsKey(x) ? x : throw Bad($"gone: '{x}' is not a resource")).ToHashSet(StringComparer.Ordinal),
            OutgrownTimes = Num(og, "times"), OutgrownFromKg = Num(og, "from_kg"), OutgrownWorth = Names(og.GetProperty("worth"), "value").Select(m => resources.ContainsKey(m) ? m : throw Bad($"outgrown worth: '{m}' is not a resource")).ToList(), HomesHale = og.GetProperty("homes_hale").GetString()!,
            Outgrown = og.GetProperty("rows").EnumerateArray().Select(x => new OutgrownRow(Names(x, "old").Select(Kind).ToList(),
                Names(x, "makes").Select(m => resources.ContainsKey(m) ? m : throw Bad($"outgrown: '{m}' is not a resource")).ToList(), x.GetProperty("keep").GetInt32(), x.GetProperty("hale").GetString()!,
                x.TryGetProperty("from", out var fr) ? resources.ContainsKey(fr.GetString()!) ? fr.GetString() : throw Bad($"outgrown: '{fr.GetString()}' is not a resource") : null)).ToList(),
        };
    }
}

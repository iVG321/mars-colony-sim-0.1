using System.Text.Json;

namespace MarsColony.Data;

/// <summary>One solid people carry: the tray in front of a machine that eats it, the tray it lies in where it is made, what counts as a full load.</summary>
public sealed record CarrySolid(string Res, double TrayKg, double OutKg, double LoadKg, string Word, bool Dump);

/// <summary>SKELETON: carrying, jams and hours outside (data/carry.json).</summary>
public sealed class CarryDef
{
    public bool On { get; init; }
    public bool Jams { get; init; }
    public bool EmptyFirst { get; init; }
    public double ClearFree { get; init; }
    public double ClearSoon { get; init; }
    public double CartKg { get; init; }
    public double ArmKg { get; init; }
    public double LoadS { get; init; }
    public double SlowFresh { get; init; }
    public double SlowWorn { get; init; }
    public double UrgentH { get; init; }
    public double IceUrgentSols { get; init; }
    public double IceDireSols { get; init; }
    public double PartLoad { get; init; }
    public IReadOnlyDictionary<string, CarrySolid> Solids { get; init; } = new Dictionary<string, CarrySolid>();
    public IReadOnlyDictionary<string, double> Outside { get; init; } = new Dictionary<string, double>();
    /// <summary>The machines that need nobody at them, whatever seat their data has.</summary>
    public IReadOnlyList<string> SelfRun { get; init; } = Array.Empty<string>();
    public bool RunsItself(string kind) => SelfRun.Any(k => kind == k || kind.StartsWith(k, StringComparison.Ordinal) && !char.IsLetterOrDigit(kind[k.Length]) && kind[k.Length] != '_');
    public double Out(string k) => Outside.TryGetValue(k, out var v) ? v : 0;
    public string Word(string res) => Solids.TryGetValue(res, out var s) ? s.Word : res;

    public static CarryDef Load(string path)
    {
        if (!File.Exists(path)) return new CarryDef();
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        double N(JsonElement e, string k, double or) => e.TryGetProperty(k, out var v) ? v.GetDouble() : or;
        var solids = new Dictionary<string, CarrySolid>(StringComparer.Ordinal);
        foreach (var x in r.GetProperty("solids").EnumerateObject())
            solids[x.Name] = new CarrySolid(x.Name, N(x.Value, "tray_kg", 300), N(x.Value, "out_kg", 600), N(x.Value, "load_kg", 300), x.Value.GetProperty("word").GetString()!, x.Value.TryGetProperty("dump", out var d) && d.GetBoolean());
        return new CarryDef
        {
            On = r.GetProperty("on").GetBoolean(), Jams = r.GetProperty("jams").GetBoolean(), EmptyFirst = r.GetProperty("empty_first").GetBoolean(), ClearFree = N(r, "clear_free", 0.8), ClearSoon = N(r, "clear_soon", 0.9), CartKg = N(r, "cart_kg", 300), ArmKg = N(r, "arm_kg", 25), LoadS = N(r, "load_min", 10) * 60,
            SlowFresh = N(r, "slow_fresh", 1), SlowWorn = N(r, "slow_worn", 1), UrgentH = N(r, "urgent_h", 6), IceUrgentSols = N(r, "ice_urgent_sols", 25), IceDireSols = N(r, "ice_dire_sols", 8), PartLoad = N(r, "part_load", 0.7), Solids = solids, SelfRun = r.GetProperty("self_run").EnumerateArray().Select(x => x.GetString()!).ToList(),
            Outside = r.GetProperty("outside").EnumerateObject().ToDictionary(x => x.Name, x => x.Value.GetDouble(), StringComparer.Ordinal),
        };
    }
}

using System.Text.Json;

namespace MarsColony.Data;

/// <summary>One solid people carry: the tray in front of a machine that eats it, the tray it lies in where it is made, what counts as a full load.</summary>
public sealed record CarrySolid(string Res, double TrayKg, double OutKg, double LoadKg, string Word, bool Dump, bool TipBack);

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
    /// <summary>Hands on a load, at either end of its way (s): from the lightest up to a full cart.</summary>
    public double HandsS(double kg) => HandsLeastS + (HandsFullS - HandsLeastS) * Math.Clamp(kg / HandsFullKg, 0, 1);
    public double HandsLeastS { get; init; } public double HandsFullS { get; init; } public double HandsFullKg { get; init; } = 100;
    /// <summary>Far loads (TrayFromM) on foot: only under so many sols of water, and the rover's least for a machine about to run dry.</summary>
    public double TrayUrgentKg { get; init; } public double WalkWaterSols { get; init; } public double WalkDarkH { get; init; } public double WalkFlat { get; init; }
    public double SlowFresh { get; init; }
    public double SlowWorn { get; init; }
    public double UrgentH { get; init; }
    /// <summary>And only with less than this share of its tray left (not ice: that is our water).</summary>
    public double UrgentShare { get; init; }
    public double IceUrgentSols { get; init; }
    public double IceDireSols { get; init; }
    public double PartLoad { get; init; }
    public IReadOnlyDictionary<string, CarrySolid> Solids { get; init; } = new Dictionary<string, CarrySolid>();
    public IReadOnlyDictionary<string, double> Outside { get; init; } = new Dictionary<string, double>();
    /// <summary>The machines that need nobody at them, whatever seat their data has.</summary>
    public IReadOnlyList<string> SelfRun { get; init; } = Array.Empty<string>();
    public bool RunsItself(string kind) => SelfRun.Any(k => kind == k || kind.StartsWith(k, StringComparison.Ordinal) && !char.IsLetterOrDigit(kind[k.Length]) && kind[k.Length] != '_');
    /// <summary>SKELETON 18: what the studies of the lab do by themselves, from which sol Earth sells anything, what the opening works towards, and what a storm's battery may be kept for.</summary>
    public IReadOnlyDictionary<string, double> Studies { get; init; } = new Dictionary<string, double>();
    public double Study(string k) => Studies.TryGetValue(k, out var v) ? v : 1;
    public double RoverFromM { get; init; } public double RoverFromKg { get; init; } public double TrayFromM { get; init; } public double TrayLeastKg { get; init; } = 200;
    /// <summary>The ride to the ice holes: from how far, how near it stops, holes a person, the daylight and air kept, how far its hose of air reaches.</summary>
    public double HolesFromM { get; init; } public double HolesStandOffM { get; init; } = 8; public int HolesEach { get; init; } = 2; public double HolesSpareH { get; init; } = 0.75; public double HolesTankM { get; init; } = 40; public double HolesWaitH { get; init; } = 12;
    public double ShopFromSol { get; init; } public int IceHoles { get; init; } public int SandHoles { get; init; } public int SandRockAfter { get; init; } = 3; public double SandOdds { get; init; } = 0.6; public double HoleApartM { get; init; } = 5;
    public (string Kind, string Good, string Maker, int Count)? Goal { get; init; }
    /// <summary>The good of the goal (beams): this much over its usual level is made while the storm's battery pays for the workshop (kg).</summary>
    public double StormMoreKg { get; init; }
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Storm { get; init; } = new Dictionary<string, IReadOnlyList<string>>();
    public bool KeptIn(string pick, string kind) => Storm.TryGetValue(pick, out var l) && l.Contains(kind);
    public double Out(string k) => Outside.TryGetValue(k, out var v) ? v : 0;
    /// <summary>SKELETON 18c: the suits' air, service and dust, and the rovers' tanks.</summary>
    public IReadOnlyDictionary<string, double> Suits { get; init; } = new Dictionary<string, double>();
    public double Suit(string k) => Suits.TryGetValue(k, out var v) ? v : 0;
    public string Word(string res) => Solids.TryGetValue(res, out var s) ? s.Word : res;

    public static CarryDef Load(string path)
    {
        if (!File.Exists(path)) return new CarryDef();
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        double N(JsonElement e, string k, double or) => e.TryGetProperty(k, out var v) ? v.GetDouble() : or;
        var solids = new Dictionary<string, CarrySolid>(StringComparer.Ordinal);
        foreach (var x in r.GetProperty("solids").EnumerateObject())
            solids[x.Name] = new CarrySolid(x.Name, N(x.Value, "tray_kg", 300), N(x.Value, "out_kg", 600), N(x.Value, "load_kg", 300), x.Value.GetProperty("word").GetString()!, x.Value.TryGetProperty("dump", out var d) && d.GetBoolean(), x.Value.TryGetProperty("tip_back", out var tb) && tb.GetBoolean());
        return new CarryDef
        {
            On = r.GetProperty("on").GetBoolean(), Jams = r.GetProperty("jams").GetBoolean(), EmptyFirst = r.GetProperty("empty_first").GetBoolean(), IceHoles = (int)N(r, "ice_holes", 0), SandHoles = (int)N(r, "sand_holes", 0), SandRockAfter = (int)N(r, "sand_rock_after", 3), SandOdds = N(r, "sand_odds", 0.6), HoleApartM = N(r, "hole_apart_m", 5), ClearFree = N(r, "clear_free", 0.8), ClearSoon = N(r, "clear_soon", 0.9), CartKg = N(r, "cart_kg", 300), ArmKg = N(r, "arm_kg", 25), HandsLeastS = N(r, "hands_least_min", 4.5) * 60, HandsFullS = N(r, "hands_full_min", 10) * 60, HandsFullKg = N(r, "hands_full_kg", 100),
            SlowFresh = N(r, "slow_fresh", 1), SlowWorn = N(r, "slow_worn", 1), UrgentH = N(r, "urgent_h", 6), UrgentShare = N(r, "urgent_share", 0.25), IceUrgentSols = N(r, "ice_urgent_sols", 25), IceDireSols = N(r, "ice_dire_sols", 8), PartLoad = N(r, "part_load", 0.7), Solids = solids, SelfRun = r.GetProperty("self_run").EnumerateArray().Select(x => x.GetString()!).ToList(),
            RoverFromM = r.TryGetProperty("rover", out var rv) ? rv.GetProperty("from_m").GetDouble() : 0, RoverFromKg = r.TryGetProperty("rover", out var rw) ? rw.GetProperty("from_kg").GetDouble() : 0,
            HolesFromM = r.TryGetProperty("rover", out var h1) ? N(h1, "holes_from_m", 0) : 0, HolesStandOffM = r.TryGetProperty("rover", out var h2) ? N(h2, "holes_stand_off_m", 8) : 8, HolesEach = r.TryGetProperty("rover", out var h3) ? (int)N(h3, "holes_each", 2) : 2,
            HolesSpareH = r.TryGetProperty("rover", out var h4) ? N(h4, "holes_spare_h", 0.75) : 0.75, HolesTankM = r.TryGetProperty("rover", out var h5) ? N(h5, "holes_tank_m", 40) : 40, HolesWaitH = r.TryGetProperty("rover", out var h6) ? N(h6, "holes_wait_h", 12) : 12,
            TrayUrgentKg = r.TryGetProperty("rover", out var w1) ? N(w1, "tray_urgent_kg", 100) : 100, WalkWaterSols = r.TryGetProperty("rover", out var w2) ? N(w2, "walk_water_sols", 5) : 5,
            WalkDarkH = r.TryGetProperty("rover", out var w3) ? N(w3, "walk_dark_h", 1) : 1, WalkFlat = r.TryGetProperty("rover", out var w4) ? N(w4, "walk_flat", 0.3) : 0.3,
            TrayFromM = r.TryGetProperty("rover", out var rt) ? N(rt, "tray_from_m", 0) : 0, TrayLeastKg = r.TryGetProperty("rover", out var ru) ? N(ru, "tray_least_kg", 200) : 200,
            Studies = r.TryGetProperty("studies", out var st) ? st.EnumerateObject().ToDictionary(x => x.Name, x => x.Value.GetDouble(), StringComparer.Ordinal) : new Dictionary<string, double>(), ShopFromSol = N(r, "shop_from_sol", 0),
            Goal = r.TryGetProperty("goal", out var g) ? (g.GetProperty("kind").GetString()!, g.GetProperty("good").GetString()!, g.GetProperty("maker").GetString()!, g.GetProperty("count").GetInt32()) : null,
            StormMoreKg = r.TryGetProperty("storm", out var sk) ? N(sk, "more_kg", 0) : 0,
            Storm = r.TryGetProperty("storm", out var sm) ? sm.EnumerateObject().Where(x => x.Value.ValueKind == JsonValueKind.Array).ToDictionary(x => x.Name, x => (IReadOnlyList<string>)x.Value.EnumerateArray().Select(y => y.GetString()!).ToList(), StringComparer.Ordinal) : new Dictionary<string, IReadOnlyList<string>>(),
            Suits = r.TryGetProperty("suits", out var su) ? su.EnumerateObject().ToDictionary(x => x.Name, x => x.Value.GetDouble(), StringComparer.Ordinal) : new Dictionary<string, double>(),
            Outside = r.GetProperty("outside").EnumerateObject().ToDictionary(x => x.Name, x => x.Value.GetDouble(), StringComparer.Ordinal),
        };
    }
}

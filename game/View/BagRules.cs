using System.IO;
using System.Text.Json;

namespace MarsColony.View;

/// <summary>data/bags.json, read once: how the sacks on a roof and the bank of soil against its walls look. View only.</summary>
public sealed class BagRules
{
    public sealed record SackRule(float LongM, float WideM, float HighM, float Uneven, float Turn, float Squash, float SagM, int Edge, int Side, float SetInM, float DetailToM);
    public sealed record BankRule(float ReachM, float ReachLeast, float TopLeast, float WaveM, float Steep, float RunsOut, float LumpM, float WalkM, float OffRoomsM, float OffCablesM, float OffDoorsM,
        float HatchLow, float HatchHalfM, float BootsM, float CutM, float NearToM, float SeenToM, float SacksEveryM, float StonesPerM2, float StoneMinM, float StoneMaxM, float StoneSteep, float StonesToM);

    public static BagRules Book { get; private set; } = null!;
    public static void Open(string dataDir) => Book ??= new BagRules(Path.Combine(dataDir, "bags.json"));

    public readonly SackRule Sack;
    public readonly BankRule Bank;
    public readonly (float Share, Color Rgb)[] Cloth;
    public readonly float BankFirst;

    BagRules(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        static JsonElement Need(JsonElement of, string key) => of.TryGetProperty(key, out var v) ? v : throw new InvalidDataException($"bags.json: {key} is missing");
        static float F(JsonElement of, string key) => Need(of, key).GetSingle();
        JsonElement all = doc.RootElement, s = Need(all, "sack"), b = Need(all, "bank"), stone = Need(b, "stone_m");
        Sack = new(F(s, "long_m"), F(s, "wide_m"), F(s, "high_m"), F(s, "uneven"), Mathf.DegToRad(F(s, "turn_deg")), F(s, "squash"), F(s, "sag_m"), Need(s, "edge").GetInt32(), Need(s, "side").GetInt32(), F(s, "set_in_m"), F(s, "detail_to_m"));
        Bank = new(F(b, "reach_m"), F(b, "reach_least"), F(b, "top_least"), F(b, "wave_m"), F(b, "steep"), F(b, "runs_out"), F(b, "lump_m"), F(b, "walk_m"), F(b, "off_rooms_m"), F(b, "off_cables_m"), F(b, "off_doors_m"),
            F(b, "hatch_low"), F(b, "hatch_half_m"), F(b, "boots_m"), F(b, "cut_m"), F(b, "near_to_m"), F(b, "seen_to_m"), F(b, "sacks_every_m"), F(b, "stones_per_m2"), stone[0].GetSingle(), stone[1].GetSingle(), F(b, "stone_steep"), F(b, "stones_to_m"));
        Cloth = Need(all, "cloth").EnumerateArray().Select(c => { var v = Need(c, "rgb"); return (F(c, "share"), new Color(v[0].GetSingle(), v[1].GetSingle(), v[2].GetSingle())); }).ToArray();
        BankFirst = F(all, "bank_first");
    }
}

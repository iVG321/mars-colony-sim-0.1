using System.IO;
using System.Text.Json;

namespace MarsColony.View;

/// <summary>data/marks.json, read once a colony: the tread, and how worn ground is drawn.</summary>
public sealed class WearRules
{
    public sealed record TreadRule(double TyreM, double RidgeM, double PitchM, int Lugs, double PixelsAM, double BedM, double LugM, double RidgeHighM, double CrumbsM, double Shade, double ShadeAtM, double Churned, double Pale)
    {
        public double WideM => TyreM + 2 * RidgeM;
        public double LongM => PitchM * Lugs;
    }
    /// <summary>A stage of the target sheet: from this many passes on.</summary>
    public sealed record Stage(double Passes, double Load, double AsideM, double HalfM, double Deep, double Bank);
    public sealed record Kind(Stage[] Stages, int Shared, double UnitM, double Dark, double TyreHalfM, double SoftM, double RidgeAtM, double RidgeM, double Streaks, double StanceM)
    {
        /// <summary>How far along the stages these passes are: 1 the first, 7 the last, smooth between; under 1 for less than a pass.</summary>
        public double At(double passes, int vehicles)
        {
            if (passes < Stages[0].Passes) return Math.Max(0, passes / Stages[0].Passes);
            int most = Shared > 0 && vehicles < Shared ? Beds : Stages.Length;
            for (int k = 1; k < most; k++)
                if (passes < Stages[k].Passes) return k + Math.Log(passes / Stages[k - 1].Passes) / Math.Log(Stages[k].Passes / Stages[k - 1].Passes);
            return most;
        }
        /// <summary>The stages that still have lanes; the ones after are beds.</summary>
        public int Beds => Array.FindIndex(Stages, s => s.HalfM > 0) is var k and >= 0 ? k : Stages.Length;
    }

    public readonly TreadRule Tread;
    public readonly Kind Wheels, Boots;
    public readonly float Relief, Darkest, Brightest, BrokenM, Broken, LaneDark;
    public readonly double Slump, CutLoad, CutMost, TileM, NearM;
    public readonly Vector3 DustColour;
    public readonly float SoftLight, WearRelief, DustGrain, Crust, CrustM;
    public readonly int Pixels, NearTiles, MostTiles, Uploads, Batch;
    public readonly float HoldSols, GoneSols, SeenM, SharpMpx, GoneMpx, Strength;
    public readonly float PrintDeepM, PrintSharpMpx, PrintGoneMpx, PrintBuried;
    public readonly int MostBatches, MarksABatch;
    public readonly double PieceM, LiftM;

    public WearRules(string dataDir)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(System.IO.Path.Combine(dataDir, "marks.json")));
        static JsonElement Need(JsonElement of, string key) => of.TryGetProperty(key, out var v) ? v : throw new InvalidDataException($"marks.json: {key} is missing");
        static double D(JsonElement of, string key) => Need(of, key).GetDouble();
        static float F(JsonElement of, string key) => Need(of, key).GetSingle();
        static int I(JsonElement of, string key) => Need(of, key).GetInt32();
        static double Or(JsonElement of, string key) => of.TryGetProperty(key, out var v) ? v.GetDouble() : 0;
        static Kind K(JsonElement k) => new(Need(k, "stages").EnumerateArray().Select(s => new Stage(D(s, "passes"), Or(s, "load"), Or(s, "aside_m"), Or(s, "half_m"), Or(s, "deep"), Or(s, "bank"))).ToArray(),
            I(k, "shared"), D(k, "unit_m"), D(k, "dark"), D(k, "tyre_half_m"), D(k, "soft_m"), D(k, "ridge_at_m"), D(k, "ridge_m"), D(k, "streaks"), Or(k, "stance_m"));
        JsonElement all = doc.RootElement, t = Need(all, "tread"), light = Need(all, "light"), layers = Need(all, "layers"), tiles = Need(all, "tiles"), fresh = Need(all, "fresh");
        Tread = new(D(t, "tyre_m"), D(t, "ridge_m"), D(t, "pitch_m"), I(t, "lugs"), D(t, "pixels_a_m"), D(t, "bed_deep_m"), D(t, "lug_deep_m"), D(t, "ridge_high_m"), D(t, "crumbs_m"), D(t, "shade"), D(t, "shade_at_m"), D(t, "churned"), D(t, "pale"));
        Relief = F(light, "relief"); Darkest = F(light, "darkest"); Brightest = F(light, "brightest");
        BrokenM = F(all, "broken_m"); Broken = F(all, "broken"); LaneDark = F(all, "lane_dark");
        Wheels = K(Need(all, "wheels")); Boots = K(Need(all, "boots"));
        Slump = D(layers, "slump"); CutLoad = D(layers, "cut_load"); CutMost = D(layers, "cut_most");
        var c = Need(layers, "dust_colour").EnumerateArray().Select(x => x.GetSingle()).ToArray(); DustColour = new(c[0], c[1], c[2]);
        SoftLight = F(layers, "soft_light"); WearRelief = F(layers, "relief"); DustGrain = F(layers, "dust_grain"); Crust = F(layers, "crust"); CrustM = F(layers, "crust_m");
        TileM = D(tiles, "tile_m"); Pixels = I(tiles, "pixels"); NearTiles = I(tiles, "near_tiles"); NearM = D(tiles, "near_m"); MostTiles = I(tiles, "most_tiles"); Uploads = I(tiles, "uploads"); Batch = I(tiles, "batch");
        HoldSols = F(fresh, "hold_sols"); GoneSols = F(fresh, "gone_sols"); SeenM = F(fresh, "seen_m"); SharpMpx = F(fresh, "sharp_mpx"); GoneMpx = F(fresh, "gone_mpx"); Strength = F(fresh, "strength");
        MostBatches = I(fresh, "most_batches"); MarksABatch = I(fresh, "marks_a_batch"); PieceM = D(fresh, "piece_m"); LiftM = D(fresh, "lift_m");
        var print = Need(all, "print"); PrintDeepM = F(print, "deep_m"); PrintSharpMpx = F(print, "sharp_mpx"); PrintGoneMpx = F(print, "gone_mpx"); PrintBuried = F(print, "buried");
        if (Pixels % 4 != 0) throw new InvalidDataException("marks.json: tiles.pixels must be a multiple of 4");
    }
}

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
    public sealed record Kind(Stage[] Stages, int Shared, double UnitM, double Dark, double TyreHalfM, double SoftM, double RidgeAtM, double RidgeM, double Streaks, double EdgeM)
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

    /// <summary>A stage of a path: how wide, dark, deep and rough the strip is, and the single prints about it.</summary>
    public sealed record BootStage(double Passes, double HalfM, double Dark, double DeepM, double Walks, double AsideM, double Scuff, double Rock);
    public sealed record BootKind(BootStage[] Stages, double StanceM, double RaggedM, double PrintsGone, double WanderM, double StretchM, double RockHalfM, double RockLongM, double RockWideM, double RockUneven, double RockAsideM)
    {
        public double At(double passes)
        {
            if (passes < Stages[0].Passes) return Math.Max(0, passes / Stages[0].Passes);
            for (int k = 1; k < Stages.Length; k++)
                if (passes < Stages[k].Passes) return k + Math.Log(passes / Stages[k - 1].Passes) / Math.Log(Stages[k].Passes / Stages[k - 1].Passes);
            return Stages.Length;
        }
        /// <summary>The path at s along the stages, smooth between two; under the first it is a first walk half gone.</summary>
        public BootStage Mid(double s)
        {
            int a = Math.Clamp((int)Math.Floor(s), 1, Stages.Length); var x = Stages[a - 1]; var y = Stages[Math.Min(a, Stages.Length - 1)]; double f = Math.Clamp(s - a, 0, 1), few = Math.Min(1, s);
            double M(double p, double q) => p + (q - p) * f;
            return new(0, M(x.HalfM, y.HalfM), M(x.Dark, y.Dark) * few, M(x.DeepM, y.DeepM) * few, M(x.Walks, y.Walks) * few, M(x.AsideM, y.AsideM), M(x.Scuff, y.Scuff), M(x.Rock, y.Rock));
        }
    }

    public readonly TreadRule Tread;
    public readonly Kind Wheels;
    public readonly BootKind Boots;
    public readonly float Relief, Darkest, Brightest, BrokenM, Broken, LaneDark;
    public readonly double Slump, CutLoad, CutMost, TileM, NearM;
    public readonly Vector3 DustColour;
    public readonly float SoftLight, WearRelief, DustGrain, Crust, CrustM, PathCrustM, PathCrustTurn, PathWhole, CrustHighM, CrustSand, CrustThins, PressedGrain, PressedHighM;
    public readonly int Pixels, NearTiles, BootTiles, MostTiles, Uploads, Batch;
    public readonly float HoldSols, GoneSols, PackedGoneSols, PackedStrength, SeenM, SharpMpx, GoneMpx, Strength;
    public readonly float PrintDeepM, PrintSharpMpx, PrintGoneMpx, PrintBuried, PrintCrispN, PrintWornN, PrintHoldSols, PrintGoneSols, PrintPackedStrength;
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
            I(k, "shared"), D(k, "unit_m"), D(k, "dark"), D(k, "tyre_half_m"), D(k, "soft_m"), D(k, "ridge_at_m"), D(k, "ridge_m"), D(k, "streaks"), D(k, "edge_m"));
        JsonElement all = doc.RootElement, t = Need(all, "tread"), light = Need(all, "light"), layers = Need(all, "layers"), tiles = Need(all, "tiles"), fresh = Need(all, "fresh");
        Tread = new(D(t, "tyre_m"), D(t, "ridge_m"), D(t, "pitch_m"), I(t, "lugs"), D(t, "pixels_a_m"), D(t, "bed_deep_m"), D(t, "lug_deep_m"), D(t, "ridge_high_m"), D(t, "crumbs_m"), D(t, "shade"), D(t, "shade_at_m"), D(t, "churned"), D(t, "pale"));
        Relief = F(light, "relief"); Darkest = F(light, "darkest"); Brightest = F(light, "brightest");
        BrokenM = F(all, "broken_m"); Broken = F(all, "broken"); LaneDark = F(all, "lane_dark");
        Wheels = K(Need(all, "wheels")); var b = Need(all, "boots");
        Boots = new(Need(b, "stages").EnumerateArray().Select(s => new BootStage(D(s, "passes"), D(s, "half_m"), D(s, "dark"), D(s, "deep_m"), D(s, "walks"), D(s, "aside_m"), D(s, "scuff"), D(s, "rock"))).ToArray(), D(b, "stance_m"), D(b, "ragged_m"), D(b, "prints_gone"), D(b, "wander_m"), D(b, "stretch_m"), D(b, "rock_half_m"), D(b, "rock_long_m"), D(b, "rock_wide_m"), D(b, "rock_uneven"), D(b, "rock_aside_m"));
        Slump = D(layers, "slump"); CutLoad = D(layers, "cut_load"); CutMost = D(layers, "cut_most");
        var c = Need(layers, "dust_colour").EnumerateArray().Select(x => x.GetSingle()).ToArray(); DustColour = new(c[0], c[1], c[2]);
        SoftLight = F(layers, "soft_light"); WearRelief = F(layers, "relief"); DustGrain = F(layers, "dust_grain"); PressedGrain = F(layers, "pressed_grain"); PressedHighM = F(layers, "pressed_high_m"); Crust = F(layers, "crust"); CrustM = F(layers, "crust_m"); PathCrustM = F(layers, "path_crust_m"); PathCrustTurn = F(layers, "path_crust_turn_deg"); PathWhole = F(layers, "path_whole"); CrustHighM = F(layers, "crust_high_m"); CrustSand = F(layers, "crust_sand"); CrustThins = F(layers, "crust_thins");
        TileM = D(tiles, "tile_m"); Pixels = I(tiles, "pixels"); NearTiles = I(tiles, "near_tiles"); BootTiles = I(tiles, "boot_tiles"); NearM = D(tiles, "near_m"); MostTiles = I(tiles, "most_tiles"); Uploads = I(tiles, "uploads"); Batch = I(tiles, "batch");
        HoldSols = F(fresh, "hold_sols"); GoneSols = F(fresh, "gone_sols"); PackedGoneSols = F(fresh, "packed_gone_sols"); PackedStrength = F(fresh, "packed_strength"); SeenM = F(fresh, "seen_m"); SharpMpx = F(fresh, "sharp_mpx"); GoneMpx = F(fresh, "gone_mpx"); Strength = F(fresh, "strength");
        MostBatches = I(fresh, "most_batches"); MarksABatch = I(fresh, "marks_a_batch"); PieceM = D(fresh, "piece_m"); LiftM = D(fresh, "lift_m");
        var print = Need(all, "print"); PrintDeepM = F(print, "deep_m"); PrintSharpMpx = F(print, "sharp_mpx"); PrintGoneMpx = F(print, "gone_mpx"); PrintBuried = F(print, "buried"); PrintCrispN = F(print, "crisp_n"); PrintWornN = F(print, "worn_n"); PrintHoldSols = F(print, "hold_sols"); PrintGoneSols = F(print, "gone_sols"); PrintPackedStrength = F(print, "packed_strength");
        if (NearTiles > 254 || BootTiles > 254) throw new InvalidDataException("marks.json: at most 254 near_tiles and boot_tiles");
        if (MostTiles > 4000) throw new InvalidDataException("marks.json: at most 4000 most_tiles");
        if (Pixels % 4 != 0) throw new InvalidDataException("marks.json: tiles.pixels must be a multiple of 4");
    }
}

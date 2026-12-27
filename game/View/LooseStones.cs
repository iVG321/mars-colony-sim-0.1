using System.Collections.Concurrent;
using System.IO;
using System.Text.Json;
using MarsColony.View.Models;
using MarsColony.World;

namespace MarsColony.View;

/// <summary>data/stones.json, read once a colony: the loose stones, and the ground's own grain and colours between them.</summary>
public sealed class StoneRules
{
    public sealed record Size(string Name, float PatchM, float MinM, float MaxM, float Steep, float PerM2, float Bare, int Corners, float ReachM, int Shapes, SlabRule? Rock, (float Low, float High) Tall, float Tone, bool Block);
    /// <summary>Broken slabs, on open bedrock only.</summary>
    public sealed record SlabRule(float ClumpM, float Flat, float Steep, float LowM, float HighM, float FaceM, float Along, float Lean, Color Rgb, Color Dust);
    /// <summary>TallSteep: how much rarer the tall ones are than the flat.</summary>
    public sealed record LieRule(float LowM, float TallM, float TallSteep, float NarrowM, float WideM, float Skew, float Lean, float SunkFrom, float SunkTo);

    public sealed record BedRule(float SlabM, float Whole, float HighM, Vector3 Colour, float Sand, Vector2 Seen);

    public readonly Size[] Sizes;
    public readonly BedRule Bed;
    /// <summary>The picture of them for far off (FarStones). Pixels: along a chunk, 0 for none; Seen: metres a pixel, from where to where it comes in; Keep: how its contrast is held as it shrinks.</summary>
    public readonly BakeRule Bake;
    public sealed record BakeRule(int Pixels, float LeastM, float HighM, Vector2 Seen, Vector3 Tone, Vector2 Stands, Vector2 Keep, Vector3 Lag, Vector2 LagFrom, Vector3 LagSeen, Vector3 Bare, float LateS, float ComesInS);
    /// <summary>Where the wind's ripples lie (GroundSheets), and which of the two strengths is drawn.</summary>
    public readonly RippleRule Ripples;
    public sealed record RippleRule(float OpenFrom, float OpenTo, float Floor, float Sand, float Lee, float LeeFromM, float LeeLong, Vector2 BaseM);
    /// <summary>--ripples 1 or 2: the soft or the strong ones, whatever data/stones.json picks.</summary>
    public static int RipplePick;
    public readonly LieRule Lie;
    public readonly (float Share, Color Rgb)[] Colours;
    public readonly float Lighter, GonePx, WholePx, SweptFrom, SweptTo, YardFrom, YardTo, Shade, LiftM, Longest;
    public readonly int Uploads, Workers;
    public readonly (string Name, Vector3 Rgb)[] Regolith;
    /// <summary>The rock's skin, each as rock_skin.gdshaderinc and stone.gdshader name it.</summary>
    public readonly (string Name, Variant Value)[] Skin;
    /// <summary>How a stone sits in the ground: its dark foot and the ground's light on it (seat.gdshaderinc), the seam round it (seam.gdshader), and how much of a low sky its shadow takes.</summary>
    public readonly (string Name, Variant Value)[] Seat, Seam;
    public readonly SeatRule Sits;
    public sealed record SeatRule(float Wide, int LeastCorners, float FromM, float LowSky, Vector3 Far, Vector4 Now);
    /// <summary>The ground's own grit and its small ups and downs, each as ground.gdshader names it.</summary>
    public readonly (string Name, Variant Value)[] Ground;

    public StoneRules(string dataDir)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dataDir, "stones.json")));
        static JsonElement Need(JsonElement of, string key) => of.TryGetProperty(key, out var v) ? v : throw new InvalidDataException($"stones.json: {key} is missing");
        static float F(JsonElement of, string key) => Need(of, key).GetSingle();
        static (float A, float B) Two(JsonElement of, string key) { var v = Need(of, key); return (v[0].GetSingle(), v[1].GetSingle()); }
        static Vector2 V2(JsonElement of, string key) { var (x, y) = Two(of, key); return new(x, y); }
        static Vector3 V3(JsonElement of, string key) { var v = Need(of, key); return new(v[0].GetSingle(), v[1].GetSingle(), v[2].GetSingle()); }
        static SlabRule Slabs(JsonElement r) { Color C(string key) { var c = Need(r, key); return new(c[0].GetSingle(), c[1].GetSingle(), c[2].GetSingle()); } return new(F(r, "clump_m"), F(r, "flat"), F(r, "steep"), Two(r, "high_m").A, Two(r, "high_m").B, F(r, "face_m"), F(r, "along"), Mathf.DegToRad(F(r, "lean_deg")), C("rgb"), C("dust")); }
        var all = doc.RootElement;
        var det = Need(all, "detail"); string pick = Need(det, "pick").GetString()!; var level = Need(Need(det, "levels"), pick); float reach = F(level, "reach");
        Sizes = Need(all, "sizes").EnumerateArray().Select(s => new Size(Need(s, "name").GetString()!, F(s, "patch_m"), Two(s, "radius_m").A, Two(s, "radius_m").B, F(s, "steep"), F(s, "per_m2"), F(s, "bare"),
            Need(s, "corners").GetInt32(), reach * F(s, "reach_m"), Need(s, "shapes").GetInt32(), s.TryGetProperty("rock", out var r) ? Slabs(r) : null, Two(s.TryGetProperty("tall", out _) ? s : Need(all, "lie"), "tall"), s.TryGetProperty("tone", out var tone) ? tone.GetSingle() : 1, s.TryGetProperty("block", out var bl) && bl.GetBoolean())).ToArray();
        foreach (var s in Sizes)
            if (ViewStyle.TerrainChunkM % s.PatchM != 0) throw new InvalidDataException($"stones.json: patch_m of {s.Name} does not divide {ViewStyle.TerrainChunkM} m");
        JsonElement l = Need(all, "lie"), k = Need(all, "look");
        Lie = new(Two(l, "tall").A, Two(l, "tall").B, F(l, "tall_steep"), Two(l, "narrow").A, Two(l, "narrow").B, F(l, "skew"), Mathf.DegToRad(F(l, "lean_deg")), Two(l, "sunk").A, Two(l, "sunk").B);
        var far = Need(all, "from_far"); Bake = new(Need(level, "far_pixels").GetInt32(), F(far, "least_m"), F(far, "high_m"), V2(far, "seen_m_a_pixel"), V3(far, "tone"), V2(far, "stands"), V2(far, "keep"), V3(far, "lag"), V2(far, "lag_from"), V3(far, "lag_seen"), V3(far, "bare"), F(far, "late_ms") / 1000, F(far, "comes_in_s"));
        var skin = Need(all, "skin"); Vector3 Dust = new(Need(skin, "dust")[0].GetSingle(), Need(skin, "dust")[1].GetSingle(), Need(skin, "dust")[2].GetSingle());
        Skin = [("rock_dust", new Color(Dust.X, Dust.Y, Dust.Z)), ("rock_dusty", F(skin, "dusty")), ("rock_beds", F(skin, "beds")), ("rock_faces", new Vector2(Two(skin, "faces").A, Two(skin, "faces").B)), ("rock_cracks", F(skin, "cracks")), ("rock_grit", F(skin, "grain")), ("rock_most_m", F(skin, "most_m")), ("sand", new Vector2(Two(skin, "sand").A, Two(skin, "sand").B))];
        var big = Need(all, "boulders"); var seat = Need(all, "seat"); var crack = Need(big, "cracks"); var beds = Need(big, "layers"); var now = Need(seat, "by_light");
        Skin = [.. Skin, ("rock_big_m", F(big, "from_radius_m")), ("boulder_crack", new Vector4(crack[0].GetSingle(), crack[1].GetSingle(), crack[2].GetSingle(), crack[3].GetSingle())), ("boulder_beds", V3(big, "layers")), ("boulder_faces", V2(big, "faces")), ("boulder_chips", V2(big, "chips")), ("boulder_dust", F(big, "dust"))];
        var soil = Need(Need(all, "grain"), "dusty");
        Seat = [("seat_foot", V3(seat, "foot")), ("seat_bounce", F(seat, "bounce")), ("seat_stain", V2(seat, "stain")), ("seat_splash", F(seat, "splash_m")), ("seat_soil", new Vector3(soil[0].GetSingle(), soil[1].GetSingle(), soil[2].GetSingle()))];
        Seam = [("seam", F(seat, "seam")), ("seam_tone", V3(seat, "seam_tone")), ("seam_lee", F(seat, "seam_lee")), ("seam_px", V2(seat, "seam_px")), ("far_stones_seen", Bake.Seen), ("lift_m", F(k, "shade_lift_m"))];
        Sits = new(F(seat, "seam_wide"), Need(seat, "seam_corners").GetInt32(), F(seat, "seam_from_m"), F(seat, "low_sky"), V3(seat, "far"), new(now[0].GetSingle(), now[1].GetSingle(), now[2].GetSingle(), now[3].GetSingle()));
        var bed = Need(all, "bedrock"); var tint = Need(bed, "colour");
        Bed = new(F(bed, "slab_m"), F(bed, "whole"), F(bed, "high_m"),
            new Vector3(tint[0].GetSingle(), tint[1].GetSingle(), tint[2].GetSingle()), F(bed, "sand"), new Vector2(Two(bed, "seen_m_a_pixel").A, Two(bed, "seen_m_a_pixel").B));
        Colours = Need(all, "colours").EnumerateArray().Select(c => { var v = Need(c, "rgb"); return (F(c, "share"), new Color(v[0].GetSingle(), v[1].GetSingle(), v[2].GetSingle())); }).ToArray();
        Lighter = F(all, "lighter"); Uploads = Need(all, "uploads").GetInt32(); Workers = Need(all, "workers").GetInt32();
        GonePx = F(k, "gone_px"); WholePx = F(k, "whole_px"); SweptFrom = F(k, "swept_from"); SweptTo = F(k, "swept_to"); YardFrom = F(k, "yard_from"); YardTo = F(k, "yard_to");
        var g = Need(all, "grain"); static Vector3 C3(JsonElement of, string key) { var c = Need(of, key); return new(c[0].GetSingle(), c[1].GetSingle(), c[2].GetSingle()); }
        var o = Need(all, "from_afar");
        Vector2 V(JsonElement of, string key) { var (x, y) = Two(of, key); return new Vector2(x, y); }
        Ground = [("grit_tile_m", new Vector3(Need(g, "tiles_m")[0].GetSingle(), Need(g, "tiles_m")[1].GetSingle(), Need(g, "tiles_m")[2].GetSingle())), ("grit_much", V(g, "much")), ("grit_tone", F(g, "tone")), ("grit_stands", F(g, "stands")), ("grit_shade", F(g, "shade")), ("dip_m", V(g, "dip_m")), ("dip_high_m", V(g, "dip_high_m")),
            ("fine_ripple_m", F(g, "ripple_m")), ("fine_ripple_high_m", F(g, "ripple_high_m")), ("fine_ripple_from", V(g, "ripple_from")),
            ("stony_from", V(o, "from_m_a_pixel")), ("stony_tone", C3(o, "thick")), ("stony_bare", C3(o, "bare"))];
        var up = Need(all, "from_high_up"); var rip = Need(all, "ripples"); var ys = Need(rip, "strengths")[Math.Clamp(RipplePick > 0 ? RipplePick : Need(rip, "pick").GetInt32(), 1, Need(rip, "strengths").GetArrayLength()) - 1];
        var where = Need(rip, "where"); Ripples = new(Two(where, "open").A, Two(where, "open").B, F(where, "crater_floor"), F(where, "sand"), F(where, "lee"), F(where, "lee_from_m"), F(where, "lee_long"), V(where, "base_m"));
        Vector4 V4(JsonElement of, string key) { var v = Need(of, key); return new(v[0].GetSingle(), v[1].GetSingle(), v[2].GetSingle(), v[3].GetSingle()); }
        Ground = [.. Ground, ("far_keep", F(up, "keep")), ("far_paths", F(up, "paths")), ("cluster_tile_m", C3(up, "clusters_m")), ("cluster_tone", C3(up, "clusters_tone")), ("cluster_soft", F(up, "clusters_soft")), ("cluster_seen_1", V4(up, "seen_1")), ("cluster_seen_2", V4(up, "seen_2")), ("cluster_seen_3", V4(up, "seen_3")),
            ("track_relief", C3(up, "track_relief")), ("ripple_m", V(rip, "long_m")), ("ripple_seen_1", V4(rip, "seen_1")), ("ripple_seen_2", V4(rip, "seen_2")), ("ripple_close", F(rip, "close")), ("ripple_old", V(rip, "sand_seen")),
            ("ripple_steep", F(ys, "steep")), ("ripple_lee", F(ys, "lee")), ("ripple_crest", F(ys, "crest")), ("ripple_stand", F(ys, "stands"))];
        Regolith = new[] { "dusty", "sparse", "gravel", "rocky" }.Select(n => { var v = Need(g, n); return ("soil_" + n, new Vector3(v[0].GetSingle(), v[1].GetSingle(), v[2].GetSingle())); }).ToArray();
        Shade = F(k, "shade"); LiftM = F(k, "shade_lift_m"); Longest = F(k, "longest");
    }
}

/// <summary>
/// The loose stones on the plain, from grit to stones a colonist could trip over: every one a flat flake of broken bedrock (<see cref="Stones.Flake"/>), half sunk in the sand, with its
/// shadow laid on the ground beside it (art/shaders/stone_shade.gdshader). None is in the ground's own shader: drawn there they were soft lumps, and every pixel of the plain paid
/// for them. They come and go in patches round the camera, each size with its own reach, built on workers from the map's seed alone, so a place always has the same stones.
/// A child of the terrain: map metres.
/// </summary>
public sealed partial class LooseStones : Node3D
{
    /// <summary>What a patch needs to know of the ground: the land as it is now.</summary>
    public sealed record Under(Land Land, Func<int, int, bool> FineChunk, IReadOnlyList<Rect2> KeepClear);

    sealed class Patch { public MultiMeshInstance3D? Stones; public float[] Own = []; public int Shown; public int Gen; public bool Asked; }
    sealed record Heap(int Size, (int, int) At, int Gen, float[] Buffer, float[] Own);

    readonly StoneRules _q;
    readonly WorldMap _map;
    readonly ulong _seed;
    readonly Func<Under> _under;
    readonly Mesh[][] _shapes, _bare;   // with their shadow and seam, and without
    readonly Dictionary<(int, int), Patch>[] _patches;
    readonly ConcurrentQueue<Heap> _done = new();
    /// <summary>The first of them go at this share of their size's reach, the last at the end of it (in the shader too).</summary>
    const float Near = 0.45f;
    int _inFlight;
    float _lens = 1;

    public ShaderMaterial Stone { get; } = new() { Shader = GD.Load<Shader>("res://art/shaders/stone.gdshader") };
    /// <summary>The broken slabs of bedrock: the ground's own skin on them.</summary>
    public ShaderMaterial Slabs { get; } = new() { Shader = GD.Load<Shader>("res://art/shaders/slab.gdshader") };
    public ShaderMaterial Shade { get; } = new() { Shader = GD.Load<Shader>("res://art/shaders/stone_shade.gdshader"), RenderPriority = -2 };
    public ShaderMaterial Seam { get; } = new() { Shader = GD.Load<Shader>("res://art/shaders/seam.gdshader"), RenderPriority = -1 };
    /// <summary>True when all that is in reach is laid (screenshots wait for it).</summary>
    public bool Settled { get; private set; }

    public LooseStones(StoneRules rules, WorldMap map, Func<Under> under)
    {
        Name = "LooseStones";
        _q = rules; _map = map; _under = under;
        _seed = ViewStyle.PebbleSeed ^ (ulong)map.Seed;
        ArrayMesh Shape(StoneRules.Size s, int k, int i) => s.Rock != null ? Stones.Slab(ViewStyle.PebbleSeed + (ulong)(100 * k + i), s.Corners) : s.Block ? Stones.Make(ViewStyle.PebbleSeed + (ulong)(100 * k + i), 1.1f, 1, s.Corners) : Stones.Flake(ViewStyle.PebbleSeed + (ulong)(100 * k + i), s.Corners);
        Mesh[][] All(Func<StoneRules.Size, ArrayMesh, Mesh> with) => rules.Sizes.Select((s, k) => Enumerable.Range(0, s.Shapes).Select(i => with(s, Shape(s, k, i))).ToArray()).ToArray();
        _bare = All((s, m) => { m.SurfaceSetMaterial(0, s.Rock != null ? Slabs : Stone); return m; });
        // the slabs are big enough for the sun's own shadows, and lie on rock
        _shapes = All((s, m) => { if (s.Rock == null) return Stones.Seated(m, rules.Sits.Wide, Math.Max(rules.Sits.LeastCorners, s.Corners), Stone, Shade, s.MaxM > rules.Sits.FromM ? Seam : null); m.SurfaceSetMaterial(0, Slabs); return m; });
        _patches = rules.Sizes.Select(_ => new Dictionary<(int, int), Patch>()).ToArray();
        foreach (var (name, value) in rules.Skin) Stone.SetShaderParameter(name, value);
        foreach (var (name, value) in rules.Skin) Slabs.SetShaderParameter(name, value);
        foreach (var (name, value) in rules.Seat) Stone.SetShaderParameter(name, value);
        foreach (var (name, value) in rules.Seam) Seam.SetShaderParameter(name, value);
        if (rules.Sizes.FirstOrDefault(s => s.Rock != null)?.Rock is { } bed) Slabs.SetShaderParameter("rock_dust", bed.Dust);
        foreach (var m in Looks)
        {
            m.SetShaderParameter("pixels", new Vector2(rules.GonePx, rules.WholePx));
            m.SetShaderParameter("near_share", Near);
            m.SetShaderParameter("swept", new Vector2(rules.SweptFrom, rules.SweptTo));
            m.SetShaderParameter("yard", new Vector2(rules.YardFrom, rules.YardTo));
        }
        Shade.SetShaderParameter("shade", rules.Shade); Shade.SetShaderParameter("lift_m", rules.LiftM); Shade.SetShaderParameter("longest", rules.Longest);
    }

    ShaderMaterial[] Looks => [Stone, Slabs, Shade, Seam];

    /// <summary>The light from the sky (WorldLayer.Fill), linear; low: 1 by a sun on the horizon in clear air.</summary>
    public void Fill(Vector3 fill, float low) { Shade.SetShaderParameter("sky_fill", fill); Shade.SetShaderParameter("low_sky", _q.Sits.LowSky * low); }

    /// <summary>The ground in this box (map metres) was shaped again: its patches are laid anew, the old ones stay until then.</summary>
    public void Changed(Rect2 box)
    {
        for (int k = 0; k < _patches.Length; k++)
            foreach (var (at, p) in _patches[k])
                if (BoxOf(k, at).Intersects(box)) { p.Gen++; p.Asked = false; }
    }

    Rect2 BoxOf(int size, (int I, int J) at) { float m = _q.Sizes[size].PatchM; return new Rect2(at.I * m, at.J * m, m, m); }

    /// <summary>Each frame, the camera's place in map metres and how much nearer things must come for its lens. spare: false when the ground itself had work in this frame. covered: nobody sees the picture yet, so it may take its time over what is ready.</summary>
    public void Follow(Vector3 eye, float lens, bool spare, bool covered = false)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        double ms = covered ? GameSettings.CurtainWorkMs : 1;
        for (int n = 0, most = covered ? int.MaxValue : spare ? _q.Uploads : 1; n < most && (n == 0 || clock.Elapsed.TotalMilliseconds < ms) && _done.TryDequeue(out var r); n++) Lay(r);
        if (lens != _lens) { _lens = lens; foreach (var m in Looks) m.SetShaderParameter("lens", lens); }
        var under = _under();
        bool all = true;
        for (int k = 0; k < _patches.Length; k++)
        {
            var s = _q.Sizes[k];
            float reach = s.ReachM * lens, m = s.PatchM;
            var held = _patches[k];
            foreach (var at in held.Keys.Where(at => Off(k, at, eye) > 1.25f * reach).ToArray()) { Free(held[at]); held.Remove(at); }
            int i0 = Math.Max(0, Mathf.FloorToInt((eye.X - reach) / m)), i1 = Math.Min(Mathf.CeilToInt((float)_map.WidthM / m) - 1, Mathf.FloorToInt((eye.X + reach) / m));
            int j0 = Math.Max(0, Mathf.FloorToInt((eye.Z - reach) / m)), j1 = Math.Min(Mathf.CeilToInt((float)_map.DepthM / m) - 1, Mathf.FloorToInt((eye.Z + reach) / m));
            var due = new List<(float Off, (int, int) At)>();
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                    if (Off(k, (i, j), eye) is var off && off < reach && !(held.TryGetValue((i, j), out var p) && p.Asked)) due.Add((off, (i, j)));
            if (due.Count > 0) all = false;
            // the ones that last longest come first in a patch, so those too far off to be seen are not even sent (stones.gdshaderinc: left_of)
            foreach (var (at, p) in held)
            {
                if (p.Stones == null) continue;
                float least = (Off(k, at, eye) / reach - Near) / (1 - Near);
                int first = Array.BinarySearch(p.Own, -least), show = least <= 0 ? p.Own.Length : first < 0 ? ~first : first;
                if (show == p.Shown) continue;
                p.Shown = show; p.Stones.Multimesh.VisibleInstanceCount = show; p.Stones.Visible = show > 0;
            }
            foreach (var (_, at) in due.OrderBy(d => d.Off))
            {
                if (_inFlight >= (covered ? GameSettings.CurtainPatches : _q.Workers)) break;
                if (!held.TryGetValue(at, out var p)) held[at] = p = new Patch();
                p.Asked = true;
                int gen = p.Gen, size = k;
                Interlocked.Increment(ref _inFlight);
                Task.Run(() =>
                {
                    try { var (b, own) = Strew(size, at, under); _done.Enqueue(new Heap(size, at, gen, b, own)); }
                    finally { Interlocked.Decrement(ref _inFlight); }
                });
            }
        }
        Settled = all && _inFlight == 0 && _done.IsEmpty;
    }

    /// <summary>How far a patch's nearest edge is from the camera, heights and all.</summary>
    float Off(int size, (int, int) at, Vector3 eye)
    {
        var b = BoxOf(size, at);
        float x = Mathf.Clamp(eye.X, b.Position.X, b.End.X), z = Mathf.Clamp(eye.Z, b.Position.Y, b.End.Y);
        return new Vector3(eye.X - x, eye.Y - _map.HeightAtMap(Math.Min(x, _map.WidthM - 1), Math.Min(z, _map.DepthM - 1)), eye.Z - z).Length();
    }

    static void Free(Patch p) { p.Stones?.QueueFree(); p.Stones = null; }

    void Lay(Heap r)
    {
        if (!_patches[r.Size].TryGetValue(r.At, out var p) || p.Gen != r.Gen) return;
        Free(p);
        p.Own = r.Own; p.Shown = r.Own.Length;
        if (r.Own.Length == 0) return;
        var s = _q.Sizes[r.Size];
        var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = _shapes[r.Size][(int)(Mix(_seed, r.At.Item1, r.At.Item2) % (ulong)s.Shapes)], InstanceCount = r.Own.Length };
        multi.Buffer = r.Buffer;
        var box = multi.GetAabb().Grow(s.MaxM * _q.Longest);
        AddChild(p.Stones = new() { Multimesh = multi, CastShadow = s.Rock != null ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = box, Position = new Vector3(r.At.Item1 * s.PatchM, 0, r.At.Item2 * s.PatchM) });
    }

    /// <summary>For the frame timer: all of them off or on, or without their shadows and seams.</summary>
    public void Show(bool stones, bool shades)
    {
        for (int k = 0; k < _patches.Length; k++)
            foreach (var (at, p) in _patches[k])
                if (p.Stones != null) { p.Stones.Visible = stones && p.Shown > 0; p.Stones.Multimesh.Mesh = (shades ? _shapes : _bare)[k][Array.FindIndex(_shapes[k], m => m == p.Stones.Multimesh.Mesh) is var i and >= 0 ? i : Array.FindIndex(_bare[k], m => m == p.Stones.Multimesh.Mesh)]; }
    }

    // ---- how they lie (workers: nothing below touches the scene; where is the map's, World/StoneField.cs) -----------------------------------------------------

    static ulong Mix(ulong seed, int i, int j) => StoneField.Mix(seed, i, j);
    static float Noise(ulong seed, float x, float y) => StoneField.Noise(seed, x, y);

    /// <summary>The first numbers of a stone: its shape against its radius, and which way round it lies.</summary>
    (float Narrow, float Tall, float Skew, float Yaw) Shape(StoneRules.Size s, SplitMix64 rng)
    {
        var lie = _q.Lie;
        return ((float)rng.Uniform(lie.NarrowM, lie.WideM), s.Tall.Low + (s.Tall.High - s.Tall.Low) * Mathf.Pow((float)rng.Uniform(0, 1), lie.TallSteep), (float)rng.Uniform(-lie.Skew, lie.Skew), (float)rng.Uniform(0, Mathf.Tau));
    }

    /// <summary>Every stone from least radius up in a square of the map a whole number of patches wide: place (map metres), radius, narrow, tall, yaw. For FarStones' worker.</summary>
    public void Lying(Rect2 square, float least, Under under, Action<float, float, float, float, float, float> one)
    {
        for (int k = 0; k < _q.Sizes.Length; k++)
        {
            var s = _q.Sizes[k]; float m = s.PatchM;
            if (s.Rock != null || s.MinM < least) continue;
            for (int j = Mathf.RoundToInt(square.Position.Y / m); j < Mathf.RoundToInt(square.End.Y / m); j++)
                for (int i = Mathf.RoundToInt(square.Position.X / m); i < Mathf.RoundToInt(square.End.X / m); i++)
                    _map.Stones.Places(k, (i, j), (x, z, r, rng) => { var (narrow, tall, _, yaw) = Shape(s, rng); one(i * m + x, j * m + z, r, narrow, tall, yaw); });
        }
    }

    /// <summary>A patch's stones as the card takes them, 20 numbers each, and each one's own number, negated: the biggest first.</summary>
    (float[] Buffer, float[] Own) Strew(int size, (int I, int J) at, Under under)
    {
        var s = _q.Sizes[size]; var lie = _q.Lie;
        var box = BoxOf(size, at);
        float whole = _q.Colours.Sum(c => c.Share);
        bool fine = under.FineChunk((int)(box.GetCenter().X / ViewStyle.TerrainChunkM), (int)(box.GetCenter().Y / ViewStyle.TerrainChunkM));
        float grid = ViewStyle.TerrainChunkM / (fine ? ViewStyle.TerrainPadCells[0] : ViewStyle.TerrainLodCells[0]);
        var clear = under.KeepClear.Where(c => c.Grow(s.MaxM).Intersects(box)).ToArray();
        var land = under.Land;
        var all = new List<(float Own, int Row)>(1024); var rows = new List<float>(20 * 1024);   // one long row of numbers: a heap of small ones kept the memory's clean-up busy
        if (s.Rock is { } slab)
        {
            var rng = _map.Stones.Numbered(size, at);
            for (int left = (int)(s.PerM2 * box.Area); left > 0; left--)
            {
                float x = (float)rng.Uniform(0, box.Size.X), z = (float)rng.Uniform(0, box.Size.Y);
                if (Slab(s, slab, x, z, box.Position.X + x, box.Position.Y + z, (float)rng.Uniform(0, 1), rng, under, grid, clear) is { } row) { all.Add((row.Own, rows.Count)); rows.AddRange(row.Row); }
            }
        }
        else _map.Stones.Places(size, at, One);

        // one stone of radius r at a place in the patch
        void One(float x, float z, float r, SplitMix64 rng)
        {
            float mx = box.Position.X + x, mz = box.Position.Y + z;
            var (narrow, tall, skew, yaw) = Shape(s, rng);
            var turn = new Basis(Vector3.Up, yaw) * new Basis(new Vector3((float)rng.Uniform(-1, 1), 0, (float)rng.Uniform(-1, 1) + 0.01f).Normalized(), (float)rng.Uniform(-lie.Lean, lie.Lean));
            float sunk = (float)rng.Uniform(lie.SunkFrom, lie.SunkTo), pick = (float)rng.Uniform(0, whole), light = (float)rng.Uniform(0, _q.Lighter), own = 0.5f * ((float)rng.Uniform(0, 1) + Mathf.Clamp((r - s.MinM) / (s.MaxM - s.MinM), 0, 1));
            var here = new Vector2(mx, mz);
            if (clear.Any(c => c.Grow(r).HasPoint(here)) || land.LevelledShare(_map.SimX(mx), _map.SimY(mz)) > 0.5) return;
            var colour = _q.Colours[^1].Rgb;
            foreach (var (share, rgb) in _q.Colours) { if (pick < share) { colour = rgb; break; } pick -= share; }
            colour = (colour.Lightened(light) * s.Tone) with { A = 1 };
            // on the ground's own triangle, not on the smooth land: a stone a finger high would sink in or float
            var (h, sx, sz) = OnMesh(land, mx, mz, grid);
            float up = -sunk * tall * r;
            // flat pieces lie with the ground, they do not stand level in a slope
            var leans = new Vector3(-sx, 1, -sz).Normalized();
            if (leans.Y < 0.9999f) turn = new Basis(new Vector3(leans.Z, 0, -leans.X).Normalized(), Mathf.Acos(leans.Y)) * turn;
            var m = turn * new Basis(new Vector3(r, 0, 0), new Vector3(0, tall * r, 0), new Vector3(skew * r, 0, narrow * r));
            all.Add((-own, rows.Count));
            rows.AddRange([m.X.X, m.Y.X, m.Z.X, x, m.X.Y, m.Y.Y, m.Z.Y, h + up, m.X.Z, m.Y.Z, m.Z.Z, z, colour.R, colour.G, colour.B, s.ReachM / 1000, sx, sz, up, own]);
        }
        all.Sort((a, b) => a.Own.CompareTo(b.Own));
        var from = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(rows); var buffer = new float[rows.Count]; var owns = new float[all.Count];
        for (int k = 0; k < all.Count; k++) { from.Slice(all[k].Row, 20).CopyTo(buffer.AsSpan(20 * k)); owns[k] = all[k].Own; }
        return (buffer, owns);
    }

    /// <summary>One broken slab of bedrock: it lies as the rock was laid down, level and the same way round as its neighbours, whatever the slope under it: on a knob's side its foot stands clear as a ledge.</summary>
    (float Own, float[] Row)? Slab(StoneRules.Size s, StoneRules.SlabRule q, float x, float z, float mx, float mz, float chance, SplitMix64 rng, Under under, float grid, Rect2[] clear)
    {
        float bed = _map.Stones.Bed.At(mx, mz); var land = under.Land;
        if (bed < 0.3f) return null;
        var (h, sx, sz) = OnMesh(land, mx, mz, grid);
        float slope = Mathf.Sqrt(sx * sx + sz * sz), clump = Noise(_seed + 9, mx / q.ClumpM, mz / q.ClumpM);
        if (chance > Mathf.SmoothStep(0.3f, 0.55f, bed) * (q.Flat * Mathf.SmoothStep(0.45f, 0.75f, clump) + q.Steep * Math.Max(0, slope - 0.12f) * (0.4f + 0.6f * clump))) return null;
        float r = s.MinM + (s.MaxM - s.MinM) * Mathf.Pow((float)rng.Uniform(0, 1), s.Steep), narrow = (float)rng.Uniform(0.55, 1);
        r = Math.Min(r, q.FaceM / Math.Max(0.01f, slope * (1 - q.Along)) * (float)rng.Uniform(0.6, 1));
        float up = (float)rng.Uniform(q.LowM, q.HighM) * Mathf.Min(1, 0.45f + 0.4f * r);
        var here = new Vector2(mx, mz);
        if (clear.Any(c => c.Grow(r).HasPoint(here)) || land.LevelledShare(_map.SimX(mx), _map.SimY(mz)) > 0.01) return null;
        // deep enough to stand on the ground at its lowest corner
        float deep = up + 1.15f * r * slope + 0.05f, own = 0.5f * ((float)rng.Uniform(0, 1) + (r - s.MinM) / (s.MaxM - s.MinM)), light = (float)rng.Uniform(-0.10, 0.10);
        var turn = new Basis(Vector3.Up, -0.35f + (float)rng.Uniform(-0.22, 0.22) + (rng.Uniform(0, 1) < 0.5 ? 0 : Mathf.Pi)) * new Basis(Vector3.Right, (float)rng.Uniform(-q.Lean, q.Lean)) * new Basis(Vector3.Back, (float)rng.Uniform(-q.Lean, q.Lean));
        var leans = new Vector3(-sx * q.Along, 1, -sz * q.Along).Normalized();
        if (leans.Y < 0.9999f) turn = new Basis(new Vector3(leans.Z, 0, -leans.X).Normalized(), Mathf.Acos(leans.Y)) * turn;
        var m = turn * Basis.FromScale(new Vector3(r, deep, r * narrow));
        var colour = light > 0 ? q.Rgb.Lightened(light) : q.Rgb.Darkened(-light);
        return (-own, [m.X.X, m.Y.X, m.Z.X, x, m.X.Y, m.Y.Y, m.Z.Y, h + up, m.X.Z, m.Y.Z, m.Z.Z, z, colour.R, colour.G, colour.B, s.ReachM / 1000, sx, sz, up, own]);
    }

    /// <summary>The near ground mesh's height and slope at a point (TerrainLayer.ChunkMesh: squares of step metres, cut from their north-east to their south-west corner).</summary>
    static (float H, float Sx, float Sz) OnMesh(Land land, float mx, float mz, float step)
    {
        double i = Math.Floor(mx / step), j = Math.Floor(mz / step);
        float u = (float)(mx / step - i), v = (float)(mz / step - j);
        float b = land.HeightAtMap((i + 1) * step, j * step), c = land.HeightAtMap(i * step, (j + 1) * step);
        if (u + v <= 1) { float a = land.HeightAtMap(i * step, j * step); return (a + (b - a) * u + (c - a) * v, (b - a) / step, (c - a) / step); }
        float e = land.HeightAtMap((i + 1) * step, (j + 1) * step);
        return (e + (c - e) * (1 - u) + (b - e) * (1 - v), (e - c) / step, (e - b) / step);
    }
}

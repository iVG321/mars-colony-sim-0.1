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
    public sealed record DriftRule(float LongM, float WideM, float BendM, float ClumpM, float FleckM, float Drift, float Clump, float Fleck, float From, float To);
    public sealed record BrokenRule(float EveryM, float Share, float MinM, float MaxM, float Thick, float RoundRocks, float RoundFromM);
    /// <summary>The bigger stones that lie among crumbs of their own: about one in every square of EveryM by Share, its crumbs within Reach of its radii.</summary>
    public sealed record CrumbRule(float EveryM, float Share, float Bare, float MinM, float MaxM, float Steep, float Reach, float Thick);
    /// <summary>A few big stones and some middling ones together.</summary>
    public sealed record FamilyRule(float EveryM, float Share, float Bare, int From, int To, float MinM, float MaxM, float Steep, float LeastM, float Falls, float SpreadFrom, float SpreadTo, float Along);
    /// <summary>TallSteep: how much rarer the tall ones are than the flat.</summary>
    public sealed record LieRule(float LowM, float TallM, float TallSteep, float NarrowM, float WideM, float Skew, float Lean, float SunkFrom, float SunkTo);

    public sealed record BedRule(float PerKm2, float MinM, float MaxM, float NarrowFrom, float NarrowTo, float Apron, float SteepestDeg, float Soft, float SlabM, float Whole, float HighM, Vector3 Colour, float Sand, float Skirt, Vector2 Seen);

    public readonly Size[] Sizes;
    public readonly BedRule Bed;
    public readonly DriftRule Drifts;
    public readonly BrokenRule Broken;
    public readonly CrumbRule Crumbs;
    public readonly FamilyRule Families;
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
    public readonly float Lighter, GonePx, WholePx, SweptFrom, SweptTo, YardFrom, YardTo, Shade, ShadeReach, LiftM, Longest;
    public readonly int Uploads, Workers;
    public readonly (string Name, Vector3 Rgb)[] Regolith;
    /// <summary>The rock's skin, each as rock_skin.gdshaderinc and stone.gdshader name it.</summary>
    public readonly (string Name, Variant Value)[] Skin;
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
        JsonElement d = Need(all, "drifts"), b = Need(all, "broken"), l = Need(all, "lie"), k = Need(all, "look");
        Drifts = new(F(d, "long_m"), F(d, "wide_m"), F(d, "bend_m"), F(d, "clump_m"), F(d, "fleck_m"), F(d, "drift"), F(d, "clump"), F(d, "fleck"), F(d, "from"), F(d, "to"));
        Broken = new(F(b, "every_m"), F(b, "share"), Two(b, "radius_m").A, Two(b, "radius_m").B, F(b, "thick"), F(b, "round_rocks"), F(b, "round_from_m"));
        Lie = new(Two(l, "tall").A, Two(l, "tall").B, F(l, "tall_steep"), Two(l, "narrow").A, Two(l, "narrow").B, F(l, "skew"), Mathf.DegToRad(F(l, "lean_deg")), Two(l, "sunk").A, Two(l, "sunk").B);
        var w = Need(all, "crumbs"); Crumbs = new(F(w, "every_m"), F(w, "share"), F(w, "bare"), Two(w, "radius_m").A, Two(w, "radius_m").B, F(w, "steep"), F(w, "reach"), F(w, "thick"));
        var fam = Need(all, "families"); Families = new(F(fam, "every_m"), F(fam, "share"), F(fam, "bare"), (int)Two(fam, "members").A, (int)Two(fam, "members").B, Two(fam, "biggest_m").A, Two(fam, "biggest_m").B, F(fam, "steep"), F(fam, "smallest_m"), F(fam, "falls"), Two(fam, "spread_m").A, Two(fam, "spread_m").B, F(fam, "along"));
        var far = Need(all, "from_far"); Bake = new(Need(level, "far_pixels").GetInt32(), F(far, "least_m"), F(far, "high_m"), V2(far, "seen_m_a_pixel"), V3(far, "tone"), V2(far, "stands"), V2(far, "keep"), V3(far, "lag"), V2(far, "lag_from"), V3(far, "lag_seen"), V3(far, "bare"), F(far, "late_ms") / 1000, F(far, "comes_in_s"));
        var skin = Need(all, "skin"); Vector3 Dust = new(Need(skin, "dust")[0].GetSingle(), Need(skin, "dust")[1].GetSingle(), Need(skin, "dust")[2].GetSingle());
        Skin = [("rock_dust", new Color(Dust.X, Dust.Y, Dust.Z)), ("rock_dusty", F(skin, "dusty")), ("rock_beds", F(skin, "beds")), ("rock_faces", new Vector2(Two(skin, "faces").A, Two(skin, "faces").B)), ("rock_cracks", F(skin, "cracks")), ("rock_grit", F(skin, "grain")), ("rock_most_m", F(skin, "most_m")), ("sand", new Vector2(Two(skin, "sand").A, Two(skin, "sand").B))];
        var bed = Need(all, "bedrock"); var tint = Need(bed, "colour");
        Bed = new(F(bed, "per_km2"), Two(bed, "size_m").A, Two(bed, "size_m").B, Two(bed, "narrow").A, Two(bed, "narrow").B, F(bed, "apron"), F(bed, "steepest_deg"), F(bed, "soft"), F(bed, "slab_m"), F(bed, "whole"), F(bed, "high_m"),
            new Vector3(tint[0].GetSingle(), tint[1].GetSingle(), tint[2].GetSingle()), F(bed, "sand"), F(bed, "skirt"), new Vector2(Two(bed, "seen_m_a_pixel").A, Two(bed, "seen_m_a_pixel").B));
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
        Shade = F(k, "shade"); ShadeReach = F(k, "shade_reach"); LiftM = F(k, "shade_lift_m"); Longest = F(k, "longest");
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
    /// <summary>What a patch needs to know of the ground: the land as it is now and the rocks standing about it (map metres, x, z, across).</summary>
    public sealed record Under(Land Land, Func<Rect2, IEnumerable<(float X, float Z, float D)>> Rocks, Func<int, int, bool> FineChunk, IReadOnlyList<Rect2> KeepClear, Bedrock Bed);

    sealed class Patch { public MultiMeshInstance3D? Stones, Shades; public float[] Own = []; public int Shown; public int Gen; public bool Asked; }
    sealed record Heap(int Size, (int, int) At, int Gen, float[] Buffer, float[] Own);

    readonly StoneRules _q;
    readonly WorldMap _map;
    readonly ulong _seed;
    readonly Func<Under> _under;
    readonly Mesh[][] _shapes;
    readonly Dictionary<(int, int), Patch>[] _patches;
    readonly ConcurrentQueue<Heap> _done = new();
    readonly Vector2 _wind = ViewStyle.StormWindMps.Normalized();
    /// <summary>The first of them go at this share of their size's reach, the last at the end of it (in the shader too).</summary>
    const float Near = 0.45f;
    int _inFlight;
    float _lens = 1;

    const int Numbers = 256;
    readonly byte[] _numbers = new byte[Numbers * Numbers];

    public ShaderMaterial Stone { get; } = new() { Shader = GD.Load<Shader>("res://art/shaders/stone.gdshader") };
    /// <summary>The broken slabs of bedrock: the ground's own skin on them.</summary>
    public ShaderMaterial Slabs { get; } = new() { Shader = GD.Load<Shader>("res://art/shaders/slab.gdshader") };
    public ShaderMaterial Shade { get; } = new() { Shader = GD.Load<Shader>("res://art/shaders/stone_shade.gdshader"), RenderPriority = -2 };
    /// <summary>True when all that is in reach is laid (screenshots wait for it).</summary>
    public bool Settled { get; private set; }

    public LooseStones(StoneRules rules, WorldMap map, Func<Under> under)
    {
        Name = "LooseStones";
        _q = rules; _map = map; _under = under;
        _seed = ViewStyle.PebbleSeed ^ (ulong)map.Seed;
        for (int k = 0; k < _numbers.Length; k++) _numbers[k] = (byte)(Mix(_seed + 148, k, 0) >> 56);
        _shapes = rules.Sizes.Select((s, k) => Enumerable.Range(0, s.Shapes).Select(i => (Mesh)(s.Rock != null ? Stones.Slab(ViewStyle.PebbleSeed + (ulong)(100 * k + i), s.Corners) : s.Block ? Stones.Make(ViewStyle.PebbleSeed + (ulong)(100 * k + i), 1.1f, 1, s.Corners) : Stones.Flake(ViewStyle.PebbleSeed + (ulong)(100 * k + i), s.Corners))).ToArray()).ToArray();
        _patches = rules.Sizes.Select(_ => new Dictionary<(int, int), Patch>()).ToArray();
        foreach (var (name, value) in rules.Skin) Stone.SetShaderParameter(name, value);
        foreach (var (name, value) in rules.Skin) Slabs.SetShaderParameter(name, value);
        if (rules.Sizes.FirstOrDefault(s => s.Rock != null)?.Rock is { } bed) Slabs.SetShaderParameter("rock_dust", bed.Dust);
        foreach (var m in new[] { Stone, Slabs, Shade })
        {
            m.SetShaderParameter("pixels", new Vector2(rules.GonePx, rules.WholePx));
            m.SetShaderParameter("near_share", Near);
            m.SetShaderParameter("swept", new Vector2(rules.SweptFrom, rules.SweptTo));
            m.SetShaderParameter("yard", new Vector2(rules.YardFrom, rules.YardTo));
        }
        Shade.SetShaderParameter("shade", rules.Shade); Shade.SetShaderParameter("lift_m", rules.LiftM); Shade.SetShaderParameter("longest", rules.Longest);
    }

    /// <summary>The light from the sky (WorldLayer.Fill), linear.</summary>
    public void Fill(Vector3 fill) => Shade.SetShaderParameter("sky_fill", fill);

    /// <summary>The ground in this box (map metres) was shaped again: its patches are laid anew, the old ones stay until then.</summary>
    public void Changed(Rect2 box)
    {
        for (int k = 0; k < _patches.Length; k++)
            foreach (var (at, p) in _patches[k])
                if (BoxOf(k, at).Intersects(box)) { p.Gen++; p.Asked = false; }
    }

    Rect2 BoxOf(int size, (int I, int J) at) { float m = _q.Sizes[size].PatchM; return new Rect2(at.I * m, at.J * m, m, m); }

    /// <summary>Each frame, the camera's place in map metres and how much nearer things must come for its lens. spare: false when the ground itself had work in this frame.</summary>
    public void Follow(Vector3 eye, float lens, bool spare)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (int n = 0, most = spare ? _q.Uploads : 1; n < most && (n == 0 || clock.ElapsedMilliseconds < 1) && _done.TryDequeue(out var r); n++) Lay(r);
        if (lens != _lens) { _lens = lens; Stone.SetShaderParameter("lens", lens); Slabs.SetShaderParameter("lens", lens); Shade.SetShaderParameter("lens", lens); }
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
                p.Shown = show; p.Stones.Multimesh.VisibleInstanceCount = show; p.Stones.Visible = show > 0; if (p.Shades != null) p.Shades.Visible = show > 0;
            }
            foreach (var (_, at) in due.OrderBy(d => d.Off))
            {
                if (_inFlight >= _q.Workers) break;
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

    static void Free(Patch p) { p.Stones?.QueueFree(); p.Shades?.QueueFree(); p.Stones = p.Shades = null; }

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
        MultiMeshInstance3D Node(ShaderMaterial look) => new() { Multimesh = multi, MaterialOverride = look, CastShadow = look == Slabs ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = box, Position = new Vector3(r.At.Item1 * s.PatchM, 0, r.At.Item2 * s.PatchM) };
        AddChild(p.Stones = Node(s.Rock != null ? Slabs : Stone));
        if (s.Rock != null) return;   // they are big enough for the sun's own shadows
        AddChild(p.Shades = Node(Shade));
        p.Shades.VisibilityRangeEnd = _q.ShadeReach * s.ReachM + 0.71f * s.PatchM;   // measured to the patch's middle
    }

    /// <summary>For the frame timer: all of them off or on.</summary>
    public void Show(bool stones, bool shades) { foreach (var of in _patches) foreach (var p in of.Values) if (p.Stones != null) { p.Stones.Visible = stones && p.Shown > 0; if (p.Shades != null) p.Shades.Visible = shades && p.Shown > 0; } }

    // ---- where they lie (workers: nothing below touches the scene) -----------------------------------------------------

    static ulong Mix(ulong seed, int i, int j) { unchecked { ulong z = seed + (ulong)(uint)i * 0x9E3779B97F4A7C15UL + (ulong)(uint)j * 0xC2B2AE3D27D4EB4FUL; z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL; z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL; return z ^ (z >> 31); } }
    static float Num(ulong h) => (h >> 40) * (1f / (1 << 24));
    /// <summary>Smooth noise, 0 to 1.</summary>
    static float Noise(ulong seed, float x, float y)
    {
        int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y);
        float u = x - i, v = y - j;
        u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
        return Mathf.Lerp(Mathf.Lerp(Num(Mix(seed, i, j)), Num(Mix(seed, i + 1, j)), u), Mathf.Lerp(Num(Mix(seed, i, j + 1)), Num(Mix(seed, i + 1, j + 1)), u), v);
    }

    /// <summary>Smooth noise from the drifts' own random numbers.</summary>
    float Field(float x, float y)
    {
        int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y);
        float u = x - i, v = y - j;
        u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
        float At(int a, int b) => _numbers[(b & (Numbers - 1)) * Numbers + (a & (Numbers - 1))] / 255f;
        return Mathf.Lerp(Mathf.Lerp(At(i, j), At(i + 1, j), u), Mathf.Lerp(At(i, j + 1), At(i + 1, j + 1), u), v);
    }

    /// <summary>How thick the stones lie at a place, 0 to 1, without their flecks: for the ground's shader (GroundSheets), so that its grit and its tone thicken where the stones do.</summary>
    public float Thickness(float x, float z) => Mathf.SmoothStep(_q.Drifts.From, _q.Drifts.To, Drift(x, z) + 0.5f * _q.Drifts.Fleck);

    /// <summary>How thick the drifts lie at a place, without their flecks.</summary>
    float Drift(float x, float z)
    {
        var d = _q.Drifts;
        float along = x * _wind.X + z * _wind.Y, across = z * _wind.X - x * _wind.Y, bend = d.BendM * Field(x / 40, z / 40);
        return d.Drift * Field(along / d.LongM, (across + bend) / d.WideM) + d.Clump * Field((x + 0.4f * z) / d.ClumpM, (z - 0.4f * x) / d.ClumpM);
    }

    /// <summary>The bigger stones with crumbs about them, in this box: from their own numbers alone, so every size's patch finds the same ones.</summary>
    List<(float X, float Z, float R, SplitMix64 Rng)> Crumbled(Rect2 box)
    {
        var c = _q.Crumbs; var d = _q.Drifts; var found = new List<(float, float, float, SplitMix64)>();
        for (int j = Mathf.FloorToInt(box.Position.Y / c.EveryM); j <= Mathf.FloorToInt(box.End.Y / c.EveryM); j++)
            for (int i = Mathf.FloorToInt(box.Position.X / c.EveryM); i <= Mathf.FloorToInt(box.End.X / c.EveryM); i++)
            {
                var rng = new SplitMix64(Mix(_seed + 17, i, j));
                float x = (float)(i + rng.Uniform(0, 1)) * c.EveryM, z = (float)(j + rng.Uniform(0, 1)) * c.EveryM, chance = (float)rng.Uniform(0, 1), u = (float)rng.Uniform(0, 1);
                if (chance > c.Share * (c.Bare + (1 - c.Bare) * Mathf.SmoothStep(d.From, d.To, Drift(x, z) + 0.5f * d.Fleck)) || !box.HasPoint(new Vector2(x, z))) continue;
                found.Add((x, z, c.MinM + (c.MaxM - c.MinM) * Mathf.Pow(u, c.Steep), rng));
            }
        // and the families: the biggest in the middle, the others about it, further along the wind
        var f = _q.Families; float far = 1.5f * f.SpreadTo * f.Along;
        for (int j = Mathf.FloorToInt((box.Position.Y - far) / f.EveryM); j <= Mathf.FloorToInt((box.End.Y + far) / f.EveryM); j++)
            for (int i = Mathf.FloorToInt((box.Position.X - far) / f.EveryM); i <= Mathf.FloorToInt((box.End.X + far) / f.EveryM); i++)
            {
                var rng = new SplitMix64(Mix(_seed + 23, i, j));
                float x = (float)(i + rng.Uniform(0, 1)) * f.EveryM, z = (float)(j + rng.Uniform(0, 1)) * f.EveryM;
                if (rng.Uniform(0, 1) > f.Share * (f.Bare + (1 - f.Bare) * Mathf.SmoothStep(d.From, d.To, Drift(x, z) + 0.5f * d.Fleck))) continue;
                float r = f.MinM + (f.MaxM - f.MinM) * Mathf.Pow((float)rng.Uniform(0, 1), f.Steep), spread = Mathf.Lerp(f.SpreadFrom, f.SpreadTo, (float)rng.Uniform(0, 1));
                int many = (int)rng.Uniform(f.From, f.To + 1);
                for (int k = 0; k < many; k++, r *= f.Falls * (float)rng.Uniform(0.8, 1.25))
                {
                    if (r < f.LeastM) break;
                    // near the first one more often than far from it
                    float off = k == 0 ? 0 : spread * (0.25f + 1.25f * (float)(rng.Uniform(0, 1) * rng.Uniform(0, 1))), a = (float)rng.Uniform(0, Mathf.Tau), along = off * f.Along * Mathf.Cos(a), across = off * Mathf.Sin(a);
                    float sx = x + along * _wind.X - across * _wind.Y, sz = z + along * _wind.Y + across * _wind.X;
                    var own = new SplitMix64(Mix(_seed + 29, unchecked(i * 64 + k), j));
                    if (box.HasPoint(new Vector2(sx, sz))) found.Add((sx, sz, r, own));
                }
            }
        return found;
    }

    /// <summary>How thick the stones lie over a patch, 0 to 1 about a metre apart: the drifts (the flecks come on top, stone by stone), and the skirts of what broke up there.</summary>
    (float[] Drift, float[] Skirt) Thick(Rect2 box, int n, Under under)
    {
        var d = _q.Drifts; var b = _q.Broken;
        var t = new float[n * n];
        float step = box.Size.X / (n - 1);
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                float x = box.Position.X + i * step, z = box.Position.Y + j * step;
                t[j * n + i] = Drift(x, z);
            }
        var skirts = new float[n * n];
        void Skirt(float cx, float cz, float r, float thick)
        {
            int i0 = Math.Max(0, (int)((cx - 2 * r - box.Position.X) / step)), i1 = Math.Min(n - 1, (int)((cx + 2 * r - box.Position.X) / step) + 1);
            int j0 = Math.Max(0, (int)((cz - 2 * r - box.Position.Y) / step)), j1 = Math.Min(n - 1, (int)((cz + 2 * r - box.Position.Y) / step) + 1);
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    float dx = box.Position.X + i * step - cx, dz = box.Position.Y + j * step - cz;
                    skirts[j * n + i] = Math.Max(skirts[j * n + i], thick * Mathf.Exp(-(dx * dx + dz * dz) / (r * r)));
                }
        }
        float far = 2 * b.MaxM;
        for (int j = Mathf.FloorToInt((box.Position.Y - far) / b.EveryM); j <= Mathf.FloorToInt((box.End.Y + far) / b.EveryM); j++)
            for (int i = Mathf.FloorToInt((box.Position.X - far) / b.EveryM); i <= Mathf.FloorToInt((box.End.X + far) / b.EveryM); i++)
            {
                var rng = new SplitMix64(Mix(_seed + 3, i, j));
                if (rng.Uniform(0, 1) > b.Share) continue;
                float u = (float)rng.Uniform(0, 1);
                Skirt((float)(i + rng.Uniform(0, 1)) * b.EveryM, (float)(j + rng.Uniform(0, 1)) * b.EveryM, b.MinM + (b.MaxM - b.MinM) * u * u, b.Thick * (float)rng.Uniform(0.5, 1));
            }
        foreach (var (x, z, across) in under.Rocks(box.Grow(4)))
            if (across >= b.RoundFromM) Skirt(x, z, 0.3f + 0.5f * b.RoundRocks * across, b.Thick * 0.8f);
        // along the edge of open bedrock, where it breaks up; on the slabs themselves only a few
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
                if (under.Bed.At(box.Position.X + i * step, box.Position.Y + j * step) is var bed and > 0)
                {
                    float edge = 1 - Math.Min(1, Math.Abs(bed - 0.42f) / 0.34f);
                    skirts[j * n + i] = Math.Max(skirts[j * n + i], _q.Bed.Skirt * edge * edge * (3 - 2 * edge) * Noise(_seed + 6, (box.Position.X + i * step) / 3.1f, (box.Position.Y + j * step) / 3.1f) * 1.7f);
                    t[j * n + i] *= 1 - 0.6f * Mathf.SmoothStep(0.5f, 0.8f, bed);
                }
        return (t, skirts);
    }

    /// <summary>
    /// Where the stones of one size lie in a patch: each one's place in it, its radius, and the numbers its shape is drawn from. By the map's seed alone, so what is drawn close by
    /// (<see cref="Strew"/>) and what is pressed into the picture of the plain for far off (<see cref="FarStones"/>) are the same stones.
    /// </summary>
    void Places(int size, (int I, int J) at, Under under, Action<float, float, float, SplitMix64> one)
    {
        var s = _q.Sizes[size]; var d = _q.Drifts;
        var box = BoxOf(size, at);
        var rng = Numbered(size, at);
        int n = (int)Math.Ceiling(box.Size.X) + 1;
        var (drifts, skirts) = Thick(box, n, under);
        float cell = box.Size.X / (n - 1), far = 1 + 3 * _q.Crumbs.Reach;
        var big = Crumbled(box.Grow(Math.Max(_q.Crumbs.MaxM, _q.Families.MaxM) * far));
        // which of the big ones reach a square of the patch
        int squares = Math.Max(1, (int)(box.Size.X / 2.5f)); float square = box.Size.X / squares;
        var near = new List<int>?[squares * squares];
        for (int b = 0; b < big.Count; b++)
        {
            float bx = big[b].X - box.Position.X, bz = big[b].Z - box.Position.Y, reach = big[b].R * far;
            for (int gj = Math.Max(0, (int)((bz - reach) / square)); gj < squares && gj * square <= bz + reach; gj++)
                for (int gi = Math.Max(0, (int)((bx - reach) / square)); gi < squares && gi * square <= bx + reach; gi++) (near[gj * squares + gi] ??= []).Add(b);
        }
        for (int left = (int)(s.PerM2 * box.Area); left > 0; left--)
        {
            float x = (float)rng.Uniform(0, box.Size.X), z = (float)rng.Uniform(0, box.Size.Y);
            float mx = box.Position.X + x, mz = box.Position.Y + z, chance = (float)rng.Uniform(0, 1);
            // the field, read between its points: the drifts with their flecks, or a skirt
            int gi = Math.Min(n - 2, (int)(x / cell)), gj = Math.Min(n - 2, (int)(z / cell));
            float fu = x / cell - gi, fv = z / cell - gj, drift = 0, skirt = 0;
            for (int q = 0; q < 4; q++)
            {
                int g = (gj + (q >> 1)) * n + gi + (q & 1);
                float w = ((q & 1) == 1 ? fu : 1 - fu) * (q > 1 ? fv : 1 - fv);
                drift += w * drifts[g]; skirt += w * skirts[g];
            }
            float much = Mathf.SmoothStep(d.From, d.To, drift + d.Fleck * Noise(_seed + 4, mx / d.FleckM, mz / d.FleckM)), crumbs = 0;
            bool under1 = false;
            if (near[Math.Min(squares - 1, (int)(z / square)) * squares + Math.Min(squares - 1, (int)(x / square))] is { } about)
                foreach (int b in about)
                {
                    var (px, pz, pr, _) = big[b];
                    float dx = px - mx, dz = pz - mz, off = dx * dx + dz * dz, reach = pr * far;
                    if (off > reach * reach) continue;
                    off = Mathf.Sqrt(off) / pr - 1;
                    if (off < -0.25f) { under1 = true; break; }
                    crumbs = Math.Max(crumbs, _q.Crumbs.Thick * Mathf.Exp(-Math.Max(0, off) / _q.Crumbs.Reach));
                }
            if (under1 || chance > Math.Max(Math.Max(s.Bare + (1 - s.Bare) * much, skirt), crumbs)) continue;
            one(x, z, s.MinM + (s.MaxM - s.MinM) * Mathf.Pow((float)rng.Uniform(0, 1), s.Steep), rng);
        }
        foreach (var (px, pz, pr, own) in big)
            if (pr >= s.MinM && pr < s.MaxM && box.HasPoint(new Vector2(px, pz))) one(px - box.Position.X, pz - box.Position.Y, pr, own);
    }

    SplitMix64 Numbered(int size, (int I, int J) at) => new(Mix(_seed + 11 + (ulong)size, at.I, at.J));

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
                    Places(k, (i, j), under, (x, z, r, rng) => { var (narrow, tall, _, yaw) = Shape(s, rng); one(i * m + x, j * m + z, r, narrow, tall, yaw); });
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
            var rng = Numbered(size, at);
            for (int left = (int)(s.PerM2 * box.Area); left > 0; left--)
            {
                float x = (float)rng.Uniform(0, box.Size.X), z = (float)rng.Uniform(0, box.Size.Y);
                if (Slab(s, slab, x, z, box.Position.X + x, box.Position.Y + z, (float)rng.Uniform(0, 1), rng, under, grid, clear) is { } row) { all.Add((row.Own, rows.Count)); rows.AddRange(row.Row); }
            }
        }
        else Places(size, at, under, One);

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
        float bed = under.Bed.At(mx, mz); var land = under.Land;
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

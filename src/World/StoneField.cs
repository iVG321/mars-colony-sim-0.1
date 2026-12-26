using System.Collections.Concurrent;
using System.Text.Json;

namespace MarsColony.World;

/// <summary>A piece of the map in map metres (x east, z south from its north-west corner).</summary>
public readonly record struct StoneBox(float X, float Z, float W, float D)
{
    public float EndX => X + W;
    public float EndZ => Z + D;
    public float Area => W * D;
    public StoneBox Grow(float by) => new(X - by, Z - by, W + by * 2, D + by * 2);
    public bool Holds(float x, float z) => x >= X && z >= Z && x < X + W && z < Z + D;
}

/// <summary>
/// Where the loose stones of the plain lie, and how big each is (data/stones.json): the one rule the view draws them by (LooseStones, FarStones) and people walk round the big ones
/// by (<see cref="WalkLine"/>). By the map's seed alone, so a place always has the same stones and no save holds them. Moved here from the view on 26 Dec 2026 as it was: the
/// single-precision sums are kept in their old order, or a stone here and there would lie somewhere else. What they look like stays the view's. Map metres.
/// </summary>
public sealed class StoneField
{
    /// <summary>The stones' own share of the seed.</summary>
    public const ulong Salt = 0x9E3779B97F4A7C15;
    /// <summary>The wind the drifts lie along (the view's ViewStyle.StormWindMps), length 1.</summary>
    static readonly float WindX = 9f / MathF.Sqrt(9f * 9f + 4f * 4f), WindZ = 4f / MathF.Sqrt(9f * 9f + 4f * 4f);
    const float RocksM = 250;

    public sealed record Size(float PatchM, float MinM, float MaxM, float Steep, float PerM2, float Bare, bool Slabs);
    sealed record DriftRule(float LongM, float WideM, float BendM, float ClumpM, float FleckM, float Drift, float Clump, float Fleck, float From, float To);
    sealed record BrokenRule(float EveryM, float Share, float MinM, float MaxM, float Thick, float RoundRocks, float RoundFromM);
    /// <summary>The bigger stones that lie among crumbs of their own: about one in every square of EveryM by Share, its crumbs within Reach of its radii.</summary>
    sealed record CrumbRule(float EveryM, float Share, float Bare, float MinM, float MaxM, float Steep, float Reach, float Thick);
    /// <summary>A few big stones and some middling ones together.</summary>
    sealed record FamilyRule(float EveryM, float Share, float Bare, int From, int To, float MinM, float MaxM, float Steep, float LeastM, float Falls, float SpreadFrom, float SpreadTo, float Along);
    /// <summary>Where the bedrock lies open.</summary>
    internal sealed record BedRule(float PerKm2, float MinM, float MaxM, float NarrowFrom, float NarrowTo, float Apron, float SteepestDeg, float Soft, float Skirt);

    /// <summary>From small to big, as in the file.</summary>
    public IReadOnlyList<Size> Sizes { get; }
    readonly DriftRule Drifts;
    readonly BrokenRule Broken;
    readonly CrumbRule Crumbs;
    readonly FamilyRule Families;
    readonly BedRule _bedRule;
    public Bedrock Bed { get; }
    readonly WorldMap _map;
    readonly ulong _seed;
    const int Numbers = 256;
    readonly byte[] _numbers = new byte[Numbers * Numbers];

    public StoneField(string json, WorldMap map)
    {
        _map = map; _seed = Salt ^ map.Seed;
        for (int k = 0; k < _numbers.Length; k++) _numbers[k] = (byte)(Mix(_seed + 148, k, 0) >> 56);
        using var doc = JsonDocument.Parse(json);
        static JsonElement Need(JsonElement of, string key) => of.TryGetProperty(key, out var v) ? v : throw new MarsColony.Data.DataException($"stones.json: {key} is missing");
        static float F(JsonElement of, string key) => Need(of, key).GetSingle();
        static (float A, float B) Two(JsonElement of, string key) { var v = Need(of, key); return (v[0].GetSingle(), v[1].GetSingle()); }
        var all = doc.RootElement;
        Sizes = Need(all, "sizes").EnumerateArray().Select(s => new Size(F(s, "patch_m"), Two(s, "radius_m").A, Two(s, "radius_m").B, F(s, "steep"), F(s, "per_m2"), F(s, "bare"), s.TryGetProperty("rock", out _))).ToArray();
        JsonElement d = Need(all, "drifts"), b = Need(all, "broken"), w = Need(all, "crumbs"), fam = Need(all, "families"), bed = Need(all, "bedrock");
        Drifts = new(F(d, "long_m"), F(d, "wide_m"), F(d, "bend_m"), F(d, "clump_m"), F(d, "fleck_m"), F(d, "drift"), F(d, "clump"), F(d, "fleck"), F(d, "from"), F(d, "to"));
        Broken = new(F(b, "every_m"), F(b, "share"), Two(b, "radius_m").A, Two(b, "radius_m").B, F(b, "thick"), F(b, "round_rocks"), F(b, "round_from_m"));
        Crumbs = new(F(w, "every_m"), F(w, "share"), F(w, "bare"), Two(w, "radius_m").A, Two(w, "radius_m").B, F(w, "steep"), F(w, "reach"), F(w, "thick"));
        Families = new(F(fam, "every_m"), F(fam, "share"), F(fam, "bare"), (int)Two(fam, "members").A, (int)Two(fam, "members").B, Two(fam, "biggest_m").A, Two(fam, "biggest_m").B, F(fam, "steep"), F(fam, "smallest_m"), F(fam, "falls"), Two(fam, "spread_m").A, Two(fam, "spread_m").B, F(fam, "along"));
        _bedRule = new(F(bed, "per_km2"), Two(bed, "size_m").A, Two(bed, "size_m").B, Two(bed, "narrow").A, Two(bed, "narrow").B, F(bed, "apron"), F(bed, "steepest_deg"), F(bed, "soft"), F(bed, "skirt"));
        Bed = new Bedrock(_bedRule, map);
        _rocks = new(RocksByChunk);
        Task.Run(() => _rocks.Value);   // sorted beside the load, or the first walk of the colony pays for it in one slow tick
        _big = new ConcurrentDictionary<(int, int, int), BigStone[][]>();
    }

    // ---- the big ones, for whoever walks there

    /// <summary>A stone to walk round: its place in sim metres and its radius.</summary>
    public readonly record struct BigStone(float X, float Y, float R);
    readonly ConcurrentDictionary<(int, int, int), BigStone[][]> _big;

    /// <summary>The stones too big to step over (data/world.json walks.stone) in a box of sim metres. A patch is worked out the first time anybody comes near (a few ms) and kept.</summary>
    public void Big(double x0, double y0, double x1, double y1, List<BigStone> into)
    {
        float ax = (float)_map.MapX(x0), bx = (float)_map.MapX(x1), az = (float)_map.MapY(y1), bz = (float)_map.MapY(y0);
        for (int k = 0; k < Sizes.Count; k++)
        {
            var s = Sizes[k];
            if (s.Slabs || s.MaxM <= _map.Walks.StoneM) continue;
            int n = Squares(k); float side = s.PatchM / n;
            int i1 = Math.Min((int)(bx / side), n * (int)Math.Ceiling(_map.WidthM / s.PatchM) - 1), j1 = Math.Min((int)(bz / side), n * (int)Math.Ceiling(_map.DepthM / s.PatchM) - 1);
            for (int j = Math.Max(0, (int)(az / side)); j <= j1; j++)
                for (int i = Math.Max(0, (int)(ax / side)); i <= i1; i++)
                    foreach (var one in _big.GetOrAdd((k, i / n, j / n), static (at, field) => field.Of(at.Item1, at.Item2, at.Item3), this)[i % n + j % n * n])
                        if (one.X >= x0 && one.X <= x1 && one.Y >= y0 && one.Y <= y1) into.Add(one);
        }
    }

    /// <summary>A patch's big stones lie in squares of about 25 m, this many a side: somebody walking by looks at a few of them.</summary>
    int Squares(int size) => Math.Max(1, (int)MathF.Round(Sizes[size].PatchM / 25));

    BigStone[][] Of(int size, int i, int j)
    {
        float m = Sizes[size].PatchM; int n = Squares(size);
        var found = new List<BigStone>[n * n];
        for (int k = 0; k < found.Length; k++) found[k] = new();
        Places(size, (i, j), (x, z, r, _) =>
        {
            if (r >= _map.Walks.StoneM) found[Math.Clamp((int)(x / m * n), 0, n - 1) + Math.Clamp((int)(z / m * n), 0, n - 1) * n].Add(new((float)_map.SimX(i * m + x), (float)_map.SimY(j * m + z), r));
        });
        return found.Select(f => f.ToArray()).ToArray();
    }

    // ---- the map's own rocks

    /// <summary>What a block of rock is: a boulder of the terrain's or of the ground's, a piece of an outcrop, or of the relief's rubble.</summary>
    public enum Block { Terrain, Ground, Outcrop, Rubble }

    /// <summary>Every rock that stands on the map, for the view to draw and for the loose stones about its foot: place, size across, the numbers its turn and proportions are drawn from (the next
    /// is its way round, then two leans, its height and its depth, then its tone; an outcrop's pieces draw from one row, so each has to take all six), and how much darker a piece of rubble is.</summary>
    public static void Blocks(WorldMap map, Action<double, double, double, SplitMix64, Block, float> one)
    {
        var boulders = map.Terrain.Boulders;
        for (int b = 0; b < boulders.Count; b++) one(boulders[b].X, boulders[b].Y, boulders[b].DiameterM, new SplitMix64(Salt ^ (ulong)b), Block.Terrain, 0);
        var ground = map.Terrain.Ground;
        for (int b = 0; b < ground.Boulders.Count; b++)
        {
            var g = ground.Boulders[b];
            one(g.X, g.Y, g.DiameterM, new SplitMix64(unchecked(Salt + 0x51ED27 * (ulong)(b + 1))), Block.Ground, 0);
        }
        for (int o = 0; o < ground.Outcrops.Count; o++)
        {
            var oc = ground.Outcrops[o];
            var rng = new SplitMix64(oc.Noise);
            int n = Math.Max(9, (int)(oc.RadiusM * oc.RadiusM * 0.12));   // a small knob is broken rock too, not a smooth mound
            for (int k = 0; k < n; k++)
            {
                double x = oc.X + rng.Uniform(-1, 1) * oc.RadiusM, z = oc.Y + rng.Uniform(-1, 1) * oc.RadiusM;
                if (ground.KindAt(x, z) != GroundKind.Outcrop) continue;
                one(x, z, rng.Uniform(1.5, Math.Max(2, oc.HeightM * 1.4)), rng, Block.Outcrop, 0);
            }
        }
        // the relief's rubble (talus under the scarps, rock fields): a jumble of blocks on each blocked cell, sizes with a heavy tail
        // (Golombek & Rapp 1997: mostly half-metre blocks, now and then a 2-3 m one)
        var rubble = map.Rubble;
        double cell = map.CellM;
        for (int c = 0; c < rubble.Length; c++)
        {
            if (!rubble[c]) continue;
            double rx = (c % map.W + 0.5) * cell, ry = (c / map.W + 0.5) * cell;
            var rng = new SplitMix64(Salt ^ ((ulong)c * 0x9E3779B1UL));
            int n = 1 + (int)rng.Uniform(0, 2.5);
            for (int k = 0; k < n; k++)
            {
                double size = 0.35 + 2.6 * Math.Pow(rng.Uniform(0, 1), 3.2);
                double x = rx + rng.Uniform(-0.55, 0.55) * cell, z = ry + rng.Uniform(-0.55, 0.55) * cell;
                one(x, z, size, rng, Block.Rubble, (float)rng.Uniform(0, 0.25));
            }
        }
    }

    readonly Lazy<Dictionary<(int, int), List<(float X, float Z, float Across)>>> _rocks;   // by square of RocksM

    Dictionary<(int, int), List<(float X, float Z, float Across)>> RocksByChunk()
    {
        var by = new Dictionary<(int, int), List<(float, float, float)>>();
        int across = (int)Math.Ceiling(_map.WidthM / RocksM), down = (int)Math.Ceiling(_map.DepthM / RocksM);
        Blocks(_map, (x, z, size, rng, _, _) =>
        {
            int i = Math.Clamp((int)(x / RocksM), 0, across - 1), j = Math.Clamp((int)(z / RocksM), 0, down - 1);
            float d = (float)size;
            // how wide it is as it is drawn: turned round, leant twice, then pressed (TerrainLayer.AddBoulders)
            float turn = (float)rng.Uniform(0, MathF.Tau), a = (float)rng.Uniform(-0.3, 0.3), b = (float)rng.Uniform(-0.25, 0.25), high = d * (float)rng.Uniform(0.45, 0.75), deep = d * (float)rng.Uniform(0.7, 1.0);
            rng.Uniform(0, 1);
            float ux = MathF.Cos(turn), uz = -MathF.Sin(turn), uy = -MathF.Sin(a) * uz; uz = MathF.Cos(a) * uz;
            float vx = MathF.Cos(b) * ux + MathF.Sin(b) * uy, vy = -MathF.Sin(b) * ux + MathF.Cos(b) * uy;
            vx *= d; vy *= high; uz *= deep;
            if (!by.TryGetValue((i, j), out var list)) by[(i, j)] = list = new();
            list.Add((i * RocksM + ((float)x - i * RocksM), j * RocksM + ((float)z - j * RocksM), MathF.Sqrt(vx * vx + vy * vy + uz * uz)));
        });
        return by;
    }

    IEnumerable<(float X, float Z, float Across)> RocksIn(StoneBox box)
    {
        for (int j = Math.Max(0, (int)(box.Z / RocksM)); j <= (int)(box.EndZ / RocksM); j++)
            for (int i = Math.Max(0, (int)(box.X / RocksM)); i <= (int)(box.EndX / RocksM); i++)
                if (_rocks.Value.TryGetValue((i, j), out var list))
                    foreach (var r in list) if (box.Holds(r.X, r.Z)) yield return r;
    }

    // ---- where they lie

    static int FloorToInt(float v) => (int)MathF.Floor(v);
    static float Lerp(float a, float b, float t) => a + (b - a) * t;
    static float SmoothStep(float a, float b, float v) { float x = Math.Clamp((v - a) / (b - a), 0f, 1f); return x * x * (3 - 2 * x); }
    StoneBox BoxOf(int size, (int I, int J) at) { float m = Sizes[size].PatchM; return new StoneBox(at.I * m, at.J * m, m, m); }

    public static ulong Mix(ulong seed, int i, int j) { unchecked { ulong z = seed + (ulong)(uint)i * 0x9E3779B97F4A7C15UL + (ulong)(uint)j * 0xC2B2AE3D27D4EB4FUL; z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL; z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL; return z ^ (z >> 31); } }
    static float Num(ulong h) => (h >> 40) * (1f / (1 << 24));
    /// <summary>Smooth noise, 0 to 1.</summary>
    public static float Noise(ulong seed, float x, float y)
    {
        int i = FloorToInt(x), j = FloorToInt(y);
        float u = x - i, v = y - j;
        u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
        return Lerp(Lerp(Num(Mix(seed, i, j)), Num(Mix(seed, i + 1, j)), u), Lerp(Num(Mix(seed, i, j + 1)), Num(Mix(seed, i + 1, j + 1)), u), v);
    }

    /// <summary>Smooth noise from the drifts' own random numbers.</summary>
    float Field(float x, float y)
    {
        int i = FloorToInt(x), j = FloorToInt(y);
        float u = x - i, v = y - j;
        u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
        float At(int a, int b) => _numbers[(b & (Numbers - 1)) * Numbers + (a & (Numbers - 1))] / 255f;
        return Lerp(Lerp(At(i, j), At(i + 1, j), u), Lerp(At(i, j + 1), At(i + 1, j + 1), u), v);
    }

    /// <summary>How thick the stones lie at a place, 0 to 1, without their flecks: for the ground's shader (GroundSheets), so that its grit and its tone thicken where the stones do.</summary>
    public float Thickness(float x, float z) => SmoothStep(Drifts.From, Drifts.To, Drift(x, z) + 0.5f * Drifts.Fleck);

    /// <summary>How thick the drifts lie at a place, without their flecks.</summary>
    float Drift(float x, float z)
    {
        var d = Drifts;
        float along = x * WindX + z * WindZ, across = z * WindX - x * WindZ, bend = d.BendM * Field(x / 40, z / 40);
        return d.Drift * Field(along / d.LongM, (across + bend) / d.WideM) + d.Clump * Field((x + 0.4f * z) / d.ClumpM, (z - 0.4f * x) / d.ClumpM);
    }

    /// <summary>The bigger stones with crumbs about them, in this box: from their own numbers alone, so every size's patch finds the same ones.</summary>
    List<(float X, float Z, float R, SplitMix64 Rng)> Crumbled(StoneBox box)
    {
        var c = Crumbs; var d = Drifts; var found = new List<(float, float, float, SplitMix64)>();
        for (int j = FloorToInt(box.Z / c.EveryM); j <= FloorToInt(box.EndZ / c.EveryM); j++)
            for (int i = FloorToInt(box.X / c.EveryM); i <= FloorToInt(box.EndX / c.EveryM); i++)
            {
                var rng = new SplitMix64(Mix(_seed + 17, i, j));
                float x = (float)(i + rng.Uniform(0, 1)) * c.EveryM, z = (float)(j + rng.Uniform(0, 1)) * c.EveryM, chance = (float)rng.Uniform(0, 1), u = (float)rng.Uniform(0, 1);
                if (chance > c.Share * (c.Bare + (1 - c.Bare) * SmoothStep(d.From, d.To, Drift(x, z) + 0.5f * d.Fleck)) || !box.Holds(x, z)) continue;
                found.Add((x, z, c.MinM + (c.MaxM - c.MinM) * MathF.Pow(u, c.Steep), rng));
            }
        // and the families: the biggest in the middle, the others about it, further along the wind
        var f = Families; float far = 1.5f * f.SpreadTo * f.Along;
        for (int j = FloorToInt((box.Z - far) / f.EveryM); j <= FloorToInt((box.EndZ + far) / f.EveryM); j++)
            for (int i = FloorToInt((box.X - far) / f.EveryM); i <= FloorToInt((box.EndX + far) / f.EveryM); i++)
            {
                var rng = new SplitMix64(Mix(_seed + 23, i, j));
                float x = (float)(i + rng.Uniform(0, 1)) * f.EveryM, z = (float)(j + rng.Uniform(0, 1)) * f.EveryM;
                if (rng.Uniform(0, 1) > f.Share * (f.Bare + (1 - f.Bare) * SmoothStep(d.From, d.To, Drift(x, z) + 0.5f * d.Fleck))) continue;
                float r = f.MinM + (f.MaxM - f.MinM) * MathF.Pow((float)rng.Uniform(0, 1), f.Steep), spread = Lerp(f.SpreadFrom, f.SpreadTo, (float)rng.Uniform(0, 1));
                int many = (int)rng.Uniform(f.From, f.To + 1);
                for (int k = 0; k < many; k++, r *= f.Falls * (float)rng.Uniform(0.8, 1.25))
                {
                    if (r < f.LeastM) break;
                    // near the first one more often than far from it
                    float off = k == 0 ? 0 : spread * (0.25f + 1.25f * (float)(rng.Uniform(0, 1) * rng.Uniform(0, 1))), a = (float)rng.Uniform(0, MathF.Tau), along = off * f.Along * MathF.Cos(a), across = off * MathF.Sin(a);
                    float sx = x + along * WindX - across * WindZ, sz = z + along * WindZ + across * WindX;
                    var own = new SplitMix64(Mix(_seed + 29, unchecked(i * 64 + k), j));
                    if (box.Holds(sx, sz)) found.Add((sx, sz, r, own));
                }
            }
        return found;
    }

    /// <summary>How thick the stones lie over a patch, 0 to 1 about a metre apart: the drifts (the flecks come on top, stone by stone), and the skirts of what broke up there.</summary>
    (float[] Drift, float[] Skirt) Thick(StoneBox box, int n)
    {
        var d = Drifts; var b = Broken;
        var t = new float[n * n];
        float step = box.W / (n - 1);
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                float x = box.X + i * step, z = box.Z + j * step;
                t[j * n + i] = Drift(x, z);
            }
        var skirts = new float[n * n];
        void Skirt(float cx, float cz, float r, float thick)
        {
            int i0 = Math.Max(0, (int)((cx - 2 * r - box.X) / step)), i1 = Math.Min(n - 1, (int)((cx + 2 * r - box.X) / step) + 1);
            int j0 = Math.Max(0, (int)((cz - 2 * r - box.Z) / step)), j1 = Math.Min(n - 1, (int)((cz + 2 * r - box.Z) / step) + 1);
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    float dx = box.X + i * step - cx, dz = box.Z + j * step - cz;
                    skirts[j * n + i] = Math.Max(skirts[j * n + i], thick * MathF.Exp(-(dx * dx + dz * dz) / (r * r)));
                }
        }
        float far = 2 * b.MaxM;
        for (int j = FloorToInt((box.Z - far) / b.EveryM); j <= FloorToInt((box.EndZ + far) / b.EveryM); j++)
            for (int i = FloorToInt((box.X - far) / b.EveryM); i <= FloorToInt((box.EndX + far) / b.EveryM); i++)
            {
                var rng = new SplitMix64(Mix(_seed + 3, i, j));
                if (rng.Uniform(0, 1) > b.Share) continue;
                float u = (float)rng.Uniform(0, 1);
                Skirt((float)(i + rng.Uniform(0, 1)) * b.EveryM, (float)(j + rng.Uniform(0, 1)) * b.EveryM, b.MinM + (b.MaxM - b.MinM) * u * u, b.Thick * (float)rng.Uniform(0.5, 1));
            }
        foreach (var (x, z, across) in RocksIn(box.Grow(4)))
            if (across >= b.RoundFromM) Skirt(x, z, 0.3f + 0.5f * b.RoundRocks * across, b.Thick * 0.8f);
        // along the edge of open bedrock, where it breaks up; on the slabs themselves only a few
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
                if (Bed.At(box.X + i * step, box.Z + j * step) is var bed and > 0)
                {
                    float edge = 1 - Math.Min(1, Math.Abs(bed - 0.42f) / 0.34f);
                    skirts[j * n + i] = Math.Max(skirts[j * n + i], _bedRule.Skirt * edge * edge * (3 - 2 * edge) * Noise(_seed + 6, (box.X + i * step) / 3.1f, (box.Z + j * step) / 3.1f) * 1.7f);
                    t[j * n + i] *= 1 - 0.6f * SmoothStep(0.5f, 0.8f, bed);
                }
        return (t, skirts);
    }

    /// <summary>
    /// Where the stones of one size lie in a patch: each one's place in it, its radius, and the numbers its shape is drawn from. By the map's seed alone, so what is drawn close by,
    /// what is pressed into the picture of the plain for far off and what people walk round are the same stones.
    /// </summary>
    public void Places(int size, (int I, int J) at, Action<float, float, float, SplitMix64> one)
    {
        var s = Sizes[size]; var d = Drifts;
        var box = BoxOf(size, at);
        var rng = Numbered(size, at);
        int n = (int)Math.Ceiling(box.W) + 1;
        var (drifts, skirts) = Thick(box, n);
        float cell = box.W / (n - 1), far = 1 + 3 * Crumbs.Reach;
        var big = Crumbled(box.Grow(Math.Max(Crumbs.MaxM, Families.MaxM) * far));
        // which of the big ones reach a square of the patch
        int squares = Math.Max(1, (int)(box.W / 2.5f)); float square = box.W / squares;
        var near = new List<int>?[squares * squares];
        for (int b = 0; b < big.Count; b++)
        {
            float bx = big[b].X - box.X, bz = big[b].Z - box.Z, reach = big[b].R * far;
            for (int gj = Math.Max(0, (int)((bz - reach) / square)); gj < squares && gj * square <= bz + reach; gj++)
                for (int gi = Math.Max(0, (int)((bx - reach) / square)); gi < squares && gi * square <= bx + reach; gi++) (near[gj * squares + gi] ??= []).Add(b);
        }
        for (int left = (int)(s.PerM2 * box.Area); left > 0; left--)
        {
            float x = (float)rng.Uniform(0, box.W), z = (float)rng.Uniform(0, box.D);
            float mx = box.X + x, mz = box.Z + z, chance = (float)rng.Uniform(0, 1);
            // the field, read between its points: the drifts with their flecks, or a skirt
            int gi = Math.Min(n - 2, (int)(x / cell)), gj = Math.Min(n - 2, (int)(z / cell));
            float fu = x / cell - gi, fv = z / cell - gj, drift = 0, skirt = 0;
            for (int q = 0; q < 4; q++)
            {
                int g = (gj + (q >> 1)) * n + gi + (q & 1);
                float w = ((q & 1) == 1 ? fu : 1 - fu) * (q > 1 ? fv : 1 - fv);
                drift += w * drifts[g]; skirt += w * skirts[g];
            }
            float much = SmoothStep(d.From, d.To, drift + d.Fleck * Noise(_seed + 4, mx / d.FleckM, mz / d.FleckM)), crumbs = 0;
            bool under1 = false;
            if (near[Math.Min(squares - 1, (int)(z / square)) * squares + Math.Min(squares - 1, (int)(x / square))] is { } about)
                foreach (int b in about)
                {
                    var (px, pz, pr, _) = big[b];
                    float dx = px - mx, dz = pz - mz, off = dx * dx + dz * dz, reach = pr * far;
                    if (off > reach * reach) continue;
                    off = MathF.Sqrt(off) / pr - 1;
                    if (off < -0.25f) { under1 = true; break; }
                    crumbs = Math.Max(crumbs, Crumbs.Thick * MathF.Exp(-Math.Max(0, off) / Crumbs.Reach));
                }
            if (under1 || chance > Math.Max(Math.Max(s.Bare + (1 - s.Bare) * much, skirt), crumbs)) continue;
            one(x, z, s.MinM + (s.MaxM - s.MinM) * MathF.Pow((float)rng.Uniform(0, 1), s.Steep), rng);
        }
        foreach (var (px, pz, pr, own) in big)
            if (pr >= s.MinM && pr < s.MaxM && box.Holds(px, pz)) one(px - box.X, pz - box.Z, pr, own);
    }

    public SplitMix64 Numbered(int size, (int I, int J) at) => new(Mix(_seed + 11 + (ulong)size, at.I, at.J));
}

/// <summary>
/// Where the plain's bedrock lies open (data/stones.json, bedrock): a few flat pale slabs the wind has swept, and an apron round each of the map's own rock knobs. A look only: the
/// ground is as high, as steep and as good to build on as it was. Drawn from the map's seed; ground.gdshader breaks it up with the haul road's own rock, the ground mesh carries how
/// far inside a slab each corner is. Map metres.
/// </summary>
public sealed class Bedrock
{
    readonly record struct Slab(float X, float Z, float Long, float Wide, float C, float S, ulong Own);
    const float CellM = 100;
    readonly Dictionary<(int, int), List<Slab>> _cells = new();
    readonly float _soft;

    internal Bedrock(StoneField.BedRule q, WorldMap map)
    {
        _soft = q.Soft;
        var rng = new SplitMix64(StoneField.Salt ^ (ulong)map.Seed ^ 0xBED);
        void Put(double x, double z, double size, double narrow, double turn, ulong own)
        {
            var s = new Slab((float)x, (float)z, (float)size, (float)(size * narrow), MathF.Cos((float)turn), MathF.Sin((float)turn), own);
            float reach = 1.6f * s.Long;
            for (int j = (int)MathF.Floor((s.Z - reach) / CellM); j <= (int)MathF.Floor((s.Z + reach) / CellM); j++)
                for (int i = (int)MathF.Floor((s.X - reach) / CellM); i <= (int)MathF.Floor((s.X + reach) / CellM); i++)
                    (_cells.TryGetValue((i, j), out var list) ? list : _cells[(i, j)] = new()).Add(s);
        }
        for (int left = (int)(q.PerKm2 * map.WidthM * map.DepthM / 1e6); left > 0; left--)
        {
            double x = rng.Uniform(0, map.WidthM), z = rng.Uniform(0, map.DepthM), u = rng.Uniform(0, 1), size = q.MinM + (q.MaxM - q.MinM) * u * u, narrow = rng.Uniform(q.NarrowFrom, q.NarrowTo), turn = rng.Uniform(0, Math.Tau);
            ulong own = rng.NextU64();
            double sx = map.SimX(x), sy = map.SimY(z);
            // on open, fairly level ground: a slab across a crater's rim or a scarp would look painted on
            bool open = map.KindAt(sx, sy) == GroundKind.Open;
            for (int k = 0; k < 8 && open; k++)
            {
                double ax = sx + 0.8 * size * Math.Cos(k * Math.Tau / 8), ay = sy + 0.8 * size * Math.Sin(k * Math.Tau / 8);
                open = map.KindAt(ax, ay) is GroundKind.Open or GroundKind.Boulder && map.SlopeDegAt(ax, ay) < q.SteepestDeg;
            }
            if (open) Put(x, z, size, narrow, turn, own);
        }
        foreach (var o in map.Terrain.Ground.Outcrops) Put(o.X, o.Y, o.RadiusM * q.Apron, 0.85, (o.Noise % 628) / 100.0, o.Noise);
    }

    /// <summary>How far inside a slab this place is: 0 off it, 0.5 its edge, 1 well inside.</summary>
    public float At(float x, float z)
    {
        if (!_cells.TryGetValue(((int)MathF.Floor(x / CellM), (int)MathF.Floor(z / CellM)), out var list)) return 0;
        float most = 0;
        foreach (var s in list)
        {
            float dx = x - s.X, dz = z - s.Z, u = (dx * s.C + dz * s.S) / s.Long, v = (dz * s.C - dx * s.S) / s.Wide, d = MathF.Sqrt(u * u + v * v);
            if (d > 1.6f) continue;
            float a = MathF.Atan2(v, u) + s.Own % 628 / 100f;
            d *= 1 + 0.16f * MathF.Sin(2 * a + 1) + 0.11f * MathF.Sin(3 * a + s.Own % 7) + 0.07f * MathF.Sin(5 * a + s.Own % 11);   // lobed, no two alike
            most = MathF.Max(most, Math.Clamp(0.5f + (1 - d) / _soft, 0, 1));
        }
        return most;
    }
}

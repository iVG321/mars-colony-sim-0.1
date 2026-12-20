using MarsColony.Data;

namespace MarsColony.World;

/// The map and the build zone on it (V2 Spec 1), in metres from the map's north-west corner: x east and y south, as
/// the layout and the view (+z south).
public sealed record WorldParams(double WidthM, double DepthM, double ZoneXM, double ZoneYM, double ZoneWidthM, double ZoneDepthM)
{
    public static WorldParams FromData(DataSet scenario)
    {
        var p = new WorldParams(
            scenario.Number("world.width", "m"), scenario.Number("world.depth", "m"),
            scenario.Number("world.build_zone_origin.x", "m"), scenario.Number("world.build_zone_origin.y", "m"),
            scenario.Number("layout.grid.width", "m"), scenario.Number("layout.grid.depth", "m"));
        if (!(p.WidthM > 0 && p.DepthM > 0)) throw new DataException($"{scenario.File}: the world must have a size.");
        if (p.ZoneXM < 0 || p.ZoneYM < 0 || p.ZoneXM + p.ZoneWidthM > p.WidthM || p.ZoneYM + p.ZoneDepthM > p.DepthM)
            throw new DataException($"{scenario.File}: the build zone (layout.grid at world.build_zone_origin) must lie inside the map.");
        return p;
    }

    public double ZoneX1M => ZoneXM + ZoneWidthM;
    public double ZoneY1M => ZoneYM + ZoneDepthM;

    public double DistanceToZone(double x, double y)
    {
        double dx = Math.Max(Math.Max(ZoneXM - x, x - ZoneX1M), 0);
        double dy = Math.Max(Math.Max(ZoneYM - y, y - ZoneY1M), 0);
        return dx == 0 ? dy : dy == 0 ? dx : Math.Sqrt(dx * dx + dy * dy);
    }
}

public sealed record TerrainRange(double Min, double Max)
{
    public static TerrainRange From(DataSet s, string path, string unit) => new(s.Number(path + "_min", unit), s.Number(path + "_max", unit));
}

/// Terrain generator settings (scenario <c>terrain</c>, V2 Spec 2).
public sealed record TerrainParams(
    double ZoneMarginM,
    double PlainsLongWavelengthM, double PlainsLongAmplitudeM, double PlainsShortWavelengthM, double PlainsShortAmplitudeM,
    int CraterCount, double CraterMinDiameterM, double CraterMaxDiameterM, double CraterSizeExponent,
    double CraterDepthRatio, double CraterRimRatio, double CraterEjectaRadii,
    TerrainRange RidgeCount, TerrainRange RidgeLengthM, TerrainRange RidgeHalfWidthM, TerrainRange RidgeHeightM, double RidgeRoughness, double RidgeRoughnessWavelengthM,
    TerrainRange DuneFields, TerrainRange DuneRadiusM, TerrainRange DuneHeightM, TerrainRange DuneWavelengthM, double WindX, double WindY, double DuneStossShare,
    TerrainRange PatternedPatches, TerrainRange PatternedRadiusM, TerrainRange PatternedCellM,
    double BoulderCraterMinDiameterM, int BouldersPerCrater, int BouldersPerRidge, TerrainRange BoulderDiameterM)
{
    public static TerrainParams FromData(DataSet s)
    {
        const string t = "terrain.";
        var p = new TerrainParams(
            s.Number(t + "zone_margin", "m"),
            s.Number(t + "plains.long_wavelength", "m"), s.Number(t + "plains.long_amplitude", "m"),
            s.Number(t + "plains.short_wavelength", "m"), s.Number(t + "plains.short_amplitude", "m"),
            s.Get(t + "craters.count").Int32(), s.Number(t + "craters.min_diameter", "m"), s.Number(t + "craters.max_diameter", "m"),
            s.Number(t + "craters.size_exponent", "1"), s.Number(t + "craters.depth_ratio", "1"), s.Number(t + "craters.rim_ratio", "1"),
            s.Number(t + "craters.ejecta_radii", "1"),
            new TerrainRange(s.Number(t + "ridges.count_min", "1"), s.Number(t + "ridges.count_max", "1")),
            TerrainRange.From(s, t + "ridges.length", "m"), TerrainRange.From(s, t + "ridges.half_width", "m"), TerrainRange.From(s, t + "ridges.height", "m"),
            s.Number(t + "ridges.roughness", "1"), s.Number(t + "ridges.roughness_wavelength", "m"),
            new TerrainRange(s.Number(t + "dunes.fields_min", "1"), s.Number(t + "dunes.fields_max", "1")),
            TerrainRange.From(s, t + "dunes.radius", "m"), TerrainRange.From(s, t + "dunes.height", "m"), TerrainRange.From(s, t + "dunes.wavelength", "m"),
            s.Number(t + "dunes.wind_x", "1"), s.Number(t + "dunes.wind_y", "1"), s.Number(t + "dunes.stoss_share", "1"),
            new TerrainRange(s.Number(t + "patterned_ground.patches_min", "1"), s.Number(t + "patterned_ground.patches_max", "1")),
            TerrainRange.From(s, t + "patterned_ground.radius", "m"), TerrainRange.From(s, t + "patterned_ground.cell", "m"),
            s.Number(t + "boulders.crater_min_diameter", "m"), s.Get(t + "boulders.per_crater").Int32(), s.Get(t + "boulders.per_ridge").Int32(),
            TerrainRange.From(s, t + "boulders.diameter", "m"));
        // the size law is inverted with a division (slope 1) or a square root (slope 2), both exact on every platform
        if (p.CraterSizeExponent is not (1 or 2)) throw new DataException($"{s.File}: terrain.craters.size_exponent must be 1 or 2.");
        if (!(p.CraterMinDiameterM > 0 && p.CraterMaxDiameterM >= p.CraterMinDiameterM)) throw new DataException($"{s.File}: crater diameters must be 0 < min <= max.");
        if (!(p.CraterEjectaRadii > 1)) throw new DataException($"{s.File}: terrain.craters.ejecta_radii must be more than 1.");
        if (!(p.DuneStossShare > 0 && p.DuneStossShare < 1)) throw new DataException($"{s.File}: terrain.dunes.stoss_share must be between 0 and 1.");
        if (p.WindX == 0 && p.WindY == 0) throw new DataException($"{s.File}: the dune wind needs a direction.");
        return p;
    }
}

/// A terrain feature: its kind, position (world m) and size (m: diameter, length or radius).
public interface ITerrainFeature
{
    string Kind { get; }
    double X { get; }
    double Y { get; }
    double SizeM { get; }
}

/// A simple crater (V2 Spec 2): a parabolic bowl whose floor lies <see cref="DepthM"/> below the rim crest, the rim
/// <see cref="RimM"/> above the surrounding ground, and ejecta thinning as (r/R)^-3 out to <see cref="EjectaRadii"/>.
public sealed record Crater(double X, double Y, double DiameterM, double DepthM, double RimM, double EjectaRadii) : ITerrainFeature
{
    public string Kind => "crater";
    public double SizeM => DiameterM;
    public double RadiusM => DiameterM / 2;
    public double ExtentM => RadiusM * EjectaRadii;

    public double ProfileM(double distanceM)
    {
        double r = distanceM / RadiusM;
        if (r <= 1) return RimM - DepthM * (1 - r * r);
        if (r >= EjectaRadii) return 0;
        double end = 1 / (EjectaRadii * EjectaRadii * EjectaRadii);
        return RimM * (1 / (r * r * r) - end) / (1 - end);
    }
}

/// A rocky ridge along a segment: highest in the middle, falling to 0 at its ends and its half-width.
public sealed record Ridge(double X0, double Y0, double X1, double Y1, double HalfWidthM, double HeightM) : ITerrainFeature
{
    public string Kind => "ridge";
    public double X => (X0 + X1) / 2;
    public double Y => (Y0 + Y1) / 2;
    public double LengthM => Math.Sqrt((X1 - X0) * (X1 - X0) + (Y1 - Y0) * (Y1 - Y0));
    public double SizeM => LengthM;
}

/// A field of parallel dunes, crests across the wind, a gentle windward side and a steep lee face.
public sealed record DuneField(double X, double Y, double RadiusM, double WavelengthM, double HeightM, double WindX, double WindY, double StossShare) : ITerrainFeature
{
    public string Kind => "dunes";
    public double SizeM => RadiusM;
}

/// A patch of polygonal patterned ground (flat; drawn as cracks; a hint of ground ice).
public sealed record PatternedGround(double X, double Y, double RadiusM, double CellM) : ITerrainFeature
{
    public string Kind => "patterned_ground";
    public double SizeM => RadiusM;
}

/// One boulder (it lies on the ground; it does not change the height field).
public sealed record Boulder(double X, double Y, double DiameterM) : ITerrainFeature
{
    public string Kind => "boulder";
    public double SizeM => DiameterM;
}

/// What the ground is at a point, as weights from 0 to 1 (V2 Spec 5: colour by feature): crater floor, crater rim,
/// ridge rock, dune sand and patterned ground (with that patch's polygon cell size).
public readonly record struct TerrainSurface(double CraterFloor, double CraterRim, double Rock, double Dune, double Patterned, double PatternCellM, double Ejecta = 0, double Ripple = 0);

/// What the obstacle layer (terrain slice 1, <see cref="Ground"/>) is drawn from: its numbers, its own seed, the ground kept clear for the
/// start, and where the showcase goes (round the base, away from the lander).
public sealed record GroundSetup(GroundParams Params, ulong Seed, IReadOnlyList<GroundKeep> Keep, (double X, double Y)? Anchor, (double X, double Y)? AvoidToward)
{
    /// The map's own pieces: an obstacle under one (with its margin) is taken off after the draw, so nothing else moves.
    public IReadOnlyList<GroundKeep> Pieces { get; init; } = [];

    /// Terrain slice 3: the land's relief (scenario <c>terrain.relief</c>) and its own seed, or null for the flat land of before.
    public ReliefParams? Relief { get; init; }
    public ulong ReliefSeed { get; init; }
}

/// The generated terrain (V2 Spec 2): deterministic from the seed, world data that later prototypes can use; no
/// M0–M3 physics reads it.
public sealed class Terrain
{
    private const double BucketM = 100;
    private const int MaxTries = 10_000;

    private readonly ulong _longSeed, _shortSeed, _roughSeed, _duneSeed;
    private readonly int[][] _buckets; // crater indices whose ejecta reach each 100 m cell
    private readonly (double X0, double Y0, double X1, double Y1)[] _ridgeBoxes;
    private readonly int _bucketsX, _bucketsY;

    public WorldParams World { get; }
    public TerrainParams Params { get; }
    public IReadOnlyList<Crater> Craters { get; }
    public IReadOnlyList<Ridge> Ridges { get; }
    public IReadOnlyList<DuneField> DuneFields { get; }
    public IReadOnlyList<PatternedGround> PatternedGround { get; }
    public IReadOnlyList<Boulder> Boulders { get; }

    public IReadOnlyList<ITerrainFeature> Features { get; }

    /// The obstacles on the ground (terrain slice 1): craters, boulders, outcrops and ripples that block building and paths.
    public Ground Ground { get; }

    /// The land's relief (terrain slice 3): the rolling plain, the scarps and the rubble, or null on the flat land of before.
    public Relief? Relief { get; }

    public Terrain(WorldParams world, TerrainParams p, ulong seed, GroundSetup? ground = null)
    {
        World = world;
        Params = p;
        var rng = new SplitMix64(seed);
        _longSeed = rng.NextU64();
        _shortSeed = rng.NextU64();
        _roughSeed = rng.NextU64();
        _duneSeed = rng.NextU64();

        Craters = MakeCraters(rng);
        Ridges = MakeRidges(rng);
        DuneFields = MakeDunes(rng);
        PatternedGround = MakePatterned(rng);
        Boulders = MakeBoulders(rng);
        Features = [.. Craters, .. Ridges, .. DuneFields, .. PatternedGround, .. Boulders];

        _bucketsX = (int)Math.Ceiling(world.WidthM / BucketM);
        _bucketsY = (int)Math.Ceiling(world.DepthM / BucketM);
        var buckets = new List<int>[_bucketsX * _bucketsY];
        for (int i = 0; i < buckets.Length; i++) buckets[i] = [];
        for (int i = 0; i < Craters.Count; i++)
        {
            var c = Craters[i];
            for (int by = BucketY(c.Y - c.ExtentM); by <= BucketY(c.Y + c.ExtentM); by++)
                for (int bx = BucketX(c.X - c.ExtentM); bx <= BucketX(c.X + c.ExtentM); bx++)
                    buckets[by * _bucketsX + bx].Add(i);
        }
        _buckets = buckets.Select(b => b.ToArray()).ToArray();
        _ridgeBoxes = Ridges.Select(r => (Math.Min(r.X0, r.X1) - r.HalfWidthM, Math.Min(r.Y0, r.Y1) - r.HalfWidthM,
            Math.Max(r.X0, r.X1) + r.HalfWidthM, Math.Max(r.Y0, r.Y1) + r.HalfWidthM)).ToArray();
        var g = ground ?? new GroundSetup(GroundParams.Off, 0, [], null, null);
        Ground = new Ground(world, g.Params, g.Seed, g.Keep, g.Anchor, g.AvoidToward, p.WindX, p.WindY, Busy, g.Pieces);
        if (g.Relief is { } rp)
            Relief = new Relief(rp, g.ReliefSeed, g.Anchor, [.. g.Keep, .. g.Pieces], world,
                Craters.Select(c => (c.X, c.Y, c.RadiusM)).Concat(Ground.Craters.Select(c => (c.X, c.Y, c.DiameterM / 2))));
    }

    /// True where the older relief features (V2 Spec 2) already stand within r: the obstacle layer keeps off them.
    private bool Busy(double x, double y, double r)
    {
        foreach (var c in Craters) if ((x - c.X) * (x - c.X) + (y - c.Y) * (y - c.Y) < (c.RadiusM * 1.4 + r) * (c.RadiusM * 1.4 + r)) return true;
        foreach (var b in _ridgeBoxes) if (x + r > b.X0 && x - r < b.X1 && y + r > b.Y0 && y - r < b.Y1) return true;
        foreach (var f in DuneFields) if ((x - f.X) * (x - f.X) + (y - f.Y) * (y - f.Y) < (f.RadiusM + r) * (f.RadiusM + r)) return true;
        foreach (var f in PatternedGround) if ((x - f.X) * (x - f.X) + (y - f.Y) * (y - f.Y) < (f.RadiusM + r) * (f.RadiusM + r)) return true;
        return false;
    }

    /// Terrain slice 3: the height at every cell centre of a grid (world metres from the map's corner, row by row) and the relief's rubble
    /// (talus and rock fields), baked once per sim. The smooth relief is drawn on a grid twice as coarse and interpolated (its finest octave
    /// is a few centimetres); the obstacles, crater bowls and the features off the build zone are drawn at every cell. Each cell is computed
    /// on its own, so the threads do not change the result.
    public (float[] Heights, bool[] Rubble) Bake(int w, int d, double cellM)
    {
        var heights = new float[w * d];
        var rubble = new bool[w * d];
        double cc = 2 * cellM;
        int cw = w / 2 + 2, cd = d / 2 + 2;
        var coarse = new float[cw * cd];
        var side = new float[cw * cd];
        var r = Relief;
        if (r != null)
            Parallel.For(0, cd, j =>
            {
                for (int i = 0; i < cw; i++)
                {
                    double x = i * cc, y = j * cc;
                    double sc = r.Scarp(x, y, out double sd);
                    coarse[i + j * cw] = (float)(r.Plain(x, y) * r.Calm(x, y) + sc);
                    side[i + j * cw] = (float)sd;
                }
            });
        Parallel.For(0, d, cy =>
        {
            for (int cx = 0; cx < w; cx++)
            {
                double x = (cx + 0.5) * cellM, y = (cy + 0.5) * cellM;
                double h = Ground.HeightAt(x, y);
                double zw = ZoneWeight(x, y);
                if (zw > 0) h += zw * (Plains(x, y) + CraterHeight(x, y) + RidgeHeight(x, y) + DuneHeight(x, y));
                if (r != null)
                {
                    double fx = Math.Min(x / cc, cw - 1.001), fy = Math.Min(y / cc, cd - 1.001);
                    int i = (int)fx, j = (int)fy, k = i + j * cw;
                    double tx = fx - i, ty = fy - j;
                    double a = coarse[k] + (coarse[k + 1] - coarse[k]) * tx, b = coarse[k + cw] + (coarse[k + cw + 1] - coarse[k + cw]) * tx;
                    h += a + (b - a) * ty;
                    double sa = side[k] + (side[k + 1] - side[k]) * tx, sb = side[k + cw] + (side[k + cw + 1] - side[k + cw]) * tx;
                    rubble[cx + cy * w] = r.RubbleAt(x, y, sa + (sb - sa) * ty);
                }
                heights[cx + cy * w] = (float)h;
            }
        });
        return (heights, rubble);
    }

    public static Terrain FromData(DataSet scenario, ulong seed) =>
        new(WorldParams.FromData(scenario), TerrainParams.FromData(scenario), seed);

    // ---- height -------------------------------------------------------------------------------------------------

    public double Height(double x, double y)
    {
        double g = Ground.HeightAt(x, y);   // the obstacles' relief, also on the flat pad (terrain slice 1)
        if (Relief != null) g += Relief.Height(x, y);   // the land's own rolling relief and scarps, everywhere (terrain slice 3)
        double w = ZoneWeight(x, y);
        if (w == 0) return g;
        double h = Plains(x, y) + CraterHeight(x, y) + RidgeHeight(x, y) + DuneHeight(x, y);
        return (w == 1 ? h : w * h) + g;
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    public double ZoneWeight(double x, double y)
    {
        double d = World.DistanceToZone(x, y);
        if (d == 0) return 0;
        if (d >= Params.ZoneMarginM) return 1;
        double t = d / Params.ZoneMarginM;
        return t * t * (3 - 2 * t);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    public double Plains(double x, double y) =>
        Params.PlainsLongAmplitudeM * ValueNoise(_longSeed, x / Params.PlainsLongWavelengthM, y / Params.PlainsLongWavelengthM)
        + Params.PlainsShortAmplitudeM * ValueNoise(_shortSeed, x / Params.PlainsShortWavelengthM, y / Params.PlainsShortWavelengthM);

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    public double CraterHeight(double x, double y)
    {
        double h = 0;
        foreach (int i in _buckets[BucketY(y) * _bucketsX + BucketX(x)])
        {
            var c = Craters[i];
            double dx = x - c.X, dy = y - c.Y, r2 = dx * dx + dy * dy;
            if (r2 >= c.ExtentM * c.ExtentM) continue;
            h += c.ProfileM(Math.Sqrt(r2));
        }
        return h;
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    public double RidgeHeight(double x, double y)
    {
        double h = 0;
        for (int i = 0; i < _ridgeBoxes.Length; i++)
        {
            var box = _ridgeBoxes[i];
            if (x < box.X0 || x > box.X1 || y < box.Y0 || y > box.Y1) continue;
            var r = Ridges[i];
            double ex = r.X1 - r.X0, ey = r.Y1 - r.Y0, len2 = ex * ex + ey * ey;
            double s = ((x - r.X0) * ex + (y - r.Y0) * ey) / len2;
            s = s < 0 ? 0 : s > 1 ? 1 : s;
            double dx = x - (r.X0 + s * ex), dy = y - (r.Y0 + s * ey), d2 = dx * dx + dy * dy;
            double hw2 = r.HalfWidthM * r.HalfWidthM;
            if (d2 >= hw2) continue;
            double across = 1 - d2 / hw2;
            double along = 1 - (2 * s - 1) * (2 * s - 1);
            double rough = 1 - Params.RidgeRoughness + Params.RidgeRoughness * (0.5 + 0.5 *
                ValueNoise(_roughSeed, x / Params.RidgeRoughnessWavelengthM, y / Params.RidgeRoughnessWavelengthM));
            h += r.HeightM * across * across * Math.Sqrt(along) * rough;
        }
        return h;
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    public double DuneHeight(double x, double y)
    {
        double h = 0;
        foreach (var f in DuneFields)
        {
            double dx = x - f.X, dy = y - f.Y;
            if (dx >= f.RadiusM || dx <= -f.RadiusM || dy >= f.RadiusM || dy <= -f.RadiusM) continue;
            double d2 = dx * dx + dy * dy, r2 = f.RadiusM * f.RadiusM;
            if (d2 >= r2) continue;
            double env = 1 - d2 / r2;
            // crests run across the wind, gently wavy
            double s = (x * f.WindX + y * f.WindY) / f.WavelengthM
                       + 0.15 * ValueNoise(_duneSeed, x / (3 * f.WavelengthM), y / (3 * f.WavelengthM));
            double p = s - Math.Floor(s);
            double t = p < f.StossShare ? p / f.StossShare : (1 - p) / (1 - f.StossShare);
            h += f.HeightM * env * env * t * t * (3 - 2 * t);
        }
        return h;
    }

    public TerrainSurface SurfaceAt(double x, double y)
    {
        double floor = 0, rim = 0, rock = 0, dune = 0, patterned = 0, cell = 0;
        foreach (int i in _buckets[BucketY(y) * _bucketsX + BucketX(x)])
        {
            var c = Craters[i];
            double dx = x - c.X, dy = y - c.Y, r2 = dx * dx + dy * dy;
            if (r2 >= c.ExtentM * c.ExtentM) continue;
            double r = Math.Sqrt(r2) / c.RadiusM;
            floor = Math.Max(floor, 1 - Smooth(0.55, 0.9, r));
            rim = Math.Max(rim, 1 - Smooth(0, 0.3, Math.Abs(r - 1)));
        }
        for (int i = 0; i < _ridgeBoxes.Length; i++)
        {
            var box = _ridgeBoxes[i];
            if (x < box.X0 || x > box.X1 || y < box.Y0 || y > box.Y1) continue;
            var r = Ridges[i];
            double ex = r.X1 - r.X0, ey = r.Y1 - r.Y0;
            double s = Math.Clamp(((x - r.X0) * ex + (y - r.Y0) * ey) / (ex * ex + ey * ey), 0, 1);
            double dx = x - (r.X0 + s * ex), dy = y - (r.Y0 + s * ey);
            double across = 1 - (dx * dx + dy * dy) / (r.HalfWidthM * r.HalfWidthM);
            if (across <= 0) continue;
            rock = Math.Max(rock, Smooth(0.15, 0.6, across * across * Math.Sqrt(1 - (2 * s - 1) * (2 * s - 1))));
        }
        foreach (var f in DuneFields)
        {
            double dx = x - f.X, dy = y - f.Y, e = 1 - (dx * dx + dy * dy) / (f.RadiusM * f.RadiusM);
            if (e > 0) dune = Math.Max(dune, Smooth(0, 0.35, e));
        }
        foreach (var g in PatternedGround)
        {
            double dx = x - g.X, dy = y - g.Y, d2 = dx * dx + dy * dy;
            if (d2 >= g.RadiusM * g.RadiusM) continue;
            double w = 1 - Smooth(0.7, 1, Math.Sqrt(d2) / g.RadiusM);
            if (w > patterned) (patterned, cell) = (w, g.CellM);
        }
        var gs = Ground.SurfaceAt(x, y);
        if (gs.Polygon > patterned) (patterned, cell) = (gs.Polygon, gs.PolygonCellM);
        return new TerrainSurface(Math.Max(floor, gs.Floor), Math.Max(rim, gs.Rim), Math.Max(rock, gs.Rock), dune, patterned, cell, gs.Ejecta, gs.Sand);
    }

    private static double Smooth(double a, double b, double v)
    {
        double t = Math.Clamp((v - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }

    // ---- generation -------------------------------------------------------------------------------------------

    private List<Crater> MakeCraters(SplitMix64 rng)
    {
        var p = Params;
        bool square = p.CraterSizeExponent == 2;
        double a = square ? 1 / (p.CraterMinDiameterM * p.CraterMinDiameterM) : 1 / p.CraterMinDiameterM;
        double b = square ? 1 / (p.CraterMaxDiameterM * p.CraterMaxDiameterM) : 1 / p.CraterMaxDiameterM;
        var list = new List<Crater>(p.CraterCount);
        for (int i = 0; i < p.CraterCount; i++)
        {
            // cumulative N(>D) ~ D^-k between the limits (k = 1 or 2), inverted exactly
            double u = rng.Uniform(0, 1), q = a - u * (a - b);
            double d = Math.Clamp(square ? 1 / Math.Sqrt(q) : 1 / q, p.CraterMinDiameterM, p.CraterMaxDiameterM);
            var c = new Crater(0, 0, d, p.CraterDepthRatio * d, p.CraterRimRatio * d, p.CraterEjectaRadii);
            var (x, y) = PlaceAwayFromZone(rng, c.ExtentM, "crater");
            list.Add(c with { X = x, Y = y });
        }
        return list;
    }

    private List<Ridge> MakeRidges(SplitMix64 rng)
    {
        var p = Params;
        int n = Count(rng, p.RidgeCount);
        var list = new List<Ridge>(n);
        for (int i = 0; i < n; i++)
        {
            double len = Draw(rng, p.RidgeLengthM), hw = Draw(rng, p.RidgeHalfWidthM), height = Draw(rng, p.RidgeHeightM);
            var (ux, uy) = Direction(rng);
            for (int tries = 0; ; tries++)
            {
                if (tries == MaxTries) throw new InvalidOperationException("terrain: no room for a ridge away from the build zone.");
                double cx = rng.Uniform(0, World.WidthM), cy = rng.Uniform(0, World.DepthM);
                var r = new Ridge(cx - ux * len / 2, cy - uy * len / 2, cx + ux * len / 2, cy + uy * len / 2, hw, height);
                if (SegmentClearOfZone(r, hw + p.ZoneMarginM)) { list.Add(r); break; }
            }
        }
        return list;
    }

    private List<DuneField> MakeDunes(SplitMix64 rng)
    {
        var p = Params;
        double wl = Math.Sqrt(p.WindX * p.WindX + p.WindY * p.WindY);
        int n = Count(rng, p.DuneFields);
        var list = new List<DuneField>(n);
        for (int i = 0; i < n; i++)
        {
            double radius = Draw(rng, p.DuneRadiusM), height = Draw(rng, p.DuneHeightM), wave = Draw(rng, p.DuneWavelengthM);
            var (x, y) = PlaceAwayFromZone(rng, radius, "dune field");
            list.Add(new DuneField(x, y, radius, wave, height, p.WindX / wl, p.WindY / wl, p.DuneStossShare));
        }
        return list;
    }

    private List<PatternedGround> MakePatterned(SplitMix64 rng)
    {
        var p = Params;
        int n = Count(rng, p.PatternedPatches);
        var list = new List<PatternedGround>(n);
        for (int i = 0; i < n; i++)
        {
            double radius = Draw(rng, p.PatternedRadiusM), cell = Draw(rng, p.PatternedCellM);
            var (x, y) = PlaceAwayFromZone(rng, radius, "patterned ground");
            list.Add(new PatternedGround(x, y, radius, cell));
        }
        return list;
    }

    private List<Boulder> MakeBoulders(SplitMix64 rng)
    {
        var p = Params;
        var list = new List<Boulder>();
        Boulder Next(double x, double y)
        {
            double u = rng.Uniform(0, 1);
            return new Boulder(x, y, p.BoulderDiameterM.Min + (p.BoulderDiameterM.Max - p.BoulderDiameterM.Min) * u * u * u); // mostly small
        }
        foreach (var c in Craters.Where(c => c.DiameterM >= p.BoulderCraterMinDiameterM))
        {
            // round the rim, between 0.8 and 1.6 radii (rejection sampling: no trig)
            double inner = 0.8 * c.RadiusM, outer = 1.6 * c.RadiusM;
            for (int k = 0; k < p.BouldersPerCrater;)
            {
                double dx = rng.Uniform(-outer, outer), dy = rng.Uniform(-outer, outer), r2 = dx * dx + dy * dy;
                if (r2 < inner * inner || r2 > outer * outer) continue;
                list.Add(Next(c.X + dx, c.Y + dy));
                k++;
            }
        }
        foreach (var r in Ridges)
        {
            double len = r.LengthM, ux = (r.X1 - r.X0) / len, uy = (r.Y1 - r.Y0) / len;
            for (int k = 0; k < p.BouldersPerRidge; k++)
            {
                double s = rng.Uniform(0.1, 0.9) * len, off = rng.Uniform(-0.6, 0.6) * r.HalfWidthM;
                list.Add(Next(r.X0 + ux * s - uy * off, r.Y0 + uy * s + ux * off));
            }
        }
        return list;
    }

    private (double X, double Y) PlaceAwayFromZone(SplitMix64 rng, double radiusM, string what)
    {
        for (int tries = 0; tries < MaxTries; tries++)
        {
            double x = rng.Uniform(0, World.WidthM), y = rng.Uniform(0, World.DepthM);
            if (World.DistanceToZone(x, y) > radiusM + Params.ZoneMarginM) return (x, y);
        }
        throw new InvalidOperationException($"terrain: no room for a {what} away from the build zone.");
    }

    private bool SegmentClearOfZone(Ridge r, double clearanceM)
    {
        const int samples = 64;
        for (int i = 0; i <= samples; i++)
        {
            double s = (double)i / samples;
            if (World.DistanceToZone(r.X0 + s * (r.X1 - r.X0), r.Y0 + s * (r.Y1 - r.Y0)) <= clearanceM) return false;
        }
        return true;
    }

    private static int Count(SplitMix64 rng, TerrainRange r) => (int)Math.Floor(rng.Uniform(r.Min, r.Max + 1));

    private static double Draw(SplitMix64 rng, TerrainRange r) => rng.Uniform(r.Min, r.Max);

    private static (double X, double Y) Direction(SplitMix64 rng)
    {
        while (true)
        {
            double x = rng.Uniform(-1, 1), y = rng.Uniform(-1, 1), n2 = x * x + y * y;
            if (n2 > 0.01 && n2 <= 1) { double n = Math.Sqrt(n2); return (x / n, y / n); }
        }
    }

    private int BucketX(double x) => Math.Clamp((int)Math.Floor(x / BucketM), 0, _bucketsX - 1);
    private int BucketY(double y) => Math.Clamp((int)Math.Floor(y / BucketM), 0, _bucketsY - 1);

    // ---- noise ------------------------------------------------------------------------------------------------

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    public static double ValueNoise(ulong seed, double x, double y)
    {
        double fx = Math.Floor(x), fy = Math.Floor(y);
        long ix = (long)fx, iy = (long)fy;
        double tx = Fade(x - fx), ty = Fade(y - fy);
        double v00 = Lattice(seed, ix, iy), v10 = Lattice(seed, ix + 1, iy);
        double v01 = Lattice(seed, ix, iy + 1), v11 = Lattice(seed, ix + 1, iy + 1);
        double a = v00 + tx * (v10 - v00), b = v01 + tx * (v11 - v01);
        return a + ty * (b - a);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    private static double Fade(double t) => t * t * t * (t * (t * 6 - 15) + 10);

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    private static double Lattice(ulong seed, long ix, long iy)
    {
        unchecked
        {
            ulong z = Mix(seed ^ ((ulong)ix * 0x9E3779B97F4A7C15UL) ^ ((ulong)iy * 0xC2B2AE3D27D4EB4FUL));
            return (z >> 11) * (1.0 / (1UL << 53)) * 2 - 1;
        }
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    private static ulong Mix(ulong z)
    {
        unchecked
        {
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }
}

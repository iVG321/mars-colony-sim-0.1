using MarsColony.Data;

namespace MarsColony.World;

/// One body of water ice on the map (ice map, 2026-12-10): its middle (always inside it) and the radius that bounds its organic footprint, in
/// world metres; its type (icy soil, buried ice or the ice sheet), the water mass fraction of the material, the depth of overburden over it,
/// and the water it held at the start. Its outline is not a circle: <see cref="DepositMap.Shape"/> warps it with its own noise.
public sealed record WaterDeposit(int Id, double X, double Y, double RadiusM, string Type, double WaterFraction, double DepthM, double WaterKg)
{
    /// An ice sheet's thickness below its cover, or a buried-ice lens's thickness (m); 0 for icy soil.
    public double ThicknessM { get; init; }

    /// An ice sheet whose centre is on a crater floor (the crater cut through its cover).
    public bool InCrater { get; init; }

    /// The shape's noise seed, its core radius (m), how far its outline is pushed about (share of the core) and how holey it is (0: solid).
    public ulong ShapeSeed { get; init; }
    public double CoreM { get; init; }
    public double Warp { get; init; }
    public double Holes { get; init; }
}

/// An orbital hint (a fuzzy circle: a targeted HiRISE/SHARAD clue inside the SWIM map's one ~3 km pixel), in world metres. DepositId is the
/// deposit under it, or null for a false hint.
public sealed record OrbitalHint(int Id, double X, double Y, double RadiusM, int? DepositId);

/// The deposit generator's numbers (scenario <c>deposits</c>): the shallow icy soil patches, the buried ice lenses, the scouted patch, the hints.
public sealed record DepositParams(
    int SoilCountMin, int SoilCountMax, double SoilDistanceMinM, double SoilDistanceMaxM, double SoilFractionMin, double SoilFractionMax,
    double SoilDepthMinM, double SoilDepthMaxM, double SoilCoreMinM, double SoilCoreMaxM,
    int DenseCountMin, int DenseCountMax, double DenseDistanceMinM, double DenseDistanceMaxM, double DenseFractionMin, double DenseFractionMax,
    double DenseDepthMinM, double DenseDepthMaxM, double DenseCoreMinM, double DenseCoreMaxM, double DenseThicknessMinM, double DenseThicknessMaxM,
    double HintErrorM, double HintRadiusM, int FalseHints, int ScoutedCount, double ScoutedMinM, double ScoutedMaxM, double ClearOfBaseM)
{
    public static DepositParams FromData(DataSet s)
    {
        double N(string k, string unit) => s.Number("deposits." + k, unit);
        int I(string k) => s.Get("deposits." + k).Int32();
        var p = new DepositParams(
            I("soil_count_min"), I("soil_count_max"), N("soil_distance_min", "m"), N("soil_distance_max", "m"),
            N("icy_soil_fraction_min", "1"), N("icy_soil_fraction_max", "1"), N("icy_soil_depth_min", "m"), N("icy_soil_depth_max", "m"),
            N("radius_min", "m"), N("radius_max", "m"),
            I("dense_count_min"), I("dense_count_max"), N("dense_distance_min", "m"), N("dense_distance_max", "m"),
            N("dense_fraction_min", "1"), N("dense_fraction_max", "1"), N("glacier_depth_min", "m"), N("glacier_depth_max", "m"),
            N("dense_radius_min", "m"), N("dense_radius_max", "m"), N("dense_thickness_min", "m"), N("dense_thickness_max", "m"),
            N("hint_error", "m"), N("hint_radius", "m"), I("false_hints"),
            I("scouted_count"), N("scouted_min_m", "m"), N("scouted_max_m", "m"), N("clear_of_base", "m"));
        if (p.SoilCountMin < 0 || p.SoilCountMax < p.SoilCountMin || p.DenseCountMin < 0 || p.DenseCountMax < p.DenseCountMin)
            throw new DataException($"{s.File}: deposits soil_count and dense_count must be 0 <= min <= max.");
        if (!(p.SoilDistanceMaxM > p.SoilDistanceMinM && p.DenseDistanceMaxM > p.DenseDistanceMinM))
            throw new DataException($"{s.File}: deposits soil_distance and dense_distance: max must exceed min.");
        if (p.ScoutedCount < 0 || !(p.ScoutedMaxM > p.ScoutedMinM && p.ScoutedMinM >= 0)) throw new DataException($"{s.File}: deposits.scouted_count must be 0 or more and scouted_max_m must exceed scouted_min_m.");
        foreach (var f in new[] { p.SoilFractionMin, p.SoilFractionMax, p.DenseFractionMin, p.DenseFractionMax })
            if (f is <= 0 or > 1) throw new DataException($"{s.File}: deposit water fractions must be in (0, 1].");
        return p;
    }
}

/// The water deposits and orbital hints of one map (ice map, 2026-12-10). Each kind draws from its own SplitMix64 stream in a fixed order, so
/// the same seed always gives the same map. Where a deposit sits follows the ground ice field (<see cref="IceField"/>): icy soil patches where
/// the shallow ice is richest, buried ice lenses on crater floors and pole-facing slopes, the one rich sheet on the guaranteed crater's floor.
public sealed class DepositMap
{
    public const string IcySoil = "icy soil", GlacierIce = "buried ice", IceSheet = "ice sheet";

    public static readonly string[] Kinds = [IcySoil, GlacierIce, IceSheet];

    public IReadOnlyList<WaterDeposit> Deposits => _deposits;

    private readonly List<WaterDeposit> _deposits = [];
    public IReadOnlyList<OrbitalHint> Hints { get; private set; } = [];
    public double SiteX { get; }
    public double SiteY { get; }

    public int ScoutedCount { get; }

    /// The index of the first scouted deposit: the drawn ones come before, the ice sheet after.
    public int ScoutedFirst { get; }

    public int SheetCount { get; private set; }

    /// The ground ice field the deposits sit in (shallow icy soil everywhere, patchy).
    public IceField Field { get; }

    private readonly double _turn;
    private readonly WorldParams _world;
    private readonly DepositParams _p;
    private readonly List<(double X, double Y, int? Deposit)> _hintDraws = [];
    private readonly SplitMix64 _hintRng;

    public DepositMap(WorldParams world, DepositParams p, double siteX, double siteY, ulong seed, ulong scoutedSeed, double turnRad, IceField field)
    {
        (SiteX, SiteY, _turn, _world, _p, Field) = (siteX, siteY, turnRad, world, p, field);
        var rng = new SplitMix64(seed);
        _hintRng = new SplitMix64(seed ^ 0x4817_7A5EUL);
        // icy soil patches: the shallow ice table's richer spots (Phoenix: ice 5-18 cm down, its depth varying tenfold trench to trench)
        int soil = Count(rng, p.SoilCountMin, p.SoilCountMax);
        for (int i = 0; i < soil; i++)
        {
            double core = rng.Uniform(p.SoilCoreMinM, p.SoilCoreMaxM);
            var (x, y) = Pick(rng, p.SoilDistanceMinM, p.SoilDistanceMaxM, core, 10, (x, y) => field.SoilAt(x, y) / field.Params.SoilMax + 0.2 * rng.Uniform(0, 1) + Spread(x, y));
            double fraction = rng.Uniform(p.SoilFractionMin, p.SoilFractionMax), depth = rng.Uniform(p.SoilDepthMinM, p.SoilDepthMaxM);
            AddDrawn(Soil(x, y, core, fraction, depth, rng.NextU64()), true);
        }
        // buried ice lenses: nearly pure excess ice (Phoenix's Dodo-Goldilocks), kept where the cold traps are: crater floors, pole-facing slopes
        int dense = Count(rng, p.DenseCountMin, p.DenseCountMax);
        for (int i = 0; i < dense; i++)
        {
            double core = rng.Uniform(p.DenseCoreMinM, p.DenseCoreMaxM);
            var (x, y) = Pick(rng, p.DenseDistanceMinM, p.DenseDistanceMaxM, core, 14, (x, y) => field.ColdTrapAt(x, y) + 0.3 * rng.Uniform(0, 1) + 1.5 * Spread(x, y));
            double fraction = rng.Uniform(p.DenseFractionMin, p.DenseFractionMax), depth = rng.Uniform(p.DenseDepthMinM, p.DenseDepthMaxM);
            double thick = rng.Uniform(p.DenseThicknessMinM, p.DenseThicknessMaxM);
            var shape = new WaterDeposit(0, x, y, Bound(core, 0.45), GlacierIce, fraction, depth, 0) { ThicknessM = thick, ShapeSeed = rng.NextU64(), CoreM = core, Warp = 0.45 };
            AddDrawn(shape with { WaterKg = Integral(shape) * thick * field.Params.IceDensity * fraction }, true);
        }
        // the scouted patch near the landing site: the site was picked for it from orbit (SWIM was made to choose landing sites by their ice)
        var scouted = new SplitMix64(scoutedSeed);
        ScoutedFirst = _deposits.Count;
        for (int k = 0; k < p.ScoutedCount; k++)
        {
            double core = p.SoilCoreMinM;
            var (x, y) = Pick(scouted, p.ScoutedMinM, p.ScoutedMaxM, core, 6, (x, y) => field.SoilAt(x, y));
            AddDrawn(Soil(x, y, core, p.SoilFractionMin, p.SoilDepthMinM, scouted.NextU64()), false);
        }
        ScoutedCount = p.ScoutedCount;
        for (int i = 0; i < p.FalseHints; i++)
        {
            var (x, y, _) = RingPoint(_hintRng, p.DenseDistanceMinM, p.SoilDistanceMaxM);
            _hintDraws.Add((x, y, null));
        }
        NumberHints();
    }

    /// Up to 1 for a spot far from the deposits already placed (600 m or more): spreads them round the base, so each direction has some ice.
    private double Spread(double x, double y)
    {
        double near = 600;
        foreach (var d in _deposits) near = Math.Min(near, Math.Sqrt((d.X - x) * (d.X - x) + (d.Y - y) * (d.Y - y)));
        return near / 600;
    }

    private static int Count(SplitMix64 rng, int min, int max) => min + (int)Math.Min(max - min, Math.Floor(rng.Uniform(0, max - min + 1)));

    private WaterDeposit Soil(double x, double y, double core, double fraction, double depth, ulong seed)
    {
        var shape = new WaterDeposit(0, x, y, Bound(core, 0.55), IcySoil, fraction, depth, 0) { ShapeSeed = seed, CoreM = core, Warp = 0.55, Holes = 0.42 };
        return shape with { WaterKg = Integral(shape) * Field.Params.LayerM * Field.Params.SoilDensity * fraction };
    }

    private void AddDrawn(WaterDeposit d, bool hinted)
    {
        d = d with { Id = _deposits.Count + 1 };
        _deposits.Add(d);
        if (!hinted) return;
        double hr = _p.HintErrorM * Math.Sqrt(_hintRng.Uniform(0, 1)), ha = _hintRng.Uniform(0, 2 * Math.PI);
        _hintDraws.Add((Clamp(d.X + hr * Math.Cos(ha + _turn), _world.WidthM), Clamp(d.Y + hr * Math.Sin(ha + _turn), _world.DepthM), d.Id));
    }

    // hints are numbered by position, so their order says nothing about which are real (in the site's own frame when it is turned)
    private void NumberHints()
    {
        var ordered = _turn == 0 ? _hintDraws.OrderBy(h => h.X).ThenBy(h => h.Y)
            : _hintDraws.OrderBy(h => (h.X - SiteX) * Math.Cos(_turn) + (h.Y - SiteY) * Math.Sin(_turn)).ThenBy(h => (h.Y - SiteY) * Math.Cos(_turn) - (h.X - SiteX) * Math.Sin(_turn));
        Hints = ordered.Select((h, k) => new OrbitalHint(k + 1, h.X, h.Y, _p.HintRadiusM, h.Deposit)).ToList();
    }

    /// The radius that holds a shape of this core and warp whole (the outline wobbles to 1.3 cores, the warp pushes it out by up to √2 × warp).
    private static double Bound(double core, double warp) => core * (1.3 + 1.42 * warp) + 1;

    /// The best of <paramref name="tries"/> ring points by the score, on open ground and clear of the base and the deposits already placed.
    private (double X, double Y) Pick(SplitMix64 rng, double minM, double maxM, double core, int tries, Func<double, double, double> score)
    {
        (double X, double Y)? best = null;
        double bestScore = double.MinValue;
        for (int t = 0; t < tries * 4 && (best == null || t < tries); t++)
        {
            var (x, y, _) = RingPoint(rng, minM, maxM);
            if (DistanceFromSite(x, y) < _p.ClearOfBaseM + core || !Field.OpenAt(x, y)) continue;
            if (_deposits.Any(d => Math.Sqrt((d.X - x) * (d.X - x) + (d.Y - y) * (d.Y - y)) < d.CoreM * 1.6 + core * 1.6 + 20)) continue;
            double s = score(x, y);
            if (s > bestScore) (best, bestScore) = ((x, y), s);
        }
        if (best is { } b) return b;
        var (fx, fy, _) = RingPoint(rng, minM, maxM);
        return (fx, fy);
    }

    public double DistanceFromSite(double x, double y) => Math.Sqrt((x - SiteX) * (x - SiteX) + (y - SiteY) * (y - SiteY));

    private (double X, double Y, double R) RingPoint(SplitMix64 rng, double minM, double maxM)
    {
        double x = 0, y = 0, r = 0;
        for (int tries = 0; tries < 64; tries++)
        {
            r = rng.Uniform(minM, maxM);
            double a = rng.Uniform(0, 2 * Math.PI) + _turn;
            (x, y) = (SiteX + r * Math.Cos(a), SiteY + r * Math.Sin(a));
            if (x >= 0 && y >= 0 && x <= _world.WidthM && y <= _world.DepthM) return (x, y, r);
        }
        (x, y) = (Clamp(x, _world.WidthM), Clamp(y, _world.DepthM));
        return (x, y, DistanceFromSite(x, y));
    }

    private static double Clamp(double v, double max) => Math.Clamp(v, 0, max);

    // ---- the shape ----------------------------------------------------------------------------------------------------------------------------

    /// How much of deposit <paramref name="d"/> is at a point, 0 (outside) to 1 (its heart): a disc pushed about by two noise fields (domain
    /// warp) with a wobbling edge, so no two deposits share an outline; icy soil also breaks into patches with gaps of dry ground. The warp
    /// fades to nothing at the middle, so the middle is always inside.
    public static double Shape(WaterDeposit d, double x, double y)
    {
        double dx = x - d.X, dy = y - d.Y, r2 = dx * dx + dy * dy;
        if (r2 >= d.RadiusM * d.RadiusM || d.CoreM <= 0) return 0;
        double r0 = Math.Sqrt(r2), l = d.CoreM * 0.9, near = Math.Min(1, r0 / (0.5 * d.CoreM)), w = d.Warp * d.CoreM * near;
        ulong s = d.ShapeSeed;
        double wx = dx + w * Terrain.ValueNoise(s, x / l, y / l), wy = dy + w * Terrain.ValueNoise(s ^ 0x5A5A, x / l + 7.3, y / l + 1.9);
        double edge = d.CoreM * (1 + 0.3 * Terrain.ValueNoise(s ^ 0xA1A1, x / (0.6 * l), y / (0.6 * l)));
        double v = 1 - Math.Sqrt(wx * wx + wy * wy) / edge;
        if (v <= 0) return 0;
        if (d.Holes > 0)
        {
            double n = 0.5 + 0.5 * Terrain.ValueNoise(s ^ 0x3C3C, x / (0.33 * l), y / (0.33 * l));
            double keep = Smooth(d.Holes - 0.2, d.Holes + 0.12, n);
            v *= Math.Max(keep, 1 - near);
        }
        return v;
    }

    /// The deposit's ice-bearing area weighted by its shape (m²), summed on a 4 m grid: what its water is made of.
    private static double Integral(WaterDeposit d)
    {
        const double step = 4;
        double sum = 0;
        for (double y = d.Y - d.RadiusM; y <= d.Y + d.RadiusM; y += step)
            for (double x = d.X - d.RadiusM; x <= d.X + d.RadiusM; x += step)
                sum += Shape(d, x, y);
        return sum * step * step;
    }

    /// The water-bearing share of the ground at a point, as the survey maps it: the deposits' own fractions inside them, the shallow icy
    /// soil elsewhere; and the deposit there (null on plain ground).
    public (double Fraction, int? Deposit) At(double x, double y)
    {
        double best = Field.SoilAt(x, y);
        int? id = null;
        foreach (var d in _deposits)
        {
            double v = Shape(d, x, y);
            if (v <= 0.02) continue;
            double f = Inside(d, best, v);
            if (id == null || f >= best) (best, id) = (Math.Max(best, f), d.Id);
        }
        return (best, id);
    }

    /// The whole map rasterized once (the view's heatmap and the cursor's readout): per cell the water fraction and the deposit's id (0: none).
    public (float[] Fraction, byte[] Deposit, int Cols, int Rows, double CellM) Raster()
    {
        if (_raster is { } r) return r;
        double cell = Field.Params.CellM;
        int cols = (int)Math.Ceiling(_world.WidthM / cell), rows = (int)Math.Ceiling(_world.DepthM / cell);
        var frac = new float[cols * rows];
        var dep = new byte[cols * rows];
        Parallel.For(0, rows, j =>
        {
            for (int i = 0; i < cols; i++) frac[j * cols + i] = (float)Field.SoilAt((i + 0.5) * cell, (j + 0.5) * cell);
        });
        foreach (var d in _deposits)
        {
            int i0 = Math.Max(0, (int)((d.X - d.RadiusM) / cell)), i1 = Math.Min(cols - 1, (int)((d.X + d.RadiusM) / cell));
            int j0 = Math.Max(0, (int)((d.Y - d.RadiusM) / cell)), j1 = Math.Min(rows - 1, (int)((d.Y + d.RadiusM) / cell));
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    double v = Shape(d, (i + 0.5) * cell, (j + 0.5) * cell);
                    if (v <= 0.02) continue;
                    int k = j * cols + i;
                    float f = (float)Inside(d, frac[k], v);
                    if (dep[k] == 0 || f > frac[k]) { frac[k] = Math.Max(frac[k], f); dep[k] = (byte)Math.Min(255, d.Id); }
                }
        }
        _raster = (frac, dep, cols, rows, cell);
        return _raster.Value;
    }

    private (float[], byte[], int, int, double)? _raster;

    /// The fraction inside a deposit: from the soil around it up to the deposit's own at its heart (a soft edge a third of the way in).
    private static double Inside(WaterDeposit d, double soil, double v) => soil + (Math.Max(soil, d.WaterFraction) - soil) * Smooth(0.02, 0.35, v);

    private static double Smooth(double a, double b, double v)
    {
        double t = Math.Clamp((v - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// The rich buried ice sheet (ice mine 2026-12-08; ice map 2026-12-10: exactly one): on the guaranteed small crater's floor when the ground has
    /// one, else on a wide enough crater floor in the ring, else on the open plain. It holds centuries of water (it never runs out in play). Hidden
    /// like the rest: orbit sees a hint (SHARAD's subsurface echo, a terraced crater), the rover's survey maps it.
    public void AddSheets(WorldParams world, SheetParams p, ulong seed, (double X, double Y, double FloorRadiusM)? iceCrater,
        IReadOnlyList<(double X, double Y, double FloorRadiusM)> craters)
    {
        if (p.CountMax <= 0) return;
        var rng = new SplitMix64(seed);
        int count = Count(rng, p.CountMin, p.CountMax);
        var used = new List<(double X, double Y)>();
        for (int i = 0; i < count; i++)
        {
            var near = craters.Where(c => DistanceFromSite(c.X, c.Y) is var d && d >= p.DistanceMinM && d <= p.DistanceMaxM && c.FloorRadiusM >= p.CraterFloorMinM
                && c.X > 0 && c.Y > 0 && c.X < world.WidthM && c.Y < world.DepthM && used.All(u => Math.Sqrt((u.X - c.X) * (u.X - c.X) + (u.Y - c.Y) * (u.Y - c.Y)) > 2 * p.RadiusMaxM)).ToList();
            if (i == 0 && iceCrater is { } ic) near = [ic];
            double x, y, core;
            bool inCrater = near.Count > 0;
            double pick = rng.Uniform(0, 1), size = rng.Uniform(0, 1);
            if (near.Count > 0)
            {
                var c = near[(int)Math.Min(near.Count - 1, Math.Floor(pick * near.Count))];
                (x, y, core) = (c.X, c.Y, Math.Min(p.RadiusMinM + (p.RadiusMaxM - p.RadiusMinM) * size, c.FloorRadiusM * 0.8));
            }
            else
            {
                (x, y, _) = RingPoint(rng, p.DistanceMinM, p.DistanceMaxM);
                core = p.RadiusMinM + (p.RadiusMaxM - p.RadiusMinM) * size;
            }
            double fraction = rng.Uniform(p.FractionMinM, p.FractionMax), depth = rng.Uniform(p.CoverMinM, p.CoverMaxM), thick = rng.Uniform(p.ThicknessMinM, p.ThicknessMaxM);
            double water = Math.PI * core * core * thick * p.IceDensity * fraction;
            var d = new WaterDeposit(_deposits.Count + 1, x, y, Bound(core, 0.12), IceSheet, fraction, depth, water)
                { ThicknessM = thick, InCrater = inCrater, ShapeSeed = rng.NextU64(), CoreM = core, Warp = 0.12 };
            _deposits.Add(d);
            double hr = _p.HintErrorM * Math.Sqrt(_hintRng.Uniform(0, 1)), ha = _hintRng.Uniform(0, 2 * Math.PI);
            _hintDraws.Add((Clamp(x + hr * Math.Cos(ha), world.WidthM), Clamp(y + hr * Math.Sin(ha), world.DepthM), d.Id));
            used.Add((x, y));
        }
        SheetCount = count;
        _raster = null;
        NumberHints();
    }
}

/// The ice sheets' numbers (scenario <c>deposits.sheet_*</c>).
public sealed record SheetParams(int CountMin, int CountMax, double DistanceMinM, double DistanceMaxM, double FractionMinM, double FractionMax,
    double CoverMinM, double CoverMaxM, double ThicknessMinM, double ThicknessMaxM, double RadiusMinM, double RadiusMaxM, double CraterFloorMinM, double IceDensity)
{
    public static SheetParams FromData(DataSet s) => !s.Has("deposits.sheet_count_max") ? new(0, 0, 0, 1, 1, 1, 0, 0, 0, 0, 1, 1, 0, 1) : new(
        s.Get("deposits.sheet_count_min").Int32(), s.Get("deposits.sheet_count_max").Int32(),
        s.Number("deposits.sheet_distance_min", "m"), s.Number("deposits.sheet_distance_max", "m"),
        s.Number("deposits.sheet_fraction_min", "1"), s.Number("deposits.sheet_fraction_max", "1"),
        s.Number("deposits.sheet_cover_min", "m"), s.Number("deposits.sheet_cover_max", "m"),
        s.Number("deposits.sheet_thickness_min", "m"), s.Number("deposits.sheet_thickness_max", "m"),
        s.Number("deposits.sheet_radius_min", "m"), s.Number("deposits.sheet_radius_max", "m"),
        s.Number("deposits.sheet_crater_floor_min", "m"), s.Number("deposits.sheet_ice_density", "kg/m3"));
}

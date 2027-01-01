using MarsColony.Data;
using static MarsColony.World.Terrain;

namespace MarsColony.World;

/// One body of water ice on the map (ice map, 2026-12-10): its middle (always inside it) and the radius that bounds its organic footprint, in
/// world metres; its type (icy soil, buried ice or the ice sheet), the water mass fraction of the material, the depth of overburden over it,
/// and the water it held at the start. Its outline is not a circle: <see cref="DepositMap.Shape"/> warps it with its own noise.
public sealed record WaterDeposit(int Id, double X, double Y, double RadiusM, string Type, double WaterFraction, double DepthM, double WaterKg)
{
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

    public IReadOnlyList<WaterDeposit> Deposits => _deposits;

    private readonly List<WaterDeposit> _deposits = [];
    public IReadOnlyList<OrbitalHint> Hints { get; private set; } = [];
    public double SiteX { get; }
    public double SiteY { get; }

    /// The ground ice field the deposits sit in (shallow icy soil everywhere, patchy).
    public IceField Field { get; }

    private readonly WorldParams _world;
    private readonly DepositParams _p;
    private readonly List<(double X, double Y, int? Deposit)> _hintDraws = [];
    private readonly SplitMix64 _hintRng;

    public DepositMap(WorldParams world, DepositParams p, double siteX, double siteY, ulong seed, ulong scoutedSeed, IceField field)
    {
        (SiteX, SiteY, _world, _p, Field) = (siteX, siteY, world, p, field);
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
            var shape = new WaterDeposit(0, x, y, Bound(core, 0.45), GlacierIce, fraction, depth, 0) { ShapeSeed = rng.NextU64(), CoreM = core, Warp = 0.45 };
            AddDrawn(shape with { WaterKg = Integral(shape) * thick * field.Params.IceDensity * fraction }, true);
        }
        // the scouted patch near the landing site: the site was picked for it from orbit (SWIM was made to choose landing sites by their ice)
        var scouted = new SplitMix64(scoutedSeed);
        for (int k = 0; k < p.ScoutedCount; k++)
        {
            double core = p.SoilCoreMinM;
            var (x, y) = Pick(scouted, p.ScoutedMinM, p.ScoutedMaxM, core, 6, (x, y) => field.SoilAt(x, y));
            AddDrawn(Soil(x, y, core, p.SoilFractionMin, p.SoilDepthMinM, scouted.NextU64()), false);
        }
        for (int i = 0; i < p.FalseHints; i++)
        {
            var (x, y) = RingPoint(_hintRng, p.DenseDistanceMinM, p.SoilDistanceMaxM);
            _hintDraws.Add((x, y, null));
        }
        NumberHints();
    }

    /// One more body, placed by the caller (Scouting's first ice near the base).
    public void Add(WaterDeposit d) => _deposits.Add(d);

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
        _hintDraws.Add((Clamp(d.X + hr * Math.Cos(ha), _world.WidthM), Clamp(d.Y + hr * Math.Sin(ha), _world.DepthM), d.Id));
    }

    // hints are numbered by position, so their order says nothing about which are real
    private void NumberHints()
    {
        var ordered = _hintDraws.OrderBy(h => h.X).ThenBy(h => h.Y);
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
            var (x, y) = RingPoint(rng, minM, maxM);
            if (DistanceFromSite(x, y) < _p.ClearOfBaseM + core || !Field.OpenAt(x, y)) continue;
            if (_deposits.Any(d => Math.Sqrt((d.X - x) * (d.X - x) + (d.Y - y) * (d.Y - y)) < d.CoreM * 1.6 + core * 1.6 + 20)) continue;
            double s = score(x, y);
            if (s > bestScore) (best, bestScore) = ((x, y), s);
        }
        if (best is { } b) return b;
        return RingPoint(rng, minM, maxM);
    }

    public double DistanceFromSite(double x, double y) => Math.Sqrt((x - SiteX) * (x - SiteX) + (y - SiteY) * (y - SiteY));

    private (double X, double Y) RingPoint(SplitMix64 rng, double minM, double maxM)
    {
        double x = 0, y = 0;
        for (int tries = 0; tries < 64; tries++)
        {
            double r = rng.Uniform(minM, maxM);
            double a = rng.Uniform(0, 2 * Math.PI);
            (x, y) = (SiteX + r * Math.Cos(a), SiteY + r * Math.Sin(a));
            if (x >= 0 && y >= 0 && x <= _world.WidthM && y <= _world.DepthM) return (x, y);
        }
        return (Clamp(x, _world.WidthM), Clamp(y, _world.DepthM));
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

    /// <summary>The outer edges of a deposit (map metres), walked round its shape on a grid and rounded off: the biggest body and any at least a quarter as long.
    /// One shape for the line on the ground and for what counts as standing on it.</summary>
    public static List<List<(double X, double Y)>> Edges(WaterDeposit d)
    {
        const double at = 0.02;   // as Scouting.DepositInCell
        double step = Math.Max(1.5, d.RadiusM / 45);
        int n = (int)Math.Ceiling(2 * d.RadiusM / step) + 3;
        double x0 = d.X - d.RadiusM - step, y0 = d.Y - d.RadiusM - step;
        var v = new double[n, n];
        for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) v[i, j] = Shape(d, x0 + i * step, y0 + j * step) - at;
        // marching squares: every cut edge of the grid (told by its corner and direction) leads to the next, the ice always on the same hand
        var next = new Dictionary<(int, int, bool), (int, int, bool)>();
        for (int j = 0; j + 1 < n; j++)
            for (int i = 0; i + 1 < n; i++)
            {
                bool a = v[i, j] > 0, b = v[i + 1, j] > 0, c = v[i + 1, j + 1] > 0, e = v[i, j + 1] > 0;
                (int, int, bool) top = (i, j, true), right = (i + 1, j, false), bottom = (i, j + 1, true), left = (i, j, false);
                // each side: into the cell where the ice is on one hand, out where it is on the other
                var ins = new List<(int, int, bool)>(2); var outs = new List<(int, int, bool)>(2);
                if (a != b) (a ? outs : ins).Add(top);
                if (b != c) (b ? outs : ins).Add(right);
                if (c != e) (c ? outs : ins).Add(bottom);
                if (e != a) (e ? outs : ins).Add(left);
                for (int k = 0; k < Math.Min(ins.Count, outs.Count); k++) next[ins[k]] = outs[k];
            }
        (double X, double Y) Cut((int I, int J, bool Along) g)
        {
            double p = v[g.I, g.J], q = g.Along ? v[g.I + 1, g.J] : v[g.I, g.J + 1], t = p / (p - q);
            return (x0 + (g.I + (g.Along ? t : 0)) * step, y0 + (g.J + (g.Along ? 0 : t)) * step);
        }
        var loops = new List<(List<(double X, double Y)> Points, double Area)>();
        while (next.Count > 0)
        {
            var start = next.Keys.First(); var g = start;
            var points = new List<(double X, double Y)>();
            while (next.Remove(g, out var to)) { points.Add(Cut(g)); g = to; }
            if (points.Count < 8) continue;
            for (int pass = 0; pass < 2; pass++)
                points = points.Select((p, i) => (A: points[(i + points.Count - 1) % points.Count], P: p, B: points[(i + 1) % points.Count])).Select(t => ((t.A.X + 2 * t.P.X + t.B.X) / 4, (t.A.Y + 2 * t.P.Y + t.B.Y) / 4)).ToList();
            double area = 0;
            for (int i = 0; i < points.Count; i++) { var (p, q) = (points[i], points[(i + 1) % points.Count]); area += (p.X * q.Y - p.Y * q.X) / 2; }
            loops.Add((points, area));
        }
        if (loops.Count == 0) return new();
        var big = loops.MaxBy(l => Math.Abs(l.Area));   // the biggest body turns the way the bodies turn; the holes turn the other way
        return loops.Where(l => l.Area * big.Area > 0 && l.Points.Count * 4 >= big.Points.Count).Select(l => l.Points).ToList();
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

    /// The fraction inside a deposit: from the soil around it up to the deposit's own at its heart (a soft edge a third of the way in).
    private static double Inside(WaterDeposit d, double soil, double v) => soil + (Math.Max(soil, d.WaterFraction) - soil) * Smooth(0.02, 0.35, v);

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
            double pick = rng.Uniform(0, 1), size = rng.Uniform(0, 1);
            if (near.Count > 0)
            {
                var c = near[(int)Math.Min(near.Count - 1, Math.Floor(pick * near.Count))];
                (x, y, core) = (c.X, c.Y, Math.Min(p.RadiusMinM + (p.RadiusMaxM - p.RadiusMinM) * size, c.FloorRadiusM * 0.8));
            }
            else
            {
                (x, y) = RingPoint(rng, p.DistanceMinM, p.DistanceMaxM);
                core = p.RadiusMinM + (p.RadiusMaxM - p.RadiusMinM) * size;
            }
            double fraction = rng.Uniform(p.FractionMinM, p.FractionMax), depth = rng.Uniform(p.CoverMinM, p.CoverMaxM), thick = rng.Uniform(p.ThicknessMinM, p.ThicknessMaxM);
            double water = Math.PI * core * core * thick * p.IceDensity * fraction;
            var d = new WaterDeposit(_deposits.Count + 1, x, y, Bound(core, 0.12), IceSheet, fraction, depth, water)
                { ShapeSeed = rng.NextU64(), CoreM = core, Warp = 0.12 };
            _deposits.Add(d);
            double hr = _p.HintErrorM * Math.Sqrt(_hintRng.Uniform(0, 1)), ha = _hintRng.Uniform(0, 2 * Math.PI);
            _hintDraws.Add((Clamp(x + hr * Math.Cos(ha), world.WidthM), Clamp(y + hr * Math.Sin(ha), world.DepthM), d.Id));
            used.Add((x, y));
        }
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

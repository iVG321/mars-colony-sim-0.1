using MarsColony.Data;

namespace MarsColony.World;

/// What stands on a patch of ground (terrain slice 1), highest wins where two meet. Open and Sand let a colonist walk;
/// only Open takes a building.
public enum GroundKind : byte { Open = 0, Sand = 1, Rock = 2, Boulder = 3, Rim = 4, Pit = 5, Outcrop = 6 }

/// A keep-clear capsule: no obstacle within R of the segment (a circle when the ends meet), world metres.
public readonly record struct GroundKeep(double X0, double Y0, double X1, double Y1, double R)
{
    public static GroundKeep Circle(double x, double y, double r) => new(x, y, x, y, r);

    public double Distance(double x, double y)
    {
        double ex = X1 - X0, ey = Y1 - Y0, len2 = ex * ex + ey * ey;
        double s = len2 == 0 ? 0 : Math.Clamp(((x - X0) * ex + (y - Y0) * ey) / len2, 0, 1);
        double dx = x - (X0 + s * ex), dy = y - (Y0 + s * ey);
        return Math.Sqrt(dx * dx + dy * dy) - R;
    }
}

/// The obstacle generator's numbers (scenario <c>terrain.ground</c>), read from data with their sources.
public sealed record GroundParams(
    bool Enabled, double[] CraterDiametersM, double[] CraterPerM2, double PitMaxDiameterM, double RimInner, double RimOuter, double RimWobble,
    double StretchMax, double ClusterShare, double FreshShare, double FreshMinDiameterM, double GapWidthM, int GapsMin, int GapsMax,
    double SandyMinDiameterM, double SandyShare, double SandyFloorRadii,
    double HaloRimPerM2, double HaloOuterRadii, double HaloRayShare, double HaloSkew, double HaloFallbackShare, double BoulderMaxShare,
    double BoulderMinM, double BoulderWalkM, double LoosePerM2, double LooseMaxM,
    double BlotchPerM2, TerrainRange BlotchRadiusM, TerrainRange BlotchBoulders,
    double OutcropPerM2, TerrainRange OutcropRadiusM, TerrainRange OutcropHeightM, double TalusPerM,
    double SandPerM2, TerrainRange SandLengthM, TerrainRange SandWidthM, double SandWavelengthM, double SandHeightM,
    double PolygonPerM2, TerrainRange PolygonRadiusM, TerrainRange PolygonCellM,
    double RimHeightRatio, double FreshRimHeightRatio, double PitDepthRatio,
    double StartClearM, double LanderClearM, double PieceMarginM, double CorridorHalfWidthM, double DepositClearM,
    (string Kind, double SizeM, double DistanceM)[] Showcase, double ShowcaseAvoidCos)
{
    /// Ice map (2026-12-10): the guaranteed small crater for the rich ice deposit (<c>terrain.ground.ice_crater</c>), or null.
    public IceCraterParams? IceCrater { get; init; }

    /// Terrain slice 3: rim crest to floor over diameter for fresh and old craters (0: the flat floors of slice 1), and how flat an old floor
    /// is (the bowl's power: 2 a parabola, higher a flatter floor with steeper walls).
    public double FreshDepthRatio { get; init; }
    public double OldDepthRatio { get; init; }
    public double OldFloorPower { get; init; } = 2;

    public static GroundParams FromData(DataSet s)
    {
        const string t = "terrain.ground.";
        TerrainRange R(string path, string unit) => TerrainRange.From(s, t + path, unit);
        double N(string path, string unit) => s.Number(t + path, unit);
        var show = s.Get(t + "showcase").Table();
        var kinds = s.Get(t + "showcase_kinds").Texts();
        if (kinds.Length != show.Length) throw new DataException($"{s.File}: terrain.ground.showcase_kinds must name one kind per showcase row.");
        var p = new GroundParams(
            s.Get(t + "enabled").Bool(), s.Get(t + "craters.diameters").Numbers("m"), s.Get(t + "craters.per_area").Numbers("1/m2"),
            N("craters.pit_max_diameter", "m"), N("craters.rim_inner", "1"), N("craters.rim_outer", "1"), N("craters.rim_wobble", "1"),
            N("craters.stretch_max", "1"), N("craters.cluster_share", "1"), N("craters.fresh_share", "1"), N("craters.fresh_min_diameter", "m"),
            N("craters.gap_width", "m"), s.Get(t + "craters.gaps_min").Int32(), s.Get(t + "craters.gaps_max").Int32(),
            N("craters.sandy_min_diameter", "m"), N("craters.sandy_share", "1"), N("craters.sandy_floor_radii", "1"),
            N("boulders.halo_rim_per_area", "1/m2"), N("boulders.halo_outer_radii", "1"), N("boulders.halo_ray_share", "1"), N("boulders.halo_skew", "1"),
            N("boulders.halo_fallback_share", "1"), N("boulders.max_share_of_crater", "1"),
            N("boulders.min_diameter", "m"), N("boulders.walk_block_diameter", "m"), N("boulders.loose_per_area", "1/m2"), N("boulders.loose_max_diameter", "m"),
            N("boulders.blotch_per_area", "1/m2"), R("boulders.blotch_radius", "m"), R("boulders.blotch_count", "1"),
            N("outcrops.per_area", "1/m2"), R("outcrops.radius", "m"), R("outcrops.height", "m"), N("outcrops.talus_per_m", "1"),
            N("sand.per_area", "1/m2"), R("sand.length", "m"), R("sand.width", "m"), N("sand.wavelength", "m"), N("sand.height", "m"),
            N("polygons.per_area", "1/m2"), R("polygons.radius", "m"), R("polygons.cell", "m"),
            N("craters.rim_height_ratio", "1"), N("craters.fresh_rim_height_ratio", "1"), N("craters.pit_depth_ratio", "1"),
            N("keep.start_clear", "m"), N("keep.lander_clear", "m"), N("keep.piece_margin", "m"), N("keep.corridor_half_width", "m"), N("keep.deposit_clear", "m"),
            show.Select((row, i) => (kinds[i], row[0], row[1])).ToArray(), N("showcase_avoid_cos", "1"))
        {
            IceCrater = s.Has(t + "ice_crater.diameter_min") ? new IceCraterParams(N("ice_crater.diameter_min", "m"), N("ice_crater.diameter_max", "m"),
                N("ice_crater.distance_min", "m"), N("ice_crater.distance_max", "m"))
            { RampWidthM = s.Has(t + "ice_crater.ramp_width") ? N("ice_crater.ramp_width", "m") : 0, RampFrom = s.Has(t + "ice_crater.ramp_from") ? N("ice_crater.ramp_from", "1") : 0 } : null,
            FreshDepthRatio = s.Has(t + "craters.fresh_depth_ratio") ? N("craters.fresh_depth_ratio", "1") : 0,
            OldDepthRatio = s.Has(t + "craters.old_depth_ratio") ? N("craters.old_depth_ratio", "1") : 0,
            OldFloorPower = s.Has(t + "craters.old_floor_power") ? N("craters.old_floor_power", "1") : 2,
        };
        if (p.CraterDiametersM.Length < 2 || p.CraterDiametersM.Length != p.CraterPerM2.Length)
            throw new DataException($"{s.File}: terrain.ground.craters.diameters and per_area must be two or more matching entries.");
        for (int i = 1; i < p.CraterDiametersM.Length; i++)
            if (!(p.CraterDiametersM[i] > p.CraterDiametersM[i - 1]) || p.CraterPerM2[i] > p.CraterPerM2[i - 1])
                throw new DataException($"{s.File}: terrain.ground.craters: diameters must rise and the cumulative counts must not.");
        if (!(p.RimInner > 0 && p.RimInner < 1 && p.RimOuter > 1)) throw new DataException($"{s.File}: terrain.ground.craters: rim_inner must be in (0, 1) and rim_outer above 1.");
        if (p.GapsMin < 1 || p.GapsMax < p.GapsMin) throw new DataException($"{s.File}: terrain.ground.craters: every rim needs a gap (gaps_min >= 1).");
        return p;
    }

    public static GroundParams Off => new(false, [1, 2], [0, 0], 0, 0.5, 1.1, 0, 0, 0, 0, 0, 1, 1, 1, 0, 0, 0,
        0, 1, 0, 0, 0, 0, 1, 1, 0, 1, 0, new(1, 1), new(1, 1), 0, new(1, 1), new(1, 1), 0, 0, new(1, 1), new(1, 1), 1, 0, 0, new(1, 1), new(1, 1),
        0, 0, 0, 0, 0, 0, 0, 0, [], 0);
}

/// The guaranteed small crater of the ice map: its diameter and its distance from the base hub, each a range.
public sealed record IceCraterParams(double DiameterMinM, double DiameterMaxM, double DistanceMinM, double DistanceMaxM)
{
    /// How wide the slumped ramps through its rim are (m), and from what share of the radius they climb at one even slope (0: the plain gaps
    /// every crater has, too narrow and steep for a rover with a trailer).
    public double RampWidthM { get; init; }
    public double RampFrom { get; init; }
}

/// A crater on the flat (slice 1): an oval rim band that blocks building and walking, with gaps a rover can pass, and a floor
/// that is open ground (a pit, under <see cref="GroundParams.PitMaxDiameterM"/>, is blocked whole).
public sealed record GroundCrater(double X, double Y, double DiameterM, bool Fresh, bool Pit, double AxisX, double AxisY, double Stretch,
    (double X, double Y)[] Gaps, double GapCos, ulong Noise, bool Sandy, double TintSign)
{
    public double RadiusM => DiameterM / 2;
    /// Its gaps are slumped ramps that climb from this share of the radius to the crest at one even slope (0: plain gaps).
    public double RampFrom { get; init; }
}

public sealed record GroundBoulder(double X, double Y, double DiameterM);

/// A rock knob or mesa: a lobed outline, a flat-ish top <see cref="HeightM"/> up, blocked whole.
public sealed record GroundOutcrop(double X, double Y, double RadiusM, double HeightM, ulong Noise);

/// A patch of bright wind ripples (TARs): crests across the wind, an oval elongated along the crests.
public sealed record GroundSand(double X, double Y, double HalfLengthM, double HalfWidthM, double CrestX, double CrestY, ulong Noise);

/// A faint ring of an old crater that is almost gone; its boulders are what's left of it.
public sealed record GroundGhost(double X, double Y, double RadiusM);

/// The ground's obstacles (terrain slice 1, after HiRISE ESP_060706_2195, ESP_060707_2160, ESP_070377_2050, PSP_010624_2045): craters from a
/// cumulative size table, boulder halos round the fresh ones, boulder blotches on ghost rings, loose boulders, rock outcrops, ripple patches and
/// polygon patches. Drawn from the seed only (plus the keep-clear list), so a save holds the seed, never the cells.
public sealed class Ground
{
    private const double BucketM = 50;
    private readonly int _bx, _by;
    private readonly int[][] _cBuckets, _oBuckets, _sBuckets, _gBuckets;

    public GroundParams Params { get; }
    public WorldParams World { get; }
    public double WindX { get; }
    public double WindY { get; }
    public IReadOnlyList<GroundCrater> Craters { get; }
    public IReadOnlyList<GroundBoulder> Boulders { get; }
    public IReadOnlyList<GroundOutcrop> Outcrops { get; }
    public IReadOnlyList<GroundSand> Sand { get; }
    public IReadOnlyList<GroundGhost> Ghosts { get; }
    public IReadOnlyList<PatternedGround> Polygons { get; }

    /// Ice map (2026-12-10): the small crater 1 to 1.5 km out whose floor holds the map's one rich ice deposit (terrain slice 4's first
    /// guaranteed crater), or null when the data asks for none or no spot was free.
    public GroundCrater? IceCrater { get; }

    public Ground(WorldParams world, GroundParams p, ulong seed, IReadOnlyList<GroundKeep> keep, (double X, double Y)? anchor, (double X, double Y)? avoidToward,
        double windX, double windY, Func<double, double, double, bool> busy, IReadOnlyList<GroundKeep>? pieces = null)
    {
        (World, Params) = (world, p);
        double wl = Math.Sqrt(windX * windX + windY * windY);
        (WindX, WindY) = (windX / wl, windY / wl);
        var craters = new List<GroundCrater>();
        var boulders = new List<GroundBoulder>();
        var outcrops = new List<GroundOutcrop>();
        var sand = new List<GroundSand>();
        var ghosts = new List<GroundGhost>();
        var polygons = new List<PatternedGround>();
        if (p.Enabled)
        {
            var rng = new SplitMix64(seed);
            // 0.1: nothing on the flat build zone round the sites (WorldParams' zone), as nothing on the keep list
            bool Kept(double x, double y, double r) => (world.ZoneWidthM > 0 && world.DistanceToZone(x, y) < r) || keep.Any(k => k.Distance(x, y) < r);
            bool Free(double x, double y, double r) => x - r > 0 && y - r > 0 && x + r < world.WidthM && y + r < world.DepthM && !Kept(x, y, r) && !busy(x, y, r);

            // the showcase near the start, so the player sees the land at once: each at its distance from the base, on a bearing away from the lander
            if (anchor is var (ax, ay))
                foreach (var (kind, size, dist) in p.Showcase)
                    for (int tries = 0; tries < 40; tries++)
                    {
                        var (ux, uy) = Direction(rng);
                        if (avoidToward is var (tx, ty))
                        {
                            double lx = tx - ax, ly = ty - ay, ll = Math.Sqrt(lx * lx + ly * ly);
                            if (ll > 0 && (ux * lx + uy * ly) / ll > p.ShowcaseAvoidCos) continue;
                        }
                        double x = ax + ux * dist, y = ay + uy * dist;
                        double extent = kind switch { "crater_fresh" => size / 2 * p.HaloOuterRadii, "crater_sandy" or "crater" => size / 2 * p.RimOuter, _ => size };
                        if (!Free(x, y, extent) || craters.Any(c => Near(c.X, c.Y, x, y, c.RadiusM * p.RimOuter * 1.6 + extent))
                            || outcrops.Any(o => Near(o.X, o.Y, x, y, o.RadiusM * 1.6 + extent)) || ghosts.Any(g => Near(g.X, g.Y, x, y, g.RadiusM * 1.3 + extent))
                            || sand.Any(s => Near(s.X, s.Y, x, y, s.HalfLengthM + extent))) continue;
                        switch (kind)
                        {
                            case "crater_fresh": craters.Add(NewCrater(rng, x, y, size, fresh: true, sandy: false)); break;
                            case "crater_sandy": craters.Add(NewCrater(rng, x, y, size, fresh: false, sandy: true)); break;
                            case "crater": craters.Add(NewCrater(rng, x, y, size, fresh: false, sandy: false)); break;
                            case "outcrop": outcrops.Add(new GroundOutcrop(x, y, size, Draw(rng, p.OutcropHeightM), rng.NextU64())); break;
                            case "blotch": ghosts.Add(new GroundGhost(x, y, size)); break;
                            case "sand": sand.Add(NewSand(rng, x, y, size)); break;
                            default: throw new DataException($"terrain.ground.showcase: no feature kind '{kind}'.");
                        }
                        break;
                    }

            // ice map: the guaranteed small crater for the rich ice deposit, from its own stream (the other draws are as before), placed first so the
            // random craters keep clear of it; on a bearing away from the lander like the showcase
            if (anchor is var (iax, iay) && p.IceCrater is { } ic)
            {
                var irng = new SplitMix64(seed ^ 0x1CE_C4A7E4UL);
                for (int tries = 0; tries < 60 && IceCrater == null; tries++)
                {
                    var (ux, uy) = Direction(irng);
                    double d = irng.Uniform(ic.DiameterMinM, ic.DiameterMaxM), dist = irng.Uniform(ic.DistanceMinM, ic.DistanceMaxM);
                    if (avoidToward is var (tx, ty))
                    {
                        double lx = tx - iax, ly = ty - iay, ll = Math.Sqrt(lx * lx + ly * ly);
                        if (ll > 0 && (ux * lx + uy * ly) / ll > p.ShowcaseAvoidCos) continue;
                    }
                    double x = iax + ux * dist, y = iay + uy * dist, extent = d / 2 * p.RimOuter * (1 + p.StretchMax) + 10;
                    if (!Free(x, y, extent) || craters.Any(c => Near(c.X, c.Y, x, y, c.RadiusM * p.RimOuter * 1.6 + extent))
                        || outcrops.Any(o => Near(o.X, o.Y, x, y, o.RadiusM * 1.6 + extent))) continue;
                    IceCrater = NewCrater(irng, x, y, d, fresh: false, sandy: false);
                    if (ic.RampWidthM > 0) IceCrater = IceCrater with { GapCos = GapCosOf(ic.RampWidthM, d), RampFrom = ic.RampFrom };
                    craters.Add(IceCrater);
                }
            }

            // craters: the cumulative count per area at each tabled diameter, a diameter inverted within its bin (uniform in 1/D, division only)
            double area = world.WidthM * world.DepthM;
            var ds = p.CraterDiametersM;
            var ns = p.CraterPerM2;
            int total = (int)Math.Round(ns[0] * area);
            for (int i = 0; i < total; i++)
            {
                double c = rng.Uniform(0, 1) * ns[0];
                int b = 0;
                while (b + 2 < ds.Length && ns[b + 1] >= c) b++;
                double t = ns[b] == ns[b + 1] ? 0 : (ns[b] - c) / (ns[b] - ns[b + 1]);
                double d = 1 / (1 / ds[b] + Math.Clamp(t, 0, 1) * (1 / ds[b + 1] - 1 / ds[b]));
                double x, y;
                if (craters.Count > 0 && rng.Uniform(0, 1) < p.ClusterShare)
                {
                    // secondaries come in pairs and chains: a little way off an earlier crater
                    var parent = craters[(int)Math.Min(craters.Count - 1, Math.Floor(rng.Uniform(0, craters.Count)))];
                    var (ux, uy) = Direction(rng);
                    double off = (parent.RadiusM + d / 2) * p.RimOuter * rng.Uniform(1.25, 3.5);
                    (x, y) = (parent.X + ux * off, parent.Y + uy * off);
                }
                else (x, y) = (rng.Uniform(0, world.WidthM), rng.Uniform(0, world.DepthM));
                bool fresh = d >= p.FreshMinDiameterM && rng.Uniform(0, 1) < p.FreshShare;
                bool sandy = !fresh && d >= p.SandyMinDiameterM && rng.Uniform(0, 1) < p.SandyShare;
                var crater = NewCrater(rng, x, y, d, fresh, sandy);
                double reach = d / 2 * (fresh ? p.HaloOuterRadii : p.RimOuter);
                if (!Free(x, y, reach)) continue;
                if (craters.Any(o => Near(o.X, o.Y, x, y, (o.RadiusM + d / 2) * p.RimOuter * 1.05))) continue;   // rims don't cross: each keeps its own gaps
                if (outcrops.Any(o => Near(o.X, o.Y, x, y, o.RadiusM * 1.5 + reach))) continue;
                craters.Add(crater);
            }

            // outcrops, ghost rings and ripple patches, each by its count per area, kept off the craters' rims
            int Count(double perM2) => (int)Math.Floor(perM2 * area + rng.Uniform(0, 1));
            for (int i = Count(p.OutcropPerM2); i > 0; i--)
            {
                double r = Draw(rng, p.OutcropRadiusM), x = rng.Uniform(0, world.WidthM), y = rng.Uniform(0, world.DepthM);
                if (!Free(x, y, r * 1.5) || craters.Any(c => Near(c.X, c.Y, x, y, c.RadiusM * p.RimOuter + r * 1.5))) continue;
                outcrops.Add(new GroundOutcrop(x, y, r, Draw(rng, p.OutcropHeightM), rng.NextU64()));
            }
            for (int i = Count(p.BlotchPerM2); i > 0; i--)
            {
                double r = Draw(rng, p.BlotchRadiusM), x = rng.Uniform(0, world.WidthM), y = rng.Uniform(0, world.DepthM);
                if (!Free(x, y, r * 1.3) || craters.Any(c => Near(c.X, c.Y, x, y, c.RadiusM * p.RimOuter + r * 1.3))) continue;
                ghosts.Add(new GroundGhost(x, y, r));
            }
            for (int i = Count(p.SandPerM2); i > 0; i--)
            {
                double len = Draw(rng, p.SandLengthM), x = rng.Uniform(0, world.WidthM), y = rng.Uniform(0, world.DepthM);
                if (!Free(x, y, len / 2) || craters.Any(c => Near(c.X, c.Y, x, y, c.RadiusM * p.RimOuter + len / 2))
                    || outcrops.Any(o => Near(o.X, o.Y, x, y, o.RadiusM * 1.3 + len / 2))) continue;
                sand.Add(NewSand(rng, x, y, len));
            }
            for (int i = Count(p.PolygonPerM2); i > 0; i--)
            {
                double r = Draw(rng, p.PolygonRadiusM), x = rng.Uniform(0, world.WidthM), y = rng.Uniform(0, world.DepthM);
                if (busy(x, y, r)) continue;
                polygons.Add(new PatternedGround(x, y, r, Draw(rng, p.PolygonCellM)));
            }

            // boulders: halos round the fresh craters, talus round the outcrops, blotches on the ghost rings, a light scatter everywhere
            void Boulder(double x, double y, double d)
            {
                if (x < 0 || y < 0 || x >= world.WidthM || y >= world.DepthM || Kept(x, y, d / 2)) return;
                boulders.Add(new GroundBoulder(x, y, d));
            }
            double Size(double max) { double u = rng.Uniform(0, 1); return p.BoulderMinM + (Math.Max(max, p.BoulderMinM) - p.BoulderMinM) * u * u * u; }
            foreach (var c in craters.Where(c => c.Fresh))
            {
                // density falls as r^-3 from the rim (ejecta thickness), so the radius is drawn from a 1/r^2 law, inverted with divisions
                double r0 = 1, r1 = p.HaloOuterRadii;
                int n = (int)Math.Round(p.HaloRimPerM2 * Math.PI * c.RadiusM * c.RadiusM * 2 * (1 - 1 / r1));
                int rays = 6 + (int)Math.Floor(rng.Uniform(0, 7));
                var rayDirs = Enumerable.Range(0, rays).Select(_ => Direction(rng)).ToArray();
                var (sx, sy) = Direction(rng);
                for (int k = 0; k < n; k++)
                {
                    double u = rng.Uniform(0, 1);
                    double rho = 1 / (1 / r0 - u * (1 / r0 - 1 / r1));
                    if (rng.Uniform(0, 1) < p.HaloFallbackShare) rho = rng.Uniform(0.25, p.RimInner);   // some fell back in
                    double ux, uy;
                    if (rng.Uniform(0, 1) < p.HaloRayShare)
                    {
                        var ray = rayDirs[(int)Math.Min(rays - 1, Math.Floor(rng.Uniform(0, rays)))];
                        double j = rng.Uniform(-0.12, 0.12);
                        (ux, uy) = (ray.X - ray.Y * j, ray.Y + ray.X * j);
                        double l = Math.Sqrt(ux * ux + uy * uy);
                        (ux, uy) = (ux / l, uy / l);
                    }
                    else (ux, uy) = Direction(rng);
                    if (rng.Uniform(0, 1) * (1 + p.HaloSkew) > 1 + p.HaloSkew * (ux * sx + uy * sy)) continue;   // an oblique impact throws more one way
                    double rr = rho * c.RadiusM * RimScale(c, ux, uy);
                    Boulder(c.X + ux * rr, c.Y + uy * rr, Size(p.BoulderMaxShare * c.DiameterM / Math.Max(1, rho)));
                }
            }
            foreach (var o in outcrops)
            {
                int n = (int)Math.Round(p.TalusPerM * 2 * Math.PI * o.RadiusM);
                for (int k = 0; k < n; k++)
                {
                    var (ux, uy) = Direction(rng);
                    double rr = OutcropRadius(o, ux, uy) * rng.Uniform(0.92, 1.35);
                    Boulder(o.X + ux * rr, o.Y + uy * rr, Size(Math.Min(4, o.HeightM)));
                }
            }
            foreach (var g in ghosts)
            {
                int n = (int)Math.Round(Draw(rng, p.BlotchBoulders));
                var (sx, sy) = Direction(rng);
                for (int k = 0; k < n; k++)
                {
                    var (ux, uy) = Direction(rng);
                    if (rng.Uniform(0, 1) > 0.45 + 0.55 * (ux * sx + uy * sy)) continue;   // the blotch keeps to one side of the ring
                    double rr = g.RadiusM * rng.Uniform(0.75, 1.25);
                    Boulder(g.X + ux * rr, g.Y + uy * rr, Size(p.LooseMaxM));
                }
            }
            for (int i = Count(p.LoosePerM2); i > 0; i--)
            {
                double x = rng.Uniform(0, world.WidthM), y = rng.Uniform(0, world.DepthM);
                if (busy(x, y, 2)) continue;
                Boulder(x, y, Size(p.LooseMaxM));
            }
        }
        // the map's pieces take their ground after the draw: what stands under one goes, nothing else moves
        if (pieces is { Count: > 0 })
        {
            bool Under(double x, double y, double r) => pieces.Any(k => k.Distance(x, y) < r);
            craters.RemoveAll(c => Under(c.X, c.Y, CraterExtent(c)));
            if (IceCrater != null && !craters.Contains(IceCrater)) IceCrater = null;
            outcrops.RemoveAll(o => Under(o.X, o.Y, o.RadiusM * 1.45));
            sand.RemoveAll(s => Under(s.X, s.Y, s.HalfLengthM * 1.3));
            boulders.RemoveAll(b => Under(b.X, b.Y, b.DiameterM / 2));
        }
        Craters = craters;
        Boulders = boulders;
        Outcrops = outcrops;
        Sand = sand;
        Ghosts = ghosts;
        Polygons = polygons;

        _bx = (int)Math.Ceiling(world.WidthM / BucketM);
        _by = (int)Math.Ceiling(world.DepthM / BucketM);
        _cBuckets = Buckets(craters.Select(c => (c.X, c.Y, c.RadiusM * (c.Fresh ? 2.3 : p.RimOuter) * c.Stretch * (1 + p.RimWobble))));
        _oBuckets = Buckets(outcrops.Select(o => (o.X, o.Y, o.RadiusM * 1.5)));
        _sBuckets = Buckets(sand.Select(s => (s.X, s.Y, s.HalfLengthM * 1.2)));
        _gBuckets = Buckets(ghosts.Select(g => (g.X, g.Y, g.RadiusM * 1.3)).Concat(polygons.Select(g => (g.X, g.Y, g.RadiusM))));
    }

    private double CraterExtent(GroundCrater c) => c.RadiusM * Params.RimOuter * c.Stretch * (1 + Params.RimWobble);

    /// True when a keep-clear capsule would take an obstacle off (a crater, outcrop or ripple patch; boulders go one by one): the dev colony
    /// skips such a spot, so the colony's rows break round the land.
    public bool Conflicts(GroundKeep k) =>
        Craters.Any(c => k.Distance(c.X, c.Y) < CraterExtent(c)) || Outcrops.Any(o => k.Distance(o.X, o.Y) < o.RadiusM * 1.45)
        || Sand.Any(s => k.Distance(s.X, s.Y) < s.HalfLengthM * 1.3);

    private static bool Near(double ax, double ay, double bx, double by, double r) => (ax - bx) * (ax - bx) + (ay - by) * (ay - by) < r * r;

    private GroundCrater NewCrater(SplitMix64 rng, double x, double y, double d, bool fresh, bool sandy)
    {
        var p = Params;
        var (ax, ay) = Direction(rng);
        double stretch = 1 + rng.Uniform(0, p.StretchMax);
        bool pit = d < p.PitMaxDiameterM;
        int gaps = fresh ? p.GapsMin : p.GapsMin + (int)Math.Floor(rng.Uniform(0, p.GapsMax - p.GapsMin + 1));
        var gapDirs = Enumerable.Range(0, gaps).Select(_ => Direction(rng)).ToArray();
        // half the gap's angle from its width at the rim's middle radius; cos by its series (no trig in the generator)
        double cos = GapCosOf(p.GapWidthM, d);
        return new GroundCrater(x, y, d, fresh, pit, ax, ay, stretch, gapDirs, cos, rng.NextU64(), sandy, rng.Uniform(0, 1) < 0.5 ? -1 : 1);
    }

    /// The cosine of half a gap's angle, for a gap this wide at the rim's middle radius (by its series: no trig in the generator).
    private double GapCosOf(double widthM, double d)
    {
        double half = widthM / 2 / (d / 2 * (Params.RimInner + Params.RimOuter) / 2);
        double h2 = half * half;
        return half >= Math.PI ? -1 : 1 - h2 / 2 + h2 * h2 / 24 - h2 * h2 * h2 / 720;
    }

    private GroundSand NewSand(SplitMix64 rng, double x, double y, double length)
    {
        double width = Math.Min(Draw(rng, Params.SandWidthM), length * 0.7);
        // the patch runs along the crests, across the wind, with some swing
        double j = rng.Uniform(-0.35, 0.35);
        double cx = -WindY + WindX * j, cy = WindX + WindY * j, l = Math.Sqrt(cx * cx + cy * cy);
        return new GroundSand(x, y, length / 2, width / 2, cx / l, cy / l, rng.NextU64());
    }

    private int[][] Buckets(IEnumerable<(double X, double Y, double R)> items)
    {
        var lists = new List<int>[_bx * _by];
        int i = 0;
        foreach (var (x, y, r) in items)
        {
            for (int by = BY(y - r); by <= BY(y + r); by++)
                for (int bx = BX(x - r); bx <= BX(x + r); bx++)
                    (lists[by * _bx + bx] ??= []).Add(i);
            i++;
        }
        return lists.Select(l => l?.ToArray() ?? []).ToArray();
    }

    private int BX(double x) => Math.Clamp((int)Math.Floor(x / BucketM), 0, _bx - 1);
    private int BY(double y) => Math.Clamp((int)Math.Floor(y / BucketM), 0, _by - 1);

    // ---- shapes ---------------------------------------------------------------------------------------------------

    /// The rim's radius along a direction, as a share of the crater's radius: its oval and its wobble.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    private double RimScale(GroundCrater c, double ux, double uy)
    {
        double along = ux * c.AxisX + uy * c.AxisY, across = -ux * c.AxisY + uy * c.AxisX;
        double oval = 1 / Math.Sqrt(along * along / (c.Stretch * c.Stretch) + across * across);
        return oval * (1 + Params.RimWobble * Terrain.ValueNoise(c.Noise, 2.2 * ux + 7, 2.2 * uy + 7));
    }

    /// Distance from a crater's centre over its rim radius there (1 on the rim's crest line), and the unit direction.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    private double Rho(GroundCrater c, double x, double y, out double ux, out double uy)
    {
        double dx = x - c.X, dy = y - c.Y, r = Math.Sqrt(dx * dx + dy * dy);
        if (r < 1e-9) { (ux, uy) = (1, 0); return 0; }
        (ux, uy) = (dx / r, dy / r);
        return r / (c.RadiusM * RimScale(c, ux, uy));
    }

    private bool InGap(GroundCrater c, double ux, double uy)
    {
        foreach (var g in c.Gaps) if (ux * g.X + uy * g.Y > c.GapCos) return true;
        return false;
    }

    private static double OutcropRadius(GroundOutcrop o, double ux, double uy) =>
        o.RadiusM * (1 + 0.32 * Terrain.ValueNoise(o.Noise, 1.7 * ux + 3, 1.7 * uy + 3) + 0.12 * Terrain.ValueNoise(o.Noise ^ 0x55, 4.5 * ux + 9, 4.5 * uy + 9));

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    private static double OutcropRho(GroundOutcrop o, double x, double y)
    {
        double dx = x - o.X, dy = y - o.Y, r = Math.Sqrt(dx * dx + dy * dy);
        return r < 1e-9 ? 0 : r / OutcropRadius(o, dx / r, dy / r);
    }

    /// A ripple patch's oval (under 1 inside), with a ragged edge.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    private static double SandRho(GroundSand s, double x, double y)
    {
        double dx = x - s.X, dy = y - s.Y;
        double a = (dx * s.CrestX + dy * s.CrestY) / s.HalfLengthM, b = (-dx * s.CrestY + dy * s.CrestX) / s.HalfWidthM;
        return Math.Sqrt(a * a + b * b) * (1 + 0.25 * Terrain.ValueNoise(s.Noise, x / 25, y / 25));
    }

    // ---- what is where ------------------------------------------------------------------------------------------

    public GroundKind KindAt(double x, double y)
    {
        var k = GroundKind.Open;
        int b = BY(y) * _bx + BX(x);
        foreach (int i in _oBuckets[b]) if (OutcropRho(Outcrops[i], x, y) < 1) return GroundKind.Outcrop;
        foreach (int i in _cBuckets[b])
        {
            var c = Craters[i];
            double rho = Rho(c, x, y, out double ux, out double uy);
            if (c.Pit) { if (rho < Params.RimOuter) return GroundKind.Pit; continue; }
            if (rho >= Params.RimInner && rho < Params.RimOuter && !InGap(c, ux, uy)) k = GroundKind.Rim;
            else if (c.Sandy && rho < Params.SandyFloorRadii && k < GroundKind.Sand) k = GroundKind.Sand;
        }
        if (k == GroundKind.Open) foreach (int i in _sBuckets[b]) if (SandRho(Sand[i], x, y) < 1) return GroundKind.Sand;
        return k;
    }

    /// Marks every cell of a grid (world metres from the map's corner, <paramref name="cellM"/> a side) with the highest kind on it: the
    /// areas by their cell centre, each boulder on every cell it reaches. Done once per sim; nothing per tick reads the features.
    public byte[] Rasterize(int w, int d, double cellM)
    {
        var cells = new byte[w * d];
        void Mark(int cx, int cy, GroundKind k)
        {
            if (cx < 0 || cy < 0 || cx >= w || cy >= d) return;
            ref byte at = ref cells[cx + cy * w];
            if ((byte)k > at) at = (byte)k;
        }
        void Area(double x, double y, double r)
        {
            int x0 = Math.Max(0, (int)Math.Floor((x - r) / cellM)), x1 = Math.Min(w - 1, (int)Math.Floor((x + r) / cellM));
            int y0 = Math.Max(0, (int)Math.Floor((y - r) / cellM)), y1 = Math.Min(d - 1, (int)Math.Floor((y + r) / cellM));
            for (int cy = y0; cy <= y1; cy++)
                for (int cx = x0; cx <= x1; cx++)
                {
                    var k = KindAt((cx + 0.5) * cellM, (cy + 0.5) * cellM);
                    if (k != GroundKind.Open) Mark(cx, cy, k);
                }
        }
        foreach (var c in Craters) Area(c.X, c.Y, CraterExtent(c));
        foreach (var o in Outcrops) Area(o.X, o.Y, o.RadiusM * 1.45);
        foreach (var s in Sand) Area(s.X, s.Y, s.HalfLengthM * 1.3);
        foreach (var b in Boulders)
        {
            var k = b.DiameterM >= Params.BoulderWalkM ? GroundKind.Boulder : GroundKind.Rock;
            double r = b.DiameterM / 2;
            int x0 = (int)Math.Floor((b.X - r) / cellM), x1 = (int)Math.Floor((b.X + r) / cellM);
            int y0 = (int)Math.Floor((b.Y - r) / cellM), y1 = (int)Math.Floor((b.Y + r) / cellM);
            for (int cy = y0; cy <= y1; cy++) for (int cx = x0; cx <= x1; cx++) Mark(cx, cy, k);
        }
        return cells;
    }

    /// The height the features add for the view (m): raised rims, bowls of pits, outcrops and ripple crests. Only on ground nobody builds on,
    /// so the buildable ground stays flat (slice 1).
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    public double HeightAt(double x, double y)
    {
        var p = Params;
        double h = 0;
        int b = BY(y) * _bx + BX(x);
        foreach (int i in _oBuckets[b])
        {
            var o = Outcrops[i];
            double rho = OutcropRho(o, x, y);
            if (rho >= 1.05) continue;
            double t = Math.Clamp((1.05 - rho) / 0.35, 0, 1);
            double top = t * t * (3 - 2 * t) * (0.85 + 0.15 * Terrain.ValueNoise(o.Noise ^ 0xAA, x / 6, y / 6));
            h = Math.Max(h, o.HeightM * top);
        }
        foreach (int i in _cBuckets[b])
        {
            var c = Craters[i];
            double rho = Rho(c, x, y, out double ux, out double uy);
            if (c.Pit)
            {
                if (rho >= p.RimOuter) continue;
                double depth = p.PitDepthRatio * c.DiameterM, rim = p.RimHeightRatio * c.DiameterM;
                h += rho < 0.9 ? rim - (depth + rim) * (1 - rho * rho / 0.81) : rim * (p.RimOuter - rho) / (p.RimOuter - 0.9);
                continue;
            }
            if (c.Sandy && rho < p.SandyFloorRadii) h += RippleAt(x, y, c.Noise, 1 - Smooth(p.SandyFloorRadii * 0.7, p.SandyFloorRadii, rho));
            if (rho >= p.RimOuter) continue;
            double crest = 0.96, top = (c.Fresh ? p.FreshRimHeightRatio : p.RimHeightRatio) * c.DiameterM;
            double gap = 1.0, ramp = 0;
            foreach (var g in c.Gaps)
            {
                double cos = ux * g.X + uy * g.Y;
                if (c.RampFrom > 0)
                {
                    // a slumped ramp: full inside the gap, its sides falling away to the wall over as much again
                    double w = Smooth(1 - 4 * (1 - c.GapCos), c.GapCos, cos);
                    ramp = Math.Max(ramp, w); gap = Math.Min(gap, 1 - 0.75 * w);
                }
                else if (cos > c.GapCos - 0.02) gap = Math.Min(gap, 0.25);
            }
            double depthRatio = c.Fresh ? p.FreshDepthRatio : p.OldDepthRatio;
            if (depthRatio > 0 && rho < crest)
            {
                // terrain slice 3: a real bowl, the floor (depth ratio x D below the crest) rising to the crest; an old crater's floor is flatter
                // (filled in) and its walls steeper near the top; the rim's gaps are ramps down into the bowl
                double floor = Math.Max(0, depthRatio * c.DiameterM - top), u = rho / crest, u2 = u * u;
                double shape = c.Fresh ? u2 : Math.Pow(u2, p.OldFloorPower / 2);
                if (ramp > 0) shape += (Math.Max(0, (u - c.RampFrom) / (1 - c.RampFrom)) - shape) * ramp;   // one even slope from the floor to the crest
                h += -floor + (top * gap + floor) * shape;
                continue;
            }
            if (rho <= p.RimInner) continue;
            double s = rho < crest ? (rho - p.RimInner) / (crest - p.RimInner) : (p.RimOuter - rho) / (p.RimOuter - crest);
            h += top * gap * s * s * (3 - 2 * s);
        }
        foreach (int i in _sBuckets[b])
        {
            var s = Sand[i];
            double rho = SandRho(s, x, y);
            if (rho >= 1) continue;
            h += RippleAt(x, y, s.Noise, 1 - rho * rho);
        }
        return h;
    }

    /// Wind ripples: crests across the wind, a wavelength apart, wandering a little; <paramref name="env"/> fades them at the patch's edge.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    private double RippleAt(double x, double y, ulong noise, double env)
    {
        double ph = (x * WindX + y * WindY) / Params.SandWavelengthM + 0.35 * Terrain.ValueNoise(noise, x / 40, y / 40);
        double f = ph - Math.Floor(ph);
        double tri = f < 0.7 ? f / 0.7 : (1 - f) / 0.3;   // a long windward side, a short lee face
        return Params.SandHeightM * env * tri * tri * (3 - 2 * tri);
    }

    /// Weights for the ground's colour: floor (darker), rim (lighter), ejecta (+ brighter, - darker), rock, sand ripples, and polygon cracks.
    public (double Floor, double Rim, double Ejecta, double Rock, double Sand, double Polygon, double PolygonCellM) SurfaceAt(double x, double y)
    {
        var p = Params;
        double floor = 0, rim = 0, ejecta = 0, rock = 0, sandW = 0, poly = 0, cell = 0;
        int b = BY(y) * _bx + BX(x);
        foreach (int i in _cBuckets[b])
        {
            var c = Craters[i];
            double rho = Rho(c, x, y, out double ux, out double uy);
            double w = c.Fresh ? 1.0 : 0.55;
            if (rho < p.RimInner) floor = Math.Max(floor, w * (c.Pit ? 1 : 0.8) * Smooth(p.RimInner, p.RimInner * 0.6, rho));
            // the rim band is no-build ground, so it reads from the colony zoom: an old rim is soft but still lighter than the plain
            double rw = c.Fresh ? 1.0 : 0.85;
            rim = Math.Max(rim, rw * (InGap(c, ux, uy) ? 0.35 : 1) * (1 - Smooth(0, 0.2, Math.Abs(rho - 0.94))));
            if (c.Fresh && rho > 1) ejecta = c.TintSign * Math.Max(Math.Abs(ejecta), (1 - Smooth(1, 2.2, rho)) * 0.8);
            if (c.Sandy && rho < p.SandyFloorRadii) sandW = Math.Max(sandW, 1 - Smooth(p.SandyFloorRadii * 0.7, p.SandyFloorRadii, rho));
        }
        foreach (int i in _oBuckets[b])
        {
            double rho = OutcropRho(Outcrops[i], x, y);
            rock = Math.Max(rock, 1 - Smooth(0.85, 1.25, rho));
        }
        foreach (int i in _sBuckets[b]) sandW = Math.Max(sandW, 1 - Smooth(0.75, 1.05, SandRho(Sand[i], x, y)));
        foreach (int i in _gBuckets[b])
        {
            if (i < Ghosts.Count)
            {
                var g = Ghosts[i];
                double dx = x - g.X, dy = y - g.Y, rho = Math.Sqrt(dx * dx + dy * dy) / g.RadiusM;
                rim = Math.Max(rim, 0.3 * (1 - Smooth(0, 0.18, Math.Abs(rho - 1))));
            }
            else
            {
                var g = Polygons[i - Ghosts.Count];
                double dx = x - g.X, dy = y - g.Y, d2 = dx * dx + dy * dy;
                if (d2 >= g.RadiusM * g.RadiusM) continue;
                double w = 1 - Smooth(0.7, 1, Math.Sqrt(d2) / g.RadiusM);
                if (w > poly) (poly, cell) = (w, g.CellM);
            }
        }
        return (floor, rim, ejecta, rock, sandW, poly, cell);
    }

    private static double Smooth(double a, double b, double v)
    {
        double t = Math.Clamp((v - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }

    private static double Draw(SplitMix64 rng, TerrainRange r) => rng.Uniform(r.Min, r.Max);

    private static (double X, double Y) Direction(SplitMix64 rng)
    {
        while (true)
        {
            double x = rng.Uniform(-1, 1), y = rng.Uniform(-1, 1), n2 = x * x + y * y;
            if (n2 > 0.01 && n2 <= 1) { double n = Math.Sqrt(n2); return (x / n, y / n); }
        }
    }

    public static string Reason(GroundKind k) => k switch
    {
        GroundKind.Sand => "on loose sand ripples",
        GroundKind.Rock or GroundKind.Boulder => "on a boulder",
        GroundKind.Rim => "on a crater rim",
        GroundKind.Pit => "in a small crater",
        GroundKind.Outcrop => "on a rock outcrop",
        _ => "on open ground",
    };
}

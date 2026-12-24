using MarsColony.Data;
using static MarsColony.World.Terrain;

namespace MarsColony.World;

/// <summary>The land round a new colony (data/world.json <c>start</c>): how much gentler it lies there, how ragged that is, and the rocks on it.</summary>
public sealed record StartParams(
    double GentleShare, double GentleFadeM, double WobbleM, double WobbleWavelengthM,
    double RocksPerM2, double RockMaxM, double BigShare, TerrainRange BigM,
    double OutcropsPerM2, TerrainRange OutcropRadiusM, TerrainRange OutcropHeightM, double TalusPerM,
    double RockClearM, double BigClearM, double OutcropClearM)
{
    public static StartParams From(DataSet d)
    {
        double N(string key, string unit) => d.Number("start." + key, unit);
        TerrainRange R(string key, string unit) => TerrainRange.From(d, "start." + key, unit);
        return new StartParams(N("gentle_share", "1"), N("gentle_fade", "m"), N("wobble", "m"), N("wobble_wavelength", "m"),
            N("rocks_per_area", "1/m2"), N("rock_max", "m"), N("big_share", "1"), R("big", "m"),
            N("outcrops_per_area", "1/m2"), R("outcrop_radius", "m"), R("outcrop_height", "m"), N("talus_per_m", "1"),
            N("rock_clear", "m"), N("big_clear", "m"), N("outcrop_clear", "m"));
    }
}

/// <summary>
/// Where a new colony starts: natural land, not a pressed plate. The land runs through the base with its hills made low near it
/// (<see cref="Gentle"/>), along a ragged oval round each site, and the starting buildings stand on levelled pads like any building
/// (Sim/Layout.cs Settle). Boulders and small outcrops lie among them, clear of what stands and of the ground right by it.
/// A pure function of the seed, the sites and data, like the rest of the map. Colonies from before it (WorldMap.NaturalStart) have none.
/// Map metres (x east, y south).
/// </summary>
public sealed class StartLand
{
    const double CellM = 8, BucketM = 16;
    readonly StartParams _p;
    readonly ulong _seed;
    readonly WorldParams _world;
    readonly float[] _away;
    readonly int _w, _d;
    readonly IReadOnlyList<SiteBox> _things;
    readonly Dictionary<(int, int), List<int>> _near = new();

    /// <param name="sites">Per site, the box round its starting buildings and ground patches.</param>
    /// <param name="things">Those buildings and patches one by one: what the rocks keep clear of.</param>
    /// <param name="reachM">How far from the sites anyone asks <see cref="Away"/>; it stops counting there.</param>
    public StartLand(StartParams p, ulong seed, WorldParams world, IReadOnlyList<SiteBox> sites, IReadOnlyList<SiteBox> things, double reachM)
    {
        (_p, _seed, _world, _things) = (p, seed, world, things);
        (_w, _d) = ((int)Math.Ceiling(world.WidthM / CellM) + 2, (int)Math.Ceiling(world.DepthM / CellM) + 2);
        double far = Math.Max(reachM, p.GentleFadeM);
        _away = new float[_w * _d];
        Array.Fill(_away, (float)far);
        foreach (var s in sites)
        {
            // the oval that fits the site's box; its distance along the ray from its middle, from a point pushed about by the noise
            double cx = (s.X0 + s.X1) / 2, cy = (s.Y0 + s.Y1) / 2, a = Math.Max(1, (s.X1 - s.X0) / 2), b = Math.Max(1, (s.Y1 - s.Y0) / 2), reach = far + p.WobbleM;
            for (int j = Math.Max(0, (int)((cy - b - reach) / CellM)); j <= Math.Min(_d - 1, (int)((cy + b + reach) / CellM) + 1); j++)
                for (int i = Math.Max(0, (int)((cx - a - reach) / CellM)); i <= Math.Min(_w - 1, (int)((cx + a + reach) / CellM) + 1); i++)
                {
                    double x = i * CellM, y = j * CellM, wl = p.WobbleWavelengthM;
                    double dx = x + p.WobbleM * ValueNoise(seed ^ 0xD1, x / wl, y / wl) - cx, dy = y + p.WobbleM * ValueNoise(seed ^ 0xD2, x / wl, y / wl) - cy;
                    double rho = Math.Sqrt(dx * dx / (a * a) + dy * dy / (b * b));
                    float away = rho <= 1 ? 0 : (float)(Math.Sqrt(dx * dx + dy * dy) * (1 - 1 / rho));
                    if (away < _away[i + j * _w]) _away[i + j * _w] = away;
                }
        }
        double grow = Math.Max(p.OutcropClearM + 1.5 * p.OutcropRadiusM.Max, p.BigClearM + p.BigM.Max);
        for (int k = 0; k < things.Count; k++)
            for (int j = B(things[k].Y0 - grow); j <= B(things[k].Y1 + grow); j++)
                for (int i = B(things[k].X0 - grow); i <= B(things[k].X1 + grow); i++)
                {
                    if (!_near.TryGetValue((i, j), out var l)) _near[(i, j)] = l = new();
                    l.Add(k);
                }
    }

    static int B(double v) => (int)Math.Floor(v / BucketM);

    /// <summary>How far a point lies outside the ragged ovals round the sites (m), 0 inside.</summary>
    public double Away(double x, double y)
    {
        double fx = Math.Clamp(x / CellM, 0, _w - 1.001), fy = Math.Clamp(y / CellM, 0, _d - 1.001);
        int i = (int)fx, j = (int)fy, k = i + j * _w;
        double tx = fx - i, ty = fy - j;
        double a = _away[k] + (_away[k + 1] - _away[k]) * tx, b = _away[k + _w] + (_away[k + _w + 1] - _away[k + _w]) * tx;
        return a + (b - a) * ty;
    }

    /// <summary>The share of the land's own height that is left at a point: gentle_share at the base, all of it past gentle_fade.</summary>
    public double Gentle(double x, double y) => _p.GentleShare + (1 - _p.GentleShare) * Smooth(0, _p.GentleFadeM, Away(x, y));

    bool Clear(double x, double y, double r)
    {
        if (!_near.TryGetValue((B(x), B(y)), out var l)) return true;
        foreach (int k in l)
        {
            var t = _things[k];
            double dx = Math.Max(0, Math.Max(t.X0 - x, x - t.X1)), dy = Math.Max(0, Math.Max(t.Y0 - y, y - t.Y1));
            if (dx * dx + dy * dy < r * r) return false;
        }
        return true;
    }

    /// <summary>Boulders and outcrops on the ground the other generators keep off (WorldParams' zone round the sites).</summary>
    public (List<GroundBoulder> Boulders, List<GroundOutcrop> Outcrops) Rocks(double minM)
    {
        var boulders = new List<GroundBoulder>();
        var outcrops = new List<GroundOutcrop>();
        var rng = new SplitMix64(_seed);
        double area = _world.ZoneWidthM * _world.ZoneDepthM;
        // every rock takes its own draws whether it fits or not, so one thing moved in the start's layout moves no other rock
        void Boulder(double x, double y, double d, double clear) { if (Clear(x, y, clear + d / 2)) boulders.Add(new GroundBoulder(x, y, d)); }
        for (int n = (int)Math.Floor(_p.OutcropsPerM2 * area + rng.Uniform(0, 1)); n > 0; n--)
        {
            var own = new SplitMix64(rng.NextU64());
            // the first of a few spots that is clear
            for (int tries = 0; tries < 12; tries++)
            {
                double r = Draw(own, _p.OutcropRadiusM), x = _world.ZoneXM + own.Uniform(0, 1) * _world.ZoneWidthM, y = _world.ZoneYM + own.Uniform(0, 1) * _world.ZoneDepthM;
                if (!Clear(x, y, _p.OutcropClearM + 1.45 * r) || outcrops.Any(o => (o.X - x) * (o.X - x) + (o.Y - y) * (o.Y - y) < 9 * (o.RadiusM + r) * (o.RadiusM + r))) continue;
                double top = Draw(own, _p.OutcropHeightM);
                outcrops.Add(new GroundOutcrop(x, y, r, top, own.NextU64()));
                for (int k = (int)Math.Round(_p.TalusPerM * 2 * Math.PI * r); k > 0; k--)
                {
                    var (ux, uy) = Direction(own);
                    double u = own.Uniform(0, 1), off = r * own.Uniform(0.95, 1.7);
                    Boulder(x + ux * off, y + uy * off, minM + (Math.Max(minM, top) - minM) * u * u * u, _p.RockClearM);
                }
                break;
            }
        }
        for (int n = (int)Math.Floor(_p.RocksPerM2 * area + rng.Uniform(0, 1)); n > 0; n--)
        {
            double x = _world.ZoneXM + rng.Uniform(0, 1) * _world.ZoneWidthM, y = _world.ZoneYM + rng.Uniform(0, 1) * _world.ZoneDepthM, u = rng.Uniform(0, 1);
            bool big = rng.Uniform(0, 1) < _p.BigShare;
            if (big) Boulder(x, y, _p.BigM.Min + (_p.BigM.Max - _p.BigM.Min) * u * u, _p.BigClearM);
            else Boulder(x, y, minM + (_p.RockMaxM - minM) * u * u * u, _p.RockClearM);   // mostly small
        }
        return (boulders, outcrops);
    }
}

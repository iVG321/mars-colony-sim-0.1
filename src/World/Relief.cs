using MarsColony.Data;

namespace MarsColony.World;

/// The relief's numbers (scenario <c>terrain.relief</c>, terrain slice 3): a self-affine height field with a Hurst exponent and amplitude from
/// MOLA and HiRISE DEM slope statistics, a calmer landing site, and eroded mantle scarps with rubble at their feet.
public sealed record ReliefParams(
    bool Enabled, double Hurst, double TopWavelengthM, int Octaves, double TopAmplitudeM, double RidgedShare,
    double CalmRadiusM, double CalmShare,
    double ScarpWavelengthM, double ScarpCoverage, TerrainRange ScarpHeightM, double ScarpFaceM, double ScarpWarpM, double ScarpClearM,
    double TalusBandM, double TalusShare, double RockFieldShare, double RockFieldWavelengthM)
{
    public static ReliefParams? FromData(DataSet s)
    {
        const string t = "terrain.relief.";
        if (!s.Has(t + "enabled") || !s.Get(t + "enabled").Bool()) return null;
        double N(string path, string unit) => s.Number(t + path, unit);
        var p = new ReliefParams(true, N("hurst", "1"), N("top_wavelength", "m"), s.Get(t + "octaves").Int32(), N("top_amplitude", "m"), N("ridged_share", "1"),
            N("calm_radius", "m"), N("calm_share", "1"),
            N("scarps.wavelength", "m"), N("scarps.coverage", "1"), TerrainRange.From(s, t + "scarps.height", "m"), N("scarps.face", "m"),
            N("scarps.warp", "m"), N("scarps.clear", "m"),
            N("rubble.talus_band", "m"), N("rubble.talus_share", "1"), N("rubble.field_share", "1"), N("rubble.field_wavelength", "m"));
        if (!(p.Hurst > 0 && p.Hurst < 1)) throw new DataException($"{s.File}: terrain.relief.hurst must be between 0 and 1.");
        if (p.Octaves < 1 || p.Octaves > 14) throw new DataException($"{s.File}: terrain.relief.octaves must be 1 to 14.");
        if (!(p.ScarpCoverage >= 0 && p.ScarpCoverage < 1)) throw new DataException($"{s.File}: terrain.relief.scarps.coverage must be in [0, 1).");
        return p;
    }
}

/// The land's own relief (terrain slice 3, 2026-12-10): the rolling plain every feature sits on. A pure function of the seed and the keep-clear
/// list, so nothing is saved and nothing reads it per tick (the sim bakes its walking-cell heights once, SimGround).
///
/// - The plain is fractional Brownian motion (value noise octaves, each half the last's wavelength and 2^-H its amplitude), so the slope falls
///   with the baseline as L^(H-1), the self-affine law MOLA and HiRISE DEMs show for the plains (H ~0.7-0.9). A share of the middle octaves is
///   ridged (1 - |n|), which gives the eroded crests of the target art instead of soft blobs.
/// - The landing site is calmer (<see cref="ReliefParams.CalmShare"/> of the relief at the hub, all of it past <see cref="ReliefParams.CalmRadiusM"/>):
///   sites are picked for their low slopes.
/// - Scarps: a warped noise field's level line is the edge of a remnant mantle (Utopia's scalloped and eroded mantle); the ground on the high side
///   stands a few metres up, the face is steep where the field's gradient is steep and a ramp where it is gentle, so every scarp has ways up.
///   Rubble (talus) lies in a band at the foot, patchy along it; rock fields are where a slow noise is high. Both block walking and the rover.
public sealed class Relief
{
    private readonly ReliefParams _p;
    private readonly ulong _seed;
    private readonly double[] _amp, _freq;
    private readonly double _anchorX, _anchorY;
    private readonly bool _anchored;
    private readonly IReadOnlyList<GroundKeep> _keep;
    private readonly bool _keepAny;

    public ReliefParams Params => _p;

    private const double ClearCellM = 8;
    private readonly float[] _keepDist;
    private readonly float[] _craterFree;   // 1 on the plain, 0 in and on a crater: the scarps fade out there (same 8 m grid)   // the distance to the nearest kept ground at each 8 m cell's corner, so Clear costs no loop over the pieces
    private readonly int _cw, _cd;

    public Relief(ReliefParams p, ulong seed, (double X, double Y)? anchor, IReadOnlyList<GroundKeep> keep, WorldParams world,
        IEnumerable<(double X, double Y, double RadiusM)>? craters = null)
    {
        (_p, _seed, _keep) = (p, seed, keep);
        _keepAny = keep.Count > 0 || world.ZoneWidthM > 0;
        _cw = (int)Math.Ceiling(world.WidthM / ClearCellM) + 1;
        _cd = (int)Math.Ceiling(world.DepthM / ClearCellM) + 1;
        var dist = new float[_cw * _cd];
        int cw = _cw;
        double far = p.ScarpClearM + 2 * ClearCellM;
        Parallel.For(0, _cd, j =>
        {
            for (int i = 0; i < cw; i++)
            {
                double x = i * ClearCellM, y = j * ClearCellM, m = far;
                foreach (var k in keep) m = Math.Min(m, k.Distance(x, y));
                if (world.ZoneWidthM > 0) m = Math.Min(m, world.DistanceToZone(x, y));   // 0.1: the flat build zone is kept ground too
                dist[i + j * cw] = (float)m;
            }
        });
        _keepDist = dist;
        // the craters overprint the scarps: no step, talus or rock field runs through a crater or across its rim (a step cut through a bowl
        // drew a saw-tooth notch). 1 out on the plain, 0 within the rim, rising over the ejecta
        var free = new float[_cw * _cd];
        Array.Fill(free, 1f);
        foreach (var (cx, cy, r) in craters ?? [])
        {
            if (r < 2 * ClearCellM) continue;   // a small crater sits on the step as it is; only the big bowls cut it
            double reach = 1.7 * r + 30;
            int i0 = Math.Max(0, (int)((cx - reach) / ClearCellM)), i1 = Math.Min(_cw - 1, (int)Math.Ceiling((cx + reach) / ClearCellM));
            int j0 = Math.Max(0, (int)((cy - reach) / ClearCellM)), j1 = Math.Min(_cd - 1, (int)Math.Ceiling((cy + reach) / ClearCellM));
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    double dx = i * ClearCellM - cx, dy = j * ClearCellM - cy;
                    float v = (float)Smooth(1.05 * r, 1.7 * r + 30, Math.Sqrt(dx * dx + dy * dy));   // eased over 30 m at least, so no new steep ground
                    if (v < free[i + j * _cw]) free[i + j * _cw] = v;
                }
        }
        _craterFree = free;
        (_anchored, _anchorX, _anchorY) = anchor is var (ax, ay) ? (true, ax, ay) : (false, 0, 0);
        _amp = new double[p.Octaves];
        _freq = new double[p.Octaves];
        double a = p.TopAmplitudeM, f = 1 / p.TopWavelengthM, step = Math.Pow(2, -p.Hurst);
        for (int i = 0; i < p.Octaves; i++)
        {
            (_amp[i], _freq[i]) = (a, f);
            a *= step;
            f *= 2;
        }
    }

    /// The relief's height at a point, world metres.
    public double Height(double x, double y) => Plain(x, y) * Calm(x, y) + Scarp(x, y, out _);

    /// The rolling plain alone (no scarps, no calm).
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    public double Plain(double x, double y)
    {
        double h = 0;
        int n = _amp.Length;
        for (int i = 0; i < n; i++)
        {
            double v = Terrain.ValueNoise(_seed + (ulong)i * 0x9E3779B9UL, x * _freq[i] + i * 3.7, y * _freq[i] - i * 5.3);
            // the middle octaves partly ridged: crests where the noise crosses zero
            if (i >= 2 && i < n - 2) v = (1 - _p.RidgedShare) * v + _p.RidgedShare * (0.6 - 1.6 * Math.Abs(v));
            h += _amp[i] * v;
        }
        return h;
    }

    /// The calm of the landing site: <see cref="ReliefParams.CalmShare"/> at the hub, rising to 1 at the calm radius.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    public double Calm(double x, double y)
    {
        if (!_anchored || _p.CalmRadiusM <= 0) return 1;
        double dx = x - _anchorX, dy = y - _anchorY, d = Math.Sqrt(dx * dx + dy * dy);
        return _p.CalmShare + (1 - _p.CalmShare) * Smooth(0, _p.CalmRadiusM, d);
    }

    /// The scarps' height at a point (0 on the low ground, the step's height on the high), and the field's distance from the scarp's line
    /// (negative on the low side, in field units).
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    public double Scarp(double x, double y, out double side)
    {
        side = 1;
        if (_p.ScarpCoverage <= 0) return 0;
        double clear = Clear(x, y);
        double w = _p.ScarpWavelengthM;
        // a domain warp makes the lines wander and lobe (scallops); two octaves of field
        double qx = x + _p.ScarpWarpM * Terrain.ValueNoise(_seed ^ 0xA1, x / (0.6 * w), y / (0.6 * w));
        double qy = y + _p.ScarpWarpM * Terrain.ValueNoise(_seed ^ 0xA2, x / (0.6 * w) + 4.1, y / (0.6 * w) - 2.7);
        double f = 0.7 * Terrain.ValueNoise(_seed ^ 0xA3, qx / w, qy / w) + 0.3 * Terrain.ValueNoise(_seed ^ 0xA4, qx / (0.35 * w), qy / (0.35 * w));
        double t = 1 - 2 * _p.ScarpCoverage;   // the field's level line: about coverage of the land is high ground
        // the face's width in field units: ScarpFaceM metres across where the field changes 1 / w per metre (its typical gradient);
        // gentler stretches of field give wide ramps, steep stretches short faces
        // here and there the face eases into a ramp, a way up for walkers and the rover; near the kept start ground every face is a long gentle
        // slope (no scarp crosses the start, and no flat ditch marks where the keep ends)
        double band = _p.ScarpFaceM / w * (1 + 5 * Ramp(x, y) + 14 * (1 - clear));
        side = (f - t) / band;
        double step = Smooth(-1, 1, side);
        if (step == 0) return 0;
        double hNoise = 0.5 + 0.5 * Terrain.ValueNoise(_seed ^ 0xA5, x / (1.3 * w), y / (1.3 * w));
        double height = _p.ScarpHeightM.Min + (_p.ScarpHeightM.Max - _p.ScarpHeightM.Min) * hNoise;
        return height * step * Grid(_craterFree, x, y);
    }

    /// Where a scarp's face eases into a ramp, 0 to 1: about a quarter of every scarp's length.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    private double Ramp(double x, double y) => Smooth(0.25, 0.55, Terrain.ValueNoise(_seed ^ 0xA6, x / 140, y / 140));

    /// 1 away from the kept ground, falling to 0 within <see cref="ReliefParams.ScarpClearM"/> of it: no scarp face or rubble on the start.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    private double Clear(double x, double y) => _keepAny ? Smooth(0, _p.ScarpClearM, Grid(_keepDist, x, y)) : 1;

    /// A value of one of the 8 m grids at a point, bilinear.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    private double Grid(float[] g, double x, double y)
    {
        double fx = Math.Clamp(x / ClearCellM, 0, _cw - 1.001), fy = Math.Clamp(y / ClearCellM, 0, _cd - 1.001);
        int i = (int)fx, j = (int)fy;
        double tx = fx - i, ty = fy - j;
        int k = i + j * _cw;
        double a = g[k] + (g[k + 1] - g[k]) * tx, b = g[k + _cw] + (g[k + _cw + 1] - g[k + _cw]) * tx;
        return a + (b - a) * ty;
    }

    /// Rubble at a point (terrain slice 3, Ivo 2026-12-10: "rocks and debris of impassable terrain here and there"): talus in a patchy band at
    /// the foot of a scarp's face, and rock fields where a slow noise peaks. Both block walking, building and the rover.
    public bool Rubble(double x, double y)
    {
        if (Clear(x, y) <= 0.5) return false;
        Scarp(x, y, out double side);
        return RubbleAt(x, y, side);
    }

    /// <see cref="Rubble"/> with the scarp field's side already known (the bake interpolates it from a coarser grid).
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    public bool RubbleAt(double x, double y, double side)
    {
        if (Clear(x, y) <= 0.5 || Grid(_craterFree, x, y) < 0.6) return false;
        // talus: just below the face, on the low side
        if (_p.TalusShare > 0 && side < -0.7 && side > -0.7 - 2 * _p.TalusBandM / _p.ScarpFaceM && Ramp(x, y) < 0.3)
        {
            double along = 0.5 + 0.5 * Terrain.ValueNoise(_seed ^ 0xB1, x / 35, y / 35);
            double grain = 0.5 + 0.5 * Terrain.ValueNoise(_seed ^ 0xB2, x / 6, y / 6);
            if (along * 0.75 + grain * 0.25 > 1 - _p.TalusShare) return true;
        }
        if (_p.RockFieldShare > 0)
        {
            double wl = _p.RockFieldWavelengthM;
            double n = 0.5 + 0.5 * (0.75 * Terrain.ValueNoise(_seed ^ 0xC1, x / wl, y / wl) + 0.25 * Terrain.ValueNoise(_seed ^ 0xC2, x / (0.3 * wl), y / (0.3 * wl)));
            if (n > 1 - _p.RockFieldShare) return true;
        }
        return false;
    }

    /// How much rubble lies near a point, 0 to 1 (the view strews rocks by it; 1 inside a blocked patch, fading 6 m out).
    public double RubbleDensity(double x, double y)
    {
        if (Rubble(x, y)) return 1;
        double d = 0;
        for (int k = 0; k < 4; k++)
        {
            double ox = k switch { 0 => 4, 1 => -4, _ => 0 }, oy = k switch { 2 => 4, 3 => -4, _ => 0 };
            if (Rubble(x + ox, y + oy)) d = 0.45;
        }
        return d;
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    private static double Smooth(double a, double b, double v)
    {
        double t = Math.Clamp((v - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }
}

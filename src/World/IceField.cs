using MarsColony.Data;

namespace MarsColony.World;

/// The ground ice field's numbers (scenario <c>deposits.field_*</c>; sources in the data and docs/reviews/2026-12-10-ice-map-research.md).
public sealed record IceFieldParams(
    double CellM, double SoilMin, double SoilMax, double PatchWavelengthM, double WarpM, double Coverage,
    double RegionalWavelengthM, double RegionalShare, double FloorGain, double PoleGain, double PoleSlope, double RockCut,
    double LayerM, double SoilDensity, double IceDensity)
{
    public static IceFieldParams FromData(DataSet s)
    {
        double N(string k, string unit) => s.Number("deposits.field_" + k, unit);
        return new IceFieldParams(N("cell", "m"), N("soil_min", "1"), N("soil_max", "1"), N("patch_wavelength", "m"), N("warp", "m"), N("coverage", "1"),
            N("regional_wavelength", "m"), N("regional_share", "1"), N("floor_gain", "1"), N("pole_gain", "1"), N("pole_slope", "1"), N("rock_cut", "1"),
            s.Number("deposits.field_layer", "m"), N("soil_density", "kg/m3"), s.Number("deposits.sheet_ice_density", "kg/m3"));
    }
}

/// The shallow ground ice of one map (ice map, 2026-12-10): a water mass fraction at every point, from the seed and the terrain only (nothing
/// saved). It is patchy, not a few discs: a domain-warped, multi-octave noise field (the ice table's depth varies tenfold trench to trench at
/// the Phoenix site, by slope and the soil's thermal inertia), over a broad regional swell (SWIM's ~3 km ice-consistency pixels), richer on
/// crater floors and pole-facing slopes (cold traps; Aharonson and Schorghofer 2006) and absent on bare rock, rims and outcrops.
public sealed class IceField
{
    public IceFieldParams Params { get; }
    private readonly Terrain? _terrain;
    private readonly ulong _seed;

    public IceField(IceFieldParams p, ulong seed, Terrain? terrain) => (Params, _seed, _terrain) = (p, seed, terrain);

    private double Fbm(ulong seed, double x, double y, int octaves)
    {
        double sum = 0, amp = 1, norm = 0, f = 1;
        for (int o = 0; o < octaves; o++)
        {
            sum += amp * Terrain.ValueNoise(seed + (ulong)o * 0x9E37UL, x * f + o * 17.1, y * f - o * 9.7);
            norm += amp;
            amp *= 0.5;
            f *= 2.03;
        }
        return sum / norm;
    }

    private static double Smooth(double a, double b, double v)
    {
        double t = Math.Clamp((v - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// The shallow icy soil's water fraction at a point (world metres).
    public double SoilAt(double x, double y)
    {
        var p = Params;
        double lw = p.PatchWavelengthM * 1.7;
        double qx = x + p.WarpM * Fbm(_seed ^ 0x11, x / lw, y / lw, 3), qy = y + p.WarpM * Fbm(_seed ^ 0x22, x / lw + 5.2, y / lw + 1.3, 3);
        double n = 0.5 + 0.5 * Fbm(_seed ^ 0x33, qx / p.PatchWavelengthM, qy / p.PatchWavelengthM, 5) * 1.6;
        double cut = 1 - p.Coverage;
        double patch = Smooth(cut - 0.08, cut + 0.18, n);
        double grain = 0.5 + 0.5 * Terrain.ValueNoise(_seed ^ 0x44, x / 55, y / 55);
        double regional = 0.5 + 0.5 * Terrain.ValueNoise(_seed ^ 0x55, x / p.RegionalWavelengthM, y / p.RegionalWavelengthM);
        double terrain = 1 + p.FloorGain * Floor(x, y) + p.PoleGain * Pole(x, y) - p.RockCut * Rock(x, y);
        double rich = patch * (0.6 + 0.4 * grain) * (1 - p.RegionalShare + p.RegionalShare * 2 * regional) * Math.Max(0, terrain);
        double bare = p.SoilMin * (0.5 + 0.5 * grain) * Math.Max(0, 1 - p.RockCut * Rock(x, y));
        return Math.Max(0, bare + (p.SoilMax - p.SoilMin) * Math.Min(1.4, rich));
    }

    /// How good a cold trap a point is for buried ice (0 and up): crater floors and pole-facing slopes.
    public double ColdTrapAt(double x, double y) => 1.5 * Floor(x, y) + Pole(x, y) - 2 * Rock(x, y) + 10 * SoilAt(x, y);

    /// Open, diggable ground at a point (no rim, pit, outcrop or big boulder).
    public bool OpenAt(double x, double y) => _terrain is not { } t || t.Ground.KindAt(x, y) < GroundKind.Boulder;

    private double Floor(double x, double y) => _terrain is { } t ? t.Ground.SurfaceAt(x, y).Floor : 0;

    private double Rock(double x, double y)
    {
        if (_terrain is not { } t) return 0;
        var s = t.Ground.SurfaceAt(x, y);
        return Math.Max(s.Rock, 0.7 * s.Rim);
    }

    /// A pole-facing slope (northern mid-latitudes: north faces away from the sun; y runs south, so the ground rises southward), 0 to 1.
    private double Pole(double x, double y)
    {
        if (_terrain is not { } t) return 0;
        double rise = (t.Height(x, y + 4) - t.Height(x, y - 4)) / 8;
        return Smooth(0, Params.PoleSlope, rise);
    }
}

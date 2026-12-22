namespace MarsColony.Laws;

/// <summary>
/// Radiation (habitats, 12-21): the galactic cosmic ray dose under a planar cover of mass. The curve's points are areal masses (g/cm2) and
/// dose equivalents (mSv a year); between two points the dose goes on a log scale, past the last it holds the last. The first point is the
/// open ground. A thin cover can raise the dose a little (secondary particles); the curve keeps that.
/// </summary>
public static class Radiation
{
    /// <summary>Dose equivalent (mSv a year) under arealGcm2 of cover, read off the curve (areal ascending, dose positive).</summary>
    public static double GcrMsvPerYear(double arealGcm2, double[] curveAreal, double[] curveDose)
    {
        if (curveAreal.Length == 0 || curveAreal.Length != curveDose.Length) return double.NaN;
        if (arealGcm2 <= curveAreal[0]) return curveDose[0];
        for (int k = 1; k < curveAreal.Length; k++)
        {
            if (arealGcm2 > curveAreal[k]) continue;
            double f = (arealGcm2 - curveAreal[k - 1]) / (curveAreal[k] - curveAreal[k - 1]);
            return Math.Exp(Math.Log(curveDose[k - 1]) + f * (Math.Log(curveDose[k]) - Math.Log(curveDose[k - 1])));
        }
        return curveDose[^1];
    }

    /// <summary>The share of a solar particle event's dose that gets through arealGcm2 of cover (trouble, 12-22): far softer particles than
    /// cosmic rays, so a thin shell already stops most. Read like the cosmic ray curve: a log scale between points, the last one held.</summary>
    public static double FlareShare(double arealGcm2, double[] curveAreal, double[] curveShare) => GcrMsvPerYear(arealGcm2, curveAreal, curveShare);

    /// <summary>Areal mass (g/cm2) of a cover coverM thick at a bulk density (kg/m3), plus the shell's own (g/cm2).</summary>
    public static double ArealGcm2(double coverM, double bulkDensityKgM3, double shellGcm2) => coverM * bulkDensityKgM3 / 10.0 + shellGcm2;
}

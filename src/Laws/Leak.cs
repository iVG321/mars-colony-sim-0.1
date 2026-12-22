namespace MarsColony.Laws;

/// <summary>
/// Gas through a hole (trouble, 12-22; the old game's orifice law): choked while the far side is under about half the pressure, as every
/// cabin leak to Mars is, subsonic when the two sides come close (a room filling from the next one).
/// </summary>
public static class Leak
{
    /// <summary>Mass flow (kg/s) from pUpPa to pDownPa through a hole of areaM2 with discharge coefficient cd: ideal gas at tempK, molar mass
    /// molarKg (kg/mol), heat capacity ratio gamma. 0 when there is no pressure to push it.</summary>
    public static double OrificeKgS(double cd, double areaM2, double pUpPa, double pDownPa, double tempK, double molarKg, double gamma, double gasConstant)
    {
        if (areaM2 <= 0 || pUpPa <= 0 || pUpPa <= pDownPa || molarKg <= 0) return 0;
        double r = Math.Max(0, pDownPa) / pUpPa, choke = Math.Pow(2 / (gamma + 1), gamma / (gamma - 1)), rt = gasConstant * tempK / molarKg;
        double psi = r <= choke
            ? Math.Sqrt(gamma) * Math.Pow(2 / (gamma + 1), (gamma + 1) / (2 * (gamma - 1)))
            : Math.Sqrt(2 * gamma / (gamma - 1) * (Math.Pow(r, 2 / gamma) - Math.Pow(r, (gamma + 1) / gamma)));
        return cd * areaM2 * pUpPa * psi / Math.Sqrt(rt);
    }

    /// <summary>A round hole's area (m2) from its width (mm).</summary>
    public static double HoleM2(double mm) => Math.PI * mm * mm / 4e6;
}

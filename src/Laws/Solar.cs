namespace MarsColony.Laws;

/// <summary>Sunlight on a horizontal surface on Mars.</summary>
public static class Solar
{
    const double Deg = Math.PI / 180.0;

    /// <summary>Areocentric solar longitude (deg) at a time: mean longitude plus the equation of centre (first order in e).</summary>
    public static double Ls(double sols, double startLsDeg, double solsPerYear, double eccentricity, double lsPerihelionDeg)
    {
        double meanL = startLsDeg + 360.0 * sols / solsPerYear;
        double m = (meanL - lsPerihelionDeg) * Deg;
        double ls = meanL + 2.0 * eccentricity * Math.Sin(m) / Deg;
        ls %= 360.0;
        return ls < 0 ? ls + 360.0 : ls;
    }

    /// <summary>Sun-Mars distance in AU from the orbit equation.</summary>
    public static double DistanceAu(double lsDeg, double semiMajorAu, double eccentricity, double lsPerihelionDeg)
        => semiMajorAu * (1 - eccentricity * eccentricity) / (1 + eccentricity * Math.Cos((lsDeg - lsPerihelionDeg) * Deg));

    /// <summary>Cosine of the solar zenith angle; negative at night.</summary>
    public static double CosZenith(double latitudeDeg, double lsDeg, double obliquityDeg, double localHour)
    {
        double dec = Math.Asin(Math.Sin(obliquityDeg * Deg) * Math.Sin(lsDeg * Deg));
        double h = (localHour - 12.0) * 15.0 * Deg;
        double lat = latitudeDeg * Deg;
        return Math.Sin(lat) * Math.Sin(dec) + Math.Cos(lat) * Math.Cos(dec) * Math.Cos(h);
    }

    /// <summary>Sun azimuth in degrees from north, clockwise (east 90). For drawing the sun and its shadows.</summary>
    public static double AzimuthDeg(double latitudeDeg, double lsDeg, double obliquityDeg, double localHour)
    {
        double dec = Math.Asin(Math.Sin(obliquityDeg * Deg) * Math.Sin(lsDeg * Deg));
        double h = (localHour - 12.0) * 15.0 * Deg;
        double lat = latitudeDeg * Deg;
        double az = Math.Atan2(-Math.Sin(h) * Math.Cos(dec), Math.Cos(lat) * Math.Sin(dec) - Math.Sin(lat) * Math.Cos(dec) * Math.Cos(h)) / Deg;
        return az < 0 ? az + 360.0 : az;
    }

    /// <summary>
    /// Horizontal irradiance at the ground (W/m2): G = S/r^2 cos Z f(tau, Z) / 0.9 (Appelbaum and Landis form).
    /// f is the beam that gets through, exp(-tau / cos Z), plus a diffuse share of what is scattered out of it.
    /// </summary>
    public static double Horizontal(double cosZ, double distanceAu, double solarConstant, double tau, double diffuseShare, double fluxNormalisation)
    {
        if (cosZ <= 0) return 0;
        double beam = Math.Exp(-tau / cosZ);
        double f = beam + diffuseShare * (1 - beam);
        return solarConstant / (distanceAu * distanceAu) * cosZ * f / fluxNormalisation;
    }
}

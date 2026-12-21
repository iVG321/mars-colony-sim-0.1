namespace MarsColony.Laws;

/// <summary>Heat: the outside air over a sol and a year, a wall's loss, a radiator's rejection. Numbers in, numbers out.</summary>
public static class Heat
{
    const double Deg = Math.PI / 180.0;

    /// <summary>
    /// Outside air temperature (K). The season sets the sol's low and high between the winter and summer pairs (a cosine of Ls,
    /// warmest at lsWarmest); within the sol it climbs from the low at hourMin to the high at hourMax along half a cosine, then
    /// falls back to the next low along the other half.
    /// </summary>
    public static double OutsideK(double lsDeg, double localHour, double summerLow, double summerHigh, double winterLow, double winterHigh,
        double lsWarmest, double hourMin, double hourMax)
    {
        double season = 0.5 * (1 + Math.Cos((lsDeg - lsWarmest) * Deg)); // 1 at the warmest, 0 half a year on
        double low = winterLow + (summerLow - winterLow) * season;
        double high = winterHigh + (summerHigh - winterHigh) * season;
        double rise = ((hourMax - hourMin) % 24 + 24) % 24;
        double since = ((localHour - hourMin) % 24 + 24) % 24;
        double f = since <= rise
            ? 0.5 * (1 - Math.Cos(Math.PI * since / rise))                 // low -> high
            : 0.5 * (1 + Math.Cos(Math.PI * (since - rise) / (24 - rise))); // high -> low
        return low + (high - low) * f;
    }

    /// <summary>A wall's U (W/(m2 K)) with a regolith cover in series with its blanket.</summary>
    public static double CoveredU(double wallU, double coverM, double regolithConductivity)
        => coverM <= 0 || regolithConductivity <= 0 ? wallU : 1.0 / (1.0 / wallU + coverM / regolithConductivity);

    /// <summary>Heat lost through the walls (W): U A (inside - outside). Negative when the outside is warmer.</summary>
    public static double WallLossW(double u, double areaM2, double insideK, double outsideK) => u * areaM2 * (insideK - outsideK);

    /// <summary>What a radiator can shed (W): emissivity sigma A (T^4 - T_sink^4), none when it is not warmer than the sink.</summary>
    public static double RadiatorW(double emissivity, double sigma, double areaM2, double radiatorK, double sinkK)
        => radiatorK <= sinkK ? 0 : emissivity * sigma * areaM2 * (Math.Pow(radiatorK, 4) - Math.Pow(sinkK, 4));

    /// <summary>The thermal skin depth (m) of a periodic surface temperature wave in soil: sqrt(k P / (pi rho c)).</summary>
    public static double SkinDepthM(double conductivity, double densityKgM3, double specificHeatJkgK, double periodS)
        => Math.Sqrt(conductivity * periodS / (Math.PI * densityKgM3 * specificHeatJkgK));

    /// <summary>What share of the surface swing reaches a room under coverM of soil: exp(-cover / skin depth). 1 with no cover.</summary>
    public static double CoverDamping(double coverM, double skinDepthM) => coverM <= 0 || skinDepthM <= 0 ? 1 : Math.Exp(-coverM / skinDepthM);

    /// <summary>The ground a covered room's walls see (K): the year's mean surface temperature plus the damped share of today's swing.</summary>
    public static double GroundK(double outsideK, double meanK, double damping) => meanK + (outsideK - meanK) * damping;
}

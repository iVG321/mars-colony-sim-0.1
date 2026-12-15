namespace MarsColony.Laws;

public static class Fission
{
    /// <summary>Electric output (W): rated x (1 - fade x years), ramped linearly over the start-up, zero after the service life.</summary>
    public static double ElectricW(double ratedW, double fadePerYear, double yearsRunning, double lifeYears, double secondsSinceStart, double rampS)
    {
        if (yearsRunning >= lifeYears) return 0;
        double fade = Math.Max(0, 1 - fadePerYear * yearsRunning);
        double ramp = rampS <= 0 ? 1 : Math.Clamp(secondsSinceStart / rampS, 0, 1);
        return ratedW * fade * ramp;
    }
}

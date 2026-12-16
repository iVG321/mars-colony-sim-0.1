namespace MarsColony.Laws;

/// <summary>Wind on a rotor: the surface wind's mean with a night peak, raised to the hub by the log profile, through the power curve.</summary>
public static class Wind
{
    /// <summary>Wind at the mast's reference height (m/s) at a local hour: the mean, gainShare above it at peakHour and below it twelve hours later.</summary>
    public static double MastSpeed(double meanSpeed, double gainShare, double peakHour, double localHour)
        => meanSpeed * (1 + gainShare * Math.Cos((localHour - peakHour) / 24.0 * 2 * Math.PI));

    /// <summary>The log wind profile: speed at the hub from speed at the reference height over ground of roughness length z0.</summary>
    public static double AtHeight(double speedAtRef, double refHeight, double height, double z0)
        => speedAtRef * Math.Log(height / z0) / Math.Log(refHeight / z0);

    /// <summary>Electric W from a rotor: 1/2 rho A Cp v^3 between cut-in and cut-out, held at its rated-speed value above rated.</summary>
    public static double RotorW(double hubSpeed, double airDensity, double rotorRadius, double powerCoefficient, double cutIn, double rated, double cutOut)
    {
        if (hubSpeed < cutIn || hubSpeed >= cutOut) return 0;
        double v = Math.Min(hubSpeed, rated);
        return 0.5 * airDensity * Math.PI * rotorRadius * rotorRadius * powerCoefficient * v * v * v;
    }
}

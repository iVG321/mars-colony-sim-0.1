namespace MarsColony.Laws;

/// <summary>Ideal gas.</summary>
public static class Gas
{
    public static double MassKg(double pressurePa, double volumeM3, double tempK, double molarMass, double gasConstant)
        => pressurePa * volumeM3 * molarMass / (gasConstant * tempK);

    public static double PressurePa(double massKg, double volumeM3, double tempK, double molarMass, double gasConstant)
        => volumeM3 <= 0 ? 0 : massKg * gasConstant * tempK / (molarMass * volumeM3);
}

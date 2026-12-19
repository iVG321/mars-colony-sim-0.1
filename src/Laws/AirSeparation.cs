namespace MarsColony.Laws;

/// <summary>
/// Buffer gas (N2 and Ar) out of Mars air: compress the thin CO2 air in intercooled stages, then freeze the CO2 out as snow and keep the
/// rest. Energy per kg of air = isothermal compression work over the compressor's efficiency plus the CO2's sublimation heat over the
/// refrigerator's COP. The old game's thin-air model (reference/old-data/devices.json atmosphere_processor), as one pure law.
/// </summary>
public static class AirSeparation
{
    /// <summary>Isothermal compression work per kg of gas (J/kg): R / M x T x ln(p_out / p_in), over the efficiency.</summary>
    public static double CompressJPerKg(double gasConstant, double molarMass, double tempK, double pInPa, double pOutPa, double efficiency)
        => gasConstant / molarMass * tempK * Math.Log(pOutPa / pInPa) / efficiency;

    /// <summary>Electric energy per kg of air processed (J/kg): compression, plus the CO2 share's latent heat pumped out at the COP.</summary>
    public static double EnergyPerKgAir(double compressJPerKg, double co2MassShare, double co2LatentJPerKg, double separationCop)
        => compressJPerKg + co2MassShare * co2LatentJPerKg / separationCop;
}

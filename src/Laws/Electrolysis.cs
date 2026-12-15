namespace MarsColony.Laws;

/// <summary>Water electrolysis: 2 H2O -> 2 H2 + O2.</summary>
public static class Electrolysis
{
    /// <summary>Electric energy per kg of O2 (J/kg): two moles of water split per mole of O2, at the formation enthalpy, over the efficiency.</summary>
    public static double EnergyPerKgO2(double waterFormationEnthalpyJPerMol, double o2MolarMass, double efficiency)
        => 2.0 * waterFormationEnthalpyJPerMol / o2MolarMass / efficiency;

    /// <summary>kg of water split per kg of O2 made.</summary>
    public static double WaterPerKgO2(double waterMolarMass, double o2MolarMass) => 2.0 * waterMolarMass / o2MolarMass;
}

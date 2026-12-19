namespace MarsColony.Laws;

/// <summary>Electrolysis: water (2 H2O -> 2 H2 + O2) and solid-oxide CO2 (2 CO2 -> 2 CO + O2, MOXIE).</summary>
public static class Electrolysis
{
    /// <summary>Electric energy per kg of O2 (J/kg): two moles of water split per mole of O2, at the formation enthalpy, over the efficiency.</summary>
    public static double EnergyPerKgO2(double waterFormationEnthalpyJPerMol, double o2MolarMass, double efficiency)
        => 2.0 * waterFormationEnthalpyJPerMol / o2MolarMass / efficiency;

    /// <summary>kg of water split per kg of O2 made.</summary>
    public static double WaterPerKgO2(double waterMolarMass, double o2MolarMass) => 2.0 * waterMolarMass / o2MolarMass;

    /// <summary>Solid-oxide CO2 electrolysis, electric energy per kg of O2 (J/kg): two moles of CO2 reduced to CO per mole of O2, each at
    /// the CO-to-CO2 reaction enthalpy (CO2 formation less CO formation), over the stack's efficiency (heat, compressor, losses).</summary>
    public static double Co2EnergyPerKgO2(double coToCo2EnthalpyJPerMol, double o2MolarMass, double efficiency)
        => 2.0 * coToCo2EnthalpyJPerMol / o2MolarMass / efficiency;

    /// <summary>kg of CO2 taken in per kg of O2 made (2 CO2 per O2).</summary>
    public static double Co2PerKgO2(double co2MolarMass, double o2MolarMass) => 2.0 * co2MolarMass / o2MolarMass;
}

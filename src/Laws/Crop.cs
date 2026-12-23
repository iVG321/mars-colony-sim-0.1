namespace MarsColony.Laws;

/// <summary>
/// Crops under light (the food ladder, 12-21): photosynthesis as CO2 + H2O -> CH2O + O2. Light makes dry biomass at a radiation use
/// efficiency (g per mol of PAR photons); the harvest index splits it into what the crew eat and the residue. Pure functions.
/// </summary>
public static class Crop
{
    /// <summary>Dry biomass (kg/s) from a canopy's PAR (mol/s) at a radiation use efficiency (g/mol).</summary>
    public static double BiomassKgS(double parMolS, double rueGPerMol) => parMolS * rueGPerMol / 1000.0;

    /// <summary>PAR on a canopy (mol/s): area (m2) under a photon flux density (umol/m2/s).</summary>
    public static double ParMolS(double areaM2, double ppfdUmol) => areaM2 * ppfdUmol * 1e-6;

    /// <summary>LED power (W) that lights a canopy area (m2) to a photon flux density (umol/m2/s) at an efficacy (umol/J).</summary>
    public static double LedW(double areaM2, double ppfdUmol, double efficacyUmolJ) => areaM2 * ppfdUmol / efficacyUmolJ;

    /// <summary>The sky's PAR through glazing (umol/m2/s) from horizontal sunlight (W/m2).</summary>
    public static double SunPpfd(double sunWm2, double parPerW, double glazing) => sunWm2 * parPerW * glazing;

    /// <summary>The share of black soil's harvest a bed gives with so much organic matter in it (kg/m2): raw at none, 1 from full on, rising fast at first and
    /// slower after (scale: the kg/m2 its shortfall falls by a factor e over).</summary>
    public static double SoilShare(double kgM2, double raw, double full, double scale) =>
        kgM2 >= full ? 1 : raw + (1 - raw) * (1 - Math.Exp(-Math.Max(0, kgM2) / scale)) / (1 - Math.Exp(-full / scale));

    /// <summary>kg of a gas or water per kg of CH2O biomass formed (one mole each per mole of CH2O).</summary>
    public static double PerKgBiomass(double molarMass, double biomassMolarMass) => molarMass / biomassMolarMass;
}

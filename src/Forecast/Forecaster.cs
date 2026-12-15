using MarsColony.Sim;
using MarsColony.Snapshot;

namespace MarsColony.Forecast;

/// <summary>
/// Clocks for air, water, food and the battery: copy the colony and step the copy with the very same tick
/// (solver included) until each clock runs out or the horizon ends. No second formula anywhere.
/// </summary>
public static class Forecaster
{
    public static ForecastSnapshot Run(Colony colony, double horizonSols, double co2DangerKpa)
        => Prepare(colony, horizonSols, co2DangerKpa)();

    /// <summary>Copies the colony now; the returned job runs the copy ahead and may run on any thread (the copy shares nothing that changes).</summary>
    public static Func<ForecastSnapshot> Prepare(Colony colony, double horizonSols, double co2DangerKpa)
    {
        var copy = colony.Clone();
        return () => RunCopy(copy, horizonSols, co2DangerKpa);
    }

    static ForecastSnapshot RunCopy(Colony copy, double horizonSols, double co2DangerKpa)
    {
        double start = copy.TimeS, sol = copy.SolS;
        long ticks = (long)Math.Ceiling(horizonSols * sol / copy.TickS);
        int dead0 = copy.Dead;
        double hypoxia = copy.HypoxiaKpa;
        double? air = null, water = null, food = null, battery = null;
        string? airWhat = null;
        double minBat = copy.Probe().MinBatteryFrac;
        for (long t = 0; t < ticks; t++)
        {
            copy.Step();
            var p = copy.Probe();
            double sols = (copy.TimeS - start) / sol;
            if (air == null && p.MinO2Kpa < hypoxia) { air = sols; airWhat = "O2 under the hypoxia line"; }
            if (air == null && p.MaxCo2Kpa > co2DangerKpa) { air = sols; airWhat = "CO2 over the danger line"; }
            if (water == null && p.MinCleanWaterKg <= 0) water = sols;
            if (food == null && p.MinFoodKg <= 0) food = sols;
            if (battery == null && p.MinBatteryFrac <= 1e-9) battery = sols;
            minBat = Math.Min(minBat, p.MinBatteryFrac);
            if (air != null && water != null && food != null && battery != null) break;
        }
        return new ForecastSnapshot
        {
            HorizonSols = horizonSols,
            AirSols = air, AirWhat = airWhat, WaterSols = water, FoodSols = food, BatteryEmptySols = battery,
            BatteryMinFrac = minBat, DeathsAhead = copy.Dead - dead0,
        };
    }
}

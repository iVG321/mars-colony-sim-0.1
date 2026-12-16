using MarsColony.Sim;
using MarsColony.Snapshot;

namespace MarsColony.Forecast;

/// <summary>
/// Clocks for air, water, food, the battery, the homes' temperature and the first part to break: copy the colony and step the copy
/// with the very same tick (solver, wear and repairs included) until each clock runs out or the horizon ends. No second formula anywhere.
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
        double? air = null, water = null, food = null, battery = null, temp = null, brk = null, death = null;
        string? airWhat = null, tempWhat = null, brkPart = null, brkId = null;
        bool brkNoSpares = false;
        var p0 = copy.Probe();
        double? spares = null; double sparesEnd = p0.SparesKg;
        double minBat = p0.MinBatteryFrac, minK = p0.MinHomeK, maxK = p0.MaxHomeK;
        int broken0 = p0.Broken;
        var brokenAtStart = p0.Broken > 0 ? new HashSet<(string, string)>(copy.BrokenNow().Select(x => (x.Part, x.BuildingId))) : new HashSet<(string, string)>();
        double cold = copy.ColdHarmK, hot = copy.HotHarmK;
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
            if (!double.IsNaN(p.MinHomeK)) { minK = double.IsNaN(minK) ? p.MinHomeK : Math.Min(minK, p.MinHomeK); maxK = double.IsNaN(maxK) ? p.MaxHomeK : Math.Max(maxK, p.MaxHomeK); }
            if (temp == null && p.MinHomeK < cold) { temp = sols; tempWhat = "a home under the cold harm line"; }
            if (temp == null && p.MaxHomeK > hot) { temp = sols; tempWhat = "a home over the heat harm line"; }
            if (death == null && copy.Dead > dead0) death = sols;
            sparesEnd = p.SparesKg;
            if (spares == null && p.RepairKg > 0 && p.SparesKg < p.RepairKg && p0.SparesKg >= p0.RepairKg) spares = sols;
            if (brk == null && p.Broken > broken0)
            {
                // a part broke ahead: name the first one that was not broken at the start
                foreach (var (part, id, noSpares) in copy.BrokenNow())
                {
                    if (brokenAtStart.Contains((part, id))) continue;
                    brk = sols; brkPart = part; brkId = id; brkNoSpares = noSpares;
                    break;
                }
            }
            // runs the whole horizon: the spares trend wants its end
        }
        // a break carried through: the first harm clock that falls at or after it (what the broken part leads to)
        double? then = null; string? thenWhat = null;
        if (brk is { } bAt)
            foreach (var (at, what) in new[] { (air, airWhat), (water, "clean water runs dry"), (food, "food runs out"), (temp, tempWhat), (death, "first death") })
                if (at is { } x && x >= bAt && (then == null || x < then)) { then = x; thenWhat = what; }
        return new ForecastSnapshot
        {
            StartSol = start / sol, BreakThenSols = then, BreakThenWhat = thenWhat,
            HorizonSols = horizonSols,
            AirSols = air, AirWhat = airWhat, WaterSols = water, FoodSols = food, BatteryEmptySols = battery,
            BatteryMinFrac = minBat, DeathsAhead = copy.Dead - dead0,
            TempSols = temp, TempWhat = tempWhat, MinHomeK = minK, MaxHomeK = maxK,
            BreakSols = brk, BreakPart = brkPart, BreakBuildingId = brkId, BreakNoSpares = brkNoSpares,
            SparesOutSols = spares ?? (p0.RepairKg > 0 && p0.SparesKg < p0.RepairKg ? 0 : null),
            SparesStartKg = p0.SparesKg, SparesEndKg = sparesEnd, SparesRepairKg = p0.RepairKg,
        };
    }
}

using MarsColony.Data;
using MarsColony.Forecast;
using MarsColony.Plan;
using MarsColony.Sim;
using MarsColony.Snapshot;

namespace MarsColony.Host;

/// <summary>The one door to a running colony. Takes orders, steps time, hands out snapshots. Exposes no sim types.</summary>
public sealed class ColonyHost
{
    readonly Colony _colony;

    public GameData Data { get; }
    public ScenarioDef Scenario { get; }

    ColonyHost(GameData data, ScenarioDef scenario, Colony colony) { Data = data; Scenario = scenario; _colony = colony; }

    /// <summary>Loads data/ and a scenario. crew > 0 copies the scenario's sites until that many colonists have homes.</summary>
    public static ColonyHost Load(string dataDir, string scenarioPath, int crew = 0)
    {
        var data = Loader.Load(dataDir);
        var scen = Loader.LoadScenario(scenarioPath);
        return new ColonyHost(data, scen, Colony.Create(data, scen, crew));
    }

    public void Order(Order order) => _colony.Plan.Give(order);

    public void Step(int ticks = 1) { for (int i = 0; i < ticks; i++) _colony.Step(); }

    public ColonySnapshot Snapshot() => _colony.Snapshot();

    /// <summary>Runs the same tick ahead on a copy and reports the clocks. The colony itself does not move.</summary>
    public ForecastSnapshot Forecast(double horizonSols) => Forecaster.Run(_colony, horizonSols, Data.Crew.Need("co2_danger_kpa"));

    /// <summary>Copies the colony now; the job runs the copy ahead on any thread and leaves the colony alone.</summary>
    public Func<ForecastSnapshot> PrepareForecast(double horizonSols) => Forecaster.Prepare(_colony, horizonSols, Data.Crew.Need("co2_danger_kpa"));

    public long Tick => _colony.Tick;
    public double TimeS => _colony.TimeS;
    public double TickS => _colony.TickS;
    public double SolS => _colony.SolS;
    public int CrewCount => _colony.CrewCount;
    public int BuildingCount => _colony.BuildingCount;
}

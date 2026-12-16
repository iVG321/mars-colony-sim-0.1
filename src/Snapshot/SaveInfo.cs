namespace MarsColony.Snapshot;

/// <summary>
/// What a save file holds, read from its head without loading the colony: for the load list and Continue.
/// Problem is set when the file cannot be loaded (another format, other building data, not a save); the rest may then be empty.
/// </summary>
public sealed record SaveInfo
{
    public required int Format { get; init; }
    public string Scenario { get; init; } = "";      // the scenario file in data/scenarios
    public string ScenarioName { get; init; } = "";
    public int CrewTarget { get; init; }             // 0: the scenario's own crew; else copied sites up to this many
    public double Sol { get; init; }
    public double LocalHour { get; init; }
    public int Alive { get; init; }
    public int Crew { get; init; }
    public DateTime SavedUtc { get; init; }
    public string Shape { get; init; } = "";         // the building data it was made with, as counts and a hash
    public string? Problem { get; init; }
    public bool CanLoad => Problem == null;
}

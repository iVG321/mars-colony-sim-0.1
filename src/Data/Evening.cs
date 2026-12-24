namespace MarsColony.Data;

/// <summary>One thing the evening report can say (data/evening.json): what makes it true, and its lines, one a sol in turn. Plain: nothing light stands beside it.
/// Small: ordinary work, said when there is something else to say, and no reason by itself to call the sol anything but dull.</summary>
public sealed record EveningLines(string Id, IReadOnlyList<string> When, IReadOnlyList<string> Lines, bool Plain, bool Small);

/// <summary>HALE-9's evening report (data/evening.json): when it comes and goes, what counts as news, and every word of it.</summary>
public sealed class EveningDef
{
    public double Hour { get; init; } = 22;
    public double TillHour { get; init; } = 6;
    public double LateHour { get; init; } = 10;
    public double LeastShowS { get; init; } = 25;
    public double MournSols { get; init; }
    public double UpLeastKg { get; init; }
    public double UpLeastShare { get; init; }
    public double UpLeastMood { get; init; }
    public double BatteryFull { get; init; } = 1;
    public double ShipWithinSols { get; init; }
    public int GoalEverySols { get; init; } = 1;
    public IReadOnlyDictionary<string, string> Words { get; init; } = new Dictionary<string, string>();
    /// <summary>What to call a thing in a sentence whose name takes no "the".</summary>
    public IReadOnlyDictionary<string, string> Things { get; init; } = new Dictionary<string, string>();
    /// <summary>The stores worth saying are up, the best news first.</summary>
    public IReadOnlyList<string> Up { get; init; } = Array.Empty<string>();
    public IReadOnlyList<EveningLines> Events { get; init; } = Array.Empty<EveningLines>();
    public IReadOnlyList<EveningLines> Good { get; init; } = Array.Empty<EveningLines>();
    public IReadOnlyList<EveningLines> Next { get; init; } = Array.Empty<EveningLines>();
    public IReadOnlyList<string> Worry { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> WorryPeople { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> Dull { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> After { get; init; } = Array.Empty<string>();
    /// <summary>No data file, no report.</summary>
    public bool On => Dull.Count > 0;
}

namespace MarsColony.Snapshot;

/// <summary>Why a demand got less than it asked. Mirrors the solver's reasons, plus states that are not cuts.</summary>
public enum CutWhy { None, Short, BatteryFloor, StoreRate, MinLoad, InputShort }

/// <summary>One cut this tick. Rates are per second (W or kg/s).</summary>
public sealed record CutSnap(
    string BuildingId, string BuildingName, string Part, string Resource, string Band,
    double AskedPerS, double GotPerS, CutWhy Reason, CutWhy Cause, string? LimitResource);

public sealed record BuildingSnap(
    string Id, string Kind, string Name, string Site, string Band, int Bump,
    /// <summary>Least run share of its converters (1 = all running fully), or 1 with none.</summary>
    double Run, double Condition, bool WornOut, double PowerW,
    IReadOnlyList<PartRunSnap> Parts);

/// <summary>One converter of a building: how hard it ran (share of rated) and how hard it wanted to.</summary>
public sealed record PartRunSnap(string Name, double Run, double Want);

public sealed record StoreSnap(string Resource, string Name, double Level, double Capacity);

public sealed record AirSnap(string Site, double O2Kpa, double Co2Kpa, double N2Kpa, double VolumeM3);

public sealed record CrewSnap(int Alive, int Dead, double MinO2, double MinWater, double MinFood, double MinSleep, double MeanSleep);

public sealed record LedgerSnap(
    double MassStartKg, double MassNowKg, double MassVentedKg, double MassErrorKg,
    double EnergyGeneratedJ, double EnergyUsedJ, double EnergyLossJ, double EnergyStoredDeltaJ, double EnergyErrorJ,
    double EnergyCurtailedJ, IReadOnlyDictionary<string, double> VentedByLabel);

public sealed class ColonySnapshot
{
    public required long Tick { get; init; }
    public required double TimeS { get; init; }
    public required double Sol { get; init; }
    public required double LocalHour { get; init; }
    public required string[] Bands { get; init; }
    public required IReadOnlyList<BuildingSnap> Buildings { get; init; }
    public required IReadOnlyList<CutSnap> Cuts { get; init; }
    public required IReadOnlyList<StoreSnap> Stores { get; init; }
    public required IReadOnlyList<AirSnap> Air { get; init; }
    public required CrewSnap Crew { get; init; }
    public required LedgerSnap Ledger { get; init; }
    public required double BatteryFrac { get; init; }
    public required double GenerationW { get; init; }
    public required double LoadW { get; init; }
}

/// <summary>Clocks from running the same solver ahead on a copy. Null = not within the horizon.</summary>
public sealed class ForecastSnapshot
{
    public required double HorizonSols { get; init; }
    public double? AirSols { get; init; }
    public string? AirWhat { get; init; }
    public double? WaterSols { get; init; }
    public double? FoodSols { get; init; }
    public double? BatteryEmptySols { get; init; }
    public required double BatteryMinFrac { get; init; }
    public required int DeathsAhead { get; init; }
}

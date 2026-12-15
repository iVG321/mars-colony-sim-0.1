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
    IReadOnlyList<PartRunSnap> Parts)
{
    /// <summary>Centre in world metres (x east, y north), turn in degrees, half extents after the turn.</summary>
    public double X { get; init; }
    public double Y { get; init; }
    public double RotDeg { get; init; }
    public double HalfX { get; init; }
    public double HalfY { get; init; }
    public bool Indoor { get; init; }
    /// <summary>Switched off in the plan (the player's intent, not a cut).</summary>
    public bool Off { get; init; }
    public bool Switchable { get; init; }
    /// <summary>The band its bumpable parts sit in after the bump, or null if all of it is life support (locked on top).</summary>
    public string? BumpedBand { get; init; }
    /// <summary>What went in and out last tick, per part and resource. PerS: + made, - used (W or kg/s).</summary>
    public IReadOnlyList<FlowSnap> Flows { get; init; } = Array.Empty<FlowSnap>();
    /// <summary>Its own stores (not cabin air).</summary>
    public IReadOnlyList<StoreSnap> Stores { get; init; } = Array.Empty<StoreSnap>();
}

/// <summary>One flow of a building last tick. Vent: it left the colony under that label.</summary>
public sealed record FlowSnap(string Part, string Resource, double PerS, bool Vent);

public enum CrewDoing : byte { Sleeping, Indoors, Chore, Walking, WaitingLock, Dead }

/// <summary>
/// One colonist. Where they are: on a leg from (X0, Y0) at T0 to (X1, Y1) at T1 (sim seconds), a straight line,
/// so the view can place them at any moment between snapshots.
/// </summary>
public sealed record CrewMemberSnap(
    int Index, string Name, bool Alive, string HomeId, string AtId, string GoalId, CrewDoing Doing, bool Outside,
    double X0, double Y0, double T0, double X1, double Y1, double T1,
    double O2, double Water, double Food, double Sleep, string? AirlockId)
{
    public (double X, double Y) At(double timeS)
    {
        double span = T1 - T0;
        double f = span > 0 ? Math.Clamp((timeS - T0) / span, 0, 1) : 1;
        return (X0 + (X1 - X0) * f, Y0 + (Y1 - Y0) * f);
    }
}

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
    public required double TickS { get; init; }
    public required IReadOnlyList<CrewMemberSnap> Colonists { get; init; }
    /// <summary>The sun: elevation (deg, negative at night), azimuth (deg from north, clockwise), sunlight on flat ground (W/m2).</summary>
    public required double SunElevationDeg { get; init; }
    public required double SunAzimuthDeg { get; init; }
    public required double SunlightWm2 { get; init; }
    public required double BatteryCapacityJ { get; init; }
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

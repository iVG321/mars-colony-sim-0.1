namespace MarsColony.Snapshot;

/// <summary>A vehicle's pose: where it stands (sim metres, x east, y north) and which way its nose points (radians, from east, counter-clockwise).</summary>
public readonly record struct Pose(double X, double Y, double H);

/// <summary>A planned leg: samples every rules.step_m along it (reversing ones flagged), with the time (s) and battery energy (J) from its start.</summary>
public sealed class DrivePath
{
    public required double[] X { get; init; }
    public required double[] Y { get; init; }
    public required double[] H { get; init; }
    public required double[] T { get; init; }
    public required double[] E { get; init; }
    public required bool[] Rev { get; init; }
    /// <summary>Route points reached along it (a survey route's points), and whether it ends where it was asked to (false: it could not get through).</summary>
    public int Reached { get; init; }
    public bool Through { get; init; }
    /// <summary>Docked: it ends nose-in on a pad's bay.</summary>
    public bool Docks { get; init; }
    public int Count => X.Length;
    public double Duration => T.Length > 0 ? T[^1] : 0;
    public double Energy => E.Length > 0 ? E[^1] : 0;
    public double Length { get; init; }

    /// <summary>Where along the path at time t (seconds from its start): the sample index before it and the share to the next.</summary>
    public (int K, double F) At(double t)
    {
        if (T.Length == 0) return (0, 0);
        if (t <= 0) return (0, 0);
        if (t >= T[^1]) return (T.Length - 1, 0);
        int lo = 0, hi = T.Length - 1;
        while (hi - lo > 1) { int mid = (lo + hi) >> 1; if (T[mid] <= t) lo = mid; else hi = mid; }
        double span = T[hi] - T[lo];
        return (lo, span > 0 ? (t - T[lo]) / span : 0);
    }

    public Pose PoseAt(double t)
    {
        var (k, f) = At(t);
        if (k >= X.Length - 1) return new Pose(X[^1], Y[^1], H[^1]);
        double dh = Math.IEEERemainder(H[k + 1] - H[k], 2 * Math.PI);
        return new Pose(X[k] + (X[k + 1] - X[k]) * f, Y[k] + (Y[k + 1] - Y[k]) * f, H[k] + dh * f);
    }

    public double EnergyAt(double t)
    {
        var (k, f) = At(t);
        if (k >= E.Length - 1) return E.Length > 0 ? E[^1] : 0;
        return E[k] + (E[k + 1] - E[k]) * f;
    }

    public static readonly DrivePath Empty = new() { X = [], Y = [], H = [], T = [], E = [], Rev = [], Through = true };
}

/// <summary>A vehicle's trip: none, a drawn survey route (then home), a spot (right click: drive there and wait), home.</summary>
public enum VehicleTrip : byte { None, Survey, Go, Home, Haul, Park }

/// <summary>The last word on a vehicle's trip.</summary>
public enum VehicleWord : byte { None, TurnedBackBattery, Blocked, Done, TurnedBackFlare }

/// <summary>
/// One vehicle (vehicles step 3): a building on wheels. Where it stands and which way it points (sim metres, radians from east, CCW), its
/// battery (J), its driver, its trip and route. While it moves, Path is its planned leg (shared, never changed), started at PathStartS (sim
/// seconds): the view places it at any moment between snapshots with Path.PoseAt(now - PathStartS). Reach: how far out (and back, keeping the
/// reserve) its charge takes it, and how far out and back before dark from now (m); the route card's ring is the smaller.
/// </summary>
public sealed record VehicleSnap(string Id, string Kind, string Name, string Site, double X, double Y, double Heading, string Status, double ChargeJ, double CapacityJ)
{
    public int DriverIndex { get; init; } = -1;
    public string? DriverName { get; init; }
    public bool Aboard { get; init; }
    public bool HasSeat { get; init; }
    /// <summary>Its ground radar's strip either side of its tracks (m), 0 without one.</summary>
    public double Radar { get; init; }
    public double[] Route { get; init; } = Array.Empty<double>();
    public VehicleTrip Trip { get; init; }
    public bool Moving { get; init; }
    public bool Docked { get; init; }
    public string? PadId { get; init; }
    public DrivePath? Path { get; init; }
    public double PathStartS { get; init; }
    public double ArriveS { get; init; } = double.NaN;
    public double ReachBatteryM { get; init; }
    public double ReachDarkM { get; init; }
    public double ToDarkS { get; init; }
    public double OdometerM { get; init; }
    public double HomeX { get; init; }
    public double HomeY { get; init; }
    public string Model { get; init; } = "";
    public double LengthM { get; init; }
    public double WidthM { get; init; }
    public VehicleWord Last { get; init; }
    /// <summary>Its cargo (a trailer's load, kg) and what it holds at most; 0 and 0 without a cargo part.</summary>
    public double CargoKg { get; init; }
    public double CargoCapKg { get; init; }
    /// <summary>On a haul: the building it loads at and the one it tips at (ids), else null.</summary>
    public string? HaulFrom { get; init; }
    public string? HaulTo { get; init; }
    public double ChargeFrac => CapacityJ > 0 ? ChargeJ / CapacityJ : 1;
    /// <summary>Where it is at sim time t (between snapshots): on its leg if it moves, else where it stands.</summary>
    public Pose PoseAt(double t) => Moving && Path is { Count: > 0 } p ? p.PoseAt(t - PathStartS) : new Pose(X, Y, Heading);
}

/// <summary>A drawn route's cost for the route card: length (m), time (s), battery left after it (share of a full one), and whether that keeps
/// the reserve, whether it is home before dark, whether it gets through, how many of its points it reaches; the planned path to draw.</summary>
public sealed record RouteCostSnap(bool Ok, double LengthM, double DurationS, double BatteryLeftFrac, bool KeepsReserve, bool BeforeDark, bool Through, int Reached, DrivePath? Path)
{
    public double ToDarkS { get; init; }
    public double BackSol { get; init; }
    public static readonly RouteCostSnap None = new(false, 0, 0, 1, true, true, true, 0, null);
}

/// <summary>The faint tracks every vehicle left: points (x, y) every rules.track_spacing_m, oldest first. Version grows with every point.</summary>
public sealed record TracksSnap(int Version, double[] Points);

/// <summary>Where a known site stands: not begun or left half done, a vehicle on its way, its driver at work, what came of it aboard, brought home.</summary>
public enum SiteState : byte { Open, OnTheWay, Working, Aboard, Home }

/// <summary>A known site (data/expeditions.json): where it lies (sim metres), the suited work done of what it takes (s), and what it brings.</summary>
public sealed record ExpeditionSnap(string Id, string Label, string Words, double X, double Y, SiteState State, double DoneS, double WorkS, double HomeSol)
{
    /// <summary>The vehicle on its way there, there, or carrying it home.</summary>
    public string? VehicleId { get; init; }
    public int Samples { get; init; }
    public double Pays { get; init; }
    public IReadOnlyList<(string Resource, double Kg)> Gives { get; init; } = Array.Empty<(string, double)>();
    public string Model { get; init; } = "";
    /// <summary>The sol Earth's orbiter showed it (0: known from the start).</summary>
    public double KnownSol { get; init; }
}

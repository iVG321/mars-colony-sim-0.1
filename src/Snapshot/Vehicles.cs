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
    /// <summary>How fast it goes at each sample (m/s), so it speeds up and brakes between them too; empty: each step at one speed.</summary>
    public double[] V { get; init; } = Array.Empty<double>();
    /// <summary>Route points reached along it (a survey route's points), and whether it ends where it was asked to (false: it could not get through).</summary>
    public int Reached { get; init; }
    /// <summary>Per route point: the sample of the path at which it was gone by, -1 if the leg passes it by out of reach.</summary>
    public int[] PassedAt { get; init; } = Array.Empty<int>();
    public bool Through { get; init; }
    /// <summary>Route points it leaves out: in the rocks, over a rim, or with no way there.</summary>
    public int Missed => PassedAt.Length - Reached;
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
        double f = span > 0 ? (t - T[lo]) / span : 0;
        // between two samples it gains or loses speed evenly: the share of the way, not of the time
        if (V.Length == T.Length && V[lo] + V[hi] > 1e-9) f = (2 * V[lo] * f + (V[hi] - V[lo]) * f * f) / (V[lo] + V[hi]);
        return (lo, f);
    }

    /// <summary>The sample nearest to (x, y), the first of them if it goes by twice.</summary>
    public int Nearest(double x, double y)
    {
        int best = 0; double bd = double.MaxValue;
        for (int k = 0; k < X.Length; k++)
        {
            double d = (X[k] - x) * (X[k] - x) + (Y[k] - y) * (Y[k] - y);
            if (d < bd - 1e-9) { bd = d; best = k; }
        }
        return best;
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
}

/// <summary>A vehicle's trip: none, a drawn survey route (then home), a spot (right click: drive there and wait), home.</summary>
public enum VehicleTrip : byte { None, Survey, Go, Home, Haul, Park }

/// <summary>The last word on a vehicle's trip.</summary>
public enum VehicleWord : byte { None, TurnedBackBattery, Blocked, Done, TurnedBackFlare, PointsMissed }

/// <summary>
/// One vehicle (vehicles step 3): a building on wheels. Where it stands and which way it points (sim metres, radians from east, CCW), its
/// battery (J), its driver, its trip and route. While it moves, Path is its planned leg (shared, never changed), started at PathStartS (sim
/// seconds): the view places it at any moment between snapshots with Path.PoseAt(now - PathStartS). Reach: how far out (and back, keeping the
/// reserve) its charge takes it, and how far out and back before dark from now (m); the route card's ring is the smaller.
/// </summary>
public sealed record VehicleSnap(string Id, string Kind, string Name, double X, double Y, double Heading, string Status, double ChargeJ, double CapacityJ)
{
    /// <summary>The tank its riders' suits drink from (kg).</summary>
    public double O2Kg { get; init; }
    public double O2CapKg { get; init; }
    /// <summary>The find it has people drilling at, or on the way to (their index), -1 none.</summary>
    public int HolesAt { get; init; } = -1;
    public int DriverIndex { get; init; } = -1;
    public string? DriverName { get; init; }
    public bool Aboard { get; init; }
    /// <summary>Its driver, or somebody who rode along, is out of the seat and at work beside it (Sim/Rides.cs).</summary>
    public bool DriverOut { get; init; }
    public bool RidersOut { get; init; }
    public bool HasSeat { get; init; }
    /// <summary>Seats, the driver's counted; who rides along now; whether it levels ground, and whether they sit in a closed cabin.</summary>
    public int Seats { get; init; }
    public int[] Riders { get; init; } = Array.Empty<int>();
    public string[] RiderNames { get; init; } = Array.Empty<string>();
    public bool Blade { get; init; }
    public bool Cabin { get; init; }
    /// <summary>The share of a flare's dose that reaches the people in the cabin while it drives (1 with no cabin).</summary>
    public double CabinFlareShare { get; init; } = 1;
    /// <summary>Its ground radar's strip either side of its tracks (m), 0 without one.</summary>
    public double Radar { get; init; }
    /// <summary>At home with a radar: how far it would have to reach for the nearest orbital hint nobody has settled (m), infinity with none left.</summary>
    public double OpenHintM { get; init; } = double.PositiveInfinity;
    /// <summary>It goes on surveying by itself (the plan's standing order).</summary>
    public bool KeepSurvey { get; init; }
    public double[] Route { get; init; } = Array.Empty<double>();
    public VehicleTrip Trip { get; init; }
    public bool Moving { get; init; }
    public bool Docked { get; init; }
    public string? PadId { get; init; }
    public DrivePath? Path { get; init; }
    public double PathStartS { get; init; }
    public double ArriveS { get; init; } = double.NaN;
    /// <summary>The dark does not stop it (no driver, no need of the sun).</summary>
    public bool DrivesAtNight { get; init; }
    public double ReachBatteryM { get; init; }
    public double ReachDarkM { get; init; }
    public double ToDarkS { get; init; }
    /// <summary>Tomorrow: the daylight a driver has (s), and how far out it gets and back again on its charge by then (full on a pad) and before dark.</summary>
    public double DayS { get; init; }
    public double DawnBatteryM { get; init; }
    public double DawnDarkM { get; init; }
    /// <summary>The trip it has waits for first light.</summary>
    public bool WaitsForLight { get; init; }
    /// <summary>A trip given to it now would wait for first light: it is dark, and nobody is aboard.</summary>
    public bool WaitsForNext => ToDarkS <= 0 && HasSeat && !DrivesAtNight && !Aboard;
    public double OdometerM { get; init; }
    /// <summary>The pad it belongs to (a building's id).</summary>
    public string HomePad { get; init; } = "";
    public double HomeX { get; init; }
    public double HomeY { get; init; }
    public string Model { get; init; } = "";
    public double LengthM { get; init; }
    public double WidthM { get; init; }
    public VehicleWord Last { get; init; }
    /// <summary>Its cargo (a trailer's load, kg) and what it holds at most; 0 and 0 without a cargo part.</summary>
    public double CargoKg { get; init; }
    public double CargoCapKg { get; init; }
    /// <summary>What most of the load is (resource id and name), or null when empty.</summary>
    public string? CargoRes { get; init; }
    public string? CargoName { get; init; }
    /// <summary>Why it is not out on a haul or a field job though something out there waits for it, or null.</summary>
    public string? Waits { get; init; }
    public bool KeepsToTracks { get; init; }
    /// <summary>The share of the leg it drives that runs on a compacted track or a road (NaN: not driving, or no worn ground yet).</summary>
    public double TrackShare { get; init; } = double.NaN;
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
    /// <summary>Worked out for tomorrow: it leaves at first light.</summary>
    public bool Morning { get; init; }
    /// <summary>The share of it on a compacted track or a road.</summary>
    public double TrackShare { get; init; }
    /// <summary>It gets there and back in time with its reserve.</summary>
    public bool Fits => BeforeDark && KeepsReserve && Through;
    public static readonly RouteCostSnap None = new(false, 0, 0, 1, true, true, true, 0, null);
}

/// <summary>The faint tracks every vehicle left: points (x, y) every rules.track_spacing_m, oldest first, and the last sols' of them with their times. Version grows with every point.</summary>
public sealed record TracksSnap(int Version, double[] Points, TrackMark[] Marks);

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
}

/// <summary>Ground trodden by boots round the base (Sim/Footpaths.cs): from its north-west corner (X0, Y1), a byte a cell of CellM, W by D, rows going
/// south: 85 a level (1 prints, 2 a path, 3 a road), smooth between. Never changed once made; a new one about once an hour.</summary>
public sealed record FootSnap(int Version, double X0, double Y1, double CellM, int W, int D, byte[] Level);

/// <summary>
/// Ground worn by wheels, as graded last (Sim/Roads.cs): a stage per wear cell (0 loose, 1 wheel prints, 2 a compacted track, 3 a road) and
/// the highest stage in each cell of the coarse driving grid. Never changed once made (a new one each time the grading changes a cell), so the
/// planner, the route card and the view share it.
/// </summary>
public sealed class RoadsSnap
{
    public required int Version { get; init; }
    public required double X0 { get; init; }
    public required double Y1 { get; init; }
    public required double CellM { get; init; }
    public required int W { get; init; }
    public required int D { get; init; }
    public required byte[] Stage { get; init; }
    public required double CoarseM { get; init; }
    public required int CW { get; init; }
    public required int CD { get; init; }
    public required byte[] Coarse { get; init; }
    /// <summary>Metres of ground at each stage or over it, along the wheels (cells times their size), for the cards: [1] prints, [2] track, [3] road.</summary>
    public required double[] LengthM { get; init; }

    public int StageAt(double x, double y)
    {
        int i = (int)Math.Floor((x - X0) / CellM), j = (int)Math.Floor((Y1 - y) / CellM);
        return i < 0 || j < 0 || i >= W || j >= D ? 0 : Stage[i + j * W];
    }

    /// <summary>The share of a path's length on ground of this stage or better.</summary>
    public double ShareOn(DrivePath p, int stage)
    {
        double on = 0, all = 0;
        for (int k = 1; k < p.Count; k++)
        {
            double d = Math.Sqrt((p.X[k] - p.X[k - 1]) * (p.X[k] - p.X[k - 1]) + (p.Y[k] - p.Y[k - 1]) * (p.Y[k] - p.Y[k - 1]));
            all += d; if (StageAt(p.X[k], p.Y[k]) >= stage) on += d;
        }
        return all > 0 ? on / all : 0;
    }
}

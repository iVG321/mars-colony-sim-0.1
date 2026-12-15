namespace MarsColony.Data;

/// <summary>The 12 parts of ARCHITECTURE.md section 2.</summary>
public enum PartType { Converter, Generator, Store, Conduit, AirVolume, Heat, Shield, Place, WorkSeat, Wear, Sensor, Drive }

public enum ResourceKind { Energy, Mass, Gas }

public sealed class ResourceDef
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required ResourceKind Kind { get; init; }
    /// <summary>kg/mol, gases only.</summary>
    public double MolarMass { get; init; }
}

/// <summary>A rate of one resource: per second in SI (W for energy, kg/s for mass). A vent output names its label in Vent and has Resource null.</summary>
public readonly record struct Flow(string? Resource, string? Vent, double PerSecond);

public sealed class PartDef
{
    public required PartType Type { get; init; }
    public string? Name { get; init; }
    public string? Law { get; init; }
    /// <summary>Band name given by the part itself, or null for the family band.</summary>
    public string? Band { get; init; }
    public string? Resource { get; init; }
    public string? Serves { get; init; }
    /// <summary>Plain numbers of the part, by key, as written (units in the key).</summary>
    public required IReadOnlyDictionary<string, double> Num { get; init; }
    public IReadOnlyList<Flow> In { get; init; } = Array.Empty<Flow>();
    public IReadOnlyList<Flow> Out { get; init; } = Array.Empty<Flow>();

    public double Get(string key, double fallback) => Num.TryGetValue(key, out var v) ? v : fallback;
    public double Need(string key) => Num.TryGetValue(key, out var v) ? v : throw new DataException($"part {Type} {Name} is missing '{key}'");
}

public sealed class SpecialDef
{
    public required string Kind { get; init; }
    public required IReadOnlyDictionary<string, double> Num { get; init; }
    public double Need(string key) => Num.TryGetValue(key, out var v) ? v : throw new DataException($"special {Kind} is missing '{key}'");
}

public sealed class BuildingDef
{
    public required string Id { get; init; }
    public required string Family { get; init; }
    /// <summary>Header: for placing, building and drawing. The solver never reads it.</summary>
    public required string Name { get; init; }
    public required string Source { get; init; }
    /// <summary>Header: footprint in metres (width along x, depth along y before turning) and the 3D model's name.</summary>
    public double FootprintW { get; init; } = 1;
    public double FootprintD { get; init; } = 1;
    public string Model { get; init; } = "";
    public required IReadOnlyList<PartDef> Parts { get; init; }
    public SpecialDef? Special { get; init; }
}

public sealed class StoreTarget
{
    public double? FillToKpa, DrainToKpa, FillToFrac, DrainToKg;
}

public sealed class Spine
{
    public required string[] Bands { get; init; }
    public required int BumpBands { get; init; }
    /// <summary>Battery reserve floor per band index, as a share of capacity.</summary>
    public required double[] ReserveFloor { get; init; }
    public required double MinLoadDefault { get; init; }
    public required IReadOnlyDictionary<string, string> FamilyBand { get; init; }
    public required IReadOnlyDictionary<string, string> BandOf { get; init; }
    public required IReadOnlyDictionary<string, StoreTarget> StoreTargets { get; init; }

    public int BandIndex(string band)
    {
        int i = Array.IndexOf(Bands, band);
        return i >= 0 ? i : throw new DataException($"unknown band '{band}'");
    }
}

public sealed class CrewDef
{
    public required IReadOnlyDictionary<string, double> Num { get; init; }
    public required string[] FirstNames { get; init; }
    public required string[] LastNames { get; init; }
    public double Need(string key) => Num.TryGetValue(key, out var v) ? v : throw new DataException($"crew.json is missing '{key}'");
}

public sealed class PlacedBuilding
{
    public required string Kind { get; init; }
    public required string Id { get; init; }
    public required IReadOnlyDictionary<string, double> Start { get; init; }
    /// <summary>Where it stands: its centre in metres from the site's origin, and its turn in degrees (0, 90, 180, 270).</summary>
    public double X { get; init; }
    public double Y { get; init; }
    public double Rot { get; init; }
}

public sealed class SiteDef
{
    public required string Id { get; init; }
    public double X { get; init; }
    public double Y { get; init; }
    public required IReadOnlyList<PlacedBuilding> Buildings { get; init; }
}

public sealed record LinkDef(string Kind, string From, string To);

public sealed record ScriptLine(string Order, string Target, double EverySols);

public sealed class ScaleDef
{
    public required string[] ExtraPerSite { get; init; }
    public required string Link { get; init; }
    public double SpacingM { get; init; }
    /// <summary>Where each extra building stands at its copy, as (x, y) metres from the site's origin, in ExtraPerSite order.</summary>
    public IReadOnlyList<(double X, double Y)> ExtraAt { get; init; } = Array.Empty<(double, double)>();
}

public sealed class ScenarioDef
{
    public required string Name { get; init; }
    public required int CrewPerSite { get; init; }
    public required IReadOnlyList<SiteDef> Sites { get; init; }
    public required IReadOnlyList<LinkDef> Links { get; init; }
    public required IReadOnlyList<ScriptLine> Script { get; init; }
    public ScaleDef? Scale { get; init; }
}

/// <summary>Everything loaded from data/.</summary>
public sealed class GameData
{
    public required Spine Spine { get; init; }
    public required IReadOnlyDictionary<string, ResourceDef> Resources { get; init; }
    public required IReadOnlyDictionary<string, double> Laws { get; init; }
    public required CrewDef Crew { get; init; }
    public required IReadOnlyDictionary<string, BuildingDef> Buildings { get; init; }

    public double Law(string key) => Laws.TryGetValue(key, out var v) ? v : throw new DataException($"laws.json is missing '{key}'");
}

public sealed class DataException(string message) : Exception(message);

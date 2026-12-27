namespace MarsColony.Data;

/// <summary>What HALE-9's album goes by (data/album.json, rules).</summary>
public sealed class AlbumRules
{
    public int Width { get; init; } = 1200;
    public int Height { get; init; } = 800;
    public double Sharp { get; init; } = 1;
    public double Jpg { get; init; } = 0.9;
    public int MostPrints { get; init; } = 60;
    public int MostAlbums { get; init; } = 12;
    public double LookEveryS { get; init; } = 0.3;
    public int Tries { get; init; } = 3;
    public double Good { get; init; } = 0.7;
    public double Enough { get; init; } = 0.5;
    public double GapH { get; init; } = 1.5;
    public double CardS { get; init; } = 6;
    /// <summary>How many sides a look round keeps, and how far under the best score one may be and still be picked by the colony's seed.</summary>
    public int Angles { get; init; } = 6;
    public double AngleSlack { get; init; }
    /// <summary>A print darker or brighter than this on the whole, or flatter, is thrown away (0 to 1).</summary>
    public double DarkMean { get; init; }
    public double BrightMean { get; init; } = 1;
    public double LeastContrast { get; init; }
}

/// <summary>How a picture is taken (data/album.json, shots): what each number means is said there.</summary>
public sealed record ShotDef(string Id, double Fill, double Fov, IReadOnlyList<double> Pitch, double SunLow, double SunHigh, string Light, int People, int Want)
{
    public double Dust { get; init; } = 1;
    public double LeastDust { get; init; }
    public double Blur { get; init; }
}

/// <summary>A moment worth a picture (data/album.json, moments): what starts it, what it is of, how long it may wait, what HALE-9 writes.</summary>
public sealed record MomentDef(string Id, IReadOnlyList<string> When, IReadOnlyList<string> About, ShotDef Shot, double WaitH, double Keep, string Title, IReadOnlyList<string> Lines)
{
    /// <summary>"crew" or "newcomers": lined up in front of it. Null: as they are.</summary>
    public string? Posed { get; init; }
    /// <summary>Sols before the same moment counts again. Negative: once a colony.</summary>
    public double GapSols { get; init; } = -1;
    /// <summary>Always from the first one's spot.</summary>
    public bool Series { get; init; }
}

public sealed record AlbumDef(AlbumRules Rules, IReadOnlyList<MomentDef> Moments)
{
    public static readonly AlbumDef None = new(new AlbumRules(), Array.Empty<MomentDef>());
}

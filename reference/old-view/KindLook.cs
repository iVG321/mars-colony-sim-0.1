using MarsColony.Core.Data;

namespace MarsColony.Game.View;

/// What the view draws for a kind, read from the kind's "view" group in devices.json: the model's height, art routine, far-zoom icon, colours,
/// build-menu letter, panel role, overlay tags and the few behaviour flags the view needs.
public static class KindLook
{
    private static DataSet? _devices;

    public static void Bind(DataSet devices) => _devices = devices;

    private static bool Has(string kind, string key) => _devices is { } d && d.Has($"{kind}.view.{key}");

    private static DataValue Value(string kind, string key) => _devices!.Get($"{kind}.view.{key}");

    public static string? Text(string? kind, string key) => kind is not null && Has(kind, key) ? Value(kind, key).Text() : null;

    public static bool Flag(string? kind, string key) => kind is not null && Has(kind, key) && Value(kind, key).Bool();

    private static double? Number(string kind, string key, string unit) => Has(kind, key) ? Value(kind, key).Number(unit) : null;

    private static double[]? Numbers(string kind, string key) => Has(kind, key) ? Value(kind, key).Numbers("1") : null;

    public static bool MarsGlass(string kind) => _devices is { } d && d.Has($"{kind}.cover_transmission") && d.Get($"{kind}.cover_transmission").Number("1") < 1.0;

    public static bool MakesO2(string kind) => _devices is { } d && d.Has($"{kind}.process.outputs.o2");

    public static bool Makes(string kind, string resource) => _devices is { } d && d.Has($"{kind}.process.outputs.{resource}");

    public static float? RotorRadiusM(string kind) => _devices is { } d && d.Has($"{kind}.rotor_radius") ? (float)d.Get($"{kind}.rotor_radius").Number("m") : null;

    /// Wind tiers (2026-12-09): a turbine's hub height (devices.json hub_height), so the tower stands as tall as the sim's hub.
    public static float? HubHeightM(string kind) => _devices is { } d && d.Has($"{kind}.hub_height") ? (float)d.Get($"{kind}.hub_height").Number("m") : null;

    /// Wind tiers: the look tier a kind draws at (view.look_tier): the wind turbine's refit and plant draw the T2 and T3 towers.
    public static int LookTier(string kind) => (int)(Number(kind, "look_tier", "1") ?? 1);

    public static float HeightM(string kind) => (float)(Number(kind, "height", "m") ?? 1.0);

    public static float LabelHeightM(string kind) => (float)(Number(kind, "label_height", "m") ?? HeightM(kind));

    public static string Model(string kind) => Text(kind, "model") ?? "plain";

    public static string Icon(string kind) => Text(kind, "icon") ?? "dot";

    public static int RenderPriority(string kind) => (int)(Number(kind, "render_priority", "1") ?? 6);

    public static double[]? StructureColour(string kind) => Numbers(kind, "structure_colour");

    public static double[]? TierBand(string kind) => Numbers(kind, "tier_band");

    public static double[]? Swatch(string kind) => Numbers(kind, "swatch");

    public static float Lighten(string kind, string key) => (float)(Number(kind, key, "1") ?? 0.0);


    public static string MenuGroup(string kind) => Text(kind, "menu_group") ?? "";

    public static string? Article(string kind) => Text(kind, "article");

    public static int? LocationRank(string location) => Number(location, "location_rank", "1") is { } r ? (int)r : null;

    public static string? PowerRate(string? kind) => Text(kind, "power_rate");

    public static string? AirRate(string? kind) => Text(kind, "air_rate");

    public static string? LabelGroup(string? kind) => Text(kind, "label_group");

    public static string? Activity(string? kind) => Text(kind, "activity");

    public static string? Panel(string kind) => Text(kind, "panel");

    public static bool SharesCabinAir(string? kind) => Flag(kind, "shares_cabin_air");

    public static bool LabelBelow(string? kind) => Flag(kind, "label_below");

    public static bool Hatch(string? kind) => Flag(kind, "hatch");

    public static bool Pad(string? kind) => Flag(kind, "pad");

    public static bool TankFarm(string? kind) => Flag(kind, "tank_farm");
}

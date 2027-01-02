using System.Text.Json;

namespace MarsColony.View;

/// <summary>The console's own measures, from data/console.json: how high and wide its parts are at a window's size, the widest reading each display
/// is made for, and the everyday words the Build tab's search knows.</summary>
public static class ConsoleLook
{
    public sealed record StripLook(int Value, int Label, int Unit, float Pad, float Speed, float Gap, bool PartUnits, bool SkyStacked);

    static readonly JsonElement Root = Read();
    static JsonElement Read()
    {
        string dir = MarsColony.Data.Loader.FindDataDir(ProjectSettings.GlobalizePath("res://"));
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(dir, "console.json")));
        return doc.RootElement.Clone();
    }

    /// <summary>The smallest window, in the interface's own pixels, a bigger interface scale may leave.</summary>
    public static readonly Vector2 LeastWindow = new(Root.GetProperty("window").GetProperty("least")[0].GetSingle(), Root.GetProperty("window").GetProperty("least")[1].GetSingle());

    static readonly Vector2[] _stripHigh = Points("strip", "high"), _haleWide = Points("hale", "wide"), _haleHigh = Points("hale", "high"), _deckHigh = Points("deck", "high");
    static Vector2[] Points(string part, string key) => Root.GetProperty(part).GetProperty(key).EnumerateArray().Select(p => new Vector2(p[0].GetSingle(), p[1].GetSingle())).ToArray();

    /// <summary>On the straight lines between the points, held at both ends.</summary>
    static float At(Vector2[] points, float x)
    {
        for (int i = 1; i < points.Length; i++)
            if (x <= points[i].X) return Mathf.Round(Mathf.Lerp(points[i - 1].Y, points[i].Y, Mathf.Clamp(Mathf.InverseLerp(points[i - 1].X, points[i].X, x), 0, 1)));
        return points[^1].Y;
    }

    public static float StripHigh(Vector2 view) => At(_stripHigh, view.Y);
    public static float HaleWide(Vector2 view) => At(_haleWide, view.X);
    public static float HaleHigh(Vector2 view) => At(_haleHigh, view.Y);
    public static float DeckHigh(Vector2 view) => At(_deckHigh, view.Y);

    /// <summary>The widest reading a display is made for, and its unit.</summary>
    public static readonly IReadOnlyDictionary<string, (string Value, string Unit)> Widest = Root.GetProperty("strip").GetProperty("cells").EnumerateObject()
        .ToDictionary(p => p.Name, p => (p.Value.GetProperty("widest").GetString()!, p.Value.GetProperty("unit").GetString()!), StringComparer.Ordinal);

    public static readonly IReadOnlyList<StripLook> StripLooks = Root.GetProperty("strip").GetProperty("looks").EnumerateArray().Select(l => new StripLook(
        l.GetProperty("value").GetInt32(), l.GetProperty("label").GetInt32(), l.GetProperty("unit").GetInt32(), l.GetProperty("pad").GetSingle(), l.GetProperty("speed").GetSingle(),
        l.GetProperty("gap").GetSingle(), l.GetProperty("part_units").GetBoolean(), l.TryGetProperty("sky_stacked", out var ss) && ss.GetBoolean())).ToList();

    /// <summary>The displays that light up for a moment when their number changes, and for how long (s).</summary>
    public static readonly IReadOnlySet<string> FlashCells = Root.GetProperty("strip").GetProperty("flash").GetProperty("cells").EnumerateArray().Select(x => x.GetString()!).ToHashSet();
    public static readonly float FlashS = Root.GetProperty("strip").GetProperty("flash").GetProperty("s").GetSingle();
    public static readonly IReadOnlyList<string> StripLeaveOut = Root.GetProperty("strip").GetProperty("leave_out").EnumerateArray().Select(x => x.GetString()!).ToList();

    /// <summary>How the weather display shows a sky.</summary>
    public sealed record SkyLook(string Word, string Sign, Color Ink);
    static readonly JsonElement Weather = Root.GetProperty("weather");
    public static readonly string[] SkySmall = Weather.GetProperty("widest_small").EnumerateArray().Select(x => x.GetString()!).ToArray();
    public static readonly float SkySign = Weather.GetProperty("sign").GetSingle();
    public static readonly IReadOnlyDictionary<string, SkyLook> Skies = Weather.GetProperty("states").EnumerateObject()
        .ToDictionary(p => p.Name, p => new SkyLook(p.Value.GetProperty("word").GetString()!, p.Value.GetProperty("sign").GetString()!, new Color(p.Value.GetProperty("ink").GetString()!)), StringComparer.Ordinal);

    /// <summary>The roofs' key in each of its three states, in the order of <see cref="RoofsAre"/>.</summary>
    public static readonly (string Label, string Tip)[] Roofs = new[] { "auto", "on", "off" }.Select(k => Root.GetProperty("roofs").GetProperty(k)).Select(r => (r.GetProperty("label").GetString()!, r.GetProperty("tip").GetString()!)).ToArray();

    // the build menu's arrows
    static readonly Vector2[] _arrowWide = Points("build", "arrow_wide");
    public static float ArrowWide(float strip) => At(_arrowWide, strip);
    public static readonly int ArrowPx = Root.GetProperty("build").GetProperty("arrow_px").GetInt32(), ArrowCountPx = Root.GetProperty("build").GetProperty("arrow_count_px").GetInt32();

    // the meters' lights (LedMeter.cs) and the light behind the dark displays (SunkDisplay.cs)
    static readonly JsonElement LedData = Root.GetProperty("led"), Behind = Root.GetProperty("backlight");
    static LedLines LedLinesOf(string run, bool highIsBad) => new(LedData.GetProperty(run).GetProperty("amber").GetDouble(), LedData.GetProperty(run).GetProperty("red").GetDouble(), 0, highIsBad);
    public static readonly LedLines LedLevel = LedLinesOf("level", false), LedLoad = LedLinesOf("load", true);
    /// <summary>The strips of a colonist's card: the lines of each need, and what the strips have in common.</summary>
    public static readonly IReadOnlyDictionary<string, LedLines> LedNeeds = LedData.GetProperty("needs").EnumerateObject().ToDictionary(p => p.Name, p => new LedLines(p.Value.GetProperty("amber").GetDouble(), p.Value.GetProperty("red").GetDouble(),
        p.Value.TryGetProperty("flash", out var f) ? f.GetDouble() : 0, p.Value.TryGetProperty("high_is_bad", out var up) && up.GetBoolean()));
    public static readonly (int Lamps, float Unlit, float FlashS, float LitS, float Dim) LedStrip = ((int)LedF("strip", "lamps"), LedF("strip", "unlit"), LedF("strip", "flash_s"), LedF("strip", "flash_lit_s"), LedF("strip", "flash_dim"));
    public static readonly double LedSlack = LedData.GetProperty("slack").GetDouble();
    public static readonly Color[] LedInks = new[] { "calm", "good", "low", "bad" }.Select(k => new Color(LedData.GetProperty("inks").GetProperty(k).GetString()!)).ToArray();
    /// <summary>One lamp of a bar, the bulb in it and how that warms and cools (data/console.json "led": lamp, light, bulb).</summary>
    public sealed record LampLook(float Long, float Gap, float High, float UpHigh, float UpGap, float UnderHigh, float Rim, float BarMost, float BarLeast,
        float Edge, float Core, float CoreWide, float Unlit, float Spill, float SpillPx, float UpS, float DownS, Color Ember, float EmberShare);
    static float LedF(string part, string key) => LedData.GetProperty(part).GetProperty(key).GetSingle();
    public static readonly LampLook Lamp = new(LedF("lamp", "long"), LedF("lamp", "gap"), LedF("lamp", "high"), LedF("lamp", "up_high"), LedF("lamp", "up_gap"), LedF("lamp", "under_high"), LedF("lamp", "rim"),
        LedF("lamp", "bar_most"), LedF("lamp", "bar_least"), LedF("light", "edge"), LedF("light", "core"), LedF("light", "core_wide"), LedF("light", "unlit"), LedF("light", "spill"), LedF("light", "spill_px"),
        LedF("bulb", "up_s"), LedF("bulb", "down_s"), new Color(LedData.GetProperty("bulb").GetProperty("ember").GetString()!), LedF("bulb", "ember_share"));
    static readonly JsonElement CardData = Root.GetProperty("card");
    static float CardF(string key) => CardData.GetProperty(key).GetSingle();
    /// <summary>The grid of the card: every panel keeps to it, so their edges line up.</summary>
    public static readonly CardLook Card = new(CardF("side"), CardF("top"), CardF("foot"), CardF("title"), CardF("first"), CardF("head"), CardF("last_wide"), CardF("last_wide_small"), CardF("last_most"), CardF("lone_most"), CardF("frame"), CardF("out"), CardF("cut"), CardF("inset"), CardF("arm"), CardF("notch"), CardF("hazard"));
    static readonly JsonElement ResearchData = Root.GetProperty("research");
    static float ResearchF(string key) => ResearchData.GetProperty(key).GetSingle();
    static Vector2 ResearchV(string key) => new(ResearchData.GetProperty(key)[0].GetSingle(), ResearchData.GetProperty(key)[1].GetSingle());
    public static readonly ResearchLook Research = new(ResearchV("page"), ResearchV("tile"), ResearchF("picture"), ResearchF("plate"), ResearchF("name"), ResearchF("word"), ResearchF("head"), ResearchF("need"), ResearchF("gap"), ResearchF("line"),
        ResearchData.GetProperty("frame").GetProperty("quick").GetSingle(), ResearchData.GetProperty("frame").GetProperty("long").GetSingle(), ResearchData.GetProperty("frame").GetProperty("self").GetSingle(), ResearchF("quick_h"));
    static readonly JsonElement SeatData = Root.GetProperty("seats");
    static float SeatF(string key) => SeatData.GetProperty(key).GetSingle();
    static Color SeatInk(string key) => new(SeatData.GetProperty("inks").GetProperty(key).GetString()!);
    /// <summary>The Workers panel's keys (SeatBoard.cs).</summary>
    public static readonly SeatLook Seats = new(SeatF("most_high"), SeatF("big_shape"), SeatF("small_shape"), SeatF("gap"), SeatF("between"), SeatF("frame"), SeatF("words_from"), SeatF("name_wide"), SeatF("lone_wide"), SeatF("least_wide"), SeatF("head_wide"),
        SeatInk("working"), SeatInk("coming"), SeatInk("break"), SeatInk("asleep"), SeatInk("asleep_tint"), SeatInk("moon"));
    static readonly JsonElement ItemData = Root.GetProperty("items");
    static float ItemF(string key) => ItemData.GetProperty(key).GetSingle();
    /// <summary>The tiles of what a plant makes (ItemBoard.cs).</summary>
    public static readonly ItemLook Items = new(ItemF("picture"), ItemF("most_wide"), ItemF("least_wide"), ItemF("tight_wide"), ItemF("gap"), ItemF("frame"), ItemF("stock_high"), ItemF("lamp_high"),
        ItemF("key_least"), ItemF("key_most"), ItemF("takes"), (int)ItemF("name_px"), (int)ItemF("state_px"), (int)ItemF("stock_px"), (int)ItemF("keep_px"), new Color(ItemData.GetProperty("screen").GetString()!));
    static readonly JsonElement TileData = Root.GetProperty("upgrades");
    static float TileF(string key) => TileData.GetProperty(key).GetSingle();
    static Color TileInk(string key) => new(TileData.GetProperty(key).GetString()!);
    /// <summary>The tiles of a building's upgrades and the plate over them (UpgradeBoard.cs, UpgradePlate.cs).</summary>
    public static readonly TileLook Tiles = new(TileF("wide"), TileF("tight"), TileF("gap"), (int)TileF("least_across"), (int)TileF("lamps"), TileF("lamp_high"), TileF("slot_wide"), (int)TileF("name_px"), TileF("plate_wide"), TileF("key_wide"), TileF("key_high"),
        TileInk("on"), TileInk("picked"), TileInk("fitting"), TileInk("out"), TileInk("cost"), TileInk("short"), TileInk("gold"), TileInk("screen"), TileInk("open_tint"), TileInk("dim_tint"));
    public static readonly Color Backlight = new(Behind.GetProperty("ink").GetString()!);
    public static readonly float BacklightStrength = Behind.GetProperty("strength").GetSingle();

    // the ice tags on the map
    static readonly JsonElement Ice = Root.GetProperty("ice");
    public static readonly int IcePx = Ice.GetProperty("px").GetInt32(), IceRichPx = Ice.GetProperty("rich_px").GetInt32();
    public static readonly float IceStem = Ice.GetProperty("stem").GetSingle(), IceRichStem = Ice.GetProperty("rich_stem").GetSingle(), IceStemMost = Ice.GetProperty("stem_most").GetSingle();
    public static readonly Color IceInk = new(Ice.GetProperty("ink").GetString()!), IceMaybeInk = new(Ice.GetProperty("maybe").GetString()!);
    public static readonly string IceRichName = Ice.GetProperty("rich_name").GetString()!;

    // the Crew tab's People page
    public static readonly JsonElement Crew = Root.GetProperty("crew");
    public static readonly float RowWide = Crew.GetProperty("row_wide").GetSingle();
    static readonly Color[] _marks = new[] { "danger", "unhappy", "getting_by", "content" }.Select(k => new Color(Crew.GetProperty("marks").GetProperty(k).GetString()!)).ToArray();
    public static Color MarkInk(MarsColony.Advice.CrewMark m) => _marks[(int)m];

    /// <summary>What a player may call a kind of building, by kind.</summary>
    public static readonly IReadOnlyDictionary<string, string> Everyday = Root.GetProperty("search").EnumerateObject().Where(p => p.Name[0] != '_')
        .ToDictionary(p => p.Name, p => p.Value.GetString()!, StringComparer.Ordinal);
}

/// <summary>The research page's measures (data/console.json "research").</summary>
public sealed record ResearchLook(Vector2 Page, Vector2 Tile, float Picture, float Plate, float Name, float Word, float Head, float Need, float Gap, float Line, float Quick, float Long, float Self, float QuickH);

/// <summary>The grid of the card (data/console.json "card").</summary>
public sealed record CardLook(float Side, float Top, float Foot, float Title, float First, float Head, float LastWide, float LastWideSmall, float LastMost, float LoneMost,
    float Frame, float Out, float Cut, float Inset, float Arm, float Notch, float Hazard)
{
    /// <summary>What a sunk panel this high has room for between its margins.</summary>
    public float Inner(float glass) => Mathf.Max(0, glass - Top - Foot);
}

/// <summary>The Workers panel's sizes and lamps (data/console.json "seats").</summary>
public sealed record SeatLook(float MostHigh, float BigShape, float SmallShape, float Gap, float Between, float Frame, float WordsFrom, float NameWide, float LoneWide, float LeastWide, float HeadWide,
    Color Working, Color Coming, Color Break, Color Asleep, Color AsleepTint, Color MoonInk);

/// <summary>The sizes and lights of an upgrade's tile and plate (data/console.json "upgrades").</summary>
public sealed record TileLook(float Wide, float Tight, float Gap, int LeastAcross, int Lamps, float LampHigh, float SlotWide, int NamePx, float PlateWide, float KeyWide, float KeyHigh,
    Color On, Color Picked, Color Fitting, Color Out, Color Cost, Color Short, Color Gold, Color Screen, Color OpenTint, Color DimTint);

/// <summary>The sizes of a tile (data/console.json "items").</summary>
public sealed record ItemLook(float Picture, float MostWide, float LeastWide, float TightWide, float Gap, float Frame, float StockHigh, float LampHigh,
    float KeyLeast, float KeyMost, float TakesPx, int NamePx, int StatePx, int StockPx, int KeepPx, Color Screen);

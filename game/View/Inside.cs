using System.IO;
using System.Text.Json;

namespace MarsColony.View;

/// <summary>
/// data/inside.json: how a room with its roof off is cut open and lit. View only. The model says where the walls and the lamps are
/// (Models.CutRoom); this says how much of the roof stays, how low the walls go and how bright it is; parts.gdshader (ROOM) draws it.
/// </summary>
public sealed class Inside
{
    public static Inside Book { get; private set; } = null!;

    /// <summary>Reads the file once; version (--inside A) picks another of its versions than the file does, for pictures.</summary>
    public static void Open(string dataDir, string? version = null) => Book ??= new Inside(Path.Combine(dataDir, "inside.json"), version);

    public readonly float RoofHidesM, CeilingFittings, OpenFrom, OpenAt, SillM, FrameM, TurnsFrom, TurnsTo, TallM, Bounce, Glow, Daylight, Nightlight, Crew;
    public readonly Color Lamp;
    /// <summary>By lamp: over the table, over the couch, along the back wall.</summary>
    public readonly float[] Lamps;

    Inside(string path, string? version)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var root = doc.RootElement;
        JsonElement Need(JsonElement of, string key) => of.TryGetProperty(key, out var v) ? v : throw new InvalidDataException($"inside.json: {key} is missing");
        float F(JsonElement of, string key) => Need(of, key).GetSingle();
        var v = Need(Need(root, "versions"), version ?? Need(root, "version").GetString()!);
        RoofHidesM = F(v, "roof_hides_m");
        CeilingFittings = F(v, "ceiling_fittings");
        (OpenFrom, OpenAt) = (Mathf.Sin(Mathf.DegToRad(F(v, "open_from_deg"))), Mathf.Sin(Mathf.DegToRad(F(v, "open_at_deg"))));
        SillM = F(root, "sill_m"); FrameM = F(root, "frame_m"); TallM = F(root, "tall_things_m");
        TurnsFrom = F(root, "wall_turns_from"); TurnsTo = F(root, "wall_turns_to");
        Bounce = F(root, "bounce"); Glow = F(root, "glow"); Daylight = F(root, "daylight"); Nightlight = F(root, "nightlight"); Crew = F(root, "crew");
        var lamps = Need(root, "lamps");
        var c = Need(lamps, "colour");
        Lamp = new Color(c[0].GetSingle(), c[1].GetSingle(), c[2].GetSingle());
        Lamps = [F(lamps, "table"), F(lamps, "lounge"), F(lamps, "wall")];
    }
}

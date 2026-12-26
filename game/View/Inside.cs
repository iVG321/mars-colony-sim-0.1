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

    public readonly float RoofHidesM, CeilingFittings, OpenFrom, OpenAt, SillM, SillLineM, FrameM, TurnsFrom, TurnsTo, TallM, Bounce, Glow, Daylight, Nightlight, Crew;
    /// <summary>The channel the walls of a cut room stand in.</summary>
    public readonly (float High, float Out, float Lip, float BoltEvery) Foot;
    /// <summary>The grating before the suitports: how much dust lies on it, how many prints.</summary>
    public readonly Vector2 PadDust; public readonly Vector3 PadDustTone; public readonly PebbleRule Pebbles;
    /// <summary>What that platform stands on.</summary>
    public readonly FootingRule Footing;
    public readonly Color Lamp;
    /// <summary>By lamp: over the table, over the couch, along the back wall.</summary>
    public readonly float[] Lamps;
    /// <summary>For the rooms with an entry of their own: the light that comes in from the side one looks in at.</summary>
    public readonly float RoomFill;

    /// <summary>When the roof of the building one looks at goes by itself (Roofs).</summary>
    public readonly RoofRules ByItself;

    /// <summary>What a room's own entry says: where its two lamps hang (x, z, how long they are along x) and how bright they and the strip along its back
    /// wall are; the colour of its light, where it is not the lamps' of every room.</summary>
    public sealed record RoomLook(Vector3[] At, float[] Powers, Color? Lamp, Vector2 Dusty);
    /// <summary>By model name. A kind that has no entry keeps its low walls.</summary>
    public readonly Dictionary<string, RoomLook> Rooms = new(StringComparer.Ordinal);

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
        SillM = F(root, "sill_m"); SillLineM = F(root, "sill_line_m");
        var foot = Need(root, "foot");
        Foot = (F(foot, "high_m"), F(foot, "out_m"), F(foot, "lip_m"), F(foot, "bolt_every_m"));
        FrameM = F(root, "frame_m"); TallM = F(root, "tall_things_m");
        TurnsFrom = F(root, "wall_turns_from"); TurnsTo = F(root, "wall_turns_to");
        Bounce = F(root, "bounce"); Glow = F(root, "glow"); Daylight = F(root, "daylight"); Nightlight = F(root, "nightlight"); Crew = F(root, "crew");
        var lamps = Need(root, "lamps");
        var c = Need(lamps, "colour");
        Lamp = new Color(c[0].GetSingle(), c[1].GetSingle(), c[2].GetSingle());
        Lamps = [F(lamps, "table"), F(lamps, "lounge"), F(lamps, "wall")];
        RoomFill = F(root, "room_fill");
        var by = Need(root, "by_itself");
        ByItself = new RoofRules(F(by, "open_m"), F(by, "shut_m"), F(by, "fade_s"), F(by, "settle_s"), F(by, "reach_m"), F(by, "hold_m"), F(by, "high_m"));
        if (ByItself.ShutM < ByItself.OpenM) throw new InvalidDataException("inside.json: by_itself: shut_m is under open_m");
        var pad = Need(root, "suitport_pad"); PadDust = new Vector2(F(pad, "dust"), F(pad, "prints"));
        var tone = Need(pad, "dust_tone"); PadDustTone = new Vector3(tone[0].GetSingle(), tone[1].GetSingle(), tone[2].GetSingle());
        var peb = Need(pad, "pebbles"); var across = Need(peb, "radius_m");
        Pebbles = new(F(peb, "on_a_m"), F(peb, "round_a_m"), across[0].GetSingle(), across[1].GetSingle(), F(peb, "steep"), F(peb, "in_m"), F(peb, "out_m"), Need(peb, "corners").GetInt32(), F(peb, "reach_m"));
        var feet = Need(pad, "footing");
        Footing = new(F(feet, "leg_m"), F(feet, "plate_m"), F(feet, "sink_m"), F(feet, "brace_from_m"), F(feet, "step_from_m"), F(feet, "step_rise_m"), F(feet, "step_run_m"), F(feet, "step_wide_m"),
            F(feet, "sand_m"), F(feet, "sand_out_m"), F(feet, "sand_patch_m"), F(feet, "sand_share"), new Vector2(Need(feet, "sand_steepest")[0].GetSingle(), Need(feet, "sand_steepest")[1].GetSingle()), F(feet, "mound_m"), F(feet, "mound_wide_m"), F(feet, "shade"), F(feet, "shade_out_m"), F(feet, "shade_high_m"), F(feet, "seen_m"));
        foreach (var room in Need(root, "rooms").EnumerateObject())
        {
            if (room.Name.StartsWith('_')) continue;
            var hung = Need(room.Value, "lamps").EnumerateArray().Select(l => (At: new Vector3(F(l, "x"), F(l, "z"), F(l, "len")), Power: F(l, "power"))).ToArray();
            if (hung.Length != 2) throw new InvalidDataException($"inside.json: rooms: {room.Name}: two lamps, not {hung.Length} (power 0 for one it does not have)");
            Color? own = room.Value.TryGetProperty("colour", out var o) ? new Color(o[0].GetSingle(), o[1].GetSingle(), o[2].GetSingle()) : null;
            Rooms[room.Name] = new RoomLook(hung.Select(l => l.At).ToArray(), [hung[0].Power, hung[1].Power, F(room.Value, "wall")], own, new Vector2(F(room.Value, "dust_from_x"), F(room.Value, "dust")));
        }
    }
}

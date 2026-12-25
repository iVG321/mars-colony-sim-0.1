using System.IO;
using System.Text.Json;
using MarsColony.Advice;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>One kind of work as it is heard: its jobs, each with its weight at the start of the work and at its end; how likely the same job is
/// right after itself; the pause after one (s); n people make it n^Busy times as frequent; how far the level wanders (dB), and the level itself.</summary>
public sealed record WorkDef((int Sound, float Early, float Late)[] Jobs, float Again, float PauseFrom, float PauseTo, float Busy, float LevelDb, float Gain);

/// <summary>One sound of data/sounds.json: its files (loaded once), where it is mixed and how it repeats.</summary>
public sealed class SoundDef
{
    public required string Id;
    public required string Bus;      // world, signals, interface
    public required AudioStream[] Streams;
    public float Gain;               // linear, from db
    public bool Loop;
    public float Jitter, Softer, GapS, LeadS;
    public float Pitch = 1;
    public float SlowPitch = 1, SwingS;      // a vehicle's loop: its pitch at a standstill, and how long it takes to pull away and to stop (0: as any other)
    public int Group = -1;           // its slider in the fine balance, -1: none
}

/// <summary>A slider of the fine balance: the sounds it turns up and down, and what its Play button lets you hear (Inside null: anywhere).</summary>
public sealed record SoundGroup(string Id, string Name, string Tip, (int Sound, float Seconds, bool? Inside)[] Play);

/// <summary>
/// data/sounds.json read and checked: the sounds, which building, vehicle, log line or need makes which, and the mix's numbers. View only.
/// The files are read straight from game/sound (Godot imports nothing there), so a swapped file is heard on the next start.
/// </summary>
public sealed class SoundBook
{
    public readonly List<SoundDef> Sounds = new();
    public readonly List<SoundGroup> Groups = new();
    /// <summary>Which set of levels the data holds: a balance saved against another one no longer counts.</summary>
    public int Standard;
    readonly Dictionary<string, int> _index = new(StringComparer.Ordinal), _buildings = new(StringComparer.Ordinal), _vehicles = new(StringComparer.Ordinal);
    readonly Dictionary<string, float> _mix = new(StringComparer.Ordinal);
    readonly int[] _events = new int[Enum.GetValues<LogKind>().Length];
    readonly int[] _needs = new int[Enum.GetValues<Tone>().Length];
    public int Wind, Storm, Room, Hole, Vehicle, Ship;
    public float[] AgainS = Array.Empty<float>();
    public float AgainGain, QuietS;

    /// <summary>What people at work sound like: on a building site, and mending what is worn.</summary>
    public WorkDef Site = null!, Repair = null!;
    public float ApartS;
    public int MostJobs;
    readonly Dictionary<string, WorkDef> _benches = new(StringComparer.Ordinal);
    /// <summary>The work done in a building of this kind while it runs, or null.</summary>
    public WorkDef? OfBench(string kind) => _benches.GetValueOrDefault(kind);

    /// <summary>A sound's place in Sounds, or -1.</summary>
    public int Of(string id) => _index.GetValueOrDefault(id, -1);
    public int OfBuilding(string kind) => _buildings.GetValueOrDefault(kind, -1);
    public int OfVehicle(string kind) => _vehicles.GetValueOrDefault(kind, Vehicle);
    public int OfEvent(LogKind kind) => _events[(int)kind];
    public int OfNeed(Tone tone) => _needs[(int)tone];
    public float Mix(string key) => _mix.TryGetValue(key, out var v) ? v : throw new InvalidDataException($"sounds.json: mix has no '{key}'");

    public static SoundBook Load(string dataDir, string soundDir)
    {
        var b = new SoundBook();
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dataDir, "sounds.json")));
        var root = doc.RootElement;
        foreach (var p in root.GetProperty("mix").EnumerateObject()) if (p.Value.ValueKind == JsonValueKind.Number) b._mix[p.Name] = p.Value.GetSingle();
        foreach (var p in root.GetProperty("sounds").EnumerateObject())
        {
            var e = p.Value;
            bool loop = e.TryGetProperty("loop", out var l) && l.GetBoolean();
            string bus = e.GetProperty("bus").GetString()!;
            if (bus is not ("world" or "signals" or "interface")) throw new InvalidDataException($"sounds.json: {p.Name} has the bus '{bus}'");
            b._index[p.Name] = b.Sounds.Count;
            b.Sounds.Add(new SoundDef
            {
                Id = p.Name, Bus = bus, Loop = loop, Gain = Mathf.DbToLinear(Num(e, "db", 0)), Jitter = Num(e, "jitter", 0), Softer = Num(e, "softer", 0), GapS = Num(e, "gap_s", 0), LeadS = Num(e, "lead_s", 0), Pitch = Num(e, "pitch", 1), SlowPitch = Num(e, "slow_pitch", 1), SwingS = Num(e, "swing_s", 0),
                Streams = e.GetProperty("files").EnumerateArray().Select(f => Stream(Path.Combine(soundDir, f.GetString()!), loop)).ToArray(),
            });
        }
        int Sound(JsonElement e) => b.Of(e.GetString()!) is var i and >= 0 ? i : throw new InvalidDataException($"sounds.json: there is no sound '{e.GetString()}'");
        var beds = root.GetProperty("beds");
        b.Wind = Sound(beds.GetProperty("wind")); b.Storm = Sound(beds.GetProperty("storm")); b.Room = Sound(beds.GetProperty("room"));
        b.Hole = Sound(root.GetProperty("hole")); b.Vehicle = Sound(root.GetProperty("vehicle")); b.Ship = Sound(root.GetProperty("ship"));
        b.Standard = root.GetProperty("standard").GetInt32();
        foreach (var p in root.GetProperty("groups").EnumerateObject())
        {
            foreach (var e in p.Value.GetProperty("sounds").EnumerateArray())
            {
                var d = b.Sounds[Sound(e)];
                if (d.Group >= 0) throw new InvalidDataException($"sounds.json: {d.Id} is in two groups");
                d.Group = b.Groups.Count;
            }
            b.Groups.Add(new SoundGroup(p.Name, p.Value.GetProperty("name").GetString()!, p.Value.GetProperty("tip").GetString()!, p.Value.GetProperty("play").EnumerateArray().Select(e => (Sound(e[0]), e[1].GetSingle(), e[2].GetString() switch
            {
                "inside" => (bool?)true, "outside" => false, "anywhere" => null, var w => throw new InvalidDataException($"sounds.json: the group {p.Name} plays '{w}'"),
            })).ToArray()));
        }
        foreach (var p in root.GetProperty("buildings").EnumerateObject()) b._buildings[p.Name] = Sound(p.Value);
        foreach (var p in root.GetProperty("vehicles").EnumerateObject()) b._vehicles[p.Name] = Sound(p.Value);
        var work = root.GetProperty("work");
        b.ApartS = Num(work, "apart_s", 0); b.MostJobs = (int)Num(work, "most", 3);
        WorkDef Work(JsonElement e) => new(
            e.GetProperty("jobs").EnumerateObject().Select(p => (b.Of(p.Name) is var i and >= 0 ? i : throw new InvalidDataException($"sounds.json: there is no sound '{p.Name}'"), p.Value[0].GetSingle(), p.Value[1].GetSingle())).ToArray(),
            Num(e, "again", 1), e.GetProperty("pause_s")[0].GetSingle(), e.GetProperty("pause_s")[1].GetSingle(), Num(e, "busy", 0), Num(e, "level_db", 0), Mathf.DbToLinear(Num(e, "db", 0)));
        b.Site = Work(work.GetProperty("site")); b.Repair = Work(work.GetProperty("repair"));
        foreach (var p in work.EnumerateObject())
            if (p.Value.ValueKind == JsonValueKind.Object && p.Value.TryGetProperty("buildings", out var kinds))
            {
                var def = Work(p.Value);
                foreach (var k in kinds.EnumerateArray()) b._benches[k.GetString()!] = def;
            }
        Array.Fill(b._events, -1); Array.Fill(b._needs, -1);
        foreach (var p in root.GetProperty("events").EnumerateObject())
            b._events[Enum.TryParse<LogKind>(p.Name, out var k) ? (int)k : throw new InvalidDataException($"sounds.json: the log has no '{p.Name}'")] = Sound(p.Value);
        var needs = root.GetProperty("needs");
        foreach (var p in needs.EnumerateObject()) if (Enum.TryParse<Tone>(p.Name, out var t)) b._needs[(int)t] = Sound(p.Value);
        b.AgainS = needs.GetProperty("again_s").EnumerateArray().Select(v => v.GetSingle()).ToArray();
        b.AgainGain = Mathf.DbToLinear(Num(needs, "again_db", 0)); b.QuietS = Num(needs, "quiet_s", 0);
        return b;
    }

    static float Num(JsonElement e, string key, float or) => e.TryGetProperty(key, out var v) ? v.GetSingle() : or;

    static AudioStream Stream(string file, bool loop)
    {
        if (!File.Exists(file)) throw new InvalidDataException($"sounds.json: {file} is missing");
        if (file.EndsWith(".ogg", StringComparison.Ordinal)) { var o = AudioStreamOggVorbis.LoadFromFile(file); o.Loop = loop; return o; }
        var w = AudioStreamWav.LoadFromFile(file);
        if (loop) { w.LoopMode = AudioStreamWav.LoopModeEnum.Forward; w.LoopBegin = 0; w.LoopEnd = Mathf.RoundToInt(w.GetLength() * w.MixRate); }
        return w;
    }
}

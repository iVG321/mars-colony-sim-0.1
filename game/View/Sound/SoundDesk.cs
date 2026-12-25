using System.Diagnostics;
using System.Globalization;

namespace MarsColony.View;

/// <summary>
/// The mixing desk: the buses, the volumes, one player per running loop and a small pool for one-shots. One for the whole program (Main owns
/// it), so a click and a fade outlive the game they were made in. It knows nothing of the colony: SoundScene tells it what is heard how loud.
///
/// Buses: Outside and Inside (with a room's own echo) into World, each with a gentle slope off the top and never a low-pass, which puts everything in a tube; Signals (HALE-9's tones) and Interface beside it;
/// a limiter on the master, so nothing ever clips. Cost: a handful of players, eased once a frame; nothing grows with the colony.
/// Switches (after --): --sound-log (a line a second: what is heard, and the cost), --record-sound FILE.wav (all that is heard, saved on quit).
/// </summary>
public sealed partial class SoundDesk : Node
{
    /// <summary>The program's desk; null when there is no sound (the data did not load).</summary>
    public static SoundDesk? Current { get; private set; }

    sealed class Voice
    {
        public required SoundDef Def;
        public required Node Player;      // 3D for a machine (panned), plain for a bed
        public float Gain, Want, Pan, WantPan, SilentS, Pace, WantPace = 1;
        public bool On;
    }

    readonly Dictionary<(int Sound, bool Inside), Voice> _voices = new();
    readonly List<Voice> _order = new();
    readonly List<AudioStreamPlayer3D> _shots = new();
    readonly List<AudioStreamPlayer> _flat = new();
    readonly Random _random = new();      // look and feel only: nothing in the run hears it
    double[] _nextAt = Array.Empty<double>();
    int[] _lastFile = Array.Empty<int>();
    int _worldBus, _outBus, _inBus, _signalBus, _uiBus;
    readonly AudioEffectHighShelfFilter[] _outTop = Shelves(), _inTop = Shelves();
    AudioEffectReverb _inRoom = null!;
    AudioEffectRecord? _record;
    string? _recordTo;
    bool _log;
    double _logAt, _ms;
    float _world = 1, _worldWant = 1, _outSlope, _outWant, _outGain = 1, _outGainWant = 1, _inSlope, _inWant;
    float[] _balance = Array.Empty<float>();      // per group: the player's fine balance, linear
    int _play = -1, _playAt;                      // the group being tried out, and how far along its list
    double _playNext;
    Voice? _playLoop;
    Node? _playShot;
    float _fadeS = 0.6f;
    static string BusOf(bool inside) => inside ? "Inside" : "Outside";
    float _full, _slopeHz, _openSlope, _openGain, _roomSlope;
    int _most = 9;
    const int Shots = 10, Flats = 6;
    const float Silent = 0.0012f;         // -58 dB: not worth a player

    public SoundBook Book { get; private set; } = null!;
    /// <summary>Milliseconds a frame the sound takes on the main thread (a running mean, the scene's part included).</summary>
    public double Ms { get => _ms; set => _ms = _ms * 0.95 + value * 0.05; }

    public static SoundDesk? Open(Node parent, string dataDir, Dictionary<string, string> args)
    {
        SoundBook book;
        try { book = SoundBook.Load(dataDir, ProjectSettings.GlobalizePath("res://sound")); }
        catch (Exception e) when (e is System.IO.IOException or System.IO.InvalidDataException or System.Text.Json.JsonException or KeyNotFoundException)
        {
            GD.PushError("No sound: " + e.Message);      // a broken sound file never stops the game
            return null;
        }
        Current = new SoundDesk { Book = book, _log = args.ContainsKey("sound-log"), _recordTo = args.TryGetValue("record-sound", out var to) ? to : null };
        parent.AddChild(Current);
        return Current;
    }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        _nextAt = new double[Book.Sounds.Count]; _lastFile = new int[Book.Sounds.Count];
        Array.Fill(_lastFile, -1);
        _fadeS = Book.Mix("fade_s"); _most = (int)Book.Mix("voices");
        _full = Mathf.DbToLinear(Book.Mix("world_db")); _slopeHz = Book.Mix("slope_from_hz"); _openSlope = Book.Mix("outside_db_oct"); _openGain = Mathf.DbToLinear(Book.Mix("outside_db")); _roomSlope = Book.Mix("room_db_oct");
        _worldBus = Bus("World", "Master"); _outBus = Bus("Outside", "World"); _inBus = Bus("Inside", "World");
        _signalBus = Bus("Signals", "Master"); _uiBus = Bus("Interface", "Master");
        foreach (var f in _outTop) AudioServer.AddBusEffect(_outBus, f); foreach (var f in _inTop) AudioServer.AddBusEffect(_inBus, f);
        Tilt(_outTop, _outSlope = _outWant = _openSlope); Tilt(_inTop, _inSlope = _inWant = _roomSlope);
        AudioServer.AddBusEffect(_inBus, _inRoom = new AudioEffectReverb { RoomSize = 0.25f, Damping = 0.7f, Spread = 0.6f, Wet = 0.07f, Dry = 0.95f, Hipass = 0.2f });
        AudioServer.AddBusEffect(0, new AudioEffectHardLimiter { CeilingDb = -1f });
        if (_recordTo != null) { _record = new AudioEffectRecord { Format = AudioStreamWav.FormatEnum.Format16Bits }; AudioServer.AddBusEffect(0, _record); _record.SetRecordingActive(true); }
        for (int i = 0; i < Shots; i++) { var p = Panned(); AddChild(p); _shots.Add(p); }
        for (int i = 0; i < Flats; i++) { var p = new AudioStreamPlayer(); AddChild(p); _flat.Add(p); }
        _balance = new float[Book.Groups.Count];
        GameSettings.BalanceFor(Book.Standard);
        Volumes();
        GetTree().NodeAdded += Hook;      // every button of the console, the cards and the menus clicks, whoever made it
    }

    public override void _ExitTree()
    {
        GetTree().NodeAdded -= Hook;
        if (_record != null)
        {
            var wav = _record.GetRecording();
            _record.SetRecordingActive(false);
            GD.Print($"sound recorded: {_recordTo} {wav?.SaveToWav(_recordTo)}");
        }
        // the mixer lets go of a playing sound only at its next mixes: without that wait Godot reports it as leaked
        foreach (var n in GetChildren()) { if (n is AudioStreamPlayer3D p) { p.Stop(); p.Stream = null; } else if (n is AudioStreamPlayer q) { q.Stop(); q.Stream = null; } }
        OS.DelayMsec(60);
        if (ReferenceEquals(Current, this)) Current = null;
    }

    static int Bus(string name, string into)
    {
        int i = AudioServer.GetBusIndex(name);
        if (i >= 0) return i;
        AudioServer.AddBus();
        i = AudioServer.BusCount - 1;
        AudioServer.SetBusName(i, name);
        AudioServer.SetBusSend(i, into);
        return i;
    }

    static AudioStreamPlayer3D Panned() => new()
    {
        AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.Disabled, AttenuationFilterCutoffHz = 20500, PanningStrength = 1, MaxDb = 6,      // the scene works the loudness out itself
    };

    void Hook(Node n)
    {
        var click = new Callable(this, MethodName.Click);
        if (n is BaseButton and not RubberKey && !n.IsConnected(BaseButton.SignalName.Pressed, click)) n.Connect(BaseButton.SignalName.Pressed, click);      // (a node moved in the tree is added twice; a rubber key has its own thunk)
    }
    void Click() => Ui("click");

    /// <summary>The player's volumes (GameSettings), as a slider should feel: half way sounds half as loud.</summary>
    public void Volumes()
    {
        Set(0, GameSettings.Volume, GameSettings.Muted);
        Set(_signalBus, GameSettings.SignalVolume, false);
        Set(_uiBus, GameSettings.UiVolume, false);
        for (int i = 0; i < _balance.Length; i++) { float v = GameSettings.BalanceOf(Book.Groups[i].Id) / 100f; _balance[i] = v * v; }
        static void Set(int bus, float v, bool mute) { AudioServer.SetBusVolumeLinear(bus, v * v); AudioServer.SetBusMute(bus, mute || v <= 0.001f); }
    }

    float Balance(SoundDef d) => d.Group < 0 ? 1 : _balance[d.Group];

    /// <summary>The Sound page is open: the world keeps the level it has in play, though the menu is up, so that what is balanced here holds there.</summary>
    public bool Balancing { get => _balancing; set { _balancing = value; if (!value) Try(-1); } }
    bool _balancing;

    /// <summary>The group being tried out, or -1.</summary>
    public int Trying => _play;

    /// <summary>Lets a group be heard, whether or not it is happening: its list once through. Sounds of the world play on their own, HALE-9's over the colony. -1: stop.</summary>
    public void Try(int group)
    {
        if (_playShot is AudioStreamPlayer3D p) p.Stop(); else (_playShot as AudioStreamPlayer)?.Stop();
        _playShot = null; _playLoop = null;
        _play = group; _playAt = 0; _playNext = 0;
    }

    void TryNext()
    {
        double now = Time.GetTicksMsec() / 1000.0;
        if (now < _playNext) return;
        var list = Book.Groups[_play].Play;
        if (_playAt == list.Length) { Try(-1); return; }
        var (sound, seconds, inside) = list[_playAt++];
        _playNext = now + seconds;
        _playLoop = null;
        if (Book.Sounds[sound].Loop) _playLoop = VoiceOf(sound, inside == true, sound == Book.Wind || sound == Book.Storm || sound == Book.Room);
        else Fire(sound, 1, 0, inside);
    }

    /// <summary>A sound of the interface (or a signal): no place, only its own least gap.</summary>
    public void Ui(string id, float gain = 1) { if (Book.Of(id) is var i and >= 0) Shot(i, gain, 0, null); }

    /// <summary>One play of a sound. pan: -1 left to 1 right. inside: through the walls' bus or the open air's; null: neither, it is heard anywhere. gapScale: its least gap stretched (fast time).
    /// False when it was too soon, too quiet or every player is busy.</summary>
    public bool Shot(int sound, float gain, float pan, bool? inside, float gapScale = 1)
    {
        double now = Time.GetTicksMsec() / 1000.0;
        if (now < _nextAt[sound] || gain < 0.03f || Fire(sound, gain, pan, inside) == null) return false;
        _nextAt[sound] = now + Book.Sounds[sound].GapS * gapScale;
        return true;
    }

    /// <summary>One play that Steer can still turn up and down: its player and how long it lasts, or null when it cannot be heard or every player is busy.</summary>
    public (AudioStreamPlayer3D Player, double Seconds)? Begin(int sound, float gain, float pan, bool inside) =>
        Fire(sound, gain, pan, inside) is AudioStreamPlayer3D p ? (p, p.Stream.GetLength() / p.PitchScale) : null;

    /// <summary>The camera moved: a play still running is as loud, and on the side, as it is now.</summary>
    public void Steer(AudioStreamPlayer3D p, int sound, float gain, float pan)
    {
        p.VolumeDb = Mathf.LinearToDb(Mathf.Max(1e-4f, Mathf.Min(1, gain) * Book.Sounds[sound].Gain * Balance(Book.Sounds[sound])));
        At(p, pan);
    }

    /// <summary>The play itself: the player that took it, or null.</summary>
    Node? Fire(int sound, float gain, float pan, bool? inside)
    {
        var d = Book.Sounds[sound];
        gain = Mathf.Min(1, gain) * d.Gain * Balance(d);
        if (gain < Silent) return null;
        Node player;
        int f = _random.Next(d.Streams.Length);
        if (f == _lastFile[sound] && d.Streams.Length > 1) f = (f + 1) % d.Streams.Length;
        float pitch = d.Pitch * (1 + d.Jitter * (2 * _random.NextSingle() - 1)), volume = Mathf.LinearToDb(gain * (1 - d.Softer * _random.NextSingle()));
        if (d.Bus == "world")
        {
            var p = _shots.Find(x => !x.Playing);
            if (p == null) return null;
            p.Stream = d.Streams[f]; p.PitchScale = pitch; p.VolumeDb = volume; p.Bus = inside is { } room ? BusOf(room) : "World";
            At(p, pan);
            p.Play();
            player = p;
        }
        else
        {
            var p = _flat.Find(x => !x.Playing);
            if (p == null) return null;
            p.Stream = d.Streams[f]; p.PitchScale = pitch; p.VolumeDb = volume; p.Bus = d.Bus == "signals" ? "Signals" : "Interface";
            p.Play();
            player = p;
        }
        _lastFile[sound] = f;
        if (_log) GD.Print($"sound: {d.Id} {volume:0} dB pan {pan:0.0}");
        if (_play >= 0 && d.Group == _play) _playShot = player;
        return player;
    }

    /// <summary>A metre from the listener, turned to the side it is heard on.</summary>
    void At(AudioStreamPlayer3D p, float pan)
    {
        if (GetViewport().GetCamera3D() is not { } cam) return;
        float a = Mathf.Clamp(pan, -1, 1) * 1.2f;
        p.GlobalPosition = cam.GlobalTransform * new Vector3(Mathf.Sin(a), 0, -Mathf.Cos(a));
    }

    /// <summary>All loops to silence unless Loop asks for them again (before the scene lists what is heard).</summary>
    public void Clear() { foreach (var v in _order) v.Want = 0; }

    /// <summary>A loop at this level from now on. bed: in stereo as it was made, not panned.</summary>
    /// pace: how fast it goes, 0 to 1 of full speed, for a sound with a slow_pitch.
    public void Loop(int sound, bool inside, float gain, float pan, bool bed = false, float pace = 1)
    {
        if (gain < Silent && !_voices.ContainsKey((sound, inside))) return;
        var v = VoiceOf(sound, inside, bed);
        v.Want = Mathf.Min(1, gain) * v.Def.Gain; v.WantPan = pan; v.WantPace = pace;
    }

    Voice VoiceOf(int sound, bool inside, bool bed)
    {
        if (!_voices.TryGetValue((sound, inside), out var v))
        {
            var d = Book.Sounds[sound];
            Node p;
            if (bed) p = new AudioStreamPlayer { Stream = d.Streams[0], Bus = BusOf(inside), VolumeDb = -80 };
            else { var q = Panned(); q.Stream = d.Streams[0]; q.Bus = BusOf(inside); q.VolumeDb = -80; p = q; }
            AddChild(p);
            _voices[(sound, inside)] = v = new Voice { Def = d, Player = p };
            _order.Add(v);
        }
        return v;
    }

    /// <summary>The world as a whole: its level, how steeply the outside and the inside lose their top (dB an octave), and what a room's wall takes off the outside.</summary>
    public void World(float gain, float outsideSlope, float insideSlope, float outsideGain) { _worldWant = gain; _outWant = outsideSlope; _inWant = insideSlope; _outGainWant = outsideGain; }

    // An even slope over four octaves is two soft shelves, two octaves apart. (Godot's own ten-band EQ is up to 4 dB off with every band at zero.)
    static AudioEffectHighShelfFilter[] Shelves() => new[] { Shelf(), Shelf() };
    static AudioEffectHighShelfFilter Shelf() => new() { Resonance = 0.5f, Db = AudioEffectFilter.FilterDB.Filter6Db };

    void Tilt(AudioEffectHighShelfFilter[] top, float slope)
    {
        for (int i = 0; i < top.Length; i++) { top[i].CutoffHz = _slopeHz * (2 << 2 * i); top[i].Gain = Mathf.DbToLinear(slope); }      // a shelf ends at twice its gain in dB: two octaves of the slope
    }

    public override void _Process(double delta)
    {
        long t0 = Stopwatch.GetTimestamp();
        if (_play >= 0) TryNext();
        // a sound of the world tried out: alone, with the air as it is out there or in the room
        bool alone = _play >= 0 && Book.Sounds[Book.Groups[_play].Play[0].Sound].Bus == "world";
        float worldWant = Balancing ? _full : _worldWant, outWant = alone ? _openSlope : _outWant, inWant = alone ? _roomSlope : _inWant, outGain = alone ? _openGain : _outGainWant;
        float k = 1 - Mathf.Exp(-(float)delta * 3 / _fadeS);
        if (!Mathf.IsEqualApprox(_world, worldWant)) _world = Mathf.Lerp(_world, worldWant, k);
        AudioServer.SetBusVolumeLinear(_worldBus, _world * GameSettings.WorldVolume * GameSettings.WorldVolume);
        if (Mathf.Abs(_outSlope - outWant) > 0.02f) Tilt(_outTop, _outSlope = Mathf.Lerp(_outSlope, outWant, k));
        if (Mathf.Abs(_inSlope - inWant) > 0.02f) Tilt(_inTop, _inSlope = Mathf.Lerp(_inSlope, inWant, k));
        if (!Mathf.IsEqualApprox(_outGain, outGain)) AudioServer.SetBusVolumeLinear(_outBus, _outGain = Mathf.Lerp(_outGain, outGain, k));
        // the loudest few play; the rest would only be mush under them
        if (_order.Count > _most) { _order.Sort(static (a, b) => b.Want.CompareTo(a.Want)); for (int i = _most; i < _order.Count; i++) _order[i].Want = 0; }
        foreach (var v in _order)
        {
            float want = (!alone ? v.Want : v == _playLoop ? v.Def.Gain : 0) * Balance(v.Def);
            float kv = k;
            if (v.Def.SwingS > 0)
            {
                kv = 1 - Mathf.Exp(-(float)delta * 3 / v.Def.SwingS);
                v.Pace = Mathf.Lerp(v.Pace, want <= Silent ? 0 : alone ? 1 : v.WantPace, kv);
                float pitch = Mathf.Lerp(v.Def.SlowPitch, 1, v.Pace);
                if (v.Player is AudioStreamPlayer3D q) q.PitchScale = pitch;
            }
            v.Gain = Mathf.Lerp(v.Gain, want, kv);
            v.Pan = Mathf.Lerp(v.Pan, v.WantPan, k);
            bool on = v.Gain > Silent || want > Silent;
            v.SilentS = on ? 0 : v.SilentS + (float)delta;
            if (on && !v.On) { v.On = true; Play(v, (float)(_random.NextDouble() * v.Def.Streams[0].GetLength())); }      // each from its own spot, so two loops never march in step
            else if (v.On && v.SilentS > 1) { v.On = false; Stop(v); }
            if (!v.On) continue;
            float volume = Mathf.LinearToDb(Mathf.Max(v.Gain, 1e-4f));
            if (v.Player is AudioStreamPlayer3D p) { p.VolumeDb = volume; At(p, v.Pan); } else ((AudioStreamPlayer)v.Player).VolumeDb = volume;
        }
        Ms = _scene + (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
        _scene = 0;
        if (_log && Time.GetTicksMsec() / 1000.0 > _logAt)
        {
            _logAt = Time.GetTicksMsec() / 1000.0 + 1;
            GD.Print(string.Format(CultureInfo.InvariantCulture, "sound: {0:0.000} ms, world {1:0.00}, outside {2:0.0} dB/oct, inside {3:0.0} dB/oct, master {4:0.0} dB | {5}", _ms, _world, _outSlope, _inSlope,
                AudioServer.GetBusPeakVolumeLeftDb(0, 0), string.Join("  ", _voices.Where(x => x.Value.On).OrderByDescending(x => x.Value.Gain)
                    .Select(x => string.Format(CultureInfo.InvariantCulture, "{0}{1} {2:0}{3}", x.Value.Def.Id, x.Key.Inside ? "(in)" : "", Mathf.LinearToDb(x.Value.Gain), x.Value.Def.SwingS > 0 ? $" at {x.Value.Pace * 100:0}%" : "")))));
        }
    }
    double _scene;
    /// <summary>The scene's share of this frame (ms), counted with the desk's.</summary>
    public void Spent(double ms) => _scene += ms;

    static void Play(Voice v, float from) { if (v.Player is AudioStreamPlayer3D p) p.Play(from); else ((AudioStreamPlayer)v.Player).Play(from); }
    static void Stop(Voice v) { if (v.Player is AudioStreamPlayer3D p) p.Stop(); else ((AudioStreamPlayer)v.Player).Stop(); }
}

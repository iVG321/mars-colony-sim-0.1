using System.Diagnostics;
using System.Globalization;

namespace MarsColony.View;

/// <summary>
/// The mixing desk: the buses, the volumes, one player per running loop and a small pool for one-shots. One for the whole program (Main owns
/// it), so a click and a fade outlive the game they were made in. It knows nothing of the colony: SoundScene tells it what is heard how loud.
///
/// Buses: Outside (muffled: thin air) and Inside (walls, then a room's own echo) into World; Signals (HALE-9's tones) and Interface beside it;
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
        public float Gain, Want, Pan, WantPan, SilentS;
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
    AudioEffectLowPassFilter _outCut = null!, _inCut = null!;
    AudioEffectReverb _inRoom = null!;
    AudioEffectRecord? _record;
    string? _recordTo;
    bool _log;
    double _logAt, _ms;
    float _world = 1, _worldWant = 1, _outHz = 1500, _outWant = 1500, _inHz = 650, _inWant = 650;
    float _fadeS = 0.6f;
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
        _worldBus = Bus("World", "Master"); _outBus = Bus("Outside", "World"); _inBus = Bus("Inside", "World");
        _signalBus = Bus("Signals", "Master"); _uiBus = Bus("Interface", "Master");
        AudioServer.AddBusEffect(_outBus, _outCut = new AudioEffectLowPassFilter { CutoffHz = _outHz, Resonance = 0.3f, Db = AudioEffectFilter.FilterDB.Filter12Db });
        AudioServer.AddBusEffect(_inBus, _inCut = new AudioEffectLowPassFilter { CutoffHz = _inHz, Resonance = 0.3f, Db = AudioEffectFilter.FilterDB.Filter12Db });
        AudioServer.AddBusEffect(_inBus, _inRoom = new AudioEffectReverb { RoomSize = 0.25f, Damping = 0.7f, Spread = 0.6f, Wet = 0.07f, Dry = 0.95f, Hipass = 0.2f });
        AudioServer.AddBusEffect(0, new AudioEffectHardLimiter { CeilingDb = -1f });
        if (_recordTo != null) { _record = new AudioEffectRecord { Format = AudioStreamWav.FormatEnum.Format16Bits }; AudioServer.AddBusEffect(0, _record); _record.SetRecordingActive(true); }
        for (int i = 0; i < Shots; i++) { var p = Panned(); AddChild(p); _shots.Add(p); }
        for (int i = 0; i < Flats; i++) { var p = new AudioStreamPlayer(); AddChild(p); _flat.Add(p); }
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
        AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.Disabled, AttenuationFilterCutoffHz = 20500, PanningStrength = 1, MaxDb = 0,      // the scene works the loudness out itself
    };

    void Hook(Node n)
    {
        var click = new Callable(this, MethodName.Click);
        if (n is BaseButton && !n.IsConnected(BaseButton.SignalName.Pressed, click)) n.Connect(BaseButton.SignalName.Pressed, click);      // (a node moved in the tree is added twice)
    }
    void Click() => Ui("click");

    /// <summary>The player's volumes (GameSettings), as a slider should feel: half way sounds half as loud.</summary>
    public void Volumes()
    {
        Set(0, GameSettings.Volume, GameSettings.Muted);
        Set(_signalBus, GameSettings.SignalVolume, false);
        Set(_uiBus, GameSettings.UiVolume, false);
        static void Set(int bus, float v, bool mute) { AudioServer.SetBusVolumeLinear(bus, v * v); AudioServer.SetBusMute(bus, mute || v <= 0.001f); }
    }

    /// <summary>A sound of the interface (or a signal): no place, only its own least gap.</summary>
    public void Ui(string id, float gain = 1) { if (Book.Of(id) is var i and >= 0) Shot(i, gain, 0, null); }

    /// <summary>One play of a sound. pan: -1 left to 1 right. inside: through the walls' bus or the open air's; null: neither, it is heard anywhere. gapScale: its least gap stretched (fast time).
    /// False when it was too soon, too quiet or every player is busy.</summary>
    public bool Shot(int sound, float gain, float pan, bool? inside, float gapScale = 1)
    {
        var d = Book.Sounds[sound];
        double now = Time.GetTicksMsec() / 1000.0;
        if (now < _nextAt[sound] || gain < 0.03f) return false;
        int f = _random.Next(d.Streams.Length);
        if (f == _lastFile[sound] && d.Streams.Length > 1) f = (f + 1) % d.Streams.Length;
        float pitch = 1 + d.Jitter * (2 * _random.NextSingle() - 1), volume = Mathf.LinearToDb(Mathf.Min(1, gain) * d.Gain);
        if (d.Bus == "world")
        {
            var p = _shots.Find(x => !x.Playing);
            if (p == null) return false;
            p.Stream = d.Streams[f]; p.PitchScale = pitch; p.VolumeDb = volume; p.Bus = inside switch { true => "Inside", false => "Outside", _ => "World" };
            At(p, pan);
            p.Play();
        }
        else
        {
            var p = _flat.Find(x => !x.Playing);
            if (p == null) return false;
            p.Stream = d.Streams[f]; p.PitchScale = pitch; p.VolumeDb = volume; p.Bus = d.Bus == "signals" ? "Signals" : "Interface";
            p.Play();
        }
        _nextAt[sound] = now + d.GapS * gapScale;
        _lastFile[sound] = f;
        if (_log) GD.Print($"sound: {d.Id} {volume:0} dB pan {pan:0.0}");
        return true;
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
    public void Loop(int sound, bool inside, float gain, float pan, bool bed = false)
    {
        if (!_voices.TryGetValue((sound, inside), out var v))
        {
            if (gain < Silent) return;
            var d = Book.Sounds[sound];
            Node p;
            if (bed) p = new AudioStreamPlayer { Stream = d.Streams[0], Bus = inside ? "Inside" : "Outside", VolumeDb = -80 };
            else { var q = Panned(); q.Stream = d.Streams[0]; q.Bus = inside ? "Inside" : "Outside"; q.VolumeDb = -80; p = q; }
            AddChild(p);
            _voices[(sound, inside)] = v = new Voice { Def = d, Player = p, Pan = pan };
            _order.Add(v);
        }
        v.Want = Mathf.Min(1, gain) * v.Def.Gain; v.WantPan = pan;
    }

    /// <summary>The world as a whole: its level, and where the two filters stand.</summary>
    public void World(float gain, float outsideHz, float insideHz) { _worldWant = gain; _outWant = outsideHz; _inWant = insideHz; }

    public override void _Process(double delta)
    {
        long t0 = Stopwatch.GetTimestamp();
        float k = 1 - Mathf.Exp(-(float)delta * 3 / _fadeS);
        if (!Mathf.IsEqualApprox(_world, _worldWant)) _world = Mathf.Lerp(_world, _worldWant, k);
        AudioServer.SetBusVolumeLinear(_worldBus, _world * GameSettings.WorldVolume * GameSettings.WorldVolume);
        if (Mathf.Abs(_outHz - _outWant) > 1) _outCut.CutoffHz = _outHz = Mathf.Lerp(_outHz, _outWant, k);
        if (Mathf.Abs(_inHz - _inWant) > 1) _inCut.CutoffHz = _inHz = Mathf.Lerp(_inHz, _inWant, k);
        // the loudest few play; the rest would only be mush under them
        if (_order.Count > _most) { _order.Sort(static (a, b) => b.Want.CompareTo(a.Want)); for (int i = _most; i < _order.Count; i++) _order[i].Want = 0; }
        foreach (var v in _order)
        {
            v.Gain = Mathf.Lerp(v.Gain, v.Want, k);
            v.Pan = Mathf.Lerp(v.Pan, v.WantPan, k);
            bool on = v.Gain > Silent || v.Want > Silent;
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
            GD.Print(string.Format(CultureInfo.InvariantCulture, "sound: {0:0.000} ms, world {1:0.00}, outside {2:0} Hz, inside {3:0} Hz, master {4:0.0} dB | {5}", _ms, _world, _outHz, _inHz,
                AudioServer.GetBusPeakVolumeLeftDb(0, 0), string.Join("  ", _voices.Where(x => x.Value.On).OrderByDescending(x => x.Value.Gain)
                    .Select(x => string.Format(CultureInfo.InvariantCulture, "{0}{1} {2:0}", x.Value.Def.Id, x.Key.Inside ? "(in)" : "", Mathf.LinearToDb(x.Value.Gain))))));
        }
    }
    double _scene;
    /// <summary>The scene's share of this frame (ms), counted with the desk's.</summary>
    public void Spent(double ms) => _scene += ms;

    static void Play(Voice v, float from) { if (v.Player is AudioStreamPlayer3D p) p.Play(from); else ((AudioStreamPlayer)v.Player).Play(from); }
    static void Stop(Voice v) { if (v.Player is AudioStreamPlayer3D p) p.Stop(); else ((AudioStreamPlayer)v.Player).Stop(); }
}

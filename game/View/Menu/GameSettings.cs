using System.Globalization;

namespace MarsColony.View;

/// <summary>
/// The player's settings (view only), kept in user://settings.cfg and applied at start: the window, the UI scale,
/// auto-slow on warnings, the volumes, and how the player left the roofs (R) and the frame line (F3).
/// </summary>
public static class GameSettings
{
    /// <summary>user://settings.cfg; a test run with --saves DIR keeps its settings there instead.</summary>
    public static string FilePath { get; set; } = "user://settings.cfg";
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public enum WindowMode { Windowed, Maximized, Fullscreen }
    public static readonly Vector2I[] Sizes = { new(1280, 720), new(1600, 900), new(1920, 1080), new(2560, 1440) };
    public static readonly float[] Scales = { 0.75f, 0.9f, 1f, 1.1f, 1.25f, 1.5f };

    /// <summary>How the game opens. Ivo, 27 Dec 2026: "can we start in full screen".</summary>
    public static WindowMode Window { get; private set; } = WindowMode.Fullscreen;
    /// <summary>How it stands now: F11 changes this alone, so the next start opens as picked in the settings.</summary>
    public static WindowMode Shown { get; private set; } = WindowMode.Fullscreen;
    static WindowMode _besideFull = WindowMode.Maximized;
    public static Vector2I Size { get; private set; } = new(1600, 900);
    public static float UiScale { get; private set; } = 1f;
    /// <summary>On: a new warning or critical row in Needs you drops the speed to SlowTo when it runs faster than SlowAbove.</summary>
    public static bool AutoSlow { get; private set; } = true;
    public const int SlowAboveIndex = 2, SlowToIndex = 1;   // ladder indices: above 2x, down to 1x (the old game's rule)
    /// <summary>F3: the frame line on screen.</summary>
    public static bool FrameLine { get; private set; }
    /// <summary>Frames wait for the monitor: nothing can tear, but the hand's movement shows later. Off: see Pace.</summary>
    public static bool Vsync { get; private set; }
    /// <summary>Never more frames a second than this, whatever vsync does (data/display.json).</summary>
    public static int FrameCapHz { get; private set; }
    static double _restAfterS;
    /// <summary>The black before a colony shows: how long at most (s), how far off the stones must be there (m), and how much ground a frame may put up meanwhile (ms).</summary>
    public static double CurtainMostS { get; private set; } = 8;
    public static float CurtainFarM { get; private set; }
    public static double CurtainWorkMs { get; private set; }
    public static int CurtainPatches { get; private set; }
    static int _mostHz, _aRefresh;
    /// <summary>Holds the cap from here on. A lower one from the command line (Godot's --max-fps) stays.</summary>
    public static void HoldFrameCap(string dataDir)
    {
        using var doc = System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(dataDir, "display.json")));
        FrameCapHz = doc.RootElement.GetProperty("frame_cap_hz").GetProperty("value").GetInt32();
        _restAfterS = doc.RootElement.GetProperty("vsync_off_at_rest_s").GetProperty("value").GetDouble();
        _aRefresh = doc.RootElement.GetProperty("vsync_off_frames_a_refresh").GetProperty("value").GetInt32();
        double Num(string key) => doc.RootElement.GetProperty(key).GetProperty("value").GetDouble();
        (CurtainMostS, CurtainFarM, CurtainWorkMs) = (Num("curtain_most_s"), (float)Num("curtain_far_m"), Num("curtain_work_ms"));
        CurtainPatches = (int)Num("curtain_patches");
        _mostHz = Engine.MaxFps > 0 ? Math.Min(Engine.MaxFps, FrameCapHz) : FrameCapHz;
        Pace(double.MaxValue);
    }
    /// <summary>The game's version number (data/display.json).</summary>
    public static string ReadVersion(string dataDir)
    {
        using var doc = System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(dataDir, "display.json")));
        return doc.RootElement.GetProperty("game_version").GetProperty("value").GetString()!;
    }
    /// <summary>For measuring only (--frame-times): no cap from here on.</summary>
    public static void LiftFrameCap() { _mostHz = 0; Engine.MaxFps = 0; }

    /// <summary>Each frame: how many a second there may be, by how long ago the player last moved the view (s). With vsync off a moving view gets a few for each of the
    /// monitor's: the hand shows sooner, and the card stays awake (at the monitor's own rate it runs at a third of its clock, and a frame takes it three times as long). At rest that rate does, and the card is
    /// cool and quiet. It wakes at once only with the frame queue of project.godot (3 frames, 4 images): with the engine's own 2 it ran dry between frames and dozed on for seconds.</summary>
    public static void Pace(double stillS)
    {
        if (_mostHz == 0) return;
        int want = _mostHz;
        if (!Vsync)
        {
            float hz = DisplayServer.ScreenGetRefreshRate(DisplayServer.WindowGetCurrentScreen());
            // a whole number of frames for each refresh, or they land unevenly: a 144 Hz screen gets 144 under a cap of 240, not 240
            int refresh = hz > 1 ? Mathf.CeilToInt(hz) : UsualHz, each = Math.Max(1, Math.Min(stillS > _restAfterS ? 1 : _aRefresh, want / refresh));
            want = Math.Min(want, refresh * each);
        }
        if (Engine.MaxFps != want) Engine.MaxFps = want;
    }
    const int UsualHz = 60;   // the monitor does not say
    /// <summary>0 to 1: everything, then the world (wind, machines, boots), HALE-9's signals and the console's clicks.</summary>
    public static float Volume { get; private set; } = 1f;
    public static float WorldVolume { get; private set; } = 1f;
    public static float SignalVolume { get; private set; } = 1f;
    public static float UiVolume { get; private set; } = 1f;
    public static bool Muted { get; private set; }
    /// <summary>The fine balance in %, by the group's id in data/sounds.json; a group that is not here stands at 100. BalanceStandard: the levels it was set against.</summary>
    static readonly SortedDictionary<string, int> Balance = new(StringComparer.Ordinal);
    static int BalanceStandard;
    public const int BalanceMost = 150;
    public static int BalanceOf(string group) => Balance.GetValueOrDefault(group, 100);
    /// <summary>HALE-9's first lessons: on, and those already learnt.</summary>
    public static bool Lessons { get; private set; } = true;
    public static HashSet<string> LessonsLearnt { get; } = new(StringComparer.Ordinal);

    /// <summary>The Crew tab's drawers as the player left them: their order from the left and which are bolted down, by their ids in data/console.json.</summary>
    public static IReadOnlyList<string> CrewOrder { get; private set; } = Array.Empty<string>();
    public static IReadOnlyList<string> CrewBolts { get; private set; } = Array.Empty<string>();
    public static void SetCrewDrawers(IEnumerable<string> order, IEnumerable<string> bolts) { (CrewOrder, CrewBolts) = (order.ToList(), bolts.ToList()); Save(); }

    /// <summary>Reads the file; window and size only when the command line did not set them (a --resolution shot keeps its size).</summary>
    public static void Load(Window root, bool keepWindow)
    {
        var cfg = new ConfigFile();
        if (cfg.Load(FilePath) == Error.Ok)
        {
            Window = Enum.TryParse<WindowMode>((string)cfg.GetValue("display", "window_picked", Window.ToString()), out var w) ? w : Window;   // "window" is from before 2026-12-27: written with any other setting, whether the player had picked it or not
            Size = (Vector2I)cfg.GetValue("display", "size", Size);
            UiScale = (float)(double)cfg.GetValue("display", "ui_scale", (double)UiScale);
            AutoSlow = (bool)cfg.GetValue("game", "auto_slow", AutoSlow);
            FrameLine = (bool)cfg.GetValue("display", "frame_line", FrameLine);
            Vsync = (bool)cfg.GetValue("display", "vsync_picked", Vsync);   // "vsync" is from before 2026-12-26: written as on with any other setting, whether the player had picked it or not
            Volume = (float)(double)cfg.GetValue("audio", "volume", (double)Volume);
            WorldVolume = (float)(double)cfg.GetValue("audio", "world", (double)WorldVolume);
            SignalVolume = (float)(double)cfg.GetValue("audio", "signals", (double)SignalVolume);
            UiVolume = (float)(double)cfg.GetValue("audio", "interface", (double)UiVolume);
            Muted = (bool)cfg.GetValue("audio", "muted", Muted);
            BalanceStandard = (int)cfg.GetValue("balance", "standard", 0);
            if (cfg.HasSection("balance")) foreach (var id in cfg.GetSectionKeys("balance")) if (id != "standard") Balance[id] = Math.Clamp((int)cfg.GetValue("balance", id, 100), 0, BalanceMost);
            Lessons = (bool)cfg.GetValue("game", "lessons", Lessons);
            foreach (var id in ((string)cfg.GetValue("game", "lessons_learnt", "")).Split(',', StringSplitOptions.RemoveEmptyEntries)) LessonsLearnt.Add(id);
            CrewOrder = ((string)cfg.GetValue("crew", "order", "")).Split(',', StringSplitOptions.RemoveEmptyEntries);
            CrewBolts = ((string)cfg.GetValue("crew", "bolts", "")).Split(',', StringSplitOptions.RemoveEmptyEntries);
        }
        if (keepWindow) Shown = WindowMode.Windowed; else ApplyWindow(Window);
        ApplyScale(root);
        ApplyVsync();
    }

    public static void SetFrameLine(bool on) { FrameLine = on; Save(); }
    public static void SetVsync(bool on) { Vsync = on; ApplyVsync(); Save(); }
    static void ApplyVsync() => DisplayServer.WindowSetVsyncMode(Vsync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
    public static void SetWindow(Window root, WindowMode mode) { Window = mode; ApplyWindow(mode); Save(); }
    /// <summary>F11: full screen, or back to the window it was before.</summary>
    public static void FlipFullscreen() => ApplyWindow(Shown == WindowMode.Fullscreen ? _besideFull : WindowMode.Fullscreen);
    public static void SetSize(Window root, Vector2I size) { Size = size; SetWindow(root, WindowMode.Windowed); }
    public static void SetUiScale(Window root, float scale) { UiScale = scale; ApplyScale(root); Save(); }
    /// <summary>The --ui-scale switch: this run only, not written to the file.</summary>
    public static void SetUiScaleForRun(Window root, float scale) { UiScale = scale; ApplyScale(root); }
    public static void SetAutoSlow(bool on) { AutoSlow = on; Save(); }
    /// <summary>On: from the first one again.</summary>
    public static void SetLessons(bool on) { Lessons = on; LessonsLearnt.Clear(); Save(); }
    public static void Learnt(string id) { LessonsLearnt.Add(id); Save(); }
    /// <summary>A volume slider moved: heard at once, written with SaveSound when it is let go.</summary>
    public static void SetVolumes(float all, float world, float signals, float ui)
    {
        (Volume, WorldVolume, SignalVolume, UiVolume) = (Math.Clamp(all, 0, 1), Math.Clamp(world, 0, 1), Math.Clamp(signals, 0, 1), Math.Clamp(ui, 0, 1));
        SoundDesk.Current?.Volumes();
    }
    /// <summary>A slider of the fine balance moved: heard at once, written with SaveSound.</summary>
    public static void SetBalance(string group, int percent) { Balance[group] = Math.Clamp(percent, 0, BalanceMost); SoundDesk.Current?.Volumes(); }
    /// <summary>The levels in the data are another set than the saved balance was made for: it is worked in by now, so it starts from 100 again.</summary>
    public static void BalanceFor(int standard) { if (BalanceStandard != standard) Balance.Clear(); BalanceStandard = standard; }
    /// <summary>Every volume and the whole balance as the game comes.</summary>
    public static void StandardSound() { Balance.Clear(); Muted = false; SetVolumes(1, 1, 1, 1); Save(); }
    /// <summary>All of it in one line, to send to whoever sets the game's own levels.</summary>
    public static string SoundLine(SoundBook book) => string.Format(Inv, "mars sound v{0}: all {1:0}, world {2:0}, hale9 {3:0}, console {4:0} | ", book.Standard, Volume * 100, WorldVolume * 100, SignalVolume * 100, UiVolume * 100)
        + string.Join(", ", book.Groups.Select(g => $"{g.Id} {BalanceOf(g.Id)}"));
    public static void SaveSound() => Save();
    public static void SetMuted(bool on) { Muted = on; SoundDesk.Current?.Volumes(); Save(); }

    public static string WindowText => Shown switch { WindowMode.Windowed => "Window", WindowMode.Maximized => "Maximized window", _ => "Fullscreen" };
    public static string SizeText => $"{Size.X} × {Size.Y}";
    public static string ScaleText => ShownScale < UiScale - 0.005f ? string.Format(Inv, "{0:0}% (this window fits {1:0}%)", UiScale * 100, ShownScale * 100) : string.Format(Inv, "{0:0}%", UiScale * 100);
    public static string VolumeText => Muted ? "off" : string.Format(Inv, "{0:0}%", Volume * 100);

    /// <summary>Run inside the Godot editor's Game tab: the editor owns the window's size and place (under its game bar).
    /// Maximizing or sizing it from here would push the window under that bar and cut off the bottom of the console.</summary>
    public static bool Embedded => Engine.IsEmbeddedInEditor();

    static void ApplyWindow(WindowMode mode)
    {
        if (Embedded) return;
        Shown = mode;
        if (mode != WindowMode.Fullscreen) _besideFull = mode;
        switch (mode)
        {
            case WindowMode.Fullscreen:
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);
                break;
            case WindowMode.Maximized:
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.Maximized);
                break;
            default:
                var screen = DisplayServer.ScreenGetUsableRect(DisplayServer.WindowGetCurrentScreen());
                // A window as big as the usable screen (1920 x 1080 above a taskbar) would put its title bar off the
                // top and its bottom under the taskbar, cutting the top strip and the console: show it maximized.
                if (Size.X >= screen.Size.X || Size.Y >= screen.Size.Y)
                {
                    DisplayServer.WindowSetMode(DisplayServer.WindowMode.Maximized);
                    break;
                }
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
                DisplayServer.WindowSetSize(Size);
                DisplayServer.WindowSetPosition(screen.Position + (screen.Size - Size) / 2);
                break;
        }
    }

    /// <summary>The scale in use: the player's, held back where the window is too small for the console at it (data/console.json "window").</summary>
    public static float ShownScale { get; private set; } = 1f;
    static bool _watching;
    static void ApplyScale(Window root)
    {
        if (!_watching) { _watching = true; root.SizeChanged += () => ApplyScale(root); }
        var least = ConsoleLook.LeastWindow;
        float fits = Mathf.Max(1, Mathf.Min(root.Size.X / least.X, root.Size.Y / least.Y));   // never held under 100%
        ShownScale = Mathf.Min(UiScale, fits);
        root.ContentScaleFactor = ShownScale;
    }

    static void Save()
    {
        var cfg = new ConfigFile();
        cfg.SetValue("display", "window_picked", Window.ToString());
        cfg.SetValue("display", "size", Size);
        cfg.SetValue("display", "ui_scale", (double)UiScale);
        cfg.SetValue("game", "auto_slow", AutoSlow);
        cfg.SetValue("display", "frame_line", FrameLine);
        cfg.SetValue("display", "vsync_picked", Vsync);
        cfg.SetValue("game", "lessons", Lessons);
        cfg.SetValue("game", "lessons_learnt", string.Join(',', LessonsLearnt));
        cfg.SetValue("crew", "order", string.Join(',', CrewOrder));
        cfg.SetValue("crew", "bolts", string.Join(',', CrewBolts));
        cfg.SetValue("audio", "volume", (double)Volume);
        cfg.SetValue("audio", "world", (double)WorldVolume);
        cfg.SetValue("audio", "signals", (double)SignalVolume);
        cfg.SetValue("audio", "interface", (double)UiVolume);
        cfg.SetValue("audio", "muted", Muted);
        cfg.SetValue("balance", "standard", BalanceStandard);
        foreach (var (id, v) in Balance) cfg.SetValue("balance", id, v);
        if (cfg.Save(FilePath) != Error.Ok) GD.PushWarning($"Mars Colony: could not save {FilePath}");
    }
}

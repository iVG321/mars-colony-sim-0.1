using System.Globalization;
using System.IO;
using MarsColony.Data;
using MarsColony.Host;

namespace MarsColony.View;

/// <summary>
/// The shell: the main menu at launch (over a frozen colony), one GameSession per game, the pause menu (Esc), settings and the
/// save slots. It never touches the sim: a game is a Host and a LiveColony inside its session; saves go through LiveColony.
///
/// Switches (after --): --play (skip the menu: a normal start), --tight (the tight-power start), --crew N (scale copies),
/// --load SLOT (autosave, slot1-3), --screen start|new|load|settings|pause|pause-save|pause-load|pause-settings (open a menu screen,
/// for shots), --ui-scale X, --shot FILE.png (save one frame and quit), --frames N (frames before the shot), --saves DIR (another
/// save folder and settings file: test runs leave the real ones alone), --press "New game;Normal start;wait:60;esc;Save;Slot 1" (presses menu
/// buttons by their first words, Esc, or waits N frames: a click script through the real menu). The game's own
/// switches (--skip-to, --cam, --select...) are listed in GameSession. Any of --play, --tight, --crew, --skip-to or --load skips the
/// menu, and so does --shot without --press. --machines run: every machine moves, for pictures.
/// </summary>
public partial class Main : Node3D
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    Dictionary<string, string> _args = null!;
    string _dataDir = null!;
    SaveSlots _slots = null!;
    MenuScreen _menu = null!;
    GameSession? _session;
    bool _inGame;
    int _resumeSpeed = 1;
    string? _shot;
    int _shotFrames = 90, _frames;
    readonly Queue<string> _press = new();
    int _pressAt = 30, _pressGap = 20;
    Vector2 _held;
    double _worstFrameMs;

    public override void _ExitTree() => View.Models.Models.StopBaking();

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        _args = ParseArgs(OS.GetCmdlineUserArgs());
        _shot = _args.TryGetValue("shot", out var shot) ? shot : null;
        if (_args.TryGetValue("frames", out var fr)) _shotFrames = int.Parse(fr, Inv);
        var root = GetTree().Root;
        if (_args.TryGetValue("saves", out var testDir)) GameSettings.FilePath = Path.Combine(testDir, "settings.cfg");
        if (_shot == null) GameSettings.Load(root, keepWindow: WindowTold() || _args.ContainsKey("press") || _args.ContainsKey("saves"));   // a click script stays where the command line or override.cfg put it, off the monitor somebody plays on
        if (_args.TryGetValue("ui-scale", out var sc)) GameSettings.SetUiScaleForRun(root, float.Parse(sc, Inv));
        _dataDir = Loader.FindDataDir(ProjectSettings.GlobalizePath("res://"));
        GameSettings.HoldFrameCap(_dataDir);
        _slots = new SaveSlots(_args.TryGetValue("saves", out var dir) ? dir : ProjectSettings.GlobalizePath("user://saves"));
        if (_args.TryGetValue("press", out var press))
            foreach (var p in press.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) _press.Enqueue(p);
        if (_press.TryPeek(out var first) && first.StartsWith("wait:", StringComparison.Ordinal)) _pressAt = 0;   // the script says itself how long to settle

        Motions.Open(_dataDir);
        Machines.Open(_dataDir);
        BagRules.Open(_dataDir);
        if (int.TryParse(_args.GetValueOrDefault("ripples"), out int ripples)) StoneRules.RipplePick = ripples;
        Inside.Open(_dataDir, _args.GetValueOrDefault("inside"));
        Machines.Book.AllRun = _args.TryGetValue("machines", out var mach) && mach == "run";
        if (_args.TryGetValue("clips", out var sheets)) { AddChild(new ClipSheet(sheets)); return; }
        SoundDesk.Open(this, _dataDir, _args);
        _menu = new MenuScreen { Slots = () => _slots, LastSaveText = LastSaveText, Version = GameSettings.ReadVersion(_dataDir) };
        AddChild(_menu);
        _menu.NewGamePressed += tight => Curtain("Landing", () => { _args.Remove("scenario"); StartNew(tight, 0, new Dictionary<string, string>(StringComparer.Ordinal) { ["lessons"] = "", ["opening"] = "" }, speed: 1); });   // a game picked on the menu is the one it names, not the --scenario the game opened with (play-200.bat). --lessons, --opening for a game started from the command line
        _menu.ContinuePressed += () => { if (_slots.Newest() is { } n) Curtain("Loading", () => LoadSlot(n.Slot)); };
        _menu.LoadPressed += slot => Curtain("Loading", () => LoadSlot(slot));
        _menu.SavePressed += SaveSlot;
        _menu.ResumePressed += Resume;
        _menu.QuitToMenuPressed += () => Curtain("", ShowStart);
        _menu.QuitPressed += () => GetTree().Quit();

        string screen = _args.TryGetValue("screen", out var scr) ? scr : "";
        bool direct = screen.StartsWith("pause", StringComparison.Ordinal)
            || (screen.Length == 0 && new[] { "play", "tight", "crew", "skip-to", "load", "scenario", "frame-times" }.Any(_args.ContainsKey))
            || (screen.Length == 0 && _shot != null && !_args.ContainsKey("press"));   // a plain --shot is of the game; with --press it starts at the menu
        if (_args.TryGetValue("album-check", out var saves)) AlbumCheck(saves);
        else if (_args.TryGetValue("load", out var slot)) LoadSlot(slot);
        else if (direct) StartNew(_args.ContainsKey("tight"), _args.TryGetValue("crew", out var c) ? int.Parse(c, Inv) : 0, _args,
            _args.TryGetValue("speed", out var sp) ? Math.Clamp(int.Parse(sp, Inv), 0, 4) : _shot != null ? 0 : 1);
        else Curtain("", ShowStart, down: false);

        if (screen.StartsWith("pause", StringComparison.Ordinal) && _inGame)
        {
            OpenPause();
            if (screen.Length > 6) _menu.Show(screen[6..]);
        }
        else if (screen.Length > 0 && !_inGame) _menu.Show(screen);
    }

    /// <summary>The command line says itself where the window goes. Asked of the system: Godot takes these switches out of OS.GetCmdlineArgs. (.NET knows them on Windows only.)</summary>
    static bool WindowTold()
        => (OperatingSystem.IsLinux() ? File.ReadAllText("/proc/self/cmdline").Split('\0') : System.Environment.GetCommandLineArgs()).TakeWhile(a => a != "--").Any(a => a is "--resolution" or "--position" or "--screen" or "--windowed" or "-w");

    /// <summary>F11 or Alt + Enter, in the menus too: full screen, or back to a window.</summary>
    public override void _Input(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } k || k.Keycode != Key.F11 && !(k.AltPressed && k.Keycode is (Key.Enter or Key.KpEnter))) return;
        GetViewport().SetInputAsHandled();
        GameSettings.FlipFullscreen();
    }

    /// <summary>The start screen: the menu over the normal start, frozen.</summary>
    void ShowStart()
    {
        var host = ColonyHost.Load(_dataDir, Scenario(false));
        _menu.StartHour = host.Data.Law("start_hour");
        var args = new Dictionary<string, string>(StringComparer.Ordinal) { ["cam"] = "menu", ["roofs"] = "on" };
        Replace(new GameSession(host, args, autosavePath: null, speedIndex: 0, backdrop: true) { Frozen = true });
        _inGame = false;
        _menu.Open(MenuMode.Start, "Four people. One base. No ship home for two years.");
    }

    void StartNew(bool tight, int crew, Dictionary<string, string> args, int speed)
    {
        _lastTight = tight; _lastCrew = crew;
        // a new map every start (Ivo 2026-12-20: random seed per start); --seed N on the command line gives a fixed one
        ulong seed = (args.TryGetValue("seed", out var sv) || _args.TryGetValue("seed", out sv)) && ulong.TryParse(sv, out var fixedSeed)
            ? fixedSeed : (ulong)System.Random.Shared.NextInt64(1, long.MaxValue);
        Play(ColonyHost.Load(_dataDir, Scenario(tight), crew, seed), args, speed);
    }
    bool _lastTight; int _lastCrew;   // the start the end screen's Restart starts again

    void Play(ColonyHost host, Dictionary<string, string> args, int speed, string? from = null)
    {
        Replace(new GameSession(host, args, _slots.PathOf(SaveSlots.Autosave), speed, loadedFrom: from));
        _inGame = true;
        _menu.Close();
    }

    /// <summary>The picture goes dark, the work that stops the frames for a moment is done behind it, and it comes up again once the ground and the stones in view
    /// are there, or after data/display.json's curtain_most_s. down: false when nothing shows yet (the game has just started).</summary>
    async void Curtain(string word, Action work, bool down = true)
    {
        if (_curtain != null) return;
        _curtain = new CanvasLayer { Layer = 90 };
        AddChild(_curtain);
        var black = new ColorRect { Color = Colors.Black, Modulate = down ? Colors.Transparent : Colors.White };
        black.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _curtain.AddChild(black);
        var label = new Label { Text = word, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        label.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        label.AddThemeFontOverride("font", MetalPaint.Face);
        label.AddThemeFontSizeOverride("font_size", 20);
        label.AddThemeColorOverride("font_color", new Color(0.75f, 0.71f, 0.66f));
        black.AddChild(label);
        if (down)
        {
            var falls = CreateTween();
            falls.TweenProperty(black, "modulate:a", 1f, 0.3);
            await ToSignal(falls, Tween.SignalName.Finished);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);   // dark on the screen before the long frame
        }
        ulong began = Time.GetTicksMsec();
        work();
        ulong shown = Time.GetTicksMsec();
        if (_session is { } next)
        {
            next.Covered = true;
            while (!next.InView && Time.GetTicksMsec() - shown < GameSettings.CurtainMostS * 1000) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GD.Print($"curtain: made in {(shown - began) / 1000f:0.00} s, the ground in view after {(Time.GetTicksMsec() - shown) / 1000f:0.00} s{(next.InView ? "" : ", not all of it")}");
            if (IsInstanceValid(next)) next.Covered = false;
        }
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        var up = CreateTween();
        up.TweenProperty(black, "modulate:a", 0f, 0.4);
        await ToSignal(up, Tween.SignalName.Finished);
        _curtain.QueueFree();
        _curtain = null;
    }
    CanvasLayer? _curtain;

    void Replace(GameSession next)
    {
        if (_session != null)
        {
            RemoveChild(_session);   // leaving the tree stops its sim thread (and waits for a save being written)
            _session.QueueFree();
        }
        _session = next;
        AddChild(next);
        next.MenuWanted += OpenPause;
        // (deferred: the session that asks is the one being replaced)
        next.RestartWanted += () => Callable.From(() => StartNew(_lastTight, _lastCrew, new Dictionary<string, string>(StringComparer.Ordinal), speed: 1)).CallDeferred();
        next.MainMenuWanted += () => Callable.From(() => Curtain("", ShowStart)).CallDeferred();
        next.Said += text => { GD.Print("toast: " + text); _menu.Toast(text, Math.Max(3, text.Length / 22.0)); };
    }

    void OpenPause()
    {
        if (_session == null || !_inGame) return;
        _resumeSpeed = _session.SpeedIndex;
        _session.SetSpeed(0);
        _session.Frozen = true;
        _menu.Open(MenuMode.Pause, $"Paused · {_session.ClockText()}");
    }

    void Resume()
    {
        if (_session == null) return;
        _menu.Close();
        _session.Frozen = false;
        _session.SetSpeed(_resumeSpeed);
    }

    /// <summary>Loads a slot into a new game, paused. A save that does not fit says why and the menu stays.</summary>
    void LoadSlot(string slot)
    {
        ColonyHost host;
        try { host = ColonyHost.LoadSave(_dataDir, _slots.PathOf(slot)); }
        catch (Exception e) when (e is InvalidDataException or IOException or DataException)
        {
            if (!_menu.IsOpen) ShowStart();
            _menu.ShowMessage($"{SaveSlots.NameOf(slot)} cannot be loaded", e.Message);
            return;
        }
        Play(host, _args, speed: _shot != null && _args.TryGetValue("speed", out var sp) ? Math.Clamp(int.Parse(sp, Inv), 0, 4) : 0, from: _slots.PathOf(slot));   // the command line's view switches (--look, --shot, --speed for a shot) apply to a loaded game too
        _menu.Toast($"Loaded {SaveSlots.NameOf(slot)}: {_slots.Line(slot).Detail}. Space to run", 5);
    }

    void SaveSlot(string slot)
    {
        if (_session == null || !_inGame) return;
        string name = SaveSlots.NameOf(slot);
        _session.Save(_slots.PathOf(slot)).ContinueWith(t => Callable.From(() =>
        {
            if (t.IsFaulted) _menu.ShowMessage("The save failed", t.Exception!.GetBaseException().Message);
            else
            {
                _menu.Toast(string.Format(Inv, "Saved to {0} ({1:0} KB)", name, t.Result.Bytes / 1024.0));
                if (_menu.IsOpen) _menu.Show("main");
            }
        }).CallDeferred());
    }

    string LastSaveText()
    {
        var newest = _slots.Newest();
        return newest == null ? "Nothing is saved yet: this run is lost." : $"The newest save is {newest.Name}: {newest.Detail}. Time since then is lost.";
    }

    /// <summary>The start's scenario file; --scenario NAME (a file in data/scenarios, e.g. dev_food) picks a dev look instead.</summary>
    string Scenario(bool tight) => Path.Combine(_dataDir, "scenarios",
        _args.TryGetValue("scenario", out var sc) && sc.Length > 0 ? (sc.EndsWith(".json", StringComparison.Ordinal) ? sc : sc + ".json") : tight ? "start_tight.json" : "start_4crew.json");

    /// <summary>--album-check DIR: every save in DIR (Runner --save-moments makes them, one at each line of the colony's log) is loaded in
    /// turn and run on until HALE-9 has its picture or gives up; the album is under --saves. The window itself is not drawn. --only TEXT: just
    /// the saves with that in their name; --album-moment ID,...: those moments, whatever the log says.</summary>
    async void AlbumCheck(string dir)
    {
        var files = Directory.GetFiles(dir, "*.mcsave").OrderBy(f => f, StringComparer.Ordinal).ToList();
        _inGame = true;
        for (int i = 0; i < files.Count; i++)
        {
            string name = Path.GetFileNameWithoutExtension(files[i]);
            if (_args.TryGetValue("only", out var only) && !only.Split(',').Any(o => name.Contains(o, StringComparison.Ordinal))) continue;
            var host = ColonyHost.LoadSave(_dataDir, files[i]);
            if (!_args.ContainsKey("album-moment") && !GameSession.AlbumWorth(host)) continue;
            Replace(new GameSession(host, _args, _slots.PathOf(SaveSlots.Autosave), 1));
            RenderingServer.ViewportSetActive(GetTree().Root.GetViewportRid(), false);
            if (!_session!.AlbumIdle) GD.Print($"album check: {name}: {_session.AlbumWaits}");
            while (!_session.AlbumIdle)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                _session.AlbumStep(0.005);
            }
        }
        OS.Kill(OS.GetProcessId());   // every print is on disk; a window never drawn keeps the engine waiting at its end
    }

    public override void _Process(double delta)
    {
        GameSettings.Pace(_inGame && _session != null ? _session.ViewStillS : double.MaxValue);
        if (_frames > 30) _worstFrameMs = Math.Max(_worstFrameMs, delta * 1000);
        if (_press.Count > 0 && _frames >= _pressAt) Press(_press.Dequeue());
        if (_shot != null && ++_frames == _shotFrames)
        {
            var img = GetViewport().GetTexture().GetImage();
            img.SavePng(_shot);
            GD.Print(string.Format(Inv, "shot saved: {0}  |  worst frame {1:0.0} ms  |  {2}", _shot, _worstFrameMs, _session?.PerfLine()));
            GetTree().Quit();
        }
        else if (_shot == null) _frames++;
    }

    /// <summary>Where a click script's target is, in window pixels: faked input counts those, the camera the points of the interface scale.</summary>
    Vector2? InWindow(string target) => target.StartsWith("px:", StringComparison.Ordinal) && target[3..].Split(',') is { Length: 2 } p ? new Vector2(float.Parse(p[0], Inv), float.Parse(p[1], Inv))   // px:X,Y a spot of the window itself: a key on the console
        : _session?.ScreenOf(target) * GetTree().Root.ContentScaleFactor;

    /// <summary>One step of a --press script: a button by its first words, Esc (through the real input), or a wait.</summary>
    void Press(string step)
    {
        _pressAt = _frames + _pressGap;
        if (step.StartsWith("gap:", StringComparison.Ordinal)) { _pressGap = int.Parse(step[4..], Inv); _pressAt = _frames; return; }   // gap:N from here on N frames from one step to the next (fast clicks)
        if (step.StartsWith("wait:", StringComparison.Ordinal)) { _pressAt = _frames + int.Parse(step[5..], Inv); return; }
        if (step.StartsWith("click:", StringComparison.Ordinal))   // click:X,Y a left click at that window spot, through the real input (the OS cursor stays put)
        {
            var xy = step[6..].Split(',');
            var at = new Vector2(float.Parse(xy[0], Inv), float.Parse(xy[1], Inv));
            Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at });
            Input.ParseInputEvent(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, ButtonMask = MouseButtonMask.Left, Pressed = true });
            Input.ParseInputEvent(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = false });
            GD.Print($"press: {step}");
            return;
        }
        if (step.StartsWith("hold:", StringComparison.Ordinal) || step == "letgo")   // hold:X,Y the left button down at that window spot and kept down (move: steps drag it on); letgo: up again where it is
        {
            bool down = step != "letgo";
            if (down) { var xy = step[5..].Split(','); _held = new Vector2(float.Parse(xy[0], Inv), float.Parse(xy[1], Inv)); }
            Input.ParseInputEvent(new InputEventMouseButton { Position = _held, GlobalPosition = _held, ButtonIndex = MouseButton.Left, ButtonMask = down ? MouseButtonMask.Left : 0, Pressed = down });
            GD.Print($"press: {step}");
            return;
        }
        if (step.StartsWith("type:", StringComparison.Ordinal))   // type:WORDS letter by letter, as from the keyboard (a text field has to be open)
        {
            foreach (char ch in step[5..]) Input.ParseInputEvent(new InputEventKey { Unicode = ch, Keycode = (Key)char.ToUpperInvariant(ch), Pressed = true });
            GD.Print($"press: {step}");
            return;
        }
        if (step.StartsWith("move:", StringComparison.Ordinal))   // move:X,Y the mouse to that spot (the ghost follows)
        {
            var xy = step[5..].Split(',');
            var at = new Vector2(float.Parse(xy[0], Inv), float.Parse(xy[1], Inv));
            Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at });
            _held = at;
            GD.Print($"press: {step}");
            return;
        }
        if (step.StartsWith("dragon:", StringComparison.Ordinal))   // dragon:TARGET a drag that is held moves on to there (a street is drawn frame by frame)
        {
            if (InWindow(step[7..]) is not { } at) { GD.Print($"press: {step} NOT ON SCREEN"); return; }
            Input.ParseInputEvent(new InputEventMouseMotion { Position = _held = at, GlobalPosition = at, ButtonMask = MouseButtonMask.Left });
            _pressAt = _frames + 2;
            return;
        }
        if (step.StartsWith("drag:", StringComparison.Ordinal) || step == "drop")
        {
            // drag:T1>T2>... the left button down at T1 and moved on to the others, still held; drop lets it go there (real input)
            var path = step == "drop" ? new List<Vector2> { _held } : step[5..].Split('>').Select(t => InWindow(t)).Where(q => q != null).Select(q => q!.Value).ToList();
            for (int i = 0; i < path.Count; i++)
            {
                Input.ParseInputEvent(new InputEventMouseMotion { Position = path[i], GlobalPosition = path[i], ButtonMask = i > 0 || step == "drop" ? MouseButtonMask.Left : 0 });
                if (i == 0 && step != "drop") Input.ParseInputEvent(new InputEventMouseButton { Position = path[0], GlobalPosition = path[0], ButtonIndex = MouseButton.Left, ButtonMask = MouseButtonMask.Left, Pressed = true });
                _held = path[i];
            }
            if (step == "drop") Input.ParseInputEvent(new InputEventMouseButton { Position = _held, GlobalPosition = _held, ButtonIndex = MouseButton.Left, Pressed = false });
            GD.Print($"press: {step}");
            return;
        }
        if (step.StartsWith("lclick:", StringComparison.Ordinal) || step.StartsWith("rclick:", StringComparison.Ordinal))
        {
            // lclick:TARGET / rclick:TARGET a click on crew:N, building:ID or a ground point X,Y, wherever the camera shows it now (real input)
            bool right = step[0] == 'r';
            if (InWindow(step[7..]) is not { } at) { GD.Print($"press: {step} NOT ON SCREEN"); return; }
            var button = right ? MouseButton.Right : MouseButton.Left;
            Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at });
            Input.ParseInputEvent(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = button, ButtonMask = right ? MouseButtonMask.Right : MouseButtonMask.Left, Pressed = true });
            Input.ParseInputEvent(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = button, Pressed = false });
            GD.Print(string.Format(Inv, "press: {0} at {1:0},{2:0}", step, at.X, at.Y));
            return;
        }
        if (step.StartsWith("dclick:", StringComparison.Ordinal))   // dclick:TARGET a double click there (real input)
        {
            if (InWindow(step[7..]) is not { } at) { GD.Print($"press: {step} NOT ON SCREEN"); return; }
            Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at });
            for (int i = 0; i < 4; i++)
                Input.ParseInputEvent(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, ButtonMask = i % 2 == 0 ? MouseButtonMask.Left : 0, Pressed = i % 2 == 0, DoubleClick = i == 2 });
            GD.Print($"press: {step}");
            return;
        }
        if (step.StartsWith("wheel:", StringComparison.Ordinal))   // wheel:N  N wheel notches at the window's centre (+ in, - out); wheel:N,X,Y at that window spot
        {
            var want = step[6..].Split(',');
            int n = int.Parse(want[0], Inv);
            var at = want.Length == 3 ? new Vector2(float.Parse(want[1], Inv), float.Parse(want[2], Inv)) : GetViewport().GetVisibleRect().Size / 2;
            for (int i = 0; i < Math.Abs(n); i++)
                foreach (bool down in new[] { true, false })     // let go again, as a real wheel does: else the console keeps the mouse and takes no more clicks
                    Input.ParseInputEvent(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = n > 0 ? MouseButton.WheelUp : MouseButton.WheelDown, Pressed = down, Factor = 1 });
            GD.Print($"press: {step}");
            return;
        }
        if (step.StartsWith("box:", StringComparison.Ordinal))   // box:TARGET|TARGET a left drag from one to the other (a box round colonists)
        {
            var ends = step[4..].Split('|');
            if (InWindow(ends[0]) is not { } a || InWindow(ends[1]) is not { } b) { GD.Print($"press: {step} NOT ON SCREEN"); return; }
            Input.ParseInputEvent(new InputEventMouseButton { Position = a, GlobalPosition = a, ButtonIndex = MouseButton.Left, ButtonMask = MouseButtonMask.Left, Pressed = true });
            Input.ParseInputEvent(new InputEventMouseMotion { Position = (a + b) / 2, GlobalPosition = (a + b) / 2, ButtonMask = MouseButtonMask.Left });
            Input.ParseInputEvent(new InputEventMouseMotion { Position = b, GlobalPosition = b, ButtonMask = MouseButtonMask.Left });
            Input.ParseInputEvent(new InputEventMouseButton { Position = b, GlobalPosition = b, ButtonIndex = MouseButton.Left, Pressed = false });
            GD.Print($"press: {step}");
            return;
        }
        if (step.StartsWith("boxhold:", StringComparison.Ordinal))   // boxhold:TARGET|TARGET a left drag held open (release: let go), for shots mid-drag
        {
            var ends = step[8..].Split('|');
            if (InWindow(ends[0]) is not { } a || InWindow(ends[1]) is not { } b) { GD.Print($"press: {step} NOT ON SCREEN"); return; }
            _held = b;
            Input.ParseInputEvent(new InputEventMouseButton { Position = a, GlobalPosition = a, ButtonIndex = MouseButton.Left, ButtonMask = MouseButtonMask.Left, Pressed = true });
            Input.ParseInputEvent(new InputEventMouseMotion { Position = (a + b) / 2, GlobalPosition = (a + b) / 2, ButtonMask = MouseButtonMask.Left });
            Input.ParseInputEvent(new InputEventMouseMotion { Position = b, GlobalPosition = b, ButtonMask = MouseButtonMask.Left });
            GD.Print($"press: {step}");
            return;
        }
        if (step == "release")
        {
            Input.ParseInputEvent(new InputEventMouseButton { Position = _held, GlobalPosition = _held, ButtonIndex = MouseButton.Left, Pressed = false });
            GD.Print("press: release");
            return;
        }
        if (step.StartsWith("keydown:", StringComparison.Ordinal) || step.StartsWith("keyup:", StringComparison.Ordinal))   // keydown:Shift ... keyup:Shift a key held
        {
            bool down = step[3] == 'd';
            var key = OS.FindKeycodeFromString(step[(down ? 8 : 6)..]);
            Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down });
            GD.Print($"press: {step}");
            return;
        }
        if (step.StartsWith("hover:", StringComparison.Ordinal))   // hover:TARGET the mouse over it (a ghost follows)
        {
            if (InWindow(step[6..]) is not { } at) { GD.Print($"press: {step} NOT ON SCREEN"); return; }
            Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at });
            GD.Print($"press: {step}");
            return;
        }
        if (step.StartsWith("deck:", StringComparison.Ordinal)) { _session?.PressDeck(step[5..]); GD.Print($"press: {step}"); return; }   // deck:ID a console button by its id (place:KIND, tab:jobs...)
        if (step.StartsWith("select:", StringComparison.Ordinal)) { _session?.PressDeck(step); GD.Print($"press: {step}"); return; }   // select:ID a building, crew:N or veh:ID picked, wherever it stands
        if (step.StartsWith("key:", StringComparison.Ordinal))   // key:B a key press through the real input
        {
            var key = OS.FindKeycodeFromString(step[4..]);
            Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true });
            Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = false });
            GD.Print($"press: {step}");
            return;
        }
        if (step.StartsWith("thumb:", StringComparison.Ordinal)) { _session?.ShowThumb(step[6..]); _pressAt = _frames + 5; return; }   // thumb:KIND the next card picture (started with --thumb KIND)
        if (step.StartsWith("look:", StringComparison.Ordinal)) { _session?.LookAt(step[5..]); GD.Print($"press: {step}"); return; }   // look:TARGET[,DIST] the camera on it; look:X,Y,DIST,YAW,PITCH
        if (step.StartsWith("shot:", StringComparison.Ordinal))  // shot:NAME a screenshot into the --shots folder, the run goes on
        {
            string dir = _args.TryGetValue("shots", out var d) ? d : ProjectSettings.GlobalizePath("user://shots");
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, step[5..] + ".png");
            GetViewport().GetTexture().GetImage().SavePng(file);
            GD.Print($"shot saved: {file}  |  {_session?.ClockText()}  |  {_session?.PerfLine()}");
            _pressAt = _frames + 1;
            return;
        }
        if (step == "count") { _session?.CountTriangles(); return; }   // what the triangles belong to, printed
        if (step == "clock") { GD.Print($"clock: {_session?.ClockText()}  |  {_session?.PerfLine()}"); return; }   // the time and how fast it runs, printed
        if (step == "picked") { GD.Print($"picked: {_session?.PickedText()}"); return; }   // what is picked, printed, and the ice spots there are to pick
        if (step == "quit") { GetTree().Quit(); return; }
        if (step == "esc")
        {
            Input.ParseInputEvent(new InputEventKey { Keycode = Key.Escape, PhysicalKeycode = Key.Escape, Pressed = true });
            Input.ParseInputEvent(new InputEventKey { Keycode = Key.Escape, PhysicalKeycode = Key.Escape, Pressed = false });
            GD.Print("press: esc");
            return;
        }
        GD.Print(_menu.Press(step) ? $"press: {step}" : $"press: {step} NOT FOUND (or disabled)");
    }

    static Dictionary<string, string> ParseArgs(string[] args)
    {
        var d = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int i = 0; i < args.Length; i++)
        {
            if (!args[i].StartsWith("--", StringComparison.Ordinal)) continue;
            string key = args[i][2..];
            bool hasValue = i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal);
            d[key] = hasValue ? args[++i] : "";
        }
        return d;
    }
}

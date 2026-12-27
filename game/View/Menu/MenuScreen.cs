namespace MarsColony.View;

/// <summary>Which menu: the start screen at launch, or the pause menu over a run.</summary>
public enum MenuMode { Start, Pause }

/// <summary>
/// The main menu and the pause menu, in the old game's look (its MainMenu and card template, rewritten): a dimmed backdrop that
/// swallows every click, and a centred dark card with a title, a START / PAUSED pill, a subtitle, a stack of outlined buttons
/// and a hint line. It only shows choices and raises events; Main does the work.
/// </summary>
public sealed partial class MenuScreen : CanvasLayer
{
    public event Action<bool>? NewGamePressed;          // true: the tight power start
    public event Action? ContinuePressed, ResumePressed, QuitToMenuPressed, QuitPressed;
    public event Action<string>? SavePressed, LoadPressed;

    public Func<SaveSlots> Slots { get; set; } = null!;
    public Func<string> LastSaveText { get; set; } = () => "";
    /// <summary>The game's version number (data/display.json), in the start screen's bottom left corner.</summary>
    public string Version { get; set; } = "";
    /// <summary>Local solar hour a new run starts at (laws.json start_hour), for the New game hint.</summary>
    public double StartHour { get; set; } = 8.0;

    const int ButtonW = 300, ButtonH = 42, ButtonFont = 18, SlotW = 470, SlotH = 58, SlotFont = 15;
    static readonly Color Ink = MetalPaint.Ink, InkDim = MetalPaint.InkDim;

    readonly Control _root = new() { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
    readonly ColorRect _backdrop = new() { MouseFilter = Control.MouseFilterEnum.Stop };
    readonly ConsoleWindow _win = new("MARS COLONY", closes: false, padding: 18);
    readonly Label _subtitle = new(), _hint = new();
    // the start screen: no window, the words straight on the picture, down its left side
    readonly Control _title = new() { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
    readonly VBoxContainer _column = new(), _box = new();
    readonly VBoxContainer _buttons = new();
    readonly Label _toast = new() { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
    double _toastUntil;
    // in play a toast lies over the world but under the console and its cards (a lesson, the keys, a confirm); with the menu open it moves to the
    // foot of the screen, clear of the menu's window
    readonly CanvasLayer _underCards = new() { Layer = 0 };
    string _subtitleText = "";
    Action? _back;   // what Esc does on the screen shown

    public bool IsOpen => _root.Visible;
    public MenuMode Mode { get; private set; }

    public override void _Ready()
    {
        Layer = 60;   // over the console and its cards
        ProcessMode = ProcessModeEnum.Always;
        _root.Theme = MetalPaint.ConsoleTheme(16);
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        _backdrop.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(_backdrop);

        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(center);
        center.AddChild(_win);
        var box = _box;
        box.AddThemeConstantOverride("separation", 8);
        _win.Put(box);
        _subtitle.AddThemeFontSizeOverride("font_size", 15);
        _subtitle.AddThemeColorOverride("font_color", InkDim);
        box.AddChild(_subtitle);
        box.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });
        _buttons.AddThemeConstantOverride("separation", 8);
        box.AddChild(_buttons);
        _hint.AddThemeFontSizeOverride("font_size", 13);
        _hint.AddThemeColorOverride("font_color", InkDim);
        _hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _hint.CustomMinimumSize = new Vector2(ButtonW, 0);
        box.AddChild(_hint);

        BuildTitle();
        // the toast ("Saved to Slot 1"): shows with the menu open or closed
        var toastBox = new StyleBoxFlat { BgColor = new Color(0.07f, 0.1f, 0.14f, 0.94f), BorderColor = new Color(0.55f, 0.65f, 0.75f, 0.4f),
            ContentMarginLeft = 14, ContentMarginRight = 14, ContentMarginTop = 6, ContentMarginBottom = 7 };
        toastBox.SetBorderWidthAll(1);
        toastBox.SetCornerRadiusAll(6);
        _toast.AddThemeStyleboxOverride("normal", toastBox);
        _toast.AddThemeFontOverride("font", MetalPaint.Face);
        _toast.AddThemeFontSizeOverride("font_size", 15);
        _toast.AddThemeColorOverride("font_color", Ink);
        _toast.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop);
        _toast.GrowHorizontal = Control.GrowDirection.Both;
        _toast.OffsetTop = 70;
        AddChild(_underCards);
        _underCards.AddChild(_toast);
    }

    void BuildTitle()
    {
        _title.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(_title);
        var ramp = new Gradient { InterpolationMode = Gradient.InterpolationModeEnum.Cubic, Colors = [new(0.02f, 0.015f, 0.02f, 0.88f), new(0.02f, 0.015f, 0.02f, 0.60f), new(0.02f, 0.015f, 0.02f, 0.18f), new(0.02f, 0.015f, 0.02f, 0)], Offsets = [0, 0.38f, 0.75f, 1] };
        var shade = new TextureRect { Texture = new GradientTexture2D { Gradient = ramp, Width = 256, Height = 4 }, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = Control.MouseFilterEnum.Ignore };
        shade.SetAnchorsPreset(Control.LayoutPreset.LeftWide);
        shade.AnchorRight = 0.8f;
        _title.AddChild(shade);
        var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        margin.SetAnchorsPreset(Control.LayoutPreset.LeftWide);
        margin.AddThemeConstantOverride("margin_left", 84);
        _title.AddChild(margin);
        _column.Alignment = BoxContainer.AlignmentMode.Center;
        _column.MouseFilter = Control.MouseFilterEnum.Ignore;
        _column.AddThemeConstantOverride("separation", 6);
        margin.AddChild(_column);
        var name = new Label { Text = "MARS COLONY" };
        name.AddThemeFontOverride("font", new FontVariation { BaseFont = MetalPaint.Bold, SpacingGlyph = 9 });
        name.AddThemeFontSizeOverride("font_size", 52);
        name.AddThemeColorOverride("font_color", new Color(0.97f, 0.93f, 0.88f));
        _column.AddChild(name);
        _column.AddChild(new ColorRect { Color = MetalPaint.HazardPaint, CustomMinimumSize = new Vector2(72, 3), SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin });
        // plain words for buttons: a bar comes up beside the one under the mouse
        static StyleBoxFlat Row(Color fill, Color bar)
        {
            var b = new StyleBoxFlat { BgColor = fill, BorderColor = bar, ContentMarginLeft = 14, ContentMarginRight = 14, ContentMarginTop = 6, ContentMarginBottom = 7 };
            b.BorderWidthLeft = 3;
            return b;
        }
        var t = new Theme();
        t.SetStylebox("normal", "Button", Row(Colors.Transparent, Colors.Transparent));
        t.SetStylebox("disabled", "Button", Row(Colors.Transparent, Colors.Transparent));
        t.SetStylebox("hover", "Button", Row(new Color(1, 1, 1, 0.07f), MetalPaint.HazardPaint));
        t.SetStylebox("pressed", "Button", Row(new Color(1, 1, 1, 0.12f), MetalPaint.HazardPaint));
        t.SetColor("font_color", "Button", new Color(0.90f, 0.88f, 0.85f));
        t.SetColor("font_hover_color", "Button", Colors.White);
        t.SetColor("font_disabled_color", "Button", new Color(0.62f, 0.60f, 0.58f, 0.55f));
        _column.Theme = t;
        var version = new Label { Text = $"v{Version}", MouseFilter = Control.MouseFilterEnum.Ignore };
        version.AddThemeFontOverride("font", MetalPaint.Face);
        version.AddThemeFontSizeOverride("font_size", 15);
        version.AddThemeColorOverride("font_color", new Color(0.90f, 0.88f, 0.85f, 0.6f));
        version.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft, Control.LayoutPresetMode.Minsize);
        version.GrowVertical = Control.GrowDirection.Begin;
        version.OffsetLeft = 84; version.OffsetBottom = -28;
        _title.AddChild(version);
    }

    public override void _Process(double delta)
    {
        if (_toast.Visible && (_toast.GetParent() == this) != IsOpen) PlaceToast();
        for (int i = 0; i < _plays.Count; i++) if (SoundDesk.Current is { } desk && (_plays[i].Text == "Stop") != (desk.Trying == i)) _plays[i].Text = desk.Trying == i ? "Stop" : "Play";
        if (_toast.Visible && Time.GetTicksMsec() / 1000.0 > _toastUntil) _toast.Visible = false;
    }

    public void Toast(string text, double seconds = 3)
    {
        _toast.Text = text;
        _toast.Visible = true;
        PlaceToast();
        _toastUntil = Time.GetTicksMsec() / 1000.0 + seconds;
    }

    void PlaceToast()
    {
        if ((_toast.GetParent() == this) != IsOpen) _toast.Reparent(IsOpen ? this : _underCards);
        _toast.SetAnchorsAndOffsetsPreset(IsOpen ? Control.LayoutPreset.CenterBottom : Control.LayoutPreset.CenterTop);
        _toast.ResetSize();
        _toast.OffsetLeft = -_toast.Size.X / 2; _toast.OffsetRight = _toast.Size.X / 2;
        if (IsOpen) { _toast.OffsetTop = -56; _toast.OffsetBottom = -56 + _toast.Size.Y; } else { _toast.OffsetTop = 70; _toast.OffsetBottom = 70 + _toast.Size.Y; }
    }

    public void Open(MenuMode mode, string subtitle)
    {
        Mode = mode;
        bool start = mode == MenuMode.Start;
        _title.Visible = start; _win.Visible = !start;
        if (start && _box.GetParent() != _column) _box.Reparent(_column); else if (!start && _box.GetParent() == _column) { _column.RemoveChild(_box); _win.Put(_box); }
        _subtitleText = subtitle;
        _win.Note = mode == MenuMode.Pause ? "Paused" : "";
        ShowMain();
        _root.Visible = true;
    }

    public void Close() { _root.Visible = false; LeaveSound(); }

    void LeaveSound() { _plays.Clear(); if (SoundDesk.Current is { } desk) desk.Balancing = false; }

    /// <summary>A screen by name, for the --screen shot switch: main, new, load, save, settings.</summary>
    public void Show(string screen)
    {
        switch (screen)
        {
            case "new": ShowNewGame(); break;
            case "load": ShowSlots(save: false); break;
            case "save": ShowSlots(save: true); break;
            case "settings": ShowSettings(); break;
            case "sound": ShowSound(); break;
            default: ShowMain(); break;
        }
    }

    /// <summary>A message with a Back button (a save that does not load, a failed save).</summary>
    public void ShowMessage(string title, string text)
    {
        Clear(title, Mode == MenuMode.Pause ? 0.62f : 0.86f);
        var words = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(SlotW, 0) };
        words.AddThemeFontSizeOverride("font_size", 15);
        words.AddThemeColorOverride("font_color", Ink);
        _buttons.AddChild(words);
        _buttons.AddChild(Button("Back", ShowMain));
        Hint("");
    }

    void ShowMain()
    {
        Clear(_subtitleText, Mode == MenuMode.Pause ? 0.62f : 0.45f);
        _back = Mode == MenuMode.Pause ? () => ResumePressed?.Invoke() : null;
        if (Mode == MenuMode.Start)
        {
            var newest = Slots().Newest();
            if (newest != null) _buttons.AddChild(Button("Continue", () => ContinuePressed?.Invoke(), $"{newest.Name}: {newest.Detail}"));
            _buttons.AddChild(Button("New game", ShowNewGame, "Normal start or tight power start"));
            if (newest != null) _buttons.AddChild(Button("Load", () => ShowSlots(save: false), "Pick a save to load"));
            _buttons.AddChild(Button("Settings", ShowSettings, "Window, UI scale, auto-slow, volume"));
            _buttons.AddChild(Button("Quit", () => QuitPressed?.Invoke(), "Quit to the desktop"));
            Hint(newest != null ? $"Continue: {newest.Name}, {newest.Detail}" : "");
        }
        else
        {
            _buttons.AddChild(Button("Resume", () => ResumePressed?.Invoke()));
            _buttons.AddChild(Button("Save", () => ShowSlots(save: true), "Save the run to a slot"));
            _buttons.AddChild(Button("Load", () => ShowSlots(save: false), "Load a save: it replaces this run"));
            _buttons.AddChild(Button("Settings", ShowSettings, "Window, UI scale, auto-slow, volume"));
            _buttons.AddChild(Button("Quit to menu", ConfirmQuit, "Back to the start screen"));
            Hint("Esc: back to the game");
        }
    }

    void ShowNewGame()
    {
        Clear("New game", 0.6f);
        _back = ShowMain;
        _buttons.AddChild(CardButton("Normal start", "Four crew, a base and enough power to learn on", true, () => NewGamePressed?.Invoke(false)));
        _buttons.AddChild(CardButton("Tight power start", "Four crew and half the power, with more to run. Something is always dark", true, () => NewGamePressed?.Invoke(true)));
        _buttons.AddChild(Button("Back", ShowMain));
        Hint($"Both start at sol 0, {(int)StartHour:00}:{(int)Math.Round(StartHour % 1 * 60):00}");
    }

    void ShowSlots(bool save)
    {
        Clear(save ? "Save the run to a slot" : "Load a save", Mode == MenuMode.Pause ? 0.62f : 0.6f);
        _back = ShowMain;
        var slots = Slots();
        foreach (var line in slots.All())
        {
            if (save && line.Slot == SaveSlots.Autosave) continue;
            bool enabled = save || line.CanLoad;
            string detail = line.Detail;
            _buttons.AddChild(CardButton(line.Name, detail, enabled, () =>
            {
                if (save) SavePressed?.Invoke(line.Slot);
                else if (Mode == MenuMode.Pause) ConfirmLoad(line);
                else LoadPressed?.Invoke(line.Slot);
            }));
        }
        _buttons.AddChild(Button("Back", ShowMain));
        Hint(save ? "The game also saves by itself once a sol"
                  : Mode == MenuMode.Pause ? "Loading replaces this run" : "Saves from an older version of the game cannot be loaded");
    }

    void ConfirmLoad(SlotLine line)
    {
        Clear("Load this save?", 0.62f);
        _back = () => ShowSlots(save: false);
        _buttons.AddChild(CardButton(line.Name, line.Detail, false, () => { }));
        _buttons.AddChild(Button("Load", () => LoadPressed?.Invoke(line.Slot), "Replaces this run"));
        _buttons.AddChild(Button("Cancel", () => ShowSlots(save: false)));
        Hint(LastSaveText());
    }

    void ConfirmQuit()
    {
        Clear("Quit to the menu?", 0.62f);
        _back = ShowMain;
        _buttons.AddChild(Button("Quit to menu", () => QuitToMenuPressed?.Invoke()));
        _buttons.AddChild(Button("Save first", () => ShowSlots(save: true)));
        _buttons.AddChild(Button("Cancel", ShowMain));
        Hint(LastSaveText());
    }

    void ShowSettings()
    {
        Clear("Settings", Mode == MenuMode.Pause ? 0.62f : 0.6f);
        _back = ShowMain;
        var root = GetTree().Root;
        Button? window = null, size = null, scale = null, vsync = null, slow = null, lessons = null, volume = null;
        window = Button("", () =>
        {
            GameSettings.SetWindow(root, (GameSettings.WindowMode)(((int)GameSettings.Shown + 1) % 3));
            Refresh();
        }, "Window, maximized window or fullscreen. F11 flips it for now");
        size = Button("", () =>
        {
            int i = Array.IndexOf(GameSettings.Sizes, GameSettings.Size);
            GameSettings.SetSize(root, GameSettings.Sizes[(i + 1) % GameSettings.Sizes.Length]);
            Refresh();
        }, "The window's size (switches to a window)");
        scale = Button("", () =>
        {
            int i = Array.IndexOf(GameSettings.Scales, GameSettings.UiScale);
            GameSettings.SetUiScale(root, GameSettings.Scales[(i + 1) % GameSettings.Scales.Length]);
            Refresh();
        }, "The size of the console, the strip and the menus");
        slow = Button("", () => { GameSettings.SetAutoSlow(!GameSettings.AutoSlow); Refresh(); },
            "On: a new warning or critical row in Needs you drops 5x and 10x to 1x, and 2x at night");
        vsync = Button("", () => { GameSettings.SetVsync(!GameSettings.Vsync); Refresh(); },
            "Off: the view follows your hand sooner, with more frames a second while you move it. On: every frame waits for the monitor, so nothing can tear and the graphics card stays cooler");
        lessons = Button("", () => { GameSettings.SetLessons(!GameSettings.Lessons); Refresh(); },
            "On: HALE-9 explains the first things in a new game, one at a time, from the first one again");
        volume = Button("", ShowSound, "How loud: the world, HALE-9's signals, the console");
        void Refresh()
        {
            window!.Text = $"Display: {GameSettings.WindowText}";
            size!.Text = $"Window size: {GameSettings.SizeText}";
            scale!.Text = $"UI scale: {GameSettings.ScaleText}";
            slow!.Text = $"Auto-slow on warnings: {(GameSettings.AutoSlow ? "on" : "off")}";
            vsync!.Text = $"Vsync: {(GameSettings.Vsync ? "on" : "off")}";
            lessons!.Text = $"HALE-9's first lessons: {(GameSettings.Lessons ? "on" : "off")}";
            volume!.Text = $"Sound: {GameSettings.VolumeText}";
        }
        Refresh();
        foreach (var b in new[] { window, size, scale, vsync, slow, lessons, volume }) _buttons.AddChild(b);
        _buttons.AddChild(Button("Back", ShowMain));
        Hint("Click a line to change it; it applies now and is kept for the next start");
    }

    /// <summary>The volumes on the left, the fine balance (one slider per group of data/sounds.json) on the right; all heard as they move, with the world at the level it has in play.</summary>
    void ShowSound()
    {
        Clear("Sound", Mode == MenuMode.Pause ? 0.3f : 0.45f);      // the colony stays in sight
        var desk = SoundDesk.Current;
        if (desk != null) desk.Balancing = true;
        _back = () => { GameSettings.SaveSound(); ShowSettings(); };
        var sides = new HBoxContainer();
        sides.AddThemeConstantOverride("separation", 28);
        _buttons.AddChild(sides);
        VBoxContainer Side(int gap) { var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", gap); sides.AddChild(v); return v; }
        var left = Side(8);

        var sliders = new List<HSlider>();
        void Volume(string name, string tip, float value)
        {
            var (row, bar) = SliderRow(name, tip, value * 100, 100, ButtonW * 0.42f, 110, ButtonH, ButtonFont);
            sliders.Add(bar);
            bar.ValueChanged += _ => GameSettings.SetVolumes((float)sliders[0].Value / 100, (float)sliders[1].Value / 100, (float)sliders[2].Value / 100, (float)sliders[3].Value / 100);
            bar.DragEnded += _ => { GameSettings.SaveSound(); SoundDesk.Current?.Ui(sliders.IndexOf(bar) == 2 ? "clear" : "click"); };      // a taste of it
            left.AddChild(row);
        }
        Volume("Everything", "All of it together", GameSettings.Volume);
        Volume("The world", "Wind, machines, airlocks, rovers and boots", GameSettings.WorldVolume);
        Volume("HALE-9", "Alarms, warnings and good news", GameSettings.SignalVolume);
        Volume("Console", "Keys and buttons", GameSettings.UiVolume);
        Button? mute = null;
        mute = Button("", () => { GameSettings.SetMuted(!GameSettings.Muted); Words(); }, "All sound off, the sliders kept as they are");
        void Words() => mute!.Text = $"Mute: {(GameSettings.Muted ? "on" : "off")}";
        Words();
        left.AddChild(mute);
        if (desk != null)
        {
            left.AddChild(Button("Copy my values", () =>
            {
                DisplayServer.ClipboardSet(GameSettings.SoundLine(desk.Book));
                GD.Print("copied: " + DisplayServer.ClipboardGet());
                Toast("Copied. Paste it anywhere to send your balance", 6);
            }, "All the numbers on this page as one line of text"));
            left.AddChild(Button("Back to standard", () => { GameSettings.StandardSound(); ShowSound(); }, "Every slider as the game comes"));
        }
        left.AddChild(Button("Back", _back));

        if (desk != null)
        {
            var right = Side(4);
            var head = new Label { Text = "Fine balance: 100% is standard" };
            head.AddThemeFontSizeOverride("font_size", 15);
            head.AddThemeColorOverride("font_color", InkDim);
            right.AddChild(head);
            for (int i = 0; i < desk.Book.Groups.Count; i++)
            {
                int group = i;
                var g = desk.Book.Groups[i];
                var (row, bar) = SliderRow(g.Name, g.Tip, GameSettings.BalanceOf(g.Id), GameSettings.BalanceMost, 150, 190, 34, 16);
                bar.ValueChanged += v => GameSettings.SetBalance(g.Id, (int)v);
                bar.DragEnded += _ => GameSettings.SaveSound();
                var play = new Button { Text = "Play", TooltipText = "Hear it now, whether or not it is happening", CustomMinimumSize = new Vector2(62, 30), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, FocusMode = Control.FocusModeEnum.None, Name = $"Play_{g.Id}" };
                play.AddThemeFontSizeOverride("font_size", 15);
                play.Pressed += () => desk.Try(desk.Trying == group ? -1 : group);
                row.AddChild(play);
                _plays.Add(play);
                right.AddChild(row);
            }
        }
        Hint("What you set here is heard at the level it has in play. Outside is quiet and dull: there is hardly any air to carry a sound");
    }

    readonly List<Button> _plays = new();      // the Play buttons of the Sound page, by group

    static (HBoxContainer Row, HSlider Bar) SliderRow(string name, string tip, float value, float most, float nameW, float barW, float height, int font)
    {
        var row = new HBoxContainer { CustomMinimumSize = new Vector2(ButtonW, height), TooltipText = tip };
        var label = new Label { Text = name, CustomMinimumSize = new Vector2(nameW, 0), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        var number = new Label { CustomMinimumSize = new Vector2(48, 0), HorizontalAlignment = HorizontalAlignment.Right, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        foreach (var l in new[] { label, number }) l.AddThemeFontSizeOverride("font_size", font);
        var bar = new HSlider { MinValue = 0, MaxValue = most, Step = 5, Value = Math.Round(value), FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(barW, 0), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, TooltipText = tip };
        number.Text = $"{bar.Value:0}%";
        bar.ValueChanged += v => number.Text = $"{v:0}%";
        row.AddChild(label); row.AddChild(bar); row.AddChild(number);
        return (row, bar);
    }

    void Clear(string subtitle, float dim)
    {
        foreach (var child in _buttons.GetChildren()) { _buttons.RemoveChild(child); child.QueueFree(); }
        LeaveSound();
        _subtitle.Text = subtitle;
        _backdrop.Color = new Color(0.02f, 0.03f, 0.05f, Mode == MenuMode.Start ? 0 : dim);   // the start screen has its own shade, down the side the words are on
    }

    void Hint(string text) { _hint.Text = text; _hint.Visible = text.Length > 0; }

    public override void _Input(InputEvent e)
    {
        if (!IsOpen || e is not InputEventKey k) return;
        if (k.Pressed && !k.Echo && k.Keycode == Key.Escape) _back?.Invoke();
        GetViewport().SetInputAsHandled();   // the game under the menu hears no keys
    }

    /// <summary>Presses the enabled button whose text (or name) starts with these words (the --press click script).</summary>
    public bool Press(string words)
    {
        foreach (var child in _buttons.FindChildren("*", "BaseButton", true, false))
            if (child is Button b && !b.Disabled && (b.Text.StartsWith(words, StringComparison.Ordinal) || b.Name.ToString().StartsWith(words, StringComparison.Ordinal))) { b.EmitSignal(BaseButton.SignalName.Pressed); return true; }
        return false;
    }

    Button Button(string text, Action pressed, string? tooltip = null, bool disabled = false)
    {
        var b = new Button { Text = text, TooltipText = tooltip ?? "", CustomMinimumSize = new Vector2(ButtonW, ButtonH), Disabled = disabled, FocusMode = Control.FocusModeEnum.None,
            Alignment = Mode == MenuMode.Start ? HorizontalAlignment.Left : HorizontalAlignment.Center };
        b.AddThemeFontSizeOverride("font_size", Mode == MenuMode.Start ? ButtonFont + 4 : ButtonFont);
        b.Pressed += pressed;
        return b;
    }

    static Button CardButton(string name, string detail, bool enabled, Action pressed)
    {
        var b = new Button
        {
            Text = name + "\n" + detail, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(SlotW, SlotH),
            Disabled = !enabled, Alignment = HorizontalAlignment.Left, AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        b.AddThemeFontSizeOverride("font_size", SlotFont);
        b.Pressed += pressed;
        return b;
    }
}

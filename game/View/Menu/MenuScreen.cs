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
    /// <summary>Local solar hour a new run starts at (laws.json start_hour), for the New game hint.</summary>
    public double StartHour { get; set; } = 8.0;

    const int ButtonW = 300, ButtonH = 42, ButtonFont = 18, SlotW = 470, SlotH = 58, SlotFont = 15;
    static readonly Color Ink = new(0.92f, 0.94f, 0.96f), InkDim = new(0.72f, 0.77f, 0.83f);
    static readonly string[] Faces = { "Segoe UI", "Inter", "Noto Sans", "DejaVu Sans", "sans-serif" };
    static readonly Font Body = new SystemFont { FontNames = Faces, FontWeight = 400 };
    static readonly Font TitleFace = new SystemFont { FontNames = Faces, FontWeight = 600 };

    readonly Control _root = new() { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
    readonly ColorRect _backdrop = new() { MouseFilter = Control.MouseFilterEnum.Stop };
    readonly Label _title = new() { Text = "Mars Colony" }, _subtitle = new(), _hint = new();
    readonly Label _pill = new();
    readonly StyleBoxFlat _pillStyle = new() { DrawCenter = false };
    readonly VBoxContainer _buttons = new();
    readonly Label _toast = new() { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
    double _toastUntil;
    string _subtitleText = "";
    Action? _back;   // what Esc does on the screen shown

    public bool IsOpen => _root.Visible;
    public MenuMode Mode { get; private set; }

    public override void _Ready()
    {
        Layer = 60;   // over the console and its cards
        ProcessMode = ProcessModeEnum.Always;
        _root.Theme = new Theme { DefaultFont = Body, DefaultFontSize = 14 };
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        _backdrop.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(_backdrop);

        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(center);
        var card = new PanelContainer();
        var style = new StyleBoxFlat { BgColor = new Color(0.07f, 0.1f, 0.14f), BorderColor = new Color(0.55f, 0.65f, 0.75f, 0.28f),
            ContentMarginLeft = 14, ContentMarginRight = 14, ContentMarginTop = 10, ContentMarginBottom = 12 };
        style.SetBorderWidthAll(1);
        style.SetCornerRadiusAll(8);
        style.ShadowColor = new Color(0, 0, 0, 0.45f);
        style.ShadowSize = 18;
        card.AddThemeStyleboxOverride("panel", style);
        center.AddChild(card);

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        card.AddChild(box);
        var head = new HBoxContainer();
        _title.AddThemeFontOverride("font", TitleFace);
        _title.AddThemeFontSizeOverride("font_size", 15);
        _title.AddThemeColorOverride("font_color", Ink);
        _title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        head.AddChild(_title);
        var pill = new PanelContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        _pillStyle.SetBorderWidthAll(1);
        _pillStyle.SetCornerRadiusAll(11);
        _pillStyle.BorderColor = new Color(1, 1, 1, 0.55f);
        _pillStyle.ContentMarginLeft = _pillStyle.ContentMarginRight = 7;
        _pillStyle.ContentMarginTop = 0; _pillStyle.ContentMarginBottom = 1;
        pill.AddThemeStyleboxOverride("panel", _pillStyle);
        _pill.AddThemeFontSizeOverride("font_size", 12);
        _pill.AddThemeColorOverride("font_color", Ink);
        pill.AddChild(_pill);
        head.AddChild(pill);
        box.AddChild(head);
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

        // the toast ("Saved to Slot 1"): shows with the menu open or closed
        var toastBox = new StyleBoxFlat { BgColor = new Color(0.07f, 0.1f, 0.14f, 0.94f), BorderColor = new Color(0.55f, 0.65f, 0.75f, 0.4f),
            ContentMarginLeft = 14, ContentMarginRight = 14, ContentMarginTop = 6, ContentMarginBottom = 7 };
        toastBox.SetBorderWidthAll(1);
        toastBox.SetCornerRadiusAll(6);
        _toast.AddThemeStyleboxOverride("normal", toastBox);
        _toast.AddThemeFontOverride("font", Body);
        _toast.AddThemeFontSizeOverride("font_size", 15);
        _toast.AddThemeColorOverride("font_color", Ink);
        _toast.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop);
        _toast.GrowHorizontal = Control.GrowDirection.Both;
        _toast.OffsetTop = 70;
        AddChild(_toast);
    }

    public override void _Process(double delta)
    {
        if (_toast.Visible && Time.GetTicksMsec() / 1000.0 > _toastUntil) _toast.Visible = false;
    }

    public void Toast(string text, double seconds = 3)
    {
        _toast.Text = text;
        _toast.Visible = true;
        _toast.ResetSize();
        _toast.OffsetLeft = -_toast.Size.X / 2; _toast.OffsetRight = _toast.Size.X / 2;
        _toastUntil = Time.GetTicksMsec() / 1000.0 + seconds;
    }

    public void Open(MenuMode mode, string subtitle)
    {
        Mode = mode;
        _subtitleText = subtitle;
        _pill.Text = mode == MenuMode.Pause ? "PAUSED" : "START";
        ShowMain();
        _root.Visible = true;
    }

    public void Close() => _root.Visible = false;

    /// <summary>A screen by name, for the --screen shot switch: main, new, load, save, settings.</summary>
    public void Show(string screen)
    {
        switch (screen)
        {
            case "new": ShowNewGame(); break;
            case "load": ShowSlots(save: false); break;
            case "save": ShowSlots(save: true); break;
            case "settings": ShowSettings(); break;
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
            _buttons.AddChild(Button("New game", ShowNewGame, "Normal start or tight power start"));
            _buttons.AddChild(Button("Continue", () => ContinuePressed?.Invoke(),
                newest != null ? $"{newest.Name}: {newest.Detail}" : "No save yet", disabled: newest == null));
            _buttons.AddChild(Button("Load", () => ShowSlots(save: false), "Pick a save to load"));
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
        _buttons.AddChild(CardButton("Normal start", "4 crew in the T1 base: an airlock, six solar tiles, a battery bank and a Kilopower", true, () => NewGamePressed?.Invoke(false)));
        _buttons.AddChild(CardButton("Tight power start", "Half the power plant: three solar tiles and the small Kilopower, plus a grow room, a workshop and a lab. The solver has to cut", true, () => NewGamePressed?.Invoke(true)));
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
        Hint(save ? "Three slots; the autosave is written once a sol. Saves live in the game's user folder, in saves"
                  : Mode == MenuMode.Pause ? "Loading replaces this run" : "A save from another format or other building data says so and cannot be loaded");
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
        Button? window = null, size = null, scale = null, slow = null, volume = null;
        window = Button("", () =>
        {
            GameSettings.SetWindow(root, (GameSettings.WindowMode)(((int)GameSettings.Window + 1) % 3));
            Refresh();
        }, "Window, maximized window or fullscreen");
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
            "On: a new warning or critical row in Needs you drops 6x and 10x to 1x");
        volume = Button("", () =>
        {
            float v = GameSettings.Volume >= 0.999f ? 0 : Mathf.Snapped(GameSettings.Volume + 0.2f, 0.2f);
            GameSettings.SetVolume(v);
            Refresh();
        }, "A placeholder: the game has no sounds yet");
        void Refresh()
        {
            window!.Text = $"Display: {GameSettings.WindowText}";
            size!.Text = $"Window size: {GameSettings.SizeText}";
            scale!.Text = $"UI scale: {GameSettings.ScaleText}";
            slow!.Text = $"Auto-slow on warnings: {(GameSettings.AutoSlow ? "on" : "off")}";
            volume!.Text = $"Volume: {GameSettings.VolumeText} (no sounds yet)";
        }
        Refresh();
        foreach (var b in new[] { window, size, scale, slow, volume }) _buttons.AddChild(b);
        _buttons.AddChild(Button("Back", ShowMain));
        Hint("Click a line to change it; it applies now and is kept for the next start");
    }

    void Clear(string subtitle, float dim)
    {
        foreach (var child in _buttons.GetChildren()) { _buttons.RemoveChild(child); child.QueueFree(); }
        _subtitle.Text = subtitle;
        _backdrop.Color = new Color(0.02f, 0.03f, 0.05f, dim);
    }

    void Hint(string text) { _hint.Text = text; _hint.Visible = text.Length > 0; }

    public override void _Input(InputEvent e)
    {
        if (!IsOpen || e is not InputEventKey k) return;
        if (k.Pressed && !k.Echo && k.Keycode == Key.Escape) _back?.Invoke();
        GetViewport().SetInputAsHandled();   // the game under the menu hears no keys
    }

    /// <summary>Presses the enabled button whose text starts with these words (the --press click script).</summary>
    public bool Press(string words)
    {
        foreach (var child in _buttons.GetChildren())
            if (child is Button b && !b.Disabled && b.Text.StartsWith(words, StringComparison.Ordinal)) { b.EmitSignal(BaseButton.SignalName.Pressed); return true; }
        return false;
    }

    static Button Button(string text, Action pressed, string? tooltip = null, bool disabled = false)
    {
        var b = new Button { Text = text, TooltipText = tooltip ?? "", CustomMinimumSize = new Vector2(ButtonW, ButtonH), Disabled = disabled, FocusMode = Control.FocusModeEnum.None };
        Outline(b);
        b.AddThemeFontSizeOverride("font_size", ButtonFont);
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
        Outline(b);
        b.AddThemeFontSizeOverride("font_size", SlotFont);
        b.Pressed += pressed;
        return b;
    }

    /// <summary>The old card button: a thin white outline that brightens on hover, a faint fill.</summary>
    static void Outline(Button b)
    {
        foreach (var (state, alpha, fill) in new[] { ("normal", 0.35f, 0.04f), ("hover", 0.6f, 0.1f), ("pressed", 0.8f, 0.2f), ("hover_pressed", 0.8f, 0.2f), ("focus", 0.35f, 0.04f), ("disabled", 0.12f, 0f) })
        {
            var s = new StyleBoxFlat { BorderColor = new Color(1, 1, 1, alpha), BgColor = new Color(1, 1, 1, fill), ContentMarginLeft = 12, ContentMarginRight = 12, ContentMarginTop = 3, ContentMarginBottom = 3 };
            s.SetBorderWidthAll(1);
            s.SetCornerRadiusAll(6);
            b.AddThemeStyleboxOverride(state, s);
        }
        b.AddThemeColorOverride("font_color", Ink);
        b.AddThemeColorOverride("font_hover_color", Colors.White);
        b.AddThemeColorOverride("font_disabled_color", new Color(1, 1, 1, 0.35f));
    }
}

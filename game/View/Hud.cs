using System.Globalization;
using MarsColony.Advice;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// The screen: the top strip (real amounts and forecast clocks), the time controls, the measured costs, and the why card
/// for whatever is clicked, with its lever (bump a band up or down, switch it off). Text comes from Advice; numbers from snapshots.
/// </summary>
public sealed partial class Hud : CanvasLayer
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static readonly Color Ink = new(0.93f, 0.9f, 0.85f), Dim = new(0.7f, 0.66f, 0.6f), Warn = new(1f, 0.7f, 0.3f), Bad = new(1f, 0.42f, 0.35f), Good = new(0.6f, 0.92f, 0.6f);

    Label _time = null!, _perf = null!, _help = null!;
    readonly Dictionary<string, Label> _chips = new();
    readonly List<Button> _speedButtons = new();
    PanelContainer _card = null!;
    Label _cardTitle = null!, _cardWhy = null!;
    VBoxContainer _cardLines = null!;
    HBoxContainer _cardButtons = null!;
    Button _up = null!, _down = null!, _switch = null!;

    public event Action<int>? SpeedPicked;       // index into the ladder
    public event Action<int>? BumpPressed;       // -1 up, +1 down
    public event Action? SwitchPressed;
    public event Action? CardClosed;

    public override void _Ready()
    {
        var theme = new Theme { DefaultFontSize = 15 };
        var root = new Control { Theme = theme, MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);

        // top strip
        var top = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        top.AddThemeStyleboxOverride("panel", Box(new Color(0.06f, 0.05f, 0.05f, 0.82f), 0, 8));
        top.SetAnchorsPreset(Control.LayoutPreset.TopWide);
        root.AddChild(top);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 18);
        top.AddChild(row);
        _time = L("", 17, Ink);
        _time.CustomMinimumSize = new Vector2(150, 0);
        row.AddChild(_time);
        foreach (var (key, label) in new[] { ("power", "Power"), ("battery", "Battery"), ("o2", "O2"), ("co2", "CO2"), ("water", "Water"), ("food", "Food"), ("crew", "Crew") })
        {
            var v = new VBoxContainer();
            v.AddThemeConstantOverride("separation", -2);
            v.AddChild(L(label, 11, Dim));
            var val = L("-", 15, Ink);
            v.AddChild(val);
            row.AddChild(v);
            _chips[key] = val;
        }
        row.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        foreach (var (i, text) in new[] { (0, "||"), (1, "1x"), (2, "3x"), (3, "6x"), (4, "10x") })
        {
            var b = new Button { Text = text, ToggleMode = true, CustomMinimumSize = new Vector2(44, 30), FocusMode = Control.FocusModeEnum.None };
            int idx = i;
            b.Pressed += () => SpeedPicked?.Invoke(idx);
            row.AddChild(b);
            _speedButtons.Add(b);
        }

        // the forecast clocks: a second line under the strip
        var clocks = new PanelContainer { Position = new Vector2(0, 52) };
        clocks.AddThemeStyleboxOverride("panel", Box(new Color(0.06f, 0.05f, 0.05f, 0.6f), 0, 4));
        clocks.SetAnchorsPreset(Control.LayoutPreset.TopWide);
        clocks.OffsetTop = 54; clocks.OffsetBottom = 80;
        root.AddChild(clocks);
        var crow = new HBoxContainer();
        crow.AddThemeConstantOverride("separation", 22);
        clocks.AddChild(crow);
        crow.AddChild(L("Forecast", 13, Dim));
        foreach (var key in new[] { "f_air", "f_water", "f_food", "f_battery", "f_deaths" })
        {
            var l = L("-", 14, Ink);
            crow.AddChild(l);
            _chips[key] = l;
        }

        // the measured costs, bottom left; the controls, bottom right
        _perf = L("", 13, Dim);
        _perf.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
        _perf.Position = new Vector2(12, -52);
        _perf.GrowVertical = Control.GrowDirection.Begin;
        root.AddChild(_perf);
        _help = L("Click a building or colonist   WASD pan  Q/E turn  wheel zoom  right-drag tilt   Space pause  1-4 speed   R roofs   Esc close card", 12, Dim);
        _help.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
        _help.GrowHorizontal = Control.GrowDirection.Begin; _help.GrowVertical = Control.GrowDirection.Begin;
        _help.Position = new Vector2(-12, -10);
        root.AddChild(_help);

        // the why card
        _card = new PanelContainer { Visible = false, CustomMinimumSize = new Vector2(430, 0), MouseFilter = Control.MouseFilterEnum.Stop };
        _card.AddThemeStyleboxOverride("panel", Box(new Color(0.08f, 0.07f, 0.07f, 0.9f), 8, 14));
        _card.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        _card.GrowHorizontal = Control.GrowDirection.Begin;
        _card.OffsetTop = 96; _card.OffsetRight = -14;
        root.AddChild(_card);
        var cv = new VBoxContainer();
        cv.AddThemeConstantOverride("separation", 6);
        _card.AddChild(cv);
        var head = new HBoxContainer();
        _cardTitle = L("", 19, Ink);
        _cardTitle.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        head.AddChild(_cardTitle);
        var close = new Button { Text = "x", FocusMode = Control.FocusModeEnum.None, Flat = true };
        close.Pressed += () => CardClosed?.Invoke();
        head.AddChild(close);
        cv.AddChild(head);
        _cardWhy = L("", 16, Warn);
        _cardWhy.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _cardWhy.CustomMinimumSize = new Vector2(400, 0);
        cv.AddChild(_cardWhy);
        cv.AddChild(new HSeparator());
        _cardLines = new VBoxContainer();
        _cardLines.AddThemeConstantOverride("separation", 1);
        cv.AddChild(_cardLines);
        _cardButtons = new HBoxContainer();
        _cardButtons.AddThemeConstantOverride("separation", 8);
        cv.AddChild(_cardButtons);
        _up = new Button { Text = "Band up", FocusMode = Control.FocusModeEnum.None, TooltipText = "Move this building one band up: it is served before the band it leaves" };
        _down = new Button { Text = "Band down", FocusMode = Control.FocusModeEnum.None, TooltipText = "Move it one band down: it is served after the others in its old band" };
        _switch = new Button { Text = "Switch off", FocusMode = Control.FocusModeEnum.None };
        _up.Pressed += () => BumpPressed?.Invoke(-1);
        _down.Pressed += () => BumpPressed?.Invoke(+1);
        _switch.Pressed += () => SwitchPressed?.Invoke();
        _cardButtons.AddChild(_up); _cardButtons.AddChild(_down); _cardButtons.AddChild(_switch);
    }

    public void Speed(int index)
    {
        for (int i = 0; i < _speedButtons.Count; i++) _speedButtons[i].ButtonPressed = i == index;
    }

    public void Strip(ColonySnapshot s, ForecastSnapshot? f, double horizonSols)
    {
        int sol = (int)Math.Floor(s.Sol);
        int hh = (int)s.LocalHour, mm = (int)((s.LocalHour - hh) * 60);
        _time.Text = string.Format(Inv, "Sol {0}  {1:00}:{2:00}", sol, hh, mm);
        var st = s.Stores.ToDictionary(x => x.Resource);
        var air = s.Air.FirstOrDefault();
        Set("power", string.Format(Inv, "{0:0.0} / {1:0.0} kW", s.GenerationW / 1000, s.LoadW / 1000), s.LoadW > s.GenerationW + 1 ? Warn : Ink);
        Set("battery", string.Format(Inv, "{0:0}%  {1:0.0} kWh", s.BatteryFrac * 100, s.BatteryFrac * s.BatteryCapacityJ / 3.6e6), s.BatteryFrac < 0.2 ? Bad : s.BatteryFrac < 0.5 ? Warn : Ink);
        Set("o2", air != null ? string.Format(Inv, "{0:0.0} kPa", air.O2Kpa) : "-", air != null && air.O2Kpa < 17 ? Bad : Ink);
        Set("co2", air != null ? string.Format(Inv, "{0:0.00} kPa", air.Co2Kpa) : "-", air != null && air.Co2Kpa > 1 ? Bad : Ink);
        Set("water", st.TryGetValue("water_clean", out var w) ? string.Format(Inv, "{0:0} kg", w.Level) : "-", Ink);
        Set("food", st.TryGetValue("food", out var fd) ? string.Format(Inv, "{0:0} kg", fd.Level) : "-", Ink);
        Set("crew", s.Crew.Dead > 0 ? $"{s.Crew.Alive} alive, {s.Crew.Dead} dead" : $"{s.Crew.Alive}", s.Crew.Dead > 0 ? Bad : Ink);
        string Clock(string what, double? sols) => sols is { } v ? string.Format(Inv, "{0} {1:0.0} sols", what, v) : string.Format(Inv, "{0} > {1:0} sols", what, horizonSols);
        Color C(double? v) => v is { } x ? (x < 3 ? Bad : Warn) : Good;
        if (f == null)
        {
            foreach (var k in new[] { "f_air", "f_water", "f_food", "f_battery", "f_deaths" }) Set(k, k == "f_air" ? "running..." : "", Dim);
            return;
        }
        Set("f_air", Clock("Air", f.AirSols) + (f.AirWhat != null ? $" ({f.AirWhat})" : ""), C(f.AirSols));
        Set("f_water", Clock("Water", f.WaterSols), C(f.WaterSols));
        Set("f_food", Clock("Food", f.FoodSols), C(f.FoodSols));
        Set("f_battery", f.BatteryEmptySols is { } be ? string.Format(Inv, "Battery empty in {0:0.0} sols", be) : string.Format(Inv, "Battery lowest {0:0}%", f.BatteryMinFrac * 100), f.BatteryEmptySols != null ? Warn : Good);
        Set("f_deaths", f.DeathsAhead > 0 ? $"{f.DeathsAhead} deaths ahead" : "no deaths ahead", f.DeathsAhead > 0 ? Bad : Good);
    }

    void Set(string key, string text, Color c)
    {
        var l = _chips[key];
        if (l.Text != text) l.Text = text;
        l.AddThemeColorOverride("font_color", c);
    }

    public void Perf(string text) { if (_perf.Text != text) _perf.Text = text; }

    /// <summary>Shows a why card. Buttons: bump when a band can move, switch when there is something to switch.</summary>
    public void ShowCard(Card card, bool canUp, bool canDown, bool? switchedOn)
    {
        _card.Visible = true;
        _cardTitle.Text = card.Title;
        _cardWhy.Text = card.Why;
        while (_cardLines.GetChildCount() < card.Lines.Count) _cardLines.AddChild(L("", 14, Ink));
        for (int i = 0; i < _cardLines.GetChildCount(); i++)
        {
            var l = (Label)_cardLines.GetChild(i);
            l.Visible = i < card.Lines.Count;
            if (i < card.Lines.Count)
            {
                l.Text = card.Lines[i];
                l.AddThemeColorOverride("font_color", card.Lines[i].StartsWith("Cut", StringComparison.Ordinal) ? Warn : card.Lines[i].StartsWith("+", StringComparison.Ordinal) ? Good : Ink);
            }
        }
        _cardButtons.Visible = canUp || canDown || switchedOn != null;
        _up.Visible = _down.Visible = canUp || canDown;
        _up.Disabled = !canUp; _down.Disabled = !canDown;
        _switch.Visible = switchedOn != null;
        _switch.Text = switchedOn == false ? "Switch on" : "Switch off";
    }

    public void HideCard() => _card.Visible = false;

    public bool CardVisible => _card.Visible;

    static Label L(string text, int size, Color c)
    {
        var l = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", c);
        l.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.6f));
        return l;
    }

    static StyleBoxFlat Box(Color bg, int radius, int pad)
    {
        var b = new StyleBoxFlat { BgColor = bg };
        b.SetCornerRadiusAll(radius);
        b.ContentMarginLeft = b.ContentMarginRight = pad + 4;
        b.ContentMarginTop = b.ContentMarginBottom = pad;
        return b;
    }
}

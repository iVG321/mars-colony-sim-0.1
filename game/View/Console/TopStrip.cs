using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>
/// The console's top strip (the old game's HUD console layout): the clock and the speed keycaps, then one panelled cell per amount the colony has
/// (power, battery, cabin O₂ and CO₂, water, food, crew), each with its forecast clock beside it; sun and forecast on the right. A need from
/// Advice lights the cell it is about. Hover: the cell's breakdown. The words come from <see cref="Deck.Strip"/>, set at most a few times a second,
/// and the strip is drawn by hand, so it costs the same at 4 colonists as at 1000.
/// </summary>
public sealed partial class TopStrip : Control
{
    public event Action<int>? SpeedPressed;   // 0 pause, 1-4 the ladder

    sealed class Cell
    {
        public StripCell Words = null!;
        public Tone Alarm;
        public Rect2 Rect;
        public bool NoAux;
        /// <summary>Too narrow a window: the second value goes and the unit keeps one word ("kg a sol": "kg").</summary>
        public bool Lean;
        /// <summary>Narrower still: the cell is not drawn (never a lit one).</summary>
        public bool Hidden;
    }

    readonly List<Cell> _cells = new();
    readonly List<KeyCap> _speeds = new();
    readonly StripTip _tip = new();
    string _clock = "", _time = "";
    Cell? _hover;
    bool _dirtyLayout = true;
    float _clockRight;
    double _nightTimes = 1;
    string _night = "";          // "2×" while the small hours go by faster, else empty
    readonly Cell _clockCell = new();

    public static float HeightFor(Vector2 view) => view.Y < 800 ? 46 : 52;
    public float StripH => HeightFor(GetViewportRect().Size);
    bool Compact => GetViewportRect().Size.X < 1500;

    public TopStrip()
    {
        MouseFilter = MouseFilterEnum.Stop;
        TextureRepeat = TextureRepeatEnum.Enabled;
        Theme = MetalPaint.ConsoleTheme(14);
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
        OffsetBottom = StripH;
        string[] labels = GameSession.Ladder.Select(x => x == 0 ? "❚❚" : $"{x:0.#}×").ToArray(), letters = { "␣", "1", "2", "3", "4" };
        for (int i = 0; i < labels.Length; i++)
        {
            int idx = i;
            var k = new KeyCap { Compact = true };
            k.Show(new DeckKey($"speed{i}", labels[i], letters[i], i == 0 ? "Pause (Space)" : $"Speed {labels[i]} (key {i})"));
            k.Pressed += () => SpeedPressed?.Invoke(idx);
            _speeds.Add(k);
            AddChild(k);
        }
        _tip.Visible = false;
        AddChild(_tip);
        GetViewport().SizeChanged += () => { _dirtyLayout = true; OffsetBottom = StripH; QueueRedraw(); };
    }

    public void ShowSpeed(int index)
    {
        for (int i = 0; i < _speeds.Count; i++) _speeds[i].Lit = i == index;
    }

    public void ShowClock(double sol, double localHour)
    {
        int h = (int)localHour, m = (int)((localHour - h) * 60);
        string clock = $"Sol {CalendarSol(sol, localHour)}", time = $"{h:00}:{m:00}";
        if (clock == _clock && time == _time) return;
        (_clock, _time) = (clock, time);
        QueueRedraw();
    }

    /// <summary>The small hours go by faster: a moon and how much faster, under the time. It counts up and down with the clock's own ease.</summary>
    public void ShowNight(double times)
    {
        times = Math.Round(times, 1);
        if (times == _nightTimes) return;
        _nightTimes = times;
        _night = times <= 1 ? "" : times.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "×";
        QueueRedraw();
    }

    /// <summary>What the pointer on the clock says.</summary>
    public void ClockTip(StripCell words)
    {
        _clockCell.Words = words;
        if (_hover == _clockCell && _tip.Visible) _tip.Show(words);
    }

    /// <summary>The sol number on the clock: it turns over at local midnight, with the time beside it. Elapsed sols
    /// count from the run's start hour (08:00), so floor(sol) still read "Sol 0" at 01:51 the next night.
    /// sol·24 + start hour = 24·day + local hour, with the start hour in [0, 24).</summary>
    public static int CalendarSol(double sol, double localHour) => Deck.CalendarSol(sol, localHour);

    /// <summary>New words for the cells, and the loudest need per cell.</summary>
    public void ShowCells(IReadOnlyList<StripCell> words, IReadOnlyDictionary<string, Tone> alarms)
    {
        if (_cells.Count != words.Count)
        {
            _cells.Clear();
            foreach (var _ in words) _cells.Add(new Cell());
        }
        for (int i = 0; i < words.Count; i++)
        {
            _cells[i].Words = words[i];
            _cells[i].Alarm = alarms.TryGetValue(words[i].Id, out var t) ? t : Tone.Calm;
        }
        _dirtyLayout = true;
        if (_hover != null && _tip.Visible) _tip.Show(_hover.Words);
        QueueRedraw();
    }

    // ---- layout and drawing -----------------------------------------------------------------------------------------

    int ValueSize => Compact ? 17 : 20;
    int UnitSize => Compact ? 12 : 13;
    int LabelSize => Compact ? 10 : 11;
    float Pad => Compact ? 7 : 10;

    static string LabelText(Cell c) => c.Alarm >= Tone.Warning ? $"{c.Words.Label} {(c.Alarm == Tone.Critical ? "!!" : "!")}" : c.Words.Label;

    /// <summary>The unit a lean cell shows: its first word ("kg a sol" keeps "kg").</summary>
    static string LeanUnit(string unit) => unit.Split(' ')[0];

    static string UnitOf(Cell c) => c.Lean ? LeanUnit(c.Words.Unit) : c.Words.Unit;

    /// <summary>A lit cell does not say "safe": the row that lit it says otherwise.</summary>
    static bool AuxOn(Cell c) => !c.NoAux && c.Words.Aux.Length > 0 && !(c.Alarm >= Tone.Warning && c.Words.AuxTone == Tone.Good);

    float CellWidth(Cell c)
    {
        var w = c.Words;
        string unit = UnitOf(c);
        float x = MetalPaint.Width(MetalPaint.Bold, w.Value, ValueSize) + Gap(unit) + MetalPaint.Width(MetalPaint.Face, unit, UnitSize);
        if (!c.Lean && w.Value2.Length > 0) x += 6 + MetalPaint.Width(MetalPaint.Bold, w.Value2, ValueSize) + Gap(w.Unit2) + MetalPaint.Width(MetalPaint.Face, w.Unit2, UnitSize);
        if (AuxOn(c)) x += 7 + MetalPaint.Width(MetalPaint.Face, w.Aux, UnitSize);
        return Mathf.Max(x, MetalPaint.Width(MetalPaint.Caps, LabelText(c), LabelSize)) + 2 * Pad;
    }

    static readonly Color StripSteel = new(0.145f, 0.153f, 0.169f);   // the plate as it is drawn at the clock

    static float Gap(string unit) => unit.Length == 0 ? 0 : 3;

    void Layout()
    {
        _dirtyLayout = false;
        float h = StripH, keyH = h - 12, y = 6;
        float clockW = MetalPaint.Width(MetalPaint.Bold, "Sol 000", Compact ? 19 : 22) + 6 + MetalPaint.Width(MetalPaint.Face, "00:00", Compact ? 13 : 15);
        float x = 12 + clockW + 12;
        _clockRight = x - 6;
        _clockCell.Rect = new Rect2(4, 2, _clockRight - 4, h - 6);
        float keyW = Compact ? 36 : 42;
        foreach (var k in _speeds) { k.Position = new Vector2(x, y); k.Size = new Vector2(keyW, keyH); x += keyW + 3; }
        x += 10;
        float right = Size.X - 10;
        // too wide for the window (whatever its size: the editor's game bar, a small window): step down until it fits,
        // the least needed first, and a lit cell always keeps its words
        foreach (var c in _cells) { c.NoAux = false; c.Lean = false; c.Hidden = false; }
        float Total() { float t = 14; int n = 0; foreach (var c in _cells) if (!c.Hidden) { t += CellWidth(c); n++; } return t + 4 * Math.Max(0, n - 1); }
        bool Fits() => Total() <= right - x;
        string calmRacks = _cells.Any(c => c.Words.Id == "industry" && c.Words.AuxTone == Tone.Calm) ? "industry" : "";   // "0 kg in the racks" goes before the night's battery, "steel rack full" after
        string[] order = { "forecast", "sun", "link", "power", "crew", calmRacks, "battery", "food", "water", "o2", "industry", "spares", "temp", "co2", "quiet" };
        // 1. the forecast words after each value
        foreach (var id in order)
        {
            if (Fits()) break;
            if (_cells.FirstOrDefault(c => c.Words.Id == id) is { } c && c.Alarm < Tone.Warning) c.NoAux = true;
        }
        // 2. the sun and forecast cells (the HALE-9 line and the Needs tab carry the forecast)
        foreach (var id in new[] { "sun", "forecast" })
        {
            if (Fits()) break;
            if (_cells.FirstOrDefault(c => c.Words.Id == id) is { } c) c.Hidden = true;
        }
        // 3. second values and long units
        foreach (var id in order)
        {
            if (Fits()) break;
            if (id != "crew" && _cells.FirstOrDefault(c => c.Words.Id == id) is { } c && c.Alarm < Tone.Warning) c.Lean = true;   // the crew cell keeps its dead count
        }
        // 4. last: calm cells, least needed first (hover a neighbour or open the Colony tab for them)
        foreach (var id in new[] { "industry", "spares", "link", "temp", "battery", "food", "water", "quiet" })
        {
            if (Fits()) break;
            if (_cells.FirstOrDefault(c => c.Words.Id == id) is { } c && c.Alarm < Tone.Warning) c.Hidden = true;
        }
        float cy = 4, ch = h - 9;
        var rightGroup = new HashSet<string> { "sun", "forecast" };
        foreach (var c in _cells.Where(c => !c.Hidden && !rightGroup.Contains(c.Words.Id)))
        {
            float w = CellWidth(c);
            c.Rect = new Rect2(x, cy, w, ch);
            x += w + 4;
        }
        float rx = right;
        foreach (var c in _cells.Where(c => !c.Hidden && rightGroup.Contains(c.Words.Id)).Reverse())
        {
            float w = CellWidth(c);
            rx -= w;
            c.Rect = new Rect2(Mathf.Max(rx, x + 6), cy, w, ch);
            rx -= 4;
        }
    }

    public override void _Draw()
    {
        if (_dirtyLayout) Layout();
        float h = StripH;
        if (Size.Y != h) Size = new Vector2(Size.X, h);
        MetalPaint.Plate(this, MetalPaint.Chamfer(new Rect2(0, 0, Size.X, h), 0), MetalPaint.SteelDark, 2f);
        MetalPaint.Hazard(this, new Rect2(0, h - 4, Size.X, 3), 7f, 0.55f);
        DrawLine(new Vector2(0, h - 1), new Vector2(Size.X, h - 1), new Color(0, 0, 0, 0.9f), 2f);
        float baseY = h / 2 + (Compact ? 6 : 7);
        float x = MetalPaint.Text(this, MetalPaint.Bold, new Vector2(12, baseY), _clock, Compact ? 19 : 22, MetalPaint.Ink);
        MetalPaint.Text(this, MetalPaint.Face, new Vector2(x + 6, _night.Length > 0 ? baseY - 9 : baseY), _time, Compact ? 13 : 15, MetalPaint.InkDim);
        if (_night.Length > 0)
        {
            // a thin moon: a disc with the strip's own steel laid over most of it
            float r = Compact ? 4.8f : 5.4f;
            var moon = new Vector2(x + 6 + r, baseY + 4);
            DrawCircle(moon, r, MetalPaint.Amber, antialiased: true);
            DrawCircle(moon + new Vector2(0.48f, -0.22f) * r, r * 0.84f, StripSteel, antialiased: true);
            MetalPaint.Text(this, MetalPaint.Bold, new Vector2(moon.X + r + 4, baseY + 8), _night, Compact ? 12 : 13, MetalPaint.Amber);
        }
        DrawLine(new Vector2(_clockRight, 8), new Vector2(_clockRight, h - 10), new Color(0, 0, 0, 0.6f), 1f);
        MetalPaint.Rivet(this, new Vector2(5, 6), 1.8f);
        MetalPaint.Rivet(this, new Vector2(Size.X - 5, 6), 1.8f);
        foreach (var c in _cells) if (!c.Hidden) DrawCell(c);
    }

    void DrawCell(Cell c)
    {
        var r = c.Rect;
        var w = c.Words;
        var alarm = c.Alarm;
        Color? glass = alarm == Tone.Critical ? new Color(0.30f, 0.06f, 0.05f, 0.97f) : alarm == Tone.Warning ? new Color(0.14f, 0.10f, 0.04f, 0.97f) : null;
        Color? rim = alarm == Tone.Critical ? MetalPaint.Red : alarm == Tone.Warning ? MetalPaint.Amber with { A = 0.85f } : ReferenceEquals(_hover, c) ? new Color(1, 1, 1, 0.28f) : null;
        MetalPaint.Inset(this, r, glass, rim);
        var labelColour = alarm == Tone.Critical ? new Color(1f, 0.62f, 0.55f) : alarm == Tone.Warning ? MetalPaint.Amber : MetalPaint.InkFaint;
        MetalPaint.Text(this, MetalPaint.Caps, new Vector2(r.Position.X + Pad, r.Position.Y + (Compact ? 12 : 14)), LabelText(c), LabelSize, labelColour);
        float baseY = r.End.Y - (Compact ? 6 : 7);
        var ink = alarm == Tone.Critical ? Colors.White : alarm == Tone.Warning ? new Color(1f, 0.9f, 0.72f) : MetalPaint.Ink;
        float x = MetalPaint.Text(this, MetalPaint.Bold, new Vector2(r.Position.X + Pad, baseY), w.Value, ValueSize, ink);
        string unit = UnitOf(c);
        x = MetalPaint.Text(this, MetalPaint.Face, new Vector2(x + Gap(unit), baseY), unit, UnitSize, MetalPaint.InkDim);
        if (!c.Lean && w.Value2.Length > 0)
        {
            x = MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x + 6, baseY), w.Value2, ValueSize, w.Id == "crew" ? MetalPaint.Red : ink);
            x = MetalPaint.Text(this, MetalPaint.Face, new Vector2(x + Gap(w.Unit2), baseY), w.Unit2, UnitSize, MetalPaint.InkDim);
        }
        if (AuxOn(c)) MetalPaint.Text(this, MetalPaint.Face, new Vector2(x + 7, baseY), w.Aux, UnitSize, MetalPaint.ToneInk(w.AuxTone, MetalPaint.InkDim));
    }

    // ---- hover ---------------------------------------------------------------------------------------------------------

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion m) Hover(_clockCell.Words != null && _clockCell.Rect.HasPoint(m.Position) ? _clockCell : _cells.FirstOrDefault(c => !c.Hidden && c.Rect.HasPoint(m.Position)));
    }

    public override void _Notification(int what)
    {
        if (what == NotificationMouseExit) Hover(null);
    }

    void Hover(Cell? c)
    {
        if (ReferenceEquals(c, _hover)) return;
        _hover = c;
        QueueRedraw();
        if (c == null || c.Words.Tip.Count == 0) { _tip.Visible = false; return; }
        _tip.Show(c.Words);
        var size = _tip.GetCombinedMinimumSize();
        _tip.Position = new Vector2(Mathf.Clamp(c.Rect.Position.X, 4, Size.X - size.X - 4), StripH + 4);
        _tip.Size = size;
        _tip.Visible = true;
    }
}

/// <summary>The hover panel under a strip cell: a title and two columns (what, how much). A fixed pool of labels, words set on show.</summary>
public sealed partial class StripTip : PanelContainer
{
    const int MaxRows = 14;
    readonly Label _title = new(), _note = new() { MouseFilter = MouseFilterEnum.Ignore };
    readonly GridContainer _grid = new() { Columns = 2 };
    readonly List<(Label L, Label R)> _rows = new();

    public StripTip()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        var style = new StyleBoxFlat { BgColor = new Color(0.06f, 0.07f, 0.09f, 0.97f), ContentMarginLeft = 12, ContentMarginRight = 12, ContentMarginTop = 9, ContentMarginBottom = 9 };
        style.SetBorderWidthAll(1);
        style.BorderColor = MetalPaint.GlassEdge;
        style.SetCornerRadiusAll(3);
        AddThemeStyleboxOverride("panel", style);
        var box = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        box.AddThemeConstantOverride("separation", 6);
        _title.AddThemeFontOverride("font", MetalPaint.Caps);
        _title.AddThemeFontSizeOverride("font_size", 11);
        _title.AddThemeColorOverride("font_color", MetalPaint.InkDim);
        box.AddChild(_title);
        _grid.AddThemeConstantOverride("h_separation", 28);
        _grid.AddThemeConstantOverride("v_separation", 3);
        for (int i = 0; i < MaxRows; i++)
        {
            var l = Row(false);
            var r = Row(true);
            _grid.AddChild(l);
            _grid.AddChild(r);
            _rows.Add((l, r));
        }
        box.AddChild(_grid);
        _note.AddThemeFontOverride("font", MetalPaint.Face);
        _note.AddThemeFontSizeOverride("font_size", 14);
        box.AddChild(_note);
        AddChild(box);
    }

    static Label Row(bool right)
    {
        var l = new Label { MouseFilter = MouseFilterEnum.Ignore, HorizontalAlignment = right ? HorizontalAlignment.Right : HorizontalAlignment.Left };
        l.AddThemeFontOverride("font", right ? MetalPaint.Bold : MetalPaint.Face);
        l.AddThemeFontSizeOverride("font_size", 14);
        return l;
    }

    public void Show(StripCell c)
    {
        _title.Text = c.Label;
        _note.Visible = c.Note != null;
        if (c.Note != null) { _note.Text = c.Note.Left; _note.AddThemeColorOverride("font_color", MetalPaint.ToneInk(c.Note.Tone, MetalPaint.InkDim)); }
        for (int i = 0; i < _rows.Count; i++)
        {
            bool on = i < c.Tip.Count;
            _rows[i].L.Visible = _rows[i].R.Visible = on;
            if (!on) continue;
            var row = c.Tip[i];
            _rows[i].L.Text = row.Left;
            _rows[i].R.Text = row.Right;
            _rows[i].L.AddThemeColorOverride("font_color", MetalPaint.InkDim);
            _rows[i].R.AddThemeColorOverride("font_color", MetalPaint.ToneInk(row.Tone, MetalPaint.Ink));
        }
        Size = Vector2.Zero;
    }
}

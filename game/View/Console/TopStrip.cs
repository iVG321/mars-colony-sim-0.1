using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>
/// The console's top strip: worn metal with a well for the clock, the speed keys, and one display per amount the colony has, in one order. Every display
/// is made for its widest reading (data/console.json) and keeps that width, so nothing moves when a value or an alarm changes. A need from Advice lights the
/// display it is about. Hover: the display's breakdown. The words come from <see cref="Deck.Strip"/>, set at most a few times a second; the metal is drawn
/// once a layout, the displays by hand, so it costs the same at 4 colonists as at 1000.
/// </summary>
public sealed partial class TopStrip : Control
{
    public event Action<int>? SpeedPressed;   // 0 pause, 1-4 the ladder
    /// <summary>A display was clicked: its id (the crew's opens the Crew tab).</summary>
    public event Action<string>? CellPressed;

    sealed class Cell
    {
        public StripCell Words = null!;
        public Tone Alarm;
        public Rect2 Rect;
        public bool Hidden;
        /// <summary>1 as its number has just changed, down to 0 (console.json flash).</summary>
        public float Flash;
        /// <summary>Of a display with several amounts: where each one stands, the line before it, and which of them is lit.</summary>
        public readonly List<float> PartX = new(), PartLine = new();
        public readonly List<Tone> PartAlarm = new();
    }

    readonly MetalStrip _metal = new() { Heavy = true };
    readonly List<Cell> _cells = new();
    readonly List<RubberKey> _speeds = new();
    readonly Control _face = new() { MouseFilter = MouseFilterEnum.Ignore };
    string _clock = "", _time = "", _laidFor = "";
    Cell? _hover;
    double _nightTimes = 1;
    string _night = "";          // "2×" while the small hours go by faster, else empty
    readonly Cell _clockCell = new();
    ConsoleLook.StripLook _look = ConsoleLook.StripLooks[0];

    /// <summary>The hover card. Whoever owns the screen puts it over everything else on it.</summary>
    public StripTip Tip { get; } = new() { Visible = false };
    /// <summary>How much of the right end is HALE-9's corner: the displays end there.</summary>
    public float RightTaken { get; set; }

    const float Trim = 7;   // the hazard stripes under the metal
    public static float HeightFor(Vector2 view) => ConsoleLook.StripHigh(view);
    public float StripH => HeightFor(GetViewportRect().Size);

    public TopStrip()
    {
        MouseFilter = MouseFilterEnum.Stop;
        Theme = MetalPaint.ConsoleTheme(14);
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
        OffsetBottom = StripH;
        _metal.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(_metal);
        for (int i = 0; i < GameSession.Ladder.Length; i++)
        {
            int idx = i;
            double x = GameSession.Ladder[i];
            var k = new RubberKey();
            k.Show(x == 0 ? "II" : $"{x:0.#}×", null, null, MetalPaint.Amber, null, i == 0 ? "Pause (Space)" : $"Speed {x:0.#}× (key {i})");
            k.Pressed += () => SpeedPressed?.Invoke(idx);
            _speeds.Add(k);
            _metal.AddKey(k);
        }
        AddChild(_face);
        _face.Draw += DrawFace;
        SetProcess(false);
        GetViewport().SizeChanged += Relayout;
    }

    void Relayout() { OffsetBottom = StripH; _laidFor = ""; Layout(); }

    public void ShowSpeed(int index)
    {
        for (int i = 0; i < _speeds.Count; i++) _speeds[i].Latch(i == index, false);
    }

    public void ShowClock(double sol, double localHour)
    {
        int h = (int)localHour, m = (int)((localHour - h) * 60);
        string clock = $"Sol {CalendarSol(sol, localHour)}", time = $"{h:00}:{m:00}";
        if (clock == _clock && time == _time) return;
        (_clock, _time) = (clock, time);
        _face.QueueRedraw();
    }

    /// <summary>The small hours go by faster: a moon and how much faster, over the time. It counts up and down with the clock's own ease.</summary>
    public void ShowNight(double times)
    {
        times = Math.Round(times, 1);
        if (times == _nightTimes) return;
        _nightTimes = times;
        _night = times <= 1 ? "" : times.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "×";
        _face.QueueRedraw();
    }

    /// <summary>What the pointer on the clock says.</summary>
    public void ClockTip(StripCell words)
    {
        _clockCell.Words = words;
        if (_hover == _clockCell && Tip.Visible) Tip.Show(words);
    }

    /// <summary>The sol number on the clock: it turns over at local midnight, with the time beside it. Elapsed sols
    /// count from the run's start hour (08:00), so floor(sol) still read "Sol 0" at 01:51 the next night.
    /// sol·24 + start hour = 24·day + local hour, with the start hour in [0, 24).</summary>
    public static int CalendarSol(double sol, double localHour) => Deck.CalendarSol(sol, localHour);

    /// <summary>New words for the displays, and the loudest need per display (or per amount in one).</summary>
    public void ShowCells(IReadOnlyList<StripCell> words, IReadOnlyDictionary<string, Tone> alarms)
    {
        while (_cells.Count < words.Count) _cells.Add(new Cell());
        if (_cells.Count > words.Count) _cells.RemoveRange(words.Count, _cells.Count - words.Count);
        for (int i = 0; i < words.Count; i++)
        {
            var c = _cells[i];
            if (c.Words != null && c.Words.Id == words[i].Id && c.Words.Value != words[i].Value && ConsoleLook.FlashCells.Contains(words[i].Id)) { c.Flash = 1; SetProcess(true); }
            else if (c.Words?.Id != words[i].Id) c.Flash = 0;
            c.Words = words[i];
            c.PartAlarm.Clear();
            foreach (var p in words[i].Parts) c.PartAlarm.Add(alarms.GetValueOrDefault(p.Id, Tone.Calm));
            c.Alarm = alarms.GetValueOrDefault(words[i].Id, Tone.Calm);
            foreach (var t in c.PartAlarm) if (t > c.Alarm) c.Alarm = t;
        }
        Layout();
        if (_hover != null && Tip.Visible) { if (_hover == _clockCell || _cells.Contains(_hover)) Tip.Show(_hover.Words); else Hover(null); }
        _face.QueueRedraw();
    }

    /// <summary>Only while a display flashes.</summary>
    public override void _Process(double delta)
    {
        bool on = false;
        foreach (var c in _cells) if (c.Flash > 0) { c.Flash = Mathf.Max(0, c.Flash - (float)delta / ConsoleLook.FlashS); on |= c.Flash > 0; }
        _face.QueueRedraw();
        if (!on) SetProcess(false);
    }

    Ill? _worst;
    int _with;
    /// <summary>The crew's one face. worst: what is wrong with whoever is worst off (nothing: all are well), null for no face; with: how many have the same trouble.</summary>
    public void ShowCrew(Ill? worst, int with) { (_worst, _with) = (worst, with); }

    static float FaceSize(ConsoleLook.StripLook l) => Mathf.Round(l.Value * 1.35f);
    /// <summary>The face, and beside it the badge: a sign over a number.</summary>
    static float CrewWide(ConsoleLook.StripLook l) => FaceSize(l) + 4 + Mathf.Max(BadgeSign(l), W(MetalPaint.Bold, "888", l.Unit));
    static float BadgeSign(ConsoleLook.StripLook l) => l.Unit + 3;

    void DrawCrew(Rect2 r, ConsoleLook.StripLook l)
    {
        if (_worst is not { } ill) return;
        bool well = ill.What == Ailment.None;
        float size = FaceSize(l), u = size / 2, x = r.End.X - l.Pad - CrewWide(l);
        var ink = well ? MetalPaint.InkDim : ill.Red ? MetalPaint.Red : MetalPaint.Amber;
        var c = new Vector2(Mathf.Round(x + u), Mathf.Round(r.GetCenter().Y));
        _face.DrawCircle(c, u, ink, true, -1, true);
        var dark = new Color(0.03f, 0.04f, 0.045f);
        foreach (int side in new[] { -1, 1 }) _face.DrawCircle(c + new Vector2(side * 0.36f, -0.22f) * u, 0.13f * u + 0.3f, dark, true, -1, true);
        float line = Mathf.Max(1.3f, 0.13f * u);
        if (well) _face.DrawArc(c + new Vector2(0, 0.02f * u), 0.52f * u, 0.2f * Mathf.Pi, 0.8f * Mathf.Pi, 12, dark, line, true);
        else if (ill.Red) _face.DrawArc(c + new Vector2(0, 0.86f * u), 0.48f * u, 1.22f * Mathf.Pi, 1.78f * Mathf.Pi, 12, dark, line, true);
        else _face.DrawLine(c + new Vector2(-0.38f, 0.42f) * u, c + new Vector2(0.38f, 0.42f) * u, dark, line, true);
        if (well) return;
        float left = c.X + u + 4, wide = CrewWide(l) - size - 4, sign = BadgeSign(l);
        Signs.Draw(_face, SignOf(ill.What), new Vector2(left, r.Position.Y + 3), sign, ink);
        string many = _with.ToString();
        MetalPaint.Text(_face, MetalPaint.Bold, new Vector2(left + 1, r.End.Y - Mathf.Round(l.Value * 0.3f)), many, MetalPaint.FitSize(MetalPaint.Bold, many, l.Unit, 8, wide), ink);
    }

    static string SignOf(Ailment a) => a switch { Ailment.Air => "air", Ailment.Thirst => "water", Ailment.Hunger => "food", Ailment.Cold or Ailment.Heat => "heat", Ailment.Sick => "sick", Ailment.Tired => "tired", _ => "mood" };

    // ---- layout: by the window and by which displays there are, never by what they say --------------------------------

    static float W(Font font, string text, int size) => MetalPaint.Width(font, text, size);

    static float Reading(string id, ConsoleLook.StripLook l, bool unit)
    {
        var (value, u) = ConsoleLook.Widest.GetValueOrDefault(id, ("88,888", ""));
        return W(MetalPaint.Bold, value, l.Value) + (unit && u.Length > 0 ? 4 + W(MetalPaint.Face, u, l.Unit) : 0);
    }

    const float SignGap = 5, PartGap = 7;
    /// <summary>The coldest room's label in full where the look has the room for its units; the tight looks say COLDEST.</summary>
    static string LabelOf(Cell c, ConsoleLook.StripLook l) => c.Words.Id == "temp" && !l.PartUnits ? "COLDEST" : c.Words.Label;

    /// <summary>Of a display with several amounts: what each needs of the glass, from the line before it to the line after.</summary>
    static float[] PartsOf(Cell c, ConsoleLook.StripLook l) => c.Words.Parts.Select((p, i) =>
        (i > 0 ? PartPad(l) : l.Pad) + W(MetalPaint.Face, p.Sign, l.Unit) + SignGap + Reading(p.Id, l, l.PartUnits || i == c.Words.Parts.Count - 1) + (i < c.Words.Parts.Count - 1 ? PartPad(l) : l.Pad)).ToArray();
    /// <summary>From a line in a display to the words beside it: what there is at the display's own edge, but never too close.</summary>
    static float PartPad(ConsoleLook.StripLook l) => Mathf.Max(l.Pad, PartGap);

    static float WidthOf(Cell c, ConsoleLook.StripLook l)
    {
        if (c.Words.Parts.Count > 0) return Mathf.Ceil(PartsOf(c, l).Sum());
        if (c.Words.Sky != null) return Mathf.Ceil(SkyWidth(l) + 2 * PartPad(l) + Reading(c.Words.Id, l, true) + 2 * l.Pad);
        return Mathf.Ceil(Mathf.Max(Reading(c.Words.Id, l, true), W(MetalPaint.Caps, LabelOf(c, l), l.Label)) + 2 * l.Pad + (c.Words.Id == "crew" ? 6 + CrewWide(l) : 0));
    }

    /// <summary>The sky's part of the weather display: the sign, the longest word there is, the longest count beside it.</summary>
    static float SkyWidth(ConsoleLook.StripLook l)
    {
        float word = ConsoleLook.Skies.Values.Max(k => W(MetalPaint.Bold, k.Word, l.Value)), small = ConsoleLook.SkySmall.Max(k => W(MetalPaint.Face, k, l.Unit));
        return SkySign(l) + SkyGap(l) + (l.SkyStacked ? Mathf.Max(word, small) : word + SignGap + small);
    }
    static float SkySign(ConsoleLook.StripLook l) => Mathf.Round((l.Value + l.Label + 4) * ConsoleLook.SkySign);
    static float SkyGap(ConsoleLook.StripLook l) => Mathf.Round(l.Value * 0.35f);

    static float ClockWidth(ConsoleLook.StripLook l) => Mathf.Ceil(W(MetalPaint.Bold, "Sol 888", l.Value + 1) + 9 + W(MetalPaint.Face, "88:88", l.Unit + 2) + 2 * l.Pad);

    void Layout()
    {
        if (!IsInsideTree()) return;
        string key = $"{Size.X}|{StripH}|{RightTaken}|{string.Join(",", _cells.Select(c => c.Words.Id))}";
        if (key == _laidFor) return;
        _laidFor = key;
        const float frame = 3, rail = 4, between = 2 * frame + 1;
        float high = StripH - Trim, right = Size.X - RightTaken;
        foreach (var c in _cells) c.Hidden = false;
        float Total(ConsoleLook.StripLook l) => 2 * _metal.Cap + ClockWidth(l) + between + _speeds.Count * (l.Speed + between) + _cells.Where(c => !c.Hidden).Sum(c => WidthOf(c, l) + between);
        _look = ConsoleLook.StripLooks.FirstOrDefault(l => Total(l) <= right) ?? ConsoleLook.StripLooks[^1];
        foreach (var id in ConsoleLook.StripLeaveOut)
        {
            if (Total(_look) <= right) break;
            if (_cells.FirstOrDefault(c => c.Words.Id == id) is { } c) c.Hidden = true;
        }
        // what is left over goes to every display alike
        var shown = _cells.Where(c => !c.Hidden).ToList();
        float spare = Mathf.Max(0, right - Total(_look));
        // first it makes the amounts of one display as wide as each other
        var even = new HashSet<Cell>();
        foreach (var c in shown.Where(c => c.Words.Parts.Count > 1))
            if (Mathf.Ceil(PartsOf(c, _look).Max() * c.Words.Parts.Count) - WidthOf(c, _look) is var more && more <= spare) { even.Add(c); spare -= more; }
        // to the last pixel: the strip ends at its right cap as it begins at its left one
        float each = Mathf.Floor(spare / (shown.Count + 1));
        int odd = (int)(spare - each * (shown.Count + 1));
        float Extra() => each + (odd-- > 0 ? 1 : 0);
        (_metal.Position, _metal.Size, _metal.Rail, _metal.Frame) = (Vector2.Zero, new Vector2(right, high), rail, frame);
        (_face.Position, _face.Size) = (Vector2.Zero, Size);
        float x = _metal.Cap + frame, y = rail + frame, h = high - 2 * y;
        var wells = new List<Rect2>();
        Rect2 Well(float w) { var r = new Rect2(x, y, w, h); wells.Add(r); x += w + between; return r; }
        _clockCell.Rect = Well(ClockWidth(_look) + Extra());
        foreach (var k in _speeds) { var r = Well(_look.Speed); (k.Position, k.Size, k.FontPx) = (r.Position, r.Size, _look.Value - 2); k.QueueRedraw(); }
        foreach (var c in shown)
        {
            c.PartX.Clear(); c.PartLine.Clear();
            var parts = c.Words.Parts.Count > 0 ? PartsOf(c, _look) : Array.Empty<float>();
            if (even.Contains(c)) Array.Fill(parts, parts.Max());
            float need = parts.Length > 0 ? Mathf.Ceil(parts.Sum()) : WidthOf(c, _look);
            c.Rect = Well(need + Extra());
            float at = 0;
            for (int i = 0; i < parts.Length; i++)
            {
                c.PartLine.Add(Mathf.Round(at));
                c.PartX.Add(Mathf.Round(at) + (i > 0 ? PartPad(_look) : _look.Pad));
                at += parts[i] + (c.Rect.Size.X - need) / parts.Length;
            }
        }
        _metal.Wells(wells);
        _metal.QueueRedraw();
        _face.QueueRedraw();
        QueueRedraw();
    }

    // ---- drawing ------------------------------------------------------------------------------------------------------

    public override void _Draw()
    {
        float right = Size.X - RightTaken;
        MetalPaint.Hazard(this, new Rect2(0, StripH - Trim, right, Trim - 1), 8f, 0.8f);
        DrawLine(new Vector2(0, StripH - 0.5f), new Vector2(right, StripH - 0.5f), new Color(0, 0, 0, 0.9f), 1f);
    }

    static readonly Color GlassInk = new(0.030f, 0.040f, 0.046f);

    void DrawFace()
    {
        var l = _look;
        var r = _clockCell.Rect;
        SunkDisplay.Glass(_face, r, null, ReferenceEquals(_hover, _clockCell) ? new Color(1, 1, 1, 0.2f) : null);
        float baseY = Mathf.Round(r.GetCenter().Y + l.Value * 0.38f), timeW = W(MetalPaint.Face, "88:88", l.Unit + 2);
        MetalPaint.Text(_face, MetalPaint.Bold, new Vector2(r.Position.X + l.Pad, baseY), _clock, l.Value + 1, MetalPaint.Ink);
        float tx = r.End.X - l.Pad - timeW;
        MetalPaint.Text(_face, MetalPaint.Face, new Vector2(tx, _night.Length > 0 ? r.End.Y - 5 : baseY), _time, l.Unit + 2, MetalPaint.InkDim);
        if (_night.Length > 0)
        {
            // a thin moon: a disc with the display's own glass laid over most of it
            float m = l.Unit * 0.38f;
            var moon = new Vector2(tx + m + 2, r.Position.Y + 5 + m);
            _face.DrawCircle(moon, m, MetalPaint.Amber, antialiased: true);
            _face.DrawCircle(moon + new Vector2(0.48f, -0.22f) * m, m * 0.84f, GlassInk, antialiased: true);
            MetalPaint.Text(_face, MetalPaint.Bold, new Vector2(moon.X + m + 4, moon.Y + l.Unit * 0.37f), _night, l.Unit, MetalPaint.Amber);
        }
        foreach (var c in _cells) if (!c.Hidden) DrawCell(c, l);
    }

    static Color ValueInk(Tone alarm) => alarm == Tone.Critical ? Colors.White : alarm == Tone.Warning ? new Color(1f, 0.9f, 0.72f) : MetalPaint.Ink;

    void DrawCell(Cell c, ConsoleLook.StripLook l)
    {
        var r = c.Rect;
        var w = c.Words;
        SunkDisplay.Glass(_face, r,
            c.Alarm == Tone.Critical ? new Color(0.30f, 0.06f, 0.05f) : c.Alarm == Tone.Warning ? new Color(0.14f, 0.10f, 0.04f) : null,
            c.Alarm == Tone.Critical ? MetalPaint.Red : c.Alarm == Tone.Warning ? MetalPaint.Amber with { A = 0.85f } : ReferenceEquals(_hover, c) ? new Color(1, 1, 1, 0.2f) : null);
        var ink = c.Alarm == Tone.Critical ? new Color(1f, 0.62f, 0.55f) : c.Alarm == Tone.Warning ? MetalPaint.Amber : MetalPaint.InkFaint;
        if (c.Flash > 0)
        {
            float lit = c.Flash * c.Flash * (3 - 2 * c.Flash);
            _face.DrawRect(r, MetalPaint.Green with { A = 0.34f * lit });
            ink = ink.Lerp(MetalPaint.Green, lit);
        }
        float x = r.Position.X + l.Pad, room = r.Size.X - 2 * l.Pad, baseY = r.End.Y - Mathf.Round(l.Value * 0.3f);
        float whole = r.End.X - l.Pad;
        if (w.Sky != null)
        {
            var sky = ConsoleLook.Skies[w.Sky.State];
            float sign = SkySign(l), divide = whole - Reading(w.Id, l, true) - PartPad(l);
            Signs.Draw(_face, sky.Sign, new Vector2(x, Mathf.Round(r.GetCenter().Y - sign / 2)), sign, sky.Ink);
            x += sign + SkyGap(l);
            float after = MetalPaint.Text(_face, MetalPaint.Bold, new Vector2(x, baseY), sky.Word, l.Value, sky.Ink);
            if (w.Sky.Small.Length > 0 && !l.SkyStacked)
            {
                int small = MetalPaint.FitSize(MetalPaint.Face, w.Sky.Small, l.Unit, 8, divide - PartPad(l) - after - SignGap);
                MetalPaint.Text(_face, MetalPaint.Face, new Vector2(after + SignGap, baseY), w.Sky.Small, small, MetalPaint.InkDim);
            }
            _face.DrawLine(new Vector2(divide - 0.5f, r.Position.Y + 6), new Vector2(divide - 0.5f, r.End.Y - 6), new Color(1, 1, 1, 0.14f), 1f);
            room = divide - PartPad(l) - x;
        }
        if (w.Id == "crew") { DrawCrew(r, l); room -= 6 + CrewWide(l); }
        string label = LabelOf(c, l);
        if (w.Sky is { Small.Length: > 0 } && l.SkyStacked) (label, ink) = (w.Sky.Small, MetalPaint.InkDim);
        int px = MetalPaint.FitSize(MetalPaint.Caps, label, l.Label, 8, room);
        MetalPaint.Text(_face, MetalPaint.Caps, new Vector2(x, r.Position.Y + l.Label + 2), MetalPaint.Fit(MetalPaint.Caps, label, px, room), px, ink);
        if (w.Sky != null)
        {
            // the temperature stands at the right end, so a sign or a digit less does not push it about
            float wide = W(MetalPaint.Bold, w.Value, l.Value) + 4 + W(MetalPaint.Face, w.Unit, l.Unit), space = Reading(w.Id, l, true);
            Amount(new Vector2(whole - Mathf.Min(wide, space), baseY), w.Id, w.Value, w.Unit, space, Tone.Calm);
            return;
        }
        if (w.Parts.Count == 0) { Amount(new Vector2(x, baseY), w.Id, w.Value, w.Unit, room, c.Alarm); return; }
        for (int i = 0; i < w.Parts.Count && i < c.PartX.Count; i++)
        {
            var p = w.Parts[i];
            float at = r.Position.X + c.PartX[i], line = r.Position.X + c.PartLine[i] - 0.5f, end = i + 1 < c.PartX.Count ? r.Position.X + c.PartLine[i + 1] - PartPad(l) : r.End.X - l.Pad;
            if (i > 0) _face.DrawLine(new Vector2(line, r.Position.Y + 6), new Vector2(line, r.End.Y - 6), new Color(1, 1, 1, 0.14f), 1f);
            float after = MetalPaint.Text(_face, MetalPaint.Face, new Vector2(at, baseY), p.Sign, l.Unit, c.PartAlarm[i] >= Tone.Warning ? MetalPaint.ToneInk(c.PartAlarm[i], MetalPaint.InkDim) : MetalPaint.InkDim) + SignGap;
            Amount(new Vector2(after, baseY), p.Id, p.Value, l.PartUnits || i == w.Parts.Count - 1 ? p.Unit : "", end - after, c.PartAlarm[i]);
        }
    }

    /// <summary>A number and its unit. One longer than the display was made for is set in smaller letters: the display stays as it is.</summary>
    void Amount(Vector2 at, string id, string value, string unit, float room, Tone alarm)
    {
        float unitW = unit.Length > 0 ? 4 + W(MetalPaint.Face, unit, _look.Unit) : 0;
        int px = MetalPaint.FitSize(MetalPaint.Bold, value, _look.Value, 9, room - unitW);
        float x = MetalPaint.Text(_face, MetalPaint.Bold, at, value, px, ValueInk(alarm));
        if (unit.Length > 0) MetalPaint.Text(_face, MetalPaint.Face, new Vector2(x + 4, at.Y), unit, _look.Unit, MetalPaint.InkDim);
    }

    // ---- hover ---------------------------------------------------------------------------------------------------------

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb && _cells.FirstOrDefault(c => !c.Hidden && c.Rect.HasPoint(mb.Position)) is { } hit) { CellPressed?.Invoke(hit.Words.Id); AcceptEvent(); return; }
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
        MouseDefaultCursorShape = c?.Words?.Id is "crew" or "money" ? CursorShape.PointingHand : CursorShape.Arrow;
        _face.QueueRedraw();
        if (c == null || c.Words.Tip.Count == 0) { Tip.Visible = false; return; }
        Tip.Show(c.Words);
        var size = Tip.GetCombinedMinimumSize();
        Tip.Position = new Vector2(Mathf.Clamp(c.Rect.Position.X, 4, Mathf.Max(4, Size.X - RightTaken - size.X - 4)), StripH + 4);
        Tip.Size = size;
        Tip.Visible = true;
    }
}

/// <summary>The hover panel under a strip cell: a title and two columns (what, how much). A fixed pool of labels, words set on show.</summary>
public sealed partial class StripTip : PanelContainer
{
    const int MaxRows = 20;
    readonly Label _title = new(), _note = new() { MouseFilter = MouseFilterEnum.Ignore };
    readonly GridContainer _grid = new() { Columns = 2 };
    readonly List<(Label L, Label R)> _rows = new();

    public StripTip()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        var style = new StyleBoxFlat { BgColor = new Color(0.06f, 0.07f, 0.09f, 1f), ContentMarginLeft = 12, ContentMarginRight = 12, ContentMarginTop = 9, ContentMarginBottom = 9 };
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

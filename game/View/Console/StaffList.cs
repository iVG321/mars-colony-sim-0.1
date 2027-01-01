using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>
/// The Workers tab: every workplace with its worker number on − and + keys, one row each, drawn by hand so a big colony costs only the rows on
/// screen. A click on a name picks that building. The wheel scrolls. Ids it sends: the keys' own ("staff:+1:BUILDING"), and "pick:BUILDING".
/// </summary>
public sealed partial class StaffList : Control
{
    public event Action<string>? Pressed;
    IReadOnlyList<WorkRow> _rows = Array.Empty<WorkRow>();
    (string Text, Tone Tone) _hands = ("", Tone.Calm);
    int _scroll;
    readonly DeckBar _bar = new();
    Vector2 _mouse = new(-1, -1);
    readonly List<(Rect2 Rect, RowKey Key)> _keys = new();
    const float RowH = 23, HeadH = 38;

    public StaffList()
    {
        MouseFilter = MouseFilterEnum.Stop; ClipContents = true; TooltipText = " ";
        AddChild(_leds);
        AddChild(_bar);
        _bar.Moved += at => { _scroll = Mathf.RoundToInt(at); QueueRedraw(); };
        MouseExited += () => { _mouse = new Vector2(-1, -1); QueueRedraw(); };
    }

    public void Show(IReadOnlyList<WorkRow> rows, (string, Tone) hands)
    {
        _rows = rows; _hands = hands;
        _scroll = Math.Clamp(_scroll, 0, Math.Max(0, rows.Count - RowsShown()));
        QueueRedraw();
    }

    int RowsShown() => Math.Max(1, (int)((Size.Y - HeadH) / RowH));
    float NameW => Mathf.Clamp(Size.X * 0.24f, 140, 230);
    float HereX => NameW + RowKeys.Width + 22;
    float StateX => HereX + 84;

    int RowAt(Vector2 p) => p.Y < HeadH ? -1 : _scroll + (int)((p.Y - HeadH) / RowH) is var r && r < _rows.Count ? r : -1;

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion mm)
        {
            _mouse = mm.Position;
            MouseDefaultCursorShape = _keys.Any(k => k.Key.Enabled && k.Rect.HasPoint(_mouse)) || RowAt(_mouse) >= 0 && _mouse.X < NameW ? CursorShape.PointingHand : CursorShape.Arrow;
            QueueRedraw();
            return;
        }
        if (e is not InputEventMouseButton { Pressed: true } mb) return;
        AcceptEvent();
        int most = Math.Max(0, _rows.Count - RowsShown());
        if (mb.ButtonIndex == MouseButton.WheelUp) { _scroll = Math.Max(0, _scroll - 2); QueueRedraw(); return; }
        if (mb.ButtonIndex == MouseButton.WheelDown) { _scroll = Math.Min(most, _scroll + 2); QueueRedraw(); return; }
        if (mb.ButtonIndex != MouseButton.Left) return;
        foreach (var (r, k) in _keys) if (r.HasPoint(mb.Position)) { if (k.Enabled) Pressed?.Invoke(k.Id); return; }
        if (mb.Position.X < NameW && RowAt(mb.Position) is var at and >= 0) Pressed?.Invoke("pick:" + _rows[at].Id);
    }

    public override string _GetTooltip(Vector2 at)
    {
        foreach (var (r, k) in _keys) if (r.HasPoint(at)) return MetalPaint.Tip(k.Tip);
        return RowAt(at) is var i and >= 0 ? MetalPaint.Tip(_rows[i].Tip) : "";
    }

    readonly LedBoard _leds = new();

    public override void _Draw()
    {
        _keys.Clear();
        _leds.Begin();
        MetalPaint.Text(this, MetalPaint.Bold, new Vector2(4, 12), MetalPaint.Fit(MetalPaint.Bold, _hands.Text, 14, Size.X - 8), 14, MetalPaint.ToneInk(_hands.Tone, MetalPaint.Ink));
        foreach (var (x, head) in new[] { (4f, "WORKPLACE"), (NameW, "WORKERS"), (HereX, "NOW"), (StateX, "HOW IT RUNS") })
            MetalPaint.Text(this, MetalPaint.Caps, new Vector2(x, 32), head, 11, MetalPaint.InkFaint);
        if (_rows.Count == 0) MetalPaint.Text(this, MetalPaint.Face, new Vector2(4, HeadH + 16), "No building needs workers yet. The first plants will.", 13, MetalPaint.InkDim);
        int n = Math.Min(RowsShown(), _rows.Count - _scroll);
        for (int k = 0; k < n; k++)
        {
            var row = _rows[_scroll + k];
            float y = HeadH + k * RowH;
            var band = new Rect2(0, y, Size.X - 12, RowH - 1);
            if (band.HasPoint(_mouse)) DrawRect(band, new Color(1, 1, 1, 0.06f));
            else if (k % 2 == 1) DrawRect(band, new Color(1, 1, 1, 0.03f));
            MetalPaint.Text(this, MetalPaint.Face, new Vector2(4, y + 16), MetalPaint.Fit(MetalPaint.Face, row.Name, 14, NameW - 10), 14, MetalPaint.Ink);
            RowKeys.Draw(this, row.Keys, NameW + RowKeys.WidthOf(row.Keys), y + 1, RowH - 3, _mouse, _keys);
            MetalPaint.Text(this, MetalPaint.Face, new Vector2(HereX, y + 16), row.Here, 13, MetalPaint.InkDim);
            float room = Size.X - StateX - 18;
            MetalPaint.Text(this, MetalPaint.Face, new Vector2(StateX, y + 16), MetalPaint.Fit(MetalPaint.Face, row.State, 13, room), 13, MetalPaint.ToneInk(row.Tone, MetalPaint.InkDim));
            if (row.Bar is { } bar)
            {
                float wide = Mathf.Min(room, 220);
                _leds.Put(row.Id, new Rect2(StateX, y + RowH - 5, wide, ConsoleLook.Lamp.UnderHigh), LedKind.Under, bar, Meter.Level, row.Tone);
            }
        }
        _leds.End();
        _bar.Set(new Rect2(0, HeadH, Size.X, Size.Y - HeadH), _scroll, RowsShown(), _rows.Count);
    }
}

/// <summary>The worker number's keys, the same on the card and in the list: − , the number, + , Auto.</summary>
static class RowKeys
{
    const float SliderW = 50;
    const float KeyW = 24, NumW = 58, AutoW = 44, Space = 3;
    public const float Width = KeyW * 2 + NumW + AutoW + Space * 3;

    static float WideOf(RowKey k) => k.Switch ? 40 : k.Id.Length == 0 ? NumW : k.Label.Length > 4 ? Mathf.Ceil(MetalPaint.Width(MetalPaint.Bold, k.Label, 13)) + 16 : k.Label.Length > 1 ? AutoW : KeyW;
    /// <summary>What these keys take: not every row has an Auto.</summary>
    public static float WidthOf(IReadOnlyList<RowKey> keys) => keys.FirstOrDefault(k => k.Stops != null)?.Stops is { } stops ? SliderW + 6 + Mathf.Ceil(stops.Max(k => MetalPaint.Width(MetalPaint.Bold, k.Label, 13))) : keys.Sum(WideOf) + Space * Math.Max(0, keys.Count - 1);

    /// <summary>Draws them with their right end at x; the rects to click go into hits.</summary>
    public static void Draw(CanvasItem ci, IReadOnlyList<RowKey> keys, float right, float y, float h, Vector2 mouse, List<(Rect2, RowKey)> hits, int? held = null)
    {
        float x = right - WidthOf(keys);
        if (keys.FirstOrDefault(k => k.Stops != null) is { Stops: { } stops } now)
        {
            // one slider for the three: the word it is at, and a stop for each choice
            const float wide = SliderW;
            var bar = new Rect2(right - wide, y, wide, h);
            string says = held is { } at && at < stops.Count ? stops[at].Label : now.Label;
            MetalPaint.Text(ci, MetalPaint.Bold, new Vector2(bar.Position.X - 6 - MetalPaint.Width(MetalPaint.Bold, says, 13), y + h / 2 + 4.7f), says, 13, now.Lit || held != null ? MetalPaint.Ink : MetalPaint.InkDim);
            SwitchPaint.Slider(ci, bar, held ?? now.At, stops.Count, bar.HasPoint(mouse) ? 1 : 0);
            for (int i = 0; i < stops.Count; i++) hits.Add((new Rect2(bar.Position.X + i * wide / stops.Count, y, wide / stops.Count, h), stops[i]));
            return;
        }
        foreach (var k in keys)
        {
            float w = WideOf(k);
            var r = new Rect2(x, y, w, h);
            int size = k.Label.Length == 1 ? 16 : 13;
            if (k.Switch)
            {
                SwitchPaint.Toggle(ci, r, k.Lit, r.HasPoint(mouse) ? 1 : 0, true, !k.Enabled);
                hits.Add((r, k));
                x += w + Space;
                continue;
            }
            if (k.Id.Length > 0) { MetalPaint.Key(ci, r, k.Lit, k.Enabled && r.HasPoint(mouse), !k.Enabled); hits.Add((r, k)); }
            var ink = k.Id.Length == 0 ? (k.Lit ? MetalPaint.Ink : MetalPaint.InkDim) : k.Lit ? MetalPaint.Teal : k.Enabled ? MetalPaint.Ink : MetalPaint.InkFaint;
            MetalPaint.Text(ci, MetalPaint.Bold, new Vector2(x + (w - MetalPaint.Width(MetalPaint.Bold, k.Label, size)) / 2, y + h / 2 + size * 0.36f), k.Label, size, ink);
            x += w + Space;
        }
    }
}

using MarsColony.Advice;
using MarsColony.Data;

namespace MarsColony.View;

/// <summary>One colonist's row in the Jobs tab: their name, what they do now, their level for each kind of work.</summary>
public sealed record JobRow(int Index, string Name, string Status, byte[] Levels, bool Lit);

/// <summary>
/// The Jobs tab: every colonist's work priorities (build, haul, operate, repair, dig), one row each, drawn by hand so 1000 rows cost
/// only the rows on screen. A click on a cell steps its level (2 normal, 1 first, 3 last, – never), a right click steps back; a click
/// on a column's head steps the whole column; a click on a name selects that colonist. The wheel scrolls.
/// Ids it sends: "prio:COLONIST:WORK:+1" or ":-1", "prioall:WORK:+1" or ":-1", "pick:crew:COLONIST".
/// </summary>
public sealed partial class WorkGrid : Control
{
    public event Action<string>? Pressed;
    IReadOnlyList<JobRow> _rows = Array.Empty<JobRow>();
    int _scroll;
    const float RowH = 19, HeadH = 18;
    readonly Dictionary<int, byte[]> _was = new();               // per colonist: the levels last shown, to see which changed
    readonly Dictionary<(int Colonist, int Work), ulong> _flash = new(); // a cell whose level just changed: when (ms), for the flash
    const ulong FlashMs = 1100;

    public WorkGrid() { MouseFilter = MouseFilterEnum.Stop; ClipContents = true; }

    public void Show(IReadOnlyList<JobRow> rows)
    {
        _rows = rows;
        // a level that changed since the last show flashes: the order reached the colony
        ulong now = Time.GetTicksMsec();
        foreach (var r in rows)
        {
            if (_was.TryGetValue(r.Index, out var was) && was.Length == r.Levels.Length)
                for (int w = 0; w < was.Length; w++) if (was[w] != r.Levels[w]) _flash[(r.Index, w)] = now;
            _was[r.Index] = (byte[])r.Levels.Clone();
        }
        SetProcess(_flash.Count > 0);
        _scroll = Math.Clamp(_scroll, 0, Math.Max(0, rows.Count - RowsShown()));
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        ulong now = Time.GetTicksMsec();
        foreach (var k in _flash.Where(kv => now - kv.Value > FlashMs).Select(kv => kv.Key).ToList()) _flash.Remove(k);
        if (_flash.Count == 0) SetProcess(false);
        QueueRedraw();
    }

    public float WantFor(int rows) => HeadH + rows * RowH + 2;

    int RowsShown() => Math.Max(1, (int)((Size.Y - HeadH) / RowH));

    float NameW => Mathf.Clamp(Size.X * 0.22f, 130, 200);
    float StatusW => Mathf.Clamp(Size.X * 0.18f, 100, 170);
    float CellW => Mathf.Clamp((Size.X - NameW - StatusW - 30) / WorkKind.Names.Length, 44, 90);

    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouseButton mb || !mb.Pressed) return;
        if (mb.ButtonIndex == MouseButton.WheelUp) { _scroll = Math.Max(0, _scroll - 2); QueueRedraw(); AcceptEvent(); return; }
        if (mb.ButtonIndex == MouseButton.WheelDown) { _scroll = Math.Min(Math.Max(0, _rows.Count - RowsShown()), _scroll + 2); QueueRedraw(); AcceptEvent(); return; }
        if (mb.ButtonIndex is not (MouseButton.Left or MouseButton.Right)) return;
        string step = mb.ButtonIndex == MouseButton.Right ? "-1" : "+1";
        var p = mb.Position;
        float x0 = NameW + StatusW;
        int col = p.X >= x0 ? (int)((p.X - x0) / CellW) : -1;
        if (col >= WorkKind.Names.Length) col = -1;
        if (p.Y < HeadH)
        {
            if (col >= 0) Pressed?.Invoke($"prioall:{col}:{step}");
            AcceptEvent();
            return;
        }
        int r = _scroll + (int)((p.Y - HeadH) / RowH);
        if (r < 0 || r >= _rows.Count) return;
        if (col >= 0) Pressed?.Invoke($"prio:{_rows[r].Index}:{col}:{step}");
        else if (p.X < NameW) Pressed?.Invoke($"pick:crew:{_rows[r].Index}");
        AcceptEvent();
    }

    public override void _Draw()
    {
        float x0 = NameW + StatusW, cw = CellW;
        MetalPaint.Text(this, MetalPaint.Caps, new Vector2(4, 12), $"COLONIST ({_rows.Count})", 11, MetalPaint.InkFaint);
        MetalPaint.Text(this, MetalPaint.Caps, new Vector2(NameW, 12), "DOING", 11, MetalPaint.InkFaint);
        for (int w = 0; w < WorkKind.Names.Length; w++)
            MetalPaint.Text(this, MetalPaint.Caps, new Vector2(x0 + w * cw + 6, 12), WorkKind.Names[w].ToUpperInvariant(), 11, MetalPaint.InkDim);
        int n = Math.Min(RowsShown(), _rows.Count - _scroll);
        for (int k = 0; k < n; k++)
        {
            var row = _rows[_scroll + k];
            float y = HeadH + k * RowH;
            if (row.Lit) DrawRect(new Rect2(0, y, x0 + cw * WorkKind.Names.Length, RowH - 1), new Color(0.10f, 0.24f, 0.26f, 0.6f));
            else if (k % 2 == 1) DrawRect(new Rect2(0, y, x0 + cw * WorkKind.Names.Length, RowH - 1), new Color(1, 1, 1, 0.03f));
            MetalPaint.Text(this, MetalPaint.Face, new Vector2(4, y + 14), Fit(row.Name, NameW - 8, 13), 13, row.Lit ? MetalPaint.Teal : MetalPaint.Ink);
            MetalPaint.Text(this, MetalPaint.Face, new Vector2(NameW, y + 14), Fit(row.Status, StatusW - 6, 12), 12, MetalPaint.InkDim);
            for (int w = 0; w < WorkKind.Names.Length && w < row.Levels.Length; w++)
            {
                int v = row.Levels[w];
                var cell = new Rect2(x0 + w * cw + 2, y + 1, cw - 4, RowH - 3);
                var fill = v switch { 1 => new Color(0.12f, 0.34f, 0.30f), 3 => new Color(0.20f, 0.19f, 0.15f), 0 => new Color(0.10f, 0.10f, 0.11f), _ => new Color(0.16f, 0.18f, 0.20f) };
                DrawRect(cell, fill);
                DrawRect(cell, new Color(1, 1, 1, 0.10f), false, 1f);
                string t = Deck.Level(v);
                float tw = MetalPaint.Width(MetalPaint.Bold, t, 12);
                MetalPaint.Text(this, MetalPaint.Bold, new Vector2(cell.Position.X + (cell.Size.X - tw) / 2, y + 14), t, 12, v == 1 ? MetalPaint.Teal : v == 0 ? MetalPaint.InkFaint : MetalPaint.Ink);
                if (_flash.TryGetValue((row.Index, w), out var at0))
                {
                    float a = 1f - Mathf.Clamp((Time.GetTicksMsec() - at0) / (float)FlashMs, 0, 1);
                    DrawRect(cell, new Color(1f, 0.82f, 0.28f, 0.45f * a));
                    DrawRect(cell.Grow(1), new Color(1f, 0.82f, 0.28f, a), false, 2f);
                }
            }
        }
        if (_rows.Count > RowsShown())
        {
            float h = Size.Y - HeadH, bar = Mathf.Max(12, h * RowsShown() / _rows.Count);
            float at = HeadH + (h - bar) * _scroll / Math.Max(1, _rows.Count - RowsShown());
            DrawRect(new Rect2(Size.X - 5, at, 3, bar), new Color(1, 1, 1, 0.25f));
        }
    }

    static string Fit(string s, float w, int size)
    {
        while (s.Length > 3 && MetalPaint.Width(MetalPaint.Face, s, size) > w) s = s[..^2] + "…";
        return s;
    }
}

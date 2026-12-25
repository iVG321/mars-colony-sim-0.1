namespace MarsColony.View;

/// <summary>A small dark display sunk into the metal: it only says something. No rim of rubber, no lamp, nothing that asks to be pressed. Its words
/// stand on one line where they fit, else on as many as there is room for; what is cut is in the hover. Stands in a well of a <see cref="MetalStrip"/>.</summary>
public sealed partial class SunkDisplay : Control
{
    public int FontPx { get; set; } = 13;
    string _text = "";
    Color _ink = new(0.66f, 0.72f, 0.74f);

    public SunkDisplay()
    {
        MouseFilter = MouseFilterEnum.Pass;
        Resized += QueueRedraw;
    }

    public void Say(string text, Color? ink = null)
    {
        var want = ink ?? new Color(0.66f, 0.72f, 0.74f);
        if (text == _text && want == _ink) return;
        (_text, _ink) = (text, want);
        TooltipText = MetalPaint.Tip(text);
        QueueRedraw();
    }

    /// <summary>The glass itself, for any display that draws its own words: sunk, so the metal's edge above throws its shadow on it and a little sky lies
    /// on it below. An alarm tints the glass and lights a rim round it.</summary>
    public static void Glass(CanvasItem ci, Rect2 r, Color? glass = null, Color? rim = null)
    {
        var (at, end) = (r.Position, r.End);
        ci.DrawRect(r, glass ?? new Color(0.030f, 0.040f, 0.046f));
        for (int i = 0; i < 5; i++) ci.DrawRect(new Rect2(at.X, at.Y + i, r.Size.X, 1), new Color(0, 0, 0, 0.62f - 0.12f * i));
        for (int i = 0; i < 3; i++) ci.DrawRect(new Rect2(at.X + i, at.Y, 1, r.Size.Y), new Color(0, 0, 0, 0.45f - 0.14f * i));
        ci.DrawRect(new Rect2(at.X, end.Y - 1, r.Size.X, 1), new Color(1, 1, 1, 0.07f));
        if (rim is { } ink) ci.DrawRect(r.Grow(-0.5f), ink, false, 1f);
    }

    public override void _Draw()
    {
        Glass(this, new Rect2(Vector2.Zero, Size));
        if (_text.Length == 0) return;
        float room = Size.X - 16;
        int px = FontPx;
        IReadOnlyList<string> lines = MetalPaint.Wrap(MetalPaint.Face, _text, px, room, 1);
        if (MetalPaint.Width(MetalPaint.Face, _text, px) > room)
        {
            px = Math.Max(11, FontPx - 1);
            int most = Math.Max(1, (int)((Size.Y - 1) / (px + 1)));
            lines = MetalPaint.Wrap(MetalPaint.Face, _text, px, room, most);
        }
        float pitch = px + (lines.Count * (px + 2) > Size.Y - 2 ? 1 : 2), y = Mathf.Round((Size.Y - lines.Count * pitch) / 2 + px - 0.5f);
        foreach (var line in lines) { MetalPaint.Text(this, MetalPaint.Face, new Vector2(8, y), line, px, _ink); y += pitch; }
    }
}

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

    public override void _Draw()
    {
        var r = new Rect2(Vector2.Zero, Size);
        DrawRect(r, new Color(0.030f, 0.040f, 0.046f));
        // sunk: the metal's edge above throws its shadow on the glass, a little sky lies on it below
        for (int i = 0; i < 5; i++) DrawRect(new Rect2(0, i, Size.X, 1), new Color(0, 0, 0, 0.62f - 0.12f * i));
        for (int i = 0; i < 3; i++) DrawRect(new Rect2(i, 0, 1, Size.Y), new Color(0, 0, 0, 0.45f - 0.14f * i));
        DrawRect(new Rect2(0, Size.Y - 1, Size.X, 1), new Color(1, 1, 1, 0.07f));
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

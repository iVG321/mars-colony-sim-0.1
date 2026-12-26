namespace MarsColony.View;

/// <summary>The turning keys on a small plate by the pointer while a building is in hand: the console says them too, but nobody looks down there
/// while they look for a spot.</summary>
public sealed partial class TurnHint : Control
{
    const int Size1 = 13;
    const float KeyH = 19, Pad = 7, Tall = KeyH + 2 * Pad - 2;
    static readonly (string Key, string Does)[] Loose = [("Q  E", "or"), ("Ctrl + wheel", "turn"), ("R", "quarter turn")];
    static readonly (string Key, string Does)[] InRows = [("Q  E", "or"), ("Ctrl + wheel", "turn"), ("Drag", "a row"), ("Shift", "one more")], NoneLeft = InRows[..^1];
    static readonly (string Key, string Does)[] OnHatch = [("R", "next way that fits")];
    static readonly (string Key, string Does)[] Bends = [("Q  E", "or"), ("Ctrl + wheel", "bend"), ("R", "next way that fits")];
    (string Key, string Does)[] _rows = Loose;
    string _left = ""; bool _none;

    public TurnHint() { MouseFilter = MouseFilterEnum.Ignore; Visible = false; }

    /// <summary>By the pointer, kept between the strip and the console. Hatch: it hangs on one, which sets its turn; bends: a passage there bends; row: a drag lays a row. Left: how many more there are kits for, said first.</summary>
    public void Show(Vector2 pointer, float top, float bottom, bool hatch, bool bends, bool row, string left, bool none)
    {
        var rows = !hatch ? row ? none ? NoneLeft : InRows : Loose : bends ? Bends : OnHatch;
        if (rows != _rows || left != _left || none != _none || Size.X < 1) { (_rows, _left, _none) = (rows, left, none); Size = new Vector2(Walk(false), Tall); QueueRedraw(); }
        float wide = GetViewportRect().Size.X;
        var at = pointer + new Vector2(26, 30);
        if (at.X + Size.X > wide - 6) at.X = pointer.X - 16 - Size.X;
        if (at.Y + Tall > bottom - 12) at.Y = pointer.Y - 22 - Tall;
        Position = new Vector2(Mathf.Max(6, at.X), Mathf.Max(top + 6, at.Y)).Round();
        Visible = true;
    }

    public override void _Draw()
    {
        MetalPaint.Inset(this, new Rect2(Vector2.Zero, Size), MetalPaint.Glass with { A = 0.88f }, MetalPaint.GlassEdge, 4f);
        Walk(true);
    }

    /// <summary>The row from left to right, drawn or only measured: how wide it is.</summary>
    float Walk(bool draw)
    {
        float x = Pad + 1;
        if (_left.Length > 0)
        {
            if (draw) MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x, Pad + 13), _left, Size1, _none ? MetalPaint.Amber : MetalPaint.Green);
            x += MetalPaint.Width(MetalPaint.Bold, _left, Size1) + 14;
        }
        foreach (var (key, does) in _rows)
        {
            float kw = MetalPaint.Width(MetalPaint.Bold, key, Size1) + 12;
            if (draw)
            {
                MetalPaint.Key(this, new Rect2(x, Pad - 1, kw, KeyH), false, false);
                MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x + 6, Pad + 12), key, Size1, MetalPaint.Amber);
                MetalPaint.Text(this, MetalPaint.Face, new Vector2(x + kw + 6, Pad + 12), does, Size1, MetalPaint.Ink);
            }
            x += kw + 6 + MetalPaint.Width(MetalPaint.Face, does, Size1) + (does == "or" ? 6 : 14);
        }
        return x - 14 + Pad + 1;
    }
}

namespace MarsColony.View;

/// <summary>The help window (F1): every key as a cap with what it does, in five short groups.</summary>
public sealed partial class KeysCard : Control
{
    static readonly (string Head, (string Key, string Does)[] Rows)[] Left =
    [
        ("TIME", [("Space", "Pause, or run on"), ("1 to 4", "Speed " + string.Join(", ", GameSession.Ladder.Skip(1).Select(x => $"{x:0.#}×")))]),
        ("CAMERA", [("W A S D", "Move (or drag with the middle button)"), ("Q  E", "Turn"), ("Wheel", "Zoom to the mouse"), ("Right drag", "Turn and tilt"), ("Tab", "From above, or at an angle"), ("Z", "Watch a ship come down"), ("R", "Roofs on or off")]),
        ("GAME", [("F1", "This window"), ("Esc", "Close, drop the selection, then the menu")]),
    ];
    static readonly (string Head, (string Key, string Does)[] Rows)[] Right =
    [
        ("BUILDINGS", [("Click", "Its card"), ("PgUp PgDn", "Priority up or down"), ("X", "Switch it off or on"), ("Del", "Dismantle it"), ("M", "Full details")]),
        ("COLONISTS", [("Click", "Pick one; drag a box for more"), ("Right click", "Do this now: build, carry, work here, go there"), ("I", "Go inside and rest"), ("F", "Follow them"), ("X", "Stop the order")]),
        ("OPEN", [("B", "Build"), ("C  N  G", "Colony, Needs you, Goals"), ("L  U", "Earth, Workers"), ("J  K", "Jobs, tech map"), ("Y  F2", "The log, the photo album"), ("P  O", "Power and air over the base")]),
    ];
    const float Row = 25, Head = 32, ColW = 400;

    public KeysCard() { MouseFilter = MouseFilterEnum.Ignore; CustomMinimumSize = new Vector2(ColW * 2 + 30, Mathf.Max(Tall(Left), Tall(Right))); }

    static float Tall((string, (string, string)[] Rows)[] groups) => groups.Sum(g => Head + g.Rows.Length * Row);

    public override void _Draw()
    {
        Column(0, Left);
        Column(ColW + 30, Right);
    }

    void Column(float x, (string Head, (string Key, string Does)[] Rows)[] groups)
    {
        float y = 0;
        foreach (var (head, rows) in groups)
        {
            MetalPaint.Text(this, MetalPaint.Caps, new Vector2(x, y + 21), head, 12, MetalPaint.Teal);
            y += Head;
            foreach (var (key, does) in rows)
            {
                float w = Mathf.Max(28, MetalPaint.Width(MetalPaint.Bold, key, 13) + 16);
                MetalPaint.Key(this, new Rect2(x, y, w, Row - 4), false, false);
                MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x + (w - MetalPaint.Width(MetalPaint.Bold, key, 13)) / 2, y + 15), key, 13, MetalPaint.Ink);
                MetalPaint.Text(this, MetalPaint.Face, new Vector2(x + 98, y + 15), MetalPaint.Fit(MetalPaint.Face, does, 14, ColW - 98), 14, MetalPaint.InkDim);
                y += Row;
            }
        }
    }
}

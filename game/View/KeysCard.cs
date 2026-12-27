namespace MarsColony.View;

/// <summary>The help window (F1): every key as a cap with what it does, in short groups.</summary>
public sealed partial class KeysCard : Control
{
    static readonly (string Head, (string Key, string Does)[] Rows)[] Left =
    [
        ("TIME", [("Space", "Pause, or run on"), ("1 to 4", "Speed " + string.Join(", ", GameSession.Ladder.Skip(1).Select(x => $"{x:0.#}×")))]),
        ("CAMERA", [("W A S D", "Move (or drag with the middle button)"), ("Q  E", "Turn"), ("Wheel", "Zoom to the mouse"), ("Alt + wheel", "Tilt"), ("Tab", "From above, or at an angle"), ("Z", "Watch a ship come down"), ("R", "Roofs: auto, on or off"), ("V", "Ice under the surveyed ground")]),
        ("PLACING", [("Click", "Place it; with Shift the next, while there are kits"), ("Drag", "A row of them, planned past the kits; a street of tubes"), ("Ctrl + Z", "Take back the last placing or cancelling"), ("Ctrl + C", "One more like the one picked"), ("Q  E", "Turn it a little; bend a passage"), ("Ctrl + wheel", "The same with the mouse"), ("R", "Turn it a quarter; on a hatch, the next way that fits"), ("Ctrl", "Hold: no lining up with its neighbours"), ("Right click", "Put it away")]),
        ("GAME", [("P  O", "Power and air over the base"), ("F1", "This window"), ("F3", "Frame rate, and what a frame costs"), ("F11", "Full screen, or back to a window"), ("Esc", "Close, drop the selection, then the menu")]),
    ];
    static readonly (string Head, (string Key, string Does)[] Rows)[] Right =
    [
        ("BUILDINGS", [("Click", "Its card. Twice: all of its kind on the screen"), ("Shift + click", "One more, or one less; a box takes many"), ("PgUp PgDn", "Priority up or down"), ("F", "A site: build it first, before the others"), ("X", "Switch it off or on"), ("Del", "Take it down, or call the site off"), ("M", "Details")]),
        ("COLONISTS", [("Click", "Pick one; drag a box for more"), ("Right click", "Do this now: build, carry, work here, go there"), ("I", "Go inside and rest"), ("F", "Follow them"), ("X", "Stop the order"), (",   .", "Comma: the one before. Dot: the next one")]),
        ("VEHICLES", [("Right click", "Drive there"), ("I", "Survey: round the nearest orbital hint"), ("T", "Draw a route; double click sends it"), ("Right click", "Drawing: take the last step back"), ("H", "Come home")]),
        ("OPEN", [("B  /", "Build, and search it"), ("N", "HALE-9's list: all that needs you"), ("C  G", "Colony, Goals"), ("L  K", "Earth, tech map"), ("U  J", "Crew: workplaces, job order"), ("Y  F2", "The log, the photo album")]),
    ];
    const float Row = 23, Head = 27, ColW = 430, DoesX = 108;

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
            MetalPaint.Text(this, MetalPaint.Caps, new Vector2(x, y + 19), head, 12, MetalPaint.Teal);
            y += Head;
            foreach (var (key, does) in rows)
            {
                float w = Mathf.Max(28, MetalPaint.Width(MetalPaint.Bold, key, 13) + 16);
                MetalPaint.Key(this, new Rect2(x, y, w, Row - 4), false, false);
                MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x + (w - MetalPaint.Width(MetalPaint.Bold, key, 13)) / 2, y + 15), key, 13, MetalPaint.Ink);
                MetalPaint.Text(this, MetalPaint.Face, new Vector2(x + DoesX, y + 15), MetalPaint.Fit(MetalPaint.Face, does, 14, ColW - DoesX), 14, MetalPaint.InkDim);
                y += Row;
            }
        }
    }
}

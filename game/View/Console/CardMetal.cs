namespace MarsColony.View;

/// <summary>
/// The heavy frame of a picked thing's card (Ivo, 2027-01-01, after his picture): one plate from the picture to the last panel, the same thickness everywhere, cut corners with a bolted
/// bracket in each, one notch a panel and hazard paint in one corner. It is drawn in code, so it stretches with the window, on two layers: the metal behind the glass, and the brackets over
/// the glass's corners. It wears as its building does: scratches and rust by condition, Mars dust by dust; a building that is fine has a clean one. Sizes: data/console.json "card".
/// </summary>
public sealed partial class CardMetal : Control
{
    static readonly CardLook G = ConsoleLook.Card;
    static readonly Color Steel = new(0.66f, 0.66f, 0.665f), Bracket = new(0.80f, 0.79f, 0.78f), Dust = new(0.78f, 0.45f, 0.27f);

    readonly Layer _over;
    Rect2 _picture;
    Rect2[] _wells = Array.Empty<Rect2>();
    float _scratch, _dust;

    public CardMetal()
    {
        // a sheet that ends is followed by its mirror image: no seam, however wide or high the plate
        MouseFilter = MouseFilterEnum.Ignore; TextureRepeat = TextureRepeatEnum.Mirror;
        _over = new Layer(this) { MouseFilter = MouseFilterEnum.Ignore, TextureRepeat = TextureRepeatEnum.Mirror };
        Resized += Again;
    }

    /// <summary>What lies over the glass: added after the panels.</summary>
    public Control Over => _over;

    void Again() { _over.Size = Size; QueueRedraw(); _over.QueueRedraw(); }

    /// <summary>The holes in it: the picture's (empty: none) and the panels', left to right.</summary>
    public void Holes(Rect2 picture, IReadOnlyList<Rect2> wells)
    {
        if (picture == _picture && wells.SequenceEqual(_wells)) return;
        (_picture, _wells) = (picture, wells.ToArray());
        Again();
    }

    /// <summary>How it has worn, both 0 to 1. In steps, so a part that wears by the hour does not draw it anew every second.</summary>
    public void Wear(double scratch, double dust)
    {
        float a = Mathf.Round((float)scratch * 8) / 8, b = Mathf.Round((float)dust * 8) / 8;
        if (a == _scratch && b == _dust) return;
        (_scratch, _dust) = (a, b);
        Again();
    }

    /// <summary>Where a card has less to say than there is room for: plain plates, framed like the rest.</summary>
    IEnumerable<Rect2> Blanks()
    {
        for (int i = 0; i < _wells.Length; i++)
        {
            float from = _wells[i].End.X + G.Frame + 1, to = i + 1 < _wells.Length ? _wells[i + 1].Position.X - G.Frame - 1 : Size.X;
            if (to - from > 2 * G.Arm + 4) yield return new Rect2(from, -G.Out, to - from, Size.Y + 2 * G.Out);
        }
    }

    /// <summary>It has panels and no picture.</summary>
    bool Open => _picture.Size.X <= 0 && _wells.Length > 0 && _wells[0].Position.X > 60;

    /// <summary>The step it is at now, for the small metal on the glass.</summary>
    public float Scratch => _scratch;

    IEnumerable<Rect2> Cells { get { if (_picture.Size.X > 0) yield return _picture; foreach (var w in _wells) yield return w; } }

    public override void _Draw()
    {
        if (Size.X < 20) return;
        float f = G.Frame;
        // the rails that make one card of it, over and under the words
        var (left, right) = (_picture.Size.X > 0 ? _picture.End.X + f : Open ? G.Cut : 0, _wells.Length > 0 ? _wells[0].Position.X - f : Size.X);
        if (right - left > 20)
            foreach (float y in new[] { -G.Out, Size.Y + G.Out - f }) Metal(this, MetalPaint.Chamfer(new Rect2(left - 1, y, right - left + 2, f), 0), Steel.Darkened(0.30f));
        // no room for the picture: the words have a left end all the same
        if (Open) Metal(this, MetalPaint.Chamfer(new Rect2(-G.Out, G.Cut - G.Out, f, Size.Y + 2 * (G.Out - G.Cut)), 0), Steel);
        foreach (var b in Blanks())
        {
            DrawColoredPolygon(MetalPaint.Chamfer(b.Grow(1), G.Cut), new Color(0.015f, 0.015f, 0.015f, 0.9f));
            Metal(this, MetalPaint.Chamfer(b, G.Cut), Steel);
            Calm(MetalPaint.Chamfer(b.Grow(-f), G.Inset));
        }
        foreach (var w in Cells)
        {
            var cell = w.Grow(f);
            DrawColoredPolygon(MetalPaint.Chamfer(cell.Grow(1), G.Cut), new Color(0.015f, 0.015f, 0.015f, 0.9f));
            Metal(this, MetalPaint.Chamfer(cell, G.Cut), Steel);
            DrawRect(w.Grow(1), new Color(0.02f, 0.02f, 0.02f));
            WornMetal.Edge(this, new Vector2(w.Position.X + G.Inset, w.End.Y + 1.5f), new Vector2(w.End.X - G.Inset, w.End.Y + 1.5f), 0.5f);
            if (cell.Size.X > 4 * G.Arm) Notch(cell);
        }
    }

    /// <summary>The middle of a blank plate: quiet metal however the building has worn. Dust lies only along its edges, most of it at the foot, and thins out to nothing.</summary>
    void Calm(Vector2[] pts)
    {
        var cut = new Vector2(2100, 30);
        WornMetal.Fill(this, pts, Steel.Darkened(0.62f), cut, clean: true);
        if (_dust > 0) WornMetal.Rim(this, pts, Dust.Darkened(0.25f), 0.55f * _dust, 6 + 8 * _dust, 10 + 22 * _dust, cut);
        for (int i = 0; i < pts.Length; i++)
        {
            Vector2 a = pts[i], b = pts[(i + 1) % pts.Length], dir = (b - a).Normalized();
            DrawLine(a, b, dir.X > 0.1f ? new Color(0, 0, 0, 0.55f) : new Color(1, 0.98f, 0.95f, 0.07f), 1);     // it lies deeper than its frame
        }
    }

    /// <summary>A bolted piece in the lower rail, always as far from the cell's right corner.</summary>
    void Notch(Rect2 cell)
    {
        float x1 = cell.End.X - G.Arm - 12, x0 = x1 - G.Notch, y1 = cell.End.Y, y0 = y1 - G.Frame + 1;
        Metal(this, new Vector2[] { new(x0 + 4, y0), new(x1 - 4, y0), new(x1, y1), new(x0, y1) }, Bracket, false);
        for (float x = (x0 + x1) / 2 - 7; x < (x0 + x1) / 2 + 7; x += 5) DrawRect(new Rect2(x, y0 + 1.5f, 3, 1), new Color(0, 0, 0, 0.75f));
    }

    /// <summary>A piece of it as worn as the building is: clean steel, the worn metal over it, its edge, and what lies on it.</summary>
    void Metal(CanvasItem on, Vector2[] pts, Color tint, bool deep = true)
    {
        var cut = new Vector2(2100, 30);
        WornMetal.Fill(on, pts, tint, cut, clean: true);
        if (_scratch > 0) WornMetal.Fill(on, pts, tint.Darkened(0.08f) with { A = Mathf.Min(1, 0.25f + _scratch) }, cut + new Vector2(300, 20));
        for (int i = 0; i < pts.Length; i++)
        {
            // clockwise, so the outside is at the left hand
            Vector2 a = pts[i], b = pts[(i + 1) % pts.Length], dir = (b - a).Normalized(), normal = new(dir.Y, -dir.X);
            float face = -normal.Y * 0.85f - normal.X * 0.4f;
            var inset = -normal * 0.5f;
            if (face > 0.1f) { on.DrawLine(a + inset, b + inset, new Color(1, 0.98f, 0.95f, 0.26f * face), 1); WornMetal.Edge(on, a + inset, b + inset, face * (0.25f + 0.6f * _scratch), cut); }
            else on.DrawLine(a + inset, b + inset, new Color(0, 0, 0, 0.5f * Mathf.Clamp(-face + 0.3f, 0, 1)), 1);
        }
        if (deep && _scratch > 0.1f) Scratches(on, pts);
        if (_dust > 0) WornMetal.Fill(on, pts, Dust with { A = Mathf.Min(1, 0.45f + 0.55f * _dust) }, cut, dust: true);
    }

    /// <summary>Deep ones, down to the bright metal, and paint chipped off to the rust: more of them the more it is worn, always at the same places.</summary>
    void Scratches(CanvasItem on, Vector2[] pts)
    {
        float left = pts.Min(p => p.X), right = pts.Max(p => p.X), top = pts.Min(p => p.Y), foot = pts.Max(p => p.Y);
        int n = (int)((right - left + foot - top) / 9 * _scratch), seed = (int)(left * 7 + top * 13);
        for (int i = 0; i < n; i++)
        {
            float x = Mathf.Lerp(left, right, WornMetal.At(seed + i, 71)), y = Mathf.Lerp(top, foot, WornMetal.At(seed + i, 72)), kind = WornMetal.At(seed + i, 73);
            // along the rail it is on: only what lies on the metal, the glass is drawn over the rest
            bool rail = y < top + G.Frame + 1 || y > foot - G.Frame - 1;
            if (!rail && x > left + G.Frame && x < right - G.Frame) { if (WornMetal.At(seed + i, 74) < 0.5f) y = top + WornMetal.At(seed + i, 75) * G.Frame; else y = foot - WornMetal.At(seed + i, 75) * G.Frame; rail = true; }
            float run = 3 + 11 * WornMetal.At(seed + i, 76), lean = (WornMetal.At(seed + i, 77) - 0.5f) * 3;
            var a = new Vector2(x, y); var b = rail ? new Vector2(Mathf.Min(right - 1, x + run), Mathf.Clamp(y + lean, top + 0.5f, foot - 0.5f)) : new Vector2(Mathf.Clamp(x + lean, left + 0.5f, right - 0.5f), Mathf.Min(foot - 1, y + run));
            if (kind < 0.55f) { on.DrawLine(a + new Vector2(0, 1), b + new Vector2(0, 1), new Color(0, 0, 0, 0.45f), 1); on.DrawLine(a, b, new Color(1, 0.97f, 0.92f, 0.35f + 0.35f * kind), 1); }
            else on.DrawRect(new Rect2(a.Round(), new Vector2(2 + Mathf.Round(3 * WornMetal.At(seed + i, 78)), 2)), new Color(0.42f, 0.19f, 0.09f, 0.85f));
        }
    }

    /// <summary>The bracket over one corner. <paramref name="at"/>: the cell's corner; sx, sy: which way the cell lies from it.</summary>
    void Corner(CanvasItem on, Vector2 at, int sx, int sy, bool hazard)
    {
        float f = G.Frame + 1, a = G.Arm, c = G.Cut, i = G.Inset;
        var pts = new Vector2[] { new(0, c), new(c, 0), new(a, 0), new(a - 4, f), new(f + i, f), new(f, f + i), new(f, a - 4), new(0, a) };
        for (int k = 0; k < pts.Length; k++) pts[k] = at + new Vector2(pts[k].X * sx, pts[k].Y * sy);
        if (sx * sy < 0) Array.Reverse(pts);
        var shade = pts.Select(p => p + new Vector2(0.5f, 1)).ToArray();
        on.DrawColoredPolygon(shade, new Color(0, 0, 0, 0.55f));
        Metal(on, pts, Bracket, false);
        WornMetal.Screw(on, at + new Vector2(sx * (f + 0.5f), sy * (f + 0.5f)), 1.6f);
        if (hazard) Hazard(on, at, sx, sy);
    }

    /// <summary>Paint across one corner, where there is only the picture under it.</summary>
    void Hazard(CanvasItem on, Vector2 at, int sx, int sy)
    {
        float f = G.Frame + 1, leg = G.Hazard;
        var tri = new Vector2[] { at + new Vector2(sx * f, sy * f), at + new Vector2(sx * (f + leg), sy * f), at + new Vector2(sx * f, sy * (f + leg)) };
        on.DrawColoredPolygon(tri, new Color(0.05f, 0.05f, 0.05f));
        // stripes along the corner's own diagonal, each as wide as the gap after it
        const int stripes = 3;
        for (int k = 0; k < stripes; k++)
        {
            float from = (k + 0.45f) / stripes * leg, to = (k + 0.95f) / stripes * leg;
            Vector2 P(float x, float y) => at + new Vector2(sx * (f + x), sy * (f + y));
            on.DrawColoredPolygon(new[] { P(from, 0), P(to, 0), P(0, to), P(0, from) }, MetalPaint.HazardPaint.Darkened(0.12f + 0.25f * _scratch));
        }
        on.DrawLine(tri[1], tri[2], new Color(0, 0, 0, 0.85f), 1.5f, true);
        if (_scratch + _dust > 0) WornMetal.Fill(on, tri, Dust with { A = 0.5f * Mathf.Max(_dust, _scratch * 0.5f) }, new Vector2(60, 10), dust: true);
    }

    sealed partial class Layer(CardMetal metal) : Control
    {
        public override void _Draw()
        {
            if (metal.Open)
            {
                metal.Corner(this, new Vector2(-G.Out, -G.Out), 1, 1, false);
                metal.Corner(this, new Vector2(-G.Out, metal.Size.Y + G.Out), 1, -1, false);
            }
            foreach (var (cell, picture) in metal.Cells.Select(w => (w.Grow(G.Frame), w == metal._picture)).Concat(metal.Blanks().Select(b => (b, false))))
            {
                metal.Corner(this, cell.Position, 1, 1, false);
                metal.Corner(this, new Vector2(cell.End.X, cell.Position.Y), -1, 1, false);
                metal.Corner(this, cell.End, -1, -1, false);
                metal.Corner(this, new Vector2(cell.Position.X, cell.End.Y), 1, -1, picture);
            }
        }
    }
}

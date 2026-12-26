namespace MarsColony.View;

/// The console's material, carried over from the old game's HUD console (Ivo 2026-12-11; target art/hud_target_v1.jpg): worn brushed metal with bevels, rivets, grills, hazard trim
/// and dark recessed glass. Everything is drawn with the canvas calls from one small procedural texture made once, so the frame costs a few hundred draw
/// commands, redrawn only when the window size changes.
public static class MetalPaint
{
    public static readonly Color Steel = new(0.30f, 0.31f, 0.33f);
    public static readonly Color SteelDark = new(0.17f, 0.18f, 0.20f);
    public static readonly Color SteelLight = new(0.42f, 0.43f, 0.45f);
    public static readonly Color Glass = new(0.055f, 0.07f, 0.085f, 0.97f);
    public static readonly Color GlassEdge = new(0.40f, 0.44f, 0.48f, 0.55f);
    public static readonly Color HazardPaint = new(0.86f, 0.50f, 0.13f);
    public static readonly Color Ink = new(0.90f, 0.92f, 0.94f);
    public static readonly Color InkDim = new(0.62f, 0.66f, 0.70f);
    public static readonly Color InkFaint = new(0.55f, 0.59f, 0.63f);
    public static readonly Color Amber = new(0.98f, 0.72f, 0.25f);
    public static readonly Color Red = new(0.95f, 0.30f, 0.26f);
    public static readonly Color Teal = new(0.42f, 0.86f, 0.86f);
    public static readonly Color Green = new(0.45f, 0.86f, 0.50f);

    /// <summary>The ink for an Advice tone: calm keeps <paramref name="calm"/>.</summary>
    public static Color ToneInk(MarsColony.Advice.Tone tone, Color calm) => tone switch
    {
        MarsColony.Advice.Tone.Critical => Red,
        MarsColony.Advice.Tone.Warning => Amber,
        MarsColony.Advice.Tone.Notice => new Color(0.56f, 0.74f, 0.92f),
        MarsColony.Advice.Tone.Good => Green,
        _ => calm,
    };

    private static ImageTexture? _brushed;

    /// Brushed, worn metal: horizontal streaks, a fine grain and a few scratches and dust specks, grey around 0.5 so a tint multiplies it.
    public static Texture2D Brushed => _brushed ??= MakeBrushed();

    private static ImageTexture MakeBrushed()
    {
        const int w = 256, h = 128;
        var img = Image.CreateEmpty(w, h, false, Image.Format.Rgb8);
        var rnd = new Random(4242);
        var rows = new float[h];
        for (int y = 0; y < h; y++) rows[y] = (float)(rnd.NextDouble() - 0.5) * 0.10f;
        // streaks: each row has a slowly varying brightness along x
        for (int y = 0; y < h; y++)
        {
            float phase = (float)rnd.NextDouble() * 6.28f, freq = 0.02f + (float)rnd.NextDouble() * 0.05f;
            for (int x = 0; x < w; x++)
            {
                float v = 0.82f + rows[y] + Mathf.Sin(phase + x * freq) * 0.025f + (float)(rnd.NextDouble() - 0.5) * 0.06f;
                img.SetPixel(x, y, new Color(v, v, v));
            }
        }
        // scratches: short light and dark diagonal strokes
        for (int k = 0; k < 40; k++)
        {
            int x0 = rnd.Next(w), y0 = rnd.Next(h), len = 6 + rnd.Next(26);
            float dy = (float)(rnd.NextDouble() - 0.5) * 0.5f, shade = rnd.NextDouble() < 0.5 ? 0.12f : -0.12f;
            for (int i = 0; i < len; i++)
            {
                int x = (x0 + i) % w, y = ((int)(y0 + i * dy) % h + h) % h;
                var c = img.GetPixel(x, y);
                img.SetPixel(x, y, new Color(c.R + shade, c.G + shade, c.B + shade));
            }
        }
        // dust specks and pits
        for (int k = 0; k < 260; k++)
        {
            int x = rnd.Next(w), y = rnd.Next(h);
            float shade = rnd.NextDouble() < 0.7 ? -0.18f : 0.10f;
            var c = img.GetPixel(x, y);
            img.SetPixel(x, y, new Color(c.R + shade, c.G + shade * 0.9f, c.B + shade * 0.8f));
        }
        return ImageTexture.CreateFromImage(img);
    }

    /// A chamfered outline: the rectangle with its corners cut by <paramref name="cut"/> (0 for square), clockwise from the top left.
    public static Vector2[] Chamfer(Rect2 r, float cut, bool tl = true, bool tr = true, bool br = true, bool bl = true)
    {
        var p = new List<Vector2>(8);
        float x0 = r.Position.X, y0 = r.Position.Y, x1 = r.End.X, y1 = r.End.Y;
        if (tl && cut > 0) { p.Add(new(x0, y0 + cut)); p.Add(new(x0 + cut, y0)); } else p.Add(new(x0, y0));
        if (tr && cut > 0) { p.Add(new(x1 - cut, y0)); p.Add(new(x1, y0 + cut)); } else p.Add(new(x1, y0));
        if (br && cut > 0) { p.Add(new(x1, y1 - cut)); p.Add(new(x1 - cut, y1)); } else p.Add(new(x1, y1));
        if (bl && cut > 0) { p.Add(new(x0 + cut, y1)); p.Add(new(x0, y1 - cut)); } else p.Add(new(x0, y1));
        return p.ToArray();
    }

    /// A metal plate over a polygon: the brushed texture tinted <paramref name="tint"/>, a lit edge where the outline faces up or left and a shadowed
    /// one where it faces down or right (the bevel), and a dark rim. The canvas item must repeat its textures (<see cref="Prepare"/>).
    public static void Plate(CanvasItem ci, Vector2[] pts, Color tint, float bevel = 2f, float texScale = 1f)
    {
        var uvs = new Vector2[pts.Length];
        for (int i = 0; i < pts.Length; i++) uvs[i] = pts[i] / (new Vector2(256, 128) * texScale);
        var cols = new Color[pts.Length];
        // a soft vertical shade: lighter at the top of the plate, darker at the bottom
        float top = pts.Min(p => p.Y), bottom = pts.Max(p => p.Y), span = Mathf.Max(1f, bottom - top);
        for (int i = 0; i < pts.Length; i++) cols[i] = tint.Lightened(0.10f * (1f - (pts[i].Y - top) / span)).Darkened(0.12f * ((pts[i].Y - top) / span));
        ci.DrawPolygon(pts, cols, uvs, Brushed);
        Bevel(ci, pts, bevel);
    }

    /// The bevel of a closed outline: lit edges face up or left, shadowed edges face down or right.
    public static void Bevel(CanvasItem ci, Vector2[] pts, float width = 2f, float lit = 0.22f, float shade = 0.45f)
    {
        var centre = Vector2.Zero;
        foreach (var p in pts) centre += p;
        centre /= pts.Length;
        for (int i = 0; i < pts.Length; i++)
        {
            Vector2 a = pts[i], b = pts[(i + 1) % pts.Length];
            var dir = (b - a).Normalized();
            var normal = new Vector2(dir.Y, -dir.X);
            if (normal.Dot((a + b) / 2 - centre) < 0) normal = -normal;   // outward
            float face = -normal.Y * 0.8f - normal.X * 0.6f;   // up and left are lit
            var inset = -normal * (width * 0.5f + 0.5f);
            var col = face > 0 ? new Color(1, 1, 1, lit * Mathf.Clamp(face, 0.25f, 1f)) : new Color(0, 0, 0, shade * Mathf.Clamp(-face, 0.3f, 1f));
            ci.DrawLine(a + inset, b + inset, col, width);
        }
        ci.DrawPolyline([.. pts, pts[0]], new Color(0.03f, 0.03f, 0.04f, 0.9f), 1f);
    }

    /// A recessed screen: dark glass, its upper and left inner edges in shadow, its lower and right edges catching a little light.
    public static void Inset(CanvasItem ci, Rect2 r, Color? glass = null, Color? rim = null, float cut = 3f)
    {
        var pts = Chamfer(r, cut);
        ci.DrawColoredPolygon(pts, glass ?? Glass);
        for (int i = 0; i < pts.Length; i++)
        {
            Vector2 a = pts[i], b = pts[(i + 1) % pts.Length];
            var d = b - a;
            bool upperLeft = d.X > 0.1f && Mathf.Abs(d.Y) < Mathf.Abs(d.X) || d.Y < -0.1f && Mathf.Abs(d.X) < Mathf.Abs(d.Y);   // the top edge runs right, the left edge runs up
            ci.DrawLine(a, b, upperLeft ? new Color(0, 0, 0, 0.75f) : new Color(1, 1, 1, 0.16f), 1.5f);
        }
        if (rim is { } rc) ci.DrawPolyline([.. pts, pts[0]], rc, 1.5f);
    }

    public static void Rivet(CanvasItem ci, Vector2 c, float r = 3f)
    {
        ci.DrawCircle(c + new Vector2(0.6f, 0.9f), r + 0.6f, new Color(0, 0, 0, 0.55f));
        ci.DrawCircle(c, r, SteelLight.Darkened(0.15f));
        ci.DrawCircle(c - new Vector2(r * 0.25f, r * 0.25f), r * 0.55f, SteelLight.Lightened(0.25f));
        ci.DrawCircle(c - new Vector2(r * 0.4f, r * 0.4f), r * 0.2f, new Color(1, 1, 1, 0.55f));
    }

    /// A grill of slots across the rectangle: each slot dark with a lit lower lip.
    public static void Grill(CanvasItem ci, Rect2 r, bool vertical, float slot = 3f, float gap = 4f)
    {
        if (vertical)
        {
            for (float x = r.Position.X; x + slot <= r.End.X; x += slot + gap)
            {
                ci.DrawRect(new Rect2(x, r.Position.Y, slot, r.Size.Y), new Color(0.02f, 0.02f, 0.03f, 0.9f));
                ci.DrawLine(new Vector2(x + slot + 0.5f, r.Position.Y), new Vector2(x + slot + 0.5f, r.End.Y), new Color(1, 1, 1, 0.12f), 1f);
            }
            return;
        }
        for (float y = r.Position.Y; y + slot <= r.End.Y; y += slot + gap)
        {
            ci.DrawRect(new Rect2(r.Position.X, y, r.Size.X, slot), new Color(0.02f, 0.02f, 0.03f, 0.9f));
            ci.DrawLine(new Vector2(r.Position.X, y + slot + 0.5f), new Vector2(r.End.X, y + slot + 0.5f), new Color(1, 1, 1, 0.12f), 1f);
        }
    }

    /// Hazard trim: diagonal dusty orange and black stripes in the rectangle, with a dark line above and below.
    public static void Hazard(CanvasItem ci, Rect2 r, float stripe = 10f, float alpha = 0.85f)
    {
        ci.DrawRect(r, new Color(0.07f, 0.06f, 0.05f));
        float h = r.Size.Y;
        for (float x = r.Position.X - h; x < r.End.X; x += stripe * 2)
        {
            var poly = new[] { new Vector2(x, r.End.Y), new Vector2(x + h, r.Position.Y), new Vector2(x + h + stripe, r.Position.Y), new Vector2(x + stripe, r.End.Y) };
            var clipped = Clip(poly, r);
            if (clipped.Length >= 3) ci.DrawColoredPolygon(clipped, HazardPaint with { A = alpha });
        }
        ci.DrawLine(r.Position, new Vector2(r.End.X, r.Position.Y), new Color(0, 0, 0, 0.8f), 1f);
        ci.DrawLine(new Vector2(r.Position.X, r.End.Y), r.End, new Color(0, 0, 0, 0.8f), 1f);
    }

    /// The polygon clipped to the rectangle (Sutherland-Hodgman against its four sides).
    public static Vector2[] Clip(Vector2[] poly, Rect2 r)
    {
        var list = poly.ToList();
        list = ClipEdge(list, p => p.X >= r.Position.X, (a, b) => Cross(a, b, r.Position.X, true));
        list = ClipEdge(list, p => p.X <= r.End.X, (a, b) => Cross(a, b, r.End.X, true));
        list = ClipEdge(list, p => p.Y >= r.Position.Y, (a, b) => Cross(a, b, r.Position.Y, false));
        list = ClipEdge(list, p => p.Y <= r.End.Y, (a, b) => Cross(a, b, r.End.Y, false));
        return list.ToArray();
    }

    private static List<Vector2> ClipEdge(List<Vector2> input, Func<Vector2, bool> inside, Func<Vector2, Vector2, Vector2> cross)
    {
        var output = new List<Vector2>();
        for (int i = 0; i < input.Count; i++)
        {
            Vector2 cur = input[i], prev = input[(i + input.Count - 1) % input.Count];
            bool ci = inside(cur), pi = inside(prev);
            if (ci)
            {
                if (!pi) output.Add(cross(prev, cur));
                output.Add(cur);
            }
            else if (pi) output.Add(cross(prev, cur));
        }
        return output;
    }

    private static Vector2 Cross(Vector2 a, Vector2 b, float at, bool vertical)
    {
        float t = vertical ? (at - a.X) / (b.X - a.X) : (at - a.Y) / (b.Y - a.Y);
        return a + (b - a) * t;
    }

    /// Small screws in the four corners of a rectangle, <paramref name="inset"/> px in.
    public static void Screws(CanvasItem ci, Rect2 r, float inset = 6f, float radius = 2.6f)
    {
        Rivet(ci, r.Position + new Vector2(inset, inset), radius);
        Rivet(ci, new Vector2(r.End.X - inset, r.Position.Y + inset), radius);
        Rivet(ci, new Vector2(r.Position.X + inset, r.End.Y - inset), radius);
        Rivet(ci, r.End - new Vector2(inset, inset), radius);
    }

    // ---- type ----------------------------------------------------------------------------------------------------

    private static Font? _face, _bold, _caps;

    /// Bahnschrift (Windows' DIN face), condensed: the console's mission control type, Segoe UI where it is missing.
    public static Font Face => _face ??= new SystemFont { FontNames = ["Bahnschrift SemiCondensed", "Bahnschrift", "Segoe UI", "Noto Sans", "sans-serif"], FontWeight = 400, FontStretch = 87 };

    public static Font Bold => _bold ??= new SystemFont { FontNames = ["Bahnschrift SemiBold SemiConden", "Bahnschrift", "Segoe UI", "Noto Sans", "sans-serif"], FontWeight = 600, FontStretch = 87 };

    /// The small-caps labels: the face spaced out a little.
    public static Font Caps => _caps ??= new FontVariation { BaseFont = Face, SpacingGlyph = 1 };

    public static float Width(Font font, string text, int size) => text.Length == 0 ? 0 : font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;

    /// Text drawn with its baseline at <paramref name="baseline"/>, from the left edge; returns the x after it.
    public static float Text(CanvasItem ci, Font font, Vector2 baseline, string text, int size, Color colour)
    {
        if (text.Length == 0) return baseline.X;
        ci.DrawString(font, baseline, text, HorizontalAlignment.Left, -1, size, colour);
        return baseline.X + Width(font, text, size);
    }

    /// The text cut to a width with "…" (whole when it fits).
    public static string Fit(Font font, string text, int size, float width)
    {
        if (Width(font, text, size) <= width) return text;
        while (text.Length > 1 && Width(font, text + "…", size) > width) text = text[..^1];
        return text.TrimEnd() + "…";
    }

    /// The largest size from <paramref name="size"/> down to <paramref name="least"/> at which the text fits the width.
    public static int FitSize(Font font, string text, int size, int least, float width)
    {
        while (size > least && Width(font, text, size) > width) size--;
        return size;
    }

    private static readonly Dictionary<(Font, string, int, int, int), List<string>> _wraps = new();

    /// The text on at most <paramref name="maxLines"/> lines of a width, broken at spaces; the last ends in "…" when more was left. Kept: the
    /// console asks for the same few lines several times a second.
    public static IReadOnlyList<string> Wrap(Font font, string text, int size, float width, int maxLines)
    {
        var key = (font, text, size, (int)width, maxLines);
        if (_wraps.TryGetValue(key, out var lines)) return lines;
        if (_wraps.Count > 600) _wraps.Clear();
        lines = new List<string>();
        string rest = text;
        while (rest.Length > 0 && lines.Count < maxLines)
        {
            if (lines.Count == maxLines - 1 || Width(font, rest, size) <= width) { lines.Add(Fit(font, rest, size, width)); break; }
            int cut = 0;
            for (int sp = rest.IndexOf(' '); sp > 0 && Width(font, rest[..sp], size) <= width; sp = rest.IndexOf(' ', sp + 1)) cut = sp;
            if (cut == 0) { lines.Add(Fit(font, rest, size, width)); break; }   // one word wider than the line
            lines.Add(rest[..cut]);
            rest = rest[(cut + 1)..];
        }
        return _wraps[key] = lines;
    }

    /// Words for a hover, broken into lines of about 80 letters: Godot's own hover runs a sentence right across the screen.
    public static string Tip(string text)
    {
        if (text.Length <= 90) return text;
        var sb = new System.Text.StringBuilder(text.Length + 8);
        int line = 0;
        foreach (var word in text.Split(' '))
        {
            if (line > 0 && line + word.Length > 80) { sb.Append('\n'); line = 0; }
            else if (line > 0) { sb.Append(' '); line++; }
            sb.Append(word);
            int nl = word.LastIndexOf('\n');
            line = nl >= 0 ? word.Length - nl - 1 : line + word.Length;
        }
        return sb.ToString();
    }

    /// A key's face, the same on every card, group button and list line: a dark plate with a lit top edge and a shadow under it; teal when on.
    public static void Key(CanvasItem ci, Rect2 r, bool on, bool hover, bool dim = false)
    {
        ci.DrawRect(r, new Color(0.02f, 0.025f, 0.03f));
        var top = new Rect2(r.Position + new Vector2(1, on ? 2 : 1), r.Size - new Vector2(2, on ? 3 : 4));
        var face = on ? new Color(0.10f, 0.24f, 0.26f) : hover ? new Color(0.22f, 0.245f, 0.27f) : dim ? new Color(0.095f, 0.105f, 0.12f) : new Color(0.145f, 0.16f, 0.18f);
        ci.DrawRect(top, face);
        ci.DrawLine(top.Position, new Vector2(top.End.X, top.Position.Y), new Color(1, 1, 1, on ? 0.05f : dim ? 0.07f : 0.16f), 1f);
        ci.DrawRect(new Rect2(top.Position.X, top.End.Y - 1, top.Size.X, 1), new Color(0, 0, 0, 0.35f));
    }

    /// A small padlock, drawn (an emoji comes out in the system's own colours).
    static readonly StyleBoxFlat _pill = new() { AntiAliasing = true };

    /// <summary>A capsule: fully round ends, a rim if one is given.</summary>
    public static void Pill(CanvasItem ci, Rect2 r, Color face, Color? rim)
    {
        _pill.BgColor = face;
        _pill.SetCornerRadiusAll((int)(r.Size.Y / 2));
        _pill.SetBorderWidthAll(rim == null ? 0 : 1);
        _pill.BorderColor = rim ?? Colors.Transparent;
        ci.DrawStyleBox(_pill, r);
    }

    /// <summary>A painted tag that has been out on Mars: a few chips in the enamel along its edges and red dust settled at the bottom.
    /// The same tag always wears the same marks.</summary>
    public static void Weather(CanvasItem ci, Rect2 r, int seed, float strength)
    {
        float inset = r.Size.Y / 2, run = Math.Max(1, r.Size.X - 2 * inset);
        var dust = new Color(0.62f, 0.30f, 0.16f);
        uint h = (uint)(seed + 1) * 2654435761u;
        float Next() { h = h * 1103515245u + 12345u; return (h >> 16 & 1023) / 1023f; }
        // dust in little heaps along the bottom, thicker here and there, never a straight line
        for (float x = r.Position.X + inset * 0.6f; x < r.End.X - inset * 0.6f; x += 3)
        {
            float tall = 1 + Next() * Next() * 4;
            ci.DrawRect(new Rect2(x, r.End.Y - 1 - tall, 3, tall), dust with { A = (0.16f + 0.2f * Next()) * strength });
        }
        // specks of it higher up, and chips where the enamel has gone down to the metal
        for (int i = 0; i < 7; i++)
            ci.DrawRect(new Rect2(r.Position.X + inset + Next() * run, r.Position.Y + 4 + Next() * (r.Size.Y - 9), 1, 1), dust with { A = 0.55f * strength });
        for (int i = 0; i < 3; i++)
            ci.DrawRect(new Rect2(r.Position.X + inset + Next() * run, r.Position.Y + 1, 2 + Next() * 3, 1 + Next()), new Color(0.55f, 0.55f, 0.57f, 0.55f * strength));
    }

    public static void Tick(CanvasItem ci, Vector2 c)
    {
        ci.DrawCircle(c, 7f, new Color(0.02f, 0.03f, 0.03f, 0.85f));
        ci.DrawPolyline(new[] { c + new Vector2(-3.6f, 0.2f), c + new Vector2(-1f, 2.9f), c + new Vector2(3.9f, -2.9f) }, Green, 1.9f, true);
    }

    public static void Padlock(CanvasItem ci, Vector2 c, Color ink)
    {
        ci.DrawArc(c + new Vector2(0, -1), 2.6f, Mathf.Pi, Mathf.Tau, 8, ink, 1.4f);
        ci.DrawRect(new Rect2(c.X - 4, c.Y - 1, 8, 6), ink);
    }

    /// A theme for the console's own buttons and labels: the console's type, flat dark keys with a light rim.
    public static Theme ConsoleTheme(int fontSize)
    {
        var t = new Theme { DefaultFont = Face, DefaultFontSize = fontSize };
        t.SetColor("font_color", "Label", Ink);
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" })
            t.SetStylebox(state, "Button", KeyBox(state));
        t.SetColor("font_color", "Button", Ink);
        t.SetColor("font_hover_color", "Button", Colors.White);
        t.SetColor("font_pressed_color", "Button", Teal);
        t.SetColor("font_hover_pressed_color", "Button", Teal);
        t.SetColor("font_disabled_color", "Button", InkFaint);
        t.SetColor("font_focus_color", "Button", Ink);
        var tip = new StyleBoxFlat { BgColor = new Color(0.07f, 0.08f, 0.10f, 0.97f), ContentMarginLeft = 8, ContentMarginRight = 8, ContentMarginTop = 5, ContentMarginBottom = 5 };
        tip.SetBorderWidthAll(1);
        tip.BorderColor = GlassEdge;
        t.SetStylebox("panel", "TooltipPanel", tip);
        return t;
    }

    public static StyleBoxFlat KeyBox(string state)
    {
        var b = new StyleBoxFlat
        {
            BgColor = state switch
            {
                "hover" or "hover_pressed" => new Color(0.20f, 0.23f, 0.27f),
                "pressed" => new Color(0.10f, 0.22f, 0.24f),
                "disabled" => new Color(0.11f, 0.12f, 0.13f),
                "focus" => new Color(0, 0, 0, 0),
                _ => new Color(0.14f, 0.16f, 0.19f),
            },
            ContentMarginLeft = 7, ContentMarginRight = 7, ContentMarginTop = 2, ContentMarginBottom = 2,
            DrawCenter = state != "focus",
        };
        b.SetBorderWidthAll(1);
        b.BorderColor = state is "pressed" or "hover_pressed" ? Teal with { A = 0.8f } : new Color(1, 1, 1, state == "focus" ? 0 : 0.18f);
        b.BorderWidthBottom = state == "focus" ? 0 : 2;
        if (state is not ("pressed" or "focus")) b.BorderColor = b.BorderColor;
        b.SetCornerRadiusAll(3);
        return b;
    }
}

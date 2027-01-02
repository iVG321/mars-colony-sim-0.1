namespace MarsColony.View;

/// <summary>
/// Worn gunmetal for the console: brushed, scratched, pitted and a little rusty. It is made in sheets that follow one another without end, every
/// sheet from its own place along the metal, so a strip can be as wide as it likes: nothing is stretched and nothing comes back. A sheet is made
/// once, the first time something reaches that far. Everything here is drawn when a panel is laid out, never per frame.
/// </summary>
public static class WornMetal
{
    const int SheetW = 512, SheetH = 96;
    static readonly Dictionary<int, ImageTexture> _sheets = new(), _clean = new();
    static ImageTexture? _dust;

    static float Hash(int x, int y, int seed)
    {
        uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)seed * 2246822519u;
        h = (h ^ (h >> 13)) * 1274126177u;
        return ((h ^ (h >> 16)) & 0xffffff) / 16777215f;
    }

    /// <summary>A number from 0 to 1 that belongs to a place: the same metal always wears the same marks.</summary>
    public static float At(int place, int seed) => Hash(place, 17, seed);

    static float Noise(float x, float y, int seed)
    {
        int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
        float fx = x - ix, fy = y - iy;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
        return Mathf.Lerp(Mathf.Lerp(Hash(ix, iy, seed), Hash(ix + 1, iy, seed), fx), Mathf.Lerp(Hash(ix, iy + 1, seed), Hash(ix + 1, iy + 1, seed), fx), fy);
    }

    /// <summary>What blew on and stayed: thick and thin in patches, white where it lies, so the caller gives it its colour. One sheet: nobody sees it come back.</summary>
    static ImageTexture DustSheet()
    {
        if (_dust != null) return _dust;
        var px = new byte[SheetW * SheetH * 4];
        for (int y = 0; y < SheetH; y++)
            for (int x = 0; x < SheetW; x++)
            {
                float v = 0.55f * Noise(x / 34f, y / 13f, 61) + 0.30f * Noise(x / 7f, y / 5f, 62) + 0.15f * Hash(x, y, 63);
                int i = (y * SheetW + x) * 4;
                byte light = (byte)(205 + 50 * Hash(x, y, 64));
                (px[i], px[i + 1], px[i + 2], px[i + 3]) = (light, light, light, (byte)(255 * Mathf.SmoothStep(0.22f, 0.72f, v)));
            }
        return _dust = ImageTexture.CreateFromImage(Image.CreateFromData(SheetW, SheetH, false, Image.Format.Rgba8, px));
    }

    /// <summary>The same steel before anything happened to it: brushed, a hair of a scratch here and there, no rust.</summary>
    static ImageTexture CleanSheet(int k)
    {
        if (_clean.TryGetValue(k, out var made)) return made;
        var px = new byte[SheetW * SheetH * 3];
        for (int y = 0; y < SheetH; y++)
            for (int x = 0; x < SheetW; x++)
            {
                float gx = k * SheetW + x;
                float s = Mathf.Clamp(0.74f + 0.15f * (Noise(gx / 46, y * 0.9f, 1) - 0.5f) + 0.13f * (Noise(gx / 90, y / 21f, 2) - 0.5f) + 0.05f * (Hash(k * SheetW + x, y, 3) - 0.5f), 0, 1);
                int i = (y * SheetW + x) * 3;
                (px[i], px[i + 1], px[i + 2]) = ((byte)(s * 255), (byte)(s * 0.985f * 255), (byte)(s * 0.965f * 255));
            }
        return _clean[k] = ImageTexture.CreateFromImage(Image.CreateFromData(SheetW, SheetH, false, Image.Format.Rgb8, px));
    }

    static ImageTexture Sheet(int k)
    {
        if (_sheets.TryGetValue(k, out var made)) return made;
        var v = new float[SheetW * SheetH];
        var px = new byte[SheetW * SheetH * 3];
        for (int y = 0; y < SheetH; y++)
            for (int x = 0; x < SheetW; x++)
            {
                float gx = k * SheetW + x;
                float s = 0.70f + 0.26f * (Noise(gx / 46, y * 0.9f, 1) - 0.5f) + 0.34f * (Noise(gx / 90, y / 21f, 2) - 0.5f) + 0.10f * (Hash(k * SheetW + x, y, 3) - 0.5f);
                float pit = Noise(gx / 2.3f, y / 2.1f, 4);
                if (pit > 0.86f) s -= (pit - 0.86f) * 2.4f;
                v[y * SheetW + x] = s;
            }
        // scratches run to the right, so only this sheet's own and the one before it reach here
        for (int from = k - 1; from <= k; from++)
            for (int i = 0; i < 46; i++)
            {
                float x0 = (from - k) * SheetW + At(from * 100 + i, 5) * SheetW, y0 = At(from * 100 + i, 6) * SheetH, slope = (At(from * 100 + i, 7) - 0.5f) * 0.7f;
                float shade = At(from * 100 + i, 8) < 0.6f ? 0.30f : -0.24f;
                int len = 5 + (int)(At(from * 100 + i, 9) * At(from * 100 + i, 10) * 70);
                for (int s = 0; s < len; s++)
                {
                    int x = (int)x0 + s, y = (int)(y0 + s * slope);
                    if (x < 0 || x >= SheetW || y < 0 || y >= SheetH) continue;
                    v[y * SheetW + x] += shade * Mathf.Sin(Mathf.Pi * (s + 0.5f) / len);
                }
            }
        var rusty = new Vector3(0.62f, 0.36f, 0.21f);
        for (int y = 0; y < SheetH; y++)
            for (int x = 0; x < SheetW; x++)
            {
                float gx = k * SheetW + x, s = Mathf.Clamp(v[y * SheetW + x], 0.12f, 1);
                float rust = Mathf.SmoothStep(0.60f, 0.86f, 0.72f * Noise(gx / 64, y / 19f, 11) + 0.28f * Noise(gx / 5, y / 4f, 12)) * 0.75f;
                var c = new Vector3(s, s * 0.965f, s * 0.925f).Lerp(rusty * (0.55f + 0.6f * s), rust);
                int i = (y * SheetW + x) * 3;
                px[i] = (byte)(c.X * 255); px[i + 1] = (byte)(c.Y * 255); px[i + 2] = (byte)(c.Z * 255);
            }
        return _sheets[k] = ImageTexture.CreateFromImage(Image.CreateFromData(SheetW, SheetH, false, Image.Format.Rgb8, px));
    }

    /// <summary>The metal inside an outline, tinted, lighter at its top than at its bottom. <paramref name="cutAt"/>: from where on the endless
    /// metal it is cut, so two strips above each other do not wear the same marks.</summary>
    public static void Fill(CanvasItem ci, Vector2[] pts, Color tint, Vector2 cutAt = default, bool clean = false, bool dust = false)
    {
        float left = pts.Min(p => p.X), right = pts.Max(p => p.X), top = pts.Min(p => p.Y), span = Mathf.Max(1, pts.Max(p => p.Y) - top);
        for (int k = Mathf.FloorToInt((left + cutAt.X) / SheetW); k * SheetW - cutAt.X < right; k++)
        {
            var piece = MetalPaint.Clip(pts, new Rect2(k * SheetW - cutAt.X, top - 1, SheetW, span + 2));
            if (piece.Length < 3) continue;
            var uv = new Vector2[piece.Length];
            var ink = new Color[piece.Length];
            for (int i = 0; i < piece.Length; i++)
            {
                uv[i] = new Vector2((piece[i].X + cutAt.X) / SheetW - k, (piece[i].Y + cutAt.Y) / SheetH);
                float down = (piece[i].Y - top) / span;
                ink[i] = tint.Lightened(0.09f * (1 - down)).Darkened(0.20f * down);
            }
            ci.DrawPolygon(piece, ink, uv, dust ? DustSheet() : clean ? CleanSheet(k) : Sheet(k));
        }
    }

    /// <summary>Dust along the inside of an outline: thick at the edge, gone <paramref name="wide"/> further in, <paramref name="foot"/> at its foot, where it gathers. The caller's item mirrors its textures.</summary>
    public static void Rim(CanvasItem ci, Vector2[] pts, Color tint, float thick, float wide, float foot, Vector2 cutAt)
    {
        float left = pts.Min(p => p.X), right = pts.Max(p => p.X), top = pts.Min(p => p.Y), low = pts.Max(p => p.Y);
        // the same outline, moved in on each side
        Vector2 In(Vector2 p) => new(Mathf.Lerp(left + wide, right - wide, (p.X - left) / (right - left)), Mathf.Lerp(top + wide, low - foot, (p.Y - top) / (low - top)));
        Vector2 Uv(Vector2 p) => new((p.X + cutAt.X) / SheetW, (p.Y + cutAt.Y) / SheetH);
        for (int i = 0; i < pts.Length; i++)
        {
            Vector2 a = pts[i], b = pts[(i + 1) % pts.Length], c = In(b), d = In(a);
            if (a.DistanceTo(b) < 0.5f) continue;
            Color on = tint with { A = thick }, gone = tint with { A = 0 };
            ci.DrawPolygon(new[] { a, b, c, d }, new[] { on, on, gone, gone }, new[] { Uv(a), Uv(b), Uv(c), Uv(d) }, DustSheet());
        }
    }

    /// <summary>A plate of it: worn bright along its upper edges, in shadow along its lower ones.</summary>
    public static void Plate(CanvasItem ci, Vector2[] pts, Color tint, Vector2 cutAt = default, float shine = 1, float worn = 1)
    {
        if (worn < 1) Fill(ci, pts, tint, cutAt, clean: true);
        if (worn > 0) Fill(ci, pts, tint with { A = worn }, cutAt);
        var centre = Vector2.Zero;
        foreach (var p in pts) centre += p;
        centre /= pts.Length;
        for (int i = 0; i < pts.Length; i++)
        {
            Vector2 a = pts[i], b = pts[(i + 1) % pts.Length], dir = (b - a).Normalized(), normal = new(dir.Y, -dir.X);
            if (normal.Dot((a + b) / 2 - centre) < 0) normal = -normal;
            float face = -normal.Y * 0.85f - normal.X * 0.4f;
            var inset = -normal * 0.5f;
            if (face > 0.1f) Edge(ci, a + inset, b + inset, face * shine, cutAt);
            else ci.DrawLine(a + inset, b + inset, new Color(0, 0, 0, 0.5f * Mathf.Clamp(-face + 0.3f, 0, 1)), 1);
        }
    }

    /// <summary>An edge rubbed bright: here more, there hardly, as edges wear.</summary>
    public static void Edge(CanvasItem ci, Vector2 a, Vector2 b, float strength, Vector2 cutAt = default)
    {
        float len = a.DistanceTo(b);
        var dir = (b - a) / Mathf.Max(0.01f, len);
        for (float at = 0; at < len;)
        {
            var p = a + dir * at;
            int place = (int)(p.X + cutAt.X) * 3 + (int)(p.Y + cutAt.Y) * 1013;
            float run = Mathf.Min(len - at, 3 + At(place, 21) * 15), rub = At(place, 22);
            ci.DrawLine(p, p + dir * run, new Color(1, 0.96f, 0.90f, (0.14f + 0.62f * rub * rub) * strength), 1);
            at += run;
        }
    }

    /// <summary>A small screw head, sunk level.</summary>
    public static void Screw(CanvasItem ci, Vector2 c, float r = 1.7f)
    {
        ci.DrawCircle(c, r + 0.8f, new Color(0, 0, 0, 0.7f), true, -1, true);
        ci.DrawCircle(c, r, new Color(0.46f, 0.44f, 0.42f), true, -1, true);
        ci.DrawLine(c - new Vector2(r * 0.7f, r * 0.7f), c + new Vector2(r * 0.7f, r * 0.7f), new Color(0.05f, 0.05f, 0.05f, 0.9f), 0.9f, true);
    }
}

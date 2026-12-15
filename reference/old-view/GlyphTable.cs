using MarsColony.Core.Drama;

namespace MarsColony.Game.View;

/// The six pictograms of the in-game glyph set.
public enum Pictogram { O2Tank, Padlock, Battery, DustCloud, Wrench, Thermometer }

/// The severity frames: the shape carries the severity, the colour backs it up.
public enum GlyphFrame { RoundedSquare, Triangle, Hexagon }

/// Where a glyph is shown: floating over a unit in the world, or on the dark UI.
public enum GlyphPlace { World, Hud }

/// One glyph: its frame, its size in screen pixels, how the pictogram sits in the frame, and whether it pulses.
public sealed record GlyphSpec(Pictogram? Picture, Severity Severity, GlyphFrame Frame, int SizePx, float PictureScale, float PictureCentreY, bool Pulses);

/// The glyph set, free of the engine so the tests can compile it (sim-core.tests, Category <c>Glyphs</c>).
public static class GlyphTable
{
    public const int SmallPx = 24, LargePx = 48;
    public const float Units = 24f;

    private const float Centre = 12f, FrameStroke = 1f, CutStroke = 1.5f, LineStroke = 2f, WrenchStroke = 3.2f;
    private const float PulsePeriodS = 1.6f, PulseLowAlpha = 0.72f, PulseHighScale = 1.12f;

    public static readonly (float R, float G, float B) Ink = Rgb(0x14, 0x11, 0x0d);

    public static readonly IReadOnlyList<Pictogram> Pictograms = Enum.GetValues<Pictogram>();
    public static readonly IReadOnlyList<Severity> Severities = Enum.GetValues<Severity>();

    private static readonly (float X, float Y)[] TriangleCorners = [(12f, 2.5f), (22.2f, 20.5f), (1.8f, 20.5f)];
    private static readonly (float X, float Y)[] HexagonCorners = [(12f, 1.5f), (21.5f, 6.75f), (21.5f, 17.25f), (12f, 22.5f), (2.5f, 17.25f), (2.5f, 6.75f)];

    public static GlyphSpec Spec(Pictogram? picture, Severity severity, GlyphPlace place)
    {
        int size = place == GlyphPlace.World ? LargePx : SmallPx;
        return severity switch
        {
            Severity.Critical => new(picture, severity, GlyphFrame.Hexagon, size, 1f, Centre, true),
            Severity.Warning => new(picture, severity, GlyphFrame.Triangle, size, 1f, Centre, false),
            _ => new(picture, severity, GlyphFrame.RoundedSquare, size, 1f, Centre, false),
        };
    }

    public static Pictogram? PictureFor(string? kind, string? subject = null)
    {
        if (kind is null) return null;
        int colon = kind.IndexOf(':');
        if (colon >= 0 && kind[..colon] is "warning" or "danger") kind = kind[(colon + 1)..];
        if (kind == "harm" && subject is { } s) kind = s[(s.IndexOf('/') + 1)..];   // a harm's subject names it: "crew 2/cold"
        return kind switch
        {
            "o2" or "o2_fire" or "o2_reserve_empty" or "eva_o2_empty" or "co2" or "pressure" or "air.inspired_o2" or "air.o2_fraction" or "air.co2_avg" or "air.p_total" or "buffer_burn" or "smoke"
                or "low O₂" or "high CO₂" => Pictogram.O2Tank,
            "battery_low" or "battery_empty" or "power_short" or "power_shed" or "shed" or "solar_low" or "battery.fraction" => Pictogram.Battery,
            "storm" or "dusty_panels" => Pictogram.DustCloud,
            "device_failed" or "kilopower_down" or "kilopower_wall_trip" or "h2_trip" or "tank_venting" or "leak_critical" => Pictogram.Wrench,
            "temperature" or "air.t_in" or "cold" or "heat" => Pictogram.Thermometer,
            _ => null,
        };
    }

    public static (float Alpha, float Scale) Pulse(GlyphSpec spec, double timeS, bool reducedMotion)
    {
        if (!spec.Pulses || reducedMotion) return (1f, 1f);
        float wave = 0.5f - 0.5f * MathF.Cos(2 * MathF.PI * (float)(timeS / PulsePeriodS));   // 0 at the start of a period, 1 halfway
        return (1f + (PulseLowAlpha - 1f) * wave, 1f + (PulseHighScale - 1f) * wave);
    }

    // ---- the frames: signed distances in the 24-unit square; negative is inside ------------------------------------------------------------------------

    public static float FrameDistance(GlyphFrame frame, float x, float y) => frame switch
    {
        GlyphFrame.Hexagon => Polygon(HexagonCorners, x, y),
        GlyphFrame.Triangle => Polygon(TriangleCorners, x, y),
        _ => RoundRect(x, y, 2f, 2f, 20f, 20f, 4f),
    };

    internal static float Polygon((float X, float Y)[] v, float x, float y)
    {
        float best = float.MaxValue;
        bool inside = false;
        for (int i = 0, j = v.Length - 1; i < v.Length; j = i++)
        {
            float ex = v[j].X - v[i].X, ey = v[j].Y - v[i].Y, wx = x - v[i].X, wy = y - v[i].Y;
            float t = Math.Clamp((wx * ex + wy * ey) / (ex * ex + ey * ey), 0f, 1f);
            float dx = wx - ex * t, dy = wy - ey * t;
            best = MathF.Min(best, dx * dx + dy * dy);
            if ((v[i].Y > y) != (v[j].Y > y) && x < ex * wy / ey + v[i].X) inside = !inside;
        }
        return (inside ? -1 : 1) * MathF.Sqrt(best);
    }

    internal static float RoundRect(float x, float y, float left, float top, float w, float h, float r)
    {
        float qx = MathF.Abs(x - (left + w / 2)) - w / 2 + r, qy = MathF.Abs(y - (top + h / 2)) - h / 2 + r;
        float ox = MathF.Max(qx, 0), oy = MathF.Max(qy, 0);
        return MathF.Sqrt(ox * ox + oy * oy) + MathF.Min(MathF.Max(qx, qy), 0) - r;
    }

    internal static float Circle(float x, float y, float cx, float cy, float r) => Length(x - cx, y - cy) - r;

    private static float Length(float dx, float dy) => MathF.Sqrt(dx * dx + dy * dy);

    internal static float Segment(float x, float y, float ax, float ay, float bx, float by)
    {
        float ex = bx - ax, ey = by - ay;
        float t = Math.Clamp(((x - ax) * ex + (y - ay) * ey) / (ex * ex + ey * ey), 0f, 1f);
        return Length(x - ax - ex * t, y - ay - ey * t);
    }

    // ---- the pictures, in the mock-up's symbols ------------------------------------------------------------------------------------------------------------

    private enum Layer { None, Ink, Cut }

    private static Layer PictureLayer(Pictogram p, float x, float y)
    {
        switch (p)
        {
            case Pictogram.O2Tank:
                if (y >= 11f - CutStroke / 2 && y <= 11f + CutStroke / 2 && x >= 8.5f && x <= 15.5f) return Layer.Cut;
                return RoundRect(x, y, 8.5f, 6f, 7f, 12f, 2.5f) <= 0 || RoundRect(x, y, 10.5f, 3.5f, 3f, 2.5f, 0f) <= 0 ? Layer.Ink : Layer.None;
            case Pictogram.Padlock:
                if (Circle(x, y, 12f, 14.5f, 1.1f) <= 0) return Layer.Cut;
                if (RoundRect(x, y, 7f, 11f, 10f, 8f, 1.5f) <= 0) return Layer.Ink;
                float shackle = y <= 8.5f ? MathF.Abs(Length(x - 12f, y - 8.5f) - 3f) : MathF.Min(MathF.Abs(x - 9f), MathF.Abs(x - 15f));
                return shackle <= LineStroke / 2 && y <= 11f ? Layer.Ink : Layer.None;
            case Pictogram.Battery:
                return MathF.Abs(RoundRect(x, y, 4.5f, 7.5f, 14f, 9f, 1.5f)) <= LineStroke / 2 || RoundRect(x, y, 18.5f, 10f, 2f, 4f, 0f) <= 0 || RoundRect(x, y, 6.8f, 9.8f, 3.2f, 5.4f, 0f) <= 0 ? Layer.Ink : Layer.None;
            case Pictogram.DustCloud:
                return Circle(x, y, 8.5f, 13f, 3.5f) <= 0 || Circle(x, y, 13.5f, 10f, 4.2f) <= 0 || Circle(x, y, 15.5f, 15f, 3.2f) <= 0 || RoundRect(x, y, 4f, 17f, 16f, 2f, 1f) <= 0 ? Layer.Ink : Layer.None;
            case Pictogram.Wrench:
                if (Segment(x, y, 8.5f, 17.5f, 13.5f, 12.5f) <= WrenchStroke / 2) return Layer.Ink;
                return WrenchHead(x, y) ? Layer.Ink : Layer.None;
            default:
                return MathF.Abs(RoundRect(x, y, 10f, 4f, 4f, 11f, 2f)) <= LineStroke / 2 || Circle(x, y, 12f, 17.5f, 3f) <= 0 || RoundRect(x, y, 11f, 9f, 2f, 7.5f, 0f) <= 0 ? Layer.Ink : Layer.None;
        }
    }

    private static bool WrenchHead(float x, float y)
    {
        const float r = 3.4f, dash = 16f, startDeg = 23f;
        if (MathF.Abs(Length(x - 14.5f, y - 7.5f) - r) > WrenchStroke / 2) return false;
        float deg = MathF.Atan2(y - 7.5f, x - 14.5f) * 180f / MathF.PI - startDeg;
        deg = (deg % 360f + 360f) % 360f;
        return deg <= dash / (2 * MathF.PI * r) * 360f;
    }


    private static Layer PictureLayerFor(GlyphSpec spec, Pictogram p, float x, float y)
    {
        if (spec.Frame == GlyphFrame.Triangle) return WarningLayer(p, x, y);
        return PictureLayer(p, (x - Centre) / spec.PictureScale + Centre, (y - spec.PictureCentreY) / spec.PictureScale + Centre);
    }

    private static Layer WarningLayer(Pictogram p, float x, float y)
    {
        switch (p)
        {
            case Pictogram.O2Tank:
                if (Math.Abs(y - 14.45f) <= 0.45f && x >= 9f && x <= 15f) return Layer.Cut;
                return RoundRect(x, y, 8.5f, 10.5f, 7f, 9f, 2f) <= 0 || RoundRect(x, y, 10.5f, 7.5f, 3f, 3.5f, 0.5f) <= 0 ? Layer.Ink : Layer.None;
            case Pictogram.Padlock:
                if (Circle(x, y, 12f, 15.2f, 1f) <= 0) return Layer.Cut;
                if (RoundRect(x, y, 8f, 12f, 8f, 7.2f, 1.2f) <= 0) return Layer.Ink;
                return y <= 11.2f && MathF.Abs(Length(x - 12f, y - 11.2f) - 2.6f) <= 0.8f ? Layer.Ink : Layer.None;
            case Pictogram.Battery:
                return RoundRect(x, y, 7f, 12.5f, 9f, 6f, 1.2f) <= 0 || RoundRect(x, y, 16f, 14f, 1f, 3f, 0f) <= 0 ? Layer.Ink : Layer.None;
            case Pictogram.DustCloud:
                return Circle(x, y, 9.5f, 16.5f, 2.6f) <= 0 || Circle(x, y, 12.8f, 13.8f, 3.2f) <= 0 || Circle(x, y, 15.6f, 16.5f, 2.5f) <= 0
                    || RoundRect(x, y, 7.5f, 17.6f, 9f, 1.8f, 0.9f) <= 0 ? Layer.Ink : Layer.None;
            case Pictogram.Wrench:
                if (Segment(x, y, 7.5f, 18.5f, 13f, 13f) <= 1.8f) return Layer.Ink;
                return Length(x - 13.8f, y - 10.2f) <= 2.6f && Length(x - 15.2f, y - 8.8f) > 1f ? Layer.Ink : Layer.None;
            default:   // the thermometer
                return RoundRect(x, y, 11f, 5.8f, 2f, 9.5f, 1f) <= 0 || Circle(x, y, 12f, 16.2f, 3.6f) <= 0 ? Layer.Ink : Layer.None;
        }
    }

    // ---- the look -----------------------------------------------------------------------------------------------------------------------------------------

    public static (float R, float G, float B) FillColour(Severity s) => s switch
    {
        Severity.Critical => Rgb(0xe5, 0x48, 0x3a),
        Severity.Warning => Rgb(0xf2, 0xa5, 0x26),
        _ => Rgb(0xf2, 0xef, 0xe8),
    };

    private static (float, float, float) Rgb(int r, int g, int b) => (r / 255f, g / 255f, b / 255f);

    public static byte[] Rgba(GlyphSpec spec, int px)
    {
        const int samples = 4;
        var bytes = new byte[px * px * 4];
        var fill = FillColour(spec.Severity);
        for (int py = 0; py < px; py++)
            for (int qx = 0; qx < px; qx++)
            {
                float r = 0, g = 0, b = 0, a = 0;
                for (int sy = 0; sy < samples; sy++)
                    for (int sx = 0; sx < samples; sx++)
                    {
                        float x = (qx + (sx + 0.5f) / samples) / px * Units, y = (py + (sy + 0.5f) / samples) / px * Units;
                        if (!Sample(spec, fill, x, y, out var c)) continue;
                        r += c.R; g += c.G; b += c.B; a += 1;
                    }
                int at = (py * px + qx) * 4;
                if (a > 0) (bytes[at], bytes[at + 1], bytes[at + 2]) = (ToByte(r / a), ToByte(g / a), ToByte(b / a));
                bytes[at + 3] = ToByte(a / (samples * samples));
            }
        return bytes;
    }

    private static bool Sample(GlyphSpec spec, (float R, float G, float B) fill, float x, float y, out (float R, float G, float B) colour)
    {
        colour = default;
        float d = FrameDistance(spec.Frame, x, y);
        bool onFrame = d <= FrameStroke / 2;
        var layer = spec.Picture is { } p ? PictureLayerFor(spec, p, x, y) : Layer.None;
        if (!onFrame && layer == Layer.None) return false;
        colour = layer == Layer.Ink ? Ink : layer == Layer.Cut ? fill : d >= -FrameStroke / 2 ? Ink : fill;
        return true;
    }

    private static byte ToByte(float v) => (byte)Math.Clamp((int)MathF.Round(v * 255), 0, 255);
}

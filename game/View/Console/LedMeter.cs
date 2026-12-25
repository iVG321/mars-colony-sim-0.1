using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>
/// The console's one meter: a ladder of small lights in a sunk slot, like the level meter of an old mixer. The whole of it is green, amber or red by its level
/// (data/console.json "led"); progress and plain amounts stay one calm colour. Lying down beside a number, or standing up. Two ways to use it: as a control of its own
/// (this class, for a panel made of nodes), or painted by whoever draws its own rows, with a <see cref="LedMemory"/> so a value on the edge of a light never flickers.
/// </summary>
public sealed partial class LedMeter : Control
{
    readonly LedMemory _memory = new();
    LedMemory.Shown _now = new(-1, Led.Hue.Calm);
    public bool Standing { get; init; }

    public LedMeter() { MouseFilter = MouseFilterEnum.Ignore; Resized += QueueRedraw; }

    double _share; Meter _run; Tone _tone;

    /// <summary>What it shows. It is drawn again only when a light or the colour changes.</summary>
    public void Set(double share, Meter run = Meter.Progress, Tone tone = Tone.Calm)
    {
        (_share, _run, _tone) = (share, run, tone);
        var now = _memory.Read("", share, run, tone, Lights);
        if (now == _now) return;
        _now = now;
        QueueRedraw();
    }

    int Lights => Standing ? Led.LightsUp(Size.Y) : Led.LightsAlong(Size.X);

    public override void _Draw()
    {
        _now = _memory.Read("", _share, _run, _tone, Lights);
        var r = new Rect2(Vector2.Zero, Size);
        if (Standing) Led.Up(this, r, _now); else Led.Along(this, r, _now);
    }
}

/// <summary>What each of a panel's meters showed last: a value has to go a little past the edge before a light goes on or off or the colour turns.</summary>
public sealed class LedMemory
{
    public readonly record struct Shown(int Lit, Led.Hue Hue);
    readonly Dictionary<string, (Shown Now, int Lights)> _was = new(StringComparer.Ordinal);

    public void Clear() => _was.Clear();

    public Shown Read(string key, double share, Meter run, Tone tone, int lights)
    {
        share = Math.Clamp(double.IsNaN(share) ? 0 : share, 0, 1);
        bool had = _was.TryGetValue(key, out var was);
        double at = share * lights;
        int lit = share <= 0.0005 ? 0 : Math.Clamp((int)Math.Round(at), 1, lights);
        if (had && was.Lights == lights && lit != was.Now.Lit && Math.Abs(at - was.Now.Lit) < 0.5 + Led.Slack && share > 0.0005) lit = was.Now.Lit;
        var hue = Led.HueOf(share, run, tone, had ? was.Now.Hue : null);
        if (_was.Count > 400) _was.Clear();
        var now = new Shown(lit, hue);
        _was[key] = (now, lights);
        return now;
    }
}

/// <summary>The meter's paint and its rules.</summary>
public static class Led
{
    public enum Hue { Calm, Good, Low, Bad }

    /// <summary>How far past the middle between two lights a value goes before one changes, in lights.</summary>
    public const double Slack = 0.25;

    /// <summary>The colour of the whole ladder. A row Advice already warns about is never green.</summary>
    public static Hue HueOf(double share, Meter run, Tone tone, Hue? was)
    {
        var by = Hue.Calm;
        if (run != Meter.Progress)
        {
            var (low, bad, slack) = run == Meter.Level ? ConsoleLook.LedLevel : ConsoleLook.LedLoad;
            // the line lies a little further on the side it would leave: no flicker on it
            double v = run == Meter.Level ? share : -share, lowAt = run == Meter.Level ? low : -low, badAt = run == Meter.Level ? bad : -bad;
            by = v < badAt + (was == Hue.Bad ? slack : 0) ? Hue.Bad : v < lowAt + (was is Hue.Low or Hue.Bad ? slack : 0) ? Hue.Low : Hue.Good;
        }
        return tone == Tone.Critical ? Hue.Bad : tone == Tone.Warning && by != Hue.Bad ? Hue.Low : by;
    }

    public static Color Ink(Hue h) => ConsoleLook.LedInks[(int)h];

    /// <summary>What stands beside the meter is printed in its colour once it is not well.</summary>
    public static Color? WordInk(Hue h) => h == Hue.Low ? MetalPaint.Amber : h == Hue.Bad ? MetalPaint.Red : null;

    const float Pitch = 6.8f, PitchUp = 5.6f, Rim = 3;
    public static int LightsAlong(float wide) => Math.Max(3, (int)((wide - 2 * Rim) / Pitch));
    public static int LightsUp(float high) => Math.Max(3, (int)((high - 2 * Rim) / PitchUp));

    static StyleBoxTexture? _glow;
    static readonly Vector2[] _quad = new Vector2[4];
    static readonly Color[] _ink = new Color[4];

    static void Slot(CanvasItem ci, Rect2 r)
    {
        ci.DrawRect(r, new Color(0.012f, 0.016f, 0.020f));
        ci.DrawRect(r.Grow(-0.5f), new Color(1, 1, 1, 0.075f), false, 1);
        ci.DrawRect(new Rect2(r.Position + new Vector2(1, 1), new Vector2(r.Size.X - 2, 1)), new Color(0, 0, 0, 0.6f));
    }

    static void Light(CanvasItem ci, Rect2 r, float lean, Color ink, bool on)
    {
        var (a, b) = (r.Position, r.End);
        (_quad[0], _quad[1], _quad[2], _quad[3]) = (new Vector2(a.X + lean, a.Y), new Vector2(b.X + lean, a.Y), b, new Vector2(a.X, b.Y));
        var (top, low) = on ? (ink.Lerp(Colors.White, 0.45f), ink) : (ink with { A = 0.15f }, ink with { A = 0.12f });
        (_ink[0], _ink[1], _ink[2], _ink[3]) = (top, top, low, low);
        ci.DrawPolygon(_quad, _ink);
    }

    /// <summary>The soft light round what is lit.</summary>
    static void Glow(CanvasItem ci, Rect2 lit, Color ink, float reach)
    {
        _glow ??= RubberPaint.Soft();
        _glow.ModulateColor = ink with { A = 0.30f };
        ci.DrawStyleBox(_glow, lit.Grow(reach));
    }

    /// <summary>Lying down, filled from the left.</summary>
    public static void Along(CanvasItem ci, Rect2 r, LedMemory.Shown now)
    {
        Slot(ci, r);
        int n = LightsAlong(r.Size.X);
        var ink = Ink(now.Hue);
        float step = (r.Size.X - 2 * Rim) / n, wide = step - 1.6f, high = r.Size.Y - 2 * Rim, lean = Mathf.Min(2, high * 0.25f);
        if (now.Lit > 0) Glow(ci, new Rect2(r.Position + new Vector2(Rim, Rim), new Vector2(now.Lit * step - 1.6f, high)), ink, 5);
        for (int i = 0; i < n; i++) Light(ci, new Rect2(r.Position.X + Rim + i * step, r.Position.Y + Rim, wide - lean * 0.5f, high), lean, ink, i < now.Lit);
    }

    /// <summary>Standing up, filled from the bottom.</summary>
    public static void Up(CanvasItem ci, Rect2 r, LedMemory.Shown now)
    {
        Slot(ci, r);
        int n = LightsUp(r.Size.Y);
        var ink = Ink(now.Hue);
        float step = (r.Size.Y - 2 * Rim) / n, high = step - 1.5f, wide = r.Size.X - 2 * Rim;
        if (now.Lit > 0) Glow(ci, new Rect2(r.Position.X + Rim, r.End.Y - Rim - now.Lit * step + 1.5f, wide, now.Lit * step - 1.5f), ink, 5);
        for (int i = 0; i < n; i++) Light(ci, new Rect2(r.Position.X + Rim, r.End.Y - Rim - (i + 1) * step + 1.5f, wide, high), 0, ink, i < now.Lit);
    }

    /// <summary>A thin one under a line of words, where there is no room beside them.</summary>
    public static void Under(CanvasItem ci, Rect2 r, LedMemory.Shown now)
    {
        int n = LightsAlong(r.Size.X);
        var ink = Ink(now.Hue);
        float step = r.Size.X / n;
        for (int i = 0; i < n; i++) ci.DrawRect(new Rect2(r.Position.X + i * step, r.Position.Y, step - 1.5f, r.Size.Y), i < now.Lit ? ink with { A = 0.92f } : ink with { A = 0.13f });
    }
}

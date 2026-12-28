using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>
/// All the lamp bars of one panel, on a layer of their own over it. The panel says in its own _Draw what each bar shows (Begin, Put for each, End); the lamps then
/// warm up and cool down here like old bulbs, on real time, and only this layer is drawn while they do. With every lamp at rest nothing is drawn at all.
/// A bar that was not there a moment ago warms up from dark, so a panel that opens lights up once.
/// </summary>
public sealed partial class LedBoard : Control
{
    /// <summary>One bar: where it is, and how warm each of its bulbs is (0 cold, 1 burning).</summary>
    public sealed class Bar
    {
        public Rect2 At;
        public LedKind Kind;
        public int Lit;
        public Color Ink, InkTo;
        public float[] Warm = Array.Empty<float>();
        /// <summary>A strip of a colonist's card: its own lines tint its dark lamps. Flash: its lit ones go up and down.</summary>
        public LedLines? Need;
        public bool Flash;
        internal bool Seen;
    }

    readonly Dictionary<string, Bar> _bars = new(StringComparer.Ordinal);
    readonly LedMemory _memory = new();
    bool _changed;

    public LedBoard()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ProcessMode = ProcessModeEnum.Always;      // the bulbs do not know the game is paused
        SetProcess(false);
        VisibilityChanged += () => { if (!IsVisibleInTree()) { _bars.Clear(); _memory.Clear(); SetProcess(false); } };
    }

    internal Bar? Of(string key) => _bars.GetValueOrDefault(key);
    internal void Take(Bar bar) => _bars[""] = bar;

    public void Begin()
    {
        foreach (var b in _bars.Values) b.Seen = false;
    }

    /// <summary>This bar stands there and shows that. Returns its colour, for the number beside it.</summary>
    public Led.Hue Put(string key, Rect2 at, LedKind kind, double share, Meter run, Tone tone, LedLines? need = null)
    {
        int n = Led.Lights(kind, kind == LedKind.Up ? at.Size.Y : at.Size.X);
        if (need != null && kind == LedKind.Up) n = Math.Min(n, ConsoleLook.LedStrip.Lamps);
        var now = _memory.Read(key, share, run, tone, n, need);
        var ink = Led.Ink(now.Hue);
        if (!_bars.TryGetValue(key, out var b))
        {
            _bars[key] = b = new Bar { Ink = ink, Warm = new float[n] };
            _changed = true;
        }
        else if (b.Warm.Length != n)
        {
            // another size: as many as there are now, as warm as they should be
            b.Warm = new float[n];
            Array.Fill(b.Warm, 1, 0, now.Lit);
            _changed = true;
        }
        if (b.At != at || b.Lit != now.Lit || b.InkTo != ink || b.Kind != kind || b.Flash != now.Flash) _changed = true;
        (b.At, b.Kind, b.Lit, b.InkTo, b.Need, b.Flash, b.Seen) = (at, kind, now.Lit, ink, need, now.Flash, true);
        return now.Hue;
    }

    public void End()
    {
        foreach (var gone in _bars.Where(b => !b.Value.Seen).Select(b => b.Key).ToList()) { _bars.Remove(gone); _memory.Forget(gone); _changed = true; }
        if (!_changed) return;
        _changed = false;
        QueueRedraw();
        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        var l = ConsoleLook.Lamp;
        float dt = Mathf.Min((float)delta, 0.05f);
        // the seconds in the data are until it looks done: three times the pace it starts at
        float up = 1 - Mathf.Exp(-3 * dt / Mathf.Max(0.01f, l.UpS)), down = 1 - Mathf.Exp(-3 * dt / Mathf.Max(0.01f, l.DownS));
        bool moving = false;
        var strip = ConsoleLook.LedStrip;
        bool between = Time.GetTicksMsec() / 1000.0 % strip.FlashS > strip.LitS;   // every strip that flashes does it together
        foreach (var b in _bars.Values)
        {
            for (int i = 0; i < b.Warm.Length; i++)
            {
                float to = i >= b.Lit ? 0 : b.Flash && between ? strip.Dim : 1, at = b.Warm[i];
                if (at == to) continue;
                at += (to - at) * (to > at ? up : down);
                b.Warm[i] = Mathf.Abs(to - at) < 0.012f ? to : at;
                moving = true;
            }
            moving |= b.Flash && b.Lit > 0;
            if (b.Ink == b.InkTo) continue;
            b.Ink = b.Ink.Lerp(b.InkTo, up);
            if (Mathf.Abs(b.Ink.R - b.InkTo.R) + Mathf.Abs(b.Ink.G - b.InkTo.G) + Mathf.Abs(b.Ink.B - b.InkTo.B) < 0.02f) b.Ink = b.InkTo;
            moving = true;
        }
        if (moving) QueueRedraw(); else SetProcess(false);
    }

    public override void _Draw()
    {
        foreach (var b in _bars.Values) if (b.Kind != LedKind.Under) Slot(b.At);
        // the light on the glass lies under every lamp, so none dulls its neighbour
        foreach (var b in _bars.Values) Lamps(b, true);
        foreach (var b in _bars.Values) Lamps(b, false);
    }

    void Slot(Rect2 r)
    {
        DrawRect(r, new Color(0.010f, 0.011f, 0.012f));
        DrawRect(r.Grow(-0.5f), new Color(1, 1, 1, 0.10f), false, 1);
        DrawRect(new Rect2(r.Position + new Vector2(1, 1), new Vector2(r.Size.X - 2, 1)), new Color(0, 0, 0, 0.7f));
    }

    void Lamps(Bar b, bool spill)
    {
        var l = ConsoleLook.Lamp;
        var tex = LampPaint.Sheet;
        int n = b.Warm.Length;
        bool up = b.Kind == LedKind.Up;
        float rim = b.Kind == LedKind.Under ? 0 : l.Rim, gap = up ? l.UpGap : l.Gap, step = ((up ? b.At.Size.Y : b.At.Size.X) - 2 * rim + gap) / n;
        float high = up ? step - gap : b.Kind == LedKind.Under ? b.At.Size.Y : Mathf.Min(l.High, b.At.Size.Y - 4), wide = up ? b.At.Size.X - 2 * Mathf.Min(rim, 3) : step - gap;
        for (int i = 0; i < n; i++)
        {
            float warm = b.Warm[i], burn = Mathf.Pow(warm, 1.7f);
            if (spill && burn < 0.01f) continue;
            var at = up ? new Rect2(b.At.Position.X + (b.At.Size.X - wide) / 2, b.At.End.Y - rim - i * step - high, wide, high)
                : new Rect2(b.At.Position.X + rim + i * step, b.At.Position.Y + (b.At.Size.Y - high) / 2, wide, high);
            // a bulb that is not hot yet, or not any more, burns redder
            var ink = b.Ink.Lerp(l.Ember, l.EmberShare * (1 - warm) * Mathf.Min(1, burn * 8));
            // a dark lamp of a strip with lines of its own hints at the colour of its stretch
            if (b.Need is { } need) ink = Led.Ink(Led.HueOf((i + 0.5) / n, need)).Lerp(ink, Mathf.Min(1, burn * 8));
            if (spill)
            {
                float reach = b.Kind == LedKind.Under ? l.SpillPx * 0.6f : l.SpillPx;
                DrawTextureRectRegion(tex, at.Grow(reach), LampPaint.Spill, ink with { A = l.Spill * burn });
                continue;
            }
            LampPaint.Lit(this, at, ink, burn, b.Need != null ? ConsoleLook.LedStrip.Unlit : l.Unlit);
        }
    }
}

/// <summary>A lamp's three pictures on one small sheet, made once: its coloured glass, the hot middle, and the light it throws.</summary>
static class LampPaint
{
    const int W = 48, H = 24;
    public static readonly Rect2 Body = new(1, 1, W, H), Core = new(1, H + 3, W, H), Spill = new(W + 3, 1, W, H * 2 + 2);

    /// <summary>One lamp burning so bright (0 dark, 1 full), without the light it throws.</summary>
    public static void Lit(CanvasItem on, Rect2 at, Color ink, float burn, float? dark = null)
    {
        var l = ConsoleLook.Lamp;
        float unlit = dark ?? l.Unlit;
        on.DrawTextureRectRegion(Sheet, at, Body, ink with { A = unlit + (1 - unlit) * burn });
        if (burn > 0.01f) on.DrawTextureRectRegion(Sheet, at, Core, ink.Lerp(Colors.White, 0.72f) with { A = l.Core * burn });
    }

    static ImageTexture? _sheet;
    public static ImageTexture Sheet => _sheet ??= Make();

    static ImageTexture Make()
    {
        var l = ConsoleLook.Lamp;
        var img = Image.CreateEmpty(2 * W + 4, 2 * H + 4, false, Image.Format.Rgba8);
        img.Fill(new Color(1, 1, 1, 0));
        void Paint(Rect2 at, Func<float, float, Color> ink)     // (x, y) from the middle, 1 at the edge
        {
            for (int y = 0; y < (int)at.Size.Y; y++)
                for (int x = 0; x < (int)at.Size.X; x++)
                    img.SetPixel((int)at.Position.X + x, (int)at.Position.Y + y, ink((x + 0.5f) / at.Size.X * 2 - 1, (y + 0.5f) / at.Size.Y * 2 - 1));
        }
        static float Bell(float x) => Mathf.Exp(-x * x);
        Paint(Body, (x, y) =>
        {
            float v = Mathf.Lerp(l.Edge, 1, Bell(x * 1.25f) * Bell(y * 0.95f));
            float corner = Mathf.Max(0, Mathf.Abs(x) - 0.93f) / 0.07f + Mathf.Max(0, Mathf.Abs(y) - 0.86f) / 0.14f;
            return new Color(v, v, v, Mathf.Clamp(1.35f - 0.75f * corner, 0, 1));
        });
        Paint(Core, (x, y) => new Color(1, 1, 1, Bell(x / l.CoreWide) * Bell(y / (l.CoreWide * 1.1f)) * Mathf.Clamp((1 - Mathf.Abs(x)) * 6, 0, 1) * Mathf.Clamp((1 - Mathf.Abs(y)) * 4, 0, 1)));
        Paint(Spill, (x, y) => new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp(1 - Mathf.Abs(x), 0, 1), 0.8f) * Mathf.Pow(Mathf.Clamp(1 - y * y, 0, 1), 2)));
        return ImageTexture.CreateFromImage(img);
    }
}

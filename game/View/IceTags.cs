using MarsColony.Advice;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// The ice tags over the map: a small dark plate on a thin stem down to the spot, a hollow drop while only radar or orbit has seen it and a full
/// one once it is surveyed. They keep off each other, the buildings, the other words and the console; one with no room left shows its dot alone.
/// Under the pointer: the patch's own outline (ScoutLayer draws it on the ground) and a small card. Sizes and colours: data/console.json "ice".
/// </summary>
public sealed class IceTags
{
    public sealed class Mark
    {
        public Vector3 At;
        public IceWords Words = null!;
        /// <summary>Sure: a full drop. Maybe: amber, nobody has looked. Rich: the one great deposit, a bigger plate.</summary>
        public bool Sure, Maybe, Rich;
        /// <summary>A dark patch or black sand: no drop on its plate.</summary>
        public bool Sand;
        /// <summary>How far somebody at work on it has come, 0 to 1; below 0: nobody is.</summary>
        public float Share = -1;
        internal Rect2 Box;
        internal Vector2 Foot;
        internal float StemTo;        // where the stem ends: the spot, or the roof that stands on it
        internal bool Shown, Dot;
    }

    /// <summary>The test holes: a dot on the ground each, the brighter the more ice came up (worth 0 to 3).</summary>
    public readonly List<(Vector3 At, int Worth)> Bores = new();
    readonly List<(Vector2 At, int Worth)> _boreAt = new();
    public readonly List<Mark> Marks = new();
    public Mark? Hovered { get; private set; }
    /// <summary>The pointer is on its plate, not on its dot.</summary>
    public bool OnPlate { get; private set; }
    /// <summary>The one whose card is open.</summary>
    public Mark? Picked { get; set; }

    // the buildings, as upright boxes: where each stands, how wide and how high it is
    readonly List<(Vector3 At, float R, float High)> _base = new();
    readonly List<Rect2> _roofs = new(), _taken = new();
    Rect2 _free;
    Rect2 _corner;

    public void Stands(ColonySnapshot s, MarsColony.Data.GameData data, Func<string, float> heightOf)
    {
        _base.Clear();
        foreach (var b in s.Buildings)
            if (data.Buildings.TryGetValue(b.Kind, out var d))
                _base.Add((new Vector3((float)b.X, (float)b.Z, (float)-b.Y), new Vector2((float)d.FootprintW, (float)d.FootprintD).Length() / 2, heightOf(b.Kind)));
    }

    /// <summary>Finds every tag its place on the screen. free: the map between the console's strips; corner: HALE-9's; pointer: null while it is not on the map.</summary>
    public void Place(Camera3D cam, Vector2 screen, Rect2 free, Rect2 corner, IReadOnlyList<Rect2> words, Vector2? pointer)
    {
        Hovered = null; OnPlate = false;
        (_free, _corner) = (free, corner);
        if (Marks.Count == 0) { _boreAt.Clear(); return; }
        var toCam = cam.GlobalTransform.AffineInverse();
        float f = screen.Y / 2 / Mathf.Tan(Mathf.DegToRad(cam.Fov) / 2);
        Vector2? On(Vector3 p) { var q = toCam * p; return q.Z > -cam.Near ? null : new Vector2(screen.X / 2 - q.X * f / q.Z, screen.Y / 2 + q.Y * f / q.Z); }
        _boreAt.Clear();
        foreach (var (p, worth) in Bores) if (On(p) is { } spot && free.HasPoint(spot) && !corner.HasPoint(spot)) _boreAt.Add((spot, worth));
        bool any = false;
        foreach (var m in Marks)
        {
            m.Shown = m.Dot = false;
            // only a spot on the map's free ground has a tag: one off the edge or behind the console would stand over ground that is not its own
            if (On(m.At) is not { } foot || !free.HasPoint(foot) || corner.HasPoint(foot)) continue;
            (m.Foot, m.StemTo, m.Dot, any) = (foot, foot.Y, true, true);
        }
        if (!any) return;
        _roofs.Clear();
        foreach (var (at, r, high) in _base)
        {
            if (On(at) is not { } low || On(at + new Vector3(0, high, 0)) is not { } top) continue;
            float w = r * f / Mathf.Max(0.1f, -(toCam * at).Z);
            var box = new Rect2(low.X - w, Mathf.Min(top.Y, low.Y - w * 0.5f), 2 * w, 0);
            box.End = new Vector2(box.End.X, low.Y + w * 0.5f);
            if (box.Intersects(free)) _roofs.Add(box);
        }
        _taken.Clear();
        _taken.AddRange(words);
        foreach (var m in Marks)
        {
            if (!m.Dot) continue;   // not in this picture: its place is that of an earlier one (they hung there, the same at every zoom)
            Settle(m);
            if (m.Shown) _taken.Add(m.Box);
        }
        if (pointer is { } mouse) (Hovered, OnPlate) = Under(mouse);
    }

    /// <summary>The tag at a point of the screen, by its plate or else by its dot, as they stand now.</summary>
    public (Mark? Tag, bool Plate) Under(Vector2 at)
        => Marks.FirstOrDefault(m => m.Shown && m.Box.Grow(3).HasPoint(at)) is { } plate ? (plate, true) : (Marks.FirstOrDefault(m => m.Dot && m.Foot.DistanceTo(at) < 9), false);

    /// <summary>Above the spot, as high as it takes to be clear of everything; else below it; else only the dot.</summary>
    void Settle(Mark m)
    {
        var size = SizeOf(m);
        float stem = m.Rich ? ConsoleLook.IceRichStem : ConsoleLook.IceStem;
        foreach (var r in _roofs)
            if (r.HasPoint(m.Foot)) { m.Dot = false; m.StemTo = Mathf.Min(m.StemTo, r.Position.Y); }   // something stands on it: the stem ends on its roof
        foreach (bool up in new[] { true, false })
        {
            if (!up && m.StemTo != m.Foot.Y) break;
            var box = new Rect2(Mathf.Round(m.Foot.X - size.X / 2), up ? m.StemTo - stem - size.Y : m.Foot.Y + stem, size.X, size.Y);
            for (int guard = 0; guard < 24; guard++)
            {
                if ((up ? m.StemTo - box.End.Y : box.Position.Y - m.Foot.Y) > ConsoleLook.IceStemMost || !_free.Encloses(box) || box.Intersects(_corner)) break;
                if (Blocks(box) is not { } r) { (m.Box, m.Shown) = (new Rect2(box.Position.Round(), box.Size), true); return; }
                box.Position = new Vector2(box.Position.X, up ? r.Position.Y - box.Size.Y - 3 : r.End.Y + 3);
            }
        }
    }

    Rect2? Blocks(Rect2 box)
    {
        foreach (var r in _taken) if (box.Intersects(r.Grow(2))) return r;
        foreach (var r in _roofs) if (box.Intersects(r)) return r;
        return null;
    }

    static int PxOf(Mark m) => m.Rich ? ConsoleLook.IceRichPx : ConsoleLook.IcePx;
    static Vector2 SizeOf(Mark m)
    {
        int px = PxOf(m);
        return new Vector2(Mathf.Ceil(MetalPaint.Width(MetalPaint.Face, m.Words.Tag, px) + (m.Maybe || m.Sand ? 0 : px + 5) + 14), Mathf.Ceil(px * 1.7f));
    }

    readonly StyleBoxFlat _plate = Plate(ConsoleLook.IceInk with { A = 0.22f }), _lit = Plate(ConsoleLook.IceInk), _litMaybe = Plate(ConsoleLook.IceMaybeInk), _card = Plate(ConsoleLook.IceInk with { A = 0.35f });
    static StyleBoxFlat Plate(Color edge)
    {
        var s = new StyleBoxFlat { BgColor = new Color(0.035f, 0.045f, 0.055f, 0.93f), BorderColor = edge, AntiAliasing = true };
        s.SetBorderWidthAll(1);
        s.SetCornerRadiusAll(5);
        return s;
    }

    static readonly Color[] BoreInk = { new(0.42f, 0.38f, 0.35f), new(0.45f, 0.62f, 0.70f), new(0.55f, 0.85f, 0.98f), new(0.97f, 1f, 1f) };

    public void Paint(CanvasItem on)
    {
        foreach (var (at, worth) in _boreAt)
        {
            float r = 3.4f + worth;
            on.DrawCircle(at, r + 1.8f, new Color(0, 0, 0, 0.6f), antialiased: true);
            on.DrawCircle(at, r, BoreInk[Math.Clamp(worth, 0, 3)], antialiased: true);
        }
        foreach (var m in Marks)
        {
            var ink = m.Maybe ? ConsoleLook.IceMaybeInk : ConsoleLook.IceInk;
            if (m.Shown) on.DrawLine(new Vector2(m.Foot.X, m.Box.Position.Y > m.Foot.Y ? m.Box.Position.Y : m.Box.End.Y), new Vector2(m.Foot.X, m.StemTo), ink with { A = 0.8f }, 1.2f, true);
            if (!m.Dot) continue;
            on.DrawCircle(m.Foot, 4, new Color(0, 0, 0, 0.45f), antialiased: true);
            on.DrawCircle(m.Foot, 2.6f, ink, antialiased: true);
        }
        foreach (var m in Marks)
        {
            if (!m.Shown) continue;
            int px = PxOf(m);
            bool over = ReferenceEquals(m, Hovered) || ReferenceEquals(m, Picked);
            on.DrawStyleBox(over ? m.Maybe ? _litMaybe : _lit : _plate, m.Box);
            float x = m.Box.Position.X + 7, baseY = Mathf.Round(m.Box.GetCenter().Y + px * 0.36f);
            if (!m.Maybe && !m.Sand)
            {
                Signs.Draw(on, m.Sure ? "water" : "water_maybe", new Vector2(x, Mathf.Round(m.Box.GetCenter().Y - px / 2f)), px, ConsoleLook.IceInk);
                x += px + 5;
            }
            MetalPaint.Text(on, MetalPaint.Face, new Vector2(x, baseY), m.Words.Tag, px, m.Maybe ? ConsoleLook.IceMaybeInk : MetalPaint.Ink);
        }
        foreach (var m in Marks)
        {
            if (m.Share < 0 || !m.Shown && !m.Dot) continue;
            // the bar of the people at work on it, on its tag, or over its dot
            var bar = m.Shown ? new Rect2(m.Box.Position.X, m.Box.Position.Y - 9, m.Box.Size.X, 6) : new Rect2(m.Foot.X - 24, m.Foot.Y - 16, 48, 6);
            on.DrawRect(bar.Grow(1), new Color(0.035f, 0.045f, 0.055f, 0.93f));
            on.DrawRect(new Rect2(bar.Position, new Vector2(bar.Size.X * Mathf.Clamp(m.Share, 0.02f, 1), bar.Size.Y)), ConsoleLook.IceInk);
        }
        if (Hovered is { } h && !ReferenceEquals(h, Picked)) Card(on, h);   // the picked one has its whole card on the console
    }

    void Card(CanvasItem on, Mark m)
    {
        const float pad = 12, line = 19;
        var w = m.Words;
        float wide = Mathf.Max(MetalPaint.Width(MetalPaint.Face, w.Title, 18), MetalPaint.Width(MetalPaint.Face, w.Next, 14));
        foreach (var l in w.Lines) wide = Mathf.Max(wide, MetalPaint.Width(MetalPaint.Face, l, 14));
        var size = new Vector2(Mathf.Ceil(wide + 2 * pad + 3), pad * 2 + 20 + w.Lines.Count * line + (w.Next.Length > 0 ? line + 4 : 0) - 2);
        var near = m.Shown ? m.Box : new Rect2(m.Foot - new Vector2(4, 4), new Vector2(8, 8));
        var at = new Vector2(near.End.X + 14, near.Position.Y);
        bool Fits(Vector2 p) => _free.Encloses(new Rect2(p, size)) && !new Rect2(p, size).Intersects(_corner);
        if (!Fits(new Vector2(at.X, Mathf.Clamp(at.Y, _free.Position.Y, Mathf.Max(_free.Position.Y, _free.End.Y - size.Y))))) at.X = near.Position.X - 14 - size.X;
        at = new Vector2(Mathf.Round(Mathf.Clamp(at.X, 4, Mathf.Max(4, _free.End.X - size.X - 4))), Mathf.Round(Mathf.Clamp(at.Y, _free.Position.Y + 4, Mathf.Max(_free.Position.Y + 4, _free.End.Y - size.Y - 4))));
        var ink = m.Maybe ? ConsoleLook.IceMaybeInk : ConsoleLook.IceInk;
        on.DrawStyleBox(_card, new Rect2(at, size));
        on.DrawRect(new Rect2(at.X + 1, at.Y + 5, 2, size.Y - 10), ink);
        float y = at.Y + pad + 15, x = at.X + pad + 2;
        MetalPaint.Text(on, MetalPaint.Face, new Vector2(x, y), w.Title, 18, MetalPaint.Ink);
        y += 4;
        foreach (var l in w.Lines) MetalPaint.Text(on, MetalPaint.Face, new Vector2(x, y += line), l, 14, MetalPaint.InkDim);
        if (w.Next.Length > 0) MetalPaint.Text(on, MetalPaint.Face, new Vector2(x, y + line + 4), w.Next, 14, MetalPaint.ToneInk(w.NextTone, MetalPaint.Ink));
    }
}

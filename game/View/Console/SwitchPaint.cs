namespace MarsColony.View;

/// <summary>Switches, sliders and lamps of the console (after Ivo's pictures, 2027-01-01): a two-way switch with its lamp, a slider that stops at each choice, a round lamp in a metal ring.
/// Each shows how something is now; what a press does is in its hover. Drawn in code, in whole pixels.</summary>
public static class SwitchPaint
{
    static readonly Color Dark = new(0.02f, 0.02f, 0.022f), Plate = new(0.60f, 0.595f, 0.585f), Cap = new(0.80f, 0.79f, 0.775f);

    /// <summary>A round lamp behind glass, in its ring.</summary>
    public static void Jewel(CanvasItem ci, Vector2 c, float r, Color ink)
    {
        ci.DrawCircle(c, r + 3.5f, ink with { A = 0.16f }, true, -1, true);
        ci.DrawCircle(c, r + 1.2f, new Color(0.42f, 0.41f, 0.40f), true, -1, true);
        ci.DrawCircle(c, r + 0.2f, Dark, true, -1, true);
        ci.DrawCircle(c, r - 0.6f, ink.Darkened(0.28f), true, -1, true);
        ci.DrawCircle(c + new Vector2(0, 0.4f), r * 0.62f, ink, true, -1, true);
        ci.DrawCircle(c - new Vector2(r * 0.28f, r * 0.34f), r * 0.24f, Colors.White with { A = 0.75f }, true, -1, true);
    }

    /// <summary>A switch with two ends: a lamp window that burns while it is on, and the rocker over the other end. Lying, on is at the left; standing, on is up.</summary>
    public static void Toggle(CanvasItem ci, Rect2 r, bool on, float hover, bool lies, bool dead = false)
    {
        r = new Rect2(r.Position.Round(), r.Size.Round());
        ci.DrawColoredPolygon(MetalPaint.Chamfer(r.Grow(1), 4), Dark);
        WornMetal.Fill(ci, MetalPaint.Chamfer(r, 3), Plate, new Vector2(500, 10), clean: true);
        ci.DrawLine(r.Position + new Vector2(3, 0.5f), new Vector2(r.End.X - 3, r.Position.Y + 0.5f), new Color(1, 1, 1, 0.3f), 1);
        var slot = r.Grow(-3);
        ci.DrawRect(slot, Dark);
        Vector2 half = lies ? new(Mathf.Floor(slot.Size.X / 2), slot.Size.Y) : new(slot.Size.X, Mathf.Floor(slot.Size.Y / 2)), step = lies ? new(slot.Size.X - half.X, 0) : new(0, slot.Size.Y - half.Y);
        var lamp = new Rect2(on ? slot.Position : slot.Position + step, half).Grow(-1.5f);
        var cap = new Rect2(on ? slot.Position + step : slot.Position, half).Grow(-0.5f);
        if (on)
        {
            ci.DrawRect(lamp.Grow(3), MetalPaint.Amber with { A = 0.20f });
            ci.DrawRect(lamp, new Color(1, 0.60f, 0.12f));
            ci.DrawRect(lamp.Grow(-2), new Color(1, 0.82f, 0.42f));
        }
        else ci.DrawRect(lamp, new Color(0.13f, 0.10f, 0.07f));
        Knob(ci, cap, hover, lies, dead);
    }

    /// <summary>A metal cap with two grooves for the finger.</summary>
    static void Knob(CanvasItem ci, Rect2 r, float hover, bool lies, bool dead = false)
    {
        r = new Rect2(r.Position.Round(), r.Size.Round());
        ci.DrawColoredPolygon(MetalPaint.Chamfer(r.Grow(1), 2), new Color(0, 0, 0, 0.8f));
        WornMetal.Fill(ci, MetalPaint.Chamfer(r, 2), (dead ? Cap.Darkened(0.45f) : Cap).Lerp(Colors.White, 0.3f * hover), new Vector2(820, 40), clean: true);
        ci.DrawLine(r.Position + new Vector2(2, 0.5f), new Vector2(r.End.X - 2, r.Position.Y + 0.5f), new Color(1, 1, 1, 0.5f), 1);
        ci.DrawRect(new Rect2(r.Position.X + 1, r.End.Y - 1, r.Size.X - 2, 1), new Color(0, 0, 0, 0.4f));
        var c = r.GetCenter().Round();
        for (int i = -1; i <= 1; i += 2)
        {
            var g = lies ? new Rect2(c.X + i * 2 - 0.5f, r.Position.Y + 3, 1, r.Size.Y - 6) : new Rect2(r.Position.X + 3, c.Y + i * 2 - 0.5f, r.Size.X - 6, 1);
            ci.DrawRect(g, new Color(0, 0, 0, 0.55f));
        }
    }

    /// <summary>A slider with a stop for each choice: the slot lit up to the knob.</summary>
    public static void Slider(CanvasItem ci, Rect2 r, int at, int of, float hover)
    {
        r = new Rect2(r.Position.Round(), r.Size.Round());
        ci.DrawColoredPolygon(MetalPaint.Chamfer(r.Grow(1), 4), Dark);
        WornMetal.Fill(ci, MetalPaint.Chamfer(r, 3), Plate.Darkened(0.25f), new Vector2(640, 20), clean: true);
        ci.DrawLine(r.Position + new Vector2(3, 0.5f), new Vector2(r.End.X - 3, r.Position.Y + 0.5f), new Color(1, 1, 1, 0.22f), 1);
        const float knob = 12;
        float from = r.Position.X + 4 + knob / 2, to = r.End.X - 4 - knob / 2, mid = Mathf.Floor(r.GetCenter().Y), x = Mathf.Round(Mathf.Lerp(from, to, of < 2 ? 0 : at / (of - 1f)));
        var slot = new Rect2(r.Position.X + 4, mid - 3, r.Size.X - 8, 6);
        ci.DrawRect(slot, Dark);
        if (x - slot.Position.X > 3) ci.DrawRect(new Rect2(slot.Position + new Vector2(1, 1), new Vector2(x - slot.Position.X - 1, 4)), new Color(1, 0.62f, 0.16f));
        for (int i = 0; i < of; i++) ci.DrawRect(new Rect2(Mathf.Round(Mathf.Lerp(from, to, i / (of - 1f))) - 0.5f, mid - 1, 1, 2), new Color(1, 1, 1, 0.35f));
        Knob(ci, new Rect2(x - knob / 2, r.Position.Y + 1, knob, r.Size.Y - 2), hover, true);
    }

    /// <summary>The big switch: a lamp window with its word over each place, and one wide metal cap in the slot under them, below the window that burns. at: where the cap is, between two places while it moves.</summary>
    public static void Big(CanvasItem ci, Rect2 r, IReadOnlyList<(string Word, Color Ink)> places, float at, int hover, int font, float glow)
    {
        r = new Rect2(r.Position.Round(), r.Size.Round());
        if (glow > 0) for (int i = 1; i <= 4; i++) ci.DrawColoredPolygon(MetalPaint.Chamfer(r.Grow(1 + i * 1.5f), 5 + i), MetalPaint.Amber with { A = 0.16f * glow });
        ci.DrawColoredPolygon(MetalPaint.Chamfer(r.Grow(1), 5), glow > 0 ? Dark.Lerp(MetalPaint.Amber, 0.8f * glow) : Dark);
        WornMetal.Fill(ci, MetalPaint.Chamfer(r, 4), Plate.Darkened(0.12f), new Vector2(360, 90), clean: true);
        ci.DrawLine(r.Position + new Vector2(4, 0.5f), new Vector2(r.End.X - 4, r.Position.Y + 0.5f), new Color(1, 1, 1, 0.3f), 1);
        int n = places.Count;
        const float pad = 6;
        float cell = Mathf.Floor((r.Size.X - 2 * pad) / n), high = Mathf.Floor((r.Size.Y - 2 * pad - 4) * 0.56f);
        for (int i = 0; i < n; i++)
        {
            var w = new Rect2(r.Position.X + pad + i * cell + 2, r.Position.Y + pad, cell - 4, high);
            float on = Mathf.Clamp(1 - Mathf.Abs(at - i), 0, 1);
            var ink = places[i].Ink;
            ci.DrawRect(w.Grow(1.5f), Dark);
            if (on > 0) ci.DrawRect(w.Grow(4), ink with { A = 0.22f * on });
            ci.DrawRect(w, new Color(0.10f, 0.09f, 0.08f).Lerp(ink, on));
            if (on > 0) ci.DrawRect(w.Grow(-2.5f), ink.Lerp(Colors.White, 0.16f) with { A = on });
            var word = MetalPaint.Ink with { A = hover == i ? 0.95f : 0.62f };
            MetalPaint.Text(ci, MetalPaint.Bold, new Vector2(Mathf.Round(w.GetCenter().X - MetalPaint.Bold.GetStringSize(places[i].Word, HorizontalAlignment.Left, -1, font).X / 2), Mathf.Round(w.GetCenter().Y + font * 0.36f)), places[i].Word, font, word.Lerp(new Color(0.07f, 0.05f, 0.03f), on));
        }
        // the slot and the cap in it
        float top = r.Position.Y + pad + high + 5, deep = r.End.Y - pad - top;
        var slot = new Rect2(r.Position.X + pad, top, cell * n, deep);
        ci.DrawRect(slot, Dark);
        for (int i = 0; i < n; i++) ci.DrawRect(new Rect2(Mathf.Round(slot.Position.X + (i + 0.5f) * cell) - 0.5f, Mathf.Round(slot.GetCenter().Y) - 2, 1, 4), new Color(1, 1, 1, 0.28f));
        Knob(ci, new Rect2(slot.Position.X + at * cell + 2, top + 1, cell - 4, deep - 2), hover == Mathf.RoundToInt(at) ? 1 : 0, true);
    }

    /// <summary>A gear lever: a slot along the plate, a notch across it and a lamp for each place it can stand, and an amber knob. Where the notch is shut there is a screw.
    /// The lamps burn up to where it stands. Locked: the knob is steel, with a padlock.</summary>
    public static void Lever(CanvasItem ci, Rect2 r, IReadOnlyList<bool> open, float at, float hover, bool locked)
    {
        r = new Rect2(r.Position.Round(), r.Size.Round());
        ci.DrawColoredPolygon(MetalPaint.Chamfer(r.Grow(1), 4), Dark);
        WornMetal.Fill(ci, MetalPaint.Chamfer(r, 3), Plate.Darkened(0.22f), new Vector2(300, 60), clean: true);
        ci.DrawLine(r.Position + new Vector2(3, 0.5f), new Vector2(r.End.X - 3, r.Position.Y + 0.5f), new Color(1, 1, 1, 0.28f), 1);
        int n = open.Count;
        float cell = (r.Size.X - 8) / n, mid = r.Position.Y + 7 + Mathf.Floor((r.Size.Y - 7) / 2), deep = Mathf.Floor((r.Size.Y - 11) / 2);
        float X(float i) => Mathf.Round(r.Position.X + 4 + cell * (i + 0.5f));
        ci.DrawRect(new Rect2(X(0) - 4, mid - 2, X(n - 1) - X(0) + 8, 4), Dark);
        for (int i = 0; i < n; i++)
        {
            float x = X(i);
            bool lit = i <= at + 0.5f;
            // the lamp over the notch
            var lamp = new Rect2(x - 4, r.Position.Y + 3, 8, 3);
            ci.DrawRect(lamp.Grow(1), Dark);
            if (lit) ci.DrawRect(lamp.Grow(2), MetalPaint.Amber with { A = 0.22f });
            ci.DrawRect(lamp, lit ? new Color(1, 0.68f, 0.22f) : open[i] || locked ? new Color(0.20f, 0.15f, 0.09f) : new Color(0.09f, 0.085f, 0.08f));
            if (open[i] || locked) ci.DrawRect(new Rect2(x - 2, mid - deep, 4, 2 * deep), Dark);
            else
            {
                ci.DrawCircle(new Vector2(x, mid), 4.2f, Dark, true, -1, true);
                ci.DrawCircle(new Vector2(x, mid), 3.2f, Plate.Darkened(0.35f), true, -1, true);
                ci.DrawLine(new Vector2(x - 2, mid - 2), new Vector2(x + 2, mid + 2), Dark, 1.2f);
            }
        }
        // the knob
        float kx = X(at), kw = Mathf.Min(13, cell - 3), kh = 2 * deep + 2;
        var knob = new Rect2(Mathf.Round(kx - kw / 2), mid - deep - 1, kw, kh);
        ci.DrawColoredPolygon(MetalPaint.Chamfer(new Rect2(knob.Position + new Vector2(1, 2), knob.Size).Grow(1), 4), new Color(0, 0, 0, 0.45f));
        ci.DrawColoredPolygon(MetalPaint.Chamfer(knob.Grow(1), 4), Dark);
        var ink = locked ? Cap.Darkened(0.30f) : new Color(0.93f, 0.56f, 0.12f).Lerp(Colors.White, 0.22f * hover);
        ci.DrawColoredPolygon(MetalPaint.Chamfer(knob, 3), ink.Darkened(0.30f));
        ci.DrawColoredPolygon(MetalPaint.Chamfer(new Rect2(knob.Position + new Vector2(1, 0), knob.Size - new Vector2(2, 3)), 3), ink);
        ci.DrawRect(new Rect2(knob.Position + new Vector2(3, 1), new Vector2(knob.Size.X - 6, 1.5f)), new Color(1, 1, 1, 0.55f));
        if (locked) { MetalPaint.Padlock(ci, knob.GetCenter().Round(), Dark); return; }
        var c = knob.GetCenter().Round();
        for (int i = -1; i <= 1; i++) ci.DrawRect(new Rect2(c.X + i * 3 - 0.5f, knob.Position.Y + 4, 1, knob.Size.Y - 9), new Color(0.25f, 0.11f, 0, 0.65f));
    }
}

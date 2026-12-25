namespace MarsColony.View;

public sealed partial class RubberKey
{
    /// <summary>Somebody on the key: their picture, name, what they do, where and until when (or what is wrong), how they feel in a word and on a bar.</summary>
    public sealed record Somebody(Texture2D? Picture, string Name, string Doing, string Where, bool Wrong, string Mood, Color MoodInk, float Bar);
    public Somebody? Person { get => _person; set { if (_person == value) return; _person = value; QueueRedraw(); } }
    Somebody? _person;

    void DrawPerson(Somebody who, Rect2 pad, float down, float on)
    {
        float edge = Mathf.Round(Mathf.Clamp(pad.Size.Y * 0.06f, 3, 6)), pic = Mathf.Min(pad.Size.Y - 2 * edge, pad.Size.X * 0.32f);
        var well = new Rect2(new Vector2(pad.Position.X + edge, pad.Position.Y + (pad.Size.Y - pic) / 2).Round(), new Vector2(pic, pic).Round());
        DrawRect(well.Grow(1), new Color(0, 0, 0, 0.55f));
        if (who.Picture is { } tex) DrawTextureRect(tex, well, false);
        float x = well.End.X + Mathf.Round(4 + pic * 0.08f), end = pad.End.X - edge - 3, room = end - x;
        bool three = pad.Size.Y >= 3 * FontPx + 12;
        int name = FontPx, small = Math.Max(9, FontPx - 2);
        float bar = who.Bar >= 0 && pad.Size.Y >= 30 ? 3 : 0, step = three ? Mathf.Min((pad.Size.Y - bar - 6) / 3, name + 5) : (pad.Size.Y - bar - 4) / 2, y = Mathf.Round(pad.Position.Y + 2 + step * 0.78f);
        // the word for their mood gives way to the name, never the other way round
        float moodW = MetalPaint.Width(MetalPaint.Face, who.Mood, small), nameW = MetalPaint.Width(MetalPaint.Bold, who.Name, name);
        bool word = nameW + 8 + moodW <= room;
        MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x, y), MetalPaint.Fit(MetalPaint.Bold, who.Name, name, word ? room : room - 12), name, MetalPaint.Ink);
        if (word) MetalPaint.Text(this, MetalPaint.Face, new Vector2(end - moodW, y), who.Mood, small, who.MoodInk);
        else DrawCircle(new Vector2(end - 4, y - name * 0.35f), 3.5f, who.MoodInk, true, -1, true);
        y = Mathf.Round(y + step);
        string second = !three && who.Wrong ? who.Where : who.Doing;
        MetalPaint.Text(this, MetalPaint.Face, new Vector2(x, y), MetalPaint.Fit(MetalPaint.Face, second, small + 1, room), small + 1, !three && who.Wrong ? who.MoodInk : MetalPaint.Ink with { A = 0.86f });
        if (three)
        {
            y = Mathf.Round(y + step);
            MetalPaint.Text(this, MetalPaint.Face, new Vector2(x, y), MetalPaint.Fit(MetalPaint.Face, who.Where, small, room), small, who.Wrong ? who.MoodInk : MetalPaint.InkDim);
        }
        if (bar == 0) return;
        float by = pad.End.Y - bar - 1.5f;
        DrawRect(new Rect2(x, by, room, bar - 1), new Color(1, 1, 1, 0.10f));
        DrawRect(new Rect2(x, by, room * Mathf.Clamp(who.Bar, 0, 1), bar - 1), who.MoodInk with { A = 0.85f });
    }
}

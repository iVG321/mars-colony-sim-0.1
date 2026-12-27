using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>
/// The Power tab: HALE-9's one line on what went wrong, then who makes and who wants how much beside what helps (rows with buttons), then the
/// columns by priority. Nothing but layout: every word and number is Deck.PowerNow's. Where the console is too low for all of it, the
/// whole panel scrolls (DeckBody).
/// </summary>
public sealed partial class PowerPanel : Control
{
    /// <summary>A building's row, or a row's button ("press:" + its press).</summary>
    public event Action<string>? Picked;
    public event Action<string>? KeyPressed;
    public bool Small { get; set; }

    readonly DeckColumns _sides = new() { WideBars = true }, _bands = new();
    readonly NeedsList _helps = new() { OneColumn = true };
    PowerCard? _card;
    const float Gap = 18, MidGap = 8, HelpHeadH = 17, SidesShare = 0.52f;

    float LineH => Small ? 17 : 19;
    int FontSize => Small ? 13 : 15;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Pass;
        AddChild(_sides); AddChild(_bands); AddChild(_helps);
        foreach (var c in new[] { _sides, _bands })
        {
            c.Picked += id => Picked?.Invoke(id);
            c.KeyPressed += id => KeyPressed?.Invoke(id);
        }
        _helps.NeedPressed += id => Picked?.Invoke(id);
        Resized += Arrange;
    }

    public void Show(PowerCard card)
    {
        _card = card;
        Arrange();
    }

    IReadOnlyList<string> Words(float w) => _card == null ? Array.Empty<string>() : MetalPaint.Wrap(MetalPaint.Face, _card.Line, FontSize, w - 14, 3);

    float SidesW(float w) => _card is { Helps.Count: 0 } ? w : Mathf.Floor(w * SidesShare);
    float HelpsW(float w) => w - SidesW(w) - Gap;

    float TopH(float w) => Mathf.Max(_sides.WantFor(_card!.Sides, SidesW(w)), _card.Helps.Count == 0 ? 0 : HelpHeadH + _helps.WantFor(_card.Helps, HelpsW(w), 2000));

    /// <summary>As much of a height as whole rows of makers and wanters fill.</summary>
    public float WholeLines(float high, float w) => Words(w).Count * LineH + 6 is var y && high > y + 40 ? y + _sides.WholeLines(high - y) : high;
    public float RowHigh => _sides.RowHigh;

    /// <summary>The height that shows all of it.</summary>
    public float WantFor(PowerCard card, float w)
    {
        _card = card;
        _sides.Small = _bands.Small = _helps.Small = Small;
        return Words(w).Count * LineH + 6 + TopH(w) + MidGap + _bands.WantFor(card.Bands, w);
    }

    void Arrange()
    {
        if (_card == null || Size.X < 100) return;
        _sides.Small = _bands.Small = _helps.Small = Small;
        float w = Size.X, y = Words(w).Count * LineH + 6;
        float top = TopH(w), left = Mathf.Max(0, Size.Y - y - top - MidGap);
        _sides.Position = new Vector2(0, y);
        _sides.Size = new Vector2(SidesW(w), top);
        _sides.Show(_card.Sides);
        _helps.Visible = _card.Helps.Count > 0;
        _helps.Position = new Vector2(SidesW(w) + Gap, y + HelpHeadH);
        _helps.Size = new Vector2(HelpsW(w), Mathf.Max(0, top - HelpHeadH));
        _helps.Show(_card.Helps);
        _bands.Position = new Vector2(0, y + top + MidGap);
        _bands.Size = new Vector2(w, left);
        _bands.Show(_card.Bands);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_card == null) return;
        float y = LineH - 5;
        var ink = MetalPaint.ToneInk(_card.Tone, MetalPaint.Ink);
        var lines = Words(Size.X);
        DrawRect(new Rect2(0, 1, 3, lines.Count * LineH - 2), ink);
        foreach (var line in lines) { MetalPaint.Text(this, MetalPaint.Face, new Vector2(10, y), line, FontSize, MetalPaint.Ink); y += LineH; }
        if (_helps.Visible)
        {
            MetalPaint.Text(this, MetalPaint.Caps, new Vector2(_helps.Position.X, _sides.Position.Y + 12), "WHAT HELPS", 11, MetalPaint.InkFaint);
            DrawLine(new Vector2(_helps.Position.X - Gap / 2, _sides.Position.Y + 2), new Vector2(_helps.Position.X - Gap / 2, _sides.Position.Y + _sides.Size.Y - 2), new Color(1, 1, 1, 0.09f), 1f);
        }
        DrawLine(new Vector2(0, _bands.Position.Y - MidGap / 2), new Vector2(Size.X, _bands.Position.Y - MidGap / 2), new Color(1, 1, 1, 0.09f), 1f);
    }
}

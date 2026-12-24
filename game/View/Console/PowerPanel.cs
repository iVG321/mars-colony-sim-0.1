using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>
/// The Power tab: HALE-9's one line on what went wrong, then who makes and who wants how much beside what helps (rows with buttons), then the
/// columns by priority. Nothing but layout: every word and number is Deck.PowerNow's. Where the window is too low for all of it, the columns by
/// priority give way first, and a key on the line switches to them.
/// </summary>
public sealed partial class PowerPanel : Control
{
    /// <summary>A building's row, or a row's button ("press:" + its press).</summary>
    public event Action<string>? Picked;
    public event Action<string>? KeyPressed;
    public bool Small { get; set; }

    readonly DeckColumns _sides = new(), _bands = new();
    readonly NeedsList _helps = new() { OneColumn = true };
    readonly Button _swap = new() { FocusMode = FocusModeEnum.None, Visible = false };
    PowerCard? _card;
    bool _byBand;   // no room for both: the player looks at the columns by priority
    const float Gap = 18, MidGap = 8, HelpHeadH = 17, SidesShare = 0.52f, SwapW = 96;

    float LineH => Small ? 17 : 19;
    int FontSize => Small ? 13 : 15;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Pass;
        AddChild(_sides); AddChild(_bands); AddChild(_helps); AddChild(_swap);
        _swap.AddThemeFontSizeOverride("font_size", 12);
        _swap.Pressed += () => { _byBand = !_byBand; Arrange(); };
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

    IReadOnlyList<string> Words(float w) => _card == null ? Array.Empty<string>() : MetalPaint.Wrap(MetalPaint.Face, _card.Line, FontSize, w - 14 - SwapW - 8, 3);

    float SidesW(float w) => _card is { Helps.Count: 0 } ? w : Mathf.Floor(w * SidesShare);
    float HelpsW(float w) => w - SidesW(w) - Gap;

    float TopH(float w, float room) => Mathf.Max(_sides.WantFor(_card!.Sides, SidesW(w)), _card.Helps.Count == 0 ? 0 : HelpHeadH + _helps.WantFor(_card.Helps, HelpsW(w), Mathf.Max(60, room - HelpHeadH)));

    /// <summary>The height that shows all of it, up to the most there is.</summary>
    public float WantFor(PowerCard card, float w, float room)
    {
        _card = card;
        _sides.Small = _bands.Small = _helps.Small = Small;
        float line = Words(w).Count * LineH + 6;
        return Mathf.Min(room, line + TopH(w, room - line) + MidGap + _bands.WantFor(card.Bands, w));
    }

    void Arrange()
    {
        if (_card == null || Size.X < 100) return;
        _sides.Small = _bands.Small = _helps.Small = Small;
        float w = Size.X, y = Words(w).Count * LineH + 6;
        float top = Mathf.Min(TopH(w, Size.Y - y), Size.Y - y), left = Size.Y - y - top - MidGap;
        _sides.Position = new Vector2(0, y);
        _sides.Size = new Vector2(SidesW(w), top);
        _sides.Show(_card.Sides);
        bool both = left >= 40;
        if (both) _byBand = false;
        _swap.Visible = !both;
        _swap.Text = _byBand ? "What helps" : "By priority";
        _swap.TooltipText = _byBand ? "Back to who makes and who wants how much" : "Who goes dark first when power runs short";
        _swap.Position = new Vector2(w - SwapW, 0);
        _swap.Size = new Vector2(SwapW, 21);
        _sides.Visible = !_byBand;
        _helps.Visible = _card.Helps.Count > 0 && !_byBand;
        _helps.Position = new Vector2(SidesW(w) + Gap, y + HelpHeadH);
        _helps.Size = new Vector2(HelpsW(w), Mathf.Max(0, top - HelpHeadH));
        _helps.Show(_card.Helps);
        _bands.Visible = both || _byBand;
        _bands.Position = new Vector2(0, _byBand ? y : y + top + MidGap);
        _bands.Size = new Vector2(w, _byBand ? Size.Y - y : Mathf.Max(0, left));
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
        if (_bands.Visible && !_byBand) DrawLine(new Vector2(0, _bands.Position.Y - MidGap / 2), new Vector2(Size.X, _bands.Position.Y - MidGap / 2), new Color(1, 1, 1, 0.09f), 1f);
    }
}

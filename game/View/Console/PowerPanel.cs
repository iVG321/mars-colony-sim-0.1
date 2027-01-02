using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>
/// The Power tab: the power switch of the whole base with how long the battery lasts under it, beside it HALE-9's one line on what went wrong, then who makes and who wants how much beside what helps (rows with buttons), then the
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
    readonly BaseSwitch _switch = new();
    PowerCard? _card;
    const float Gap = 18, MidGap = 8, HelpHeadH = 17, SidesShare = 0.52f;

    float LineH => Small ? 17 : 19;
    int FontSize => Small ? 13 : 15;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Pass;
        AddChild(_sides); AddChild(_bands); AddChild(_helps); AddChild(_switch);
        _switch.Put += id => KeyPressed?.Invoke(id);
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

    IReadOnlyList<string> Words(float w) => _card == null ? Array.Empty<string>() : MetalPaint.Wrap(MetalPaint.Face, _card.Line, FontSize, w - _switch.Wide - SwitchGap - 14, 4);
    const float SwitchGap = 16;
    /// <summary>The line under the switch, and where its second half stands when both do not fit beside each other.</summary>
    (float High, float MoreX) LastsAt(float w)
    {
        if (_card is not { } c) return (0, 0);
        float line = MetalPaint.Bold.GetStringSize(c.Switch.Line, HorizontalAlignment.Left, -1, FontSize).X + 24, more = MetalPaint.Face.GetStringSize(c.Switch.More, HorizontalAlignment.Left, -1, FontSize - 1).X;
        return c.Switch.More.Length == 0 || line + more <= w ? (LineH + 6, line) : (2 * LineH + 6, 0);
    }
    /// <summary>The switch, the line beside it, and the one under it.</summary>
    float HeadH(float w) => Mathf.Max(_switch.High + 4, Words(w).Count * LineH + 2) + 3 + LastsAt(w).High;

    float SidesW(float w) => _card is { Helps.Count: 0 } ? w : Mathf.Floor(w * SidesShare);
    float HelpsW(float w) => w - SidesW(w) - Gap;

    float TopH(float w) => Mathf.Max(_sides.WantFor(_card!.Sides, SidesW(w)), _card.Helps.Count == 0 ? 0 : HelpHeadH + _helps.WantFor(_card.Helps, HelpsW(w), 2000));

    /// <summary>As much of a height as whole rows of makers and wanters fill.</summary>
    public float WholeLines(float high, float w) => HeadH(w) is var y && high > y + 40 ? y + _sides.WholeLines(high - y) : high;
    public float RowHigh => _sides.RowHigh;

    /// <summary>The height that shows all of it.</summary>
    public float WantFor(PowerCard card, float w)
    {
        _card = card;
        _sides.Small = _bands.Small = _helps.Small = _switch.Small = Small;
        return HeadH(w) + TopH(w) + MidGap + _bands.WantFor(card.Bands, w);
    }

    void Arrange()
    {
        if (_card == null || Size.X < 100) return;
        _sides.Small = _bands.Small = _helps.Small = _switch.Small = Small;
        float w = Size.X, y = HeadH(w);
        _switch.Position = new Vector2(4, 4);
        _switch.Size = new Vector2(_switch.Wide, _switch.High);
        _switch.Show(_card.Switch);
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
        float x0 = _switch.Wide + SwitchGap, y = LineH - 2;
        var ink = MetalPaint.ToneInk(_card.Tone, MetalPaint.Ink);
        var lines = Words(Size.X);
        DrawRect(new Rect2(x0, 4, 3, lines.Count * LineH - 2), ink);
        foreach (var line in lines) { MetalPaint.Text(this, MetalPaint.Face, new Vector2(x0 + 10, y), line, FontSize, MetalPaint.Ink); y += LineH; }
        // how long the battery lasts where the switch stands
        var (high, moreX) = LastsAt(Size.X);
        float under = HeadH(Size.X) - high + LineH - 3;
        string lasts = _switch.Turning ? "Working it out…" : _card.Switch.Line;
        SwitchPaint.Jewel(this, new Vector2(11, under - FontSize * 0.34f), 4.5f, MetalPaint.ToneInk(_card.Switch.Tone, MetalPaint.Ink));
        MetalPaint.Text(this, MetalPaint.Bold, new Vector2(22, under), lasts, FontSize, MetalPaint.ToneInk(_card.Switch.Tone, MetalPaint.Ink));
        if (!_switch.Turning) MetalPaint.Text(this, MetalPaint.Face, moreX > 0 ? new Vector2(moreX + 10, under) : new Vector2(22, under + LineH), _card.Switch.More, FontSize - 1, MetalPaint.InkFaint);
        if (_helps.Visible)
        {
            MetalPaint.Text(this, MetalPaint.Caps, new Vector2(_helps.Position.X, _sides.Position.Y + 12), "WHAT HELPS", 11, MetalPaint.InkFaint);
            DrawLine(new Vector2(_helps.Position.X - Gap / 2, _sides.Position.Y + 2), new Vector2(_helps.Position.X - Gap / 2, _sides.Position.Y + _sides.Size.Y - 2), new Color(1, 1, 1, 0.09f), 1f);
        }
        DrawLine(new Vector2(0, _bands.Position.Y - MidGap / 2), new Vector2(Size.X, _bands.Position.Y - MidGap / 2), new Color(1, 1, 1, 0.09f), 1f);
    }
}

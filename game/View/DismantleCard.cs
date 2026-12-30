using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>
/// Before a building is taken apart: a card in the middle over a dim backdrop with the ways to do it side by side, each with what comes back, what it
/// costs and its own button, and under them what the colony does without it. Words and sums from Deck.Dismantle; Esc or Cancel closes it (press "").
/// </summary>
public sealed partial class DismantleCard : Control
{
    public event Action<string>? Pressed;
    readonly ConsoleWindow _win = new("", closes: false, padding: 16);
    readonly Label _lead = Words(14, MetalPaint.InkDim), _after = Words(14, MetalPaint.Ink);
    readonly HBoxContainer _ways = new();
    string _shown = "";
    float Way = 330;   // narrower with five of them side by side

    public bool Open => Visible;

    public override void _Ready()
    {
        Visible = false;
        MouseFilter = MouseFilterEnum.Stop;   // the world behind takes no clicks while it is up
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var dim = new ColorRect { Color = new Color(0, 0, 0, 0.35f), MouseFilter = MouseFilterEnum.Ignore };
        dim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(dim);
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);
        center.AddChild(_win);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 12);
        _win.Put(box);
        _ways.AddThemeConstantOverride("separation", 28);
        box.AddChild(_lead);
        box.AddChild(_ways);
        box.AddChild(new HSeparator());
        box.AddChild(_after);
        var foot = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        var no = new Button { Text = "Cancel", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(110, 34) };
        no.Pressed += () => Pressed?.Invoke("");
        foot.AddChild(no);
        box.AddChild(foot);
    }

    /// <summary>Show it, or bring it up to date while it is open (the stores fill, the what-if comes back).</summary>
    public void Show(DismantleOffer card)
    {
        _win.Title = card.Title;
        _win.TitleInk = MetalPaint.ToneInk(card.Tone, MetalPaint.Ink);
        Way = card.Choices.Count > 4 ? 255 : 330;
        float wide = card.Choices.Count * Way + (card.Choices.Count - 1) * 28;
        (_lead.Text, _lead.Visible, _lead.CustomMinimumSize) = (card.Lead, card.Lead.Length > 0, new Vector2(wide, 0));
        (_after.Text, _after.Visible, _after.CustomMinimumSize) = (card.After, card.After.Length > 0, new Vector2(wide, 0));
        string now = string.Join("|", card.Choices.Select(c => c.Press + string.Join(",", c.Rows.Select(r => $"{r.Left}{r.Right}{r.Tone}"))));
        if (now != _shown)
        {
            _shown = now;
            foreach (var c in _ways.GetChildren()) { _ways.RemoveChild(c); c.QueueFree(); }
            foreach (var c in card.Choices) _ways.AddChild(Column(c));
        }
        _win.Size = Vector2.Zero;
        Visible = true;
    }

    public void Close() => Visible = false;

    VBoxContainer Column(DismantleChoice c)
    {
        var col = new VBoxContainer { CustomMinimumSize = new Vector2(Way, 0) };
        col.AddThemeConstantOverride("separation", 5);
        col.AddChild(Text(c.Head, 18, MetalPaint.Teal));
        var blurb = Words(13, MetalPaint.InkDim);
        (blurb.Text, blurb.CustomMinimumSize) = (c.Blurb, new Vector2(Way, 0));
        col.AddChild(blurb);
        foreach (var r in c.Rows)
        {
            var row = new HBoxContainer { TooltipText = r.Tip, MouseFilter = MouseFilterEnum.Pass };
            var left = Text(r.Left, 15, MetalPaint.Ink);
            left.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.AddChild(left);
            row.AddChild(Text(r.Right, 15, MetalPaint.ToneInk(r.Tone, MetalPaint.InkDim)));
            col.AddChild(row);
        }
        col.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });   // the buttons line up
        var yes = new Button { Text = c.Verb, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 36) };
        yes.Pressed += () => Pressed?.Invoke(c.Press);
        col.AddChild(yes);
        return col;
    }

    static Label Text(string text, int size, Color ink)
    {
        var l = new Label { Text = text };
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", ink);
        return l;
    }

    static Label Words(int size, Color ink)
    {
        var l = Text("", size, ink);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return l;
    }
}

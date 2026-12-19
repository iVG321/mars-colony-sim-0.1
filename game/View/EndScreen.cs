using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>
/// The end screen when the colony dies: HALE-9's title, a line on the deaths, a row per colonist (who, when, where, of what; Advice
/// writes every word) and three buttons: look at the colony (closes it), restart the same start, back to the main menu. It decides
/// nothing; the session says what each button does.
/// </summary>
public sealed partial class EndScreen : Control
{
    public event Action? RestartPressed, MenuPressed;

    readonly Label _title = new();
    readonly Label _sub = new();
    readonly Label _summary = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart };
    readonly GridContainer _rows = new() { Columns = 4 };
    readonly Button _look = new() { Text = "Look at the colony", FocusMode = FocusModeEnum.None };
    readonly Button _restart = new() { Text = "Restart (same start)", FocusMode = FocusModeEnum.None };
    readonly Button _menu = new() { Text = "Main menu", FocusMode = FocusModeEnum.None };
    readonly StyleBoxFlat _style = new() { BgColor = new Color(0.07f, 0.08f, 0.1f, 0.97f), BorderColor = new Color(0.9f, 0.3f, 0.25f, 0.75f),
        ContentMarginLeft = 22, ContentMarginRight = 22, ContentMarginTop = 18, ContentMarginBottom = 18 };

    public bool Open => Visible;

    public override void _Ready()
    {
        Visible = false;
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var dim = new ColorRect { Color = new Color(0, 0, 0, 0.5f), MouseFilter = MouseFilterEnum.Ignore };
        dim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(dim);
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);
        var card = new PanelContainer { CustomMinimumSize = new Vector2(820, 0) };
        _style.SetBorderWidthAll(2);
        _style.SetCornerRadiusAll(8);
        _style.ShadowColor = new Color(0, 0, 0, 0.5f);
        _style.ShadowSize = 22;
        card.AddThemeStyleboxOverride("panel", _style);
        center.AddChild(card);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        card.AddChild(box);
        _title.AddThemeFontSizeOverride("font_size", 24);
        _title.AddThemeColorOverride("font_color", MetalPaint.ToneInk(Tone.Critical, MetalPaint.Ink));
        box.AddChild(_title);
        _sub.AddThemeFontSizeOverride("font_size", 11);
        _sub.AddThemeColorOverride("font_color", MetalPaint.InkFaint);
        box.AddChild(_sub);
        _summary.AddThemeFontSizeOverride("font_size", 15);
        _summary.CustomMinimumSize = new Vector2(820, 0);
        box.AddChild(_summary);
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(820, 0), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _rows.AddThemeConstantOverride("h_separation", 22);
        _rows.AddThemeConstantOverride("v_separation", 6);
        scroll.AddChild(_rows);
        box.AddChild(scroll);
        _scroll = scroll;
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        row.AddThemeConstantOverride("separation", 10);
        row.AddChild(_look);
        row.AddChild(_restart);
        row.AddChild(_menu);
        box.AddChild(row);
        _look.Pressed += () => Visible = false;
        _restart.Pressed += () => RestartPressed?.Invoke();
        _menu.Pressed += () => MenuPressed?.Invoke();
    }

    ScrollContainer? _scroll;

    public void Show(EndCard card)
    {
        _title.Text = card.Title;
        _sub.Text = card.Sub;
        _summary.Text = card.Summary;
        foreach (var c in _rows.GetChildren()) c.QueueFree();
        foreach (var r in card.Rows.Take(200))
        {
            Cell(r.Name, MetalPaint.Ink, 15);
            Cell(r.When, MetalPaint.InkDim, 14);
            Cell(r.Where, MetalPaint.InkDim, 14);
            Cell(r.Why, MetalPaint.ToneInk(Tone.Warning, MetalPaint.Ink), 14);
        }
        if (card.Rows.Count > 200) Cell($"+{card.Rows.Count - 200} more", MetalPaint.InkFaint, 13);
        if (_scroll != null) _scroll.CustomMinimumSize = new Vector2(820, Math.Min(420, 26 * card.Rows.Count + 6));
        Visible = true;
    }

    void Cell(string text, Color ink, int size)
    {
        var l = new Label { Text = text };
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", ink);
        _rows.AddChild(l);
    }
}

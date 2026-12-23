using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>
/// The end screen when the colony dies: HALE-9's title, a line on the deaths, a row per colonist (who, when, where, of what; Advice
/// writes every word) and three buttons: look at the colony (closes it), restart the same start, back to the main menu. It decides
/// nothing; the session says what each button does.
/// </summary>
public sealed partial class EndScreen : Control
{
    public event Action? RestartPressed, MenuPressed, AlbumPressed;
    /// <summary>The album's best, under the summary: what it was like. Set by the session before Show; null: no album.</summary>
    public PrintRow? Prints;

    readonly ConsoleWindow _win = new("", closes: false, padding: 18) { TitleInk = MetalPaint.Red };
    readonly Label _summary = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart };
    readonly GridContainer _rows = new() { Columns = 4 };
    readonly Button _album = new() { Text = "Open the album", FocusMode = FocusModeEnum.None };
    readonly Button _look = new() { Text = "Look at the colony", FocusMode = FocusModeEnum.None };
    readonly Button _restart = new() { Text = "Start again", FocusMode = FocusModeEnum.None };
    readonly Button _menu = new() { Text = "Main menu", FocusMode = FocusModeEnum.None };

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
        center.AddChild(_win);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        _win.Put(box);
        _summary.AddThemeFontSizeOverride("font_size", 15);
        _summary.CustomMinimumSize = new Vector2(820, 0);
        box.AddChild(_summary);
        _box = box;
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(820, 0), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _rows.AddThemeConstantOverride("h_separation", 22);
        _rows.AddThemeConstantOverride("v_separation", 6);
        scroll.AddChild(_rows);
        box.AddChild(scroll);
        _scroll = scroll;
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        row.AddThemeConstantOverride("separation", 10);
        foreach (var b in new[] { _album, _look, _restart, _menu }) b.CustomMinimumSize = new Vector2(150, 34);
        row.AddChild(_album);
        row.AddChild(_look);
        row.AddChild(_restart);
        row.AddChild(_menu);
        box.AddChild(row);
        _album.Pressed += () => AlbumPressed?.Invoke();
        _look.Pressed += () => Visible = false;
        _restart.Pressed += () => RestartPressed?.Invoke();
        _menu.Pressed += () => MenuPressed?.Invoke();
    }

    ScrollContainer? _scroll;
    VBoxContainer? _box;

    public void Show(EndCard card)
    {
        _win.Title = card.Title;
        _win.Note = card.Sub;
        _summary.Text = card.Summary;
        _album.Visible = Prints is { Visible: true };
        if (Prints != null && Prints.GetParent() == null) { _box!.AddChild(Prints); _box.MoveChild(Prints, 1); }
        foreach (var c in _rows.GetChildren()) c.QueueFree();
        foreach (var r in card.Rows.Take(200))
        {
            Cell(r.Name, MetalPaint.Ink, 15);
            Cell(r.When, MetalPaint.InkDim, 14);
            Cell(r.Where, MetalPaint.InkDim, 14);
            Cell(r.Why, MetalPaint.ToneInk(Tone.Warning, MetalPaint.Ink), 14);
        }
        if (card.Rows.Count > 200) Cell($"+{card.Rows.Count - 200} more", MetalPaint.InkFaint, 13);
        if (_scroll != null) _scroll.CustomMinimumSize = new Vector2(820, Math.Min(Prints is { Visible: true } ? 290 : 420, 26 * card.Rows.Count + 6));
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

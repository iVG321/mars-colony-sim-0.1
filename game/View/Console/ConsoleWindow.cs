namespace MarsColony.View;

/// <summary>
/// A window in the console's own metal: a bevelled plate with a title band, rivets, and dark glass that holds the content. Every card that
/// opens over the world (tech map, the full card, keys, confirm, end screen, menus) sits in one, so they all look like one machine. It grows
/// with its content as any container does; it draws itself only when its size or title changes.
/// </summary>
public sealed partial class ConsoleWindow : MarginContainer
{
    public event Action? CloseWanted;

    const int Rim = 9, Head = 40;
    readonly MarginContainer _pad = new() { MouseFilter = MouseFilterEnum.Ignore };
    readonly Button _close = new() { Text = "Close", FocusMode = FocusModeEnum.None, TopLevel = false };
    string _title = "", _note = "";
    Color _ink = MetalPaint.Teal;
    readonly int _padding;

    public ConsoleWindow(string title, bool closes, int padding = 14)
    {
        _title = title;
        _padding = padding;
        _close.Visible = closes;
    }

    /// <summary>What the window holds: one control, laid out inside the glass.</summary>
    public void Put(Control content) => _pad.AddChild(content);

    public string Title { get => _title; set { if (_title == value) return; _title = value; QueueRedraw(); } }
    /// <summary>Small words at the right end of the title band.</summary>
    public string Note { get => _note; set { if (_note == value) return; _note = value; QueueRedraw(); } }
    public Color TitleInk { get => _ink; set { if (_ink == value) return; _ink = value; QueueRedraw(); } }
    public string CloseTip { set => _close.TooltipText = value; }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        TextureRepeat = TextureRepeatEnum.Enabled;
        AddThemeConstantOverride("margin_left", Rim);
        AddThemeConstantOverride("margin_right", Rim);
        AddThemeConstantOverride("margin_top", Head);
        AddThemeConstantOverride("margin_bottom", Rim);
        _pad.AddThemeConstantOverride("margin_left", _padding);
        _pad.AddThemeConstantOverride("margin_right", _padding);
        _pad.AddThemeConstantOverride("margin_top", _padding - 2);
        _pad.AddThemeConstantOverride("margin_bottom", _padding);
        AddChild(_pad);
        // the close key sits on the title band, outside the content's box
        var over = new Control { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(over);
        _close.Pressed += () => CloseWanted?.Invoke();
        over.AddChild(_close);
        over.Resized += () => { _close.Size = new Vector2(62, 26); _close.Position = new Vector2(over.Size.X - 66, 7 - Head); };
        Resized += QueueRedraw;
    }

    public override void _Draw()
    {
        var all = new Rect2(Vector2.Zero, Size);
        for (int i = 1; i <= 4; i++) DrawRect(all.Grow(i * 3), new Color(0, 0, 0, 0.11f));
        MetalPaint.Plate(this, MetalPaint.Chamfer(all, 9), MetalPaint.SteelDark.Lightened(0.06f));
        MetalPaint.Inset(this, new Rect2(Rim, Head, Size.X - 2 * Rim, Size.Y - Head - Rim));
        MetalPaint.Rivet(this, new Vector2(15, Head / 2f), 3f);
        float right = Size.X - (_close.Visible ? 88 : 30);
        MetalPaint.Rivet(this, new Vector2(Size.X - (_close.Visible ? 86 : 15), Head / 2f), 3f);
        float x = MetalPaint.Text(this, MetalPaint.Bold, new Vector2(28, 27), MetalPaint.Fit(MetalPaint.Bold, _title, 18, right - 40), 18, _ink);
        if (_note.Length > 0)
        {
            string note = MetalPaint.Fit(MetalPaint.Face, _note, 14, right - x - 30);
            MetalPaint.Text(this, MetalPaint.Face, new Vector2(right - 12 - MetalPaint.Width(MetalPaint.Face, note, 14), 26), note, 14, MetalPaint.InkDim);
        }
    }
}

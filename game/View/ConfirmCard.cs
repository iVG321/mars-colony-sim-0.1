using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>
/// The one confirm: a card in the middle of the screen over a dim backdrop, a title, the words (Advice writes them) and two buttons. It
/// decides nothing: the caller says what Yes does. Esc or Cancel closes it; the words can change while it is open (a what-if arriving).
/// </summary>
public sealed partial class ConfirmCard : Control
{
    public event Action? Confirmed;

    readonly ConsoleWindow _win = new("", closes: false, padding: 16);
    readonly Label _body = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart };
    readonly Button _yes = new() { FocusMode = FocusModeEnum.None };
    readonly Button _no = new() { Text = "Cancel", FocusMode = FocusModeEnum.None };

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
        box.AddThemeConstantOverride("separation", 10);
        _win.Put(box);
        _body.AddThemeFontSizeOverride("font_size", 15);
        _body.AddThemeColorOverride("font_color", MetalPaint.Ink);
        _body.CustomMinimumSize = new Vector2(460, 0);
        box.AddChild(_body);
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        row.AddThemeConstantOverride("separation", 10);
        _no.CustomMinimumSize = new Vector2(110, 34); _yes.CustomMinimumSize = new Vector2(130, 34);
        row.AddChild(_no);
        row.AddChild(_yes);
        box.AddChild(row);
        _no.Pressed += Close;
        _yes.Pressed += () => { Close(); Confirmed?.Invoke(); };
    }

    public void Show(string title, string body, Tone tone, string yes)
    {
        _win.Title = title;
        _yes.Text = yes;
        Words(body, tone);
        Visible = true;
    }

    /// <summary>New words while it is open (the what-if came back).</summary>
    public void Words(string body, Tone tone)
    {
        _body.Text = body;
        _win.TitleInk = MetalPaint.ToneInk(tone, MetalPaint.Ink);
    }

    public void Close() => Visible = false;
}

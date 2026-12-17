using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>
/// The one confirm: a card in the middle of the screen over a dim backdrop, a title, the words (Advice writes them) and two buttons. It
/// decides nothing: the caller says what Yes does. Esc or Cancel closes it; the words can change while it is open (a what-if arriving).
/// </summary>
public sealed partial class ConfirmCard : Control
{
    public event Action? Confirmed;

    readonly Label _title = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart };
    readonly Label _body = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart };
    readonly Button _yes = new() { FocusMode = FocusModeEnum.None };
    readonly Button _no = new() { Text = "Cancel", FocusMode = FocusModeEnum.None };
    readonly StyleBoxFlat _style = new() { BgColor = new Color(0.07f, 0.1f, 0.14f, 0.97f), BorderColor = new Color(0.55f, 0.65f, 0.75f, 0.35f),
        ContentMarginLeft = 18, ContentMarginRight = 18, ContentMarginTop = 14, ContentMarginBottom = 14 };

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
        var card = new PanelContainer { CustomMinimumSize = new Vector2(460, 0) };
        _style.SetBorderWidthAll(1);
        _style.SetCornerRadiusAll(8);
        _style.ShadowColor = new Color(0, 0, 0, 0.45f);
        _style.ShadowSize = 18;
        card.AddThemeStyleboxOverride("panel", _style);
        center.AddChild(card);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        card.AddChild(box);
        _title.AddThemeFontSizeOverride("font_size", 19);
        _title.CustomMinimumSize = new Vector2(460, 0);
        box.AddChild(_title);
        _body.AddThemeFontSizeOverride("font_size", 15);
        _body.AddThemeColorOverride("font_color", MetalPaint.InkDim);
        _body.CustomMinimumSize = new Vector2(460, 0);
        box.AddChild(_body);
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        row.AddThemeConstantOverride("separation", 10);
        row.AddChild(_no);
        row.AddChild(_yes);
        box.AddChild(row);
        _no.Pressed += Close;
        _yes.Pressed += () => { Close(); Confirmed?.Invoke(); };
    }

    public void Show(string title, string body, Tone tone, string yes)
    {
        _title.Text = title;
        _yes.Text = yes;
        Words(body, tone);
        Visible = true;
    }

    /// <summary>New words while it is open (the what-if came back).</summary>
    public void Words(string body, Tone tone)
    {
        _body.Text = body;
        var ink = MetalPaint.ToneInk(tone, MetalPaint.Ink);
        _title.AddThemeColorOverride("font_color", ink);
        _style.BorderColor = tone >= Tone.Warning ? new Color(ink, 0.7f) : new Color(0.55f, 0.65f, 0.75f, 0.35f);
    }

    public void Close() => Visible = false;
}

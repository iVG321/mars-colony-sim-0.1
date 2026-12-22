namespace MarsColony.View;

/// <summary>
/// The first shot of a new colony: low over the plain with the base small in the morning, down and round to the view the game is played in,
/// a few words on the way. The clock runs under it. Any key or click ends it at once.
/// </summary>
public sealed partial class Opening : CanvasLayer
{
    const float LastsS = 11, FarTimes = 2.6f, FromPitchDeg = 5, FromTurnDeg = 62, WordsInS = 0.9f;

    readonly CameraRig _rig;
    readonly Hud _hud;
    readonly (float At, float Till, string Text, int Size)[] _lines;
    readonly Label _words = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
    readonly Vector3 _focus;
    readonly float _distance;
    float _t;

    public bool Playing { get; private set; } = true;

    public Opening(CameraRig rig, Hud hud, string[] crew)
    {
        _rig = rig; _hud = hud;
        _focus = rig.Focus; _distance = rig.Distance;
        string who = crew.Length > 1 && crew.Length <= 6 ? string.Join(", ", crew[..^1]) + " and " + crew[^1] : $"{crew.Length} people";
        _lines =
        [
            (0.6f, 3.4f, "Sol 0", 54),
            (3.8f, 7.2f, $"{who}.\nOne small base, and no ship home for two years.", 26),
            (7.6f, 10.6f, "Everything that keeps them alive is running.\nKeep it running.", 26),
        ];
    }

    public override void _Ready()
    {
        Layer = 40;
        _hud.Visible = false;
        _rig.Frozen = true;
        _words.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
        _words.OffsetTop = -210; _words.OffsetBottom = -90;
        _words.HorizontalAlignment = HorizontalAlignment.Center;
        _words.VerticalAlignment = VerticalAlignment.Center;
        _words.AddThemeFontOverride("font", MetalPaint.Bold);
        _words.AddThemeColorOverride("font_color", new Color(0.98f, 0.95f, 0.91f));
        _words.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.75f));
        _words.AddThemeConstantOverride("shadow_outline_size", 10);
        AddChild(_words);
        Move(0);
    }

    /// <summary>Once a frame, before the rest of the view asks the camera anything.</summary>
    public void Move(double delta)
    {
        if (!Playing) return;
        _t += Mathf.Min((float)delta, 0.1f);   // a slow first frame does not skip the start
        if (_t >= LastsS) { End(); return; }
        float k = _t / LastsS;
        k = k * k * k * (k * (6 * k - 15) + 10);   // still at both ends
        float far = Mathf.Pow(FarTimes, 1 - k);
        _rig.Glide(_focus, _distance * far, CameraRig.IsoYawDeg - FromTurnDeg * (1 - k), Mathf.Lerp(FromPitchDeg, IsoPitchDeg, k));
        _words.Modulate = Colors.Transparent;
        foreach (var (at, till, text, size) in _lines)
        {
            if (_t < at || _t > till) continue;
            if (_words.Text != text) { _words.Text = text; _words.AddThemeFontSizeOverride("font_size", size); }
            _words.Modulate = new Color(1, 1, 1, Mathf.Min(Mathf.SmoothStep(0, WordsInS, _t - at), Mathf.SmoothStep(0, WordsInS * 0.7f, till - _t)));
        }
    }
    const float IsoPitchDeg = 35.264f;

    void End()
    {
        Playing = false;
        _rig.Glide(_focus, _distance, CameraRig.IsoYawDeg, IsoPitchDeg);
        _rig.UsePreset(0);
        _rig.Frozen = false;
        _hud.Visible = true;
        Visible = false;
    }

    public override void _Input(InputEvent e)
    {
        if (!Playing || e is not (InputEventKey { Pressed: true } or InputEventMouseButton { Pressed: true })) return;
        End();
        GetViewport().SetInputAsHandled();
    }
}

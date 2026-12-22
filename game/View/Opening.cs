namespace MarsColony.View;

/// <summary>
/// The first shot of a new colony: the base close and low at first light, then up and round to the view the game is played in while the
/// morning comes up, a few words on the way. The clock runs under it. Any key or click ends it at once.
/// </summary>
public sealed partial class Opening : CanvasLayer
{
    const float LastsS = 12, FadeS = 1.4f, WordsInS = 0.9f, FirstLightDeg = 2f, RoofsOffAt = 0.72f;

    readonly CameraRig _rig;
    readonly Hud _hud;
    readonly (float At, float Till, string Text, int Size)[] _lines;
    readonly Label _words = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
    readonly ColorRect _black = new() { Color = Colors.Black, MouseFilter = Control.MouseFilterEnum.Ignore };
    readonly WorldLayer _world;
    readonly (Vector3 Focus, float DistanceM, float YawDeg, float PitchDeg) _from;
    readonly Vector3 _focus;
    readonly float _distance;
    float _t;

    public bool Playing { get; private set; } = true;
    /// <summary>The roofs stay on till the camera is nearly there; then they come off and the crew are at work inside.</summary>
    public bool RoofsOn => Playing && _t < LastsS * RoofsOffAt;

    public Opening(CameraRig rig, Hud hud, WorldLayer world, (Vector3 Focus, float DistanceM, float YawDeg, float PitchDeg) from, string[] crew)
    {
        _rig = rig; _hud = hud; _world = world; _from = @from with { DistanceM = from.DistanceM * rig.Distance / rig.ViewDistance };
        _focus = rig.Focus; _distance = rig.Distance;
        string who = crew.Length > 1 && crew.Length <= 6 ? string.Join(", ", crew[..^1]) + " and " + crew[^1] : $"{crew.Length} people";
        _lines =
        [
            (1.2f, 3.8f, "Sol 0", 54),
            (4.2f, 7.8f, $"{who}.\nOne small base, and no ship home for two years.", 26),
            (8.2f, 11.4f, "Everything that keeps them alive is running.\nKeep it running.", 26),
        ];
    }

    public override void _Ready()
    {
        Layer = 40;
        _hud.Visible = false;
        _rig.Frozen = true;
        _black.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_black);
        _words.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
        _words.OffsetTop = -210; _words.OffsetBottom = -90;
        _words.HorizontalAlignment = HorizontalAlignment.Center;
        _words.VerticalAlignment = VerticalAlignment.Center;
        _words.AddThemeFontOverride("font", MetalPaint.Bold);
        _words.AddThemeColorOverride("font_color", new Color(0.98f, 0.95f, 0.91f));
        _words.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.75f));
        _words.AddThemeConstantOverride("shadow_outline_size", 10);
        AddChild(_words);
    }

    /// <summary>Once a frame, before the rest of the view asks the camera anything.</summary>
    public void Move(double delta, float sunElevationDeg, float sunAzimuthDeg)
    {
        if (!Playing) return;
        _t += Mathf.Min((float)delta, 0.1f);   // a slow first frame does not skip the start
        if (_t >= LastsS) { End(); return; }
        float k = _t / LastsS;
        k = k * k * k * (k * (6 * k - 15) + 10);   // still at both ends
        _rig.Glide(_from.Focus.Lerp(_focus, k), _from.DistanceM * Mathf.Pow(_distance / _from.DistanceM, k),
            Mathf.Lerp(_from.YawDeg, CameraRig.IsoYawDeg, k), Mathf.Lerp(_from.PitchDeg, IsoPitchDeg, k));
        _world.Posed = (Mathf.Lerp(Mathf.Min(FirstLightDeg, sunElevationDeg), sunElevationDeg, k), sunAzimuthDeg);
        _black.Color = new Color(0, 0, 0, 1 - Mathf.SmoothStep(0, FadeS, _t));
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
        _world.Posed = null;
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

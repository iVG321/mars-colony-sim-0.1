namespace MarsColony.View;

/// <summary>An orbit camera: WASD / arrows pan, Q and E turn, the wheel zooms (eased, towards the spot under the mouse), Alt + wheel tilts,
/// middle-drag pans (the right button only gives orders, as in the old game). Tab steps through the old game's two views (isometric, top-down) through the old game's
/// narrow lens, keeping the spot and the ground width on screen. Follow: the focus eases after a moving point (a colonist) until the player pans.</summary>
public sealed partial class CameraRig : Node3D
{
    public Camera3D Camera { get; private set; } = null!;
    public Vector3 Focus = Vector3.Zero;
    public float Yaw = Mathf.DegToRad(-30f), Pitch = Mathf.DegToRad(38f), Distance = 55f;
    public float MinDistance = 4f, MaxDistance = 2500f;
    /// <summary>The free lens (start framings, --cam shots, card pictures) and the old game's narrow lens its presets used (V2 Spec 3).</summary>
    public const float FreeFovDeg = 50f, PresetFovDeg = 25f;
    /// <summary>The isometric view looks in from the south-west, so north is away from the player: up in top-down and the minimap, up
    /// and to the left here. The models face that way too (doors and portholes on the south side). This view draws sim y as -z, and
    /// yaw 0 looks from the south. Do not copy the old game's yaw: it drew sim y as +z, which mirrors the map.</summary>
    public const float IsoYawDeg = -45f, IsoPitchDeg = 35.264f;
    /// <summary>The old game's two views, same order and key (Tab): isometric (atan(1/√2) elevation) first, then straight down.</summary>
    static readonly (string Name, float PitchDeg, float YawDeg)[] Presets = { ("isometric", IsoPitchDeg, IsoYawDeg), ("top-down", 90f, 0f) };
    /// <summary>A building is being placed: Q, E and Ctrl + wheel turn it, not the camera (the old game's keys). Steps are + for clockwise.</summary>
    public Func<bool>? Turning { get; set; }
    public Action<int>? Turn { get; set; }
    bool OnGhost => Turning?.Invoke() == true;

    /// <summary>Q and E in the isometric view: a quarter turn a tap, so the view stays square on the map.</summary>
    const float IsoTurnDeg = 90f;
    /// <summary>The preset on screen, or -1 for a free framing (turned, tilted or framed by a shot).</summary>
    public int Preset { get; private set; } = -1;
    public string PresetName => Preset >= 0 ? Presets[Preset].Name : "free";
    const float TiltStepDeg = 3f, MinPitchDeg = 8f, MaxPitchDeg = 90f;
    /// <summary>One wheel notch: a fifth closer (or further). A fine wheel or a touchpad sends parts of a notch.</summary>
    const float NotchStep = 0.8f;
    /// <summary>Under a menu: keys and the mouse do nothing.</summary>
    public bool Frozen;
    /// <summary>Where the camera follows (world), or null. Panning lets go.</summary>
    public Func<Vector3?>? Follow;
    /// <summary>The map in scene metres (x, z): the spot looked at stays on it (data/camera.json). Empty: no limit.</summary>
    Rect2 _map;
    float _margin, _give, _return, _insetFrom, _inset, _panSpeed = 0.9f, _ramp, _glide;
    /// <summary>How fast the held keys carry the camera, screen right and down, 1 at full speed: it takes a moment to get there and to let go.</summary>
    Vector2 _pan;
    /// <summary>The hand's movement still to be made (screen pixels): what came in one frame is spread evenly over the next few (pan_even_s).
    /// Frames are shown evenly but do not begin evenly: with the graphics card half asleep they start 8 and 25 ms apart in turns, so one gets
    /// three times the hand's movement of the next, and moving the camera by just that makes the ground jerk under a steady hand.</summary>
    readonly List<(Vector2 Part, int Left)> _owed = new();
    Vector2 _hand;
    float _even, _beat = 1f / 60;
    const float BeatEase = 0.1f;   // how quickly the usual length of a frame follows the last one
    public void Keep(Rect2 map, string dataDir)
    {
        using var doc = System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(dataDir, "camera.json")));
        float F(string key) => doc.RootElement.GetProperty(key).GetProperty("value").GetSingle();
        (_margin, _give, _return) = (F("pan_margin_m"), F("pan_give_m"), F("pan_return_per_s"));
        (_insetFrom, _inset) = (F("pan_inset_from_m"), F("pan_inset_per_m"));
        (_panSpeed, _ramp, _glide, _even) = (F("pan_speed_per_s"), F("pan_ramp_s"), F("pan_glide_s"), F("pan_even_s"));
        _map = map;
    }

    /// <summary>The further out, the further from the map's edge the spot looked at stays (all the way out: the middle), so
    /// the land past the edge never fills the screen. Past the limit the focus gives a little and springs back; keys, drag,
    /// wheel, minimap and follow all end up here.</summary>
    void HoldOnMap(float dt)
    {
        if (!_map.HasArea()) return;
        float inset = Mathf.Max(0, ViewDistance - _insetFrom) * _inset;
        float Held(float v, float lo, float hi)
        {
            float mid = (lo + hi) / 2, half = Mathf.Max(0, (hi - lo) / 2 - inset);
            float edge = Mathf.Clamp(v, mid - half, mid + half), over = Mathf.Clamp(v - edge, -_give, _give);
            return edge + over * Mathf.Exp(-_return * dt);
        }
        Focus.X = Held(Focus.X, _map.Position.X - _margin, _map.End.X + _margin);
        Focus.Z = Held(Focus.Z, _map.Position.Y - _margin, _map.End.Y + _margin);
    }

    float _wantDistance = 55f;
    /// <summary>The ground's height at a scene point (x, z): the focus rides on it, eased, and the lens never goes under it.</summary>
    public Func<float, float, float>? Ground;
    float _groundY = float.NaN;
    Vector3 _zoomAt;      // the ground under the mouse when the wheel turned
    bool _zoomToward;

    public override void _Ready()
    {
        Camera = new Camera3D { Fov = FreeFovDeg, Near = 0.1f, Far = 30000f };
        AddChild(Camera);
        Place();
    }

    /// <summary>A slow camera move (the start menu, the opening shot): placed as told, the lens left alone.</summary>
    public void Glide(Vector3 focus, float distance, float yawDeg, float pitchDeg)
    {
        Focus = focus; Distance = _wantDistance = distance; Yaw = Mathf.DegToRad(yawDeg); Pitch = Mathf.DegToRad(pitchDeg);
        Preset = -1;
        Place();
    }

    public void Frame(Vector3 focus, float distance, float yawDeg, float pitchDeg)
    {
        Focus = focus; Distance = _wantDistance = distance; Yaw = Mathf.DegToRad(yawDeg); Pitch = Mathf.DegToRad(pitchDeg);
        Preset = -1;
        SetLens(FreeFovDeg);
        Place();
    }

    /// <summary>Another lens for a framed shot, the same ground width on screen.</summary>
    public void Lens(float fovDeg)
    {
        SetLens(fovDeg);
        Place();
    }

    /// <summary>The distance the free lens would need for the same ground width on screen: haze and labels go by this, so the
    /// narrow preset lens (which stands further back) shows them as the free one does at the same zoom.</summary>
    public float ViewDistance => Camera == null ? Distance : Distance * Mathf.Tan(Mathf.DegToRad(Camera.Fov) / 2) / Mathf.Tan(Mathf.DegToRad(FreeFovDeg) / 2);

    /// <summary>How far the lens stands over the ground at the middle of the picture (m).</summary>
    public float HighM => Camera.GlobalPosition.Y - (float.IsNaN(_groundY) ? 0 : _groundY);

    /// <summary>Jump to a distance (no easing back to an old wheel target).</summary>
    public void ZoomTo(float distance) { Distance = _wantDistance = Mathf.Clamp(distance, MinDistance, MaxDistance); Place(); }

    /// <summary>Tab: the next of the old game's views, on the same spot with the same ground width on screen.</summary>
    public void NextPreset() => UsePreset((Preset + 1) % Presets.Length);

    public void UsePreset(int i)
    {
        Preset = Math.Clamp(i, 0, Presets.Length - 1);
        Pitch = Mathf.DegToRad(Presets[Preset].PitchDeg);
        Yaw = Mathf.DegToRad(Presets[Preset].YawDeg);
        SetLens(PresetFovDeg);
        Place();
    }

    /// <summary>Change the lens and keep the ground width on screen: the distance (and its limits) scale with 1/tan(fov/2).</summary>
    void SetLens(float fovDeg)
    {
        if (Camera == null || Mathf.IsEqualApprox(Camera.Fov, fovDeg)) return;
        float k = Mathf.Tan(Mathf.DegToRad(Camera.Fov) / 2) / Mathf.Tan(Mathf.DegToRad(fovDeg) / 2);
        Camera.Fov = fovDeg;
        Distance *= k; _wantDistance *= k; MinDistance *= k; MaxDistance *= k;
    }

    /// <summary>How long ago (s) the player last moved the view, by drag, key or wheel. Following somebody is not that.</summary>
    public double StillS { get; private set; } = double.MaxValue;

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        var (yaw, wide) = (Yaw, Distance);
        StillS += delta;
        if (Frozen) { _pan = _hand = Vector2.Zero; _owed.Clear(); Place(); return; }
        var move = Vector2.Zero;
        bool typing = GetViewport().GuiGetFocusOwner() is LineEdit;   // the build menu's search: its letters are no steering
        if (!typing)
        {
            if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) move.Y -= 1;
            if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) move.Y += 1;
            if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) move.X -= 1;
            if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) move.X += 1;
        }
        if (move != Vector2.Zero) Follow = null;
        else if (Follow != null) _pan = Vector2.Zero;
        float over = move != Vector2.Zero ? _ramp : _glide;
        _pan = over > 0 ? _pan.MoveToward(move.Normalized(), dt / over) : move.Normalized();
        if (_pan != Vector2.Zero) Pan(_pan * Distance * _panSpeed * dt);
        Drag(dt);
        if (Preset != 0 && !OnGhost && !typing)   // the isometric view turns a quarter at a tap (_UnhandledInput); any other view turns smoothly while held
        {
            if (Input.IsKeyPressed(Key.Q)) { Yaw += 1.4f * dt; Preset = -1; }
            if (Input.IsKeyPressed(Key.E)) { Yaw -= 1.4f * dt; Preset = -1; }
        }
        // the wheel eases in: a tenth of a second to the new distance, the spot under the mouse held still
        if (!Mathf.IsEqualApprox(Distance, _wantDistance))
        {
            float before = Distance;
            Distance = Mathf.Abs(_wantDistance - Distance) < 0.01f ? _wantDistance : Mathf.Lerp(Distance, _wantDistance, 1 - Mathf.Exp(-14f * dt));
            if (_zoomToward && Follow == null) Focus += (_zoomAt - Focus) * (1 - Distance / before);
        }
        if (_pan != Vector2.Zero || _owed.Count > 0 || Yaw != yaw || Distance != wide) StillS = 0;
        if (Follow?.Invoke() is { } f) Focus = Focus.Lerp(new Vector3(f.X, 0, f.Z), 1 - Mathf.Exp(-6f * dt));
        HoldOnMap(dt);
        Place(dt);
    }

    /// <summary>What the hand moved since the last frame joins what is still owed, and each part of that pays one frame's share. Nothing is lost: let go, the last of it is made in pan_even_s.</summary>
    void Drag(float dt)
    {
        _beat += (Mathf.Min(dt, 0.1f) - _beat) * BeatEase;
        if (_hand != Vector2.Zero)
        {
            int frames = Math.Max(1, Mathf.RoundToInt(_even / _beat));
            _owed.Add((_hand / frames, frames));
            _hand = Vector2.Zero;
        }
        if (_owed.Count == 0) return;
        var move = Vector2.Zero;
        for (int i = _owed.Count - 1; i >= 0; i--)
        {
            var (part, left) = _owed[i];
            move += part;
            if (left > 1) _owed[i] = (part, left - 1); else _owed.RemoveAt(i);
        }
        Pan(-move * Distance * DragPerPixel);
    }

    /// <summary>A pixel of the hand moves the camera by this share of its distance.</summary>
    const float DragPerPixel = 0.0018f;

    void Pan(Vector2 d)
    {
        var right = new Vector3(Mathf.Cos(Yaw), 0, -Mathf.Sin(Yaw));
        var fwd = new Vector3(-Mathf.Sin(Yaw), 0, -Mathf.Cos(Yaw));
        Focus += right * d.X - fwd * d.Y;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (Frozen) return;
        if (e is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
        {
            // a fine wheel sends a part of a notch in Factor (0 from some drivers: a whole notch)
            float notches = mb.Factor > 0 ? Mathf.Min(mb.Factor, 3f) : 1f;
            if (mb.AltPressed) { Tilt((mb.ButtonIndex == MouseButton.WheelUp ? 1 : -1) * TiltStepDeg * notches); GetViewport().SetInputAsHandled(); return; }   // the old game's tilt key
            if (mb.CtrlPressed && OnGhost) { Turn?.Invoke(mb.ButtonIndex == MouseButton.WheelUp ? 1 : -1); GetViewport().SetInputAsHandled(); return; }
            ZoomBy(mb.ButtonIndex == MouseButton.WheelUp ? notches : -notches, mb.Position);
            GetViewport().SetInputAsHandled();
        }
        else if (e is InputEventPanGesture pan && Mathf.Abs(pan.Delta.Y) > Mathf.Abs(pan.Delta.X)) { ZoomBy(-pan.Delta.Y * 0.5f, pan.Position); GetViewport().SetInputAsHandled(); }   // two fingers on a touchpad
        else if (e is InputEventMagnifyGesture mg) { ZoomBy(Mathf.Log(mg.Factor) / -Mathf.Log(NotchStep), mg.Position); GetViewport().SetInputAsHandled(); }    // a pinch
        else if (e is InputEventKey te && te.Pressed && te.Keycode is Key.Q or Key.E && OnGhost)   // held down it goes on turning
        {
            Turn?.Invoke(te.Keycode == Key.E ? 1 : -1);
            GetViewport().SetInputAsHandled();
        }
        else if (e is InputEventKey qe && qe.Pressed && !qe.Echo && Preset == 0 && qe.Keycode is Key.Q or Key.E)
        {
            Yaw += Mathf.DegToRad(qe.Keycode == Key.Q ? IsoTurnDeg : -IsoTurnDeg);
            GetViewport().SetInputAsHandled();
        }
        else if (e is InputEventKey k && k.Pressed && k.Keycode is Key.Equal or Key.KpAdd or Key.Minus or Key.KpSubtract)
        {
            ZoomBy(k.Keycode is Key.Equal or Key.KpAdd ? 1.5f : -1.5f, GetViewport().GetVisibleRect().Size / 2);
            GetViewport().SetInputAsHandled();
        }
        if (e is InputEventMouseMotion mm)
        {
            // the right button is the order button only (the old game's rule): it never turns or tilts the camera
            if ((mm.ButtonMask & MouseButtonMask.Middle) != 0) { Follow = null; _pan = Vector2.Zero; _hand += mm.Relative; }
        }
    }

    void Tilt(float deg)
    {
        Pitch = Mathf.Clamp(Pitch + Mathf.DegToRad(deg), Mathf.DegToRad(MinPitchDeg), Mathf.DegToRad(MaxPitchDeg));
        Preset = -1;
    }

    /// <summary>Zoom by some notches (+ in, - out), in toward the ground under the screen point.</summary>
    public void ZoomBy(float notches, Vector2 at)
    {
        if (Camera == null || notches == 0) return;
        _wantDistance = Mathf.Clamp(_wantDistance * Mathf.Pow(NotchStep, notches), MinDistance, MaxDistance);
        var from = Camera.ProjectRayOrigin(at);
        var dir = Camera.ProjectRayNormal(at);
        _zoomToward = dir.Y < -0.05f && notches > 0;
        // on the level plane the camera turns about: the spot under the mouse stays under it whatever the ground does
        if (_zoomToward) _zoomAt = (from + dir * ((_groundY - from.Y) / dir.Y)) with { Y = 0 };
    }

    void Place(float dt = 0)
    {
        if (Camera == null) return;
        float g = Ground?.Invoke(Focus.X, Focus.Z) ?? 0;
        _groundY = dt <= 0 || float.IsNaN(_groundY) ? g : Mathf.Lerp(_groundY, g, 1 - Mathf.Exp(-5f * dt));
        // a basis from the angles, not a look-at: straight down (90°) has no up vector to look along
        var basis = Basis.FromEuler(new Vector3(-Pitch, Yaw, 0));
        var at = Focus + new Vector3(0, _groundY, 0) + basis.Z * Distance;
        if (Ground != null) at.Y = Mathf.Max(at.Y, Ground(at.X, at.Z) + 1.5f);
        Camera.Transform = new Transform3D(basis, at);
    }
}

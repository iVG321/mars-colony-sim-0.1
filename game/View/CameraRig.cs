namespace MarsColony.View;

/// <summary>An orbit camera: WASD / arrows pan, Q and E turn, the wheel zooms (eased, towards the spot under the mouse), right-drag turns
/// and tilts, middle-drag pans. Follow: the focus eases after a moving point (a colonist) until the player pans.</summary>
public sealed partial class CameraRig : Node3D
{
    public Camera3D Camera { get; private set; } = null!;
    public Vector3 Focus = Vector3.Zero;
    public float Yaw = Mathf.DegToRad(-30f), Pitch = Mathf.DegToRad(38f), Distance = 55f;
    public float MinDistance = 4f, MaxDistance = 2500f;
    /// <summary>One wheel notch: a fifth closer (or further). A fine wheel or a touchpad sends parts of a notch.</summary>
    const float NotchStep = 0.8f;
    /// <summary>Under a menu: keys and the mouse do nothing.</summary>
    public bool Frozen;
    /// <summary>Where the camera follows (world), or null. Panning lets go.</summary>
    public Func<Vector3?>? Follow;
    float _wantDistance = 55f;
    Vector3 _zoomAt;      // the ground under the mouse when the wheel turned
    bool _zoomToward;

    public override void _Ready()
    {
        Camera = new Camera3D { Fov = 50f, Near = 0.1f, Far = 9000f };
        AddChild(Camera);
        Place();
    }

    public void Frame(Vector3 focus, float distance, float yawDeg, float pitchDeg)
    {
        Focus = focus; Distance = _wantDistance = distance; Yaw = Mathf.DegToRad(yawDeg); Pitch = Mathf.DegToRad(pitchDeg);
        Place();
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (Frozen) { Place(); return; }
        var move = Vector2.Zero;
        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) move.Y -= 1;
        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) move.Y += 1;
        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) move.X -= 1;
        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) move.X += 1;
        if (move != Vector2.Zero) { Follow = null; Pan(move.Normalized() * Distance * 0.9f * dt); }
        if (Input.IsKeyPressed(Key.Q)) Yaw += 1.4f * dt;
        if (Input.IsKeyPressed(Key.E)) Yaw -= 1.4f * dt;
        // the wheel eases in: a tenth of a second to the new distance, the spot under the mouse held still
        if (!Mathf.IsEqualApprox(Distance, _wantDistance))
        {
            float before = Distance;
            Distance = Mathf.Abs(_wantDistance - Distance) < 0.01f ? _wantDistance : Mathf.Lerp(Distance, _wantDistance, 1 - Mathf.Exp(-14f * dt));
            if (_zoomToward && Follow == null) Focus += (_zoomAt - Focus) * (1 - Distance / before);
        }
        if (Follow?.Invoke() is { } f) Focus = Focus.Lerp(new Vector3(f.X, 0, f.Z), 1 - Mathf.Exp(-6f * dt));
        Place();
    }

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
            ZoomBy(mb.ButtonIndex == MouseButton.WheelUp ? notches : -notches, mb.Position);
            GetViewport().SetInputAsHandled();
        }
        else if (e is InputEventPanGesture pan && Mathf.Abs(pan.Delta.Y) > Mathf.Abs(pan.Delta.X)) { ZoomBy(-pan.Delta.Y * 0.5f, pan.Position); GetViewport().SetInputAsHandled(); }   // two fingers on a touchpad
        else if (e is InputEventMagnifyGesture mg) { ZoomBy(Mathf.Log(mg.Factor) / -Mathf.Log(NotchStep), mg.Position); GetViewport().SetInputAsHandled(); }    // a pinch
        else if (e is InputEventKey k && k.Pressed && k.Keycode is Key.Equal or Key.KpAdd or Key.Minus or Key.KpSubtract)
        {
            ZoomBy(k.Keycode is Key.Equal or Key.KpAdd ? 1.5f : -1.5f, GetViewport().GetVisibleRect().Size / 2);
            GetViewport().SetInputAsHandled();
        }
        if (e is InputEventMouseMotion mm)
        {
            if ((mm.ButtonMask & MouseButtonMask.Right) != 0)
            {
                Yaw -= mm.Relative.X * 0.006f;
                Pitch = Mathf.Clamp(Pitch + mm.Relative.Y * 0.004f, Mathf.DegToRad(8f), Mathf.DegToRad(85f));
            }
            if ((mm.ButtonMask & MouseButtonMask.Middle) != 0) { Follow = null; Pan(new Vector2(-mm.Relative.X, -mm.Relative.Y) * Distance * 0.0018f); }
        }
    }

    /// <summary>Zoom by some notches (+ in, - out), in toward the ground under the screen point.</summary>
    public void ZoomBy(float notches, Vector2 at)
    {
        if (Camera == null || notches == 0) return;
        _wantDistance = Mathf.Clamp(_wantDistance * Mathf.Pow(NotchStep, notches), MinDistance, MaxDistance);
        var from = Camera.ProjectRayOrigin(at);
        var dir = Camera.ProjectRayNormal(at);
        _zoomToward = dir.Y < -0.05f && notches > 0;
        if (_zoomToward) _zoomAt = from + dir * (-from.Y / dir.Y);
    }

    void Place()
    {
        if (Camera == null) return;
        var offset = new Vector3(Mathf.Sin(Yaw) * Mathf.Cos(Pitch), Mathf.Sin(Pitch), Mathf.Cos(Yaw) * Mathf.Cos(Pitch)) * Distance;
        Camera.LookAtFromPosition(Focus + offset, Focus, Vector3.Up);
    }
}

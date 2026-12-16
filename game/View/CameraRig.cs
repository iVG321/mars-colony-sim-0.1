namespace MarsColony.View;

/// <summary>An orbit camera: WASD / arrows pan, Q and E turn, the wheel zooms, right-drag turns and tilts, middle-drag pans.</summary>
public sealed partial class CameraRig : Node3D
{
    public Camera3D Camera { get; private set; } = null!;
    public Vector3 Focus = Vector3.Zero;
    public float Yaw = Mathf.DegToRad(-30f), Pitch = Mathf.DegToRad(38f), Distance = 55f;
    public float MinDistance = 6f, MaxDistance = 2500f;
    /// <summary>Under a menu: keys and the mouse do nothing.</summary>
    public bool Frozen;

    public override void _Ready()
    {
        Camera = new Camera3D { Fov = 50f, Near = 0.1f, Far = 9000f };
        AddChild(Camera);
        Place();
    }

    public void Frame(Vector3 focus, float distance, float yawDeg, float pitchDeg)
    {
        Focus = focus; Distance = distance; Yaw = Mathf.DegToRad(yawDeg); Pitch = Mathf.DegToRad(pitchDeg);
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
        if (move != Vector2.Zero) Pan(move.Normalized() * Distance * 0.9f * dt);
        if (Input.IsKeyPressed(Key.Q)) Yaw += 1.4f * dt;
        if (Input.IsKeyPressed(Key.E)) Yaw -= 1.4f * dt;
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
        if (e is InputEventMouseButton mb && mb.Pressed)
        {
            if (mb.ButtonIndex == MouseButton.WheelUp) Distance = Mathf.Max(MinDistance, Distance * 0.88f);
            if (mb.ButtonIndex == MouseButton.WheelDown) Distance = Mathf.Min(MaxDistance, Distance / 0.88f);
        }
        if (e is InputEventMouseMotion mm)
        {
            if ((mm.ButtonMask & MouseButtonMask.Right) != 0)
            {
                Yaw -= mm.Relative.X * 0.006f;
                Pitch = Mathf.Clamp(Pitch + mm.Relative.Y * 0.004f, Mathf.DegToRad(8f), Mathf.DegToRad(85f));
            }
            if ((mm.ButtonMask & MouseButtonMask.Middle) != 0) Pan(new Vector2(-mm.Relative.X, -mm.Relative.Y) * Distance * 0.0018f);
        }
    }

    void Place()
    {
        if (Camera == null) return;
        var offset = new Vector3(Mathf.Sin(Yaw) * Mathf.Cos(Pitch), Mathf.Sin(Pitch), Mathf.Cos(Yaw) * Mathf.Cos(Pitch)) * Distance;
        Camera.LookAtFromPosition(Focus + offset, Focus, Vector3.Up);
    }
}

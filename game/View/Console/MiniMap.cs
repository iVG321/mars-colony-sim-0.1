namespace MarsColony.View;

/// <summary>
/// The console's minimap: the colony from above in a recessed screen, each building a box in its overlay's colour, the crew as dots and the
/// camera's view as a frame. It frames the colony, not the whole map, so a four-person base reads at a glance and a 1000-person colony still fits.
/// A click or drag looks there. The pieces are handed in at the HUD's refresh rate into reused arrays; a redraw is a few thousand rectangles at most.
/// World coordinates are the sim's: x east, y north (screen up).
/// </summary>
public sealed partial class MiniMap : Control
{
    public event Action<Vector2>? Pressed;

    Rect2[] _rects = Array.Empty<Rect2>();
    Color[] _colours = Array.Empty<Color>();
    int _count;
    Vector2[] _crew = Array.Empty<Vector2>();
    int _crewCount;
    Vector2[] _camera = Array.Empty<Vector2>();
    Rect2 _world = new(-100, -100, 200, 200);
    bool _dragging;
    static readonly Color Ground = new(0.36f, 0.20f, 0.12f);

    public MiniMap()
    {
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.Cross;
        ClipContents = true;
    }

    /// <summary>Room for <paramref name="buildings"/> boxes and <paramref name="crew"/> dots; fill them with <see cref="SetBuilding"/> and <see cref="SetCrew"/>.</summary>
    public void Begin(int buildings, int crew)
    {
        if (_rects.Length < buildings) { _rects = new Rect2[buildings]; _colours = new Color[buildings]; }
        if (_crew.Length < crew) _crew = new Vector2[crew];
        _count = buildings;
        _crewCount = crew;
    }

    public void SetBuilding(int i, Rect2 area, Color colour) { _rects[i] = area; _colours[i] = colour; }

    public void SetCrew(int i, Vector2 at) => _crew[i] = at;

    /// <summary>Done: fit the frame to the buildings (padded, at least 70 m across) and take the camera's ground outline.</summary>
    public void End(Vector2[] camera)
    {
        _camera = camera;
        if (_count == 0) { QueueRedraw(); return; }
        var ext = _rects[0];
        for (int i = 1; i < _count; i++) ext = ext.Merge(_rects[i]);
        var c = ext.GetCenter();
        float aspect = Size.Y > 0 ? Size.X / Size.Y : 1.5f;
        float across = Mathf.Max(70f, Mathf.Max(ext.Size.X, ext.Size.Y * aspect) * 1.4f);
        var world = new Rect2(c.X - across / 2, c.Y - across / aspect / 2, across, across / aspect);
        if (!_world.Encloses(world) || _world.Size.X > world.Size.X * 2.2f) _world = world;
        QueueRedraw();
    }

    Vector2 ToScreen(Vector2 w) => new((w.X - _world.Position.X) / _world.Size.X * Size.X, (1 - (w.Y - _world.Position.Y) / _world.Size.Y) * Size.Y);

    Vector2 ToWorld(Vector2 s) => new(_world.Position.X + s.X / Size.X * _world.Size.X, _world.Position.Y + (1 - s.Y / Size.Y) * _world.Size.Y);

    public override void _Draw()
    {
        var r = new Rect2(Vector2.Zero, Size);
        DrawRect(r, Ground.Darkened(0.35f));
        float step = 50f * Size.X / _world.Size.X;
        if (step > 6)
        {
            var grid = new Color(0, 0, 0, 0.14f);
            float x0 = ToScreen(new Vector2(Mathf.Floor(_world.Position.X / 50) * 50, 0)).X;
            for (float x = x0; x < Size.X; x += step) DrawLine(new Vector2(x, 0), new Vector2(x, Size.Y), grid, 1f);
            float y0 = ToScreen(new Vector2(0, Mathf.Floor(_world.Position.Y / 50) * 50)).Y;
            for (float y = y0; y > 0; y -= step) DrawLine(new Vector2(0, y), new Vector2(Size.X, y), grid, 1f);
        }
        float sx = Size.X / _world.Size.X, sy = Size.Y / _world.Size.Y;
        for (int i = 0; i < _count; i++)
        {
            var a = _rects[i];
            var p = ToScreen(new Vector2(a.Position.X, a.End.Y));
            var s = new Rect2(p, new Vector2(Mathf.Max(2, a.Size.X * sx), Mathf.Max(2, a.Size.Y * sy)));
            DrawRect(s, _colours[i]);
        }
        var crewInk = new Color(1f, 0.92f, 0.55f);
        for (int i = 0; i < _crewCount; i++) DrawRect(new Rect2(ToScreen(_crew[i]) - Vector2.One, new Vector2(2, 2)), crewInk);
        if (_camera.Length >= 3)
        {
            var pts = new Vector2[_camera.Length + 1];
            for (int i = 0; i < _camera.Length; i++) pts[i] = ToScreen(_camera[i]);
            pts[^1] = pts[0];
            DrawPolyline(pts, new Color(1, 1, 1, 0.85f), 1.2f);
        }
        DrawRect(r, new Color(0.05f, 0.08f, 0.10f, 0.18f));
        DrawLine(Vector2.Zero, new Vector2(Size.X, 0), new Color(0, 0, 0, 0.8f), 2f);
        DrawLine(Vector2.Zero, new Vector2(0, Size.Y), new Color(0, 0, 0, 0.8f), 2f);
        DrawLine(new Vector2(0, Size.Y - 1), new Vector2(Size.X, Size.Y - 1), new Color(1, 1, 1, 0.15f), 1f);
        DrawLine(new Vector2(Size.X - 1, 0), new Vector2(Size.X - 1, Size.Y), new Color(1, 1, 1, 0.15f), 1f);
        MetalPaint.Text(this, MetalPaint.Caps, new Vector2(5, Size.Y - 5), "N ↑  50 M GRID", 8, new Color(1, 1, 1, 0.35f));
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b)
        {
            _dragging = b.Pressed;
            if (b.Pressed) Pressed?.Invoke(ToWorld(b.Position));
            AcceptEvent();
        }
        else if (e is InputEventMouseMotion m && _dragging)
        {
            Pressed?.Invoke(ToWorld(m.Position));
            AcceptEvent();
        }
    }
}

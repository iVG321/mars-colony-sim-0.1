namespace MarsColony.View;

/// <summary>The console's scroll bar: plain to see wherever something goes on below. The thumb drags, a click on the track goes there.
/// It counts in whatever its owner scrolls by (rows, pixels) and hides itself when all of it shows.</summary>
public sealed partial class DeckBar : Control
{
    public const float Wide = 8;
    /// <summary>The player moved the thumb: where to, in the owner's own unit.</summary>
    public event Action<float>? Moved;
    float _at, _shown = 1, _total = 1, _grip = -1;

    public DeckBar() { MouseFilter = MouseFilterEnum.Stop; MouseEntered += QueueRedraw; MouseExited += QueueRedraw; }

    /// <summary>The bar at the right edge of <paramref name="area"/>, for so much shown of so much from there on.</summary>
    public void Set(Rect2 area, float at, float shown, float total)
    {
        Visible = total > shown + 0.5f;
        Position = new Vector2(area.End.X - Wide, area.Position.Y);
        Size = new Vector2(Wide, area.Size.Y);
        if (_at == at && _shown == shown && _total == total) return;
        (_at, _shown, _total) = (at, shown, total);
        QueueRedraw();
    }

    float Thumb => Mathf.Max(22, Size.Y * _shown / _total);
    float ThumbY => (Size.Y - Thumb) * Mathf.Clamp(_at / Mathf.Max(0.001f, _total - _shown), 0, 1);

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } mb)
        {
            _grip = !mb.Pressed ? -1 : mb.Position.Y >= ThumbY && mb.Position.Y <= ThumbY + Thumb ? mb.Position.Y - ThumbY : Thumb / 2;
            if (mb.Pressed) Drag(mb.Position.Y);
            QueueRedraw();
            AcceptEvent();
        }
        else if (e is InputEventMouseMotion mm && _grip >= 0) { Drag(mm.Position.Y); AcceptEvent(); }
    }

    void Drag(float y) => Moved?.Invoke(Mathf.Clamp((y - _grip) / Mathf.Max(1, Size.Y - Thumb), 0, 1) * (_total - _shown));

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.02f, 0.025f, 0.03f));
        DrawRect(new Rect2(0, 0, 1, Size.Y), new Color(1, 1, 1, 0.08f));
        bool hot = _grip >= 0 || GetGlobalRect().HasPoint(GetGlobalMousePosition());
        var t = new Rect2(1, ThumbY + 1, Size.X - 2, Thumb - 2);
        DrawRect(t, hot ? new Color(0.72f, 0.70f, 0.66f) : new Color(0.52f, 0.51f, 0.49f));
        for (int i = -1; i <= 1; i++) DrawRect(new Rect2(t.Position.X + 1, Mathf.Round(t.GetCenter().Y) + i * 3, t.Size.X - 2, 1), new Color(0, 0, 0, 0.5f));
    }
}

/// <summary>A window onto something taller than its place: the wheel or the bar moves it. What it holds is laid out at the full height it asks for.</summary>
public sealed partial class ScrollBox : Control
{
    readonly Control _held;
    readonly DeckBar _bar = new();
    float _at;
    /// <summary>How far a notch of the wheel goes.</summary>
    public float Step { get; set; } = 40;

    public ScrollBox(Control held)
    {
        _held = held;
        MouseFilter = MouseFilterEnum.Pass;
        ClipContents = true;
        AddChild(held);
        AddChild(_bar);
        _bar.Moved += at => { _at = at; Place(); };
    }

    float _want;

    /// <summary>Lays the content out: <paramref name="want"/> is the height it needs at a width, which is a little less once there is a bar.</summary>
    public void Fit(Func<float, float> want)
    {
        float w = Size.X;
        _want = want(w);
        if (_want > Size.Y + 0.5f) _want = want(w -= DeckBar.Wide + 6);
        var size = new Vector2(Mathf.Max(0, w), Mathf.Max(Size.Y, _want));
        if (_held.Size != size) _held.Size = size;
        Place();
    }

    public void ToTop() { _at = 0; Place(); }

    void Place()
    {
        _at = Mathf.Clamp(_at, 0, Mathf.Max(0, _want - Size.Y));
        _held.Position = new Vector2(0, -Mathf.Round(_at));
        _bar.Set(new Rect2(Vector2.Zero, Size), _at, Size.Y, Mathf.Max(Size.Y, _want));
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { Pressed: true } mb || mb.ButtonIndex is not (MouseButton.WheelUp or MouseButton.WheelDown) || _want <= Size.Y + 0.5f) return;
        _at += mb.ButtonIndex == MouseButton.WheelUp ? -Step : Step;
        Place();
        AcceptEvent();
    }
}

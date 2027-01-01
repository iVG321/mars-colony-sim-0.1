using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>
/// A building's priority as a gear lever at the top right of its card (Ivo, 2027-01-01: "can we make this a proper switch"): a metal plate with a slot, a notch and a lamp for
/// each level, and an amber knob that clicks from notch to notch. A click on a notch or a drag of the knob; PgUp and PgDn move the same one. A level it cannot have has no notch.
/// </summary>
public sealed partial class PriorityGate : Control
{
    /// <summary>The band it was put at.</summary>
    public event Action<string>? Put;

    PriorityLever? _lever;
    Glide _at;
    int _want = -1;
    double _waits;
    bool _held, _over;
    public bool Small, Narrow;
    public float High => Small ? 21 : 25;
    public float Wide => 4 * (Narrow ? 14 : Small ? 17 : 21) + 8;

    public PriorityGate()
    {
        MouseFilter = MouseFilterEnum.Stop;
        MouseEntered += () => { _over = true; QueueRedraw(); };
        MouseExited += () => { _over = false; QueueRedraw(); };
    }

    /// <summary>The level as it stands on the plate now: where the hand put it, before the colony has said so too.</summary>
    public string Word => _lever is { } l ? l.Notches[Math.Clamp(_want >= 0 ? _want : l.At, 0, l.Notches.Count - 1)].Name : "";

    public void Show(PriorityLever lever, bool fresh)
    {
        bool moved = _lever?.At != lever.At;
        _lever = lever;
        if (fresh) { _want = -1; _held = false; _at.Snap(lever.At); }
        else if (_want == lever.At) _want = -1;
        else if (moved && !_held) { _want = -1; }
        if (_want < 0 && !_held && _at.To != lever.At) { _at.Go(lever.At, 0.09f); Click(); SetProcess(true); }
        QueueRedraw();
    }

    static void Click() => SoundDesk.Current?.Ui("key_light", 0.8f);

    float Cell => _lever is { } l ? (Size.X - 8) / l.Notches.Count : 1;
    int NotchAt(float x) => _lever is { } l ? Math.Clamp((int)((x - 4) / Cell), 0, l.Notches.Count - 1) : 0;

    /// <summary>The open notch next to the hand.</summary>
    int Near(float x)
    {
        int at = NotchAt(x);
        return Enumerable.Range(0, _lever!.Notches.Count).Where(i => _lever.Notches[i].Open).MinBy(i => Math.Abs(i - at));
    }

    public override void _GuiInput(InputEvent e)
    {
        if (_lever is not { Locked: false } l) return;
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b)
        {
            AcceptEvent();
            if (b.Pressed)
            {
                int at = NotchAt(b.Position.X);
                _held = true;
                if (l.Notches[at].Open) MoveTo(at);
            }
            else if (_held)
            {
                _held = false;
                if (_want >= 0 && _want != l.At) { _waits = 1.5; SetProcess(true); Put?.Invoke(l.Notches[_want].Id); }
                else _want = -1;
            }
        }
        else if (e is InputEventMouseMotion m && _held) { MoveTo(Near(m.Position.X)); AcceptEvent(); }
    }

    void MoveTo(int at)
    {
        if (at == (_want >= 0 ? _want : _lever!.At)) return;
        _want = at;
        _at.Go(at, 0.07f);
        Click();
        SetProcess(true);
        GetParent<CanvasItem>()?.QueueRedraw();
    }

    public override void _Process(double delta)
    {
        _at.Step((float)delta);
        bool runs = _at.Moving;
        // the colony did not follow: back to where it stands
        if (_want >= 0 && !_held && (_waits -= delta) <= 0) { _want = -1; _at.Go(_lever?.At ?? 0, 0.09f); runs = true; GetParent<CanvasItem>()?.QueueRedraw(); }
        if (!runs && _want < 0) SetProcess(false);
        QueueRedraw();
    }

    public override string _GetTooltip(Vector2 at) => _lever is { } l ? MetalPaint.Tip(l.Notches[NotchAt(at.X)].Tip) : "";

    public override void _Draw()
    {
        if (_lever is { } l) SwitchPaint.Lever(this, new Rect2(Vector2.Zero, Size), l.Notches.Select(n => n.Open).ToList(), _at.X, _over && !l.Locked ? 1 : 0, l.Locked);
    }
}

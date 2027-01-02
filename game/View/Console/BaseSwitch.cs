using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>
/// The power switch of the whole base on the Power tab (Ivo, 2027-01-02, in place of HALE-9's storm card): Saving, Auto, Push. A click on a place or a drag of the cap; the cap
/// goes back if the colony does not follow. It glows slowly while HALE-9 says it gets dark at this rate. What each place means is in its hover (Deck.Switch).
/// </summary>
public sealed partial class BaseSwitch : Control
{
    /// <summary>The place it was put at ("power:" + its id).</summary>
    public event Action<string>? Put;

    static readonly Dictionary<string, Color> Inks = new() { ["saving"] = new(0.36f, 0.80f, 0.90f), ["push"] = new(1f, 0.36f, 0.20f) };   // any other place burns amber
    PowerSwitch? _now;
    Glide _at;
    int _want = -1, _over = -1;
    double _waits, _t;
    bool _held;
    public bool Small;
    public float High => Small ? 46 : 54;
    public float Wide => Small ? 246 : 300;

    public BaseSwitch()
    {
        MouseFilter = MouseFilterEnum.Stop;
        MouseExited += () => { _over = -1; QueueRedraw(); };
        VisibilityChanged += () => SetProcess(true);
    }

    /// <summary>Somebody put it elsewhere and the colony has not said so yet.</summary>
    public bool Turning => _want >= 0;

    public void Show(PowerSwitch now)
    {
        bool fresh = _now == null;
        _now = now;
        if (fresh) _at.Snap(now.At);
        if (_want == now.At) _want = -1;
        if (_want < 0 && !_held && _at.To != now.At) { _at.Go(now.At, 0.12f); Click(); }
        SetProcess(true);
        QueueRedraw();
    }

    static void Click() => SoundDesk.Current?.Ui("key_light", 0.9f);
    int PlaceAt(float x) => _now is { } n ? Math.Clamp((int)((x - 6) / ((Size.X - 12) / n.Stops.Count)), 0, n.Stops.Count - 1) : 0;

    public override void _GuiInput(InputEvent e)
    {
        if (_now is not { } n) return;
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b)
        {
            AcceptEvent();
            if (b.Pressed) { _held = true; MoveTo(PlaceAt(b.Position.X)); }
            else if (_held)
            {
                _held = false;
                if (_want >= 0 && _want != n.At) { _waits = 1.5; SetProcess(true); Put?.Invoke("power:" + n.Stops[_want].Id); }
                else _want = -1;
            }
        }
        else if (e is InputEventMouseMotion m)
        {
            int at = PlaceAt(m.Position.X);
            if (at != _over) { _over = at; QueueRedraw(); }
            if (_held) { MoveTo(at); AcceptEvent(); }
        }
    }

    void MoveTo(int at)
    {
        if (at == (_want >= 0 ? _want : _now!.At)) return;
        _want = at;
        _at.Go(at, 0.10f);
        Click();
        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        _at.Step((float)delta); _t += delta;
        if (_want >= 0 && !_held && (_waits -= delta) <= 0) { _want = -1; _at.Go(_now?.At ?? 0, 0.12f); }
        if (!IsVisibleInTree() || !_at.Moving && _want < 0 && _now is not { Lit: true }) SetProcess(false);
        QueueRedraw();
    }

    public override string _GetTooltip(Vector2 at) => _now is { } n ? MetalPaint.Tip(n.Stops[PlaceAt(at.X)].Tip) : "";

    public override void _Draw()
    {
        if (_now is not { } n) return;
        float glow = n.Lit ? 0.45f + 0.35f * Mathf.Sin((float)_t * 2.6f) : 0;
        SwitchPaint.Big(this, new Rect2(Vector2.Zero, Size), n.Stops.Select(s => (s.Name.ToUpperInvariant(), Inks.GetValueOrDefault(s.Id, new Color(1, 0.64f, 0.16f)))).ToList(), _at.X, _over, Small ? 13 : 15, glow);
    }
}

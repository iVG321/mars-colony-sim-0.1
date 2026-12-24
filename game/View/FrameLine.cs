using System.Diagnostics;
using System.Globalization;

namespace MarsColony.View;

/// <summary>
/// F3: what a frame really costs. With vsync on the frame rate only shows the monitor's, so this measures the work itself: the processor's part
/// (the game's own code, then handing the picture over) and the graphics card's. They run side by side, so a frame costs the longer of the two,
/// and the room left is the monitor's time for a frame less that. Nothing is measured while it is hidden.
/// </summary>
public sealed partial class FrameLine : Control
{
    const double Smooth = 0.05, SayEveryS = 0.25, UsualHz = 60;
    const double TightShare = 0.25;   // less room than this share of the frame: amber; none at all: red
    const int Big = 17, Small = 13;
    const float Pad = 12, Gap = 20;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    double _game, _draw, _card, _saidS;
    long _from;
    bool _measuring;
    readonly List<(string Value, string Word, Color Ink)> _top = new();
    string _below = "";

    /// <summary>The colony's thread: ms a tick, and the rest of the second row.</summary>
    public Func<(double MsPerTick, string More)>? Sim;

    public FrameLine() { MouseFilter = MouseFilterEnum.Ignore; Visible = false; }

    public override void _Ready()
    {
        VisibilityChanged += Follow;
        Follow();
    }

    public override void _ExitTree() => Measure(false);

    void Follow() => Measure(IsVisibleInTree());

    void Measure(bool on)
    {
        if (on == _measuring) return;
        _measuring = on;
        RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), on);
        if (on)
        {
            _game = _draw = _card = _saidS = 0; _from = 0;
            GetTree().ProcessFrame += Begin;
            RenderingServer.FramePreDraw += End;
        }
        else
        {
            GetTree().ProcessFrame -= Begin;
            RenderingServer.FramePreDraw -= End;
        }
    }

    void Begin() => _from = Stopwatch.GetTimestamp();

    /// <summary>The game's code is through and the engine starts on the picture: the times it has are the last frame's.</summary>
    void End()
    {
        if (_from == 0) return;
        var view = GetViewport().GetViewportRid();
        Ease(ref _game, (Stopwatch.GetTimestamp() - _from) * 1000.0 / Stopwatch.Frequency);
        Ease(ref _draw, RenderingServer.ViewportGetMeasuredRenderTimeCpu(view) + RenderingServer.GetFrameSetupTimeCpu());
        Ease(ref _card, RenderingServer.ViewportGetMeasuredRenderTimeGpu(view));
        static void Ease(ref double to, double ms) => to = to <= 0 ? ms : to + (ms - to) * Smooth;
    }

    public override void _Process(double delta)
    {
        if (!_measuring || (_saidS -= delta) > 0) return;
        _saidS = SayEveryS;
        double hz = DisplayServer.ScreenGetRefreshRate(DisplayServer.WindowGetCurrentScreen());
        if (!(hz > 1)) hz = UsualHz;   // the monitor does not say
        double processor = _game + _draw, cost = Math.Max(processor, _card), room = 1000 / hz - cost;
        var (tick, more) = Sim?.Invoke() ?? (0, "");
        _top.Clear();
        _top.Add((string.Format(Inv, "{0:0}", Engine.GetFramesPerSecond()), "fps", MetalPaint.Ink));
        _top.Add((string.Format(Inv, "{0:0.0} ms", cost), "a frame", MetalPaint.Ink));
        _top.Add((string.Format(Inv, "{0:0.0} ms", Math.Abs(room)), string.Format(Inv, room < 0 ? "over for {0:0} Hz" : "left at {0:0} Hz", hz),
            room < 0 ? MetalPaint.Red : room < TightShare * 1000 / hz ? MetalPaint.Amber : MetalPaint.Green));
        _top.Add((string.Format(Inv, "{0:0.00} ms", tick), "a tick", MetalPaint.Ink));
        _below = string.Format(Inv, "graphics card {0:0.0}   processor {1:0.0} (game {2:0.0}, drawing {3:0.0})   vsync {4}   ", _card, processor, _game, _draw,
            DisplayServer.WindowGetVsyncMode() == DisplayServer.VSyncMode.Disabled ? "off" : "on") + more;
        float top = -Gap;
        foreach (var (value, word, _) in _top) top += MetalPaint.Width(MetalPaint.Bold, value, Big) + 5 + MetalPaint.Width(MetalPaint.Face, word, Big - 2) + Gap;
        float w = Mathf.Max(top, MetalPaint.Width(MetalPaint.Face, _below, Small)) + 2 * Pad;
        Size = new Vector2(Mathf.Max(w, w > Size.X - 40 ? Size.X : 0), 52);   // a digit more or less does not make the plate twitch
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_top.Count == 0) return;
        MetalPaint.Inset(this, new Rect2(Vector2.Zero, Size), MetalPaint.Glass, MetalPaint.GlassEdge, 5f);
        float x = Pad;
        foreach (var (value, word, ink) in _top)
        {
            x = MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x, 23), value, Big, ink) + 5;
            x = MetalPaint.Text(this, MetalPaint.Face, new Vector2(x, 23), word, Big - 2, MetalPaint.InkDim) + Gap;
        }
        MetalPaint.Text(this, MetalPaint.Face, new Vector2(Pad, 43), _below, Small, MetalPaint.InkDim);
    }
}

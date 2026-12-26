using System.Diagnostics;
using System.Globalization;

namespace MarsColony.View;

/// <summary>
/// F3: what a frame really costs. With vsync on the frame rate only shows the monitor's, so this measures the work itself: the processor's part
/// (the game's own code, then handing the picture over) and the graphics card's. They run side by side, so a frame costs the longer of the two,
/// and the room left is the monitor's time for a frame less that. Under the numbers, the last minute as a graph of frames a second: each column is
/// the slowest frame of its quarter second, so one hitch leaves a notch that stays for a minute. Nothing is measured while it is hidden.
/// </summary>
public sealed partial class FrameLine : Control
{
    const double Smooth = 0.05, SayEveryS = 0.25, UsualHz = 60;
    const double TightShare = 0.25;   // less room than this share of the frame: amber; none at all: red
    const int Huge = 34, Big = 19, Small = 14, Tiny = 12;
    const float Pad = 12, Gap = 18;
    const int Columns = 240;          // the graph: this many quarter seconds, the newest at the right
    const double ColumnS = 0.25;      // one minute in all
    const float ColumnW = 2, GraphH = 64, GraphTop = 52;
    const double OnTime = 1.25, BadlyLate = 2.5;   // in monitor frames: up to the first is vsync's own jitter, past the second is red
    const int SettleFrames = 30;      // the frames just after F3 is pressed (or the colony is loaded) are not the game's
    static readonly Color Plate = new(0.02f, 0.025f, 0.035f, 1f), Rim = new(0.85f, 0.88f, 0.92f, 0.8f), GraphBack = new(0.09f, 0.11f, 0.13f, 1f),
        Steady = new(0.30f, 0.66f, 0.40f, 1f);

    /// <summary>The slowest frame of one column: how long it was, and what was busy in it.</summary>
    struct Slow { public float Ms, Game, Draw, Card; public bool Swept; }
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    double _game, _draw, _card, _saidS;
    long _from;
    bool _measuring;
    readonly List<(string Value, int Size, string Word, Color Ink)> _top = new();
    string _below = "", _colony = "", _colonyMore = "", _worst = "";
    Color _worstInk = MetalPaint.InkDim;
    double _hz = UsualHz;

    // the graph's minute: a fixed ring, nothing made a frame
    readonly Slow[] _past = new Slow[Columns];
    int _head, _filled, _frames, _sweeps;
    long _last, _columnFrom;
    double _span, _gameNow, _gameBefore;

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
            _head = _filled = _frames = 0; _last = _columnFrom = 0; _span = _gameNow = _gameBefore = 0;
            _sweeps = GC.CollectionCount(1);
            Array.Clear(_past);
            GetTree().ProcessFrame += Begin;
            RenderingServer.FramePreDraw += End;
        }
        else
        {
            GetTree().ProcessFrame -= Begin;
            RenderingServer.FramePreDraw -= End;
        }
    }

    void Begin()
    {
        _from = Stopwatch.GetTimestamp();
        _span = _last == 0 ? 0 : (_from - _last) * 1000.0 / Stopwatch.Frequency;   // the whole of the frame before, start to start
        _last = _from;
        _gameBefore = _gameNow;
    }

    /// <summary>The game's code is through and the engine starts on the picture: the times it has are the last frame's.</summary>
    void End()
    {
        if (_from == 0) return;
        var view = GetViewport().GetViewportRid();
        _gameNow = (Stopwatch.GetTimestamp() - _from) * 1000.0 / Stopwatch.Frequency;
        double draw = RenderingServer.ViewportGetMeasuredRenderTimeCpu(view) + RenderingServer.GetFrameSetupTimeCpu(),
            card = RenderingServer.ViewportGetMeasuredRenderTimeGpu(view);
        Ease(ref _game, _gameNow);
        Ease(ref _draw, draw);
        Ease(ref _card, card);
        Keep(draw, card);
        static void Ease(ref double to, double ms) => to = to <= 0 ? ms : to + (ms - to) * Smooth;
    }

    /// <summary>The frame before goes on the graph. A freeze longer than a column fills every column it took.</summary>
    void Keep(double draw, double card)
    {
        int sweeps = GC.CollectionCount(1);
        bool swept = sweeps != _sweeps;
        _sweeps = sweeps;
        if (++_frames <= SettleFrames || _span <= 0) return;
        long step = (long)(ColumnS * Stopwatch.Frequency);
        long on = 0;
        if (_filled == 0) { _columnFrom = _from; _filled = 1; }
        else on = (_from - _columnFrom) / step;
        var frame = new Slow { Ms = (float)_span, Game = (float)_gameBefore, Draw = (float)draw, Card = (float)card, Swept = swept };
        for (long i = 0; i < Math.Min(on, Columns); i++)
        {
            _head = (_head + 1) % Columns;
            _past[_head] = frame;
            _filled = Math.Min(_filled + 1, Columns);
        }
        _columnFrom += on * step;
        if (_past[_head].Ms < frame.Ms) _past[_head] = frame;
    }

    Color Ink(double ms) => ms <= OnTime * 1000 / _hz ? Steady : ms <= BadlyLate * 1000 / _hz ? MetalPaint.Amber : MetalPaint.Red;

    /// <summary>The graph's lowest point in words: how slow, how long ago, and what was busy. Only what was measured: no guess when nothing was.</summary>
    void SayWorst()
    {
        int at = -1, ago = 0;
        for (int i = 0; i < _filled; i++)
        {
            int k = (_head - i + Columns) % Columns;
            if (at < 0 || _past[k].Ms > _past[at].Ms) (at, ago) = (k, i);
        }
        if (at < 0) { _worst = ""; return; }
        var w = _past[at];
        _worstInk = Ink(w.Ms);
        if (_worstInk == Steady) { _worst = "no dips in the last minute"; _worstInk = MetalPaint.InkDim; return; }
        var (who, ms) = w.Card >= w.Game && w.Card >= w.Draw ? ("graphics card", w.Card) : w.Game >= w.Draw ? ("game code", w.Game) : ("drawing code", w.Draw);
        string why = ms >= w.Ms / 2 ? string.Format(Inv, "{0} {1:0} ms", who, ms) : "not the game's own work";
        _worst = string.Format(Inv, "worst {0:0.#} fps ({1:0} ms), {2:0} s ago: {3}{4}", 1000 / w.Ms, w.Ms, ago * ColumnS, why, w.Swept ? ", memory sweep" : "");
    }

    public override void _Process(double delta)
    {
        if (!_measuring || (_saidS -= delta) > 0) return;
        _saidS = SayEveryS;
        double hz = DisplayServer.ScreenGetRefreshRate(DisplayServer.WindowGetCurrentScreen());
        _hz = hz > 1 ? hz : UsualHz;   // the monitor does not say
        double processor = _game + _draw, cost = Math.Max(processor, _card), room = 1000 / _hz - cost, fps = Engine.GetFramesPerSecond();
        var (tick, more) = Sim?.Invoke() ?? (0, "");
        _top.Clear();
        _top.Add((string.Format(Inv, "{0:0}", fps), Huge, "fps", fps > 0 ? Ink(1000 / fps) == Steady ? MetalPaint.Ink : Ink(1000 / fps) : MetalPaint.Ink));
        _top.Add((string.Format(Inv, "{0:0.0} ms", cost), Big, "a frame", MetalPaint.Ink));
        _top.Add((string.Format(Inv, "{0:0.0} ms", Math.Abs(room)), Big, string.Format(Inv, room < 0 ? "over for {0:0} Hz" : "left at {0:0} Hz", _hz),
            room < 0 ? MetalPaint.Red : room < TightShare * 1000 / _hz ? MetalPaint.Amber : MetalPaint.Green));
        _below = string.Format(Inv, "graphics card {0:0.0}   processor {1:0.0} (game {2:0.0}, drawing {3:0.0})   vsync {4}, {5}", _card, processor, _game, _draw,
            DisplayServer.WindowGetVsyncMode() == DisplayServer.VSyncMode.Disabled ? "off" : "on", Engine.MaxFps > 0 ? $"cap {Engine.MaxFps}" : "no cap");
        var rows = more.Split('\n');
        _colony = string.Format(Inv, "tick {0:0.00} ms   ", tick) + rows[0];
        _colonyMore = rows.Length > 1 ? rows[1] : "";
        SayWorst();
        float top = -Gap;
        foreach (var (value, size, word, _) in _top) top += MetalPaint.Width(MetalPaint.Bold, value, size) + 5 + MetalPaint.Width(MetalPaint.Face, word, Small) + Gap;
        float w = Mathf.Max(Mathf.Max(top, Columns * ColumnW), Mathf.Max(MetalPaint.Width(MetalPaint.Face, _below, Small), MetalPaint.Width(MetalPaint.Face, _colony, Small))) + 2 * Pad;
        Size = new Vector2(Mathf.Max(w, w > Size.X - 40 ? Size.X : 0), GraphTop + GraphH + 86);   // a digit more or less does not make the plate twitch
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_top.Count == 0) return;
        MetalPaint.Inset(this, new Rect2(Vector2.Zero, Size), Plate, Rim, 5f);
        float x = Pad;
        foreach (var (value, size, word, ink) in _top)
        {
            x = MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x, 39), value, size, ink) + 5;
            x = MetalPaint.Text(this, MetalPaint.Face, new Vector2(x, 39), word, Small, MetalPaint.Ink) + Gap;
        }
        DrawGraph(new Rect2(Pad, GraphTop, Columns * ColumnW, GraphH));
        float y = GraphTop + GraphH + 18;
        MetalPaint.Text(this, MetalPaint.Bold, new Vector2(Pad, y), _worst, Small, _worstInk);
        MetalPaint.Text(this, MetalPaint.Face, new Vector2(Pad, y + 20), _below, Small, MetalPaint.Ink);
        MetalPaint.Text(this, MetalPaint.Face, new Vector2(Pad, y + 39), _colony, Small, MetalPaint.InkDim);
        MetalPaint.Text(this, MetalPaint.Face, new Vector2(Pad, y + 57), _colonyMore, Small, MetalPaint.InkDim);
    }

    /// <summary>Frames a second, the monitor's rate at the top: a steady game is a level wall, a dip is a notch in it, amber or red to the top.</summary>
    void DrawGraph(Rect2 r)
    {
        DrawRect(r, GraphBack);
        for (int i = 0; i < _filled; i++)
        {
            float ms = _past[(_head - i + Columns) % Columns].Ms, x = r.End.X - (i + 1) * ColumnW;
            var ink = Ink(ms);
            float h = ink == Steady ? r.Size.Y : Mathf.Max(3, (float)(r.Size.Y * Math.Min(1, 1000 / ms / _hz)));
            if (ink != Steady) DrawRect(new Rect2(x, r.Position.Y, ColumnW, r.Size.Y), ink with { A = ink == MetalPaint.Red ? 0.6f : 0.3f });
            DrawRect(new Rect2(x, r.End.Y - h, ColumnW, h), ink);
        }
        DrawLine(new Vector2(r.Position.X, r.Position.Y + r.Size.Y / 2), new Vector2(r.End.X, r.Position.Y + r.Size.Y / 2), new Color(1, 1, 1, 0.3f), 1);
        string half = string.Format(Inv, "{0:0} fps", _hz / 2);
        DrawStringOutline(MetalPaint.Face, new Vector2(r.Position.X + 3, r.Position.Y + r.Size.Y / 2 - 3), half, HorizontalAlignment.Left, -1, Tiny, 4, Plate);
        MetalPaint.Text(this, MetalPaint.Face, new Vector2(r.Position.X + 3, r.Position.Y + r.Size.Y / 2 - 3), half, Tiny, MetalPaint.Ink);
    }
}

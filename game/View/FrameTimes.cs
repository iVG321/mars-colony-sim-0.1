using System.Diagnostics;
using System.Globalization;

namespace MarsColony.View;

/// <summary>
/// Where a frame goes (--frame-times, or --frame-times ground for the ground's own parts): the game's own code, Godot's render thread and the graphics card, measured apart, first with everything
/// on and then with one thing off at a time. What the frame gets cheaper by is what that thing costs. Prints one table and quits.
/// One run through is not to be trusted: the card has a fast and a slow spell of its own. --frame-times fair goes round and round a short list
/// (<see cref="Rounds"/>) and ends with the middle of each. With Godot's own --gpu-profile before the -- it also lists the card's passes.
/// </summary>
public sealed partial class FrameTimes : Node
{
    const double WarmS = 10;
    double _settleS = 1.5, _measureS = 3;

    /// <summary>Go round the steps this many times, in short turns, and sum up at the end.</summary>
    public int Rounds { init { _rounds = value; if (value > 1) (_settleS, _measureS) = (0.6, 1.2); } }
    readonly int _rounds = 1;
    int _round;
    readonly Dictionary<string, List<(double Frame, double Card)>> _all = new();

    // the card's passes in the order it runs them, ms summed over the frames of a step
    readonly List<string> _passes = new();
    readonly Dictionary<string, double> _passMs = new();
    void Passes()
    {
        var rd = RenderingServer.GetRenderingDevice();
        uint n = rd.GetCapturedTimestampsCount();
        for (uint i = 0; i + 1 < n; i++)
        {
            string name = rd.GetCapturedTimestampName(i);
            if (!_passMs.TryGetValue(name, out double ms)) _passes.Add(name);
            _passMs[name] = ms + (rd.GetCapturedTimestampGpuTime(i + 1) - (double)rd.GetCapturedTimestampGpuTime(i)) / 1e6;
        }
    }

    readonly List<(string Name, Action Off, Action On)> _steps = new();
    int _step = -1;
    double _t, _sumS, _worst, _process, _cpu, _gpu, _setup;
    int _n;
    long _alloc, _wall;
    int _sweeps;

    // the parts of GameSession's frame: each mark closes the time since the one before
    static bool _on;
    static long _last;
    static readonly Dictionary<string, double> Parts = new(StringComparer.Ordinal);
    public static void Start() { if (_on) _last = Stopwatch.GetTimestamp(); }
    public static void Mark(string part)
    {
        if (!_on) return;
        long now = Stopwatch.GetTimestamp();
        Parts[part] = Parts.GetValueOrDefault(part) + (now - _last) * 1000.0 / Stopwatch.Frequency;
        _last = now;
    }

    public void Step(string name, Action? off = null, Action? on = null) => _steps.Add((name, off ?? (() => { }), on ?? (() => { })));
    public void Hide(string name, Node3D node) { bool was = true; Step(name, () => { was = node.Visible; node.Visible = false; }, () => node.Visible = was); }

    public override void _Ready()
    {
        _on = true;
        GD.Print($"frame times: vsync {DisplayServer.WindowGetVsyncMode()}, screen {DisplayServer.ScreenGetRefreshRate():0} Hz, window {GetViewport().GetVisibleRect().Size}, card {RenderingServer.GetVideoAdapterName()}, {System.Environment.ProcessorCount} threads");
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        GameSettings.LiftFrameCap();
        RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
        _t = -WarmS;
    }

    public override void _Process(double delta)
    {
        long wall = Stopwatch.GetTimestamp();   // Godot caps the delta of a slow frame
        delta = _wall == 0 ? delta : (wall - _wall) / (double)Stopwatch.Frequency;
        _wall = wall;
        _t += delta;
        if (_t < 0) return;
        if (_step < 0) { Next(); return; }
        if (_t < _settleS) { Clear(); return; }
        var view = GetViewport().GetViewportRid();
        _n++; _sumS += delta; _worst = Math.Max(_worst, delta);
        _process += Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000;
        _cpu += RenderingServer.ViewportGetMeasuredRenderTimeCpu(view);
        _gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(view);
        _setup += RenderingServer.GetFrameSetupTimeCpu();
        Passes();
        if (_t < _settleS + _measureS) return;
        var inv = CultureInfo.InvariantCulture;
        GD.Print(string.Format(inv, "{0,-22} {1,6:0} fps {2,7:0.00} ms (worst {3,5:0.0})  process {4,6:0.00}  render cpu {5,6:0.00} + setup {6,5:0.00}  card {7,6:0.00}  {8,5:0} draws {11,5:0.0}M triangles  {9,6:0} KB made a frame, {10} memory sweeps",
            _steps[_step].Name, _n / _sumS, _sumS * 1000 / _n, _worst * 1000, _process / _n, _cpu / _n, _setup / _n, _gpu / _n,
            RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame), (GC.GetTotalAllocatedBytes() - _alloc) / 1024.0 / _n, GC.CollectionCount(0) - _sweeps, RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1e6));
        if (_step == 0 && _round == 0) GD.Print("    game code, ms a frame: " + string.Join(", ", Parts.OrderByDescending(p => p.Value).Select(p => string.Format(inv, "{0} {1:0.00}", p.Key, p.Value / _n))));
        GD.Print(string.Format(inv, "    shader programs built so far: {0} for drawing, {1} fitted, {2} for meshes, {3} for surfaces; video memory {4:0} MB",
            RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsDraw), RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsSpecialization),
            RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsMesh), RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsSurface),
            RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed) / 1e6));
        if (_passes.Count > 3) GD.Print("    passes, ms: " + string.Join(", ", _passes.Where(p => _passMs[p] / _n > 0.05).Select(p => string.Format(inv, "{0} {1:0.00}", p, _passMs[p] / _n))));
        if (!_all.TryGetValue(_steps[_step].Name, out var all)) _all[_steps[_step].Name] = all = new();
        all.Add((_sumS * 1000 / _n, _gpu / _n));
        _steps[_step].On();
        Next();
    }

    void Next()
    {
        if (++_step >= _steps.Count && ++_round < _rounds) _step = 0;
        if (_step >= _steps.Count) { Sum(); GD.Print("frame times: done"); GetTree().Quit(); return; }
        _steps[_step].Off();
        _t = 0;
        Clear();
    }

    void Sum()
    {
        if (_rounds < 2) return;
        var inv = CultureInfo.InvariantCulture;
        GD.Print($"the middle of {_rounds} rounds, then every round's frame in ms");
        foreach (var (name, all) in _all)
        {
            double Middle(Func<(double Frame, double Card), double> of) => all.Select(of).Order().ElementAt(all.Count / 2);
            GD.Print(string.Format(inv, "{0,-26} frame {1,6:0.00} ms  card {2,6:0.00} ms   ", name, Middle(a => a.Frame), Middle(a => a.Card)) + string.Join(" ", all.Select(a => a.Frame.ToString("0.0", inv))));
        }
    }

    void Clear()
    {
        _passes.Clear();
        _passMs.Clear();
        _n = 0; _sumS = _worst = _process = _cpu = _gpu = _setup = 0;
        _alloc = GC.GetTotalAllocatedBytes();
        _sweeps = GC.CollectionCount(0);
        Parts.Clear();
    }
}

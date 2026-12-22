using System.Diagnostics;
using System.Globalization;

namespace MarsColony.View;

/// <summary>
/// Where a frame goes (--frame-times, or --frame-times ground for the ground's own parts): the game's own code, Godot's render thread and the graphics card, measured apart, first with everything
/// on and then with one thing off at a time. What the frame gets cheaper by is what that thing costs. Prints one table and quits.
/// </summary>
public sealed partial class FrameTimes : Node
{
    const double WarmS = 10, SettleS = 1.5, MeasureS = 3;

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
        Engine.MaxFps = 0;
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
        if (_t < SettleS) { Clear(); return; }
        var view = GetViewport().GetViewportRid();
        _n++; _sumS += delta; _worst = Math.Max(_worst, delta);
        _process += Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000;
        _cpu += RenderingServer.ViewportGetMeasuredRenderTimeCpu(view);
        _gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(view);
        _setup += RenderingServer.GetFrameSetupTimeCpu();
        if (_t < SettleS + MeasureS) return;
        var inv = CultureInfo.InvariantCulture;
        GD.Print(string.Format(inv, "{0,-22} {1,6:0} fps {2,7:0.00} ms (worst {3,5:0.0})  process {4,6:0.00}  render cpu {5,6:0.00} + setup {6,5:0.00}  card {7,6:0.00}  {8,5:0} draws {11,5:0.0}M triangles  {9,6:0} KB made a frame, {10} memory sweeps",
            _steps[_step].Name, _n / _sumS, _sumS * 1000 / _n, _worst * 1000, _process / _n, _cpu / _n, _setup / _n, _gpu / _n,
            RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame), (GC.GetTotalAllocatedBytes() - _alloc) / 1024.0 / _n, GC.CollectionCount(0) - _sweeps, RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1e6));
        if (_step == 0) GD.Print("    game code, ms a frame: " + string.Join(", ", Parts.OrderByDescending(p => p.Value).Select(p => string.Format(inv, "{0} {1:0.00}", p.Key, p.Value / _n))));
        GD.Print(string.Format(inv, "    shader programs built so far: {0} for drawing, {1} fitted, {2} for meshes, {3} for surfaces; video memory {4:0} MB",
            RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsDraw), RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsSpecialization),
            RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsMesh), RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsSurface),
            RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed) / 1e6));
        _steps[_step].On();
        Next();
    }

    void Next()
    {
        if (++_step >= _steps.Count) { GD.Print("frame times: done"); GetTree().Quit(); return; }
        _steps[_step].Off();
        _t = 0;
        Clear();
    }

    void Clear()
    {
        _n = 0; _sumS = _worst = _process = _cpu = _gpu = _setup = 0;
        _alloc = GC.GetTotalAllocatedBytes();
        _sweeps = GC.CollectionCount(0);
        Parts.Clear();
    }
}

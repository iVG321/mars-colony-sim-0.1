using System.IO;
using System.Threading;

namespace MarsColony.View;

/// <summary>
/// The cap on the main loop: if no frame finishes for StallS seconds, the game stops with a hang report instead of freezing
/// silently. A frame that never ends is a loop that never ends (ours, or a driver's present call, as on task/m1-build at 10x),
/// and a frozen window tells nobody which. The report says where the frame last was, the colony's time and speed, the sim
/// thread's rate, and when the last frame finished; it goes to stderr and to hang-report.txt next to the saves.
/// One per game session; the main thread calls Beat each frame with what it is about to do.
/// </summary>
public sealed class FrameWatchdog : IDisposable
{
    const double StallS = 20;   // a load or a save on the main thread takes well under this; a stuck frame never ends

    readonly Thread _thread;
    readonly Func<string> _state;   // read off the main thread: plain numbers from the latest snapshot, no Godot calls
    readonly string? _reportPath;
    volatile bool _running = true;
    long _lastBeat = System.Diagnostics.Stopwatch.GetTimestamp();
    long _frames;
    volatile string _phase = "start";

    public FrameWatchdog(Func<string> state, string? reportDir)
    {
        _state = state;
        _reportPath = reportDir != null ? Path.Combine(reportDir, "hang-report.txt") : null;
        _thread = new Thread(Watch) { IsBackground = true, Name = "frame watchdog" };
        _thread.Start();
    }

    /// <summary>A frame got this far (phase: what it does next).</summary>
    public void Beat(string phase)
    {
        _phase = phase;
        Interlocked.Exchange(ref _lastBeat, System.Diagnostics.Stopwatch.GetTimestamp());
        Interlocked.Increment(ref _frames);
    }

    void Watch()
    {
        long woke = System.Diagnostics.Stopwatch.GetTimestamp();
        while (_running)
        {
            Thread.Sleep(500);
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            // the PC slept (or this thread starved): the gap is not the main thread's fault, start counting again
            if ((now - woke) / (double)System.Diagnostics.Stopwatch.Frequency > 5) Interlocked.Exchange(ref _lastBeat, now);
            woke = now;
            double quietS = (System.Diagnostics.Stopwatch.GetTimestamp() - Interlocked.Read(ref _lastBeat)) / (double)System.Diagnostics.Stopwatch.Frequency;
            if (quietS < StallS || !_running) continue;
            string state;
            try { state = _state(); } catch (Exception e) { state = "state unreadable: " + e.Message; }
            string report = $"HANG: no frame finished for {quietS:0} s (cap {StallS:0} s). Last step reached: '{_phase}' in frame {Interlocked.Read(ref _frames)}.\n"
                + state + "\n"
                + "If the last step is 'drawn' the frame's own code finished and the renderer never came back (a GPU driver stall);"
                + " otherwise the named step is the loop that never ends.\n";
            Console.Error.WriteLine(report);
            try { if (_reportPath != null) File.WriteAllText(_reportPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}\n{report}"); } catch { }
            System.Environment.FailFast(report);
        }
    }

    public void Dispose() => _running = false;
}

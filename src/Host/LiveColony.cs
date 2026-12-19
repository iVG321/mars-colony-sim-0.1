using System.Collections.Concurrent;
using System.Diagnostics;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.Host;

/// <summary>
/// A colony running on its own thread, for the View. The sim thread takes the queued orders, steps whole ticks at the
/// chosen speed, and publishes a fresh snapshot after each batch; the forecast runs on a pool thread on a copy. The
/// View never waits on the sim: it reads the newest snapshot and places colonists between ticks from their legs.
/// Saves are taken between ticks on the sim thread (a copy of the colony) and written on a pool thread; with an autosave
/// path it saves there once per sol, at midnight.
/// </summary>
public sealed class LiveColony : IDisposable
{
    readonly ColonyHost _host;
    readonly ConcurrentQueue<Order> _orders = new();
    readonly Thread _thread;
    readonly double _horizonSols, _forecastEveryS;
    volatile bool _running = true;
    volatile Published _latest;
    volatile ForecastSnapshot? _forecast;
    volatile bool _forecastBusy;
    double _speed;
    readonly ConcurrentQueue<(string Path, TaskCompletionSource<SaveCost> Done)> _saves = new();
    readonly ConcurrentQueue<(string Id, TaskCompletionSource<ForecastSnapshot> Done)> _whatIfs = new();
    readonly object _writeLock = new();
    readonly string? _autosavePath;
    long _autosaveSol;
    volatile bool _autosaveBusy;
    int _writesPending;

    sealed record Published(ColonySnapshot Snap, long Stamp, double Speed, long Orders = 0);
    long _ordersSent, _ordersApplied;

    /// <summary>Ticks per real second at 1x.</summary>
    public double TicksPerSecondAt1x { get; }
    public ColonyHost Host => _host;

    public LiveColony(ColonyHost host, double ticksPerSecondAt1x, double horizonSols, double forecastEveryHours = 1, string? autosavePath = null)
    {
        _host = host;
        TicksPerSecondAt1x = ticksPerSecondAt1x;
        _horizonSols = horizonSols;
        _forecastEveryS = forecastEveryHours * 3600;
        _autosavePath = autosavePath;
        _autosaveSol = SolNow;
        _latest = new Published(host.Snapshot(), Stopwatch.GetTimestamp(), 0);
        _thread = new Thread(Loop) { IsBackground = true, Name = "sim" };
    }

    /// <summary>Runs ahead before the thread starts (the --skip-to switch). Standing orders (the scenario's script) fire as they would live.</summary>
    public void SkipTo(double sol)
    {
        long ticks = (long)Math.Ceiling(sol * _host.SolS / _host.TickS) - _host.Tick;
        _host.Step((int)Math.Max(0, ticks));
        _autosaveSol = SolNow;
        _latest = new Published(_host.Snapshot(), Stopwatch.GetTimestamp(), 0);
    }

    long SolNow => (long)Math.Floor(_host.TimeS / _host.SolS);

    /// <summary>Saves the colony to a file between two ticks. The task ends when the file is written (or fails with the reason).</summary>
    public Task<SaveCost> Save(string path)
    {
        var done = new TaskCompletionSource<SaveCost>(TaskCreationOptions.RunContinuationsAsynchronously);
        _saves.Enqueue((path, done));
        if (!_thread.IsAlive) TakeSaves(); // not started yet (or stopped): save on this thread
        return done.Task;
    }

    /// <summary>The last autosave: when (sol), what it cost, or why it failed.</summary>
    public (double Sol, SaveCost Cost, string? Error)? LastAutosave { get; private set; }

    public void Start() => _thread.Start();

    public void Order(Order order) { Interlocked.Increment(ref _ordersSent); _orders.Enqueue(order); }

    /// <summary>Orders handed in so far, and how many of them the newest snapshot already shows: a view that waits for the second to
    /// reach the first redraws its words the moment the order shows, not on its next routine refresh.</summary>
    public long OrdersSent => Interlocked.Read(ref _ordersSent);
    public long OrdersInLatest => _latest.Orders;

    /// <summary>0 = paused; 1, 3, 6, 10 = the speed ladder.</summary>
    public double Speed { get => Volatile.Read(ref _speed); set => Volatile.Write(ref _speed, Math.Max(0, value)); }

    public ColonySnapshot Latest => _latest.Snap;
    public ForecastSnapshot? Forecast => _forecast;

    /// <summary>Sim seconds now, between the newest snapshot's tick and the next one, for placing colonists on their legs.</summary>
    public double TimeNowS
    {
        get
        {
            var p = _latest;
            double realS = (Stopwatch.GetTimestamp() - p.Stamp) / (double)Stopwatch.Frequency;
            double ticks = Math.Clamp(realS * p.Speed * TicksPerSecondAt1x, 0, 1);
            return p.Snap.TimeS + ticks * p.Snap.TickS;
        }
    }

    // ---- measured on the sim thread
    public double MsPerTick { get; private set; }
    public double MsPerSnapshot { get; private set; }
    /// <summary>Sim thread busy time per real second, in ms (steps + snapshots).</summary>
    public double BusyMsPerSecond { get; private set; }
    public double TicksPerSecond { get; private set; }
    public double ForecastSeconds { get; private set; }

    void Loop()
    {
        long last = Stopwatch.GetTimestamp();
        double owed = 0, lastForecastAt = double.NegativeInfinity;
        double busyAcc = 0, ticksAcc = 0, windowS = 0;
        bool forecastWanted = true;
        while (_running)
        {
            long now = Stopwatch.GetTimestamp();
            double realS = (now - last) / (double)Stopwatch.Frequency;
            last = now;
            double speed = Speed;
            bool changed = false;
            while (_orders.TryDequeue(out var o)) { _host.Order(o); changed = true; forecastWanted = true; _ordersApplied++; }
            if (changed) _host.ApplyOrders();
            TakeSaves();
            TakeWhatIfs();

            owed = speed > 0 ? Math.Min(owed + realS * speed * TicksPerSecondAt1x, speed * TicksPerSecondAt1x * 0.25 + 1) : 0;
            int steps = 0;
            long b0 = Stopwatch.GetTimestamp();
            while (owed >= 1 && _running)
            {
                long t0 = Stopwatch.GetTimestamp();
                _host.Step();
                double ms = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
                MsPerTick = MsPerTick <= 0 ? ms : MsPerTick * 0.95 + ms * 0.05;
                owed -= 1; steps++;
                if ((Stopwatch.GetTimestamp() - b0) * 1000.0 / Stopwatch.Frequency > 40) { owed = 0; break; } // never fall behind into a spiral
            }
            if (steps > 0 && _autosavePath != null && SolNow > _autosaveSol && !_autosaveBusy) Autosave();
            if (steps > 0 || changed)
            {
                long s0 = Stopwatch.GetTimestamp();
                var snap = _host.Snapshot();
                double ms = (Stopwatch.GetTimestamp() - s0) * 1000.0 / Stopwatch.Frequency;
                MsPerSnapshot = MsPerSnapshot <= 0 ? ms : MsPerSnapshot * 0.9 + ms * 0.1;
                _latest = new Published(snap, Stopwatch.GetTimestamp(), speed, _ordersApplied);
            }
            else if (_latest.Speed != speed) _latest = _latest with { Stamp = Stopwatch.GetTimestamp(), Speed = speed };
            busyAcc += (Stopwatch.GetTimestamp() - b0) * 1000.0 / Stopwatch.Frequency;
            ticksAcc += steps; windowS += realS;
            if (windowS >= 1) { BusyMsPerSecond = busyAcc / windowS; TicksPerSecond = ticksAcc / windowS; busyAcc = ticksAcc = windowS = 0; }

            if (!_forecastBusy && (forecastWanted || _host.TimeS - lastForecastAt >= _forecastEveryS))
            {
                forecastWanted = false; lastForecastAt = _host.TimeS; _forecastBusy = true;
                var job = _host.PrepareForecast(_horizonSols);
                Task.Run(() =>
                {
                    var f0 = Stopwatch.GetTimestamp();
                    try { _forecast = job(); }
                    finally { ForecastSeconds = (Stopwatch.GetTimestamp() - f0) / (double)Stopwatch.Frequency; _forecastBusy = false; }
                });
            }

            // sleep until the next tick is due (or a short nap while paused, to pick up orders)
            double waitMs = speed > 0 ? Math.Max(0, (1 - owed) / (speed * TicksPerSecondAt1x) * 1000) : 15;
            Thread.Sleep((int)Math.Clamp(waitMs, 1, 15));
        }
    }

    /// <summary>The forecast with one building switched off (a what-if): the copy is taken between two ticks, run on a pool thread.</summary>
    public Task<ForecastSnapshot> ForecastWithout(string buildingId)
    {
        var done = new TaskCompletionSource<ForecastSnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
        _whatIfs.Enqueue((buildingId, done));
        if (!_thread.IsAlive) TakeWhatIfs();
        return done.Task;
    }

    void TakeWhatIfs()
    {
        while (_whatIfs.TryDequeue(out var req))
        {
            Func<ForecastSnapshot> job;
            try { job = _host.PrepareWithout(req.Id); }
            catch (Exception e) { req.Done.SetException(e); continue; }
            var done = req.Done;
            Task.Run(() =>
            {
                try { done.SetResult(job()); }
                catch (Exception e) { done.SetException(e); }
            });
        }
    }

    void TakeSaves()
    {
        while (_saves.TryDequeue(out var req))
        {
            Func<string, SaveCost> job;
            try { job = _host.PrepareSave(); }
            catch (Exception e) { req.Done.SetException(e); continue; }
            var (path, done) = req;
            Interlocked.Increment(ref _writesPending);
            Task.Run(() =>
            {
                try { lock (_writeLock) done.SetResult(job(path)); }
                catch (Exception e) { done.SetException(e); }
                finally { Interlocked.Decrement(ref _writesPending); }
            });
        }
    }

    /// <summary>Once per sol: the copy is taken here between ticks, the file is written on a pool thread.</summary>
    void Autosave()
    {
        _autosaveSol = SolNow;
        _autosaveBusy = true;
        double sol = _host.TimeS / _host.SolS;
        var job = _host.PrepareSave();
        string path = _autosavePath!;
        Interlocked.Increment(ref _writesPending);
        Task.Run(() =>
        {
            try { lock (_writeLock) LastAutosave = (sol, job(path), null); }
            catch (Exception e) { LastAutosave = (sol, default, e.Message); }
            finally { _autosaveBusy = false; Interlocked.Decrement(ref _writesPending); }
        });
    }

    public void Dispose()
    {
        _running = false;
        if (_thread.IsAlive) _thread.Join(500);
        SpinWait.SpinUntil(() => Volatile.Read(ref _writesPending) == 0, 10000); // a save being written finishes first
    }
}

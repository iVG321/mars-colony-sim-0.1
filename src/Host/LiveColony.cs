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
    const double ForecastEveryS = 3600;
    volatile bool _running = true;
    volatile Published _latest;
    volatile ForecastSnapshot? _forecast;
    volatile bool _forecastBusy;
    double _speed;
    readonly ConcurrentQueue<(string Path, TaskCompletionSource<SaveCost> Done)> _saves = new();
    readonly ConcurrentQueue<(IReadOnlyList<string> Ids, TaskCompletionSource<ForecastSnapshot> Done)> _whatIfs = new();
    readonly object _writeLock = new();
    readonly AutoResetEvent _wake = new(false);   // an order wakes the sim thread from its nap at once
    readonly string? _autosavePath;
    long _autosaveSol;
    volatile bool _autosaveBusy;
    int _writesPending;

    /// <summary>A snapshot and the view's clock for it: Phase ticks past the snapshot's time at Stamp, then Speed on from there. The clock is
    /// the sim thread's own pacing (its owed part of a tick), so it runs on unbroken across a publish: an order taken mid-tick, a pause or a
    /// change of speed republishes without setting it back to the tick's start (that set-back drew every walking colonist up to a tick's
    /// walk backwards for a moment, then forwards again when the tick landed: the hop on a right-click).</summary>
    sealed record Published(ColonySnapshot Snap, long Stamp, double Speed, long Orders = 0, double Phase = 0);
    long _ordersApplied;

    /// <summary>Ticks per real second at 1x: data/clock.json, or what the caller asks for.</summary>
    public double TicksPerSecondAt1x { get; }

    public LiveColony(ColonyHost host, double? ticksPerSecondAt1x = null, string? autosavePath = null)
    {
        _host = host;
        TicksPerSecondAt1x = ticksPerSecondAt1x ?? host.Data.Clock.GameSPerRealS / host.TickS;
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

    public void Order(Order order) { _ordersGiven++; _orders.Enqueue(order); _wake.Set(); }

    /// <summary>How many orders the view has given: once OrdersInLatest is as many, the snapshot shows them all. The view's thread only.</summary>
    public long OrdersGiven => _ordersGiven;
    long _ordersGiven;

    /// <summary>How many of the orders handed in the newest snapshot already shows: a view that watches it redraws its words the moment
    /// the order shows, not on its next routine refresh.</summary>
    public long OrdersInLatest => _latest.Orders;

    /// <summary>What the player picked: 0 = paused; else one of the speeds of data/clock.json.</summary>
    public double Speed { get => Volatile.Read(ref _speed); set => Volatile.Write(ref _speed, Math.Max(0, value)); }

    double _night = 1, _ranAt = 1;
    volatile bool _nightHeld;
    /// <summary>What the hour makes of it: 1 by day, more in the small hours (data/clock.json).</summary>
    public double Night => Volatile.Read(ref _night);
    /// <summary>How fast the clock really runs: the picked speed and the hour.</summary>
    public double Pace => Speed * Night;
    /// <summary>No faster nights for now: what was picked is what runs, till this night is over or somebody sets it back.</summary>
    public bool NightHeld { get => _nightHeld; set => _nightHeld = value; }

    double NightNow(double owed, double speed)
    {
        if (speed > 0) _ranAt = speed;   // stopped half way through the ease, it stays half way
        double night = _host.Data.Clock.Night(_host.LocalHour + owed * _host.TickS / _host.SolS * 24, _host.SolS, _ranAt);
        if (night == 1) _nightHeld = false;   // day: the next night is a new one
        return _nightHeld ? 1 : night;
    }

    public ColonySnapshot Latest => _latest.Snap;
    public ForecastSnapshot? Forecast => _forecast;

    /// <summary>Sim seconds now, between the newest snapshot's tick and the next one, for placing colonists on their legs.</summary>
    public double TimeNowS => TimeOf(_latest);

    /// <summary>The newest snapshot and the sim time to draw it at, read together (a snapshot published between two reads cannot pair one
    /// snapshot's legs with the other's clock).</summary>
    public (ColonySnapshot Snap, double TimeS) Now { get { var p = _latest; return (p.Snap, TimeOf(p)); } }

    double TimeOf(Published p)
    {
        double realS = (Stopwatch.GetTimestamp() - p.Stamp) / (double)Stopwatch.Frequency;
        double ticks = Math.Clamp(p.Phase + realS * p.Speed * TicksPerSecondAt1x, 0, 1);
        return p.Snap.TimeS + ticks * p.Snap.TickS;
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
        long lastForecastStamp = 0;
        double busyAcc = 0, ticksAcc = 0, windowS = 0;
        bool forecastWanted = true;
        while (_running)
        {
            long now = Stopwatch.GetTimestamp();
            double realS = (now - last) / (double)Stopwatch.Frequency;
            last = now;
            double night = NightNow(owed, Speed), speed = Speed * night;
            Volatile.Write(ref _night, night);
            bool changed = false, flipped = false;
            while (_orders.TryDequeue(out var o)) { _host.Order(o); changed = true; forecastWanted = true; flipped |= o is PowerModeOrder; _ordersApplied++; }
            // taken at the moment the view shows now: a colonist's walk is cut where they are drawn and their new one starts there, this frame
            if (changed) _host.ApplyOrders(TimeNowS);
            if (flipped) LookAhead();
            TakeSaves();
            TakeWhatIfs();

            // paused, the part of a tick already shown is kept: the clock stands still and goes on from there
            owed = speed > 0 ? Math.Min(owed + realS * speed * TicksPerSecondAt1x, speed * TicksPerSecondAt1x * 0.25 + 1) : owed;
            int steps = 0;
            long b0 = Stopwatch.GetTimestamp();
            while (owed >= 1 && _running)
            {
                long t0 = Stopwatch.GetTimestamp();
                _host.Step();
                double ms = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
                MsPerTick = MsPerTick <= 0 ? ms : MsPerTick * 0.95 + ms * 0.05;
                owed -= 1; steps++;
                if ((Stopwatch.GetTimestamp() - b0) * 1000.0 / Stopwatch.Frequency > 40) { owed -= Math.Floor(owed); break; } // never fall behind into a spiral (whole ticks dropped, the clock's place in the tick kept)
            }
            if (steps > 0 && _autosavePath != null && SolNow > _autosaveSol && !_autosaveBusy) Autosave();
            if (steps > 0 || changed)
            {
                long s0 = Stopwatch.GetTimestamp();
                var snap = _host.Snapshot();
                double ms = (Stopwatch.GetTimestamp() - s0) * 1000.0 / Stopwatch.Frequency;
                MsPerSnapshot = MsPerSnapshot <= 0 ? ms : MsPerSnapshot * 0.9 + ms * 0.1;
                _latest = new Published(snap, now, speed, _ordersApplied, Math.Min(owed, 1));
            }
            else if (_latest.Speed != speed) _latest = _latest with { Stamp = now, Speed = speed, Phase = Math.Min(owed, 1) };
            busyAcc += (Stopwatch.GetTimestamp() - b0) * 1000.0 / Stopwatch.Frequency;
            ticksAcc += steps; windowS += realS;
            if (windowS >= 1) { BusyMsPerSecond = busyAcc / windowS; TicksPerSecond = ticksAcc / windowS; busyAcc = ticksAcc = windowS = 0; }

            if (!_forecastBusy && (forecastWanted || _host.TimeS - lastForecastAt >= ForecastEveryS
                && Stopwatch.GetElapsedTime(lastForecastStamp).TotalSeconds >= ForecastSeconds / _host.Data.Spine.ForecastBusyShare))
            {
                forecastWanted = false; lastForecastAt = _host.TimeS; lastForecastStamp = Stopwatch.GetTimestamp(); _forecastBusy = true;
                var job = _host.PrepareForecast(_host.Data.Spine.ForecastSols(_latest.Snap.Crew.Alive));
                Task.Run(() =>
                {
                    var f0 = Stopwatch.GetTimestamp();
                    try { var f = job(); lock (_lookLock) _forecast = _look is { } l && l.PowerMode != f.PowerMode && l.StartSol >= f.StartSol ? f.WithLook(l) : f; }
                    finally { ForecastSeconds = (Stopwatch.GetTimestamp() - f0) / (double)Stopwatch.Frequency; _forecastBusy = false; }
                });
            }

            // sleep until the next tick is due (or a short nap while paused, to pick up orders)
            double waitMs = speed > 0 ? Math.Max(0, (1 - owed) / (speed * TicksPerSecondAt1x) * 1000) : 15;
            _wake.WaitOne((int)Math.Clamp(waitMs, 1, 15));
        }
    }

    readonly object _lookLock = new();
    ForecastSnapshot? _look;
    int _lookNr;

    /// <summary>Somebody turned the power switch: a short run at once, hung on the long forecast till that has been run again. Only the last flip's counts.</summary>
    void LookAhead()
    {
        var job = _host.PrepareLook();
        int nr = Interlocked.Increment(ref _lookNr);
        Task.Run(() =>
        {
            var look = job();
            lock (_lookLock)
            {
                if (nr != Volatile.Read(ref _lookNr)) return;
                _look = look;
                if (_forecast is not { } f) _forecast = look;   // just loaded: better a few sols than nothing, till the long one is there
                else if (f.PowerMode != look.PowerMode) _forecast = f.WithLook(look);
            }
        });
    }

    /// <summary>The forecast with these buildings switched off (a what-if): the copy is taken between two ticks, run on a pool thread.</summary>
    public Task<ForecastSnapshot> ForecastWithout(IReadOnlyList<string> buildingIds)
    {
        var done = new TaskCompletionSource<ForecastSnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
        _whatIfs.Enqueue((buildingIds, done));
        if (!_thread.IsAlive) TakeWhatIfs();
        return done.Task;
    }

    void TakeWhatIfs()
    {
        while (_whatIfs.TryDequeue(out var req))
        {
            Func<ForecastSnapshot> job;
            try { job = _host.PrepareWithout(req.Ids); }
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
        _wake.Set();
        if (_thread.IsAlive) _thread.Join(500);
        SpinWait.SpinUntil(() => Volatile.Read(ref _writesPending) == 0, 10000); // a save being written finishes first
    }
}

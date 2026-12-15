using System.Collections.Concurrent;
using System.Diagnostics;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.Host;

/// <summary>
/// A colony running on its own thread, for the View. The sim thread takes the queued orders, steps whole ticks at the
/// chosen speed, and publishes a fresh snapshot after each batch; the forecast runs on a pool thread on a copy. The
/// View never waits on the sim: it reads the newest snapshot and places colonists between ticks from their legs.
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
    double[] _nextScript;

    sealed record Published(ColonySnapshot Snap, long Stamp, double Speed);

    /// <summary>Ticks per real second at 1x.</summary>
    public double TicksPerSecondAt1x { get; }
    public ColonyHost Host => _host;

    public LiveColony(ColonyHost host, double ticksPerSecondAt1x, double horizonSols, double forecastEveryHours = 1)
    {
        _host = host;
        TicksPerSecondAt1x = ticksPerSecondAt1x;
        _horizonSols = horizonSols;
        _forecastEveryS = forecastEveryHours * 3600;
        _nextScript = host.Scenario.Script.Select(s => s.EverySols).ToArray();
        _latest = new Published(host.Snapshot(), Stopwatch.GetTimestamp(), 0);
        _thread = new Thread(Loop) { IsBackground = true, Name = "sim" };
    }

    /// <summary>Runs ahead before the thread starts (the --skip-to switch). Scenario script lines fire as they would live.</summary>
    public void SkipTo(double sol)
    {
        long ticks = (long)Math.Ceiling(sol * _host.SolS / _host.TickS) - _host.Tick;
        for (long t = 0; t < ticks; t++) { Script(); _host.Step(); }
        _latest = new Published(_host.Snapshot(), Stopwatch.GetTimestamp(), 0);
    }

    public void Start() => _thread.Start();

    public void Order(Order order) => _orders.Enqueue(order);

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
            while (_orders.TryDequeue(out var o)) { _host.Order(o); changed = true; forecastWanted = true; }

            owed = speed > 0 ? Math.Min(owed + realS * speed * TicksPerSecondAt1x, speed * TicksPerSecondAt1x * 0.25 + 1) : 0;
            int steps = 0;
            long b0 = Stopwatch.GetTimestamp();
            while (owed >= 1 && _running)
            {
                Script();
                long t0 = Stopwatch.GetTimestamp();
                _host.Step();
                double ms = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
                MsPerTick = MsPerTick <= 0 ? ms : MsPerTick * 0.95 + ms * 0.05;
                owed -= 1; steps++;
                if ((Stopwatch.GetTimestamp() - b0) * 1000.0 / Stopwatch.Frequency > 40) { owed = 0; break; } // never fall behind into a spiral
            }
            if (steps > 0 || changed)
            {
                long s0 = Stopwatch.GetTimestamp();
                var snap = _host.Snapshot();
                double ms = (Stopwatch.GetTimestamp() - s0) * 1000.0 / Stopwatch.Frequency;
                MsPerSnapshot = MsPerSnapshot <= 0 ? ms : MsPerSnapshot * 0.9 + ms * 0.1;
                _latest = new Published(snap, Stopwatch.GetTimestamp(), speed);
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

    void Script()
    {
        double sol = _host.TimeS / _host.SolS;
        for (int k = 0; k < _nextScript.Length; k++)
        {
            var line = _host.Scenario.Script[k];
            if (line.EverySols <= 0 || sol < _nextScript[k]) continue;
            _nextScript[k] += line.EverySols;
            if (line.Order == "eva") _host.Order(new EvaOrder(line.Target));
        }
    }

    public void Dispose()
    {
        _running = false;
        if (_thread.IsAlive) _thread.Join(500);
    }
}

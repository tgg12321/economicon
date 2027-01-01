// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Mercator.Core;
using Mercator.Core.Jobs;
using Mercator.Reports;
using Microsoft.Extensions.Logging;

namespace Mercator.Host;

internal sealed partial class SimulationDriver : IDisposable
{
    // The rate that holds a run where it is rather than naming ticks a second at all.
    private const int Paused = 0;

    // The rates a schedule can keep. The simulation thread waits in whole milliseconds, so an interval under
    // one of them cannot be paced; anything slower than one tick a second is a pause with extra steps.
    private const int SlowestTicksPerSecond = 1;
    private const int FastestTicksPerSecond = 1000;

    private readonly JsonLinesLogger _logger;
    private readonly JobScheduler _jobs;
    private readonly SessionPort _session;
    private readonly Thread _thread;
    private readonly AutoResetEvent _wake;
    private volatile bool _stopping;
    private readonly TimeProvider _clock;
    private readonly (int Rate, long Tick)[] _controls;

    // The one buffer every state answer is written into, sized once: a query asked every frame would
    // otherwise grow a buffer per answer (performance rule). An answer longer than the size asked for is
    // refused rather than handed over, so the buffer stays the size the host started with.
    private readonly MemoryStream _answer;
    private readonly int _answerBytes;
    private long _requested;
    private long _applied;
    private long _collected;
    private int _rejected;
    private long _tick;
    private long _waiting = -1;
    private long _passes;

    private Exception? _fault;
    private bool _observed;

    // Single producer and consumer. The frame owns a slot until publishing _queued.
    // The driver owns it through Submit, then publishes _submitted. Only the frame
    // retires results, so even unread target ticks have reserved space.
    private readonly Order[] _orders;
    private long _queued;
    private long _submitted;
    private long _retired;
    private int _refused;

    internal SimulationDriver(JsonLinesLogger logger, int workers, int capacity, int payloadBytes,
        int answerBytes, Func<JobScheduler, SessionPort> build, TimeProvider clock, CrashGuard? guard)
    {
        _guard = guard;
        _clock = clock;
        _answerBytes = answerBytes;
        _answer = new MemoryStream(answerBytes);
        _controls = new (int, long)[capacity];
        _orders = new Order[capacity];
        for (var i = 0; i < capacity; i++)
        {
            _orders[i] = new Order(payloadBytes);
        }

        _logger = logger;
        _jobs = new JobScheduler(workers);
        try
        {
            _session = build(_jobs);
            _tick = _session.Tick();
            _thread = new Thread(Run) { Name = "Simulation", IsBackground = true };
            _wake = new AutoResetEvent(false);
            _thread.Start();
        }
        catch
        {
            _wake?.Dispose();
            _jobs.Dispose();
            throw;
        }
    }

    internal long Tick => Volatile.Read(ref _tick);
    internal long WaitingOnTurn => Volatile.Read(ref _waiting);
    internal long Passes => Volatile.Read(ref _passes);

    internal void CheckFault(bool stopping = false)
    {
        if ((!stopping || !_observed) && Volatile.Read(ref _fault) is { } fault)
        {
            _observed = true;
            throw TheFaultAsTheFrameSeesIt(fault);
        }
    }

    internal void QueueOrder(int slot, NamespacedId type, ReadOnlySpan<byte> payload)
    {
        if (!TryQueueOrder(slot, type, payload))
        {
            throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
                $"Order capacity {_orders.Length} exhausted. Collect submission results."));
        }
    }

    internal bool TryQueueOrder(int slot, NamespacedId type, ReadOnlySpan<byte> payload)
    {
        CheckFault();
        if (_stopping)
        {
            throw new InvalidOperationException("Simulation is stopping.");
        }

        var order = _orders[_queued % _orders.Length];
        if (payload.Length > order.Data.Length)
        {
            Interlocked.Increment(ref _refused);
            throw new ArgumentException(string.Create(CultureInfo.InvariantCulture,
                $"Order payload exceeds {order.Data.Length} bytes."), nameof(payload));
        }

        if (_queued - _retired == _orders.Length)
        {
            Interlocked.Increment(ref _refused);
            return false;
        }

        order.Slot = slot;
        order.Type = type;
        order.Length = payload.Length;
        payload.CopyTo(order.Data);
        Volatile.Write(ref _queued, _queued + 1);
        _wake.Set();
        return true;
    }

    internal bool TryReadTarget(out long targetTick)
    {
        if (_retired == Volatile.Read(ref _submitted))
        {
            targetTick = -1;
            return false;
        }

        targetTick = _orders[_retired++ % _orders.Length].Target;
        return true;
    }

    private void SubmitPending()
    {
        var end = Volatile.Read(ref _queued);
        while (_submitted < end)
        {
            var order = _orders[_submitted % _orders.Length];
            order.Target = _session.Submit(order.Slot, order.Type, order.Data.AsSpan(0, order.Length));
            Volatile.Write(ref _submitted, _submitted + 1);
        }
    }

    private void LogRefusals()
    {
        var refused = Interlocked.Exchange(ref _rejected, 0);
        if (refused != 0)
        {
            _logger.Write(LogLevel.Warning, "Refused {Count} speed controls with capacity {Capacity}",
                refused, _controls.Length);
        }

        var count = Interlocked.Exchange(ref _refused, 0);
        if (count != 0)
        {
            _logger.Write(LogLevel.Warning, "Refused {Count} orders with capacity {Capacity} and byte limit {Limit}",
                count, _orders.Length, _orders[0].Data.Length);
        }
    }

    internal void QueueSpeed(int rate)
    {
        CheckFault();
        var invalid = rate != Paused && rate is < SlowestTicksPerSecond or > FastestTicksPerSecond;
        if (_stopping || invalid || _requested - _collected == _controls.Length)
        {
            Interlocked.Increment(ref _rejected);
            _wake.Set();
            if (_stopping)
            {
                throw new InvalidOperationException("Simulation is stopping.");
            }

            if (invalid)
            {
                throw new ArgumentOutOfRangeException(nameof(rate), rate, string.Create(CultureInfo.InvariantCulture,
                    $"Expected {Paused} to pause, or {SlowestTicksPerSecond} to {FastestTicksPerSecond} ticks per second."));
            }

            throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
                $"Cannot queue speed {rate}. Capacity {_controls.Length} exhausted. Collect speed results."));
        }

        _controls[_requested % _controls.Length].Rate = rate;
        Volatile.Write(ref _requested, _requested + 1);
        SpeedAsked = rate;
        _wake.Set();
    }

    internal bool TryReadSpeed(out int rate, out long tick)
    {
        CheckFault();
        if (_collected == Volatile.Read(ref _applied))
        {
            rate = -1;
            tick = -1;
            return false;
        }

        (rate, tick) = _controls[_collected++ % _controls.Length];
        return true;
    }

    internal void RequestStop()
    {
        _stopping = true;
        _wake.Set();
    }

    public void Dispose()
    {
        RequestStop();
        _thread.Join();
        _answer.Dispose();
        _wake.Dispose();
        _settled.Dispose();
        _jobs.Dispose();
        LogRefusals();
        _logger.Write(LogLevel.Information, "Simulation stopped on thread {Thread} at tick {Tick}",
            _thread.ManagedThreadId, Tick);
    }

    private sealed class Order(int bytes)
    {
        internal readonly byte[] Data = new byte[bytes];
        internal int Slot;
        internal NamespacedId Type;
        internal int Length;
        internal long Target;
    }

    private void ApplyPending(ref int rate, ref long start)
    {
        // Close the batch before testing the deadline. Requests arriving during an
        // advance belong to the next boundary, even when that advance is slow.
        var end = Volatile.Read(ref _requested);
        while (_applied < end)
        {
            ref var control = ref _controls[_applied % _controls.Length];
            control.Tick = Tick;
            rate = control.Rate;
            start = _clock.GetTimestamp();
            _logger.Write(LogLevel.Information, "Applied speed {Rate} at scheduled tick {Tick}",
                rate, control.Tick);
            Volatile.Write(ref _applied, _applied + 1);
        }
    }

    /// <summary>Run one tick if the session can, and carry what it published out to the frame.</summary>
    private bool TryRunOneTick()
    {
        if (!_session.TryAdvance())
        {
            Volatile.Write(ref _waiting, Tick);
            return false;
        }

        Volatile.Write(ref _waiting, -1);
        var closed = _session.Tick() - 1;

        // Carried before the new tick is published, so a frame that sees the tick finds that tick's events
        // already in the buffer. Tick is the tick the session runs next, so the one that closed is one behind.
        _session.TakeEvents?.Invoke(closed);
        Volatile.Write(ref _tick, closed + 1);
        return true;
    }

    private void RunOnSchedule(int rate, ref long start)
    {
        // Whole clock ticks and not whole milliseconds: a rate that does not divide a second into whole
        // milliseconds (80 ticks a second is 12.5 of them) would otherwise be rounded down to a shorter
        // interval and run faster than it was asked to.
        var interval = TimeSpan.FromTicks(TimeSpan.TicksPerSecond / rate);
        var now = _clock.GetTimestamp();
        var remaining = interval - _clock.GetElapsedTime(start, now);
        if (remaining > TimeSpan.Zero)
        {
            _wake.WaitOne((int)Math.Ceiling(remaining.TotalMilliseconds));
            return;
        }

        if (TryRunOneTick())
        {
            var finished = _clock.GetTimestamp();
            start = _clock.GetElapsedTime(now, finished) >= interval ? finished : now;
        }
        else
        {
            _wake.WaitOne(1);
        }
    }

    private void AnswerWhatWasAsked()
    {
        AnswerStateHash();
        AnswerStateCopy();
        AnswerTheStateQuery();
    }

    private void Run()
    {
        try
        {
            _logger.Write(LogLevel.Information, "Simulation started on thread {Thread} with {Workers} threads",
                Environment.CurrentManagedThreadId, _jobs.ThreadCount);
            var rate = UsualTicksPerSecond;
            var onlyInSteps = _clock is RecordingClock;
            var start = _clock.GetTimestamp();
            while (!_stopping)
            {
                var settling = Volatile.Read(ref _settling);
                var stepping = Volatile.Read(ref _stepping) > 0;
                LogRefusals();
                SubmitPending();
                if (_stopping)
                {
                    break;
                }

                ApplyPending(ref rate, ref start);
                AnswerWhatWasAsked();

                // Counted once everything the client had queued when this pass began has been answered, so
                // a client that is waiting can tell a simulation which passed its request by from one that
                // has not been given a core. Written by this thread alone.
                Volatile.Write(ref _passes, _passes + 1);
                if (stepping)
                {
                    RunAStep(ref start);
                }
                else if (settling)
                {
                    Settled();
                }
                else if (rate == Paused || onlyInSteps)
                {
                    _wake.WaitOne();
                }
                else
                {
                    RunOnSchedule(rate, ref start);
                }
            }
        }
        catch (Exception cause)
        {
            // The top of the simulation thread. The fault is kept for the frame to find, which is where a
            // crash guard reports it (SimulationDriver.Crashes).
            TheWorldBroke(cause);
        }
    }
}

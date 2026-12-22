// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Core.Jobs;
using Microsoft.Extensions.Logging;

namespace Economicon.Host;

internal sealed class SimulationDriver : IDisposable
{
    private readonly JsonLinesLogger _logger;
    private readonly JobScheduler _jobs;
    private readonly SessionPort _session;
    private readonly Thread _thread;
    private readonly AutoResetEvent _wake;
    private volatile bool _stopping;
    private readonly TimeProvider _clock;
    private readonly (int Rate, long Tick)[] _controls;
    private long _requested;
    private long _applied;
    private long _collected;
    private int _rejected;
    private long _tick;
    private long _waiting = -1;

    // One step at a time, handed to the simulation thread and answered back. _stepping counts the ticks it
    // still has to run; _stepped carries the boundary it finished at, read once like every other answer.
    private const long NoAnswer = long.MinValue;
    private long _stepping;
    private long _stepped = NoAnswer;

    // A state hash asked for at a boundary. The simulation thread reads the stores, so nothing else reads
    // them while a tick is changing them.
    private int _hashAsked;
    private long _hashTick = NoAnswer;
    private ulong _hashState;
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
        Func<JobScheduler, SessionPort> build, TimeProvider clock)
    {
        _clock = clock;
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

    internal void CheckFault(bool stopping = false)
    {
        if ((!stopping || !_observed) && Volatile.Read(ref _fault) is { } fault)
        {
            _observed = true;
            throw new InvalidOperationException(
                string.Create(CultureInfo.InvariantCulture, $"Simulation failed at tick {Tick}."), fault);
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
        var invalid = rate is not (0 or 10 or 20 or 40);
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
                throw new ArgumentOutOfRangeException(nameof(rate), rate, "Expected 0, 10, 20 or 40 ticks per second.");
            }

            throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
                $"Cannot queue speed {rate}. Capacity {_controls.Length} exhausted. Collect speed results."));
        }

        _controls[_requested % _controls.Length].Rate = rate;
        Volatile.Write(ref _requested, _requested + 1);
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

    /// <summary>Run exactly this many ticks, whatever the schedule says, and answer the boundary reached.</summary>
    internal void QueueStep(long ticks)
    {
        CheckFault();
        if (ticks < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(ticks), ticks, "A step runs at least one tick.");
        }

        if (_stopping)
        {
            throw new InvalidOperationException("Simulation is stopping.");
        }

        if (Interlocked.CompareExchange(ref _stepping, ticks, 0) != 0)
        {
            throw new InvalidOperationException("Already stepping. Collect the step result.");
        }

        _wake.Set();
    }

    internal bool TryReadStep(out long tick)
    {
        CheckFault();
        tick = Interlocked.Exchange(ref _stepped, NoAnswer);
        return tick != NoAnswer;
    }

    /// <summary>Ask for the hash of the stores as they stand at the next boundary, running no tick for it.</summary>
    internal void QueueStateHash()
    {
        CheckFault();
        if (_stopping)
        {
            throw new InvalidOperationException("Simulation is stopping.");
        }

        Volatile.Write(ref _hashAsked, 1);
        _wake.Set();
    }

    internal bool TryReadStateHash(out long tick, out ulong hash)
    {
        CheckFault();
        tick = Volatile.Read(ref _hashTick);
        if (tick == NoAnswer)
        {
            hash = 0;
            return false;
        }

        // The hash was written before the tick that publishes it, so reading them in that order sees both.
        hash = _hashState;
        Volatile.Write(ref _hashTick, NoAnswer);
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
        _wake.Dispose();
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

    private void AnswerStateHash()
    {
        if (Interlocked.Exchange(ref _hashAsked, 0) == 0)
        {
            return;
        }

        _hashState = _session.StateHash();
        Volatile.Write(ref _hashTick, Tick);
    }

    private bool TryRunOneTick()
    {
        if (!_session.TryAdvance())
        {
            Volatile.Write(ref _waiting, Tick);
            return false;
        }

        Volatile.Write(ref _waiting, -1);
        Volatile.Write(ref _tick, _session.Tick());
        return true;
    }

    private void RunAStep(ref long start)
    {
        if (!TryRunOneTick())
        {
            _wake.WaitOne(1);
            return;
        }

        if (Interlocked.Decrement(ref _stepping) == 0)
        {
            Volatile.Write(ref _stepped, Tick);
            // Leave the schedule a whole interval away, so coming off a step never bursts through the ticks
            // the clock moved on while it ran.
            start = _clock.GetTimestamp();
        }
    }

    private void RunOnSchedule(int rate, ref long start)
    {
        var interval = TimeSpan.FromMilliseconds(1000 / rate);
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

    private void Run()
    {
        try
        {
            _logger.Write(LogLevel.Information, "Simulation started on thread {Thread} with {Workers} threads",
                Environment.CurrentManagedThreadId, _jobs.ThreadCount);
            var rate = 20;
            var start = _clock.GetTimestamp();
            while (!_stopping)
            {
                LogRefusals();
                SubmitPending();
                if (_stopping)
                {
                    break;
                }

                ApplyPending(ref rate, ref start);
                AnswerStateHash();
                if (Volatile.Read(ref _stepping) > 0)
                {
                    RunAStep(ref start);
                }
                else if (rate == 0)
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
            Volatile.Write(ref _fault, cause);
        }
    }
}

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
    private readonly ManualResetEventSlim _stop;
    private long _tick;
    private long _waiting = -1;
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
        Func<JobScheduler, SessionPort> build)
    {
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
            _stop = new ManualResetEventSlim();
            _thread.Start();
        }
        catch
        {
            _stop?.Dispose();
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
        CheckFault();
        if (_stop.IsSet)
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
            throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
                $"Order capacity {_orders.Length} exhausted. Collect submission results."));
        }

        order.Slot = slot;
        order.Type = type;
        order.Length = payload.Length;
        payload.CopyTo(order.Data);
        Volatile.Write(ref _queued, _queued + 1);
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
        var count = Interlocked.Exchange(ref _refused, 0);
        if (count != 0)
        {
            _logger.Write(LogLevel.Warning, "Refused {Count} orders with capacity {Capacity} and byte limit {Limit}",
                count, _orders.Length, _orders[0].Data.Length);
        }
    }

    internal void RequestStop() => _stop.Set();

    public void Dispose()
    {
        RequestStop();
        _thread.Join();
        _stop.Dispose();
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

    private void Run()
    {
        try
        {
            var owner = Environment.CurrentManagedThreadId;
            _logger.Write(LogLevel.Information, "Simulation started on thread {Thread} with {Workers} threads",
                owner, _jobs.ThreadCount);
            while (!_stop.IsSet)
            {
                LogRefusals();
                SubmitPending();
                if (_stop.IsSet)
                {
                    break;
                }

                if (_session.TryAdvance())
                {
                    Volatile.Write(ref _waiting, -1);
                    Volatile.Write(ref _tick, _session.Tick());
                }
                else
                {
                    Volatile.Write(ref _waiting, Tick);
                    _stop.Wait(1);
                }
            }
        }
        catch (Exception cause)
        {
            Volatile.Write(ref _fault, cause);
        }
    }
}

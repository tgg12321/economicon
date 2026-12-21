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

    internal SimulationDriver(JsonLinesLogger logger, int workers, Func<JobScheduler, SessionPort> build)
    {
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

    internal void CheckFault()
    {
        if (Interlocked.Exchange(ref _fault, null) is { } fault)
        {
            throw new InvalidOperationException(
                string.Create(CultureInfo.InvariantCulture, $"Simulation failed at tick {Tick}."), fault);
        }
    }

    public void Dispose()
    {
        _stop.Set();
        _thread.Join();
        _stop.Dispose();
        _jobs.Dispose();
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

            _logger.Write(LogLevel.Information, "Simulation stopped on thread {Thread}", owner);
        }
        catch (Exception cause)
        {
            Volatile.Write(ref _fault, cause);
        }
    }
}

// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;
using Mercator.Platform;

namespace Mercator.Host;

public sealed partial class GameHost
{
    /// <summary>
    /// The state answer buffer a host starts with when it asks for no size of its own: room for a page of
    /// some hundreds of rows of the stores the engine's own tools page over, which is what an inspector
    /// reads at once.
    /// </summary>
    public const int DefaultStateAnswerBytes = 64 * 1_024;

    /// <summary>
    /// Start a session using the supplied scheduler for the world. <paramref name="guard"/> is the crash
    /// guard a run installed, which the simulation thread tells when the world breaks; a host given none
    /// keeps a fault for the frame exactly as it did before (<see cref="SimulationDriver"/>).
    /// <paramref name="stateAnswerBytes"/> sizes the one buffer every state answer is written into
    /// (<see cref="QueueStateQuery"/>): a host that pages over wider stores starts with a larger one, and an
    /// answer above it is refused rather than growing the buffer a frame reads.
    /// </summary>
    public void StartSimulation(int workers, int capacity, int payloadBytes, Func<Core.Jobs.JobScheduler, SessionPort> build,
        TimeProvider? clock = null, int playerSlot = 0, Reports.CrashGuard? guard = null,
        int stateAnswerBytes = DefaultStateAnswerBytes)
    {
        RequireOwner();
        ArgumentNullException.ThrowIfNull(build);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(payloadBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(stateAnswerBytes);
        if (StopRequested)
        {
            throw new InvalidOperationException("Host is stopping.");
        }

        if (_driver is not null)
        {
            throw new InvalidOperationException("Simulation already started.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(playerSlot);
        var commands = new ActionCommands((type, payload) =>
        {
            RequireOwner(true);
            if (!Driver.TryQueueOrder(playerSlot, type, payload))
            {
                Report.RefusedOrders++;
            }
        }, payloadBytes);
        _driver = new SimulationDriver(
            _logger, workers, capacity, payloadBytes, stateAnswerBytes, build, clock ?? TimeProvider.System, guard);
        _commands = commands;
        _recordingClock = clock as RecordingClock;
    }

    /// <summary>Queue 1 to 1000 ticks per second (20 by default) or zero to pause at the next session boundary.</summary>
    public void QueueSpeed(int ticksPerSecond)
    {
        RequireOwner(true);
        Driver.QueueSpeed(ticksPerSecond);
    }

    /// <summary>Retire one control in FIFO order. Capacity equals the order capacity, independently.</summary>
    public bool TryReadSpeed(out int ticksPerSecond, out long scheduledTick)
    {
        RequireOwner(true);
        return Driver.TryReadSpeed(out ticksPerSecond, out scheduledTick);
    }

    /// <summary>Copy an order on the frame thread. A full ring refuses immediately.</summary>
    public void QueueOrder(int slot, NamespacedId type, ReadOnlySpan<byte> payload)
    {
        RequireOwner(true);
        Driver.QueueOrder(slot, type, payload);
    }

    /// <summary>Consume the oldest submission result, releasing its capacity for another order.</summary>
    public bool TryReadTarget(out long targetTick)
    {
        RequireOwner(true);
        return Driver.TryReadTarget(out targetTick);
    }

    /// <summary>Once set by a window close or RequestStop, exit the frame loop and dispose the host.</summary>
    public bool StopRequested { get; private set; }

    /// <summary>Signal shutdown on the frame thread. Dispose joins after the current tick.</summary>
    public void RequestStop()
    {
        RequireOwner(true);
        StopRequested = true;
        _driver?.RequestStop();
    }

    /// <summary>The next tick to run.</summary>
    public long Tick => _driver?.Tick ?? 0;

    /// <summary>
    /// How many times the simulation has gone round its loop and answered what its client had asked of it.
    /// A client waiting for an answer bounds its wait by this rather than by the clock: a simulation that
    /// passed the request by is refusing it, where one that has not passed at all is only short of a core.
    /// </summary>
    public long SimulationPasses => _driver?.Passes ?? 0;

    /// <summary>The missing turn, or -1.</summary>
    public long WaitingOnTurn => _driver?.WaitingOnTurn ?? -1;

    /// <summary>Map bound actions after starting the simulation. Collect targets as for QueueOrder.</summary>
    public ActionCommands Commands => _commands ?? throw new InvalidOperationException("Start a simulation first.");

    private SimulationDriver Driver => _driver ?? throw new InvalidOperationException("Start a simulation first.");
}

// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Host;

/// <summary>
/// Stepping the simulation on by hand and reading what state it reached: the controls a paused run is driven
/// with, which the driver answers between ticks so nothing else touches the stores a tick is changing.
/// </summary>
internal sealed partial class SimulationDriver
{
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

    /// <summary>
    /// The boundary an answer is of, which is the session's own next tick and not the last tick this driver
    /// ran: a simulation that moves between the host's ticks - a playback of a recording that a scrub jumps -
    /// stands at another tick than the one the host last closed
    /// (work/m5-replay-scrubber/plan.json, T3). For every session the host alone advances the two are the
    /// same number, because that is what the driver published when it last ran a tick.
    /// </summary>
    private long BoundaryItStandsAt => _session.Tick();

    private void AnswerStateHash()
    {
        if (Interlocked.Exchange(ref _hashAsked, 0) == 0)
        {
            return;
        }

        _hashState = _session.StateHash();
        Volatile.Write(ref _hashTick, BoundaryItStandsAt);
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
}

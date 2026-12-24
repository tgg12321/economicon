// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Host;

/// <summary>
/// Stepping the run on by hand and reading what state it reached, for a client driving a paused run: each
/// goes to the simulation owner, which answers it between ticks.
/// </summary>
public sealed partial class GameHost
{
    /// <summary>Run exactly this many ticks from the next boundary, whatever speed is scheduled.</summary>
    public void QueueStep(long ticks)
    {
        RequireOwner(true);
        Driver.QueueStep(ticks);
    }

    /// <summary>Read the boundary a queued step finished at, once.</summary>
    public bool TryReadStep(out long tick)
    {
        RequireOwner(true);
        return Driver.TryReadStep(out tick);
    }

    /// <summary>Ask the simulation for the hash of its state at the next boundary, running no tick for it.</summary>
    public void QueueStateHash()
    {
        RequireOwner(true);
        Driver.QueueStateHash();
    }

    /// <summary>Read the state hash and the boundary it was taken at, once.</summary>
    public bool TryReadStateHash(out long tick, out ulong hash)
    {
        RequireOwner(true);
        return Driver.TryReadStateHash(out tick, out hash);
    }
}

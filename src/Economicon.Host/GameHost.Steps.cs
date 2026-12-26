// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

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

    /// <summary>
    /// Ask the simulation to answer one state query at the next boundary, running no tick for it. One query
    /// is outstanding at a time: another is refused until this one's answer has been read.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The session was bound without a state writer, the simulation is stopping, or a query is already
    /// queued.
    /// </exception>
    public void QueueStateQuery(StateQuery query, StatePage page)
    {
        RequireOwner(true);
        Driver.QueueStateQuery(query, page);
    }

    /// <summary>
    /// Read the answer as JSON and the boundary it is of, once. The span reads the host's own answer buffer,
    /// which the next query written into it replaces, so copy what is wanted before queueing another. A
    /// frame that reads an answer records its boundary in <see cref="HostFrameReport.StateAnswerTick"/>,
    /// which stays there while the interface goes on showing that answer.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The world could not answer the query, or the answer was larger than the buffer the host holds at
    /// once (<see cref="StartSimulation"/>). Either way another query may be queued.
    /// </exception>
    public bool TryReadStateQuery(out long tick, out ReadOnlySpan<byte> answer)
    {
        RequireOwner(true);
        if (!Driver.TryReadStateQuery(out tick, out answer))
        {
            return false;
        }

        Report.StateAnswerTick = tick;
        return true;
    }
}

// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Host;

/// <summary>Bind one PlaySession at startup. Only the driver may use it thereafter.</summary>
public sealed class SessionPort
{
    internal Func<bool> TryAdvance { get; }
    internal SubmitOrder Submit { get; }
    internal Func<long> Tick { get; }
    internal Func<ulong> StateHash { get; }
    internal Action<long>? TakeEvents { get; }

    /// <summary>
    /// Bind TryAdvance, Submit, a read of Tick and a hash of the world's state on the same session. The
    /// driver runs the hash between ticks, so a client can ask what state a run has reached without any
    /// other thread reading stores a tick is changing. takeEvents, when the game's composition code gives one,
    /// runs on the simulation thread after every tick that closed, with the number of that tick: copy each
    /// outbound event type's OutboundLastTick into an <see cref="OutboundEvents{T}"/> there and keep no span
    /// of it, because the next tick that closes replaces what the span reads. A throw from it faults the
    /// simulation.
    /// </summary>
    public SessionPort(
        Func<bool> tryAdvance, SubmitOrder submit, Func<long> tick, Func<ulong> stateHash, Action<long>? takeEvents = null)
    {
        ArgumentNullException.ThrowIfNull(tryAdvance);
        ArgumentNullException.ThrowIfNull(submit);
        ArgumentNullException.ThrowIfNull(tick);
        ArgumentNullException.ThrowIfNull(stateHash);
        TryAdvance = tryAdvance;
        Submit = submit;
        Tick = tick;
        StateHash = stateHash;
        TakeEvents = takeEvents;
    }
}

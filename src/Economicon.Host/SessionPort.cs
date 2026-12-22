// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Host;

/// <summary>Bind one PlaySession at startup. Only the driver may use it thereafter.</summary>
public sealed class SessionPort
{
    internal Func<bool> TryAdvance { get; }
    internal SubmitOrder Submit { get; }
    internal Func<long> Tick { get; }
    internal Func<ulong> StateHash { get; }

    /// <summary>
    /// Bind TryAdvance, Submit, a read of Tick and a hash of the world's state on the same session. The
    /// driver runs the hash between ticks, so a client can ask what state a run has reached without any
    /// other thread reading stores a tick is changing.
    /// </summary>
    public SessionPort(Func<bool> tryAdvance, SubmitOrder submit, Func<long> tick, Func<ulong> stateHash)
    {
        ArgumentNullException.ThrowIfNull(tryAdvance);
        ArgumentNullException.ThrowIfNull(submit);
        ArgumentNullException.ThrowIfNull(tick);
        ArgumentNullException.ThrowIfNull(stateHash);
        TryAdvance = tryAdvance;
        Submit = submit;
        Tick = tick;
        StateHash = stateHash;
    }
}

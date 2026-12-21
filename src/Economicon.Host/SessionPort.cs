// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Host;

/// <summary>Bind one PlaySession at startup. Only the driver may use it thereafter.</summary>
public sealed class SessionPort
{
    internal Func<bool> TryAdvance { get; }
    internal SubmitOrder Submit { get; }
    internal Func<long> Tick { get; }

    /// <summary>Bind TryAdvance, Submit and a read of Tick on the same session.</summary>
    public SessionPort(Func<bool> tryAdvance, SubmitOrder submit, Func<long> tick)
    {
        ArgumentNullException.ThrowIfNull(tryAdvance);
        ArgumentNullException.ThrowIfNull(submit);
        ArgumentNullException.ThrowIfNull(tick);
        TryAdvance = tryAdvance;
        Submit = submit;
        Tick = tick;
    }
}

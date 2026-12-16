// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// How a world broke: the tick whose run failed, the part of the world the failure came out of, the module
/// that brought that part, and the type and the wording of what it threw. A world holds one of these from the
/// tick that failed on, and hands the same one to every call it refuses, so a host, a report or a control API
/// can say where to look without having caught the exception itself.
/// </summary>
public sealed class WorldFault
{
    internal WorldFault(long tick, NamespacedId source, NamespacedId module, Exception cause)
    {
        Tick = tick;
        Source = source;
        Module = module;
        Cause = cause;

        // The full name, so a host that cannot see the engine's types can still tell them apart; a type
        // built at runtime is the only one without one.
        ErrorType = cause.GetType().FullName ?? cause.GetType().Name;
        ErrorMessage = cause.Message;
    }

    /// <summary>The tick that was running and never finished.</summary>
    public long Tick { get; }

    /// <summary>
    /// The ID of the part of the world the failure came out of: the system that threw, or the step of the
    /// tick the engine itself was running when no system was.
    /// </summary>
    public NamespacedId Source { get; }

    /// <summary>
    /// The ID of the module that registered <see cref="Source"/>, which is the engine's own for a step of
    /// the tick.
    /// </summary>
    public NamespacedId Module { get; }

    /// <summary>The full name of the type of what was thrown, for example <c>System.OverflowException</c>.</summary>
    public string ErrorType { get; }

    /// <summary>What was thrown said about itself.</summary>
    public string ErrorMessage { get; }

    /// <summary>
    /// What was thrown, which every refused call carries as its inner exception so nothing of the original
    /// failure is lost to a host that only sees the refusal.
    /// </summary>
    internal Exception Cause { get; }
}

// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One rule a world broke: which invariant it was, which part of the world broke it, which module brought
/// that part, the tick it broke on and what was said about it. Everything a run report or a failure bundle
/// has to carry about a broken rule is here, so neither has to go back to the world to find out where to look.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly struct InvariantFailure
{
    // Worked out on each read rather than held in a static field: all state belongs to a World, and the
    // determinism rule allows a static field only for a constant or a readonly number or string
    // (SimStaticStateTests). Nothing reads this inside a tick - only a failure being composed does.
    private const string OverflowId = "engine:overflow";

    internal InvariantFailure(NamespacedId invariant, NamespacedId module, long tick, string message)
        : this(invariant, invariant, module, tick, message)
    {
    }

    private InvariantFailure(
        NamespacedId invariant, NamespacedId source, NamespacedId module, long tick, string message)
    {
        Invariant = invariant;
        Source = source;
        Module = module;
        Tick = tick;
        Message = message;
    }

    /// <summary>
    /// The engine's own invariant: that every number a tick works out stays inside the range its type holds.
    /// An <see cref="OverflowException"/> out of a system or an invariant is this rule broken, never a
    /// silently wrapped number (docs/design, section 5).
    /// </summary>
    public static NamespacedId Overflow => new(OverflowId);

    /// <summary>
    /// The ID of the invariant whose rule was broken, which is <see cref="Overflow"/> for a number a tick
    /// could not hold.
    /// </summary>
    public NamespacedId Invariant { get; }

    /// <summary>
    /// The ID of the part of the world the failure came out of: the system or the invariant that overflowed,
    /// and the invariant itself where an invariant reported its rule broken.
    /// </summary>
    public NamespacedId Source { get; }

    /// <summary>The ID of the module that registered <see cref="Source"/>.</summary>
    public NamespacedId Module { get; }

    /// <summary>The tick whose state broke the rule.</summary>
    public long Tick { get; }

    /// <summary>
    /// What the invariant said was wrong, in its own words, or what the operation that overflowed said about
    /// itself.
    /// </summary>
    public string Message { get; }

    /// <summary>
    /// A number a system or an invariant could not hold, reported as the engine's own rule broken rather than
    /// against the invariant that happened to be running.
    /// </summary>
    internal static InvariantFailure Overflowed(
        NamespacedId source, NamespacedId module, long tick, string message) =>
        new(Overflow, source, module, tick, message);
}

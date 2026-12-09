// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What an invariant is told about the check it is running in, and how it reports a rule it found broken.
/// Passed <c>in</c>, so a check that finds nothing broken costs no allocation.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly struct InvariantContext
{
    private readonly Invariants? _checking;
    private readonly int _order;

    internal InvariantContext(long tick, NamespacedId invariant, Invariants checking, int order)
    {
        Tick = tick;
        Invariant = invariant;
        _checking = checking;
        _order = order;
    }

    /// <summary>The number of the tick that has just run, whose state the check reads.</summary>
    public long Tick { get; }

    /// <summary>
    /// The ID of the invariant being checked, so what it reports is keyed by its own identity rather than by
    /// something it was built with.
    /// </summary>
    public NamespacedId Invariant { get; }

    /// <summary>
    /// Reports that the rule is broken, in the invariant's own words. The check goes on: every rule the tick
    /// broke is reported together, through one <see cref="InvariantFailedException"/> out of
    /// <see cref="World.Advance"/>. An invariant may call this more than once if it checks more than one rule.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="message"/> is null or says nothing.</exception>
    /// <exception cref="InvalidOperationException">
    /// This is not a context a world handed an invariant, so there is no check for the failure to belong to.
    /// </exception>
    public void Fail(string message)
    {
        ArgumentException.ThrowIfNullOrEmpty(message);
        if (_checking is null)
        {
            throw new InvalidOperationException(
                "An invariant reports a broken rule through the context the world handed its check, and a "
                + "default context belongs to no check.");
        }

        _checking.Failed(_order, Tick, message);
    }
}

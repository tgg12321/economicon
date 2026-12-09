// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What an invariant is told about the check it is running in. Passed <c>in</c>, so a check that finds
/// nothing broken costs no allocation.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly struct InvariantContext
{
    internal InvariantContext(long tick, NamespacedId invariant)
    {
        Tick = tick;
        Invariant = invariant;
    }

    /// <summary>The number of the tick that has just run, whose state the check reads.</summary>
    public long Tick { get; }

    /// <summary>
    /// The ID of the invariant being checked, so what it reports is keyed by its own identity rather than by
    /// something it was built with.
    /// </summary>
    public NamespacedId Invariant { get; }
}

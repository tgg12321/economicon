// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// An invariant as its module declares it: its stable ID and the object that checks it. The world checks
/// every invariant any module declared, in one order worked out from the IDs, so a mod's rules are checked
/// beside the engine's without either knowing the other's code.
/// </summary>
public sealed class InvariantDeclaration
{
    /// <summary>Declares one invariant of a module.</summary>
    /// <param name="id">The invariant's stable identity, <c>pack:name</c>. Two invariants may not share one.</param>
    /// <param name="invariant">What checks the rule each time the world checks.</param>
    public InvariantDeclaration(NamespacedId id, IInvariant invariant)
    {
        ArgumentNullException.ThrowIfNull(invariant);
        Id = id;
        Invariant = invariant;
    }

    /// <summary>The invariant's stable identity, <c>pack:name</c>.</summary>
    public NamespacedId Id { get; }

    /// <summary>What checks the rule each time the world checks.</summary>
    public IInvariant Invariant { get; }
}

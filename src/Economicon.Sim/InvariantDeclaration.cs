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

    /// <summary>
    /// The IDs of the stores this invariant reads. Every one of them has to be a store some module
    /// registered, or the world fails to load. A world that checks fails an invariant that reads a store it
    /// did not name here, and fails any invariant that writes a store at all: a rule reads the world and
    /// changes nothing, so a run that checks its rules leaves the same world behind as one that does not
    /// (<see cref="WorldBuilder.ChecksStoreAccess"/>).
    /// </summary>
    public IReadOnlyList<NamespacedId> Reads { get; init; } = [];
}

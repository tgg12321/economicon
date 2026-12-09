// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module that adds the invariants it was handed and no systems, so a test can give
/// <see cref="WorldBuilder"/> invariants to put in check order. It can add them in reverse, which is how a
/// test shows that check order does not depend on the order a module registered them in.
/// </summary>
internal sealed class InvariantsModule : IModule
{
    private readonly IReadOnlyList<InvariantDeclaration> _invariants;
    private readonly bool _inReverse;

    internal InvariantsModule(string id, IReadOnlyList<InvariantDeclaration> invariants, bool inReverse = false)
    {
        Id = new NamespacedId(id);
        _invariants = invariants;
        _inReverse = inReverse;
    }

    public NamespacedId Id { get; }

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>One invariant of a module, with the object that checks it.</summary>
    internal static InvariantDeclaration Invariant(string id, IInvariant? check = null) =>
        new(new NamespacedId(id), check ?? new NothingInvariant());

    public void Register(ModuleBuilder builder)
    {
        for (var i = 0; i < _invariants.Count; i++)
        {
            builder.AddInvariant(_invariants[_inReverse ? _invariants.Count - 1 - i : i]);
        }
    }
}

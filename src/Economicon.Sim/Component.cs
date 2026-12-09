// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One kind of data the entities of a world carry, known by its ID (design section 4.3). What an archetype is
/// made of; the values are reached through the typed <see cref="Component{T}"/> a module was handed.
/// </summary>
public abstract class Component
{
    private protected Component(NamespacedId id, NamespacedId module)
    {
        Id = id;
        Module = module;
    }

    /// <summary>The component's identity, <c>pack:name</c>, the same in every run.</summary>
    public NamespacedId Id { get; }

    /// <summary>The module that registered the component: the one a load error about it names.</summary>
    internal NamespacedId Module { get; }
}

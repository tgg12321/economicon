// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// An action as its module declares it: its stable ID, the object that validates and applies it, and the
/// stores it reads and writes.
/// </summary>
/// <typeparam name="TInput">What one use of the action is told.</typeparam>
public sealed class ActionDeclaration<TInput>
    where TInput : unmanaged
{
    /// <summary>Declares one action of a module.</summary>
    /// <param name="id">The action's stable identity, <c>pack:name</c>.</param>
    /// <param name="action">What validates and applies the action.</param>
    public ActionDeclaration(NamespacedId id, IAction<TInput> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        Id = id;
        Action = action;
    }

    /// <summary>The action's stable identity, <c>pack:name</c>.</summary>
    public NamespacedId Id { get; }

    /// <summary>What validates and applies the action.</summary>
    public IAction<TInput> Action { get; }

    /// <summary>
    /// The IDs of the stores the action reads. Every one of them has to be a store some module registered,
    /// or the world fails to load.
    /// </summary>
    public IReadOnlyList<NamespacedId> Reads { get; init; } = [];

    /// <summary>The IDs of the stores the action writes, under the same rule as <see cref="Reads"/>.</summary>
    public IReadOnlyList<NamespacedId> Writes { get; init; } = [];
}

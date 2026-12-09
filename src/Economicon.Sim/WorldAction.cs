// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// An action as the world being built holds it. <see cref="ModuleBuilder.AddAction"/> hands it back, and the
/// module names it to the command types that run it.
/// </summary>
/// <typeparam name="TInput">What one use of the action is told.</typeparam>
public sealed class WorldAction<TInput>
    where TInput : unmanaged
{
    private readonly IAction<TInput> _action;

    internal WorldAction(NamespacedId id, IAction<TInput> action)
    {
        Id = id;
        _action = action;
    }

    /// <summary>The action's stable identity, <c>pack:name</c>.</summary>
    public NamespacedId Id { get; }

    /// <summary>Applies the action when its own validation accepts the input, and changes nothing otherwise.</summary>
    internal void Run(in SystemContext context, in TInput input)
    {
        if (_action.Validate(in context, in input))
        {
            _action.Apply(in context, in input);
        }
    }
}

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

    // Where the action comes among the ones the world's modules registered, which is how the world's store
    // check finds the stores this action declared.
    private readonly int _index;

    internal WorldAction(NamespacedId id, int index, IAction<TInput> action)
    {
        Id = id;
        _index = index;
        _action = action;
    }

    /// <summary>The action's stable identity, <c>pack:name</c>.</summary>
    public NamespacedId Id { get; }

    /// <summary>
    /// Applies the action to <paramref name="input"/> when its own validation accepts it, changes nothing
    /// otherwise, and hands back the verdict either way. A system of the world runs an action through this
    /// call, as the engine's command step runs the action of a command: the validation is the same, the
    /// change is the same, and the reason a refusal carries goes back to the caller. A system's call is not
    /// a command, so nothing about it is queued, logged or counted (design section 4.7).
    /// </summary>
    /// <param name="context">The context of the system running the action, on that system's own thread.</param>
    /// <param name="input">What this one use of the action is told.</param>
    /// <exception cref="InvalidOperationException">
    /// No system of <paramref name="context"/>'s world is running, another action of it is already running,
    /// or the call was made from inside a chunk of a parallel call.
    /// </exception>
    /// <exception cref="StoreAccessException">
    /// The world checks store access, and the system did not declare every store the action writes, or the
    /// action touched a store it did not declare itself.
    /// </exception>
    public ActionVerdict Run(in SystemContext context, in TInput input)
    {
        var access = context.Access ?? throw new InvalidOperationException(
            $"Action '{Id}' cannot run: no system is running. An action changes a world inside the run of a "
            + "system that declared its writes, with the context that system was given.");

        access.EnterAction(_index, in context);
        try
        {
            var verdict = _action.Validate(in context, in input);
            if (!verdict.IsAccepted)
            {
                return verdict;
            }

            access.ApplyingAction();
            _action.Apply(in context, in input);
            return verdict;
        }
        finally
        {
            access.LeaveAction();
        }
    }
}

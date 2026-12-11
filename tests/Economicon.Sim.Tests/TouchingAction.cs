// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim.Tests;

/// <summary>
/// An action that does what a test hands it when it validates and when it applies: how a test says in one
/// line which store an action touches, and how, beside what the action declared.
/// </summary>
internal sealed class TouchingAction(TouchingAction.Touch? validate = null, TouchingAction.Touch? apply = null)
    : IAction<Posting>
{
    /// <summary>What the action does to the world, with the context it was run with.</summary>
    internal delegate void Touch(in SystemContext context);

    public ActionVerdict Validate(in SystemContext context, in Posting input)
    {
        validate?.Invoke(in context);
        return ActionVerdict.Accepted;
    }

    public void Apply(in SystemContext context, in Posting input) => apply?.Invoke(in context);
}

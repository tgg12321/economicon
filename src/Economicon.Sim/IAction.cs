// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// A validated state change (design section 4.7): buy, build, set a policy. Like a system it holds no state
/// of its own; it reaches the stores its module handed it when it was created. Validation lives here, inside
/// the simulation, so it is the same whoever acts.
/// </summary>
/// <typeparam name="TInput">What one use of the action is told: which thing, how much.</typeparam>
public interface IAction<TInput>
    where TInput : unmanaged
{
    /// <summary>
    /// Whether the action may be applied to <paramref name="input"/> as the world is right now, and the
    /// reason of the pack's own when it may not. It reads the world and changes nothing.
    /// </summary>
    public ActionVerdict Validate(in SystemContext context, in TInput input);

    /// <summary>Changes the world. Called only for an input <see cref="Validate"/> has just accepted.</summary>
    public void Apply(in SystemContext context, in TInput input);
}

// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What an action's validation answers: accepted, or rejected for a reason the action's own pack names
/// (<c>pack:name</c>). A command whose verdict is a rejection changes nothing and is reported by its reason
/// (design section 4.7); a system that called the action directly is handed the same verdict back.
/// </summary>
public readonly struct ActionVerdict
{
    private ActionVerdict(NamespacedId reason) => Reason = reason;

    /// <summary>The action may be applied to the input it was shown.</summary>
    public static ActionVerdict Accepted => default;

    /// <summary>Why the action refused the input, and the default ID when it accepted it.</summary>
    public NamespacedId Reason { get; }

    /// <summary>Whether the action may be applied: the verdict carries no reason.</summary>
    public bool IsAccepted => Reason == default;

    /// <summary>
    /// The action refuses the input, for <paramref name="reason"/>: an ID of the pack whose action, or whose
    /// engine, is refusing, so a host can tell one refusal from another without reading text.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="reason"/> is the default ID, which means accepted.</exception>
    public static ActionVerdict RejectedBecause(NamespacedId reason) =>
        reason == default
            ? throw new ArgumentException("A rejection needs a reason of its own, 'pack:name'.", nameof(reason))
            : new ActionVerdict(reason);
}

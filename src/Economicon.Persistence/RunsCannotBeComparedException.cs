// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Persistence;

/// <summary>
/// Two recordings cannot be lined up tick for tick, so there is no first differing tick to find: they
/// checkpointed at different intervals, they begin at different ticks, they hold different stores, or one of
/// them does not play its own recording back (<see cref="RunDivergence"/>).
/// </summary>
/// <remarks>
/// A refusal of its own kind, so a caller can tell it from what a system of the runs threw while they were
/// being re-simulated: the one is a pair of files that cannot be compared, the other an engine error. It is
/// an <see cref="InvalidOperationException"/> because that is what a caller playing a replay back already
/// catches for a replay it cannot play.
/// </remarks>
/// <param name="message">Why the two cannot be compared, naming both sides of what differs.</param>
public sealed class RunsCannotBeComparedException(string message) : InvalidOperationException(message)
{
    /// <summary>The refusal of two runs that cannot be compared because of <paramref name="why"/>.</summary>
    internal static RunsCannotBeComparedException Of(string why) =>
        new($"The two runs cannot be compared: {why}.");
}

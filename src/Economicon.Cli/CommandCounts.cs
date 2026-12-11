// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What <c>econ run --json</c> says of a run's orders: how many were submitted to its session, how many its
/// ticks applied and how many its world's own checks refused. Which slot each came from, and which orders
/// were refused and why, are in <c>report.json</c>.
/// </summary>
/// <param name="Submitted">How many orders the run submitted.</param>
/// <param name="Applied">How many of them a tick applied.</param>
/// <param name="Rejected">How many of them a tick refused.</param>
internal sealed record CommandCounts(long Submitted, long Applied, long Rejected)
{
    /// <summary>The counts of a run's tally.</summary>
    public static CommandCounts Of(CommandTally tally)
    {
        ArgumentNullException.ThrowIfNull(tally);

        return new CommandCounts(tally.Submitted, tally.Applied, tally.Rejected);
    }
}

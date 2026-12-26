// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// What a run's watches came to, as <c>econ run --json</c> prints them: the queries that were watched, how
/// many changes they saw in all, and a page of the ones that reached the run's log. Bounded on purpose - a
/// watch on a busy row sees a change a tick (.claude/rules/visibility.md) - and <c>log.jsonl</c> beside it
/// holds every change with its own tick and system.
/// </summary>
internal sealed record RunWatchSummary(
    IReadOnlyList<string> Set, long Changes, StateListing<RunWatchChange> Logged)
{
    /// <summary>The watches of a run, or null where the run was asked to watch nothing.</summary>
    public static RunWatchSummary? Of(RunWatches? watches) =>
        watches is null ? null : new(watches.Set, watches.Changes, watches.Page);
}

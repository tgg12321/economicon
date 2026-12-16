// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// One change a run's watches saw, as its printed summary says it: the tick it happened on, the system that
/// made it, the query that was watched and the single value that moved, with what it was and is. The values
/// are the text the query's own answer prints, so an exact fraction and an entity ID read as themselves; the
/// removal of a watched entity has no values at all and says so with none.
/// </summary>
internal sealed record RunWatchChange(
    long Tick, string System, string Module, string Watched, string Changed, string? Was, string? Now)
{
    /// <summary>The change as the summary holds it.</summary>
    public static RunWatchChange Of(in WatchedChange change) => new(
        change.Tick,
        change.System.ToString(),
        change.Module.ToString(),
        change.Watched.ToString(),
        change.Changed.ToString(),
        change.Gone ? null : change.Was.ToString(),
        change.Gone ? null : change.Now.ToString());
}

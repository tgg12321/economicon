// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The watches a run was asked for: it sets them on the world before the first tick, writes every change
/// they see into <c>log.jsonl</c> as each tick closes - with that tick and the system that made it - and
/// keeps one bounded page of them for what the run prints (goal.md, Approach 5). The world holds only its
/// latest changes, so a drain that found some dropped starts at the oldest it still holds; what the run
/// counts is every change the watches saw, the dropped ones among them.
/// </summary>
internal sealed partial class RunWatches
{
    // The category the lines carry, so a reader can tell a run's watch changes from everything else its
    // systems logged (docs/formats/report-file.md).
    private const string TheCategory = "watch";

    private readonly World _world;
    private readonly JsonLinesLog _log;
    private readonly JsonLinesLogger _logger;
    private readonly string[] _set;
    private readonly long _from;
    private readonly int _limit;
    private readonly List<RunWatchChange> _page;

    private long _drained;
    private long _logged;

    private RunWatches(World world, JsonLinesLog log, string[] set, long from, int limit)
    {
        _world = world;
        _log = log;
        _logger = log.CreateLogger(TheCategory);
        _set = set;
        _from = from;
        _limit = limit;
        _page = new List<RunWatchChange>(limit);
    }

    /// <summary>The queries the run was asked to watch, in the order it was asked for them.</summary>
    public IReadOnlyList<string> Set => _set;

    /// <summary>How many changes the watches saw in all, however many the world went on to hold.</summary>
    public long Changes => _world.WatchedChangesLogged;

    /// <summary>How many of them reached the run's log, which is every one a drain still found held.</summary>
    public long Logged => _logged;

    /// <summary>
    /// The page of the logged changes the run prints: the <see cref="_limit"/> that follow the first
    /// <see cref="_from"/> of them. A page starting past the last change lists none of them.
    /// </summary>
    public StateListing<RunWatchChange> Page => new(_logged, long.Min(_from, _logged), _limit, _page);

    /// <summary>
    /// Sets each of <paramref name="queries"/> on <paramref name="world"/>, from the values it holds now, or
    /// answers null where there is nothing to watch.
    /// </summary>
    /// <param name="world">The world the run ticks.</param>
    /// <param name="log">The run's log, which every change is written to.</param>
    /// <param name="queries">What to watch, or nothing.</param>
    /// <param name="from">How many changes to pass over before the page that is printed.</param>
    /// <param name="limit">How many changes that page holds at most.</param>
    /// <exception cref="InvalidOperationException">The world does not check store access.</exception>
    /// <exception cref="ArgumentException">
    /// One of the queries names a whole store, a metric series or state this world does not hold, none of
    /// which is a value a watch can compare (<see cref="World.Watch"/>).
    /// </exception>
    public static RunWatches? Over(
        World world, JsonLinesLog log, IReadOnlyList<StateQuery> queries, long from, int limit)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(queries);

        if (queries.Count == 0)
        {
            return null;
        }

        var set = new string[queries.Count];
        for (var at = 0; at < queries.Count; at++)
        {
            world.Watch(queries[at]);
            set[at] = queries[at].ToString();
        }

        return new RunWatches(world, log, set, from, limit);
    }

    /// <summary>
    /// Writes every change the watches have seen since the last drain into the run's log, and keeps the ones
    /// the printed page holds. Called as each tick closes, the tick an engine error ended the run on among
    /// them: the changes a failed tick made are the ones worth reading.
    /// </summary>
    public void TickClosed()
    {
        var logged = _world.WatchedChangesLogged;
        if (logged == _drained)
        {
            return;
        }

        // A change the world no longer holds cannot be written: it is counted by Changes and not by Logged.
        var oldestHeld = logged - _world.WatchedChangeCount;
        for (var at = long.Max(_drained, oldestHeld); at < logged; at++)
        {
            var change = _world.GetWatchedChange((int)(at - oldestHeld));
            WriteTheLine(change);
            if (_logged >= _from && _page.Count < _limit)
            {
                _page.Add(RunWatchChange.Of(change));
            }

            _logged++;
        }

        _drained = logged;

        // The system the log carries is the one whose change was last written, and the tick is over: the
        // lines after it belong to no system, as they did before the drain.
        _log.System = "";
    }

    [LogMessage(LogLevel.Information, "Watch {Watched}: {Changed} was {Was}, is now {Now}")]
    private static partial void LogWatchedChange(
        JsonLinesLogger logger, string watched, string changed, string was, string now);

    [LogMessage(LogLevel.Information, "Watch {Watched}: {Changed} is gone")]
    private static partial void LogWatchedEntityGone(JsonLinesLogger logger, string watched, string changed);

    // The system the change was made by goes on the line itself, so each change reads as the tick, the
    // system and the values without the message having to repeat them.
    private void WriteTheLine(in WatchedChange change)
    {
        _log.System = change.System.ToString();
        if (change.Gone)
        {
            LogWatchedEntityGone(_logger, change.Watched.ToString(), change.Changed.ToString());
            return;
        }

        LogWatchedChange(
            _logger,
            change.Watched.ToString(),
            change.Changed.ToString(),
            change.Was.ToString(),
            change.Now.ToString());
    }
}

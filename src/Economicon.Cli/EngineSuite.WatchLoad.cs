// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The suite's watch pair: <c>engine:watch-load-no-watch</c>, core-load's world with the store-access checks
/// on and nobody watching it, and <c>engine:watch-load</c>, the same world over the same ticks with one
/// watch on a field the fold rewrites every tick. The difference between the two medians is what a watch
/// costs a development run, which is the number the goal's budget is stated on (goal.md, *Performance*: one watch
/// adds at most 5 per cent to the median tick). The checks are on in both passes because a world refuses
/// a watch without them (<see cref="World.Watch"/>), so the pair measures the watch and not the checks.
/// </summary>
public sealed partial class EngineSuite
{
    /// <summary>The name of the pass the watched one's cost is read against.</summary>
    public const string WatchLoadNoWatchName = $"{Name}:watch-load-no-watch";

    /// <summary>The name of the scenario the goal's watch budget is about.</summary>
    public const string WatchLoadName = $"{Name}:watch-load";

    // What one watch sees on a pass, in report fields of its own: the changes its ring still holds and the
    // changes it saw in all, which is one a tick for the field the fold rewrites (goal.md, *Done when*).
    private const string WatchedChangeCountName = "watchedChangeCount";
    private const string WatchedChangesLoggedName = "watchedChangesLogged";

    // The row and the column of the field store the watch names: the first row of core-load's field store,
    // which its fold writes from a parallel chunk every tick and which no other system touches. One system
    // of the twelve writes it, so the watch compares its value once a tick and costs the other eleven one
    // test of a flag (Watches.AfterSystem).
    private const int WatchedFieldRow = 0;
    private const int WatchedFieldColumn = 0;

    // What a watch may cost: the goal's 5 per cent, as what the watched pass's median adds over the median
    // of the same world nobody watches. Both medians are measured in one pass on one machine, so the
    // allowance holds or fails whatever the machine's speed, as command-load's does. The 99th percentile is
    // reported and judged by nothing: the goal states a median. A provisional budget may be tightened and
    // never loosened (goal.md, *Performance*).
    private static readonly AddedCostLimit WithinFivePerCentOfTheUnwatchedWorld =
        new(WatchLoadNoWatchName, PercentOfItsMedian: 5);

    private MetricSampler? _watchLoadMetrics;
    private JsonLinesLog? _watchLoadLog;
    private World? _watchLoadWorld;
    private WorkerBytes? _watchLoadWorkers;

    /// <summary>
    /// Whether the world of the latest pass of either watch scenario checks store access; nothing until one
    /// has started. Both passes run with the checks on, which is what a watch needs and what the goal asks
    /// the pair to measure in (goal.md, *How it is measured*).
    /// </summary>
    public bool? WatchLoadChecksStoreAccess => _watchLoadWorld?.ChecksStoreAccess;

    // The pair, in the order one pass of the suite runs them: the unwatched world first, because what the
    // watched one's median may add is read against it (ScenarioJudgement).
    private BenchmarkScenario[] WatchLoadPair() => [WatchLoadScenarioOf(watched: false), WatchLoadScenarioOf(watched: true)];

    private BenchmarkScenario WatchLoadScenarioOf(bool watched) =>
        new(
            watched ? WatchLoadName : WatchLoadNoWatchName,
            CoreLoadWarmUpTicks,
            CoreLoadMeasuredTicks,
            CoreLoadBudget,
            time => this.StartWatchLoad(time, watched))
        {
            ParallelWork = CoreLoadWork,
            Systems = () => SystemTimesOf(_watchLoadWorld),

            // The tick hands its chunks to core-load's own pool, as that scenario does: the pass reads their
            // bytes itself, so the zero-byte rule covers them with the tick thread's.
            AllocatedOnOtherThreads = () => _watchLoadWorkers?.Read() ?? 0,
            StateHashes = () => StateHashesOf(_watchLoadWorld),
            Counts = this.WatchLoadCounts,

            // The watch's budget, for the watched pass alone: what its median may add over the median of the
            // same world nobody watches.
            AddedCostLimit = watched ? WithinFivePerCentOfTheUnwatchedWorld : null,
        };

    // Out of the scenario above so its list of fields stays short, as core-load's counts are. The two watch
    // numbers are 0 for the pass nobody watches, which is what makes the pair a measurement of the watch.
    private Dictionary<string, long> WatchLoadCounts() =>
        new(StringComparer.Ordinal)
        {
            [LiveEntityCountName] = _watchLoadWorld?.Entities.LiveCount ?? 0,
            [WatchedChangeCountName] = _watchLoadWorld?.WatchedChangeCount ?? 0,
            [WatchedChangesLoggedName] = _watchLoadWorld?.WatchedChangesLogged ?? 0,
        };

    // A pass of its own for every start, as the suite's other world scenarios have: the world a pass churns
    // is built and filled in its own start, so the first tick of a pass costs what the last one does. The
    // watch is set after the fill and before the warm-up, so every tick the pass runs is watched and the
    // fill's hundred ticks are not logged.
    private Action<long> StartWatchLoad(TimeProvider time, bool watched)
    {
        var module = new CoreLoadModule();
        var metrics = new MetricSampler(RingCapacity);
        var log = new JsonLinesLog(Stream.Null, WorldId, LogLevel.Information);
        var world = ACoreLoadWorldFilledToSize(time, module, metrics, log, checksStoreAccess: true);
        if (watched)
        {
            world.Watch(StateQuery.OfAField(CoreLoadModule.FieldId, WatchedFieldRow, WatchedFieldColumn));
        }

        this.DisposeWatchLoad();
        _watchLoadMetrics = metrics;
        _watchLoadLog = log;
        _watchLoadWorld = world;

        // One reading of the pool for every pass, made after the fill ticks, so the threads it meets are the
        // threads that will run the measured ticks.
        _watchLoadWorkers = new WorkerBytes(_coreLoadJobs, CoreLoadThreads);

        return _ => world.Advance();
    }

    private void DisposeWatchLoad()
    {
        _watchLoadMetrics?.Dispose();
        _watchLoadLog?.Dispose();
    }
}

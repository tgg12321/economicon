// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;

namespace Economicon.Cli;

/// <summary>
/// The suite's scenario over the whole <c>econ run</c> path, <c>engine:core-load-run-report</c>: the
/// <c>core-load</c> world of the shipped scenario file, ticked by the same <see cref="ScenarioRun"/> the verb
/// ticks, with the report recording, <c>log.jsonl</c> written and hitch capture on. Its median and 99th
/// percentile are read against plain <c>core-load</c> measured earlier in the same pass, so what the
/// recording costs a tick is a number of one machine and one pass (goal.md, <c>Performance</c>).
/// </summary>
public sealed partial class EngineSuite
{
    /// <summary>The name of the scenario, which the sweep scenarios' worlds are the same world of.</summary>
    public const string CoreLoadRunReportName = $"{Name}:core-load-run-report";

    /// <summary>The shipped scenario file the engine's <c>core-load</c> runs are described by.</summary>
    public static string ShippedCoreLoadScenario =>
        Path.Combine(AppContext.BaseDirectory, "scenarios", "core-load.json");

    private BenchRunsFolder? _benchRuns;
    private ScenarioRun? _runReport;
    private WorkerBytes? _runReportWorkers;

    /// <summary>
    /// How many ticks the latest pass of <c>core-load-run-report</c> ran, warm-up and measured, as its own
    /// run counted them, less the fill ticks its start spent; none until it has run.
    /// </summary>
    public long CoreLoadRunReportTicksRun =>
        (_runReport?.TicksRun ?? CoreLoadFillTicks) - CoreLoadFillTicks;

    /// <summary>
    /// The most bytes the report writer and the hitch writer of the latest pass held at once; none until it
    /// has run. It is the flush bound and no more, however long the run (goal.md, <c>Hitch capture</c>).
    /// </summary>
    public long CoreLoadRunReportBytesBuffered => _runReport?.MostBytesBuffered ?? 0;

    // The folder every run of the suite writes into, made when the first pass asks for it and removed with
    // the suite: a benchmark leaves no run folders behind, and nothing of a pass is written where a reader
    // would take it for a run of his own.
    private BenchRunsFolder BenchRuns => _benchRuns ??= BenchRunsFolder.New();

    // The scenario as the suite hands it over. Its budget, warm-up and measured ticks are plain core-load's,
    // so the two passes of one bench run differ in the recording and in nothing else.
    private BenchmarkScenario CoreLoadRunReportScenario() =>
        new(
            CoreLoadRunReportName, CoreLoadWarmUpTicks, CoreLoadMeasuredTicks, CoreLoadBudget,
            StartCoreLoadRunReport)
        {
            ParallelWork = CoreLoadWork,
            AddedCostLimit = WithinTheRegressionTolerancesOfCoreLoad,
            Systems = () => SystemTimesOf(_runReport?.World),
            AllocatedOnOtherThreads = () => _runReportWorkers?.Read() ?? 0,
            StateHashes = () => StateHashesOf(_runReport?.World),
            Counts = CoreLoadRunReportCounts,
        };

    // What the pass's own run says it did, beside the times: the ticks it recorded and the most bytes its
    // writers held at once, which is what shows the report is written as the run goes.
    private Dictionary<string, long> CoreLoadRunReportCounts() =>
        new(StringComparer.Ordinal)
        {
            [TicksRecordedCountName] = CoreLoadRunReportTicksRun,
            [BytesBufferedCountName] = CoreLoadRunReportBytesBuffered,
        };

    // A pass of its own for every start, as the suite's other world scenarios have: the run is opened and
    // its world filled here, which is the pass's setup and no tick it measures.
    private Action<long> StartCoreLoadRunReport(TimeProvider time)
    {
        var run = TheRunOf(
            ScenarioOfTheShippedCoreLoadFile(CoreLoadFillTicks + CoreLoadWarmUpTicks + CoreLoadMeasuredTicks),
            time);
        for (var fill = 0; fill < CoreLoadFillTicks; fill++)
        {
            run.AdvanceTick();
        }

        // A pass of its own for every start: a run holds its report file, its log and its log's thread until
        // it is disposed, so the pass before this one goes now and the last one on dispose.
        _runReport?.Dispose();
        _runReport = run;

        // One reading of the pool for every pass, made after the fill ticks, so the threads it meets are the
        // threads that will run the measured ticks, as plain core-load's reading is.
        _runReportWorkers = new WorkerBytes(_coreLoadJobs, CoreLoadThreads);

        return _ => AdvancedOrThrew(run);
    }

    // A run of the shipped scenario on the suite's own pool, into a run folder of the suite's own. The pool
    // is the suite's rather than one the verb would make per run, so every core-load scenario of a pass
    // measures the same eight threads (goal.md, *Performance*).
    private ScenarioRun TheRunOf(ScenarioFile scenario, TimeProvider time) =>
        ScenarioRun.Start(
            scenario,
            ModuleCatalog.OfTheEngine.Build(scenario),
            RunFolder.New(BenchRuns.Path, time),
            time,
            _coreLoadJobs,
            writesTrace: false,

            // The scenario the goal names: the recording, the log and the hitch capture all on (goal.md,
            // *Performance*). A tick of this world is milliseconds and the budget is 13.9 ms, so a captured
            // hitch is a tick that really went over a frame.
            capturesHitches: true);

    /// <summary>
    /// The shipped <c>core-load</c> scenario with <paramref name="ticks"/> in place of the file's own count:
    /// a benchmark says how many ticks it measures, where the file says how many a run of it advances.
    /// </summary>
    private static ScenarioFile ScenarioOfTheShippedCoreLoadFile(int ticks) =>
        ScenarioFile.ReadFrom(ShippedCoreLoadScenario) with { Ticks = ticks };

    // A tick the run would not advance is an engine error in a system of the load, which the run holds and
    // the pass would otherwise measure as a tick that cost nothing.
    private static void AdvancedOrThrew(ScenarioRun run)
    {
        if (!run.AdvanceTick())
        {
            throw new InvalidOperationException(
                $"A tick of the run did not advance: {string.Join("; ", run.Errors.Select(error => error.Message))}");
        }
    }
}

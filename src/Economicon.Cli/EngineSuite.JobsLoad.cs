// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The suite's parallel scenarios, <c>engine:jobs-load-1-thread</c> and <c>engine:jobs-load-8-threads</c>,
/// and the passes they run. In a file of their own because they are the two scenarios of the suite whose
/// tick is handed to a job scheduler of its own, and the second is judged against the first's median.
/// </summary>
public sealed partial class EngineSuite
{
    private JobsLoad? _jobsLoadOnOneThread;
    private JobsLoad? _jobsLoadOnEightThreads;

    // The one-thread run first: the eight-thread run's limit is read against the median it measured in the
    // same pass.
    private BenchmarkScenario[] JobsLoadOnOneThreadAndOnEight() =>
    [
        JobsLoadOn(JobsLoadOnOneThread, threadCount: 1, () => _jobsLoadOnOneThread, StartJobsLoadOnOneThread),
        JobsLoadOn(
            JobsLoadOnEightThreads, JobsLoadThreads, () => _jobsLoadOnEightThreads, StartJobsLoadOnEightThreads,
            new MedianLimit(JobsLoadOnOneThread, HalfTheOneThreadMedian)),
    ];

    // One run of jobs-load. The report carries its thread count, chunk size and chunk count, the bytes of
    // every thread that ran the work (the tick thread's from the verb, the workers' from the load itself)
    // and the sum the pass folded, in the 16 hex digits rng-draws writes its own in: the same digits on any
    // number of threads, so a reader of the report sees the two runs agree (goal.md, *Done when*, "Visible").
    private static BenchmarkScenario JobsLoadOn(
        string name, int threadCount, Func<JobsLoad?> latestPass, Func<TimeProvider, Action<long>> start,
        MedianLimit? limit = null) =>
        new(name, JobsLoadWarmUpTicks, JobsLoadMeasuredTicks, JobsLoadBudget, start)
        {
            ParallelWork = JobsLoad.ScenarioWorkOn(threadCount),
            MedianLimit = limit,
            AllocatedOnOtherThreads = () => latestPass()?.AllocatedOnWorkers ?? 0,
            Produced = () => FormattableString.Invariant($"0x{latestPass()?.Accumulated ?? 0:X16}"),
        };

    private Action<long> StartJobsLoadOnOneThread(TimeProvider time) =>
        ANewPassOf(ref _jobsLoadOnOneThread, threadCount: 1).RunTick;

    private Action<long> StartJobsLoadOnEightThreads(TimeProvider time) =>
        ANewPassOf(ref _jobsLoadOnEightThreads, JobsLoadThreads).RunTick;

    // A pass of its own for every start, as the scenarios above have: a scheduler and its workers, the
    // reduction and the sum. The pass before it is disposed first, so its workers end and are not left
    // asleep beside the ones being measured.
    private static JobsLoad ANewPassOf(ref JobsLoad? latestPass, int threadCount)
    {
        latestPass?.Dispose();
        latestPass = new JobsLoad(threadCount);
        return latestPass;
    }

    // The last pass of each run holds a scheduler whose workers end with the suite.
    private void DisposeJobsLoad()
    {
        _jobsLoadOnOneThread?.Dispose();
        _jobsLoadOnEightThreads?.Dispose();
    }
}

// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime;
using NUnit.Framework.Internal;

namespace Economicon.Testing;

/// <summary>Measures the bytes a piece of code allocates, for tests that assert it allocates none.</summary>
public static class Allocation
{
    /// <summary>
    /// Runs the code <paramref name="warmUpRuns"/> times, then <paramref name="measuredRuns"/> times more, and
    /// returns the bytes the calling thread allocated over the measured runs. Each run is handed its number,
    /// from 0 for the first warm-up run.
    /// </summary>
    /// <remarks>
    /// The count is exact only where nothing else can move it, so the call throws, running nothing, in a test
    /// host that collects in the background (set <c>ConcurrentGarbageCollection</c> to <c>false</c> in the test
    /// project file) and in a fixture NUnit may run beside others (mark it <c>[NonParallelizable]</c>). Code that
    /// NUnit did not start is not checked for the second: keep other threads from running beside it yourself.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The host or the fixture cannot give an exact count.</exception>
    public static long Measure(int warmUpRuns, int measuredRuns, Action<int> run) =>
        MeasureEveryThread(warmUpRuns, measuredRuns, run, NoOtherThreads).OnTheCallingThread;

    /// <summary>
    /// The same measurement for code that hands work to other threads: the bytes the calling thread
    /// allocated over the measured runs, and the bytes <paramref name="onOtherThreads"/> counted on the
    /// threads it handed work to. A thread's count can be read by that thread alone, so the caller hands in
    /// the reading of the others - <c>Economicon.Core.Jobs.WorkerBytes</c> for a job pool - which is read
    /// once before the measured runs and once after, outside the calling thread's own two readings.
    /// </summary>
    /// <remarks>
    /// The reading must count only the threads the runs use, and nothing it does between the two readings
    /// may allocate on them, or the answer holds bytes the runs did not allocate. Both readings happen
    /// where no run is in flight, so the threads are between calls when each is taken.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The host or the fixture cannot give an exact count.</exception>
    public static AllocatedBytes MeasureEveryThread(
        int warmUpRuns, int measuredRuns, Action<int> run, Func<long> onOtherThreads)
    {
        // A first run's one-off work (a type's static fields, say) would read as an allocation of the code,
        // and with no measured run the answer would be 0 for code that never ran.
        ArgumentOutOfRangeException.ThrowIfLessThan(warmUpRuns, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(measuredRuns, 1);
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(onOtherThreads);
        RefuseAHostThatCollectsInTheBackground();
        RefuseAWorkerThatRunsFixturesInParallel();

        for (var number = 0; number < warmUpRuns; number++)
        {
            run(number);
        }

        // The other threads are read first, so what reading them costs this thread is outside its own two
        // readings, as econ bench reads a scenario's other threads (ScenarioMeasurement).
        var otherThreadsBefore = onOtherThreads();

        // Nothing but the measured runs may stand between the two readings: whatever does is on the count.
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var number = warmUpRuns; number < warmUpRuns + measuredRuns; number++)
        {
            run(number);
        }

        var onTheCallingThread = GC.GetAllocatedBytesForCurrentThread() - before;
        return new AllocatedBytes(onTheCallingThread, onOtherThreads() - otherThreadsBefore);
    }

    // Code that hands work to no other thread: the same measurement, with nothing to add to it.
    private static long NoOtherThreads() => 0;

    // When a background collection ends its mark phase the runtime drops the thread's allocation buffer without
    // taking the unused part off the thread's count. The latency mode is the fact the collector itself asks
    // before it starts one: Batch in a host that never collects in the background, whatever switched it off
    // (work/m1-measurement/progress.md, T2).
    private static void RefuseAHostThatCollectsInTheBackground()
    {
        if (GCSettings.LatencyMode != GCLatencyMode.Batch)
        {
            throw new InvalidOperationException(
                "Allocation cannot be measured exactly in a test host that collects in the background: a "
                + "background collection adds up to 8 KB that nobody allocated to the thread's byte count. Set "
                + "<ConcurrentGarbageCollection>false</ConcurrentGarbageCollection> in the test project file, and "
                + "leave the environment variable DOTNET_gcConcurrent unset or 0 "
                + $"(the collector's latency mode is {GCSettings.LatencyMode}, not {GCLatencyMode.Batch}).");
        }
    }

    // The runtime keeps a table of generic calls that all threads share, and charges its growth to whichever
    // thread is calling when another thread's calls fill it: 12,360 B on this thread's count, once in a few
    // hundred runs. NUnit runs a [NonParallelizable] fixture on a worker of its own after the parallel ones
    // have finished, and the worker's queue says which kind it is (work/m1-measurement/progress.md, T2).
    private static void RefuseAWorkerThatRunsFixturesInParallel()
    {
        if (TestExecutionContext.CurrentContext.TestWorker?.WorkQueue.IsParallelQueue == true)
        {
            throw new InvalidOperationException(
                "Allocation cannot be measured exactly where other fixtures may run beside this one: the runtime "
                + "charges memory it shares between threads to whichever thread is calling. Mark the fixture "
                + "[NonParallelizable].");
        }
    }
}

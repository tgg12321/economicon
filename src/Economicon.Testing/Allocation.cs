// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime;

namespace Economicon.Testing;

/// <summary>Measures the bytes a piece of code allocates, for tests that assert it allocates none.</summary>
public static class Allocation
{
    /// <summary>
    /// Runs the code <paramref name="warmUpRuns"/> times, then <paramref name="measuredRuns"/> times more, and
    /// returns the bytes the calling thread allocated over the measured runs. Each run is handed its number,
    /// from 0 for the first warm-up run.
    /// </summary>
    public static long Measure(int warmUpRuns, int measuredRuns, Action<int> run)
    {
        // A first run's one-off work (a type's static fields, say) would read as an allocation of the code,
        // and with no measured run the answer would be 0 for code that never ran.
        ArgumentOutOfRangeException.ThrowIfLessThan(warmUpRuns, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(measuredRuns, 1);
        ArgumentNullException.ThrowIfNull(run);
        RefuseAHostThatCollectsInTheBackground();

        for (var number = 0; number < warmUpRuns; number++)
        {
            run(number);
        }

        // Nothing but the measured runs may stand between the two readings: whatever does is on the count.
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var number = warmUpRuns; number < warmUpRuns + measuredRuns; number++)
        {
            run(number);
        }

        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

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
}

// SPDX-License-Identifier: AGPL-3.0-only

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
}

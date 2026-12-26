// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// What a metric series costs in memory as a run goes on, which is the second budget of the tools' goal: the
/// same memory after 1,000 ticks as after 1,000,000 (work/m5-inspector-profiler/goal.md,
/// <c>Performance</c>). The reading is the bytes the sampling thread allocates between a series' first
/// sample and its last: a series that kept its older points instead of merging them could only keep them by
/// allocating, so none is the proof that its memory is fixed, and the reading is exact on every machine
/// where a count of held bytes would not be.
/// </summary>
internal static class MetricSeriesMemory
{
    /// <summary>The short run the budget names.</summary>
    internal const int ShortRunTicks = 1_000;

    /// <summary>The long run it is read against: a thousand times the ticks, for the same memory.</summary>
    internal const int LongRunTicks = 1_000_000;

    // One series of one sampler, named as the world's own are: the reading is of a series and not of a world.
    private const string Pack = EngineSuite.Name;
    private const string Series = $"{Pack}:metric-series-memory";

    /// <summary>
    /// The bytes sampling one series over <paramref name="ticks"/> ticks allocates on the calling thread,
    /// counted from after its first sample so that nothing the sampler sets up on its first tick is read as
    /// growth. Call it off a measured frame: it takes the ticks it is given.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Fewer than the one tick that takes the first sample.</exception>
    internal static long BytesOverTicks(int ticks)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(ticks, 1);

        using var sampler = new MetricSampler(InspectedWorld.SampleCapacity);
        var counter = sampler.CreateMeter(Pack).CreateCounter<long>(Series);
        counter.Add(1);
        sampler.EndTick(0);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var tick = 1; tick <= ticks; tick++)
        {
            counter.Add(1);
            sampler.EndTick(tick);
        }

        return GC.GetAllocatedBytesForCurrentThread() - before;
    }
}

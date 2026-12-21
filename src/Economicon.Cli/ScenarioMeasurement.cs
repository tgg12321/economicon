// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// What the measured ticks of one pass of a benchmark scenario cost: the time of a tick in nanoseconds, the
/// ticks longer than the scenario's maximum budget, and the bytes allocated on the thread that ran them,
/// with the bytes the scenario counted on its other threads where it counts them
/// (<see cref="BenchmarkScenario.AllocatedOnOtherThreads"/>).
/// </summary>
public sealed record ScenarioMeasurement(
    long MedianNanoseconds, long Percentile99Nanoseconds, long MaximumNanoseconds, int Hitches, long AllocatedBytes)
{
    private const long NanosecondsPerSecond = 1_000_000_000;

    /// <summary>
    /// Makes the scenario new, runs its warm-up ticks and then its measured ticks, using GPU completion intervals
    /// for frame passes and the host clock <paramref name="time"/> for other ticks. The times are the first
    /// pass's; the byte count is only reported once a second pass of the same ticks has read it too, except
    /// for a scenario that may allocate, which is measured in one pass because no rule judges its bytes.
    /// </summary>
    public static ScenarioMeasurement Of(BenchmarkScenario scenario, TimeProvider time)
    {
        var pass = PassOf(scenario, time);

        // A thread's byte counter only ever rises, so nothing can make a reading too low: a pass within what
        // the scenario allows is proof that its ticks kept to it, and a scenario that allows nothing is this
        // same test at zero.
        if (scenario.MayAllocate || pass.AllocatedBytes <= ScenarioJudgement.BytesAllowedOf(scenario))
        {
            // Neither reading of the count is a verdict on a scenario that may allocate, so a second pass of
            // one would load all its content again to confirm a number nothing judges.
            return pass;
        }

        // Over the allowance it is not proof of the opposite: the runtime
        // charges the thread that happens to be casting when a table it shares between threads grows (3,120
        // to 98,352 bytes, one rung per size of it), and a background collection leaves up to 8 KB of a
        // dropped allocation buffer on the count. Both are races that catch a pass now and then, while ticks
        // that really allocate allocate again on every one, so a second pass of the same ticks tells the two
        // apart and its count is the one reported (work/m1-measurement/progress.md, T21).
        return pass with { AllocatedBytes = PassOf(scenario, time).AllocatedBytes };
    }

    private static ScenarioMeasurement PassOf(BenchmarkScenario scenario, TimeProvider time)
    {
        var runTick = scenario.Start(time);

        // Made before the warm-up: between the two readings of the byte counter nothing allocates but the
        // ticks, so the count is theirs alone.
        var tickTimes = new long[scenario.MeasuredTicks];
        var frames = runTick.Target as FramePass;
        var beforeEachTick = scenario.BeforeEachTick;
        for (var tick = 0; tick < scenario.WarmUpTicks; tick++)
        {
            beforeEachTick?.Invoke(tick);
            runTick(tick);
        }

        // A scenario that hands work to other threads counts their bytes itself, since no thread can read
        // another's count. Its count is read outside this thread's two readings, so reading it costs this
        // thread's count nothing.
        var onOtherThreads = scenario.AllocatedOnOtherThreads?.Invoke() ?? 0;
        var allocatedBytes = GC.GetAllocatedBytesForCurrentThread();
        for (var tick = 0; tick < tickTimes.Length; tick++)
        {
            // Outside the two readings: what the tick is handed to work through is not the work its budget is
            // a promise about (BenchmarkScenario.BeforeEachTick).
            beforeEachTick?.Invoke(scenario.WarmUpTicks + tick);

            if (frames is null)
            {
                var start = time.GetTimestamp();
                runTick(scenario.WarmUpTicks + tick);
                tickTimes[tick] = time.GetTimestamp() - start;
            }
            else
            {
                runTick(scenario.WarmUpTicks + tick);
                frames.Collect(tickTimes, final: false);
            }
        }

        frames?.Collect(tickTimes, final: true);
        allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocatedBytes;
        allocatedBytes += (scenario.AllocatedOnOtherThreads?.Invoke() ?? 0) - onOtherThreads;

        var frequency = frames is null ? time.TimestampFrequency : TimeSpan.TicksPerSecond;
        return Summarize(tickTimes, frequency, scenario.Budget.Maximum, allocatedBytes);
    }

    private static ScenarioMeasurement Summarize(long[] tickTimes, long frequency, TimeSpan maximum, long allocatedBytes)
    {
        // The times stay in the clock's own units until here, and become nanoseconds in whole numbers: the
        // same tick reads the same on a clock of any frequency, with nothing rounded through a double.
        for (var tick = 0; tick < tickTimes.Length; tick++)
        {
            tickTimes[tick] = Nanoseconds(tickTimes[tick], frequency);
        }

        Array.Sort(tickTimes);
        return new ScenarioMeasurement(
            AtPercent(tickTimes, 50),
            AtPercent(tickTimes, 99),
            tickTimes[^1],
            CountLongerThan(tickTimes, maximum),
            allocatedBytes);
    }

    /// <summary>
    /// A span of the clock's own units in whole nanoseconds: the same span reads the same on a clock of any
    /// frequency, with nothing rounded through a double. A system's times are turned by this too
    /// (<see cref="SystemReport"/>), so every time in a report comes from one rule.
    /// </summary>
    // Through 128 bits: a tick of ten seconds on a nanosecond clock already overflows 64 in the product.
    internal static long Nanoseconds(long timestamps, long frequency) =>
        (long)((Int128)timestamps * NanosecondsPerSecond / frequency);

    /// <summary>
    /// Nearest rank over times already sorted: the shortest time that at least that share of them kept to,
    /// always a time something really took (work/m1-measurement/progress.md, T7). The median of a baseline's
    /// runs is taken by the same rule (<see cref="ScenarioBaseline"/>).
    /// </summary>
    internal static long AtPercent(long[] sorted, int percent) => sorted[RankAtPercent(sorted.LongLength, percent)];

    /// <summary>
    /// Where in <paramref name="count"/> sorted numbers the one at <paramref name="percent"/> sits by that
    /// same rule, for the percentiles taken of something other than a long (<see cref="PairedComparison"/>).
    /// </summary>
    internal static long RankAtPercent(long count, int percent) => (((count * percent) + 99) / 100) - 1;

    // A hitch is a measured tick longer than the scenario's maximum budget (work/m1-measurement/questions.md,
    // A1). Through 128 bits again: the longest TimeSpan in nanoseconds does not fit 64.
    private static int CountLongerThan(long[] nanoseconds, TimeSpan budget)
    {
        var budgetNanoseconds = (Int128)budget.Ticks * TimeSpan.NanosecondsPerTick;
        var longer = 0;
        foreach (var tick in nanoseconds)
        {
            if (tick > budgetNanoseconds)
            {
                longer++;
            }
        }

        return longer;
    }
}

// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;
#pragma warning disable MA0051

namespace Mercator.Cli;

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
    /// The part of <see cref="AllocatedBytes"/> the thread that ran the measured ticks allocated itself, the
    /// rest being what the scenario counted on its other threads. A drawn scenario that loads while it draws
    /// is judged on this number alone: loading allocates on the threads it runs on, and the frame thread
    /// still allocates not one byte (<see cref="BenchmarkScenario.TickThreadMustAllocateNothing"/>).
    /// </summary>
    public long AllocatedOnTheTickThread { get; init; }

    /// <summary>
    /// The frames of the first pass that went over the hitch threshold, each with its own CPU zones. None
    /// for a scenario that draws nothing, which has no frames to capture.
    /// </summary>
    internal FrameHitchesReport? FrameHitches { get; init; }

    /// <summary>
    /// The clock the measured times were taken on, which the pass chooses and no scenario declares: a frame
    /// pass is timed by the intervals between its own frames' completions and every other tick by the host
    /// clock, from the tick's start to its end. Part of the shape a baseline is stored under, because two
    /// clocks do not measure the same thing (work/m4-frame-bench/progress.md, T8).
    /// </summary>
    public string TimingMetric { get; init; } = TheHostClock;

    /// <summary>What a tick measured on the host clock is timed by, from its start to its end.</summary>
    public const string TheHostClock = "host clock over the whole tick";

    /// <summary>What a drawn scene whose own frames are timed on the GPU's completions is timed by.</summary>
    public const string FrameCompletionIntervals = "frame completion intervals";

    /// <summary>
    /// What a drawn scene is timed by when the engine's own frame is what is judged: the CPU frame from its
    /// start to its submission, with the waits the GPU and the display put in it taken out. A hosted software
    /// driver's completion intervals measure the driver and a visible window's measure the screen's refresh
    /// rate, so both a nightly run and a scene that declares it judge the engine's own CPU work instead,
    /// under an identity of its own (work/m4-frame-bench/goal.md, nightly CPU statistics;
    /// <see cref="BenchmarkScenario.TimedOnTheCpuFrameLessItsWaits"/>).
    /// </summary>
    // No apostrophe in it: the identity goes through the JSON report, where one is escaped, and a reader
    // matching the clock by eye or by text would not find it.
    public const string TheCpuFrameLessItsWaits =
        "CPU frame to submit, less the waits for a frame in flight and for the next image to show and the "
        + "span inside the submission";

    /// <summary>
    /// What the intervals between the pass's own frames' completions came to, beside the CPU times it was
    /// judged on. None for a pass timed on those intervals, whose three times are these, and for a pass that
    /// draws nothing.
    /// </summary>
    internal GpuInclusiveFrames? GpuInclusive { get; init; }

    /// <summary>
    /// Makes the scenario new, runs its warm-up ticks and then its measured ticks, using GPU completion intervals
    /// for frame passes and the host clock <paramref name="time"/> for other ticks. The times are the first
    /// pass's; the byte count is only reported once a second pass of the same ticks has read it too, except
    /// for a scenario that may allocate, which is measured in one pass because no rule judges its bytes.
    /// </summary>
    /// <param name="scenario">The scenario to measure.</param>
    /// <param name="time">The clock the scenario and the pass both read.</param>
    /// <param name="hitchThreshold">
    /// What a completed frame has to pass for its CPU zones to be kept; the scenario's maximum budget, which
    /// is the line a hitch is counted at, unless the run names a lower one to demonstrate the capture on a
    /// machine that has no hitch of its own (<c>--hitch-over</c>). It never moves the hitch count.
    /// </param>
    /// <param name="theCpuFrame">
    /// Whether the run asks for every drawn scene to be timed on <see cref="TheCpuFrameLessItsWaits"/> rather
    /// than on the intervals between its frames' completions, which is the nightly policy (<c>--nightly</c>).
    /// A scene that declares the same clock for itself is timed on it whatever the run asks
    /// (<see cref="BenchmarkScenario.TimedOnTheCpuFrameLessItsWaits"/>). A scenario that draws nothing is
    /// timed on the host clock either way.
    /// </param>
    public static ScenarioMeasurement Of(
        BenchmarkScenario scenario, TimeProvider time, TimeSpan? hitchThreshold = null,
        bool theCpuFrame = false)
    {
        ArgumentNullException.ThrowIfNull(scenario);

        var keepFramesOver = hitchThreshold ?? scenario.Budget.Maximum;
        theCpuFrame = theCpuFrame || scenario.TimedOnTheCpuFrameLessItsWaits;
        var pass = PassOf(scenario, time, keepFramesOver, theCpuFrame);

        // A thread's byte counter only ever rises, so nothing can make a reading too low: a pass within what
        // the scenario allows is proof that its ticks kept to it, and a scenario that allows nothing is this
        // same test at zero. The rule that judges the pass is the one that decides whether a second is worth
        // taking, so a scenario whose bytes nothing judges is measured in one pass: a second would load all
        // its content again to confirm a number nothing reads as a verdict.
        if (ScenarioJudgement.WhatTheZeroByteRuleSays(scenario, pass) is null)
        {
            return pass;
        }

        // Over the allowance it is not proof of the opposite: the runtime
        // charges the thread that happens to be casting when a table it shares between threads grows (3,120
        // to 98,352 bytes, one rung per size of it), and a background collection leaves up to 8 KB of a
        // dropped allocation buffer on the count. Both are races that catch a pass now and then, while ticks
        // that really allocate allocate again on every one, so a second pass of the same ticks tells the two
        // apart and its count is the one reported (work/m1-measurement/progress.md, T21).
        Console.Error.WriteLine($"DIAG {scenario.Name}: the first pass allocated {pass.AllocatedOnTheTickThread} bytes on the tick's thread, so a second pass runs");
        var second = PassOf(scenario, time, keepFramesOver, theCpuFrame);
        return pass with
        {
            AllocatedBytes = second.AllocatedBytes,
            AllocatedOnTheTickThread = second.AllocatedOnTheTickThread,
        };
    }

    private static readonly long[] DiagBytes = new long[4096];
    private static readonly int[] DiagCollections = new int[4096];

    private static ScenarioMeasurement PassOf(
        BenchmarkScenario scenario, TimeProvider time, TimeSpan hitchThreshold, bool theCpuFrame)
    {
        var diagStarted = System.Diagnostics.Stopwatch.StartNew();
        var runTick = scenario.Start(time);
        Console.Error.WriteLine($"DIAG {scenario.Name}: started in {diagStarted.Elapsed}");

        // Made before the warm-up: between the two readings of the byte counter nothing allocates but the
        // ticks, so the count is theirs alone. Room for the longest window the scenario may extend to, which
        // is its measured ticks unless it extends them (BenchmarkScenario.MostMeasuredTicks).
        var tickTimes = new long[scenario.MostMeasuredTicks];
        var frames = runTick.Target as FramePass;

        var gpuIntervals = TheIntervalsItAlsoKeeps(scenario, frames, theCpuFrame);

        // Before the warm-up, so every measured frame can be captured and the zones a warmed frame records
        // are inside the pass's own byte count (goal.md, capture bookkeeping allocates nothing).
        frames?.CaptureHitchesOver(hitchThreshold);
        for (var tick = 0; tick < scenario.WarmUpTicks; tick++)
        {
            scenario.BeforeEachTick?.Invoke(tick);
            runTick(tick);
        }

        // A scenario that hands work to other threads counts their bytes itself, since no thread can read
        // another's count. Its count is read outside this thread's two readings, so reading it costs this
        // thread's count nothing.
        var onOtherThreads = scenario.AllocatedOnOtherThreads?.Invoke() ?? 0;
        var onTheTickThread = GC.GetAllocatedBytesForCurrentThread();
        var measured = MeasureTheWindow(scenario, time, runTick, frames, tickTimes);
        onTheTickThread = GC.GetAllocatedBytesForCurrentThread() - onTheTickThread;
        onOtherThreads = (scenario.AllocatedOnOtherThreads?.Invoke() ?? 0) - onOtherThreads;
        Console.Error.WriteLine($"DIAG {scenario.Name}: pass over at {diagStarted.Elapsed}, {onTheTickThread} bytes on the tick's thread, collections {GC.CollectionCount(0)}/{GC.CollectionCount(1)}/{GC.CollectionCount(2)}");
        for (var tick = 0; tick < measured; tick++)
        {
            if (DiagBytes[tick] != 0)
            {
                Console.Error.WriteLine($"DIAG {scenario.Name}: measured tick {tick} allocated {DiagBytes[tick]} bytes, collections by then {DiagCollections[tick]}");
            }
        }

        var frequency = frames is null ? time.TimestampFrequency : TimeSpan.TicksPerSecond;

        // Only the ticks that really ran: the slots a window that did not need its whole room left untouched
        // read as no time at all and would enter the statistics as the fastest ticks of the pass. Trimmed
        // here rather than before the byte count, so the copy it takes is no tick's. What the capture holds
        // is encoded here too, after both byte readings: building it is not work any frame of the pass paid
        // for (goal.md, reporting happens outside the frame path).
        return Summarize(
            measured == tickTimes.Length ? tickTimes : tickTimes[..measured],
            frequency,
            scenario.Budget.Maximum,
            onTheTickThread,
            onOtherThreads) with
        {
            FrameHitches = frames?.Hitches?.Report(),
            TimingMetric = TheMetricOf(frames, gpuIntervals),
            GpuInclusive = GpuInclusiveOf(gpuIntervals, measured),
        };
    }

    // Room for the GPU-inclusive interval of every frame a nightly pass may measure, which the pass fills
    // while the times it is judged on hold its CPU frames; none for every other pass. Made before the
    // warm-up, as the tick times are, so no measured frame allocates (FramePass.TimeTheCpuFrame).
    private static long[]? TheIntervalsItAlsoKeeps(
        BenchmarkScenario scenario, FramePass? frames, bool theCpuFrame)
    {
        if (!theCpuFrame || frames is null)
        {
            return null;
        }

        var gpuIntervals = new long[scenario.MostMeasuredTicks];
        frames.TimeTheCpuFrame(gpuIntervals);
        return gpuIntervals;
    }

    // What the pass timed its ticks by: the host clock for a scenario that draws nothing, and for a drawn
    // scene whichever of the two frame clocks the run asked for.
    private static string TheMetricOf(FramePass? frames, long[]? gpuIntervals) => frames switch
    {
        null => TheHostClock,
        _ when gpuIntervals is not null => TheCpuFrameLessItsWaits,
        _ => FrameCompletionIntervals,
    };

    // The GPU-inclusive intervals of a pass timed on its CPU frames, summarized by the rule the judged times
    // are summarized by; none for a pass that was timed on those intervals itself.
    private static GpuInclusiveFrames? GpuInclusiveOf(long[]? gpuIntervals, int measured)
    {
        if (gpuIntervals is null)
        {
            return null;
        }

        var intervals = measured == gpuIntervals.Length ? gpuIntervals : gpuIntervals[..measured];
        for (var frame = 0; frame < intervals.Length; frame++)
        {
            intervals[frame] = Nanoseconds(intervals[frame], TimeSpan.TicksPerSecond);
        }

        Array.Sort(intervals);
        return new GpuInclusiveFrames(
            AtPercent(intervals, 50), AtPercent(intervals, 99), intervals[^1]);
    }

    // The measured ticks themselves, which answer with how many really ran.
    private static int MeasureTheWindow(
        BenchmarkScenario scenario, TimeProvider time, Action<long> runTick, FramePass? frames, long[] tickTimes)
    {
        var beforeEachTick = scenario.BeforeEachTick;
        var measured = 0;
        while (measured < tickTimes.Length && KeepMeasuring(scenario, measured))
        {
            var diagBefore = GC.GetAllocatedBytesForCurrentThread();
            // Outside the two readings: what the tick is handed to work through is not the work its budget is
            // a promise about (BenchmarkScenario.BeforeEachTick).
            beforeEachTick?.Invoke(scenario.WarmUpTicks + measured);

            if (frames is null)
            {
                var start = time.GetTimestamp();
                runTick(scenario.WarmUpTicks + measured);
                tickTimes[measured] = time.GetTimestamp() - start;
            }
            else
            {
                runTick(scenario.WarmUpTicks + measured);
                frames.Collect(tickTimes, measured + 1, final: false);
            }

            if (measured < DiagBytes.Length)
            {
                DiagBytes[measured] = GC.GetAllocatedBytesForCurrentThread() - diagBefore;
                DiagCollections[measured] = GC.CollectionCount(2);
            }

            measured++;
        }

        frames?.Collect(tickTimes, measured, final: true);
        return measured;
    }

    // The window the scenario states, and then as many more ticks as it asks for: a scenario whose measured
    // window has to contain an event on a cadence of its own cannot state that window as a count
    // (BenchmarkScenario.MoreMeasuredTicksNeeded).
    private static bool KeepMeasuring(BenchmarkScenario scenario, int measured)
    {
        if (measured < scenario.MeasuredTicks)
        {
            return true;
        }

        return scenario.MoreMeasuredTicksNeeded?.Invoke() ?? false;
    }

    private static ScenarioMeasurement Summarize(
        long[] tickTimes, long frequency, TimeSpan maximum, long onTheTickThread, long onOtherThreads)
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
            onTheTickThread + onOtherThreads)
        {
            AllocatedOnTheTickThread = onTheTickThread,
        };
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

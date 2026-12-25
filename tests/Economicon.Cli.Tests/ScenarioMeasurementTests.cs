// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// A benchmark scenario's measured ticks, timed with a fake clock: every tick takes exactly as long as the
/// test says, on any machine.
/// </summary>
// Apart from the fixtures that run in parallel: the byte count is exact only where no other thread runs
// beside the ticks (work/m1-measurement/progress.md, T2).
[NonParallelizable]
public class ScenarioMeasurementTests
{
    [Test]
    public void Of_DelayedFrames_ConsumesEveryMeasuredCompletionOnceAndDrainsOnlyAtTheEnd()
    {
        long submitted = 10;
        long completed = 8;
        var drains = 0;
        var read = new List<long>();
        var frames = new FramePass(
            () =>
            {
                submitted++;
                if (submitted % 2 == 0)
                {
                    completed = submitted - 1;
                }
            },
            () => new FrameEvidence(submitted, null, default, default, 0, 0, 0),
            () => completed,
            frame =>
            {
                read.Add(frame);
                return TimeSpan.FromMicroseconds(frame);
            },
            () =>
            {
                drains++;
                completed = submitted;
            },
            TimeProvider.System);
        var scenario = new BenchmarkScenario("test:frames", 2, 5, Budget, _ => frames.Tick) { MayAllocate = true };

        var result = ScenarioMeasurement.Of(scenario, new FakeClock(default));

        Assert.That(read, Is.EqualTo(new long[] { 13, 14, 15, 16, 17 }));
        Assert.That(drains, Is.EqualTo(1));
        Assert.That(result.MedianNanoseconds, Is.EqualTo(15_000));
        Assert.That(result.MaximumNanoseconds, Is.EqualTo(17_000));
    }

    [Test]
    public void Of_APassWhoseFinalDrainLeavesAFrameUnfinished_Faults()
    {
        long submitted = 10;
        long completed = 8;
        var frames = new FramePass(
            // One frame behind at every submission, which is what a renderer with frames in flight does.
            () => completed = submitted++ - 1,
            () => new FrameEvidence(submitted, null, default, default, 0, 0, 0),
            () => completed,
            frame => TimeSpan.FromMicroseconds(frame),
            // A drain that leaves the last frame in flight: one measured tick would go uncounted.
            () => completed = submitted - 1,
            TimeProvider.System);
        var scenario = new BenchmarkScenario("test:unfinished", 2, 5, Budget, _ => frames.Tick) { MayAllocate = true };

        Assert.That(
            () => ScenarioMeasurement.Of(scenario, new FakeClock(default)),
            Throws.InvalidOperationException.With.Message.EqualTo(
                "The frame pass did not complete every measured tick."));
    }

    /// <summary>
    /// A scenario whose measured window has to contain an event on a cadence of its own keeps measuring past
    /// the ticks it states until the event has happened, and only the ticks that really ran are summarized
    /// (work/m4-frame-bench/goal.md, <c>Heaviest tick</c>).
    /// </summary>
    [Test]
    public void Of_AScenarioStillWaitingForItsEvent_MeasuresMoreTicksAndSummarizesOnlyThoseThatRan()
    {
        var ran = 0;
        var scenario = new BenchmarkScenario("test:extends", 2, 5, Budget, _ => _ => ran++)
        {
            MayAllocate = true,
            MostMeasuredTicks = 20,
            MoreMeasuredTicksNeeded = () => ran < 10,
        };

        var measurement = ScenarioMeasurement.Of(scenario, new FakeClock(default));

        Assert.Multiple(() =>
        {
            // Two warm-up ticks, the five measured ones the scenario states, and three more until the event:
            // eight measured ticks of the twenty there was room for.
            Assert.That(ran, Is.EqualTo(10));

            // Every tick of this clock takes one microsecond. The twelve slots no tick filled read as no time
            // at all, and a pass that summarized them would report a median and a maximum of zero.
            Assert.That(measurement.MedianNanoseconds, Is.EqualTo(NanosecondsPerMicrosecond));
            Assert.That(measurement.MaximumNanoseconds, Is.EqualTo(NanosecondsPerMicrosecond));
        });
    }

    // The window is bounded: a pass whose event never comes stops at the most ticks the scenario allows and
    // reports what it measured, leaving the scenario's own faults to say the event never came.
    [Test]
    public void Of_AScenarioWhoseEventNeverComes_StopsAtTheMostMeasuredTicksItAllows()
    {
        var ran = 0;
        var scenario = new BenchmarkScenario("test:capped", 0, 3, Budget, _ => _ => ran++)
        {
            MayAllocate = true,
            MostMeasuredTicks = 7,
            MoreMeasuredTicksNeeded = () => true,
        };

        ScenarioMeasurement.Of(scenario, new FakeClock(default));

        Assert.That(ran, Is.EqualTo(7));
    }

    // A frame pass counts its completions against the ticks that really ran, not against the room the longest
    // window was given: a pass that needed no extension would otherwise fault for frames it never submitted.
    [Test]
    public void Of_AFramePassThatNeededNoExtension_CountsItsCompletionsAgainstTheTicksThatRan()
    {
        long submitted = 10;
        long completed = 8;
        var frames = new FramePass(
            () => completed = submitted++ - 1,
            () => new FrameEvidence(submitted, null, default, default, 0, 0, 0),
            () => completed,
            frame => TimeSpan.FromMicroseconds(frame),
            () => completed = submitted,
            TimeProvider.System);
        var scenario = new BenchmarkScenario("test:unextended", 2, 5, Budget, _ => frames.Tick)
        {
            MayAllocate = true,
            MostMeasuredTicks = 20,
            MoreMeasuredTicksNeeded = () => false,
        };

        var measurement = ScenarioMeasurement.Of(scenario, new FakeClock(default));

        Assert.That(measurement.MaximumNanoseconds, Is.Positive);
    }

    // The frame the epic's hitch rule is about: one of the measured frames went over the scenario's maximum,
    // and what a reader needs is that frame's own CPU work, not the pass's latest.
    [Test]
    public void Of_AFrameOverTheScenariosMaximum_ReportsThatFramesOwnCpuZones()
    {
        var frames = AFramePassWhoseFrame(4, TimeSpan.FromMicroseconds(3_000));
        var scenario = new BenchmarkScenario("test:hitch", 2, 5, Budget, _ => frames.Tick) { MayAllocate = true };

        var measurement = ScenarioMeasurement.Of(scenario, new FakeClock(default));

        Assert.That(measurement.Hitches, Is.EqualTo(1));
        var hitches = measurement.FrameHitches!;
        Assert.That(hitches.ThresholdNanoseconds, Is.EqualTo(2_000_000));
        Assert.That(hitches.OverTheThreshold, Is.EqualTo(1));
        Assert.That(hitches.Captured, Is.EqualTo(1));
        Assert.That(hitches.Frames[0].SubmittedFrame, Is.EqualTo(4));
        Assert.That(hitches.Frames[0].ShownTick, Is.EqualTo(8));
        Assert.That(hitches.Frames[0].FrameTimeNanoseconds, Is.EqualTo(3_000_000));
        Assert.That(NamesOf(hitches.Frames[0].CpuZones), Is.EqualTo("frame, view"));
    }

    // Lowering what the capture keeps is how a hitch is demonstrated on a machine that never has one; what
    // the scenario is judged on is its own budget, and that number may not move with it.
    [Test]
    public void Of_AHitchThresholdOfItsOwn_CapturesAgainstItAndLeavesTheScenariosHitchCountAlone()
    {
        var frames = AFramePassWhoseFrame(0, TimeSpan.Zero);
        var scenario = new BenchmarkScenario("test:threshold", 2, 5, Budget, _ => frames.Tick) { MayAllocate = true };

        var measurement = ScenarioMeasurement.Of(scenario, new FakeClock(default), TimeSpan.FromMicroseconds(50));

        Assert.That(measurement.Hitches, Is.Zero);
        Assert.That(measurement.FrameHitches!.ThresholdNanoseconds, Is.EqualTo(50_000));
        Assert.That(measurement.FrameHitches!.OverTheThreshold, Is.EqualTo(5));
    }

    [Test]
    public void Of_ATickScenarioThatDrawsNothing_ReportsNoFrameHitchesAtAll()
    {
        var clock = new FakeClock(default);
        var scenario = ScenarioOf(clock, warmUpTicks: 0, measuredTicks: 3, _ => 1);

        var measurement = ScenarioMeasurement.Of(scenario, clock);

        Assert.That(measurement.FrameHitches, Is.Null);
    }

    // A GPU that finishes each frame while the next one draws, so every completion is consumed while its own
    // submission still holds its slot, and one frame of the test's choosing takes far longer than the rest.
    private static FramePass AFramePassWhoseFrame(long slow, TimeSpan takes)
    {
        long submitted = 0;
        long completed = 0;
        FramePass? frames = null;
        frames = new FramePass(
            () =>
            {
                using var view = frames!.Zones.OpenZone("view");
                submitted++;
                completed = submitted - 1;
            },
            () => new FrameEvidence(submitted, submitted * 2, default, default, 0, 0, 0),
            () => completed,
            frame => frame == slow ? takes : TimeSpan.FromMicroseconds(100),
            () => completed = submitted,
            TimeProvider.System);
        return frames;
    }

    private static string NamesOf(IReadOnlyList<FrameZoneReport> zones)
    {
        var names = new string[zones.Count];
        for (var zone = 0; zone < names.Length; zone++)
        {
            names[zone] = zones[zone].Name;
        }

        return string.Join(", ", names);
    }

    private const long NanosecondsPerMicrosecond = 1_000;

    private static readonly TickBudget Budget = new(
        Median: TimeSpan.FromMicroseconds(200),
        Percentile99: TimeSpan.FromMicroseconds(400),
        Maximum: TimeSpan.FromMicroseconds(2_000));

    [Test]
    public void Of_TicksOfKnownLengths_HoldsTheirMedian99thPercentileAndMaximumByNearestRank()
    {
        // 200 ticks of 200, 199, ... 1 microseconds: the 100th shortest is the median, the 198th the 99th
        // percentile. Between two ranks the median would read 100.5.
        var clock = new FakeClock(default);
        var scenario = ScenarioOf(clock, warmUpTicks: 0, measuredTicks: 200, tick => 200 - tick);

        var measurement = ScenarioMeasurement.Of(scenario, clock);

        Assert.That(
            (measurement.MedianNanoseconds, measurement.Percentile99Nanoseconds, measurement.MaximumNanoseconds),
            Is.EqualTo((100 * NanosecondsPerMicrosecond, 198 * NanosecondsPerMicrosecond, 200 * NanosecondsPerMicrosecond)));
    }

    [Test]
    public void Of_WarmUpTicks_RunBeforeTheMeasuredOnesAndAreNotTimed()
    {
        // A warm-up tick of a second would be the maximum if it were among the measured ones.
        var clock = new FakeClock(default);
        var ticksRun = new List<long>();
        var scenario = ScenarioOf(
            clock,
            warmUpTicks: 3,
            measuredTicks: 5,
            tick =>
            {
                ticksRun.Add(tick);
                return tick < 3 ? 1_000_000 : 10;
            });

        var measurement = ScenarioMeasurement.Of(scenario, clock);

        // Twice over: the list the ticks add to allocates, and a byte count above zero is only reported once a
        // second pass of the same ticks has read it too (Of_BytesOnlyOnePassOfTheTicksReads_AreNotReported).
        Assert.That(ticksRun, Is.EqualTo(Enumerable.Range(0, 8).Concat(Enumerable.Range(0, 8))));
        Assert.That(measurement.MaximumNanoseconds, Is.EqualTo(10 * NanosecondsPerMicrosecond));
    }

    // What a scenario whose tick needs events, input or a buffer put in place first asks of the bench: the
    // preparing is not the work the budget is about (work/m4-platform-input/goal.md, *Performance*, on the
    // input-frame scenario's burst being injected outside the timed span).
    [Test]
    public void Of_AScenarioWithWorkBeforeEachTick_RunsItBeforeEveryTickAndTimesNoneOfIt()
    {
        // The work before a tick takes a thousand microseconds and the tick ten: a pass that timed the work
        // would read every tick as 1,010 microseconds.
        var clock = new FakeClock(default);
        var order = new List<string>();
        var scenario = new BenchmarkScenario(
            "test:ticks",
            warmUpTicks: 1,
            measuredTicks: 2,
            Budget,
            _ => tick =>
            {
                order.Add($"tick {tick}");
                clock.Advance(10 - 1);
            })
        {
            BeforeEachTick = tick =>
            {
                order.Add($"before {tick}");
                clock.Advance(1_000);
            },
        };

        var measurement = ScenarioMeasurement.Of(scenario, clock);

        // Twice over: the list the ticks add to allocates, and a byte count above zero is only reported once
        // a second pass of the same ticks has read it too.
        string[] onePass = ["before 0", "tick 0", "before 1", "tick 1", "before 2", "tick 2"];
        Assert.That(order, Is.EqualTo(onePass.Concat(onePass)));
        Assert.That(measurement.MaximumNanoseconds, Is.EqualTo(10 * NanosecondsPerMicrosecond));
    }

    [Test]
    public void Of_AScenario_StartsItOnceWithTheClockItWasGiven()
    {
        var clock = new FakeClock(default);
        var handed = new List<TimeProvider>();
        var scenario = new BenchmarkScenario(
            "test:ticks",
            warmUpTicks: 2,
            measuredTicks: 2,
            Budget,
            time =>
            {
                handed.Add(time);
                return static _ => { };
            });

        ScenarioMeasurement.Of(scenario, clock);

        Assert.That(handed, Is.EqualTo([clock]));
    }

    [Test]
    public void Of_ATickOfHours_ReadsItsLengthInNanoseconds()
    {
        // 10,000 seconds: in the clock's units times a billion that is past what 64 bits hold.
        const long Microseconds = 10_000_000_000;
        var clock = new FakeClock(default);
        var scenario = ScenarioOf(clock, warmUpTicks: 0, measuredTicks: 1, _ => Microseconds);

        var measurement = ScenarioMeasurement.Of(scenario, clock);

        Assert.That(measurement.MaximumNanoseconds, Is.EqualTo(Microseconds * NanosecondsPerMicrosecond));
    }

    [Test]
    public void Of_TicksLongerThanTheMaximumBudget_CountsThemAsHitches()
    {
        // The budget's maximum is 2,000 microseconds: a tick of exactly that keeps to it.
        long[] microseconds = [10, 2_001, 10, 2_000, 10, 9_000, 10, 10, 10, 10];
        var clock = new FakeClock(default);
        var scenario = ScenarioOf(clock, warmUpTicks: 0, measuredTicks: 10, tick => microseconds[tick]);

        var measurement = ScenarioMeasurement.Of(scenario, clock);

        Assert.That(measurement.Hitches, Is.EqualTo(2));
    }

    [Test]
    public void Of_AMaximumBudgetAsLongAsATimeSpanGoes_CountsNoHitch()
    {
        var clock = new FakeClock(default);
        var scenario = new BenchmarkScenario(
            "test:ticks",
            warmUpTicks: 0,
            measuredTicks: 10,
            Budget with { Maximum = TimeSpan.MaxValue },
            static _ => static _ => { });

        var measurement = ScenarioMeasurement.Of(scenario, clock);

        Assert.That(measurement.Hitches, Is.Zero);
    }

    [Test]
    public void Of_AScenarioThatDoesNothing_AllocatesExactlyNothingOnTheTicksThread()
    {
        var clock = new FakeClock(default);
        var scenario = new BenchmarkScenario(
            "test:ticks", warmUpTicks: 100, measuredTicks: 10_000, Budget, static _ => static _ => { });

        var measurement = ScenarioMeasurement.Of(scenario, clock);

        Assert.That(measurement.AllocatedBytes, Is.Zero);
    }

    [Test]
    public void Of_AScenarioThatAllocatesNothing_AllocatesExactlyNothingOnTheTicksThread()
    {
        // A mod's tick, started the way a scenario is: its profiler takes the clock the scenario was handed.
        using var metrics = new MetricSampler(capacity: 1);
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var clock = new FakeClock(default);
        var scenario = new BenchmarkScenario(
            "testmod:workshop",
            warmUpTicks: 100,
            measuredTicks: 1_000,
            Budget,
            time => new Workshop(new Profiler(time, capacity: 64) { Capturing = true }, metrics, log).RunTick);

        var measurement = ScenarioMeasurement.Of(scenario, clock);
        metrics.EndTick(tick: 0);

        // Tick n builds n + 1 widgets: all 1,100 ticks ran.
        Assert.That(measurement.AllocatedBytes, Is.Zero);
        Assert.That(metrics.GetValue(series: 0, sample: 0), Is.EqualTo(1_100 * 1_101 / 2));
    }

    [TestCase(100, TestName = "{m}(the first)")]
    [TestCase(5_000, TestName = "{m}(one in the middle)")]
    [TestCase(10_099, TestName = "{m}(the last)")]
    public void Of_OneSmallObjectInOneMeasuredTick_AllocatesMoreThanNothing(int allocatingTick)
    {
        object? kept = null;
        var clock = new FakeClock(default);
        var scenario = new BenchmarkScenario(
            "test:ticks",
            warmUpTicks: 100,
            measuredTicks: 10_000,
            Budget,
            _ => tick =>
            {
                if (tick == allocatingTick)
                {
                    kept = new object();
                }
            });

        var measurement = ScenarioMeasurement.Of(scenario, clock);

        Assert.That(measurement.AllocatedBytes, Is.GreaterThan(0));
        Assert.That(kept, Is.Not.Null);
    }

    [Test]
    public void Of_AnObjectAllocatedInAWarmUpTick_IsNotCounted()
    {
        object? kept = null;
        var clock = new FakeClock(default);
        var scenario = new BenchmarkScenario(
            "test:ticks",
            warmUpTicks: 100,
            measuredTicks: 1_000,
            Budget,
            _ => tick =>
            {
                if (tick == 99)
                {
                    kept = new object();
                }
            });

        var measurement = ScenarioMeasurement.Of(scenario, clock);

        Assert.That(measurement.AllocatedBytes, Is.Zero);
        Assert.That(kept, Is.Not.Null);
    }

    [Test]
    public void Of_BytesOnlyOnePassOfTheTicksReads_AreNotReported()
    {
        // What the runtime charges a thread for a table it shares between threads, and what a background
        // collection leaves behind: bytes nobody allocated, on one pass of the ticks and not the next
        // (work/m1-measurement/progress.md, T21). That count is all the second pass contributes. It runs warm,
        // where the first pass pays the JIT's slow start, so its tail is far shorter (A8 reads a warm
        // `diag-load` 99th percentile up to 59 % lower); and because it reports no bytes such a run is
        // recordable, so reporting its times would store a baseline of about half the true tail (T24).
        const long ColdTickMicroseconds = 100;
        const long WarmTickMicroseconds = 10;
        object? kept = null;
        var passes = 0;
        var clock = new FakeClock(default);
        var scenario = new BenchmarkScenario(
            "test:ticks",
            warmUpTicks: 10,
            measuredTicks: 100,
            Budget,
            _ =>
            {
                var theFirstPass = ++passes == 1;
                return tick =>
                {
                    if (theFirstPass && tick == 50)
                    {
                        kept = new object();
                    }

                    // One microsecond less than the tick's length, as in ScenarioOf: the clock is a
                    // microsecond later at each of the two readings around the tick.
                    clock.Advance((theFirstPass ? ColdTickMicroseconds : WarmTickMicroseconds) - 1);
                };
            });

        var measurement = ScenarioMeasurement.Of(scenario, clock);

        Assert.That(measurement.AllocatedBytes, Is.Zero);
        Assert.That(passes, Is.EqualTo(2));
        Assert.That(kept, Is.Not.Null);
        Assert.That(
            (measurement.MedianNanoseconds, measurement.Percentile99Nanoseconds, measurement.MaximumNanoseconds),
            Is.EqualTo((
                ColdTickMicroseconds * NanosecondsPerMicrosecond,
                ColdTickMicroseconds * NanosecondsPerMicrosecond,
                ColdTickMicroseconds * NanosecondsPerMicrosecond)));
    }

    [Test]
    public void Of_BytesEveryPassOfTheTicksReads_AreReportedFromOnePassAlone()
    {
        // A second pass confirms the count; it never adds to it.
        object? kept = null;
        var clock = new FakeClock(default);
        var ofOneArray = Allocation.Measure(warmUpRuns: 1, measuredRuns: 1, _ => kept = new byte[1_000]);
        var scenario = new BenchmarkScenario(
            "test:ticks",
            warmUpTicks: 10,
            measuredTicks: 100,
            Budget,
            _ => tick =>
            {
                if (tick == 50)
                {
                    kept = new byte[1_000];
                }
            });

        var measurement = ScenarioMeasurement.Of(scenario, clock);

        Assert.That(measurement.AllocatedBytes, Is.EqualTo(ofOneArray));
    }

    // The second pass is there to tell bytes the ticks really allocated from bytes the runtime charged the
    // thread (the test above), and a scenario that may allocate is judged by neither: it would pay for a
    // whole second pass of a load to confirm a count nothing reads as a verdict.
    [Test]
    public void Of_AScenarioThatMayAllocate_RunsOnePassAndReportsItsBytes()
    {
        object? kept = null;
        var passes = 0;
        var clock = new FakeClock(default);
        var scenario = new BenchmarkScenario(
            "test:loads",
            warmUpTicks: 10,
            measuredTicks: 100,
            Budget,
            _ =>
            {
                passes++;
                return _ => kept = new byte[1_000];
            })
        {
            MayAllocate = true,
        };

        var measurement = ScenarioMeasurement.Of(scenario, clock);

        Assert.That(passes, Is.EqualTo(1));
        Assert.That(measurement.AllocatedBytes, Is.GreaterThan(0));
        Assert.That(kept, Is.Not.Null);
    }

    // A drawn scenario that loads while it draws is judged on the frame thread's own bytes, so the pass has
    // to say which of its bytes were the tick thread's and which its other threads'
    // (work/m4-frame-bench/goal.md, "Loading and refill remain inside the measured proof").
    [Test]
    public void Of_AScenarioThatCountsItsOtherThreads_ReportsTheTickThreadsOwnBytesApart()
    {
        var onOtherThreads = 0L;
        var clock = new FakeClock(default);
        var scenario = new BenchmarkScenario(
            "test:loads-while-it-draws",
            warmUpTicks: 10,
            measuredTicks: 100,
            Budget,
            _ =>
            {
                onOtherThreads = 0;
                return _ => onOtherThreads += 1_000;
            })
        {
            MayAllocate = true,
            AllocatedOnOtherThreads = () => onOtherThreads,
        };

        var measurement = ScenarioMeasurement.Of(scenario, clock);

        Assert.That(measurement.AllocatedBytes, Is.EqualTo(100_000));
        Assert.That(measurement.AllocatedOnTheTickThread, Is.Zero);
    }

    // The one rule a scenario-wide MayAllocate cannot switch off: the thread the ticks run on is read again
    // on a second pass, because a count above zero there is the difference between a frame that allocates and
    // the runtime charging the thread for something it shares (the tests above).
    [Test]
    public void Of_ATickThreadThatAllocatesWhereItMustNot_TakesASecondPassAndReportsItsOwnBytes()
    {
        object? kept = null;
        var passes = 0;
        var clock = new FakeClock(default);
        var scenario = new BenchmarkScenario(
            "test:draws-while-it-loads",
            warmUpTicks: 10,
            measuredTicks: 100,
            Budget,
            _ =>
            {
                passes++;
                return _ => kept = new byte[1_000];
            })
        {
            MayAllocate = true,
            TickThreadMustAllocateNothing = true,
        };

        var measurement = ScenarioMeasurement.Of(scenario, clock);

        Assert.That(passes, Is.EqualTo(2));
        Assert.That(measurement.AllocatedOnTheTickThread, Is.GreaterThan(0));
        Assert.That(kept, Is.Not.Null);
    }

    // The clock is a microsecond later at each reading, so a tick that moves it on by one less than its length
    // takes that length between the reading before it and the reading after it.
    private static BenchmarkScenario ScenarioOf(
        FakeClock clock, int warmUpTicks, int measuredTicks, Func<long, long> microsecondsOfTick) =>
        new("test:ticks", warmUpTicks, measuredTicks, Budget, _ => tick => clock.Advance(microsecondsOfTick(tick) - 1));

    // A scenario with an allowance of its own allocates on every pass by definition, so the second pass would
    // be a pass every run of the bench paid for and learned nothing from. It is taken only where the first
    // pass was over the allowance, which is where a race and a real regression still have to be told apart.
    [Test]
    public void Of_BytesWithinTheScenariosOwnAllowance_AreReportedWithoutASecondPass()
    {
        object? kept = null;
        var clock = new FakeClock(default);
        var passes = 0;
        var ofOneArray = Allocation.Measure(warmUpRuns: 1, measuredRuns: 1, _ => kept = new byte[1_000]);
        var scenario = new BenchmarkScenario(
            "test:ticks",
            warmUpTicks: 0,
            measuredTicks: 100,
            Budget,
            _ =>
            {
                passes++;
                return tick =>
                {
                    if (tick == 50)
                    {
                        kept = new byte[1_000];
                    }
                };
            })
        {
            BytesAllowedPerTick = 1_024,
        };

        var measurement = ScenarioMeasurement.Of(scenario, clock);

        Assert.That(measurement.AllocatedBytes, Is.EqualTo(ofOneArray));
        Assert.That(passes, Is.EqualTo(1));
        Assert.That(kept, Is.Not.Null);
    }
}

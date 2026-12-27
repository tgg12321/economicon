// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What <c>econ bench --nightly</c> makes of a drawn scenario: the CPU frame from its start to its
/// submission, less the wait the GPU put in it, judged against this machine's own baseline for that metric,
/// with the GPU-inclusive frames reported beside it and judged by nothing. The policy a hosted runner on a
/// software driver is measured under (work/m4-frame-bench/goal.md, "Nightly CI runs every presentation scene
/// with a separate timing policy"). Measured on <see cref="TestBench"/>, so every number is the same on every
/// machine.
/// </summary>
[NonParallelizable]
public class BenchNightlyTimingTests
{
    private const int ScenarioFailed = 1;

    // The three spans one frame of the scenario below takes, in microseconds: the whole CPU frame, the part
    // of it the GPU made the frame wait, and the GPU-inclusive interval between completions. The CPU frame
    // less its wait is 200 us, which is inside TestBench's median budget, while the interval is far over its
    // maximum: a run judged on the interval fails and a nightly run does not.
    private const long CpuFrameMicroseconds = 500;
    private const long WaitedMicroseconds = 300;
    private const long GpuIntervalMicroseconds = 9_000;

    private const long JudgedNanoseconds = (CpuFrameMicroseconds - WaitedMicroseconds) * 1_000;

    [Test]
    public void BenchJson_ANightlyRunOfADrawnScenario_TimesTheCpuFrameLessTheWaitItsFramesInFlightPutInIt()
    {
        var run = NightlyRunOf(JudgedNanoseconds);

        using var report = JsonDocument.Parse(run.Output);
        var scenario = report.RootElement.GetProperty("scenarios")[0];
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Output + run.Error);
            Assert.That(scenario.GetProperty("medianNanoseconds").GetInt64(), Is.EqualTo(JudgedNanoseconds));
            Assert.That(
                scenario.GetProperty("percentile99Nanoseconds").GetInt64(), Is.EqualTo(JudgedNanoseconds));
            Assert.That(scenario.GetProperty("maximumNanoseconds").GetInt64(), Is.EqualTo(JudgedNanoseconds));
            Assert.That(
                scenario.GetProperty("judged").GetProperty("baselineIdentity").GetString(),
                Does.Contain(ScenarioMeasurement.TheCpuFrameLessItsWait));
        });
    }

    [Test]
    public void BenchJson_ANightlyRunOfADrawnScenario_ReportsTheGpuInclusiveFramesAndHowTheyWereMeasured()
    {
        var run = NightlyRunOf(JudgedNanoseconds);

        using var report = JsonDocument.Parse(run.Output);
        var frames = report.RootElement.GetProperty("scenarios")[0].GetProperty("gpuInclusiveFrames");
        Assert.Multiple(() =>
        {
            Assert.That(
                frames.GetProperty("medianNanoseconds").GetInt64(),
                Is.EqualTo(GpuIntervalMicroseconds * 1_000));
            Assert.That(
                frames.GetProperty("maximumNanoseconds").GetInt64(),
                Is.EqualTo(GpuIntervalMicroseconds * 1_000));
            Assert.That(
                frames.GetProperty("measuredBy").GetString(),
                Is.EqualTo(GpuInclusiveFrames.TheCompletionFences));
        });
    }

    [Test]
    public void Bench_ANightlyRunWhoseGpuInclusiveFramesAreFarOverTheBudget_PassesOnItsCpuFramesAllTheSame()
    {
        // The epic's rule for a hosted software driver: an inflated GPU time alone never fails the nightly
        // judgement. Every frame here takes 9 ms between completions, more than four times the scenario's
        // maximum budget, and the run passes because its CPU frames did not move.
        var run = NightlyRunOf(JudgedNanoseconds);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Output + run.Error);
            Assert.That(run.Output, Does.Not.Contain("over its budget"));
        });
    }

    [Test]
    public void Bench_ANightlyRunWhoseCpuFrameIsBeyondTheNightlyToleranceOfItsBaseline_PassesAndNotesTheDifference()
    {
        // The synthetic CPU regression: the same frames against a baseline the nightly tolerance cannot cover.
        var tooFast = JudgedNanoseconds / 4;

        var run = NightlyRunOf(tooFast);

        using var report = JsonDocument.Parse(run.Output);
        var notes = report.RootElement.GetProperty("scenarios")[0].GetProperty("notes");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Output + run.Error);
            Assert.That(notes[0].GetString(), Does.Contain($"the median of {JudgedNanoseconds} ns is"));
            Assert.That(notes[0].GetString(), Does.Contain("tolerance"));
        });
    }

    [Test]
    public void Bench_ANightlyRunWhoseCpuFrameIsJustInsideTheNightlyTolerance_Passes()
    {
        // The same difference a run on the owner's PC would fail: the nightly allowance is looser than the
        // owner's and the run has to pass under it, or the gate judges hosted noise as a regression.
        // One nanosecond over the share taken of a whole number, which is how the judge takes it: a median at
        // exactly the share passes and the nanosecond past it fails (ScenarioJudgement).
        var baseline = (JudgedNanoseconds * 100 / ScenarioJudgement.NightlyMedianPercentOfBaseline) + 1;

        var run = NightlyRunOf(baseline);

        Assert.That(run.ExitCode, Is.Zero, run.Output + run.Error);
    }

    [Test]
    public void Bench_ANightlyRunWhoseFramesAllocate_FailsOnTheZeroByteRule()
    {
        // The frame allocation the epic asks the nightly judgement to fail on: the times are untouched and
        // the run still fails, so a leak of a byte a frame cannot hide behind a looser time allowance.
        var run = NightlyRunOf(JudgedNanoseconds, allocatingFrames: true);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ScenarioFailed));
            Assert.That(run.Output, Does.Contain("where the budget is zero"));
        });
    }

    [Test]
    public void Bench_ANightlyRunAgainstABaselineOfTheGpuInclusiveMetric_SaysThatMetricIsNotComparable()
    {
        // A baseline this machine stored from an ordinary run measures the interval between completions, and
        // a nightly run measures the CPU frame: two clocks, two identities, and the stored one is never
        // written over (progress.md, T8).
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(
            TestBench.Machine,
            TheScenario,
            new ScenarioBaseline(JudgedNanoseconds, JudgedNanoseconds, JudgedNanoseconds),
            $"{TheShape}, {ScenarioMeasurement.FrameCompletionIntervals}");

        var run = TestBench.Run(
            ["bench", "test", "--nightly", "--baselines", path],
            clock => [ADrawnScenario(clock)]);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Output + run.Error);
            Assert.That(run.Output, Does.Contain("note, fails nothing: "));
            Assert.That(run.Output, Does.Contain(ScenarioMeasurement.FrameCompletionIntervals));
            Assert.That(run.Output, Does.Contain("not comparable with this run"));
        });
    }

    [Test]
    public void BenchJson_AnOrdinaryRunOfTheSameScenario_StillTimesTheIntervalsBetweenItsCompletions()
    {
        // Without --nightly nothing moves: the same scenario is timed on its completions and judged against
        // its own budget, which these frames break.
        var run = TestBench.Run(
            ["bench", "test", "--json", "--baselines", NoBaselines], clock => [ADrawnScenario(clock)]);

        using var report = JsonDocument.Parse(run.Output);
        var scenario = report.RootElement.GetProperty("scenarios")[0];
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ScenarioFailed));
            Assert.That(
                scenario.GetProperty("medianNanoseconds").GetInt64(),
                Is.EqualTo(GpuIntervalMicroseconds * 1_000));
            Assert.That(scenario.TryGetProperty("gpuInclusiveFrames", out var frames), Is.True);
            Assert.That(frames.ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    [Test]
    public void Bench_ANightlyRunOfASceneThatDeclaresNoShape_IsNotReadAgainstItsOrdinaryClocksBaseline()
    {
        // Every baseline committed before this goal was stored with no shape at all, under the clock the
        // scene is measured on when nothing asks otherwise. The nightly clock is the run's choice and not the
        // scene's, so a scene that declares no shape must still say which clock a nightly baseline was taken
        // on: otherwise this entry, which the nightly time would sail through, would be read as its own.
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(
            TestBench.Machine,
            TheScenario,
            new ScenarioBaseline(JudgedNanoseconds, JudgedNanoseconds, JudgedNanoseconds),
            measuredUnder: null);

        var run = TestBench.Run(
            ["bench", "test", "--json", "--nightly", "--baselines", path],
            clock => [ADrawnScenario(clock, shape: null)]);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Output + run.Error);
            Assert.That(run.Output, Does.Contain("not comparable with this run"));
            Assert.That(run.Output, Does.Contain(ScenarioMeasurement.TheCpuFrameLessItsWait));
        });
    }

    // A path nothing is at, so no stored baseline of this machine takes any part in a run.
    private static readonly string NoBaselines =
        Path.Combine(Path.GetTempPath(), "economicon-nightly-timing-tests", "no-baselines.jsonl");

    private const string TheScenario = "test:frames";

    // What the scenario below says it drew under, which its baseline is stored under beside the clock.
    private const string TheShape = "test backend, 8x8, 2 frames in flight";

    // One nightly run of the drawn scenario against a baseline file holding `baseline` for every one of its
    // three times, under the shape and the clock a nightly pass measures it under.
    private static (int ExitCode, string Output, string Error) NightlyRunOf(
        long baseline, bool allocatingFrames = false)
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(
            TestBench.Machine,
            TheScenario,
            new ScenarioBaseline(baseline, baseline, baseline),
            $"{TheShape}, {ScenarioMeasurement.TheCpuFrameLessItsWait}");

        return TestBench.Run(
            ["bench", "test", "--json", "--nightly", "--baselines", path],
            clock => [ADrawnScenario(clock, allocatingFrames)]);
    }

    // A drawn scenario on the test rig, whose every frame takes the same three spans: the clock moves on by
    // the whole CPU frame while the frame draws, the evidence says how much of that the GPU made it wait, and
    // the GPU finishes each frame while the next one draws, nine milliseconds after the one before it.
    private static BenchmarkScenario ADrawnScenario(
        FakeClock clock, bool allocatingFrames = false, string? shape = TheShape) =>
        new(
            TheScenario,
            TestBench.WarmUpTicks,
            TestBench.MeasuredTicks,
            TestBench.Budget,
            _ =>
            {
                long submitted = 0;
                long completed = 0;
                var frames = new FramePass(
                    () =>
                    {
                        // Three microseconds less: the pass reads the clock before the frame and after it,
                        // and the frame zone it opens around the draw reads it twice more. Each reading moves
                        // this clock on by one (FakeClock).
                        clock.Advance(CpuFrameMicroseconds - 3);
                        submitted++;
                        completed = submitted - 1;
                        if (allocatingFrames)
                        {
                            GC.KeepAlive(new object());
                        }
                    },
                    () => new FrameEvidence(
                        submitted,
                        submitted * 2,
                        default,
                        default,
                        3,
                        7,
                        11)
                    {
                        WaitedForAFrameInFlight = TimeSpan.FromMicroseconds(WaitedMicroseconds),
                    },
                    () => completed,
                    _ => TimeSpan.FromMicroseconds(GpuIntervalMicroseconds),
                    () => completed = submitted,
                    clock);
                return frames.Tick;
            })
        {
            MeasuredUnder = shape is null ? null : () => shape,
            TickThreadMustAllocateNothing = true,
        };
}

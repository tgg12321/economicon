// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What <c>econ bench</c> reports of a drawn scenario's over-budget frames: the frame's own CPU zones, beside
/// the hitch the scenario is judged on. Measured on <see cref="TestBench"/>, so every number is the same on
/// every machine.
/// </summary>
[NonParallelizable]
public class BenchFrameHitchReportTests
{
    private const int ScenarioFailed = 1;

    [Test]
    public void BenchJson_AFrameOverTheScenariosMaximum_CarriesThatFramesOwnCpuZones()
    {
        var run = TestBench.Run(
            ["bench", "test", "--json", "--baselines", NoBaselines], clock => [AFrameScenario(clock)]);

        Assert.That(run.ExitCode, Is.EqualTo(ScenarioFailed));
        using var report = JsonDocument.Parse(run.Output);
        var scenario = report.RootElement.GetProperty("scenarios")[0];
        Assert.That(scenario.GetProperty("hitches").GetInt32(), Is.EqualTo(1));

        var hitches = scenario.GetProperty("frameHitches");
        Assert.That(hitches.GetProperty("thresholdNanoseconds").GetInt64(), Is.EqualTo(2_000_000));
        Assert.That(hitches.GetProperty("overTheThreshold").GetInt32(), Is.EqualTo(1));
        Assert.That(hitches.GetProperty("captured").GetInt32(), Is.EqualTo(1));
        Assert.That(hitches.GetProperty("omittedCaptures").GetInt32(), Is.Zero);
        Assert.That(hitches.GetProperty("omittedZones").GetInt32(), Is.Zero);

        var frame = hitches.GetProperty("frames")[0];
        Assert.That(frame.GetProperty("submittedFrame").GetInt64(), Is.EqualTo(TheSlowFrame));
        Assert.That(frame.GetProperty("shownTick").GetInt64(), Is.EqualTo(TheSlowFrame * 2));
        Assert.That(frame.GetProperty("frameTimeNanoseconds").GetInt64(), Is.EqualTo(3_000_000));
        Assert.That(frame.GetProperty("spritesDrawn").GetInt32(), Is.EqualTo(7));
        var zones = frame.GetProperty("cpuZones");
        Assert.That(zones.GetArrayLength(), Is.EqualTo(2));
        Assert.That(zones[0].GetProperty("name").GetString(), Is.EqualTo("frame"));
        Assert.That(zones[0].GetProperty("depth").GetInt32(), Is.Zero);
        Assert.That(zones[1].GetProperty("name").GetString(), Is.EqualTo("view"));
        Assert.That(zones[1].GetProperty("depth").GetInt32(), Is.EqualTo(1));
    }

    [Test]
    public void Bench_AFrameOverTheScenariosMaximum_SaysSoInOneLineOfTheTextReport()
    {
        var run = TestBench.Run(["bench", "test", "--baselines", NoBaselines], clock => [AFrameScenario(clock)]);

        Assert.That(run.Output, Does.Contain(
            "frame hitches 1 over 2000000 ns, 1 captured with 2 zones, 0 captures and 0 zones omitted"));
    }

    [Test]
    public void Bench_AThresholdOfItsOwn_CapturesEveryFrameWithoutChangingTheHitchesItReports()
    {
        // The demonstration a machine with no hitch of its own can still run: the capture keeps frames the
        // scenario is well within its budget for, and the hitch count stays the scenario's own, so the
        // scenario still passes.
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(TestBench.Machine, "test:frames", new ScenarioBaseline(100_000, 100_000, 100_000));

        var run = TestBench.Run(
            ["bench", "test", "--json", "--hitch-over", "10", "--baselines", path],
            clock => [AFrameScenario(clock, slowFrame: 0)]);

        Assert.That(run.ExitCode, Is.Zero);
        using var report = JsonDocument.Parse(run.Output);
        var scenario = report.RootElement.GetProperty("scenarios")[0];
        Assert.That(scenario.GetProperty("hitches").GetInt32(), Is.Zero);
        var hitches = scenario.GetProperty("frameHitches");
        Assert.That(hitches.GetProperty("thresholdNanoseconds").GetInt64(), Is.EqualTo(10_000));
        Assert.That(hitches.GetProperty("overTheThreshold").GetInt32(), Is.EqualTo(TestBench.MeasuredTicks));
        Assert.That(hitches.GetProperty("captured").GetInt32(), Is.EqualTo(FrameHitches.HitchesHeld));
        Assert.That(
            hitches.GetProperty("omittedCaptures").GetInt32(),
            Is.EqualTo(TestBench.MeasuredTicks - FrameHitches.HitchesHeld));
    }

    [Test]
    public void BenchJson_AScenarioThatDrawsNothing_CarriesNoFrameHitchesAtAll()
    {
        var run = TestBench.Run(
            ["bench", "test", "--json", "--baselines", NoBaselines],
            clock => [TestBench.FiftyMicrosecondTicks(clock, "test:one")]);

        using var report = JsonDocument.Parse(run.Output);
        var scenario = report.RootElement.GetProperty("scenarios")[0];
        Assert.That(scenario.TryGetProperty("frameHitches", out var hitches), Is.True);
        Assert.That(hitches.ValueKind, Is.EqualTo(JsonValueKind.Null));
    }

    [Test]
    public void Bench_AThresholdThatIsNotAWholeNumberOfMicroseconds_IsAUsageError()
    {
        var run = TestBench.Run(
            ["bench", "test", "--hitch-over", "soon"], clock => [AFrameScenario(clock)]);

        Assert.That(run.ExitCode, Is.EqualTo(2));
        Assert.That(run.Error, Does.Contain("--hitch-over"));
    }

    // A path nothing is at, so no stored baseline of this machine takes any part in these runs.
    private static readonly string NoBaselines =
        Path.Combine(Path.GetTempPath(), "economicon-frame-hitch-tests", "no-baselines.jsonl");

    private const long TheSlowFrame = 50;

    // A drawn scenario on the test rig: a GPU that finishes each frame while the next draws, one frame that
    // takes three milliseconds where the rest take a hundred microseconds, and one zone inside every frame.
    private static BenchmarkScenario AFrameScenario(FakeClock clock, long slowFrame = TheSlowFrame) =>
        new(
            "test:frames",
            TestBench.WarmUpTicks,
            TestBench.MeasuredTicks,
            TestBench.Budget,
            _ =>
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
                    () => new FrameEvidence(submitted, submitted * 2, default, default, 3, 7, 11),
                    () => completed,
                    frame => frame == slowFrame
                        ? TimeSpan.FromMicroseconds(3_000)
                        : TimeSpan.FromMicroseconds(100),
                    () => completed = submitted,
                    clock);
                return frames.Tick;
            })
        { MayAllocate = true };
}

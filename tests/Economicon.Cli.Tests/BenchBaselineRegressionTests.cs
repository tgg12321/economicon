// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The presentation regression rule, driven through <c>econ bench</c> itself: for a row that declares its
/// stored baseline judges it, a median over the baseline by a tenth or a 99th percentile over by a quarter
/// fails the row, in the JSON report and in the exit code, while every other suite's rows keep the stored
/// baseline as information (work/m4-frame-bench/goal.md, *Owner-PC baselines*). Scenarios of this rig run on
/// a fake clock and draw nothing, so nothing here opens a window or needs a GPU.
/// </summary>
public class BenchBaselineRegressionTests
{
    private const int Ok = 0;
    private const int ScenarioFailed = 1;
    private const int UsageError = 2;
    private const string FileName = "baselines.jsonl";
    private const string AcceptanceRow = $"{PresentationAcceptance.Name}:frame-load";

    // 100 ticks of 50 µs, so every time of the pass is 50,000 ns (TestBench.FiftyMicrosecondTicks). Against a
    // baseline of 45,454 ns the median is +10.0 %, a nanosecond inside the tenth; against 45,453 it is past
    // it. The 99th percentile's quarter sits at 40,000 ns the same way.
    private static readonly ScenarioBaseline AtTheMedianLimit = new(45_455, 40_000, 50_000);
    private static readonly ScenarioBaseline OverTheMedianLimit = new(45_454, 40_000, 50_000);
    private static readonly ScenarioBaseline OverThePercentile99Limit = new(45_455, 39_999, 50_000);

    [TestCase(45_455, 40_000, Ok, TestName = "{m}(exactly at both limits, which passes)")]
    [TestCase(45_454, 40_000, ScenarioFailed, TestName = "{m}(a nanosecond past the median's tenth)")]
    [TestCase(45_455, 39_999, ScenarioFailed, TestName = "{m}(a nanosecond past the 99th percentile's quarter)")]
    public void Bench_AJudgedRowAgainstItsStoredBaseline_ExitsByTheRegressionRule(
        long baselineMedian, long baselinePercentile99, int expected)
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(
            TestBench.Machine, AcceptanceRow, new ScenarioBaseline(baselineMedian, baselinePercentile99, 50_000));

        var (exitCode, output, error) = TestBench.Run(
            ["bench", PresentationAcceptance.Name, "--baselines", path],
            clock => [JudgedRow(clock)]);

        Assert.That(exitCode, Is.EqualTo(expected), $"{output}{error}");
    }

    /// <summary>
    /// The rule as the acceptance suite applies it to a scene handed to it: one that says its times are too
    /// small for it passes over its baseline, with the difference still reported, and still fails over its own
    /// time budget; any other scene fails on the difference (work/m4-frame-bench/questions.md, Q17).
    /// </summary>
    [TestCase(true, 200, Ok, TestName = "{m}(too light, over its baseline, passes)")]
    [TestCase(true, 49, ScenarioFailed, TestName = "{m}(too light, over its time budget, fails)")]
    [TestCase(false, 200, ScenarioFailed, TestName = "{m}(any other, over its baseline, fails)")]
    public void BenchJson_AnAcceptanceRowOverItsBaseline_FailsUnlessItsSceneIsTooLight(
        bool tooLight, int medianBudgetMicroseconds, int expected)
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        PresentationAcceptance? acceptance = null;

        var (exitCode, output, error) = TestBench.Run(
            ["bench", PresentationAcceptance.Name, "--baselines", path, "--json"],
            clock =>
            {
                acceptance = new PresentationAcceptance(
                    drawnScenesFromTheCaller: [ACallersScene(clock, tooLight, medianBudgetMicroseconds)]);
                var row = acceptance.Scenarios()[^1];
                BaselineFile.ReadFrom(path).Record(
                    TestBench.Machine, row.Name, OverTheMedianLimit, $"{row.MeasuredUnder!()}, {Metric}");
                return [row];
            });
        acceptance!.Dispose();

        using var report = JsonDocument.Parse(output);
        var measured = report.RootElement.GetProperty("scenarios")[0];
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(expected), $"{output}{error}");
            Assert.That(
                measured.GetProperty("failures").GetArrayLength(), Is.EqualTo(expected == Ok ? 0 : 1));
            Assert.That(
                measured.GetProperty("againstTheBaseline")[0].GetString(),
                Does.Contain("the median of 50000 ns").And.Contains("tolerance"));
            Assert.That(
                measured.GetProperty("judged").GetProperty("aBaselineDifferenceFailsTheRun").GetBoolean(),
                Is.EqualTo(!tooLight));
        });
    }

    // The failure is the row's own, so a reader of the JSON report and a nightly job that reads the exit code
    // see the same verdict, and the difference is still reported as information beside it.
    [Test]
    public void BenchJson_AJudgedRowOverItsBaselineMedian_FailsTheRowAndSaysTheDifference()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(TestBench.Machine, AcceptanceRow, OverTheMedianLimit);

        var (exitCode, output, error) = TestBench.Run(
            ["bench", PresentationAcceptance.Name, "--baselines", path, "--json"],
            clock => [JudgedRow(clock)]);

        using var report = JsonDocument.Parse(output);
        var row = report.RootElement.GetProperty("scenarios")[0];
        var failures = row.GetProperty("failures");
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed), error);
            Assert.That(report.RootElement.GetProperty("failed").GetInt32(), Is.EqualTo(1));
            Assert.That(row.GetProperty("passes").GetBoolean(), Is.False);
            Assert.That(failures.GetArrayLength(), Is.EqualTo(1));
            Assert.That(failures[0].GetString(), Does.Contain("the median of 50000 ns").And.Contains("tolerance"));
            Assert.That(
                row.GetProperty("againstTheBaseline")[0].GetString(), Is.EqualTo(failures[0].GetString()));
            Assert.That(
                row.GetProperty("judged").GetProperty("aBaselineDifferenceFailsTheRun").GetBoolean(), Is.True);
        });
    }

    // The same difference on a headless row of the engine's own suite is information and nothing else: the
    // run passes and the report still prints it, which is what every suite but the acceptance does
    // (goal.md, "do not change unrelated headless or --against semantics").
    [Test]
    public void BenchJson_AHeadlessRowOverItsBaselineMedian_PassesAndStillReportsTheDifference()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(TestBench.Machine, "engine:diag-load", OverTheMedianLimit);

        var (exitCode, output, error) = TestBench.Run(
            ["bench", "engine", "--baselines", path, "--json"],
            clock => [TestBench.FiftyMicrosecondTicks(clock, "engine:diag-load")]);

        using var report = JsonDocument.Parse(output);
        var row = report.RootElement.GetProperty("scenarios")[0];
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok), error);
            Assert.That(row.GetProperty("passes").GetBoolean(), Is.True);
            Assert.That(row.GetProperty("failures").GetArrayLength(), Is.Zero);
            Assert.That(
                row.GetProperty("againstTheBaseline")[0].GetString(),
                Does.Contain("the median of 50000 ns").And.Contains("tolerance"));
            Assert.That(
                row.GetProperty("judged").GetProperty("aBaselineDifferenceFailsTheRun").GetBoolean(), Is.False);
        });
    }

    // The absolute budget and the zero-byte rule still fail a judged row on their own: a row whose times sit
    // inside a slow baseline is not thereby within the epic's frame (goal.md, "absolute scene budgets and
    // zero allocation still fail independently").
    [Test]
    public void Bench_AJudgedRowWithinItsBaselineButAllocating_ExitsOneNamingTheBytes()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(TestBench.Machine, AcceptanceRow, AtTheMedianLimit);

        var (exitCode, output, error) = TestBench.Run(
            ["bench", PresentationAcceptance.Name, "--baselines", path],
            clock =>
            [
                new BenchmarkScenario(
                    AcceptanceRow, TestBench.WarmUpTicks, TestBench.MeasuredTicks, TestBench.Budget,
                    _ => _ =>
                    {
                        clock.Advance(49);
                        GC.KeepAlive(new byte[32]);
                    })
                {
                    JudgedAgainstItsBaseline = true,
                },
            ]);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed), error);
            Assert.That(output, Does.Contain("bytes").And.Not.Contains("tolerance"));
        });
    }

    // A run that failed is never the one that becomes a baseline, and the report says why rather than
    // leaving a reader to guess: the stored entries are untouched (goal.md, "a baseline is never
    // automatically refreshed after failure").
    [Test]
    public void BenchRecord_AJudgedRowOverItsBaseline_StoresNothingAndSaysWhy()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(
            TestBench.Machine, AcceptanceRow, OverThePercentile99Limit, $"{DrawnOnDirect3D12}, {Metric}");
        var asRecorded = File.ReadAllBytes(path);

        var (exitCode, output, error) = TestBench.Run(
            ["bench", PresentationAcceptance.Name, "--baselines", path, "--record"],
            clock => [JudgedRowDrawnOn(clock, "direct3d12")]);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed), error);
            Assert.That(output, Does.Contain("99th percentile of 50000 ns").And.Contains("tolerance"));
            Assert.That(
                output,
                Does.Contain("not recorded")
                    .And.Contains("never written over")
                    .And.Contains("evidence of this run"));
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(asRecorded));
            Assert.That(File.Exists(BaselineRecording.FilePathBeside(path)), Is.False);
        });
    }

    // A row measured under a shape this machine has no baseline for is told so, naming both shapes, and the
    // entry the file does hold is left where it is: unlike work never shares one identity
    // (goal.md, "it cannot overwrite history under an unchanged identity").
    [Test]
    public void Bench_ARowWhoseBaselineIsStoredUnderAnotherShape_ExitsOneSayingItIsNotComparable()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(
            TestBench.Machine, AcceptanceRow, AtTheMedianLimit,
            $"vulkan, 2560x1440, 2 frames in flight, {Metric}");

        var (exitCode, output, error) = TestBench.Run(
            ["bench", PresentationAcceptance.Name, "--baselines", path],
            clock => [JudgedRowDrawnOn(clock, "direct3d12")]);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed), error);
            Assert.That(
                output,
                Does.Contain("vulkan, 2560x1440, 2 frames in flight")
                    .And.Contains("direct3d12, 2560x1440, 2 frames in flight")
                    .And.Contains("not comparable")
                    .And.Contains("never written over"));
        });
    }

    // Against another build, nothing of this machine's stored baselines takes part, for a judged row as for
    // any other: the mode reads no baseline file at all and says so rather than quietly ignoring the option
    // (goal.md, "do not change unrelated headless or --against semantics").
    [Test]
    public void Bench_AJudgedRowAgainstACommit_RefusesTheBaselineFileAndMeasuresNothing()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(TestBench.Machine, AcceptanceRow, OverTheMedianLimit);

        var (exitCode, output, error) = TestBench.Run(
            ["bench", PresentationAcceptance.Name, "--against", "HEAD~1", "--baselines", path],
            clock => [JudgedRow(clock)]);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(
                error,
                Does.Contain("reads no stored baseline")
                    .And.Contains("'--baselines' says nothing in this mode")
                    .And.Contains("Nothing was measured"));
            Assert.That(output, Is.Empty);
        });
    }

    // The clock a scenario of this rig is timed on, which the pass adds to whatever shape the row declares
    // (ScenarioMeasurement.TimingMetric): nothing here is a frame pass, so every row is timed on the host
    // clock.
    private const string Metric = ScenarioMeasurement.TheHostClock;

    /// <summary>What <see cref="JudgedRowDrawnOn"/> says it drew under, before the pass adds the clock.</summary>
    private const string DrawnOnDirect3D12 = "direct3d12, 2560x1440, 2 frames in flight";

    // The acceptance's own rows, as a row the suite builds declares itself: measured on a fake clock and held
    // to this machine's stored baseline.
    private static BenchmarkScenario JudgedRow(FakeClock clock) =>
        new(AcceptanceRow, TestBench.WarmUpTicks, TestBench.MeasuredTicks, TestBench.Budget,
            _ => _ => clock.Advance(49))
        {
            JudgedAgainstItsBaseline = true,
        };

    // Named as the scene that plays its own heaviest world, so the acceptance builds none beside it: a
    // full-size world is seconds of work and nothing this rule reads.
    private static BenchmarkScenario ACallersScene(FakeClock clock, bool tooLight, int medianBudgetMicroseconds) =>
        new(PresentationSuite.HeaviestWorldName, TestBench.WarmUpTicks, TestBench.MeasuredTicks,
            TestBench.Budget with { Median = TimeSpan.FromMicroseconds(medianBudgetMicroseconds) },
            _ => _ => clock.Advance(49))
        {
            TimesTooSmallToJudgeAgainstABaseline = tooLight,
        };

    // The same row saying what it drew under, as every drawn scene of this goal does.
    private static BenchmarkScenario JudgedRowDrawnOn(FakeClock clock, string backend) =>
        new(AcceptanceRow, TestBench.WarmUpTicks, TestBench.MeasuredTicks, TestBench.Budget,
            _ => _ => clock.Advance(49))
        {
            JudgedAgainstItsBaseline = true,
            MeasuredUnder = () => $"{backend}, 2560x1440, 2 frames in flight",
        };
}

// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What <c>econ bench</c> makes of a drawn scene that declares its frames judged on the engine's own CPU
/// frame (<see cref="BenchmarkScenario.TimedOnTheCpuFrameLessItsWaits"/>): the frame from its start to its
/// submission with the GPU's and the display's waits taken out, its own budgets still judged against it, the
/// intervals between its completions reported beside it as the pace the window kept, and a baseline stored
/// under that clock. A scene presenting into a visible window declares it because those intervals are the
/// screen's refresh rate (work/moment-report-frame/goal.md, <c>Done when</c>, the window's pace apart from the
/// engine's own time). Measured on <see cref="DrawnScenarioOnTheTestBench"/>, so every number is the same on
/// every machine.
/// </summary>
[NonParallelizable]
public class BenchDeclaredClockTests
{
    private const int ScenarioFailed = 1;

    // What the display held each frame back by, in microseconds, and what the frame then cost the engine: the
    // scene's 500 us frame waited 300 for the GPU and 150 for the display, leaving 50 us of its own work.
    private const long WaitedForTheDisplayMicroseconds = 150;

    private const long JudgedNanoseconds =
        (DrawnScenarioOnTheTestBench.CpuFrameMicroseconds
            - DrawnScenarioOnTheTestBench.WaitedForTheGpuMicroseconds
            - WaitedForTheDisplayMicroseconds) * 1_000;

    [Test]
    public void BenchJson_ASceneThatDeclaresTheEnginesOwnFrame_IsTimedOnItWithNoRunAskingFor()
    {
        // No --nightly anywhere: the declaration is the scene's own. A run that honoured only the flag would
        // report the 9 ms interval between completions here, which in a visible window is the screen's
        // refresh and would read the same whatever the frame cost.
        var run = RunOfTheScene(itsOwnClock: true);

        using var report = JsonDocument.Parse(run.Output);
        var scenario = report.RootElement.GetProperty("scenarios")[0];
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Output + run.Error);
            Assert.That(scenario.GetProperty("medianNanoseconds").GetInt64(), Is.EqualTo(JudgedNanoseconds));
            Assert.That(
                scenario.GetProperty("percentile99Nanoseconds").GetInt64(), Is.EqualTo(JudgedNanoseconds));
            Assert.That(scenario.GetProperty("maximumNanoseconds").GetInt64(), Is.EqualTo(JudgedNanoseconds));
        });
    }

    [Test]
    public void BenchJson_ASceneThatDeclaresTheEnginesOwnFrame_ReportsTheWindowsPaceBesideTheJudgedTimes()
    {
        // The pace the window kept: the intervals between the frames' completions, which is what the scene
        // would have been judged on before. Reported and judged by nothing, so the screen's refresh is
        // visible to a reader without being read as the engine's work.
        var run = RunOfTheScene(itsOwnClock: true);

        using var report = JsonDocument.Parse(run.Output);
        var frames = report.RootElement.GetProperty("scenarios")[0].GetProperty("gpuInclusiveFrames");
        Assert.Multiple(() =>
        {
            Assert.That(
                frames.GetProperty("medianNanoseconds").GetInt64(),
                Is.EqualTo(DrawnScenarioOnTheTestBench.GpuIntervalMicroseconds * 1_000));
            Assert.That(
                frames.GetProperty("maximumNanoseconds").GetInt64(),
                Is.EqualTo(DrawnScenarioOnTheTestBench.GpuIntervalMicroseconds * 1_000));
            Assert.That(
                frames.GetProperty("measuredBy").GetString(),
                Is.EqualTo(GpuInclusiveFrames.TheCompletionFences));
        });
    }

    [Test]
    public void Bench_ASceneThatDeclaresTheEnginesOwnFrame_PrintsTheWindowsPaceInItsTextReportToo()
    {
        // The owner reads the text report, not the JSON: the pace has to be a line of it as well.
        var run = RunOfTheScene(itsOwnClock: true, json: false);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Output + run.Error);
            Assert.That(run.Output, Does.Contain(GpuInclusiveFrames.TheCompletionFences));
            Assert.That(run.Output, Does.Contain("judged by nothing"));
        });
    }

    [Test]
    public void BenchJson_ASceneThatDeclaresTheEnginesOwnFrame_StoresItsBaselineUnderThatClock()
    {
        // Two clocks are two identities: without the clock in the shape, a run in a visible window would be
        // read against, and could be recorded over, the baseline of the same scene measured hidden.
        var run = RunOfTheScene(itsOwnClock: true);

        using var report = JsonDocument.Parse(run.Output);
        var judged = report.RootElement.GetProperty("scenarios")[0].GetProperty("judged");
        Assert.That(
            judged.GetProperty("baselineIdentity").GetString(),
            Does.Contain(ScenarioMeasurement.TheCpuFrameLessItsWaits));
    }

    [Test]
    public void BenchJson_ASceneThatDeclaresTheEnginesOwnFrame_IsStillHeldToItsOwnTimeBudgets()
    {
        // The one thing --nightly switches off and a declared clock must not: the scene is measured on the
        // engine's own frame and still fails when that frame is over its budget. With neither wait inside it,
        // every frame here is 500 us of engine work against a 200 us median and a 400 us 99th.
        var run = RunOfTheScene(itsOwnClock: true, waitedForTheDisplay: 0, waitedForTheGpu: 0);

        using var report = JsonDocument.Parse(run.Output);
        var scenario = report.RootElement.GetProperty("scenarios")[0];
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ScenarioFailed));
            Assert.That(scenario.GetProperty("judged").GetProperty("timeBudgetsJudged").GetBoolean(), Is.True);
            Assert.That(run.Output, Does.Contain("over its budget"));
        });
    }

    [Test]
    public void BenchJson_TheSameSceneDeclaringNothing_IsStillTimedOnTheIntervalsBetweenItsCompletions()
    {
        // The hidden run, judged exactly as before: the same frames and the same waits, timed on the
        // intervals, with no pace reported beside them because those intervals are the judged times.
        var run = RunOfTheScene(itsOwnClock: false);

        using var report = JsonDocument.Parse(run.Output);
        var scenario = report.RootElement.GetProperty("scenarios")[0];
        Assert.Multiple(() =>
        {
            Assert.That(
                scenario.GetProperty("medianNanoseconds").GetInt64(),
                Is.EqualTo(DrawnScenarioOnTheTestBench.GpuIntervalMicroseconds * 1_000));
            Assert.That(
                scenario.GetProperty("judged").GetProperty("baselineIdentity").GetString(),
                Does.Contain(ScenarioMeasurement.FrameCompletionIntervals));
            Assert.That(scenario.GetProperty("gpuInclusiveFrames").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    // One ordinary run of the scene - no --nightly - against a baseline file holding the engine-only times of
    // the frames it draws, under the shape and the clock those frames are measured on. A baseline has to be
    // there: a drawn scene with none fails the run saying so, whatever its times were.
    private static (int ExitCode, string Output, string Error) RunOfTheScene(
        bool itsOwnClock, long waitedForTheDisplay = WaitedForTheDisplayMicroseconds,
        long waitedForTheGpu = DrawnScenarioOnTheTestBench.WaitedForTheGpuMicroseconds, bool json = true)
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");
        var baselines = BaselineFile.ReadFrom(path);
        var stored = itsOwnClock ? JudgedNanoseconds : DrawnScenarioOnTheTestBench.GpuIntervalMicroseconds * 1_000;
        var clockOfTheShape = itsOwnClock
            ? ScenarioMeasurement.TheCpuFrameLessItsWaits
            : ScenarioMeasurement.FrameCompletionIntervals;
        baselines.Record(
            TestBench.Machine,
            DrawnScenarioOnTheTestBench.TheScenario,
            new ScenarioBaseline(stored, stored, stored),
            $"{DrawnScenarioOnTheTestBench.TheShape}, {clockOfTheShape}");

        string[] arguments = json
            ? ["bench", "test", "--json", "--baselines", path]
            : ["bench", "test", "--baselines", path];

        return TestBench.Run(
            arguments,
            clock =>
            [
                DrawnScenarioOnTheTestBench.Of(
                    clock,
                    waitedForTheWindow: waitedForTheDisplay,
                    waitedForTheGpu: waitedForTheGpu,
                    itsOwnClock: itsOwnClock),
            ]);
    }
}

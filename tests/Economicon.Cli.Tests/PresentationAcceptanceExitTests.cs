// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What makes an acceptance run exit nonzero: a failed workload, a missing required scene, incomplete
/// timing, a resource failure or a frame that allocated a byte
/// (work/m4-frame-bench/goal.md, "One documented presentation acceptance run covers the drawn workloads").
/// Each is driven through the verb itself, so what is checked is the exit code a nightly job or a session
/// reads and the reason it is given.
/// </summary>
// Scenarios of this rig run on a fake clock and draw nothing, so nothing here opens a window or needs a GPU.
public class PresentationAcceptanceExitTests
{
    private const int ScenarioFailed = 1;
    private const int EngineError = 3;
    private const string FileName = "baselines.jsonl";

    /// <summary>
    /// The four troubles a scene states about its own pass, each in the words the real scenes state them in:
    /// a workload that did not run whole, a measured window whose timing is short of its frames, a resource
    /// the scene draws with that failed, and the world beside it that stopped turning. Every one of them
    /// fails the row and the run (<see cref="BenchmarkScenario.Faults"/>).
    /// </summary>
    [TestCase("4 of 10240 measured frames drew less than the whole scene", TestName = "a failed workload")]
    [TestCase("3 of 10240 measured frames waited for their own submission", TestName = "incomplete timing")]
    [TestCase("a resource of the sample's scene failed: 'no such texture'", TestName = "a resource failure")]
    [TestCase("the heaviest world beside the scene played no tick at all", TestName = "a stopped world beside")]
    public void Bench_TheAcceptanceWithASceneThatStatesATrouble_ExitsOneNamingTheSceneAndTheTrouble(
        string fault)
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);

        var (exitCode, output, error) = TestBench.Run(
            ["bench", PresentationAcceptance.Name, "--baselines", path],
            clock =>
            [
                new BenchmarkScenario(
                    $"{PresentationAcceptance.Name}:frame-load",
                    TestBench.WarmUpTicks,
                    TestBench.MeasuredTicks,
                    TestBench.Budget,
                    _ => _ => clock.Advance(49))
                {
                    Faults = () => [fault],
                },
            ]);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed), error);
            Assert.That(output, Does.Contain($"{PresentationAcceptance.Name}:frame-load").And.Contain(fault));
        });
    }

    // A frame that allocated a byte fails the row whatever its times were: the acceptance's own rule is
    // exactly zero managed bytes a frame after warm-up (goal.md, *Performance*).
    [Test]
    public void Bench_TheAcceptanceWithASceneWhoseFrameAllocated_ExitsOneNamingTheBytes()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);

        var (exitCode, output, error) = TestBench.Run(
            ["bench", PresentationAcceptance.Name, "--baselines", path],
            clock =>
            [
                new BenchmarkScenario(
                    $"{PresentationAcceptance.Name}:sprites-load",
                    TestBench.WarmUpTicks,
                    TestBench.MeasuredTicks,
                    TestBench.Budget,
                    _ => _ =>
                    {
                        clock.Advance(49);
                        GC.KeepAlive(new byte[32]);
                    }),
            ]);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed), error);
            Assert.That(output, Does.Contain($"{PresentationAcceptance.Name}:sprites-load"));
            Assert.That(output, Does.Contain("bytes"));
        });
    }

    // A scene that cannot be started at all is an engine error and not a failed measurement: nothing was
    // measured for it, and a nightly job must not read that as a slow frame.
    [Test]
    public void Bench_TheAcceptanceWithASceneThatCannotStart_ExitsThreeSayingNothingWasMeasuredForIt()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);

        var (exitCode, _, error) = TestBench.Run(
            ["bench", PresentationAcceptance.Name, "--baselines", path],
            static _ =>
            [
                new BenchmarkScenario(
                    $"{PresentationAcceptance.Name}:art-load",
                    TestBench.WarmUpTicks,
                    TestBench.MeasuredTicks,
                    TestBench.Budget,
                    static _ => throw new InvalidOperationException("the art could not be written")),
            ]);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(EngineError));
            Assert.That(
                error,
                Does.Contain($"{PresentationAcceptance.Name}:art-load")
                    .And.Contain("the art could not be written")
                    .And.Contain("Nothing was measured"));
        });
    }
}

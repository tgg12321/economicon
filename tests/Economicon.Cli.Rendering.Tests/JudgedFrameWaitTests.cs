// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The nightly judges every drawn scene on the CPU frame less the wait a frame in flight put inside it
/// (<see cref="FrameEvidence.CpuFrameLessItsWaits"/>), so each scene has to carry the renderer's wait onto the
/// evidence it builds and not only the renderer-driven rows. With one frame in flight the renderer blocks on
/// the frame before this one at the start of every frame, so a scene that carries the wait reports time
/// waited inside its measured frames and a scene that drops it reports none
/// (work/m4-frame-bench/goal.md, nightly CPU statistics).
/// </summary>
[NonParallelizable]
public class JudgedFrameWaitTests
{
    // Frames enough that the renderer has blocked on a frame in flight many times over, and few enough that
    // driving them by hand costs the test seconds rather than the minutes a measured pass of the combined
    // scene takes.
    private const int FramesDrivenByHand = 16;

    [Test]
    [Category("Slow")]
    [TestCase(PresentationSuite.FrameLoadName)]
    [TestCase(PresentationSuite.HeaviestWorldName)]
    [TestCase("presentation:host-40")]
    public void MeasuredFrames_WithOneFrameInFlight_CarryTheRenderersWaitOntoTheirEvidence(string name)
    {
        using var suite = new PresentationSuite { FramesInFlight = 1 };
        var scenario = suite.Scenarios().Single(one => string.Equals(one.Name, name, StringComparison.Ordinal));
        var run = scenario.Start(TimeProvider.System);

        // Measured the way the bench verb measures a frame pass, by the same seam: the pass behind the tick
        // delegate consumes one completion a frame and drains what is still in flight at the end
        // (ScenarioMeasurement.MeasureTheWindow), which is what puts the frames' evidence in the report below.
        MeasureFramesByHand(run);

        using var json = JsonDocument.Parse(scenario.LastTickJson!());
        var report = json.RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("measuredCompletions").GetInt32(), Is.EqualTo(FramesDrivenByHand));
            Assert.That(
                report.GetProperty("waitedForFramesInFlightMilliseconds").GetDouble(), Is.GreaterThan(0));
        });
    }

    private static void MeasureFramesByHand(Action<long> run)
    {
        var pass = (FramePass)run.Target!;
        var times = new long[FramesDrivenByHand];
        for (var frame = 0; frame < FramesDrivenByHand; frame++)
        {
            run(frame);
            pass.Collect(times, frame + 1, final: false);
        }

        pass.Collect(times, FramesDrivenByHand, final: true);
    }
}

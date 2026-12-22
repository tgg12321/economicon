// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>Run each host rate with exclusive access to SDL and the allocation counter.</summary>
[NonParallelizable]
public class HostLoadScenarioTests
{
    [Test]
    [Category("Slow")]
    public void HostGpu([Values(10, 20, 40, 0)] int rate)
    {
        using var suite = new PresentationSuite();
        var name = rate == 0 ? "presentation:host-paused" : FormattableString.Invariant($"presentation:host-{rate}");
        var scenario = suite.Scenarios().Single(one => string.Equals(one.Name, name, StringComparison.Ordinal));
        var run = scenario.Start(TimeProvider.System);
        var bytes = Testing.Allocation.Measure(scenario.WarmUpTicks, scenario.MeasuredTicks, i => run(i));
        Assert.That(bytes, Is.Zero);
        using var json = JsonDocument.Parse(scenario.LastTickJson!());
        var report = json.RootElement;
        Assert.That(report.GetProperty("backend").GetString(), Is.Not.Empty);
        Assert.That(report.GetProperty("device").GetString(), Is.Not.Empty);
        Assert.That(report.GetProperty("sdlVersion").GetString(), Is.Not.Empty);
        Assert.That(report.GetProperty("requestedRate").GetInt32(), Is.EqualTo(rate));
        Assert.That(report.GetProperty("appliedRate").GetInt32(), Is.EqualTo(rate));
        Assert.That(report.GetProperty("paused").GetBoolean(), Is.EqualTo(rate == 0));
        Assert.That(report.GetProperty("publicationWaits").GetInt64(), Is.Zero);
        Assert.That(report.GetProperty("responses").GetInt32(), Is.Positive);
        if (rate != 0)
        {
            Assert.That(report.GetProperty("slowTickMilliseconds").GetDouble(), Is.GreaterThanOrEqualTo(50));
        }

        var frame = report.GetProperty("frame");
        var id = frame.GetProperty("hostFrame").GetInt64();
        Assert.That(frame.GetProperty("publicationTicks").GetProperty("bench:host").GetInt64(), Is.GreaterThanOrEqualTo(0));
        Assert.That(frame.GetProperty("responseFrame").GetInt64(), Is.EqualTo(id));
        Assert.That(frame.GetProperty("pumpedFrame").GetInt64(), Is.EqualTo(id));
        // The pass no longer drains the queue per frame, so the last press is still in flight: its latency is
        // attributed on a later frame, against its own submission number (the pass throws if it is not), and
        // the measured presses are reported as responses with the slowest one's submission.
        Assert.That(frame.GetProperty("responseSubmission").ValueKind, Is.EqualTo(JsonValueKind.Null));
        var render = frame.GetProperty("render");
        Assert.That(render.GetProperty("completedFrame").GetInt64(),
            Is.LessThan(render.GetProperty("submittedFrame").GetInt64()));
        Assert.That(report.GetProperty("maximumLatencyFrame").GetInt64(), Is.Positive);
        Assert.That(report.GetProperty("maximumLatencyMilliseconds").GetDouble(), Is.Positive);
    }

    /// <summary>
    /// Where a host frame's time went, at each queue depth the rows are measured at: every frame the pass
    /// retired carries the stamp of its submit, of the frame thread's own poll of its fence, and of the
    /// watcher that observed the completion (work/m4-d3d12-frame-budget, T2).
    /// </summary>
    [Test]
    [Category("Slow")]
    public void HostGpu_WithAFenceTrace_StampsEveryFrameItRetiredAtEitherQueueDepth(
        [Values(1, 2)] int framesInFlight)
    {
        const int Frames = 64;
        using var suite = new PresentationSuite { FramesInFlight = framesInFlight, TraceFences = true };
        var scenario = suite.Scenarios().Single(
            one => string.Equals(one.Name, "presentation:host-40", StringComparison.Ordinal));
        var run = scenario.Start(TimeProvider.System);
        Drive(run, Frames);

        using var json = JsonDocument.Parse(scenario.LastTickJson!());
        var report = json.RootElement;
        var trace = report.GetProperty("fenceTrace");
        var stamped = trace.GetProperty("stamped").GetInt32();
        var rows = trace.GetProperty("frames").EnumerateArray().ToArray();
        var completed = report.GetProperty("frame").GetProperty("render").GetProperty("completedFrame").GetInt64();

        Assert.That(report.GetProperty("framesInFlight").GetInt32(), Is.EqualTo(framesInFlight));
        Assert.That(stamped, Is.GreaterThanOrEqualTo(Frames));
        Assert.That(rows, Has.Length.EqualTo(stamped));
        Assert.That(rows.Select(row => row.GetProperty("startMilliseconds").GetDouble()), Is.Ordered);
        Assert.That(rows.Select(row => row.GetProperty("submitMilliseconds").GetDouble()), Is.All.GreaterThanOrEqualTo(0));

        // Every frame the pass retired carries both the frame thread's own sighting of the completion and the
        // watcher's; only the frames still in flight when it stopped are left without them.
        var retired = rows.Where(row => row.GetProperty("frame").GetInt64() <= completed).ToArray();
        Assert.That(retired, Has.Length.GreaterThanOrEqualTo(stamped - framesInFlight));
        Assert.That(
            retired.Select(row => row.GetProperty("executeMilliseconds").ValueKind),
            Is.All.Not.EqualTo(JsonValueKind.Null));
        Assert.That(
            retired.Select(row => row.GetProperty("observeMilliseconds").ValueKind),
            Is.All.Not.EqualTo(JsonValueKind.Null));
    }

    // The pass is driven by hand rather than measured, because what is read here is the stamps of its frames
    // and not how long they took.
    private static void Drive(Action<long> run, int frames)
    {
        for (var frame = 0; frame < frames; frame++)
        {
            run(frame);
        }
    }
}

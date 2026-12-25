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
        // Measured the way the bench verb measures it, rather than by driving the tick here: the pass ends
        // with frames still in flight, and only that path drains them, which is what attributes the last
        // press and lets the pass judge its own counts below.
        var measurement = ScenarioMeasurement.Of(scenario, TimeProvider.System);
        Assert.That(measurement.AllocatedBytes, Is.Zero);
        using var json = JsonDocument.Parse(scenario.LastTickJson!());
        var report = json.RootElement;
        Assert.That(report.GetProperty("backend").GetString(), Is.Not.Empty);
        // A run that asked SDL for one driver must have got it, or a pass read as Vulkan's was Direct3D 12's
        // (work/m4-d3d12-frame-budget/goal.md, Vulkan keeps passing). Unset, SDL picks and the row reports it.
        if (Environment.GetEnvironmentVariable("SDL_GPU_DRIVER") is { Length: > 0 } asked)
        {
            Assert.That(report.GetProperty("backend").GetString(), Is.EqualTo(asked));
        }

        Assert.That(report.GetProperty("device").GetString(), Is.Not.Empty);
        Assert.That(report.GetProperty("sdlVersion").GetString(), Is.Not.Empty);
        Assert.That(report.GetProperty("requestedRate").GetInt32(), Is.EqualTo(rate));
        Assert.That(report.GetProperty("appliedRate").GetInt32(), Is.EqualTo(rate));
        Assert.That(report.GetProperty("paused").GetBoolean(), Is.EqualTo(rate == 0));
        Assert.That(report.GetProperty("publicationWaits").GetInt64(), Is.Zero);
        // Every measured press is answered and counted: none was discarded, averaged away or taken for a
        // warm-up one. The pass itself faults on any other count; what the times cost is judged by the bench
        // verb's own run and not here, where the machine is shared with whatever else runs the tests.
        Assert.That(report.GetProperty("presses").GetInt32(), Is.EqualTo(HostLoad.MeasuredPresses));
        Assert.That(report.GetProperty("responses").GetInt32(), Is.EqualTo(HostLoad.MeasuredPresses));
        if (rate != 0)
        {
            Assert.That(report.GetProperty("slowTickMilliseconds").GetDouble(), Is.GreaterThanOrEqualTo(50));
            // The measured frames themselves must span the held tick, not merely happen somewhere inside it:
            // a row whose window is shorter than 50 ms has measured frames that a long tick never overlapped,
            // and the pass faults on it. A faster driver shortens the window, so this is what breaks first.
            Assert.That(report.GetProperty("measuredMilliseconds").GetDouble(), Is.GreaterThanOrEqualTo(50));
        }

        var frame = report.GetProperty("frame");
        var id = frame.GetProperty("hostFrame").GetInt64();
        Assert.That(frame.GetProperty("publicationTicks").GetProperty("bench:host").GetInt64(), Is.GreaterThanOrEqualTo(0));
        Assert.That(frame.GetProperty("responseFrame").GetInt64(), Is.EqualTo(id));
        Assert.That(frame.GetProperty("pumpedFrame").GetInt64(), Is.EqualTo(id));
        // The pass no longer drains the queue per frame, so the last press was still in flight when its frame
        // ended: its latency is attributed against its own submission number on the drain that ends the pass
        // (the pass throws if it is attributed to any other), and that submission is the one reported here.
        var render = frame.GetProperty("render");
        var attributed = frame.GetProperty("responseSubmission").GetInt64();
        Assert.That(attributed, Is.Positive);
        Assert.That(attributed, Is.LessThanOrEqualTo(render.GetProperty("submittedFrame").GetInt64()));
        // The pass's own drain is the last thing it does, so by the time its report is read nothing is left
        // in flight. That it ran undrained while it was measuring is what the fence trace below shows.
        Assert.That(render.GetProperty("completedFrame").GetInt64(),
            Is.EqualTo(render.GetProperty("submittedFrame").GetInt64()));
        Assert.That(report.GetProperty("maximumLatencyFrame").GetInt64(), Is.Positive);
        Assert.That(report.GetProperty("maximumLatencyMilliseconds").GetDouble(), Is.Positive);

        // Every measured frame's completion was consumed, and the slowest of them is reported as that frame
        // was submitted: the tick it showed and what it drew, with its CPU frame beside the GPU-inclusive
        // interval rather than standing in for it (goal.md, *Done when*, timing and allocation accounting).
        Assert.That(report.GetProperty("measuredCompletions").GetInt32(), Is.EqualTo(HostLoad.Measured));
        var slowest = report.GetProperty("slowestCompletedFrame");
        var cpuFrame = slowest.GetProperty("cpuFrameTimeMilliseconds").GetDouble();
        var toSubmit = slowest.GetProperty("cpuTimeToSubmitMilliseconds").GetDouble();
        var interval = slowest.GetProperty("frameTimeMilliseconds").GetDouble();
        Assert.That(slowest.GetProperty("submittedFrame").GetInt64(), Is.Positive);
        Assert.That(slowest.GetProperty("shownTick").GetInt64(), Is.GreaterThanOrEqualTo(0));
        Assert.That(slowest.GetProperty("spritesDrawn").GetInt32(), Is.Positive);
        Assert.That(toSubmit, Is.Positive);
        // The whole CPU frame holds the pump, the input state and the published rows the view read as well as
        // the renderer's own span, so it is never the shorter of the two.
        Assert.That(cpuFrame, Is.GreaterThanOrEqualTo(toSubmit));
        Assert.That(interval, Is.Positive);
        TestContext.Out.WriteLine(FormattableString.Invariant(
            $"{name}: slowest completed frame {interval:F4} ms, CPU frame {cpuFrame:F4} ms, to submit {toSubmit:F4} ms"));

        // How late the engine's own sighting of each completion was, which a reader of the pass needs to tell
        // an observer's delay from the GPU's time (work/m4-d3d12-frame-budget/goal.md, Performance).
        var observation = render.GetProperty("fenceObservation");
        var observed = observation.GetProperty("frames").GetInt64();
        var mean = observation.GetProperty("meanDelayMilliseconds").GetDouble();
        var longest = observation.GetProperty("longestDelayMilliseconds").GetDouble();
        Assert.That(observed, Is.Positive);
        Assert.That(observation.GetProperty("delayMilliseconds").GetDouble(), Is.GreaterThanOrEqualTo(0));
        Assert.That(mean, Is.GreaterThanOrEqualTo(0));
        Assert.That(longest, Is.GreaterThanOrEqualTo(mean));
        TestContext.Out.WriteLine(FormattableString.Invariant(
            $"{name}: fence observation delay, mean {mean:F4} ms, longest {longest:F4} ms over {observed} frames"));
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
        // Driven by hand, so the pass never reached its final drain: the queue the row measures is still
        // full, which is the depth a game keeps and not a drained one.
        Assert.That(completed, Is.LessThan(
            report.GetProperty("frame").GetProperty("render").GetProperty("submittedFrame").GetInt64()));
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

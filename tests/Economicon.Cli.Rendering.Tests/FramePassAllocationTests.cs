// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using Economicon.Host;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// What a measured frame costs in managed bytes on the frame thread, over the path a benchmark really runs:
/// the pump and the input state it leaves, the view's draw, the submission, the renderer's counters and the
/// pass's own retention of each submission until its completion is observed.
/// </summary>
// The byte count is exact only where no other fixture runs beside this one (Allocation.Measure).
[NonParallelizable]
public class FramePassAllocationTests
{
    [Test]
    public void WarmedFramesAndTheirCompletionBookkeeping_AllocateNothingOnTheFrameThread()
    {
        var (bytes, completions) = BytesOfWarmedFrames(perFrame: null);

        Assert.That(bytes, Is.Zero);
        // The bookkeeping really ran: completions were consumed over the measured frames, not only the
        // warm-up ones.
        Assert.That(completions, Is.GreaterThan(WarmUpFrames));
    }

    [Test]
    public void AFrameThatAllocatesOneSmallObject_IsCaughtByTheSameMeasurement()
    {
        // The measurement above is only evidence if it fails on a frame that allocates, so here is one that
        // does: a single small object per frame, which is what a stray closure or boxed value comes to.
        object? kept = null;

        var (bytes, _) = BytesOfWarmedFrames(() => kept = new object());

        Assert.That(bytes, Is.GreaterThan(0));
        Assert.That(kept, Is.Not.Null);
    }

    private const int WarmUpFrames = 16;
    private const int MeasuredFrames = 64;
    private const int Side = 64;

    // The warmed frame path a benchmark measures, driven as ScenarioMeasurement drives it: a tick, then a
    // collect of whatever the GPU has finished. What <paramref name="perFrame"/> does is part of the frame,
    // so a controlled test can show the measurement catches a frame that allocates.
    private static (long Bytes, int Completions) BytesOfWarmedFrames(Action? perFrame)
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var settings = new RendererSettings(
            RendererSettings.DefaultFramesInFlight, 1, RendererSettings.DefaultUploadBytesPerFrame);
        using var host = new GameHost(log, settings, Side, Side);
        host.OpenView(new NamespacedId("test:frame-pass"), frame =>
        {
            perFrame?.Invoke();
            frame.Renderer.UseCamera(RenderPass.Overlays, OrthographicCamera.OverPixels(Side, Side));
            var press = frame.Input.WasKeyPressed(Key.Space);
            frame.Renderer.DrawRectangle(
                RenderPass.Overlays, Vector2.Zero, new Vector2(8), new Rgba(10, press ? (byte)255 : (byte)0, 20, 255));
            if (press)
            {
                frame.Respond();
            }
        });

        FrameReport? render = null;
        var times = new long[WarmUpFrames + MeasuredFrames];
        var pass = new FramePass(
            () => render = host.NextFrame(default),
            () => new FrameEvidence(
                render!.SubmittedFrame,
                host.Report.PublicationTick,
                render.CpuTimeToSubmit,
                CpuFrameTime: default,
                render.DrawCalls,
                render.SpritesDrawn,
                render.MeshInstancesDrawn),
            () => render!.CompletedFrame,
            host.CompletedFrameTime,
            host.WaitForFrame,
            TimeProvider.System);

        var bytes = Allocation.Measure(WarmUpFrames, MeasuredFrames, frame =>
        {
            host.Injection.ReleaseKey(Key.Space);
            host.Injection.PressKey(Key.Space);
            pass.Tick(frame);
            pass.Collect(times, times.Length, final: false);
        });

        return (bytes, pass.Completions);
    }
}

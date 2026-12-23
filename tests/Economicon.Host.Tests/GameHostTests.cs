// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Host.Tests;

[NonParallelizable]
public partial class GameHostTests
{
    [Test]
    public void InputReportTracksTheResponseAndNeverRepeatsHeldPresses()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var settings = new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame);
        using var host = new GameHost(log, settings, 8, 8);
        host.OpenView(new NamespacedId("test:input"), frame =>
        {
            if (frame.Input.Frame == 1)
            {
                host.Injection.PressMouseButton(MouseButton.Left, 1, 1);
            }

            if (frame.Input.WasKeyPressed(Key.Space) || frame.Input.WasMouseButtonPressed(MouseButton.Left))
            {
                frame.Respond();
            }
        });
        host.Injection.PressKey(Key.Space);
        for (var i = 1; i <= 3; i++)
        {
            var render = host.NextFrame(default);
            using var document = JsonDocument.Parse(host.Report.ToJson());
            var root = document.RootElement;
            Assert.That(root.GetProperty("hostFrame").GetInt64(), Is.EqualTo(i));
            Assert.That(root.GetProperty("publicationTick").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(root.GetProperty("render").GetProperty("submittedFrame").GetInt64(),
                Is.EqualTo(render.SubmittedFrame));
            Assert.That(root.GetProperty("render").GetProperty("completedFrame").GetInt64(),
                Is.EqualTo(render.CompletedFrame));
            Assert.That(root.TryGetProperty("responseLatencyMilliseconds", out var latency), Is.True);
            Assert.That(latency.ValueKind, Is.EqualTo(JsonValueKind.Null));
            host.WaitForFrame();
            using var completed = JsonDocument.Parse(host.Report.ToJson());
            var result = completed.RootElement.GetProperty("responseLatencyMilliseconds");
            Assert.That(render.CompletedFrame, Is.EqualTo(i));
            if (i < 3)
            {
                Assert.That(result.GetDouble(), Is.Positive);
            }
            else
            {
                Assert.That(result.ValueKind, Is.EqualTo(JsonValueKind.Null));
            }

            var expected = i < 3 ? (long?)i : null;
            var pumped = root.GetProperty("pumpedFrame");
            Assert.That(pumped.ValueKind == JsonValueKind.Null ? (long?)null : pumped.GetInt64(), Is.EqualTo(expected));
            Assert.That(root.GetProperty("responseFrame").GetRawText(), Is.EqualTo(pumped.GetRawText()));
            Assert.That(host.Report.PumpedFrame, Is.EqualTo(expected));
            Assert.That(host.Report.ResponseFrame, Is.EqualTo(expected));
        }

        var bytes = Allocation.Measure(10, 32, i =>
        {
            host.Injection.ReleaseKey(Key.Space);
            host.Injection.PressKey(Key.Space);
            host.NextFrame(default);
        });
        Assert.That(bytes, Is.Zero);
    }

    [Test]
    public void PipelinedFramesAttributeEachResponseToItsOwnSubmission()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var settings = new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame);
        using var host = new GameHost(log, settings, 8, 8);
        host.OpenView(new NamespacedId("test:pipelined"), frame =>
        {
            if (frame.Input.WasKeyPressed(Key.Space))
            {
                frame.Respond();
            }
        });
        host.Injection.PressKey(Key.Space);
        var press = host.NextFrame(default);
        // The render report is reused in place, so the press frame's numbers are read before the next frame.
        var submission = press.SubmittedFrame;
        Assert.That(host.Report.ResponseFrame, Is.EqualTo(host.Report.HostFrame));
        Assert.That(press.CompletedFrame, Is.LessThan(submission));
        Assert.That(host.Report.ResponseSubmission, Is.Null);
        Assert.That(host.Report.ResponseLatency, Is.Null);
        var publishing = AttributingFrame(host, submission);
        Assert.That(host.Report.ResponseSubmission, Is.EqualTo(submission));
        Assert.That(host.Report.ResponseLatency, Is.GreaterThan(TimeSpan.Zero));
        Assert.That(publishing, Is.GreaterThan(submission));
        using var document = JsonDocument.Parse(host.Report.ToJson());
        Assert.That(document.RootElement.GetProperty("responseSubmission").GetInt64(), Is.EqualTo(submission));
    }

    [Test]
    public void PipelinedResponsesAllocateNothingAtEveryQueueDepth(
        [Values(RendererSettings.FewestFramesInFlight, RendererSettings.DefaultFramesInFlight,
            RendererSettings.MostFramesInFlight)] int framesInFlight)
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var settings = new RendererSettings(framesInFlight, 1, RendererSettings.DefaultUploadBytesPerFrame);
        using var host = new GameHost(log, settings, 8, 8);
        var attributed = 0;
        host.OpenView(new NamespacedId("test:depth"), frame =>
        {
            if (frame.Input.WasKeyPressed(Key.Space))
            {
                frame.Respond();
            }
        });
        var bytes = Allocation.Measure(16, 64, _ =>
        {
            host.Injection.ReleaseKey(Key.Space);
            host.Injection.PressKey(Key.Space);
            host.NextFrame(default);
            if (host.Report.ResponseSubmission is not null)
            {
                attributed++;
            }
        });
        Assert.That(bytes, Is.Zero);
        Assert.That(attributed, Is.Positive);
    }

    // An ordinary frame never waits for its own submission, so the response it drew is published a few frames
    // later, on the frame that first sees that submission complete. Drive undrained frames until it appears.
    private static long AttributingFrame(GameHost host, long submission)
    {
        for (var frame = 0; frame < 64; frame++)
        {
            host.Injection.ReleaseKey(Key.Space);
            host.NextFrame(default);
            if (host.Report.ResponseSubmission == submission)
            {
                return host.Report.HostFrame;
            }
        }

        throw new InvalidOperationException("No host frame attributed the response.");
    }

    [Test]
    public void FirstDrawFailureStillReportsItsSubmission()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var settings = new RendererSettings(1, 1, RendererSettings.DefaultUploadBytesPerFrame);
        using var host = new GameHost(log, settings, 8, 8);
        var id = new NamespacedId("test:failure");
        host.OpenView(id, _ => throw new InvalidOperationException("draw failed"));
        host.Injection.PressKey(Key.Space);
        Assert.Throws<InvalidOperationException>(() => host.NextFrame(default));
        Assert.That(host.Report.PumpedFrame, Is.EqualTo(1));
        Assert.That(host.Report.ResponseFrame, Is.Null);
        using var document = JsonDocument.Parse(host.Report.ToJson());
        var render = document.RootElement.GetProperty("render");
        Assert.That(render.ValueKind, Is.EqualTo(JsonValueKind.Object));
        Assert.That(render.GetProperty("submittedFrame").GetInt64(), Is.EqualTo(1));
        host.CloseView(id);
        Assert.That(host.NextFrame(default).SubmittedFrame, Is.EqualTo(2));
    }

    /// <summary>
    /// A response to something no press carried - the pointer moving onto a widget, or the wheel turning -
    /// is still a response, and the report names the frame it was drawn in. The frame carries no press, so
    /// nothing is pumped in it and no latency is attributed to it.
    /// </summary>
    [Test]
    public void NextFrame_AViewRespondingToAFrameWithNoPress_ReportsTheFrameItRespondedIn()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var settings = new RendererSettings(1, 1, RendererSettings.DefaultUploadBytesPerFrame);
        using var host = new GameHost(log, settings, 8, 8);
        host.OpenView(new NamespacedId("test:hover"), frame => frame.Respond());

        host.Injection.MoveMouse(1, 1, 1, 0);
        host.NextFrame(default);

        using var document = JsonDocument.Parse(host.Report.ToJson());
        var root = document.RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(host.Report.ResponseFrame, Is.EqualTo(host.Report.HostFrame));
            Assert.That(host.Report.PumpedFrame, Is.Null, "no press arrived in the frame");
            Assert.That(root.GetProperty("responseFrame").GetInt64(), Is.EqualTo(host.Report.HostFrame));
            Assert.That(root.GetProperty("pumpedFrame").GetRawText(), Is.EqualTo("null"));
        });

        host.WaitForFrame();
        Assert.That(host.Report.ResponseLatency, Is.Null, "latency is a press reaching the screen");
    }

    [Test]
    public void ViewsSeeOnePumpAndRecoverAfterFailure()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var settings = new RendererSettings(1, 1, RendererSettings.DefaultUploadBytesPerFrame);
        using var host = new GameHost(log, settings, 8, 8);
        var id = new NamespacedId("test:view");
        long seen = 0;
        host.OpenView(id, frame => seen = frame.Input.Frame);
        host.NextFrame(default);
        Assert.That(seen, Is.EqualTo(1));
        Assert.Throws<ArgumentException>(() => host.OpenView(id, _ => { }));
        host.OpenView(new NamespacedId("test:fault"), frame =>
        {
            if (frame.Input.Frame == 2)
            {
                throw new InvalidOperationException("draw failed");
            }
        });
        Assert.That(Assert.Throws<InvalidOperationException>(() => host.NextFrame(default))!.Message,
            Is.EqualTo("draw failed"));
        host.NextFrame(default);
        Assert.That(seen, Is.EqualTo(3));
        Assert.That(host.CloseView(id), Is.True);
        host.NextFrame(default);
        Assert.That(seen, Is.EqualTo(3));
    }

    [Test]
    public void HostOwnsTheOnlyAppUntilDisposedOnItsThread()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var settings = new RendererSettings(1, 1, RendererSettings.DefaultUploadBytesPerFrame);
        using var host = new GameHost(log, settings, 8, 8);
        Assert.Throws<InvalidOperationException>(() =>
        {
            using var duplicate = new App(createGpuDevice: false);
        });

        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                host.Dispose();
            }
            catch (InvalidOperationException error)
            {
                failure = error;
            }
        });
        thread.Start();
        thread.Join();
        Assert.That(failure, Is.Not.Null);
        Assert.That(host.NextFrame(new Rgba(32, 64, 128, 255)).SubmittedFrame, Is.EqualTo(1));
        host.Dispose();
        Assert.Throws<ObjectDisposedException>(() => host.NextFrame(default));
        using var next = new App(createGpuDevice: false);
    }

    // As in OffscreenTargetTests, creating the first GPU device can take seconds under load.
    [OneTimeSetUp]
    public void AttemptInvalidTarget()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var settings = new RendererSettings(1, 1, RendererSettings.DefaultUploadBytesPerFrame);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
        {
            using var invalid = new GameHost(log, settings, 0, 8);
        });
    }

    [Test]
    public void FailedTargetSetupReleasesApp()
    {
        using var next = new App(createGpuDevice: false);
    }

    [TestCase(1f)]
    [TestCase(2.5f)]
    public void OpenView_OnAnOffscreenHost_SeesItsDisplayScaleAndTheTargetsPixelSize(float displayScale)
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var settings = new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame);
        using var host = new GameHost(log, settings, 12, 8, displayScale: displayScale);
        var seenScale = 0f;
        var seenSize = (Width: 0, Height: 0);
        host.OpenView(new NamespacedId("test:scale"), frame =>
        {
            seenScale = frame.DisplayScale;
            seenSize = frame.SizeInPixels;
        });

        host.NextFrame(default);

        Assert.That(seenScale, Is.EqualTo(displayScale));
        Assert.That(seenSize, Is.EqualTo((12, 8)));
    }

    [TestCase(0f)]
    [TestCase(-1f)]
    [TestCase(float.NaN)]
    public void GameHost_AtADisplayScaleThatIsNotAPositiveNumber_IsRefused(float displayScale)
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var settings = new RendererSettings(1, 1, RendererSettings.DefaultUploadBytesPerFrame);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
        {
            using var refused = new GameHost(log, settings, 8, 8, displayScale: displayScale);
        });
    }

    [Test]
    public void GameHost_WithAWindowAndADisplayScaleOfItsOwn_IsRefusedNamingTheDisplay()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var settings = new RendererSettings(1, 1, RendererSettings.DefaultUploadBytesPerFrame);

        Assert.That(
            Assert.Throws<ArgumentException>(() =>
            {
                using var refused = new GameHost(log, settings, 8, 8, "test:window", displayScale: 2f);
            })!.Message,
            Does.Contain("display"));
    }
}

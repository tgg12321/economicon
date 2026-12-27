// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Render;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Host.Tests;

/// <summary>
/// What the host records of a frame it drew: the three stages of <see cref="GameHost.NextFrame"/> under the
/// names <see cref="FrameZones"/> gives them, and nothing at all for a host handed no profiler.
/// </summary>
public partial class GameHostTests
{
    [Test]
    public void NextFrame_WithAProfilerCapturing_RecordsThePumpTheViewsAndTheSubmission()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var settings = new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame);
        using var host = new GameHost(log, settings, 8, 8);
        var profiler = new Profiler(TimeProvider.System, capacity: 16) { Capturing = true };
        host.Profiler = profiler;
        host.OpenView(new NamespacedId("test:zones"), _ => { });

        host.NextFrame(default);

        Assert.That(
            NamesOf(profiler),
            Is.EqualTo(
                new[]
                {
                    FrameZones.Events,
                    FrameZones.Text,
                    FrameZones.Pump,
                    "test:zones",
                    FrameZones.Views,
                    FrameZones.Submit,
                }));
    }

    [Test]
    public void NextFrame_WithNoProfiler_RecordsNothingAndDrawsTheFrameAllTheSame()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var settings = new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame);
        using var host = new GameHost(log, settings, 8, 8);
        host.OpenView(new NamespacedId("test:zones"), _ => { });

        var report = host.NextFrame(default);

        Assert.That(host.Profiler, Is.Null);
        Assert.That(report.SubmittedFrame, Is.EqualTo(1));
    }

    [Test]
    public void NextFrame_WhoseViewThrows_StillRecordsTheSubmissionThatFinishedThePicture()
    {
        // The frame path finishes even a partial picture, so the stage that does it is recorded too: a
        // profile that stopped at the views would say nothing about the frame a failed draw cost.
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var settings = new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame);
        using var host = new GameHost(log, settings, 8, 8);
        var profiler = new Profiler(TimeProvider.System, capacity: 16) { Capturing = true };
        host.Profiler = profiler;
        host.OpenView(new NamespacedId("test:zones"), _ => throw new InvalidOperationException("the view"));

        Assert.That(() => host.NextFrame(default), Throws.InvalidOperationException);

        Assert.That(NamesOf(profiler), Does.Contain(FrameZones.Submit));
    }

    private static string[] NamesOf(Profiler profiler)
    {
        var names = new string[profiler.RecordCount];
        for (var record = 0; record < names.Length; record++)
        {
            names[record] = profiler.GetRecord(record).Name;
        }

        return names;
    }
}

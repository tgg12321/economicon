// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Render;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Host.Tests;

/// <summary>
/// What a host captures of a frame that went over its budget: the zones that frame was in, in memory it
/// took once, and nothing at all for a frame that stayed inside the budget
/// (work/m5-inspector-profiler/goal.md, <i>Profiler view</i>).
/// </summary>
public partial class GameHostTests
{
    // Any real frame is longer than this, and any real frame is shorter than the budget below it: the two
    // say "over" and "under" without a test depending on how fast the PC it runs on is.
    private static readonly TimeSpan NoFrameIsThisFast = TimeSpan.FromTicks(1);
    private static readonly TimeSpan NoFrameIsThisSlow = TimeSpan.FromHours(1);

    [Test]
    public void NextFrame_OverTheHitchBudget_KeepsTheZonesTheFrameWasIn()
    {
        using var log = ALogOfNothing();
        using var host = HostWithAProfiler(log);
        host.OpenView(new NamespacedId("test:hitches"), _ => { });
        var hitches = host.CaptureHitchesOver(NoFrameIsThisFast);

        host.NextFrame(default);

        Assert.That(hitches.Total, Is.EqualTo(1));
        Assert.That(hitches.Captured, Is.EqualTo(1));
        Assert.That(hitches.GetHitch(0).Frame, Is.EqualTo(1));
        Assert.That(
            ZoneNamesOf(hitches, 0),
            Is.EqualTo(
                new[]
                {
                    FrameZones.Events,
                    FrameZones.Text,
                    FrameZones.Pump,
                    "test:hitches",
                    FrameZones.Views,
                    FrameZones.Submit,
                }));
    }

    [Test]
    public void NextFrame_UnderTheHitchBudget_CapturesNothing()
    {
        using var log = ALogOfNothing();
        using var host = HostWithAProfiler(log);
        host.OpenView(new NamespacedId("test:hitches"), _ => { });
        var hitches = host.CaptureHitchesOver(NoFrameIsThisSlow);

        host.NextFrame(default);

        Assert.That(hitches.Total, Is.Zero);
        Assert.That(hitches.Captured, Is.Zero);
    }

    [Test]
    public void NextFrame_PastTheHitchesKeptInFull_CountsTheRestAndHoldsNoMoreZones()
    {
        // The capture's memory is taken once: a run of nothing but hitches must not grow it.
        using var log = ALogOfNothing();
        using var host = HostWithAProfiler(log);
        host.OpenView(new NamespacedId("test:hitches"), _ => { });
        var hitches = host.CaptureHitchesOver(NoFrameIsThisFast);

        FramesDrawn(host, CapturedHitches.HitchesHeld + 3);

        Assert.That(hitches.Total, Is.EqualTo(CapturedHitches.HitchesHeld + 3));
        Assert.That(hitches.Captured, Is.EqualTo(CapturedHitches.HitchesHeld));
    }

    [Test]
    public void NextFrame_AfterTheHitchBeforeIt_KeepsOnlyItsOwnZones()
    {
        // The profiler counts zones from the start of the run, so a capture that did not move its own count
        // on every frame would give the second hitch the first one's zones as well.
        using var log = ALogOfNothing();
        using var host = HostWithAProfiler(log);
        host.OpenView(new NamespacedId("test:hitches"), _ => { });
        var hitches = host.CaptureHitchesOver(NoFrameIsThisFast);

        FramesDrawn(host, 2);

        Assert.That(hitches.GetHitch(1).Frame, Is.EqualTo(2));
        Assert.That(
            ZoneNamesOf(hitches, 1),
            Is.EqualTo(
                new[]
                {
                    FrameZones.Events,
                    FrameZones.Text,
                    FrameZones.Pump,
                    "test:hitches",
                    FrameZones.Views,
                    FrameZones.Submit,
                }));
    }

    [Test]
    public void NextFrame_WithACaptureArmedAndNoFrameOverBudget_AllocatesNothing()
    {
        // Nothing is captured until a frame goes over, and the comparison that decides it must cost the
        // frame no bytes: a collection is itself a hitch (.claude/rules/performance.md).
        using var log = ALogOfNothing();
        using var host = HostWithAProfiler(log);
        host.OpenView(new NamespacedId("test:hitches"), _ => { });
        var hitches = host.CaptureHitchesOver(NoFrameIsThisSlow);

        var allocated = Allocation.Measure(WarmedFrames, MeasuredFrames, _ => host.NextFrame(default));

        Assert.That(allocated, Is.Zero);
        Assert.That(hitches.Captured, Is.Zero, "and no frame was a hitch");
    }

    [TestCase(5, 0, 0, 1, Description = "CPU work alone, over the budget")]
    [TestCase(12, 9, 0, 0, Description = "over only because it waited for the GPU")]
    [TestCase(12, 0, 9, 0, Description = "over only because it waited for the display")]
    [TestCase(12, 5, 4, 0, Description = "over only because of the two waits together")]
    [TestCase(12, 1, 1, 1, Description = "over on its own work even after both waits come out")]
    public void FrameClosed_WithAFrameThatBlockedOnTheGpuOrTheDisplay_JudgesItsOwnWorkAlone(
        int frameMilliseconds, int waitedForTheGpuMilliseconds, int waitedForTheDisplayMilliseconds, int captured)
    {
        // Both blocks are time the frame thread spent waiting on something outside the engine, inside the CPU
        // frame (FrameReport), so a run a display or a driver paces must not read as slow CPU work: the
        // sample's own paced run had 93 of its first 96 frames over a 13.9 ms budget before the wait for a
        // frame in flight came out (progress.md, T8), and the wait for the window's next image is the same
        // kind of time in the same frame (work/even-frames/progress.md, T1).
        var zones = new Profiler(TimeProvider.System, CapturedHitches.ZonesAHitch);
        var hitches = new CapturedHitches(zones, TimeSpan.FromMilliseconds(4));

        hitches.FrameClosed(
            1,
            TimeSpan.FromMilliseconds(frameMilliseconds),
            TimeSpan.FromMilliseconds(waitedForTheGpuMilliseconds),
            TimeSpan.FromMilliseconds(waitedForTheDisplayMilliseconds));

        Assert.That(hitches.Total, Is.EqualTo(captured));
    }

    [Test]
    public void ToJson_OfAFrameReportWithACapturedHitch_SaysTheHitchWithItsZones()
    {
        // An agent reads the hitches the profiler screen lists as numbers rather than off a widget's text
        // (.claude/rules/visibility.md).
        using var log = ALogOfNothing();
        using var host = HostWithAProfiler(log);
        host.OpenView(new NamespacedId("test:hitches"), _ => { });
        host.CaptureHitchesOver(NoFrameIsThisFast);

        host.NextFrame(default);

        using var json = JsonDocument.Parse(host.Report.ToJson());
        var hitches = json.RootElement.GetProperty("hitches");
        var captured = hitches.GetProperty("captured");
        Assert.Multiple(() =>
        {
            Assert.That(hitches.GetProperty("total").GetInt32(), Is.EqualTo(1));
            Assert.That(hitches.GetProperty("budgetMilliseconds").GetDouble(), Is.GreaterThan(0));
            Assert.That(captured.GetArrayLength(), Is.EqualTo(1));
            Assert.That(captured[0].GetProperty("frame").GetInt64(), Is.EqualTo(1));
            Assert.That(captured[0].GetProperty("durationMilliseconds").GetDouble(), Is.GreaterThan(0));
            Assert.That(
                captured[0].GetProperty("waitedForAFrameInFlightMilliseconds").GetDouble(),
                Is.GreaterThanOrEqualTo(0),
                "and what the frame blocked on the GPU for, which is not in its own work");
            Assert.That(captured[0].GetProperty("zonesOmitted").GetInt32(), Is.Zero);
            Assert.That(
                ZoneNamesIn(captured[0]),
                Is.EqualTo(
                new[]
                {
                    FrameZones.Events,
                    FrameZones.Text,
                    FrameZones.Pump,
                    "test:hitches",
                    FrameZones.Views,
                    FrameZones.Submit,
                }));
            Assert.That(
                captured[0].GetProperty("zones")[0].GetProperty("startNanoseconds").GetInt64(), Is.Zero);
        });
    }

    [Test]
    public void ToJson_OfAFrameReportWithNoCaptureArmed_SaysThereAreNoHitches()
    {
        using var log = ALogOfNothing();
        using var host = HostWithAProfiler(log);
        host.OpenView(new NamespacedId("test:hitches"), _ => { });

        host.NextFrame(default);

        using var json = JsonDocument.Parse(host.Report.ToJson());
        Assert.That(json.RootElement.GetProperty("hitches").ValueKind, Is.EqualTo(JsonValueKind.Null));
    }

    [Test]
    public void CaptureHitchesOver_OnAHostWithNoProfiler_SaysWhatIsMissing()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var settings = new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame);
        using var host = new GameHost(log, settings, 8, 8);

        Assert.That(
            () => host.CaptureHitchesOver(NoFrameIsThisFast),
            Throws.InvalidOperationException.With.Message.Contains("Profiler"));
    }

    private static string[] ZoneNamesIn(JsonElement hitch)
    {
        var zones = hitch.GetProperty("zones");
        var names = new string[zones.GetArrayLength()];
        for (var zone = 0; zone < names.Length; zone++)
        {
            names[zone] = zones[zone].GetProperty("name").GetString()!;
        }

        return names;
    }

    private static void FramesDrawn(GameHost host, int frames)
    {
        for (var frame = 0; frame < frames; frame++)
        {
            host.NextFrame(default);
        }
    }

    private static string[] ZoneNamesOf(CapturedHitches hitches, int hitch)
    {
        var names = new string[hitches.GetHitch(hitch).ZoneCount];
        for (var zone = 0; zone < names.Length; zone++)
        {
            names[zone] = hitches.GetZone(hitch, zone).Name;
        }

        return names;
    }

    private static GameHost HostWithAProfiler(JsonLinesLog log)
    {
        var settings = new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame);
        return new GameHost(log, settings, 8, 8)
        {
            Profiler = new Profiler(TimeProvider.System, CapturedHitches.ZonesAHitch),
        };
    }

    private static JsonLinesLog ALogOfNothing() =>
        new(Stream.Null, 0, LogLevel.Information);
}

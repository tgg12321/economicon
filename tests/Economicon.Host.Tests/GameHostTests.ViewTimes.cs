// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Render;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Host.Tests;

/// <summary>
/// Which view a frame's drawing went into: a profiler zone of its own for every view, named by that view's
/// own ID as a module's system is, and the longest of them named on the frame and on the late frame it was
/// part of (work/even-frames/goal.md, <i>A late frame says why</i>).
/// </summary>
public partial class GameHostTests
{
    private static readonly NamespacedId AQuickView = new("test:quick-view");
    private static readonly NamespacedId ASlowView = new("test:slow-view");
    private static readonly NamespacedId AMiddlingView = new("test:middling-view");

    [Test]
    public void NextFrame_WithAProfilerCapturing_OpensAZoneForEachViewUnderItsOwnId()
    {
        using var log = ALogOfNothing();
        using var host = HostWithAProfiler(log);
        host.Profiler!.Capturing = true;
        host.OpenView(AQuickView, static _ => { });
        host.OpenView(ASlowView, static _ => { });

        host.NextFrame(default);

        // Each view's zone closes inside the stage that drew it, so the views come before frame:views.
        Assert.That(
            NamesOf(host.Profiler!),
            Is.EqualTo(new[]
            {
                FrameZones.Events,
                FrameZones.Text,
                FrameZones.Pump,
                AQuickView.ToString(),
                ASlowView.ToString(),
                FrameZones.Views,
                FrameZones.Submit,
            }));
    }

    [Test]
    public void NextFrame_WithOneViewSlowerThanTheRest_NamesThatViewAsTheFramesSlowest()
    {
        // The slow one draws between the others, so neither "the first view" nor "the last view" passes.
        var clock = new Clock();
        using var log = ALogOfNothing();
        using var host = AHostTimedBy(log, clock);
        host.OpenView(AQuickView, _ => clock.Add(1));
        host.OpenView(ASlowView, _ => clock.Add(5));
        host.OpenView(AMiddlingView, _ => clock.Add(2));

        host.NextFrame(default);

        Assert.That(
            host.Report.SlowestView,
            Is.EqualTo(new SlowestView(ASlowView, TimeSpan.FromMilliseconds(5))));
    }

    [Test]
    public void NextFrame_ThatDrewNoView_NamesNoSlowestView()
    {
        using var log = ALogOfNothing();
        using var host = AHostTimedBy(log, new Clock());

        host.NextFrame(default);

        Assert.That(host.Report.SlowestView, Is.Null);
    }

    [Test]
    public void CountLateFramesOver_WithALateFrameOneViewWasSlowIn_NamesThatViewOnTheLateFrame()
    {
        var clock = new Clock();
        using var log = ALogOfNothing();
        using var host = AHostTimedBy(log, clock);
        host.OpenView(AQuickView, _ => clock.Add(1));
        host.OpenView(ASlowView, _ => clock.Add(5));
        var late = host.CountLateFramesOver(NoFrameIsThisFast);

        host.NextFrame(default);

        Assert.That(
            late.LatestSlowestView,
            Is.EqualTo(new SlowestView(ASlowView, TimeSpan.FromMilliseconds(5))));
    }

    [Test]
    public void CountLateFramesOver_WithALaterLateFrameThatDrewNoView_NamesNoViewOnIt()
    {
        // The named view belongs to the latest late frame, never to an older one: a reader that saw a view
        // beside a frame that drew none would blame a view that was not even open.
        var clock = new Clock();
        using var log = ALogOfNothing();
        using var host = AHostTimedBy(log, clock);
        host.OpenView(ASlowView, _ => clock.Add(5));
        var late = host.CountLateFramesOver(NoFrameIsThisFast);
        host.NextFrame(default);
        host.CloseView(ASlowView);

        host.NextFrame(default);

        Assert.Multiple(() =>
        {
            Assert.That(late.Total, Is.EqualTo(2), "both frames were over the budget");
            Assert.That(late.LatestSlowestView, Is.Null);
        });
    }

    [Test]
    public void ToJson_OfAnyFrameReport_NamesTheSlowestViewOfThatFrame()
    {
        var clock = new Clock();
        using var log = ALogOfNothing();
        using var host = AHostTimedBy(log, clock);
        host.OpenView(AQuickView, _ => clock.Add(1));
        host.OpenView(ASlowView, _ => clock.Add(5));

        host.NextFrame(default);

        using var json = JsonDocument.Parse(host.Report.ToJson());
        var slowest = json.RootElement.GetProperty("slowestView");
        Assert.Multiple(() =>
        {
            Assert.That(slowest.GetProperty("view").GetString(), Is.EqualTo(ASlowView.ToString()));
            Assert.That(
                slowest.GetProperty("cpuTimeMilliseconds").GetDouble(), Is.EqualTo(5).Within(1e-9));
        });
    }

    [Test]
    public void ToJson_OfAFrameThatDrewNoView_SaysThereIsNoSlowestView()
    {
        using var log = ALogOfNothing();
        using var host = AHostTimedBy(log, new Clock());

        host.NextFrame(default);

        using var json = JsonDocument.Parse(host.Report.ToJson());
        Assert.That(
            json.RootElement.GetProperty("slowestView").ValueKind, Is.EqualTo(JsonValueKind.Null));
    }

    [Test]
    public void ToJson_OfAFrameReportWithLateFramesCounted_NamesTheSlowestViewOfTheLatestLateFrame()
    {
        var clock = new Clock();
        using var log = ALogOfNothing();
        using var host = AHostTimedBy(log, clock);
        host.OpenView(ASlowView, _ => clock.Add(5));
        host.CountLateFramesOver(NoFrameIsThisFast);

        host.NextFrame(default);

        using var json = JsonDocument.Parse(host.Report.ToJson());
        var slowest = json.RootElement.GetProperty("lateFrames").GetProperty("latestSlowestView");
        Assert.Multiple(() =>
        {
            Assert.That(slowest.GetProperty("view").GetString(), Is.EqualTo(ASlowView.ToString()));
            Assert.That(
                slowest.GetProperty("cpuTimeMilliseconds").GetDouble(), Is.EqualTo(5).Within(1e-9));
        });
    }

    [Test]
    public void ToJson_OfALateFrameThatDrewNoView_SaysTheLatestLateFrameNamesNoView()
    {
        using var log = ALogOfNothing();
        using var host = AHostTimedBy(log, new Clock());
        host.CountLateFramesOver(NoFrameIsThisFast);

        host.NextFrame(default);

        using var json = JsonDocument.Parse(host.Report.ToJson());
        Assert.That(
            json.RootElement.GetProperty("lateFrames").GetProperty("latestSlowestView").ValueKind,
            Is.EqualTo(JsonValueKind.Null));
    }

    [Test]
    public void NextFrame_FrameAfterFrameWithAZoneForEachView_NamesTheSlowestAndAllocatesNothing()
    {
        // The zones and the timing are on every frame a profiler is capturing in, and a collection is itself
        // a hitch (.claude/rules/performance.md): naming the slowest view may cost the frame no bytes.
        using var log = ALogOfNothing();
        using var host = HostWithAProfiler(log);
        host.Profiler!.Capturing = true;
        host.OpenView(AQuickView, static _ => { });
        host.OpenView(ASlowView, static _ => { });
        var late = host.CountLateFramesOver(NoFrameIsThisFast);

        var allocated = Allocation.Measure(WarmedFrames, MeasuredFrames, _ => host.NextFrame(default));

        Assert.That(allocated, Is.Zero);
        Assert.That(late.LatestSlowestView, Is.Not.Null, "and the frames did name a view");
    }

    private static GameHost AHostTimedBy(JsonLinesLog log, TimeProvider clock) =>
        new(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8)
        {
            ViewClock = clock,
        };
}

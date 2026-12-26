// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Render;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Host.Tests;

/// <summary>
/// The numbers every frame reads so a late one can say why: the runtime's collection pause and the processor
/// time the frame thread was given, beside the spans the frame already answered
/// (work/even-frames/goal.md, <i>A late frame says why</i>).
/// </summary>
public partial class GameHostTests
{
    // Enough frames that one of them ran without the scheduler taking a processor away, on a PC the owner is
    // playing a game on while agents work (docs/agents/workflow.md).
    private const int FramesToFindAQuietOneIn = 64;

    [Test]
    public void NextFrame_OnAnyFrame_ReadsWhereTheFrameWent()
    {
        using var log = ALogOfNothing();
        using var host = HostWithAProfiler(log);
        host.OpenView(new NamespacedId("test:late-frames"), _ => { });

        var report = host.NextFrame(default);

        var went = host.Report.WhereTheFrameWent;
        Assert.Multiple(() =>
        {
            Assert.That(went.CpuTime, Is.GreaterThan(TimeSpan.Zero), "the whole host frame");
            Assert.That(went.WaitedForAFrameInFlight, Is.EqualTo(report.WaitedForAFrameInFlight));
            Assert.That(
                went.WaitedForTheWindowsNextImage,
                Is.EqualTo(report.WaitedForTheWindowsNextImage),
                "which is nothing at all, drawing into a picture of its own");
            Assert.That(went.CollectionPause, Is.GreaterThanOrEqualTo(TimeSpan.Zero));
            Assert.That(
                went.ProcessorTime,
                OperatingSystem.IsWindows() ? Is.Not.Null : Is.Null,
                "and the processor time only where the platform can say");
        });
    }

    [Test]
    public void NextFrame_OnAFrameTheThreadRanThroughout_ReadsAProcessorTimeNearTheFramesOwnWork()
    {
        // The processor time is the frame's own cycles over a rate this thread's two running totals give, and
        // a frame nothing interrupted must read back as close to its own wall clock: a rate out by a factor
        // (cycles taken for ticks, say) or a span that does not line up with the frame's clock shows here and
        // nowhere else. The closest of several frames, because the PC the owner games on can take a processor
        // away from any one of them. A platform that answers nothing stands the frame's own clock in and
        // asserts nothing; that it answers nothing there is the test above.
        using var log = ALogOfNothing();
        using var host = HostWithAProfiler(log);
        host.OpenView(new NamespacedId("test:late-frames"), _ => { });

        var closest = double.MaxValue;
        for (var frame = 0; frame < FramesToFindAQuietOneIn; frame++)
        {
            host.NextFrame(default);
            var went = host.Report.WhereTheFrameWent;
            var share = (went.ProcessorTime ?? went.CpuTime) / went.CpuTime;
            closest = double.Min(closest, double.Abs(share - 1));
        }

        Assert.That(closest, Is.LessThan(0.25), "the closest frame's processor time against its own wall clock");
    }

    [Test]
    public void NextFrame_WithACollectionForcedInsideTheFrame_IsPutDownToACollection()
    {
        // The pause of one forced collection is a fraction of a millisecond, far under any frame budget a
        // game would arm, so the frame is judged against the budget it would have met but for the pause:
        // that is the question the cause answers, and the collection is what the table must name.
        using var log = ALogOfNothing();
        using var host = HostWithAProfiler(log);
        host.OpenView(new NamespacedId("test:late-frames"), _ => GC.Collect(2, GCCollectionMode.Forced, blocking: true));

        host.NextFrame(default);

        var went = host.Report.WhereTheFrameWent;
        Assert.That(went.CollectionPause, Is.GreaterThan(TimeSpan.Zero), "the pause landed in this frame");
        Assert.That(
            went.WhyItWasLate(went.CpuTime - went.CollectionPause),
            Is.EqualTo(LateFrameCause.ACollectionByTheRuntime));
    }

    [Test]
    public void NextFrame_OnTheFrameAfterOneThatCollected_InheritsNoneOfItsPause()
    {
        // The runtime counts its pauses from the start of the process, so a frame that read the total rather
        // than its own step would blame every later frame for the collection this one forces.
        using var log = ALogOfNothing();
        using var host = HostWithAProfiler(log);
        var collect = true;
        host.OpenView(
            new NamespacedId("test:late-frames"),
            _ =>
            {
                if (collect)
                {
                    GC.Collect(2, GCCollectionMode.Forced, blocking: true);
                }
            });

        host.NextFrame(default);
        var collected = host.Report.WhereTheFrameWent.CollectionPause;
        collect = false;
        host.NextFrame(default);

        Assert.That(collected, Is.GreaterThan(TimeSpan.Zero), "the frame that collected");
        Assert.That(host.Report.WhereTheFrameWent.CollectionPause, Is.EqualTo(TimeSpan.Zero), "the one after it");
    }

    [Test]
    public void WhyItWasLate_WhereThePlatformCannotAnswerTheProcessorTime_IsNotExplainedRatherThanACause()
    {
        // A platform with no answer must never read as the engine's own work: it is what a build on a
        // platform the engine makes no thread-time call on reports for every late frame.
        using var log = ALogOfNothing();
        using var host = HostWithAProfiler(log);
        host.OpenView(new NamespacedId("test:late-frames"), _ => { });

        host.NextFrame(default);

        var unanswered = host.Report.WhereTheFrameWent with { ProcessorTime = null };
        Assert.That(
            unanswered.WhyItWasLate(TimeSpan.Zero), Is.EqualTo(LateFrameCause.NotExplained));
    }

    [Test]
    public void NextFrame_FrameAfterFrameWithNoCaptureArmed_ReadsTheNumbersAndAllocatesNothing()
    {
        // The two readings are on every frame, armed capture or not, and a collection is itself a hitch
        // (.claude/rules/performance.md): they may cost the frame no bytes.
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var settings = new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame);
        using var host = new GameHost(log, settings, 8, 8);
        host.OpenView(new NamespacedId("test:late-frames"), _ => { });

        var allocated = Allocation.Measure(WarmedFrames, MeasuredFrames, _ => host.NextFrame(default));

        Assert.That(allocated, Is.Zero);
        Assert.That(
            host.Report.WhereTheFrameWent.CpuTime,
            Is.GreaterThan(TimeSpan.Zero),
            "and the numbers were still read");
    }
}

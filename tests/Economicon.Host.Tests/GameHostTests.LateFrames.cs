// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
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

    // Every cause of a late frame as the frame's JSON names it, in the order the counts are written in
    // (docs/formats/late-frames.md). A frame that met the budget is no cause and is not among them.
    private static readonly string[] EveryCauseOfALateFrame =
    [
        "the-engines-own-work",
        "waiting-for-the-screen",
        "a-collection-by-the-runtime",
        "no-processor-for-the-thread",
        "not-explained",
    ];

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
    public void CountLateFramesOver_WithABudgetNoFrameMeets_PutsTheLatestLateFrameOnTheReport()
    {
        // The cause itself is the PC's to decide on a host that draws into a picture of its own - the engine's
        // own work on a frame the thread ran throughout, the scheduler's where it did not - so what is
        // asserted is that the frame was judged, counted under the cause it was given, and named by number.
        // Which numbers give which cause is LateFrameCauseTests.
        using var log = ALogOfNothing();
        using var host = HostWithAProfiler(log);
        host.OpenView(new NamespacedId("test:late-frames"), _ => { });
        var late = host.CountLateFramesOver(NoFrameIsThisFast);

        var report = host.NextFrame(default);

        Assert.That(host.Report.LateFrames, Is.SameAs(late), "the report carries the counting the game armed");
        Assert.Multiple(() =>
        {
            Assert.That(late.Total, Is.EqualTo(1));
            Assert.That(late.LatestFrame, Is.EqualTo(report.SubmittedFrame));
            Assert.That(late.LatestCause, Is.Not.EqualTo(LateFrameCause.NotLate));
            Assert.That(late.CountOf(late.LatestCause), Is.EqualTo(1), "counted under the cause it was given");
        });
    }

    [Test]
    public void CountLateFramesOver_WithABudgetNoFramePasses_CountsNoLateFrame()
    {
        using var log = ALogOfNothing();
        using var host = HostWithAProfiler(log);
        host.OpenView(new NamespacedId("test:late-frames"), _ => { });
        var late = host.CountLateFramesOver(TimeSpan.FromHours(1));

        host.NextFrame(default);

        Assert.Multiple(() =>
        {
            Assert.That(late.Total, Is.Zero);
            Assert.That(late.LatestCause, Is.EqualTo(LateFrameCause.NotLate));
            Assert.That(late.LatestFrame, Is.Null);
        });
    }

    [Test]
    public void ToJson_OfAFrameReportWithLateFramesCounted_SaysTheLatestCauseAndWhatEachCauseTook()
    {
        // An agent with no window to look at reads the cause of the latest late frame off the frame's JSON,
        // which is what the control API serves it (.claude/rules/visibility.md, docs/formats/late-frames.md).
        using var log = ALogOfNothing();
        using var host = HostWithAProfiler(log);
        host.OpenView(new NamespacedId("test:late-frames"), _ => { });
        var late = host.CountLateFramesOver(NoFrameIsThisFast);

        var report = host.NextFrame(default);

        using var json = JsonDocument.Parse(host.Report.ToJson());
        var counted = json.RootElement.GetProperty("lateFrames");
        var causes = counted.GetProperty("causes");
        Assert.Multiple(() =>
        {
            Assert.That(
                counted.GetProperty("budgetMilliseconds").GetDouble(),
                Is.EqualTo(NoFrameIsThisFast.TotalMilliseconds).Within(1e-9));
            Assert.That(counted.GetProperty("total").GetInt32(), Is.EqualTo(1));
            Assert.That(counted.GetProperty("latestFrame").GetInt64(), Is.EqualTo(report.SubmittedFrame));
            Assert.That(
                counted.GetProperty("latestCause").GetString(),
                Is.AnyOf(EveryCauseOfALateFrame),
                "a cause of a late frame, named as the format says");
            Assert.That(
                CauseNamesIn(causes),
                Is.EqualTo(EveryCauseOfALateFrame),
                "every cause of a late frame is counted, and no count for a frame that met the budget");
            Assert.That(
                CauseCountsIn(causes).Sum(),
                Is.EqualTo(1),
                "and the one late frame is under exactly one of them");
            Assert.That(
                causes.GetProperty(counted.GetProperty("latestCause").GetString()!).GetInt32(),
                Is.EqualTo(1),
                "the cause the latest late frame was named by");
        });
    }

    [Test]
    public void ToJson_OfAFrameReportWithNoCountingArmed_SaysThereAreNoLateFrames()
    {
        using var log = ALogOfNothing();
        using var host = HostWithAProfiler(log);
        host.OpenView(new NamespacedId("test:late-frames"), _ => { });

        host.NextFrame(default);

        using var json = JsonDocument.Parse(host.Report.ToJson());
        Assert.That(
            json.RootElement.GetProperty("lateFrames").ValueKind,
            Is.EqualTo(JsonValueKind.Null),
            "so a reader tells a run that judges no frame from one that found none late");
    }

    [Test]
    public void ToJson_OfAnyFrameReport_SaysWhereThatFrameWent()
    {
        // The numbers the cause was judged from, beside the cause itself: an agent that reads only the
        // verdict cannot check it, and a platform that cannot say how much processor time the thread was
        // given has to be told apart from one that measured none.
        using var log = ALogOfNothing();
        using var host = HostWithAProfiler(log);
        host.OpenView(new NamespacedId("test:late-frames"), _ => { });

        var report = host.NextFrame(default);

        using var json = JsonDocument.Parse(host.Report.ToJson());
        var went = json.RootElement.GetProperty("whereTheFrameWent");
        Assert.Multiple(() =>
        {
            Assert.That(went.GetProperty("cpuTimeMilliseconds").GetDouble(), Is.GreaterThan(0));
            Assert.That(
                went.GetProperty("waitedForAFrameInFlightMilliseconds").GetDouble(),
                Is.EqualTo(report.WaitedForAFrameInFlight.TotalMilliseconds).Within(1e-9));
            Assert.That(
                went.GetProperty("waitedForTheWindowsNextImageMilliseconds").GetDouble(),
                Is.EqualTo(report.WaitedForTheWindowsNextImage.TotalMilliseconds).Within(1e-9));
            Assert.That(
                went.GetProperty("collectionPauseMilliseconds").GetDouble(), Is.GreaterThanOrEqualTo(0));
            Assert.That(
                went.GetProperty("processorTimeMilliseconds").ValueKind,
                OperatingSystem.IsWindows() ? Is.EqualTo(JsonValueKind.Number) : Is.EqualTo(JsonValueKind.Null),
                "a number only where the platform can say");
        });
    }

    [Test]
    public void NextFrame_FrameAfterFrameWithTheCountingOn_JudgesEachAndAllocatesNothing()
    {
        // The counting runs on every frame of a run that armed it, and a collection is itself a hitch
        // (.claude/rules/performance.md): judging and counting may cost the frame no bytes.
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var settings = new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame);
        using var host = new GameHost(log, settings, 8, 8);
        host.OpenView(new NamespacedId("test:late-frames"), _ => { });
        var late = host.CountLateFramesOver(NoFrameIsThisFast);

        var allocated = Allocation.Measure(WarmedFrames, MeasuredFrames, _ => host.NextFrame(default));

        Assert.That(allocated, Is.Zero);
        Assert.That(
            late.Total,
            Is.EqualTo(WarmedFrames + MeasuredFrames),
            "and every frame of the run was judged against the budget");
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

    private static string[] CauseNamesIn(JsonElement causes) =>
        [.. causes.EnumerateObject().Select(cause => cause.Name)];

    private static int[] CauseCountsIn(JsonElement causes) =>
        [.. causes.EnumerateObject().Select(cause => cause.Value.GetInt32())];
}

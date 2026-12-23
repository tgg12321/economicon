// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What a measuring frame pass keeps of an over-budget frame: the zones that frame's own CPU work closed,
/// held from its submission until its own GPU completion is observed, with a GPU that finishes when the test
/// says so and a clock that moves only when the test moves it.
/// </summary>
[NonParallelizable]
public class FrameHitchesTests
{
    [Test]
    public void Report_AFrameWithinTheThreshold_HoldsNothingForIt()
    {
        // Frame n's interval is n microseconds, so every frame of this pass is inside a threshold of five:
        // a capture that kept them all would bury the one slow frame a reader came for.
        var frames = new FakeFrames();
        var pass = frames.Pass(new FakeClock(default));
        pass.CaptureHitchesOver(TimeSpan.FromMicroseconds(5));

        var report = RunFrames(frames, pass, 3);

        Assert.That(report.OverTheThreshold, Is.Zero);
        Assert.That(report.Captured, Is.Zero);
        Assert.That(report.Frames, Is.Empty);
    }

    [Test]
    public void Report_AFrameOverTheThreshold_HoldsItsOwnIdentityTimesAndEvidence()
    {
        var frames = new FakeFrames();
        var pass = frames.Pass(new FakeClock(default));
        pass.CaptureHitchesOver(TimeSpan.FromMicroseconds(2));

        var report = RunFrames(frames, pass, 3);

        Assert.That(report.ThresholdNanoseconds, Is.EqualTo(2_000));
        Assert.That(report.OverTheThreshold, Is.EqualTo(1));
        Assert.That(report.Captured, Is.EqualTo(1));
        Assert.That(report.OmittedCaptures, Is.Zero);
        var hitch = report.Frames[0];
        Assert.That(hitch.SubmittedFrame, Is.EqualTo(3));
        Assert.That(hitch.ShownTick, Is.EqualTo(30));
        Assert.That(hitch.FrameTimeNanoseconds, Is.EqualTo(3_000));
        Assert.That(hitch.ThresholdNanoseconds, Is.EqualTo(2_000));
        Assert.That(hitch.CpuTimeToSubmitNanoseconds, Is.EqualTo(1_000));
        Assert.That(hitch.DrawCalls, Is.EqualTo(3));
        Assert.That(hitch.SpritesDrawn, Is.EqualTo(6));
        Assert.That(hitch.MeshInstancesDrawn, Is.EqualTo(9));
        Assert.That(hitch.LatestCompletionWhenRead, Is.EqualTo(3));
    }

    [Test]
    public void Report_AFrameOverTheThreshold_HoldsItsCpuZonesInTheOrderAndNestingTheyRanIn()
    {
        // The zones close innermost first, which is the reverse of the order a reader wants to see them in,
        // and nothing in a closed record says what contained it.
        var clock = new FakeClock(default);
        var frames = new FakeFrames();
        FramePass? pass = null;
        pass = frames.Pass(clock, beforeTheFrame: () => DrawTwoNestedZones(pass!));
        pass.CaptureHitchesOver(TimeSpan.Zero);

        var report = RunFrames(frames, pass, 1);

        var zones = report.Frames[0].CpuZones;
        Assert.That(Named(zones), Is.EqualTo("frame, view, rows"));
        Assert.That(Depths(zones), Is.EqualTo("0, 1, 2"));
        Assert.That(zones[0].DurationNanoseconds, Is.GreaterThan(zones[1].DurationNanoseconds));
        Assert.That(zones[1].StartNanoseconds, Is.LessThan(zones[2].StartNanoseconds));
    }

    [Test]
    public void Report_ZonesTheClockCannotTellApart_NestsThemByTheOrderTheyClosedIn()
    {
        // A clock that stands still, as a coarse one does between two readings close together: every zone
        // reads as starting at the same moment and taking no time, and only the order they closed in says
        // which ran inside which.
        var frames = new FakeFrames();
        FramePass? pass = null;
        pass = frames.Pass(new FakeClock(default, microsecondsPerReading: 0),
            beforeTheFrame: () => DrawTwoNestedZones(pass!));
        pass.CaptureHitchesOver(TimeSpan.Zero);

        var report = RunFrames(frames, pass, 1);

        var zones = report.Frames[0].CpuZones;
        Assert.That(Named(zones), Is.EqualTo("frame, view, rows"));
        Assert.That(Depths(zones), Is.EqualTo("0, 1, 2"));
    }

    [Test]
    public void Report_ACompletionObservedLate_HoldsItsOwnFramesZonesAndNotALaterFrames()
    {
        // Frame 1 finishes last, after frames 2 and 3 have drawn zones of their own into the same profiler.
        // A capture that read the profiler when the completion arrived would report frame 3's work as the
        // reason frame 1 was slow.
        var clock = new FakeClock(default);
        var frames = new FakeFrames
        {
            IntervalOf = frame => frame == 1 ? TimeSpan.FromMilliseconds(20) : TimeSpan.FromMicroseconds(frame),
        };
        FramePass? pass = null;
        var submitted = 0;
        pass = frames.Pass(clock, beforeTheFrame: () => DrawOneZoneNamed(pass!, $"frame-{++submitted}"));
        pass.CaptureHitchesOver(TimeSpan.FromMilliseconds(10));
        var times = new long[3];

        pass.Tick(0);
        pass.Collect(times, 1, final: false);
        pass.Tick(1);
        pass.Collect(times, 2, final: false);
        pass.Tick(2);
        pass.Collect(times, 3, final: true);

        var report = pass.Hitches!.Report();
        Assert.That(report.Captured, Is.EqualTo(1));
        Assert.That(report.Frames[0].SubmittedFrame, Is.EqualTo(1));
        Assert.That(Named(report.Frames[0].CpuZones), Is.EqualTo("frame, frame-1"));
    }

    [Test]
    public void Report_MoreHitchesThanItHolds_CountsEveryOneAndSaysHowManyItOmitted()
    {
        var frames = new FakeFrames();
        var pass = frames.Pass(new FakeClock(default));
        pass.CaptureHitchesOver(TimeSpan.Zero);

        var report = RunFrames(frames, pass, FrameHitches.HitchesHeld + 4);

        Assert.That(report.OverTheThreshold, Is.EqualTo(FrameHitches.HitchesHeld + 4));
        Assert.That(report.Captured, Is.EqualTo(FrameHitches.HitchesHeld));
        Assert.That(report.OmittedCaptures, Is.EqualTo(4));
        Assert.That(report.Frames, Has.Count.EqualTo(FrameHitches.HitchesHeld));
    }

    [Test]
    public void Report_AFrameOfMoreZonesThanItHolds_CountsTheZonesItOmitted()
    {
        var clock = new FakeClock(default);
        var frames = new FakeFrames();
        FramePass? pass = null;
        pass = frames.Pass(clock, beforeTheFrame: () => DrawZones(pass!, FrameHitches.ZonesAFrame + 9));
        pass.CaptureHitchesOver(TimeSpan.Zero);

        var report = RunFrames(frames, pass, 1);

        // The frame zone itself is the one the pass opens around them, so the frame closed ten more than it
        // holds: the ten oldest are gone and counted, and the latest ones are there.
        Assert.That(report.OmittedZones, Is.EqualTo(10));
        Assert.That(report.Frames[0].OmittedZones, Is.EqualTo(10));
        Assert.That(report.Frames[0].CpuZones, Has.Count.EqualTo(FrameHitches.ZonesAFrame));
    }

    [Test]
    public void Tick_AWarmedFrameWhoseHitchIsRetained_AllocatesNothing()
    {
        var clock = new FakeClock(default);
        var frames = new FakeFrames();
        FramePass? pass = null;
        pass = frames.Pass(clock, beforeTheFrame: () => DrawTwoNestedZones(pass!));
        pass.CaptureHitchesOver(TimeSpan.Zero);
        var times = new long[16];
        var tick = 0;

        var bytes = Allocation.Measure(warmUpRuns: 2, measuredRuns: 6, _ =>
        {
            pass!.Tick(tick);
            frames.Completed = tick + 1;
            pass.Collect(times, tick + 1, final: false);
            tick++;
        });

        Assert.That(pass.Hitches!.Captured, Is.EqualTo(8));
        Assert.That(bytes, Is.Zero);
    }

    [Test]
    public void CaptureHitchesOver_NotAskedFor_RecordsNoZonesAndHoldsNoHitches()
    {
        // A pass nobody asked to capture reads no clock for a zone and keeps nothing: the diagnostic costs
        // one check a zone and no memory at all (the diagnostics cost model).
        var clock = new FakeClock(default);
        var frames = new FakeFrames();
        FramePass? pass = null;
        pass = frames.Pass(clock, beforeTheFrame: () => DrawTwoNestedZones(pass!));

        var times = new long[1];
        pass.Tick(0);
        pass.Collect(times, 1, final: true);

        Assert.That(pass.Hitches, Is.Null);
        Assert.That(pass.Zones.RecordCount, Is.Zero);
    }

    // A GPU that finishes each frame before the next is drawn, so every completion is consumed while its
    // own submission still holds its slot.
    private static FrameHitchesReport RunFrames(FakeFrames frames, FramePass pass, int count)
    {
        var times = new long[count];
        for (var tick = 0; tick < count; tick++)
        {
            pass.Tick(tick);
            frames.Completed = tick + 1;
            pass.Collect(times, tick + 1, final: tick == count - 1);
        }

        return pass.Hitches!.Report();
    }

    private static void DrawTwoNestedZones(FramePass pass)
    {
        using var view = pass.Zones.OpenZone("view");
        using var rows = pass.Zones.OpenZone("rows");
    }

    private static void DrawOneZoneNamed(FramePass pass, string name)
    {
        using var zone = pass.Zones.OpenZone(name);
    }

    private static void DrawZones(FramePass pass, int count)
    {
        for (var zone = 0; zone < count; zone++)
        {
            using var open = pass.Zones.OpenZone("zone");
        }
    }

    // Named and nested as one line each, so a failure prints the whole shape of the frame it read.
    private static string Named(IReadOnlyList<FrameZoneReport> zones)
    {
        var names = new string[zones.Count];
        for (var zone = 0; zone < names.Length; zone++)
        {
            names[zone] = zones[zone].Name;
        }

        return string.Join(", ", names);
    }

    private static string Depths(IReadOnlyList<FrameZoneReport> zones)
    {
        var depths = new string[zones.Count];
        for (var zone = 0; zone < depths.Length; zone++)
        {
            depths[zone] = zones[zone].Depth.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        return string.Join(", ", depths);
    }
}

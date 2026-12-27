// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What a measuring frame pass does with the completions it is handed: a GPU that submits and finishes when
/// the test says so, and a clock that moves only when the test moves it.
/// </summary>
// The pass is driven here as ScenarioMeasurement drives it - a tick, then a collect - so the rules it holds
// to are read without a GPU (ScenarioMeasurementTests covers the two together).
[NonParallelizable]
public class FramePassTests
{
    [Test]
    public void Collect_SeveralCompletionsBetweenPolls_ConsumesEachOnceInOrder()
    {
        var frames = new FakeFrames();
        var pass = frames.Pass(new FakeClock(default));
        var times = new long[4];

        pass.Tick(0);
        pass.Collect(times, times.Length, final: false);
        pass.Tick(1);
        pass.Tick(2);
        frames.Completed = 3;
        pass.Collect(times, times.Length, final: false);
        pass.Tick(3);
        pass.Collect(times, times.Length, final: true);

        Assert.That(frames.Read, Is.EqualTo(new long[] { 1, 2, 3, 4 }));
        Assert.That(times, Is.EqualTo(new long[] { 10, 20, 30, 40 }));
        Assert.That(pass.Completions, Is.EqualTo(4));
    }

    [Test]
    public void Collect_ARepeatedLatestCompletion_ConsumesItOnce()
    {
        var frames = new FakeFrames();
        var pass = frames.Pass(new FakeClock(default));
        var times = new long[1];

        pass.Tick(0);
        frames.Completed = 1;
        pass.Collect(times, times.Length, final: false);
        pass.Collect(times, times.Length, final: false);
        pass.Collect(times, times.Length, final: false);

        Assert.That(frames.Read, Is.EqualTo(new long[] { 1 }));
        Assert.That(pass.Completions, Is.EqualTo(1));
    }

    [Test]
    public void Collect_WarmUpFramesAlreadyFinished_MeasuresFromTheFirstMeasuredSubmission()
    {
        // Three warm-up frames, two of them finished by the time the measured ones begin: a pass that took
        // the latest completion for its first measured frame would read frame 2's interval, or none at all.
        var frames = new FakeFrames();
        var pass = frames.Pass(new FakeClock(default));
        var times = new long[1];
        pass.Tick(0);
        pass.Tick(1);
        pass.Tick(2);
        frames.Completed = 2;

        pass.Tick(3);
        pass.Collect(times, times.Length, final: false);
        var beforeTheDrain = times[0];
        pass.Collect(times, times.Length, final: true);

        Assert.That(beforeTheDrain, Is.Zero);
        Assert.That(frames.Read, Is.EqualTo(new long[] { 4 }));
        Assert.That(times, Is.EqualTo(new long[] { 40 }));
    }

    [Test]
    public void Collect_TheFinalOutstandingFrames_AreDrainedOnceAndMeasured()
    {
        var frames = new FakeFrames();
        var pass = frames.Pass(new FakeClock(default));
        var times = new long[3];

        pass.Tick(0);
        pass.Collect(times, times.Length, final: false);
        pass.Tick(1);
        pass.Collect(times, times.Length, final: false);
        pass.Tick(2);
        pass.Collect(times, times.Length, final: true);

        Assert.That(frames.Drains, Is.EqualTo(1));
        Assert.That(times, Is.EqualTo(new long[] { 10, 20, 30 }));
    }

    [Test]
    public void Collect_ACompletionObservedLate_ReportsItsOwnSubmissionsEvidence()
    {
        // Frame 1 finishes last, after frames 2 and 3 have drawn more and the live report has moved on to
        // frame 3. Its interval belongs to frame 1, and so do the counts and the tick frame 1 showed.
        var frames = new FakeFrames { IntervalOf = frame => frame == 1 ? TimeSpan.FromMilliseconds(20) : TimeSpan.FromMicroseconds(frame) };
        var pass = frames.Pass(new FakeClock(default));
        var times = new long[3];

        pass.Tick(0);
        pass.Collect(times, times.Length, final: false);
        pass.Tick(1);
        pass.Collect(times, times.Length, final: false);
        pass.Tick(2);
        pass.Collect(times, times.Length, final: true);

        Assert.That(pass.SlowestFrameTime, Is.EqualTo(TimeSpan.FromMilliseconds(20)));
        Assert.That(pass.Slowest.SubmittedFrame, Is.EqualTo(1));
        Assert.That(pass.Slowest.ShownTick, Is.EqualTo(10));
        Assert.That(pass.Slowest.DrawCalls, Is.EqualTo(1));
        Assert.That(pass.Slowest.SpritesDrawn, Is.EqualTo(2));
        Assert.That(pass.Slowest.MeshInstancesDrawn, Is.EqualTo(3));
    }

    [Test]
    public void Collect_ACompletionWithNoIntervalOfItsOwn_Faults()
    {
        // A frame whose slot was never stamped reads as an interval of nothing, which would enter the
        // statistics as the fastest frame of the pass.
        var frames = new FakeFrames { IntervalOf = _ => TimeSpan.Zero };
        var pass = frames.Pass(new FakeClock(default));
        var times = new long[1];
        pass.Tick(0);

        Assert.That(
            () => pass.Collect(times, times.Length, final: true),
            Throws.InvalidOperationException.With.Message.EqualTo(
                "Measured frame 1 completed with no interval of its own."));
    }

    [Test]
    public void Collect_ACompletionWhoseSubmissionWasOverwritten_Faults()
    {
        // More frames outstanding at once than the renderer ever allows: the oldest record is gone, and
        // reporting the newest frame's counts against frame 1's completion is what this refuses.
        var frames = new FakeFrames();
        var pass = frames.Pass(new FakeClock(default));
        var times = new long[5];
        pass.Tick(0);
        pass.Collect(times, times.Length, final: false);
        for (var tick = 1; tick < 5; tick++)
        {
            pass.Tick(tick);
        }

        frames.Completed = 5;

        Assert.That(
            () => pass.Collect(times, times.Length, final: false),
            Throws.InvalidOperationException.With.Message.EqualTo(
                "Measured frame 1 completed after frame 5 had taken its record."));
    }

    [Test]
    public void Tick_AFrameWhoseWorkBeginsBeforeTheRenderer_TimesTheWholeCpuFrame()
    {
        // The renderer's own span is a microsecond; the tick spends a hundred of them before it begins a
        // frame at all, on the pump, the input state and the published rows a view reads. A pass that
        // reported the renderer's span as the CPU frame would hide every one of them.
        var clock = new FakeClock(default);
        var frames = new FakeFrames();
        var pass = frames.Pass(clock, beforeTheFrame: () => clock.Advance(100 - 1));
        var times = new long[1];

        pass.Tick(0);
        pass.Collect(times, times.Length, final: true);

        Assert.That(pass.Slowest.CpuFrameTime, Is.EqualTo(TimeSpan.FromMicroseconds(100)));
        Assert.That(pass.Slowest.CpuTimeToSubmit, Is.EqualTo(TimeSpan.FromMicroseconds(1)));
    }

    [Test]
    public void Collect_FramesHeldBackByTheDisplay_TimesTheEnginesOwnFrameWithThatWaitLeftOut()
    {
        // A frame of 400 us that waited 100 for the GPU and 200 for the window's next image did 100 us of the
        // engine's own work. A pass that took only the GPU's wait out would call 300 us engine work, and in a
        // visible window the display's pacing is most of every frame: 13.9 ms of a 13.9 ms frame at 72 Hz.
        var clock = new FakeClock(default);
        var frames = new FakeFrames
        {
            WaitedForAFrameInFlight = TimeSpan.FromMicroseconds(100),
            WaitedForTheWindowsNextImage = TimeSpan.FromMicroseconds(200),
        };
        var pass = frames.Pass(clock, beforeTheFrame: () => clock.Advance(400 - 1));
        var times = new long[1];
        pass.TimeTheCpuFrame(new long[1]);

        pass.Tick(0);
        pass.Collect(times, times.Length, final: true);

        Assert.Multiple(() =>
        {
            Assert.That(pass.Slowest.CpuFrameTime, Is.EqualTo(TimeSpan.FromMicroseconds(400)));
            Assert.That(pass.Slowest.CpuFrameLessItsWaits, Is.EqualTo(TimeSpan.FromMicroseconds(100)));
            Assert.That(pass.WaitedForTheWindowsNextImage, Is.EqualTo(TimeSpan.FromMicroseconds(200)));
            Assert.That(times[0], Is.EqualTo(TimeSpan.FromMicroseconds(100).Ticks));
        });
    }

    [Test]
    public void Collect_FramesHeldInsideTheirSubmission_TimesTheEnginesOwnFrameWithThatSpanLeftOut()
    {
        // In a visible window the display's pacing blocks inside the submission on every frame the renderer's
        // own wait for a slot did not absorb first: the frame reads no wait at all and the whole refresh as
        // engine work. A frame of 400 us that spent 300 of them inside its submission did 100 us of the
        // engine's own work (work/moment-report-frame/progress.md, T6).
        var clock = new FakeClock(default);
        var frames = new FakeFrames { SpentInsideTheSubmission = TimeSpan.FromMicroseconds(300) };
        var pass = frames.Pass(clock, beforeTheFrame: () => clock.Advance(400 - 1));
        var times = new long[1];
        pass.TimeTheCpuFrame(new long[1]);

        pass.Tick(0);
        pass.Collect(times, times.Length, final: true);

        Assert.Multiple(() =>
        {
            Assert.That(pass.Slowest.CpuFrameTime, Is.EqualTo(TimeSpan.FromMicroseconds(400)));
            Assert.That(pass.Slowest.CpuFrameLessItsWaits, Is.EqualTo(TimeSpan.FromMicroseconds(100)));
            Assert.That(times[0], Is.EqualTo(TimeSpan.FromMicroseconds(100).Ticks));
        });
    }
}

// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.DevTools.Tests;

/// <summary>
/// The tools' time controls over a host with no window and a run of nothing but ticks behind it: every
/// advance is taken and the clock moves only when a test moves it, so the tick a control answers is the one
/// the host's own speed and step controls left the run at and nothing else could have moved it. A control is
/// queued and never waited on, so every test here takes the answer where a frame would
/// (<see cref="TimeControls.ReadWhatTheRunAnswered"/>).
/// </summary>
[NonParallelizable]
public class TimeControlsTests
{
    [Test]
    public void PauseStepAndResume_EachAnswerTheTickTheRunWasLeftAt()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = HostOfCountedTicks.Started(log, new HeldClock());
        var controls = new TimeControls(host);

        var held = TheBoundaryAnswered(controls, controls.Pause());
        var first = TheBoundaryAnswered(controls, controls.StepOneTick());
        var second = TheBoundaryAnswered(controls, controls.StepOneTick());
        var released = TheBoundaryAnswered(controls, controls.Resume());
        var goingOn = controls.Paused;
        var heldAgain = TheBoundaryAnswered(controls, controls.Pause());

        Assert.Multiple(() =>
        {
            Assert.That(held, Is.Zero);
            Assert.That(first, Is.EqualTo(1));
            Assert.That(second, Is.EqualTo(2));
            Assert.That(released, Is.EqualTo(2), "the run went on from somewhere other than the tick it was held at");
            Assert.That(goingOn, Is.False);
            Assert.That(heldAgain, Is.EqualTo(2));
            Assert.That(controls.Paused, Is.True);
        });
    }

    [Test]
    public void Pause_Queued_LeavesTheRunOwingAnAnswerAndTakesItOnlyWhenItIsRead()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = HostOfCountedTicks.Started(log, new HeldClock());
        var controls = new TimeControls(host);

        var asked = controls.Pause();

        Assert.Multiple(() =>
        {
            Assert.That(asked, Is.True, "the run was asked to hold");
            Assert.That(controls.Waiting, Is.True, "the control was queued and not waited on");
            Assert.That(controls.Paused, Is.False, "the run was held before it had answered");
        });
        Assert.That(TheBoundaryAnswered(controls, asked), Is.Zero);
        Assert.That(controls.Waiting, Is.False);
    }

    [Test]
    public void Pause_WhileTheRunStillOwesAnAnswer_AsksItNothingMore()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = HostOfCountedTicks.Started(log, new HeldClock());
        var controls = new TimeControls(host);
        controls.Pause();

        var askedAgain = controls.Pause();

        Assert.Multiple(() =>
        {
            Assert.That(askedAgain, Is.False, "a second control was queued while the first was unanswered");
            Assert.That(controls.Waiting, Is.True);
        });
    }

    [Test]
    public void StepOneTick_RunsExactlyOneTick_AndLeavesTheRunHeldThroughTheTimeThatFollows()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var clock = new HeldClock();
        using var host = HostOfCountedTicks.Started(log, clock);
        var controls = new TimeControls(host);
        TheBoundaryAnswered(controls, controls.Pause());

        var stepped = TheBoundaryAnswered(controls, controls.StepOneTick());

        clock.Add(TimeSpan.FromSeconds(5));
        var stillHeldAt = TheBoundaryAnswered(controls, controls.Pause());
        Assert.Multiple(() =>
        {
            Assert.That(stepped, Is.EqualTo(1));
            Assert.That(controls.Paused, Is.True);
            Assert.That(stillHeldAt, Is.EqualTo(1), "the five seconds that passed ran a tick of their own");
            Assert.That(host.Tick, Is.EqualTo(1));
        });
    }

    // Every speed with the interval between ticks it means, which is what the host's own schedule is held to
    // once the run is let go. The fastest is 12.5 ms, which no whole number of milliseconds is.
    [TestCase(1, 200.0)]
    [TestCase(2, 100.0)]
    [TestCase(3, 50.0)]
    [TestCase(4, 25.0)]
    [TestCase(5, 12.5)]
    public void ChangeSpeedTo_WhileHeld_LeavesTheRunHeld_AndPacesItAtThatSpeedOnceItGoesOn(
        int speed, double millisecondsATick)
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var clock = new HeldClock();
        using var host = HostOfCountedTicks.Started(log, clock);
        var controls = new TimeControls(host);
        var interval = TimeSpan.FromMilliseconds(millisecondsATick);
        TheBoundaryAnswered(controls, controls.Pause());

        var asked = controls.ChangeSpeedTo(speed);

        var stillHeldAt = TheBoundaryAnswered(controls, controls.Pause());
        Assert.Multiple(() =>
        {
            Assert.That(asked, Is.False, "a held run was asked something for a speed it takes when it goes on");
            Assert.That(controls.Speed, Is.EqualTo(speed));
            Assert.That(controls.TicksPerSecond, Is.EqualTo((int)(1000 / millisecondsATick)));
            Assert.That(controls.Paused, Is.True);
            Assert.That(stillHeldAt, Is.Zero, "changing the speed ran a tick");
        });
        Assert.That(TheBoundaryAnswered(controls, controls.Resume()), Is.Zero);
        clock.Add(interval - TimeSpan.FromTicks(1));
        clock.Settle();
        Assert.That(host.Tick, Is.Zero, "a tick ran before the speed's own interval was up");
        clock.Add(TimeSpan.FromTicks(1));
        clock.Settle();
        Assert.That(host.Tick, Is.EqualTo(1));
    }

    // Over a clock that really runs, which is the only clock this can be shown on: on a held clock a running
    // host reaches no tick either, so a speed that let the run go would look exactly like one that did not
    // (work/m5-devtools-console/plan.json, T12).
    [Test]
    public void ChangeSpeedTo_WhileHeldOverAClockThatRuns_RunsNoTickAndLeavesTheRunHeld()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = HostOfCountedTicks.Started(log, TimeProvider.System);
        var controls = new TimeControls(host);
        var heldAt = TheBoundaryAnswered(controls, controls.Pause());

        controls.ChangeSpeedTo(TimeControls.FastestSpeed);

        // A tenth of a second, which at the fastest speed is eight of its ticks: a run let go by the speed
        // change cannot stay where it was for that long.
        Assert.That(
            SpinWait.SpinUntil(() => host.Tick > heldAt, TimeSpan.FromMilliseconds(100)),
            Is.False,
            "the run reached a tick past the one it was held at");
        Assert.Multiple(() =>
        {
            Assert.That(controls.Paused, Is.True, "the run was let go by a speed change");
            Assert.That(controls.Speed, Is.EqualTo(TimeControls.FastestSpeed));
            Assert.That(host.Tick, Is.EqualTo(heldAt));
        });
    }

    [TestCase(0)]
    [TestCase(6)]
    public void ChangeSpeedTo_OutsideTheSpeedsTheToolsOffer_IsRefusedAndChangesNothing(int speed)
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = HostOfCountedTicks.Started(log, new HeldClock());
        var controls = new TimeControls(host);
        TheBoundaryAnswered(controls, controls.Pause());

        var refused = Assert.Throws<ArgumentOutOfRangeException>(() => controls.ChangeSpeedTo(speed));

        var stillHeldAt = TheBoundaryAnswered(controls, controls.Pause());
        Assert.Multiple(() =>
        {
            Assert.That(refused!.Message, Does.Contain(speed.ToString(CultureInfo.InvariantCulture)));
            Assert.That(refused.Message, Does.Contain("1 to 5"));
            Assert.That(controls.Speed, Is.EqualTo(TimeControls.NormalSpeed));
            Assert.That(stillHeldAt, Is.Zero);
        });
    }

    [Test]
    public void StepOneTick_OfARunThatIsNotHeld_IsRefusedWithTheReason()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = HostOfCountedTicks.Started(log, new HeldClock());
        var controls = new TimeControls(host);

        var refused = Assert.Throws<InvalidOperationException>(() => controls.StepOneTick());

        Assert.That(refused!.Message, Does.Contain("not paused"));
    }

    // The boundary a queued control was answered at, read where a frame reads it: the control itself leaves
    // at once, so a test that wants its answer asks for it until the simulation thread has written one.
    private static long TheBoundaryAnswered(TimeControls controls, bool asked)
    {
        Assert.That(asked, Is.True, "the run was asked for the control");
        Assert.That(
            SpinWait.SpinUntil(controls.ReadWhatTheRunAnswered, 60_000),
            Is.True,
            "the run answered the control that was queued");
        return controls.AnsweredAt;
    }
}

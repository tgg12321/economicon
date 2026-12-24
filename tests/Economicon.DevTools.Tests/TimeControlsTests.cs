// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Host;
using Economicon.Render;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.DevTools.Tests;

/// <summary>
/// The tools' time controls over a host with no window and a run of nothing but ticks behind it: every
/// advance is taken and the clock moves only when a test moves it, so the tick a control answers is the one
/// the host's own speed and step controls left the run at and nothing else could have moved it.
/// </summary>
[NonParallelizable]
public class TimeControlsTests
{
    [Test]
    public void PauseStepAndResume_EachAnswerTheTickTheRunWasLeftAt()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = AHostOfCountedTicks(log, new HeldClock());
        var controls = new TimeControls(host);

        var held = controls.Pause();
        var first = controls.StepOneTick();
        var second = controls.StepOneTick();
        var released = controls.Resume();
        var goingOn = controls.Paused;
        var heldAgain = controls.Pause();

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
    public void StepOneTick_RunsExactlyOneTick_AndLeavesTheRunHeldThroughTheTimeThatFollows()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var clock = new HeldClock();
        using var host = AHostOfCountedTicks(log, clock);
        var controls = new TimeControls(host);
        controls.Pause();

        var stepped = controls.StepOneTick();

        clock.Add(TimeSpan.FromSeconds(5));
        var stillHeldAt = controls.Pause();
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
        using var host = AHostOfCountedTicks(log, clock);
        var controls = new TimeControls(host);
        var interval = TimeSpan.FromMilliseconds(millisecondsATick);
        controls.Pause();

        controls.ChangeSpeedTo(speed);

        var stillHeldAt = controls.Pause();
        Assert.Multiple(() =>
        {
            Assert.That(controls.Speed, Is.EqualTo(speed));
            Assert.That(controls.TicksPerSecond, Is.EqualTo((int)(1000 / millisecondsATick)));
            Assert.That(controls.Paused, Is.True);
            Assert.That(stillHeldAt, Is.Zero, "changing the speed ran a tick");
        });
        Assert.That(controls.Resume(), Is.Zero);
        clock.Add(interval - TimeSpan.FromTicks(1));
        clock.Settle();
        Assert.That(host.Tick, Is.Zero, "a tick ran before the speed's own interval was up");
        clock.Add(TimeSpan.FromTicks(1));
        clock.Settle();
        Assert.That(host.Tick, Is.EqualTo(1));
    }

    [TestCase(0)]
    [TestCase(6)]
    public void ChangeSpeedTo_OutsideTheSpeedsTheToolsOffer_IsRefusedAndChangesNothing(int speed)
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = AHostOfCountedTicks(log, new HeldClock());
        var controls = new TimeControls(host);
        controls.Pause();

        var refused = Assert.Throws<ArgumentOutOfRangeException>(() => controls.ChangeSpeedTo(speed));

        var stillHeldAt = controls.Pause();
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
        using var host = AHostOfCountedTicks(log, new HeldClock());
        var controls = new TimeControls(host);

        var refused = Assert.Throws<InvalidOperationException>(() => controls.StepOneTick());

        Assert.That(refused!.Message, Does.Contain("not paused"));
    }

    // A host with no window and a run of nothing but ticks: every advance is taken, so the tick the host
    // publishes is the number of advances its own schedule asked for and nothing a world decided.
    private static GameHost AHostOfCountedTicks(JsonLinesLog log, HeldClock clock)
    {
        var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        try
        {
            var ticks = new CountedTicks();
            host.StartSimulation(
                1, 4, 1,
                _ => new SessionPort(ticks.Advance, static (_, _, _) => 0, () => ticks.Tick, static () => 0ul),
                clock);
            return host;
        }
        catch
        {
            host.Dispose();
            throw;
        }
    }

    private sealed class CountedTicks
    {
        private long _tick;

        internal long Tick => Volatile.Read(ref _tick);

        internal bool Advance()
        {
            Interlocked.Increment(ref _tick);
            return true;
        }
    }

    /// <summary>
    /// A clock that moves only when a test moves it, so no tick runs on its own. <see cref="Settle"/> waits
    /// until the simulation thread has read it again, which is what tells a test that the thread has seen
    /// the time that passed.
    /// </summary>
    private sealed class HeldClock : TimeProvider
    {
        private long _now;
        private int _reads;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp()
        {
            var now = Volatile.Read(ref _now);
            Interlocked.Increment(ref _reads);
            return now;
        }

        internal void Add(TimeSpan passed) => Interlocked.Add(ref _now, passed.Ticks);

        internal void Settle()
        {
            var reads = Volatile.Read(ref _reads);
            Assert.That(SpinWait.SpinUntil(() => Volatile.Read(ref _reads) >= reads + 4, 2000), Is.True);
        }
    }
}

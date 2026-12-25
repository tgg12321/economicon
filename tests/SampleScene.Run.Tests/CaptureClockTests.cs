// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Samples;
using NUnit.Framework;

namespace SampleScene.Run.Tests;

/// <summary>
/// The clock a capture gives the simulation: it decides which tick the captured picture shows. The sample's
/// own simulation thread is the only reader, so these tests drive it the way that thread does, by asking for
/// the time while the session's next tick moves.
/// </summary>
[TestFixture]
public sealed class CaptureClockTests
{
    // Long enough to measure against a real clock on a busy machine, short enough for the fast tier.
    private static readonly TimeSpan AStretch = TimeSpan.FromMilliseconds(50);

    [Test]
    public void GetTimestamp_WhileTheNextTickIsTheTarget_MovesOnByAWholeInterval()
    {
        var nextTick = 0L;
        var clock = new CaptureClock(2);
        clock.Follows(() => nextTick);

        var first = clock.GetTimestamp();
        nextTick = 2;
        var second = clock.GetTimestamp();

        Assert.That(clock.GetElapsedTime(first, second), Is.GreaterThanOrEqualTo(TimeSpan.FromSeconds(1)));
    }

    [Test]
    public void GetTimestamp_OnceTheNextTickIsPastTheTarget_StopsMoving()
    {
        var nextTick = 0L;
        var clock = new CaptureClock(2);
        clock.Follows(() => nextTick);
        clock.GetTimestamp();
        nextTick = 3;

        var frozen = clock.GetTimestamp();

        Assert.That(clock.GetTimestamp(), Is.EqualTo(frozen));
    }

    [Test]
    public void GetTimestamp_OnceTheRunIsHandedBackToRealTime_FollowsTheRealClock()
    {
        var clock = new CaptureClock(2);
        clock.Follows(() => 3);
        clock.GetTimestamp();
        clock.RunsOnRealTime();

        var real = Stopwatch.StartNew();
        var first = clock.GetTimestamp();
        var moved = SpinWait.SpinUntil(
            () => clock.GetElapsedTime(first, clock.GetTimestamp()) >= AStretch, TimeSpan.FromSeconds(5));
        var actually = real.Elapsed;

        Assert.Multiple(() =>
        {
            // Held and past its target, this clock stands still, so the stretch would never be reached.
            Assert.That(moved, Is.True, "time went on");

            // And a held clock that still moved would cover the stretch in one jump, in no real time at all.
            // No upper bound: a busy PC may keep this thread from looking for longer than any stretch.
            Assert.That(actually, Is.GreaterThanOrEqualTo(AStretch));
        });
    }

    [Test]
    public void GetTimestamp_OnceTheRunIsHandedBackToRealTime_GoesOnFromWhereTheHoldLeftIt()
    {
        var nextTick = 0L;
        var clock = new CaptureClock(2);
        clock.Follows(() => nextTick);
        var held = clock.GetTimestamp();
        nextTick = 3;

        clock.RunsOnRealTime();

        Assert.That(clock.GetTimestamp(), Is.GreaterThanOrEqualTo(held), "time never runs backwards");
    }

    [Test]
    public void GetTimestamp_BeforeItFollowsASession_StillMoves()
    {
        var clock = new CaptureClock(2);

        var first = clock.GetTimestamp();

        Assert.That(clock.GetTimestamp(), Is.GreaterThan(first));
    }
}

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
    // Many of the milliseconds the clock counts in, and short enough for the fast tier.
    private static readonly TimeSpan AStretch = TimeSpan.FromMilliseconds(50);

    // What the clock counts in.
    private static readonly TimeSpan AMillisecond = TimeSpan.FromMilliseconds(1);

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

        // Each reading of this clock is taken between two of the real one, so however long a busy machine
        // holds this thread up between any two lines, the stretch this clock measured lies between the
        // shortest and the longest the real one can say it was.
        var beforeFirst = Stopwatch.GetTimestamp();
        var first = clock.GetTimestamp();
        var afterFirst = Stopwatch.GetTimestamp();
        SpinWait.SpinUntil(() => Stopwatch.GetElapsedTime(afterFirst) >= AStretch);
        var beforeSecond = Stopwatch.GetTimestamp();
        var second = clock.GetTimestamp();
        var afterSecond = Stopwatch.GetTimestamp();

        // Two readings in whole milliseconds put the time between them out by less than one.
        var shortest = Stopwatch.GetElapsedTime(afterFirst, beforeSecond) - AMillisecond;
        var longest = Stopwatch.GetElapsedTime(beforeFirst, afterSecond) + AMillisecond;
        Assert.That(clock.GetElapsedTime(first, second), Is.InRange(shortest, longest));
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

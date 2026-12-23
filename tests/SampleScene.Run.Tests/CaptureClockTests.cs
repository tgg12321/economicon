// SPDX-License-Identifier: AGPL-3.0-only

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
    public void GetTimestamp_BeforeItFollowsASession_StillMoves()
    {
        var clock = new CaptureClock(2);

        var first = clock.GetTimestamp();

        Assert.That(clock.GetTimestamp(), Is.GreaterThan(first));
    }
}

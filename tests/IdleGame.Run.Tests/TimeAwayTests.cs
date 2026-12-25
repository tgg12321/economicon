// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace IdleGame.Run.Tests;

/// <summary>
/// Turning the time a game was put down for into a number of ticks to run: the arithmetic the game does
/// outside its simulation, on the wall clock it is never allowed to read inside one. The cap bounds what a
/// long absence costs a player at load, and a clock standing before the save's own time gives nothing.
/// </summary>
[TestFixture]
internal sealed class TimeAwayTests
{
    /// <summary>When the save under test was written, which every case here measures from.</summary>
    private static readonly DateTimeOffset SavedAt = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public void Since_ASaveWrittenAMinuteAgo_CountsAMinuteOfTicks()
    {
        var away = TimeAway.Since(SavedAt, SavedAt.AddMinutes(1), TimeAway.DefaultCapSeconds);

        Assert.Multiple(() =>
        {
            Assert.That(away.Away, Is.EqualTo(TimeSpan.FromMinutes(1)));
            Assert.That(away.TicksMissed, Is.EqualTo(60 * TimeAway.TicksPerSecond));
        });
    }

    /// <summary>
    /// Part of a tick is not a tick: the ticks run are the whole ones the time away holds, so the rest of
    /// that second is not rounded up into a tick the player was never away for.
    /// </summary>
    [Test]
    public void Since_ASaveWrittenPartOfATickAgo_CountsTheWholeTicksOnly()
    {
        var away = TimeAway.Since(SavedAt, SavedAt.AddMilliseconds(149), TimeAway.DefaultCapSeconds);

        Assert.That(away.TicksMissed, Is.EqualTo(2), "a tick is 50 ms at 20 ticks a second");
    }

    /// <summary>
    /// Time away past the cap counts the cap's ticks and no more, so an absence of a week costs a player the
    /// same wait at load as an absence of the cap itself.
    /// </summary>
    [Test]
    public void Since_ASaveWrittenLongerAgoThanTheCap_CountsTheCapsTicksAndNoMore()
    {
        var away = TimeAway.Since(SavedAt, SavedAt.AddDays(7), capSeconds: 90);

        Assert.Multiple(() =>
        {
            Assert.That(away.TicksMissed, Is.EqualTo(90 * TimeAway.TicksPerSecond));
            Assert.That(away.Away, Is.EqualTo(TimeSpan.FromDays(7)), "what the clock really said is still reported");
        });
    }

    /// <summary>
    /// A clock standing before the save's own time runs nothing. A player who put his clock back, a machine
    /// whose time was corrected, or a save copied from one with a clock ahead would otherwise be read as a
    /// negative absence, and a negative number of ticks is refused by the catch-up outright.
    /// </summary>
    [Test]
    public void Since_AClockStandingBeforeTheSavesOwnTime_CountsNothing(
        [Values(-1, -60, -86_400)] int secondsBack)
    {
        var away = TimeAway.Since(SavedAt, SavedAt.AddSeconds(secondsBack), TimeAway.DefaultCapSeconds);

        Assert.Multiple(() =>
        {
            Assert.That(away.TicksMissed, Is.Zero);
            Assert.That(away.Away, Is.EqualTo(TimeSpan.Zero));
        });
    }

    /// <summary>A save written at this very moment has missed nothing.</summary>
    [Test]
    public void Since_ASaveWrittenNow_CountsNothing()
    {
        var away = TimeAway.Since(SavedAt, SavedAt, TimeAway.DefaultCapSeconds);

        Assert.That(away.TicksMissed, Is.Zero);
    }

    /// <summary>A cap of no time at all is a game that carries nothing on, which is a run with no catch-up.</summary>
    [Test]
    public void Since_WithNoCapAtAll_CountsNothing()
    {
        var away = TimeAway.Since(SavedAt, SavedAt.AddHours(1), capSeconds: 0);

        Assert.That(away.TicksMissed, Is.Zero);
    }

    [Test]
    public void Since_WithACapOfLessThanNoTime_IsRefused()
    {
        Assert.That(
            () => TimeAway.Since(SavedAt, SavedAt.AddHours(1), capSeconds: -1),
            Throws.InstanceOf<ArgumentOutOfRangeException>());
    }
}

// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace IdleGame.Tests;

/// <summary>
/// Catching a game up on the time it was away: the ticks it missed run in bounded slices, never one tick
/// more than it missed, reporting what is done after each slice, and landing on the state playing those
/// ticks live lands on.
/// </summary>
[TestFixture]
internal sealed class IdleCatchUpTests
{
    // Eight hours at the rate this game plays at: the absence the epic budgets catching up at.
    private const int EightHoursOfTicks = 8 * 60 * 60 * CatchUp.TicksPerSecond;

    [Test]
    public void RunOneSlice_UntilNothingIsLeft_RunsNoMoreTicksThanWereMissed()
    {
        using var game = AGame();

        var catchUp = new CatchUp(game.World, ticksMissed: 10, ticksPerSlice: 4);
        while (catchUp.RunOneSlice())
        {
            // Slice by slice until the catch-up says there is nothing left to catch up on.
        }

        Assert.Multiple(() =>
        {
            Assert.That(game.World.Tick, Is.EqualTo(10));
            Assert.That(catchUp.Progress, Is.EqualTo(new CatchUpProgress(10, 10, 3)));
        });
    }

    [Test]
    public void RunOneSlice_OfOneSlice_RunsNoMoreTicksThanTheSliceHolds()
    {
        using var game = AGame();

        var catchUp = new CatchUp(game.World, ticksMissed: 10, ticksPerSlice: 4);
        var more = catchUp.RunOneSlice();

        Assert.Multiple(() =>
        {
            Assert.That(more, Is.True);
            Assert.That(game.World.Tick, Is.EqualTo(4));
            Assert.That(catchUp.Progress, Is.EqualTo(new CatchUpProgress(4, 10, 1)));
        });
    }

    [Test]
    public void RunOneSlice_WithNoTicksMissed_RunsNothing()
    {
        using var game = AGame();

        var catchUp = new CatchUp(game.World, ticksMissed: 0, ticksPerSlice: 4);

        Assert.Multiple(() =>
        {
            Assert.That(catchUp.RunOneSlice(), Is.False);
            Assert.That(game.World.Tick, Is.EqualTo(0));
            Assert.That(catchUp.Progress, Is.EqualTo(new CatchUpProgress(0, 0, 0)));
        });
    }

    [Test]
    public void RunOneSlice_PastTheTicksMissed_RunsNothingMore()
    {
        using var game = AGame();

        var catchUp = new CatchUp(game.World, ticksMissed: 4, ticksPerSlice: 4);
        catchUp.RunOneSlice();

        Assert.Multiple(() =>
        {
            Assert.That(catchUp.RunOneSlice(), Is.False);
            Assert.That(game.World.Tick, Is.EqualTo(4));
            Assert.That(catchUp.Progress, Is.EqualTo(new CatchUpProgress(4, 4, 1)));
        });
    }

    [Test]
    public void CatchUp_OfTheTicksMissed_GivesTheSameHashAsPlayingThemLive()
    {
        using var live = AGame();
        live.Advance(10);

        using var away = AGame();
        CatchUpOf(away, ticksMissed: 10, ticksPerSlice: 4);

        Assert.That(away.World.FinalStateHash(), Is.EqualTo(live.World.FinalStateHash()));
    }

    // 576,000 ticks of a normal game, twice over: the absence itself, which is far past the fast tier.
    [Test]
    [Category("Slow")]
    public void CatchUp_OfEightHoursAwayInANormalGame_GivesTheSameHashAsPlayingThoseTicksLive()
    {
        using var live = ANormalGame();
        live.Advance(EightHoursOfTicks);

        using var away = ANormalGame();
        CatchUpOf(away, EightHoursOfTicks, CatchUp.TicksPerSlice);

        Assert.Multiple(() =>
        {
            Assert.That(away.World.Tick, Is.EqualTo(EightHoursOfTicks));
            Assert.That(away.World.FinalStateHash(), Is.EqualTo(live.World.FinalStateHash()));
        });
    }

    [Test]
    public void CatchUp_WhateverOneSliceHolds_GivesTheSameHash()
    {
        Assert.That(HashAfterCatchingUp(ticksPerSlice: 1), Is.EqualTo(HashAfterCatchingUp(ticksPerSlice: 7)));
    }

    [Test]
    public void RunOneSlice_ReportsWhatIsDone_WhereTheCliReadsIt()
    {
        using var game = AGame();

        CatchUpOf(game, ticksMissed: 10, ticksPerSlice: 4);

        Assert.Multiple(() =>
        {
            Assert.That(game.Metric("idle:catch-up.ticks-done"), Is.EqualTo(10));
            Assert.That(game.Metric("idle:catch-up.slices-done"), Is.EqualTo(3));
        });
    }

    [Test]
    public void CatchUp_OfASliceHoldingNoTicks_IsRefused([Values(-1, 0)] int ticksPerSlice)
    {
        using var game = AGame();

        Assert.That(
            () => new CatchUp(game.World, ticksMissed: 1, ticksPerSlice),
            Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void CatchUp_OfFewerTicksThanNone_IsRefused()
    {
        using var game = AGame();

        Assert.That(
            () => new CatchUp(game.World, ticksMissed: -1, ticksPerSlice: 4),
            Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    private static IdleWorld AGame() => new(IdleWorld.Content());

    // The size the benchmark measures a catch-up at: the thousand workshops the epic calls a normal game
    // (work/m7-sample-game/goal.md, *Performance*).
    private static IdleWorld ANormalGame() =>
        new(IdleWorld.Content(IdleWorld.Pack("many")), mostLiveEntityIds: 1_024);

    private static void CatchUpOf(IdleWorld game, long ticksMissed, int ticksPerSlice)
    {
        var catchUp = new CatchUp(game.World, ticksMissed, ticksPerSlice);
        while (catchUp.RunOneSlice())
        {
            // Every slice the catch-up has left.
        }
    }

    private static ulong HashAfterCatchingUp(int ticksPerSlice)
    {
        using var game = AGame();
        CatchUpOf(game, ticksMissed: 21, ticksPerSlice);
        return game.World.FinalStateHash();
    }
}

// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using NUnit.Framework;

namespace Economicon.Session.Tests;

/// <summary>
/// What a session does while a tick's turn has not arrived: it runs no tick, says which tick it waits on, and
/// returns, so a host can show the wait, take a command and come back (design section 8). Once the turn is
/// delivered the tick runs, and the run is the run it would have been with no wait at all.
/// </summary>
public class PlaySessionWaitingTests
{
    private const int Slots = 2;
    private const int TicksRun = 11;
    private const long OneAmount = 7;

    // The ledger of a world no command reached: what the run under the holds must not read back as.
    private static readonly long[] NothingPosted = new long[OrdersModule.Rows];

    [Test]
    public void WaitingOnTurnForTick_BeforeTheSessionHasPolledForATurn_IsMinusOne()
    {
        using var host = new WorldHost();
        var session = Plays.Loopback(host.Build(new OrdersModule()));

        Assert.That(session.WaitingOnTurnForTick, Is.EqualTo(-1));
    }

    [Test]
    public void TryAdvance_WhileTheTurnForItsTickIsHeldBack_RunsNothingAndWaitsOnThatTick()
    {
        using var host = new WorldHost();
        var world = host.Build(new OrdersModule());
        var held = new HeldTransport(Plays.Network().PeerAt(0));
        var session = Plays.Builder(world, held, Slots).Build();
        held.HoldsTheTurn = true;

        var firstPoll = session.TryAdvance();
        var secondPoll = session.TryAdvance();

        Assert.Multiple(() =>
        {
            Assert.That(firstPoll, Is.False);
            Assert.That(secondPoll, Is.False);
            Assert.That(session.WaitingOnTurnForTick, Is.Zero);

            // It returned rather than waiting on the turn, and the world is where it was.
            Assert.That(session.Tick, Is.Zero);
            Assert.That(world.HashTrail.Count, Is.Zero);
        });
    }

    [Test]
    public void TryAdvance_OnceTheHeldTurnIsDelivered_RunsTheTickAndWaitsOnNothing()
    {
        using var host = new WorldHost();
        var world = host.Build(new OrdersModule());
        var held = new HeldTransport(Plays.Network().PeerAt(0));
        var session = Plays.Builder(world, held, Slots).Build();
        held.HoldsTheTurn = true;
        session.TryAdvance();

        held.HoldsTheTurn = false;
        var ran = session.TryAdvance();

        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.True);
            Assert.That(session.WaitingOnTurnForTick, Is.EqualTo(-1));
            Assert.That(session.Tick, Is.EqualTo(1));
        });
    }

    [Test]
    public void TryAdvance_WithEveryTurnHeldBackOnce_LeavesTheTrailOfTheSameRunWithNoHold()
    {
        // One host a world: a metric sampler holds the series of one world (Economicon.Core's MetricSampler).
        using var heldHost = new WorldHost();
        using var freeHost = new WorldHost();
        var heldOrders = new OrdersModule();
        var freeOrders = new OrdersModule();
        var heldWorld = heldHost.Build(heldOrders);
        var freeWorld = freeHost.Build(freeOrders);
        var held = new HeldTransport(Plays.Network().PeerAt(0));

        RunHoldingEveryTurnOnce(Plays.Builder(heldWorld, held, Slots).Build(), held);
        RunWithNoHold(Plays.Loopback(freeWorld, Slots));

        Assert.Multiple(() =>
        {
            Assert.That(Plays.TrailOf(heldWorld), Is.EqualTo(Plays.TrailOf(freeWorld)));
            Assert.That(heldOrders.Amount, Is.EqualTo(freeOrders.Amount));

            // The commands reached the ledger, so the trail the two runs agree on is a trail of ticks that
            // did something and not of two runs that both did nothing.
            Assert.That(heldOrders.Amount, Is.Not.EqualTo(NothingPosted));
        });
    }

    [Test]
    public void Submit_WhileTheSessionWaitsOnATurnItHasGathered_HasTheCommandAppliedInTheNextTick()
    {
        using var host = new WorldHost();
        var orders = new OrdersModule();
        var held = new HeldTransport(Plays.Network().PeerAt(0));
        var session = Plays.Builder(host.Build(orders), held, Slots).Build();
        held.HoldsTheTurn = true;

        // The turn for tick 0 is gathered here and held back, so the tick the turn delay points at is gone.
        session.TryAdvance();

        Plays.Post(session, slot: 0, row: 0, amount: OneAmount);
        held.HoldsTheTurn = false;
        Plays.Run(session, 2);

        Assert.Multiple(() =>
        {
            Assert.That(orders.Amount[0], Is.EqualTo(OneAmount));
            Assert.That(orders.Ticks[0], Is.EqualTo(1));
        });
    }

    // Each tick: that tick's command, a poll that finds the turn held back, and a poll that runs the tick.
    private static void RunHoldingEveryTurnOnce(PlaySession session, HeldTransport held)
    {
        for (var tick = 0; tick < TicksRun; tick++)
        {
            PostFor(session, tick);
            held.HoldsTheTurn = true;
            Refuse(session.TryAdvance(), tick, "ran its tick while the turn was held back");
            Refuse(session.WaitingOnTurnForTick != tick, tick, "did not say which turn it waits on");
            held.HoldsTheTurn = false;
            Refuse(!session.TryAdvance(), tick, "did not run its tick once the turn was delivered");
        }
    }

    private static void RunWithNoHold(PlaySession session)
    {
        for (var tick = 0; tick < TicksRun; tick++)
        {
            PostFor(session, tick);
            Plays.Run(session, 1);
        }
    }

    // One command a tick, from the slots in turn, with the tick's own digit as the amount.
    private static void PostFor(PlaySession session, int tick) =>
        Plays.Post(session, tick % Slots, row: tick % OrdersModule.Rows, amount: (tick % 9) + 1);

    // Thrown rather than asserted: the holds are the setup of the comparison that follows, and a run that did
    // not hold, or did not go on once the turn came, would make that comparison say nothing.
    private static void Refuse(bool wrong, int tick, string what)
    {
        if (wrong)
        {
            throw new InvalidOperationException(
                string.Create(CultureInfo.InvariantCulture, $"At tick {tick} the session {what}."));
        }
    }
}

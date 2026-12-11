// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Persistence;
using NUnit.Framework;

namespace Economicon.Session.Tests;

/// <summary>
/// The command path of a one-player session over loopback: a command gets its slot, its slot's next sequence
/// number and a target tick, crosses the transport as bytes to the ordering peer, comes back inside that
/// tick's turn, and reaches the world through its command queue (design section 8).
/// </summary>
public class PlaySessionTests
{
    private const int Slots = 3;
    private const int TicksRunFirst = 11;

    // Four commands for one tick, submitted in an order that is not (player slot, sequence): the slots and
    // the amounts in submit order, so (2,0) posts 1, (0,0) posts 2, (1,0) posts 3 and (0,1) posts 4.
    private static readonly int[] SubmittingSlots = [2, 0, 1, 0];
    private static readonly long[] SubmittedAmounts = [1, 2, 3, 4];

    // The amounts as decimal digits in (player slot, sequence) order: 2, then 4, then 3, then 1.
    private const long InSlotThenSequenceOrder = 2431;

    // The kind byte, the tick and a count of 0 (work/m2-play-sessions/progress.md, T1).
    private static readonly string[] TheEmptyTurnForTickZero =
        ["turn for tick 0 with 0 commands in 13 bytes"];

    // Two commands of each of two slots, each slot's second behind the other slot's first.
    private static readonly int[] SlotsThatSubmitInTurn = [1, 0, 0, 1];

    // Each slot counts its own commands, and at a turn delay of 1 with no tick run yet all four target tick 0.
    private static readonly string[] EachSlotsOwnSequence =
    [
        "slot 1 tick 0 sequence 0",
        "slot 0 tick 0 sequence 0",
        "slot 0 tick 0 sequence 1",
        "slot 1 tick 0 sequence 1",
    ];

    [Test]
    public void TryAdvance_WithATicksCommandsSubmittedOutOfOrder_AppliesThemInPlayerSlotThenSequenceOrder()
    {
        using var host = new WorldHost();
        var orders = new OrdersModule();
        var world = host.Build(orders);
        var session = Plays.Loopback(world, Slots);

        PostAll(session);
        Plays.Run(session, 1);

        Assert.That(orders.Amount[0], Is.EqualTo(InSlotThenSequenceOrder));
    }

    [Test]
    public void Submit_OfCommandsFromTwoSlots_PutsEachSlotsOwnSequenceAndTheTargetTickOnTheWire()
    {
        using var host = new WorldHost();
        var network = Plays.Network(peerCount: 2);
        var session = Plays.Builder(host.Build(new OrdersModule()), network.PeerAt(1), Slots).Build();

        PostFromSlots(session, SlotsThatSubmitInTurn);

        Assert.That(Plays.CommandsSentTo(network.PeerAt(0)), Is.EqualTo(EachSlotsOwnSequence));
    }

    [Test]
    public void TryAdvance_OfAWorldWithNoCommands_LeavesTheTrailThatWorldLeavesAdvancedDirectly()
    {
        // One host a world: a metric sampler holds the series of one world (Economicon.Core's MetricSampler).
        using var advancedHost = new WorldHost();
        using var playedHost = new WorldHost();
        var advanced = advancedHost.Build(new OrdersModule());
        var played = playedHost.Build(new OrdersModule());
        var session = Plays.Loopback(played);

        AdvanceDirectly(advanced, TicksRunFirst);
        Plays.Run(session, TicksRunFirst);

        Assert.That(Plays.TrailOf(played), Is.EqualTo(Plays.TrailOf(advanced)));
    }

    [Test]
    public void TryAdvance_OfATickWithNoCommands_SendsThatTicksTurnAsAnEmptyMessage()
    {
        using var host = new WorldHost();
        var network = Plays.Network(peerCount: 2);
        var session = Plays.Builder(host.Build(new OrdersModule()), network.PeerAt(0), Slots).Build();

        Plays.Run(session, 1);

        // With nothing on the wire a peer could not tell "no commands this tick" from "the turn has not
        // arrived", so a tick with no commands is gated by an empty turn like any other.
        Assert.That(Plays.TurnsSentTo(network.PeerAt(1)), Is.EqualTo(TheEmptyTurnForTickZero));
    }

    [Test]
    public void NextSequenceFor_AfterTwoCommandsOfOneSlot_IsTwoForThatSlotAndZeroForTheOthers()
    {
        using var host = new WorldHost();
        var session = Plays.Loopback(host.Build(new OrdersModule()), Slots);

        Plays.Post(session, slot: 1, row: 0, amount: 1);
        Plays.Post(session, slot: 1, row: 0, amount: 2);

        Assert.Multiple(() =>
        {
            Assert.That(session.NextSequenceFor(0), Is.Zero);
            Assert.That(session.NextSequenceFor(1), Is.EqualTo(2));
            Assert.That(session.NextSequenceFor(2), Is.Zero);
        });
    }

    [Test]
    public void LastGatheredTurnTick_BeforeAnyTickHasRun_IsMinusOne()
    {
        using var host = new WorldHost();
        var session = Plays.Loopback(host.Build(new OrdersModule()));

        Assert.That(session.LastGatheredTurnTick, Is.EqualTo(-1));
    }

    [Test]
    public void LastGatheredTurnTick_AfterSomeTicksHaveRun_IsTheLastOfThem()
    {
        using var host = new WorldHost();
        var session = Plays.Loopback(host.Build(new OrdersModule()));

        Plays.Run(session, TicksRunFirst);

        Assert.Multiple(() =>
        {
            Assert.That(session.LastGatheredTurnTick, Is.EqualTo(TicksRunFirst - 1));
            Assert.That(session.Tick, Is.EqualTo(TicksRunFirst));
        });
    }

    // Every world of a run is played inside a session, and a world whose modules register no command type is
    // one of them: the engine's own benchmark worlds register none, and nothing about turns or ticks needs a
    // command type to exist.
    [Test]
    public void TryAdvance_OfASessionCarryingNoCommandType_RunsItsTicks()
    {
        using var host = new WorldHost();
        var world = host.Build();
        var session = Plays.Builder(world, Plays.Network().PeerAt(0), commandTypes: []).Build();

        Plays.Run(session, TicksRunFirst);

        Assert.Multiple(() =>
        {
            Assert.That(world.Tick, Is.EqualTo(TicksRunFirst));
            Assert.That(session.LastGatheredTurnTick, Is.EqualTo(TicksRunFirst - 1));
        });
    }

    // And its command log is a log of no commands: a header naming no type, which a reader takes.
    [Test]
    public void TryAdvance_OfASessionCarryingNoCommandTypeWithACommandLog_RecordsALogOfNoCommands()
    {
        using var host = new WorldHost();
        using var written = new MemoryStream();
        using var log = new CommandLogWriter(
            written, [], PlaySessionBuilder.DefaultCommandPayloadByteLimit,
            CommandLogWriter.DefaultBufferByteCapacity);
        var session = Plays.Builder(
            host.Build(), Plays.Network().PeerAt(0), commandTypes: [], commandLog: log).Build();

        Plays.Run(session, TicksRunFirst);
        log.Flush();

        Assert.Multiple(() =>
        {
            Assert.That(Plays.CommandsLoggedIn(written.ToArray()), Is.Empty);
            Assert.That(new CommandLogReader(written.ToArray()).CommandTypes, Is.Empty);

            // A log of no commands is not the same thing as no log at all, and a host can tell the two
            // apart: a run that records says so before a command has been submitted.
            Assert.That(session.RecordsCommands, Is.True);
        });
    }

    [Test]
    public void RecordsCommands_OfASessionBuiltWithNoCommandLog_IsFalse()
    {
        using var host = new WorldHost();

        var session = Plays.Loopback(host.Build(new OrdersModule()));

        Assert.That(session.RecordsCommands, Is.False);
    }

    private static void PostAll(PlaySession session)
    {
        for (var i = 0; i < SubmittingSlots.Length; i++)
        {
            Plays.Post(session, SubmittingSlots[i], row: 0, SubmittedAmounts[i]);
        }
    }

    private static void PostFromSlots(PlaySession session, int[] slots)
    {
        foreach (var slot in slots)
        {
            Plays.Post(session, slot, row: 0, amount: 1);
        }
    }

    private static void AdvanceDirectly(Sim.World world, int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            world.Advance();
        }
    }
}

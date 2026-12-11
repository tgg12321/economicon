// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Net;
using NUnit.Framework;

namespace Economicon.Session.Tests;

/// <summary>
/// What a session refuses: numbers no session can be built with, a command its host has no slot or no type
/// for, and a message a peer sent that no command of this session can say. A peer's message is untrusted
/// input, so it is a <see cref="ByteFormatException"/> and never anything else (design section 8).
/// </summary>
public class PlaySessionRefusalTests
{
    private const int Slots = 2;
    private const ulong NoTypesKey = 12_345;

    [Test]
    public void Build_WithNoPlayerSlot_SaysASessionHoldsOne()
    {
        using var host = new WorldHost();
        var builder = Plays.Builder(host.Build(new OrdersModule()), Plays.Network().PeerAt(0), slotCount: 0);

        Assert.That(
            builder.Build,
            Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message.Contains("at least one player slot"));
    }

    [Test]
    public void Build_WithATurnDelayUnderOneTick_SaysTheLeastIsTheNextTick()
    {
        using var host = new WorldHost();
        var builder = Plays.Builder(host.Build(new OrdersModule()), Plays.Network().PeerAt(0), turnDelay: 0);

        Assert.That(
            builder.Build,
            Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message.Contains("the next tick"));
    }

    [Test]
    public void Build_WithAnOrderingPeerTheNetworkDoesNotHave_SaysHowManyPeersItHas()
    {
        using var host = new WorldHost();
        var builder = Plays.Builder(
            host.Build(new OrdersModule()), Plays.Network(peerCount: 2).PeerAt(0), orderingPeer: 2);

        Assert.That(
            builder.Build,
            Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message.Contains("holds 2 peers"));
    }

    [Test]
    public void Build_WithOneCommandTypeListedTwice_SaysAMessageCouldNotSayWhichItIs()
    {
        using var host = new WorldHost();
        var builder = Plays.Builder(
            host.Build(new OrdersModule()),
            Plays.Network().PeerAt(0),
            commandTypes: [Plays.PostType, Plays.PostType]);

        Assert.That(
            builder.Build, Throws.InstanceOf<ArgumentException>().With.Message.Contains("have one key"));
    }

    [Test]
    public void Build_WithAPayloadLimitOverWhatOneMessageCarries_SaysBothSizes()
    {
        using var host = new WorldHost();
        var builder = Plays.Builder(
            host.Build(new OrdersModule()),
            Plays.Network().PeerAt(0),
            payloadByteLimit: PlaySessionBuilder.DefaultMessageByteLimit);

        Assert.That(
            builder.Build,
            Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message.Contains("over the 163853 bytes"));
    }

    [Test]
    public void Submit_FromASlotTheSessionDoesNotHold_IsRefused()
    {
        using var host = new WorldHost();
        var session = Plays.Loopback(host.Build(new OrdersModule()), Slots);

        Assert.That(
            () => Plays.Post(session, slot: Slots, row: 0, amount: 1),
            Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void Submit_OfACommandTypeTheSessionDoesNotCarry_NamesTheTypeAndTheOnesItCarries()
    {
        using var host = new WorldHost();
        var session = Plays.Loopback(host.Build(new OrdersModule()));

        Assert.That(
            () => session.Submit(0, new NamespacedId("play:unregistered"), Plays.PayloadOf(new Order(0, 1))),
            Throws.InstanceOf<ArgumentException>().With.Message
                .Contains("no command type 'play:unregistered'").And.Message.Contains(OrdersModule.Post));
    }

    // A session of a world that registers no command type carries none, so every command is refused, and the
    // refusal says so rather than naming an empty list of types.
    [Test]
    public void Submit_ToASessionCarryingNoCommandType_SaysItCarriesNone()
    {
        using var host = new WorldHost();
        var session = Plays.Builder(host.Build(), Plays.Network().PeerAt(0), commandTypes: []).Build();

        Assert.That(
            () => session.Submit(0, new NamespacedId(OrdersModule.Post), Plays.PayloadOf(new Order(0, 1))),
            Throws.InstanceOf<ArgumentException>().With.Message
                .Contains($"no command type '{OrdersModule.Post}'").And.Message.Contains("carries none"));
    }

    [Test]
    public void Submit_OfAPayloadOverTheLimit_NamesTheSizeAndTheLimit()
    {
        using var host = new WorldHost();
        var session = Plays.Builder(
                host.Build(new OrdersModule()),
                Plays.Network().PeerAt(0),
                payloadByteLimit: Order.ByteCount - 1)
            .Build();

        Assert.That(
            () => Plays.Post(session, slot: 0, row: 0, amount: 1),
            Throws.InstanceOf<ArgumentException>().With.Message.Contains("over the 11 bytes"));
    }

    [Test]
    public void NextSequenceFor_ASlotTheSessionDoesNotHold_IsRefused()
    {
        using var host = new WorldHost();
        var session = Plays.Loopback(host.Build(new OrdersModule()), Slots);

        Assert.That(() => session.NextSequenceFor(Slots), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void TryAdvance_AfterAPeerSentAMessageOfNeitherKind_SaysSo()
    {
        using var host = new WorldHost();
        var session = SessionSentByPeerOne(host, [99], out _);

        Assert.That(
            session.TryAdvance,
            Throws.InstanceOf<ByteFormatException>().With.Message.Contains("message of kind 99"));
    }

    [Test]
    public void TryAdvance_OnAPeerThatDoesNotGather_AfterAPeerSentItACommand_SaysWhoGathers()
    {
        using var host = new WorldHost();
        var network = Plays.Network(peerCount: 2);
        var session = Plays.Builder(host.Build(new OrdersModule()), network.PeerAt(1), Slots).Build();
        network.PeerAt(0)
            .Send(1, Plays.CommandMessage(Plays.PostType.Key, playerSlot: 0, targetTick: 0, sequence: 0));

        Assert.That(
            session.TryAdvance,
            Throws.InstanceOf<ByteFormatException>().With.Message
                .Contains("sent a command to peer 1, and peer 0 is the one that gathers the turns"));
    }

    [Test]
    public void TryAdvance_AfterAPeerSentACommandOfATypeTheSessionDoesNotCarry_NamesTheKey()
    {
        using var host = new WorldHost();
        var session = SessionSentByPeerOne(
            host, Plays.CommandMessage(NoTypesKey, playerSlot: 0, targetTick: 0, sequence: 0), out _);

        Assert.That(
            session.TryAdvance,
            Throws.InstanceOf<ByteFormatException>().With.Message.Contains("command type key 12345"));
    }

    [Test]
    public void TryAdvance_AfterAPeerSentACommandFromASlotTheSessionDoesNotHold_NamesTheSlotAndTheCount()
    {
        using var host = new WorldHost();
        var session = SessionSentByPeerOne(
            host,
            Plays.CommandMessage(Plays.PostType.Key, playerSlot: Slots, targetTick: 0, sequence: 0),
            out _);

        Assert.That(
            session.TryAdvance,
            Throws.InstanceOf<ByteFormatException>().With.Message
                .Contains("player slot 2, and the session holds 2 slots"));
    }

    [Test]
    public void TryAdvance_AfterAPeerSentACommandForATickAlreadyGathered_NamesBothTicks()
    {
        using var host = new WorldHost();
        var session = SessionSentByPeerOne(host, [], out var peerOne);
        Plays.Run(session, 2);

        peerOne.Send(0, Plays.CommandMessage(Plays.PostType.Key, playerSlot: 0, targetTick: 0, sequence: 0));

        Assert.That(
            session.TryAdvance,
            Throws.InstanceOf<ByteFormatException>().With.Message
                .Contains("targets tick 0, and the turn for tick 1 was gathered already"));
    }

    [Test]
    public void TryAdvance_AfterAPeerSentACommandForATickFurtherOutThanTheTurnDelayReaches_NamesThatTick()
    {
        using var host = new WorldHost();
        var session = SessionSentByPeerOne(
            host,
            Plays.CommandMessage(Plays.PostType.Key, playerSlot: 0, targetTick: 99, sequence: 0),
            out _);

        Assert.That(
            session.TryAdvance,
            Throws.InstanceOf<ByteFormatException>().With.Message
                .Contains("targets tick 99, and the furthest tick a command can reach is 1"));
    }

    [Test]
    public void TryAdvance_AfterAPeerSentATurnWithTwoRecordsOfOneSlotAndSequence_SaysASlotsCommandsRise()
    {
        using var host = new WorldHost();
        var session = SessionSentByPeerOne(
            host, Plays.TurnMessage(tick: 0, (Slot: 1, Sequence: 4L), (Slot: 1, Sequence: 4L)), out _);

        Assert.That(
            session.TryAdvance,
            Throws.InstanceOf<ByteFormatException>().With.Message
                .Contains("player slot 1 with sequence 4 after one with sequence 4"));
    }

    [Test]
    public void TryAdvance_AfterAPeerSentATurnWhoseLastRecordIsWrong_QueuesNoneOfIt()
    {
        using var host = new WorldHost();
        var network = Plays.Network(peerCount: 2);
        var world = host.Build(new OrdersModule());
        var session = Plays.Builder(world, network.PeerAt(0), Slots).Build();
        network.PeerAt(1)
            .Send(0, Plays.TurnMessage(tick: 0, (Slot: 0, Sequence: 0L), (Slot: Slots, Sequence: 0L)));

        Assert.Multiple(() =>
        {
            Assert.That(session.TryAdvance, Throws.InstanceOf<ByteFormatException>());

            // The good record of the turn reached the world's queue no more than the bad one did: a turn is
            // read whole, or none of it is taken, so a refused message leaves the world where it was.
            Assert.That(world.QueuedCommandCount, Is.Zero);
            Assert.That(session.Tick, Is.Zero);
        });
    }

    [Test]
    public void TryAdvance_AfterTheTurnItRefused_ReadsTheNextTurnInsteadOfThoseBytesAgain()
    {
        using var host = new WorldHost();
        var session = SessionSentByPeerOne(
            host, Plays.TurnMessage(tick: 0, (Slot: Slots, Sequence: 0L)), out _);
        Assert.That(session.TryAdvance, Throws.InstanceOf<ByteFormatException>());

        var ran = session.TryAdvance();

        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.True);
            Assert.That(session.Tick, Is.EqualTo(1));
        });
    }

    // A session on peer 0 of a two-peer network, with peer 1's bytes already sent to it: what a peer puts on
    // a wire, which the session has to refuse rather than trust.
    private static PlaySession SessionSentByPeerOne(
        WorldHost host, ReadOnlySpan<byte> message, out ITransport peerOne)
    {
        var network = Plays.Network(peerCount: 2);
        peerOne = network.PeerAt(1);
        if (!message.IsEmpty)
        {
            peerOne.Send(0, message);
        }

        return Plays.Builder(host.Build(new OrdersModule()), network.PeerAt(0), Slots).Build();
    }
}

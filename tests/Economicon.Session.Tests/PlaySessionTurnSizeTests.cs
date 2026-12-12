// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Session.Tests;

/// <summary>
/// One turn carries every command the ordering peer holds for one tick, so what that peer may hold and what
/// one message may carry are one number. A session whose numbers disagree is refused when it is built, and a
/// session built with the engine's own defaults plays a tick of as many commands as the pile holds rather
/// than wedging on a turn it cannot send (adversary round 1, finding 1).
/// </summary>
public class PlaySessionTurnSizeTests
{
    // As many commands of the largest payload as the pile's bytes hold: the tick that wedged the session.
    private const int FullPayloadCommands =
        PlaySessionBuilder.DefaultGatheredPayloadByteCapacity
        / PlaySessionBuilder.DefaultCommandPayloadByteLimit;

    // Many commands of a small payload reach a turn of the same size from the other side.
    private const int SmallPayloadCommands = 2000;

    // The twelve digits a row of the orders module's ledger keeps, all of them posts of the digit 1.
    private const long TwelveOnes = 111_111_111_111;

    // A pile small enough to fill by hand, and the numbers a session of that pile needs: room for a turn of
    // the whole pile and for a command message of one order.
    private const int SmallPileCommands = 4;
    private const int SmallPileMessageBytes = 256;
    private const int SmallPileInboxBytes = 4096;

    // Enough calls for the ticks a test runs and the refusals it meets, so a session that cannot leave a
    // state it is in fails the test rather than hanging the suite.
    private const int MostCalls = 64;

    [Test]
    public void Build_WhereAFullPileWouldNotFitOneTurn_NamesThePileTheTurnAndTheLimit()
    {
        using var host = new WorldHost();
        var builder = Plays.Builder(
            host.Build(new OrdersModule()),
            Plays.Network(messageByteLimit: PlaySessionBuilder.DefaultMessageByteLimit - 1).PeerAt(0));

        Assert.That(
            builder.Build,
            Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message.Contains("4096 commands")
                .And.Message.Contains("65536 payload bytes")
                .And.Message.Contains("163853 bytes")
                .And.Message.Contains("163852 bytes"));
    }

    [Test]
    public void TryAdvance_OfATickOfAsManyLargestPayloadCommandsAsThePileHolds_CarriesThemAllAndPlaysOn()
    {
        using var host = new WorldHost();
        var world = host.Build(new OrdersModule());
        var session = Plays.Loopback(world);
        SubmitTheSamePayload(session, FullPayloadCommands, PlaySessionBuilder.DefaultCommandPayloadByteLimit);

        Plays.Run(session, ticks: 1);
        var carried = world.RejectedCommandCount;
        Plays.Run(session, ticks: 1);

        // Every one of them crossed the transport inside tick 0's turn and reached the world, which refused
        // each as a payload that does not read as an order; the session went on to tick 1 either way.
        Assert.Multiple(() =>
        {
            Assert.That(carried, Is.EqualTo(FullPayloadCommands));
            Assert.That(session.Tick, Is.EqualTo(2));
            Assert.That(session.WaitingOnTurnForTick, Is.EqualTo(-1));
        });
    }

    [Test]
    public void TryAdvance_OfATickOfTwoThousandCommands_AppliesThemAllInThatTick()
    {
        using var host = new WorldHost();
        var module = new OrdersModule();
        var world = host.Build(module);
        var session = Plays.Loopback(world);
        SubmitTheSameOrder(session, SmallPayloadCommands);

        Plays.Run(session, ticks: 1);

        Assert.Multiple(() =>
        {
            Assert.That(world.RejectedCommandCount, Is.Zero);
            Assert.That(module.Amount[0], Is.EqualTo(TwelveOnes));
            Assert.That(session.Tick, Is.EqualTo(1));
        });
    }

    // The other refusal a tick's pile can meet: more commands than the ordering peer holds room for. It is
    // the command that is refused and not the session, so the tick still runs with what was kept and the
    // session goes on saying truthfully which tick it is on and that it waits on nothing.
    [Test]
    public void TryAdvance_AfterThePileHadNoRoomForACommand_RunsTheTickWithWhatItKeptAndPlaysOn()
    {
        using var host = new WorldHost();
        var module = new OrdersModule();
        var session = SmallPileSession(host.Build(module));
        SubmitTheSameOrder(session, SmallPileCommands + 2);

        var refusals = PlayThroughTheRefusals(session, ticks: 2);

        Assert.Multiple(() =>
        {
            Assert.That(refusals, Is.EqualTo(2));
            Assert.That(session.Tick, Is.EqualTo(2));
            Assert.That(session.WaitingOnTurnForTick, Is.EqualTo(-1));
            Assert.That(module.Amount[0], Is.EqualTo(1111));
        });
    }

    private static PlaySession SmallPileSession(World world) =>
        Plays.Builder(
                world,
                Plays.Network(
                    messageByteLimit: SmallPileMessageBytes,
                    inboxByteCapacity: SmallPileInboxBytes).PeerAt(0),
                payloadByteLimit: Order.ByteCount,
                gatheredCommandCapacity: SmallPileCommands,
                gatheredPayloadByteCapacity: SmallPileCommands * Order.ByteCount)
            .Build();

    private static void SubmitTheSamePayload(PlaySession session, int count, int payloadBytes)
    {
        var payload = new byte[payloadBytes];
        for (var i = 0; i < count; i++)
        {
            session.Submit(0, Plays.PostType, payload);
        }
    }

    private static void SubmitTheSameOrder(PlaySession session, int count)
    {
        for (var i = 0; i < count; i++)
        {
            Plays.Post(session, slot: 0, row: 0, amount: 1);
        }
    }

    // Plays the way a host that catches the refusal of one command plays: the call that refused one ran no
    // tick, so it is made again until the ticks have run. How many refusals it met is what the test asserts.
    private static int PlayThroughTheRefusals(PlaySession session, int ticks)
    {
        var refusals = 0;
        for (var call = 0; call < MostCalls && session.Tick < ticks; call++)
        {
            try
            {
                session.TryAdvance();
            }
            catch (InvalidOperationException)
            {
                refusals++;
            }
        }

        return refusals;
    }
}

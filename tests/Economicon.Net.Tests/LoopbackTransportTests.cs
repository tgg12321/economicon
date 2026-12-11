// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using NUnit.Framework;

namespace Economicon.Net.Tests;

/// <summary>
/// What a peer sends arrives exactly once, in the order that peer sent it, with the same bytes, and only when
/// the receiver polls for it.
/// </summary>
public class LoopbackTransportTests
{
    private const int MessageByteLimit = 64;
    private const int InboxByteCapacity = 1024;

    [Test]
    public void TryReceive_AfterASend_GivesTheSendingPeerAndTheBytesItSent()
    {
        var network = new LoopbackNetwork(2, MessageByteLimit, InboxByteCapacity);
        var into = new byte[MessageByteLimit];

        network.PeerAt(1).Send(0, Bytes("a turn"));

        Assert.That(network.PeerAt(0).TryReceive(into, out var fromPeer, out var byteCount), Is.True);
        Assert.That(fromPeer, Is.EqualTo(1));
        Assert.That(Text(into, byteCount), Is.EqualTo("a turn"));
    }

    // One peer is the whole of a single-player session: it sends its commands to itself as the ordering peer.
    [Test]
    public void TryReceive_OnTheOnlyPeerOfANetwork_GivesBackWhatThatPeerSentItself()
    {
        var network = new LoopbackNetwork(1, MessageByteLimit, InboxByteCapacity);
        string[] itsOwnCommand = ["0: a command"];

        network.PeerAt(0).Send(0, Bytes("a command"));

        Assert.That(Received(network.PeerAt(0)), Is.EqualTo(itsOwnCommand));
    }

    [Test]
    public void TryReceive_OfSeveralMessagesFromOnePeer_GivesThemInTheOrderTheyWereSent()
    {
        var network = new LoopbackNetwork(2, MessageByteLimit, InboxByteCapacity);
        var sender = network.PeerAt(1);
        string[] inSendOrder = ["1: first", "1: second", "1: third"];

        sender.Send(0, Bytes("first"));
        sender.Send(0, Bytes("second"));
        sender.Send(0, Bytes("third"));

        Assert.That(Received(network.PeerAt(0)), Is.EqualTo(inSendOrder));
    }

    // The ordering peer of a four-peer session hears from every other peer in the same tick.
    [Test]
    public void TryReceive_OfInterleavedSendsFromThreePeers_GivesEveryMessageOnceInSendOrder()
    {
        var network = new LoopbackNetwork(4, MessageByteLimit, InboxByteCapacity);
        string[] inSendOrder = ["1: one a", "2: two a", "3: three a", "2: two b", "1: one b"];

        network.PeerAt(1).Send(0, Bytes("one a"));
        network.PeerAt(2).Send(0, Bytes("two a"));
        network.PeerAt(3).Send(0, Bytes("three a"));
        network.PeerAt(2).Send(0, Bytes("two b"));
        network.PeerAt(1).Send(0, Bytes("one b"));

        Assert.That(Received(network.PeerAt(0)), Is.EqualTo(inSendOrder));
    }

    [Test]
    public void TryReceive_OfAMessageSentToAnotherPeer_IsFalseOnThePeerItWasNotSentTo()
    {
        var network = new LoopbackNetwork(4, MessageByteLimit, InboxByteCapacity);
        var into = new byte[MessageByteLimit];
        string[] forPeerTwo = ["1: for peer two"];

        network.PeerAt(1).Send(2, Bytes("for peer two"));

        Assert.That(network.PeerAt(3).TryReceive(into, out _, out _), Is.False);
        Assert.That(Received(network.PeerAt(2)), Is.EqualTo(forPeerTwo));
    }

    [Test]
    public void TryReceive_WhenNothingIsWaiting_IsFalseAndReportsNoPeer()
    {
        var network = new LoopbackNetwork(2, MessageByteLimit, InboxByteCapacity);
        var into = new byte[MessageByteLimit];

        var received = network.PeerAt(0).TryReceive(into, out var fromPeer, out var byteCount);

        Assert.That(received, Is.False);
        Assert.That(fromPeer, Is.EqualTo(-1));
        Assert.That(byteCount, Is.Zero);
    }

    [Test]
    public void TryReceive_OnceTheInboxIsDrained_IsFalseAgain()
    {
        var network = new LoopbackNetwork(2, MessageByteLimit, InboxByteCapacity);
        var into = new byte[MessageByteLimit];
        network.PeerAt(1).Send(0, Bytes("the only one"));
        string[] theOnlyOne = ["1: the only one"];

        var drained = Received(network.PeerAt(0));

        Assert.That(drained, Is.EqualTo(theOnlyOne));
        Assert.That(network.PeerAt(0).TryReceive(into, out _, out _), Is.False);
    }

    // Two sessions in one test host, or two games in one process, share nothing.
    [Test]
    public void TryReceive_OnAPeerOfAnotherNetwork_DoesNotSeeThatNetworksMessages()
    {
        var one = new LoopbackNetwork(2, MessageByteLimit, InboxByteCapacity);
        var another = new LoopbackNetwork(2, MessageByteLimit, InboxByteCapacity);
        var into = new byte[MessageByteLimit];
        string[] forTheFirstNetwork = ["1: for the first network"];

        one.PeerAt(1).Send(0, Bytes("for the first network"));

        Assert.That(another.PeerAt(0).TryReceive(into, out _, out _), Is.False);
        Assert.That(Received(one.PeerAt(0)), Is.EqualTo(forTheFirstNetwork));
    }

    [Test]
    public void LocalPeerAndPeerCount_OfAPeersView_AreThatPeersNumberAndTheNetworksSize()
    {
        var network = new LoopbackNetwork(4, MessageByteLimit, InboxByteCapacity);

        var transport = network.PeerAt(2);

        Assert.That(transport.LocalPeer, Is.EqualTo(2));
        Assert.That(transport.PeerCount, Is.EqualTo(4));
        Assert.That(transport.MessageByteLimit, Is.EqualTo(MessageByteLimit));
    }

    // More messages than the inbox can hold at once, drained every round: the inbox packs what is queued to
    // its front rather than refusing a message the capacity has room for.
    [Test]
    public void Send_OfManyMoreBytesThanTheInboxHolds_DeliversThemAllOverSeveralRounds()
    {
        var network = new LoopbackNetwork(2, MessageByteLimit, MessageByteLimit * 2);
        var sender = network.PeerAt(1);
        var receiver = network.PeerAt(0);
        var received = new List<string>();

        for (var round = 0; round < 100; round++)
        {
            sender.Send(0, Bytes("round " + round));
            received.AddRange(Received(receiver));
        }

        Assert.That(received, Has.Count.EqualTo(100));
        Assert.That(received[0], Is.EqualTo("1: round 0"));
        Assert.That(received[99], Is.EqualTo("1: round 99"));
    }

    private static ReadOnlySpan<byte> Bytes(string message) => Encoding.UTF8.GetBytes(message);

    private static string Text(byte[] into, int byteCount) => Encoding.UTF8.GetString(into, 0, byteCount);

    // Everything waiting for this peer, each as "<the peer that sent it>: <its bytes as text>".
    private static List<string> Received(ITransport transport)
    {
        var into = new byte[transport.MessageByteLimit];
        var messages = new List<string>();
        while (transport.TryReceive(into, out var fromPeer, out var byteCount))
        {
            messages.Add(fromPeer + ": " + Text(into, byteCount));
        }

        return messages;
    }
}

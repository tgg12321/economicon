// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using NUnit.Framework;

namespace Economicon.Net.Tests;

/// <summary>
/// Everything a peer sends is untrusted input (design section 8), and so is every number a host builds the
/// transport with: each refusal names the limit it crossed, the peer it was for and the size it was.
/// </summary>
public class LoopbackTransportRefusalTests
{
    private const int MessageByteLimit = 64;
    private const int InboxByteCapacity = 1024;

    [Test]
    public void Send_OfAMessageOverTheLimit_NamesTheSizeThePeerAndTheLimit()
    {
        var network = new LoopbackNetwork(2, MessageByteLimit, InboxByteCapacity);
        var tooLong = new byte[MessageByteLimit + 1];

        var refused = Assert.Throws<ArgumentException>(() => network.PeerAt(1).Send(0, tooLong));

        Assert.That(refused!.Message, Does.Contain("65 bytes").And.Contain("peer 0").And.Contain("64 bytes"));
    }

    [Test]
    public void Send_PastTheInboxCapacity_NamesTheSizeThePeerAndTheCapacity()
    {
        var network = new LoopbackNetwork(2, MessageByteLimit, MessageByteLimit * 2);
        network.PeerAt(1).Send(0, new byte[MessageByteLimit]);

        var refused = Assert.Throws<InvalidOperationException>(
            () => network.PeerAt(1).Send(0, new byte[MessageByteLimit]));

        Assert.That(refused!.Message, Does.Contain("64 bytes").And.Contain("peer 0").And.Contain("128"));
    }

    // A refused send leaves the inbox as it was: the peer that stopped polling is the one that pays for it.
    [Test]
    public void TryReceive_AfterASendWasRefused_StillGivesTheMessagesAlreadyQueued()
    {
        // An inbox with room for one message of the limit and nothing more.
        var network = new LoopbackNetwork(2, MessageByteLimit, MessageByteLimit + 8);
        var sender = network.PeerAt(1);
        var queued = Encoding.UTF8.GetBytes("the one that fits");
        sender.Send(0, queued);
        Assert.Throws<InvalidOperationException>(() => sender.Send(0, new byte[MessageByteLimit]));
        var into = new byte[MessageByteLimit];

        var received = network.PeerAt(0).TryReceive(into, out var fromPeer, out var byteCount);

        Assert.That(received, Is.True);
        Assert.That(fromPeer, Is.EqualTo(1));
        Assert.That(into[..byteCount], Is.EqualTo(queued));
    }

    [Test]
    public void TryReceive_IntoABufferSmallerThanTheMessage_NamesTheMessageAndTheBuffer()
    {
        var network = new LoopbackNetwork(2, MessageByteLimit, InboxByteCapacity);
        network.PeerAt(1).Send(0, new byte[16]);

        var refused = Assert.Throws<ArgumentException>(
            () => network.PeerAt(0).TryReceive(new byte[8], out _, out _));

        Assert.That(refused!.Message, Does.Contain("16 bytes").And.Contain("8 bytes"));
    }

    [TestCase(-1)]
    [TestCase(2)]
    public void Send_ToAPeerTheNetworkDoesNotHave_IsRefused(int toPeer)
    {
        var network = new LoopbackNetwork(2, MessageByteLimit, InboxByteCapacity);

        Assert.Throws<ArgumentOutOfRangeException>(() => network.PeerAt(0).Send(toPeer, new byte[8]));
    }

    [TestCase(-1)]
    [TestCase(2)]
    public void PeerAt_ANumberTheNetworkDoesNotHave_IsRefused(int peer)
    {
        var network = new LoopbackNetwork(2, MessageByteLimit, InboxByteCapacity);

        Assert.Throws<ArgumentOutOfRangeException>(() => network.PeerAt(peer));
    }

    // An inbox that cannot hold one message of the limit would refuse a message the host believes it may send.
    [Test]
    public void LoopbackNetwork_WithAnInboxTooSmallForOneMessageOfTheLimit_NamesWhatItWouldTake()
    {
        var refused = Assert.Throws<ArgumentOutOfRangeException>(
            () => new LoopbackNetwork(2, MessageByteLimit, MessageByteLimit));

        Assert.That(refused!.Message, Does.Contain("72"));
    }

    [TestCase(0, MessageByteLimit)]
    [TestCase(2, 0)]
    public void LoopbackNetwork_WithNoPeersOrNoBytesToAMessage_IsRefused(int peerCount, int messageByteLimit)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new LoopbackNetwork(peerCount, messageByteLimit, InboxByteCapacity));
    }
}

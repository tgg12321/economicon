// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Session.Tests;

/// <summary>
/// The one message a session starts with, read as the untrusted bytes it is on a real network (design
/// section 8): the largest claim a peer may send - every pack and module a claim carries, with the content
/// hash behind them - fits the limit it is read under, and a claim cut short, over that limit or with a byte
/// changed is refused with <see cref="ByteFormatException"/> naming the peer it came from and the tick it
/// arrived at.
/// </summary>
[TestFixture]
internal sealed class SessionStartClaimTests
{
    private const int FromPeer = 3;
    private const long AtTick = 7;

    [Test]
    public void Read_TheLargestClaimAPeerCanSend_ReadsEveryPartBackWithinTheLimit()
    {
        var claim = Plays.TheHeaviestClaim(SessionStartClaim.MostPacks, SessionStartClaim.MostModules);
        var written = Written(claim);

        var claimed = SessionStartClaim.Read(written, FromPeer, AtTick);

        Assert.Multiple(() =>
        {
            Assert.That(written, Has.Length.LessThanOrEqualTo(SessionStartClaim.MostBytes));
            Assert.That(
                SessionStartClaim.MostBytes,
                Is.LessThanOrEqualTo(PlaySessionBuilder.DefaultMessageByteLimit),
                "a claim a peer may send has to fit one message of the transport");
            Assert.That(claimed.Packs, Has.Length.EqualTo(SessionStartClaim.MostPacks));
            Assert.That(claimed.Modules, Has.Length.EqualTo(SessionStartClaim.MostModules));
            Assert.That(claimed.ContentHash, Is.EqualTo(claim.ContentHash));
            Assert.That(claimed.Value, Is.EqualTo(claim.Value), "the number its parts add up to");
        });
    }

    [Test]
    public void Read_AClaimCutShortOfItsContentHash_RefusesItNamingThePeerAndTheTick()
    {
        var written = Written(Plays.TheHeaviestClaim(packs: 2, modules: 2));

        var refusal = Assert.Throws<ByteFormatException>(
            () => ReadOf(written.AsSpan(0, written.Length - 1).ToArray()));

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.Message, Does.Contain("Peer 3").And.Contain("tick 7"));
            Assert.That(refusal.What, Does.Contain("claimed content hash"));
        });
    }

    [Test]
    public void Read_AClaimOverTheBytesAClaimMayTake_RefusesItNamingThePeerAndTheTick()
    {
        var oversized = new byte[SessionStartClaim.MostBytes + 1];
        oversized[0] = PeerMessage.SessionStartKind;

        var refusal = Assert.Throws<ByteFormatException>(() => ReadOf(oversized));

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.Message, Does.Contain("Peer 3").And.Contain("tick 7"));
            Assert.That(
                refusal.Message,
                Does.Contain(SessionStartClaim.MostBytes.ToString(CultureInfo.InvariantCulture)));
        });
    }

    [Test]
    public void Read_AClaimWhosePackCountWasChanged_RefusesItNamingThePeerAndTheTick()
    {
        var written = Written(Plays.TheHeaviestClaim(packs: 2, modules: 2));

        // The pack count sits right behind the kind byte, lowest byte first: a peer claiming far more packs
        // than its bytes hold.
        written[1] = 0xFF;

        var refusal = Assert.Throws<ByteFormatException>(() => ReadOf(written));

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.Message, Does.Contain("Peer 3").And.Contain("tick 7"));
            Assert.That(refusal.What, Does.Contain("claimed packs"));
        });
    }

    [Test]
    public void Read_AClaimWhoseModuleCountWasChanged_RefusesItNamingThePeerAndTheTick()
    {
        var written = Written(Plays.TheHeaviestClaim(packs: 0, modules: 2));

        // Behind the kind byte and a pack count of zero, so the module count is the next four bytes.
        written[1 + sizeof(uint)] = 0xFF;

        var refusal = Assert.Throws<ByteFormatException>(() => ReadOf(written));

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.Message, Does.Contain("Peer 3").And.Contain("tick 7"));
            Assert.That(refusal.What, Does.Contain("claimed modules"));
        });
    }

    [Test]
    public void Read_AMessageOfAnotherKind_RefusesItNamingThePeerAndTheTick()
    {
        var written = Written(Plays.TheHeaviestClaim(packs: 1, modules: 1));
        written[0] = PeerMessage.TurnKind;

        var refusal = Assert.Throws<ByteFormatException>(() => ReadOf(written));

        Assert.That(refusal!.Message, Does.Contain("Peer 3").And.Contain("tick 7"));
    }

    [Test]
    public void Read_AClaimWhoseModuleVersionIsNegative_RefusesItNamingThePeerAndTheTick()
    {
        var writer = new ByteWriter(64);
        writer.WriteByte(PeerMessage.SessionStartKind);
        writer.WriteCount(0);
        writer.WriteCount(1);
        writer.WriteNamespacedId(TradeRulesModule.TradeRulesId);
        writer.WriteInt32(1);
        writer.WriteInt32(-2);
        writer.WriteInt32(3);
        writer.WriteUInt64(0);

        var refusal = Assert.Throws<ByteFormatException>(() => ReadOf(writer.Written.ToArray()));

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.Message, Does.Contain("Peer 3").And.Contain("tick 7"));
            Assert.That(refusal.Message, Does.Contain("-2"));
        });
    }

    [Test]
    public void Read_AClaimWhosePackIdIsNotOne_RefusesItNamingThePeerAndTheTick()
    {
        var writer = new ByteWriter(64);
        writer.WriteByte(PeerMessage.SessionStartKind);
        writer.WriteCount(1);
        writer.WriteText("Not A Pack");
        writer.WriteInt32(1);
        writer.WriteInt32(0);
        writer.WriteInt32(0);
        writer.WriteCount(0);
        writer.WriteUInt64(0);

        var refusal = Assert.Throws<ByteFormatException>(() => ReadOf(writer.Written.ToArray()));

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.Message, Does.Contain("Peer 3").And.Contain("tick 7"));
            Assert.That(refusal.Message, Does.Contain("is not a pack ID"));
            Assert.That(refusal.What, Does.Contain("claimed pack"));
        });
    }

    // A load refuses two packs of one name, so a claim naming one twice is a peer the host cannot have
    // loaded the same content as; it is refused where the bytes are read, not left to the comparison.
    [Test]
    public void Read_AClaimNamingOnePackTwice_RefusesItNamingThePeerAndTheTick()
    {
        var pack = new FingerprintedPack("testpack.base", new PackVersion(1, 0, 0));
        var written = Written(ContentFingerprint.Of([pack, pack], [], [], 0));

        var refusal = Assert.Throws<ByteFormatException>(() => ReadOf(written));

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.Message, Does.Contain("Peer 3").And.Contain("tick 7"));
            Assert.That(refusal.Message, Does.Contain("'testpack.base' twice"));
            Assert.That(refusal.What, Does.Contain("claimed pack"));
        });
    }

    private static void ReadOf(byte[] message) => SessionStartClaim.Read(message, FromPeer, AtTick);

    private static byte[] Written(ContentFingerprint claim)
    {
        var writer = new ByteWriter(SessionStartClaim.MostBytes);
        SessionStartClaim.Write(writer, claim);
        return writer.Written.ToArray();
    }
}

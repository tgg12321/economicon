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

    // The hash over the bytes one build of a mod's assembly was loaded from.
    private const ulong TheFirstBuild = 0x0A77_196A_8F3F_31F7;

    [Test]
    public void Read_TheLargestClaimAPeerCanSend_ReadsEveryPartBackWithinTheLimit()
    {
        var claim = Plays.TheHeaviestClaim(
            SessionStartClaim.MostPacks, SessionStartClaim.MostModules, SessionStartClaim.MostCodeFiles);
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
            Assert.That(claimed.Code, Has.Length.EqualTo(SessionStartClaim.MostCodeFiles));
            Assert.That(claimed.ContentHash, Is.EqualTo(claim.ContentHash));
            Assert.That(claimed.Value, Is.EqualTo(claim.Value), "the number its parts add up to");
        });
    }

    /// <summary>
    /// A peer whose packs brought code claims every assembly with the hash of the bytes it was loaded from,
    /// so the ordering peer sees which build of a mod the other is running and not only its version.
    /// </summary>
    [Test]
    public void Read_AClaimOfAPeerWhosePacksBroughtCode_ReadsBackEveryAssemblyWithTheHashItWasLoadedFrom()
    {
        var claim = ContentFingerprint.Of(
            [new FingerprintedPack("testpack.mod", new PackVersion(1, 0, 0))],
            [],
            [new FingerprintedCode("testpack.mod", "code/TestMod.dll", TheFirstBuild)],
            contentHash: 0);

        var claimed = SessionStartClaim.Read(Written(claim), FromPeer, AtTick);

        Assert.Multiple(() =>
        {
            Assert.That(claimed.Code, Is.EqualTo(claim.Code), "the code its packs brought");
            Assert.That(claimed.Value, Is.EqualTo(claim.Value), "the number its parts add up to");
        });
    }

    [Test]
    public void Read_AClaimWhoseCodeCountWasChanged_RefusesItNamingThePeerAndTheTick()
    {
        var written = Written(Plays.TheHeaviestClaim(packs: 0, modules: 0, codeFiles: 2));

        // Behind the kind byte and counts of zero packs and zero modules, so the code count is next.
        written[1 + (2 * sizeof(uint))] = 0xFF;

        var refusal = Assert.Throws<ByteFormatException>(() => ReadOf(written));

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.Message, Does.Contain("Peer 3").And.Contain("tick 7"));
            Assert.That(refusal.What, Does.Contain("claimed pack code"));
        });
    }

    // The pack an assembly came from is a pack ID like any other, so a claim naming it as something no pack
    // could be called is refused where the bytes are read rather than compared.
    [Test]
    public void Read_AClaimWhoseCodeNamesAPackIdThatIsNotOne_RefusesItNamingThePeerAndTheTick()
    {
        var writer = new ByteWriter(128);
        writer.WriteByte(PeerMessage.SessionStartKind);
        writer.WriteCount(0);
        writer.WriteCount(0);
        writer.WriteCount(1);
        writer.WriteText("Not A Pack");
        writer.WriteText("code/TestMod.dll");
        writer.WriteUInt64(TheFirstBuild);
        writer.WriteUInt64(0);

        var refusal = Assert.Throws<ByteFormatException>(() => ReadOf(writer.Written.ToArray()));

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.Message, Does.Contain("Peer 3").And.Contain("tick 7"));
            Assert.That(refusal.Message, Does.Contain("is not a pack ID"));
            Assert.That(refusal.What, Does.Contain("claimed pack code pack"));
        });
    }

    // A path longer than a path inside a pack may be is not a path a loader could have read, so the claim
    // is refused at its own bound rather than held as text no pack could hold.
    [Test]
    public void Read_AClaimWhoseCodePathIsLongerThanAPackAllows_RefusesItNamingThePeerAndTheTick()
    {
        var writer = new ByteWriter(SessionStartClaim.MostBytes);
        writer.WriteByte(PeerMessage.SessionStartKind);
        writer.WriteCount(0);
        writer.WriteCount(0);
        writer.WriteCount(1);
        writer.WriteText("testpack.mod");
        writer.WriteText(new string('z', ContentLimits.MaxPathLength + 1));
        writer.WriteUInt64(TheFirstBuild);
        writer.WriteUInt64(0);

        var refusal = Assert.Throws<ByteFormatException>(() => ReadOf(writer.Written.ToArray()));

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.Message, Does.Contain("Peer 3").And.Contain("tick 7"));
            Assert.That(refusal.What, Does.Contain("claimed pack code file"));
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

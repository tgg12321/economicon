// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Session.Tests;

/// <summary>
/// The one message a session starts with, read as the untrusted bytes it is on a real network (design
/// section 8): the largest claim a peer may send fits the limit it is read under, and a claim cut short,
/// over that limit or with a byte changed is refused with <see cref="ByteFormatException"/> naming the peer
/// it came from and the tick it arrived at.
/// </summary>
[TestFixture]
internal sealed class SessionStartClaimTests
{
    private const int FromPeer = 3;
    private const long AtTick = 7;

    [Test]
    public void Read_TheLargestClaimAPeerCanSend_ReadsEveryModuleBackWithinTheLimit()
    {
        var modules = LongestNamedModules(SessionStartClaim.MostModules);
        var written = Written(modules);

        var claimed = SessionStartClaim.Read(written, FromPeer, AtTick);

        Assert.Multiple(() =>
        {
            Assert.That(written, Has.Length.LessThanOrEqualTo(SessionStartClaim.MostBytes));
            Assert.That(
                SessionStartClaim.MostBytes,
                Is.LessThanOrEqualTo(PlaySessionBuilder.DefaultMessageByteLimit),
                "a claim a peer may send has to fit one message of the transport");
            Assert.That(claimed, Has.Length.EqualTo(SessionStartClaim.MostModules));
            Assert.That(claimed[^1].Id, Is.EqualTo(modules[^1].Id));
            Assert.That(claimed[^1].Version, Is.EqualTo(modules[^1].Version));
        });
    }

    [Test]
    public void Read_AClaimCutShortOfItsLastModule_RefusesItNamingThePeerAndTheTick()
    {
        var written = Written(LongestNamedModules(4));

        var refusal = Assert.Throws<ByteFormatException>(
            () => ReadOf(written.AsSpan(0, written.Length - 1).ToArray()));

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.Message, Does.Contain("Peer 3").And.Contain("tick 7"));
            Assert.That(refusal.What, Does.Contain("claimed module"));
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
    public void Read_AClaimWhoseModuleCountWasChanged_RefusesItNamingThePeerAndTheTick()
    {
        var written = Written(LongestNamedModules(2));

        // The count sits right behind the kind byte: a peer claiming far more modules than its bytes hold.
        written[1] = 0xFF;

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
        var written = Written(LongestNamedModules(1));
        written[0] = PeerMessage.TurnKind;

        var refusal = Assert.Throws<ByteFormatException>(() => ReadOf(written));

        Assert.That(refusal!.Message, Does.Contain("Peer 3").And.Contain("tick 7"));
    }

    [Test]
    public void Read_AClaimWhoseVersionIsNegative_RefusesItNamingThePeerAndTheTick()
    {
        var writer = new ByteWriter(64);
        writer.WriteByte(PeerMessage.SessionStartKind);
        writer.WriteCount(1);
        writer.WriteNamespacedId(TradeRulesModule.TradeRulesId);
        writer.WriteInt32(1);
        writer.WriteInt32(-2);
        writer.WriteInt32(3);

        var refusal = Assert.Throws<ByteFormatException>(() => ReadOf(writer.Written.ToArray()));

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.Message, Does.Contain("Peer 3").And.Contain("tick 7"));
            Assert.That(refusal.Message, Does.Contain("-2"));
        });
    }

    private static void ReadOf(byte[] message) => SessionStartClaim.Read(message, FromPeer, AtTick);

    // Modules whose IDs are as long as an ID may be, which is the claim of the most bytes a peer can send.
    private static IModule[] LongestNamedModules(int count)
    {
        var modules = new IModule[count];
        var pack = "p" + new string('x', NamespacedId.MaxPackIdLength - 1);
        for (var module = 0; module < count; module++)
        {
            var number = module.ToString(CultureInfo.InvariantCulture);
            var name = new string('y', NamespacedId.MaxLength - pack.Length - 1 - number.Length) + number;
            modules[module] = new TradeRulesModule(new ModuleVersion(module, module + 1, module + 2))
            {
                Named = new NamespacedId(pack + ":" + name),
            };
        }

        return modules;
    }

    private static byte[] Written(IReadOnlyList<IModule> modules)
    {
        var writer = new ByteWriter(SessionStartClaim.MostBytes);
        SessionStartClaim.Write(writer, modules);
        return writer.Written.ToArray();
    }
}

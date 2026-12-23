// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CsCheck;
using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Tests;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Session.Tests;

/// <summary>
/// The claim a peer opens a game with is untrusted input like every other message (design section 8): bytes
/// of no meaning, or a claim with a bit flipped, its end cut off, or bytes added or lost. Whatever the bytes
/// are, reading them either gives the fingerprint back or refuses them with
/// <see cref="ByteFormatException"/>, never another exception.
/// </summary>
/// <remarks>
/// A case builds a claim of a few packs and modules whose IDs are as long as the case draws, damages it, and reads it
/// as if it had arrived from another peer. Any exception but <see cref="ByteFormatException"/> comes out of
/// the sample as a failure, and the seed CsCheck prints beside a failing case reproduces it.
/// </remarks>
public class SessionStartClaimFuzzTests
{
    // A few thousand claims inside the gate's second for a fast test.
    private const int FastCases = 2_000;

    // The full size the goal asks for: a hundred thousand claims, in the slow tier.
    private const int SlowCases = 100_000;

    // The shapes a case draws from: bytes of no meaning, or a whole claim.
    private const int RandomShape = 0;
    private const int Shapes = 2;

    private const int MostRandomBytes = 48;
    private const int MostClaimedModules = 4;
    private const int MostClaimedPacks = 3;

    // The peer and tick a refusal names, which here only have to be told apart from the message's own numbers.
    private const int FromPeer = 1;
    private const long AtTick = 0;

    private const int Letters = 26;

    [Test]
    public void Read_RandomAndDamagedClaims_ReadsEachOrRefusesItAsABadMessageAndNothingElse() =>
        AssertEveryClaimIsReadOrRefusedAsABadMessage(FastCases);

    [Test]
    [Category("Slow")]
    public void Read_ManyRandomAndDamagedClaims_ReadsEachOrRefusesItAsABadMessageAndNothingElse() =>
        AssertEveryClaimIsReadOrRefusedAsABadMessage(SlowCases);

    private static void AssertEveryClaimIsReadOrRefusedAsABadMessage(int cases)
    {
        var refused = 0;
        var read = 0;

        Cases.Sample(
            plan =>
            {
                try
                {
                    var claimed = SessionStartClaim.Read(BytesOf(in plan), FromPeer, AtTick);
                    read++;
                    AssertTheComparisonAnswers(claimed, FingerprintOf(in plan));
                    AssertTheComparisonAnswers(claimed, OneOfItsPacksTwice(in plan));
                }
                catch (ByteFormatException)
                {
                    // The one refusal a claim may raise. Anything else leaves the sample as a failure.
                    refused++;
                }
            },
            iter: cases,
            threads: 1,
            print: Text);

        Assert.Multiple(() =>
        {
            // Neither count is vacuous: bytes that read back and bytes that do not both happened. Of the
            // 100,000 slow cases, 85,358 were refused and 14,642 read whole, and of the 2,000 fast ones 1,685
            // and 315 (progress.md, T4), so a two hundredth of the cases is far under both on every draw.
            Assert.That(refused, Is.GreaterThan(cases / 200));
            Assert.That(read, Is.GreaterThan(cases / 200));
        });
    }

    /// <summary>
    /// What the host does with a claim it read: compares it against the ordering peer's fingerprint, which
    /// decides whether the peer plays. Both ways round, because either side may be the one holding more
    /// packs. A difference or equality is an answer; an exception is not, and neither is a null difference
    /// between two fingerprints that fold to different values - that is a peer accepted into another game.
    /// </summary>
    private static void AssertTheComparisonAnswers(ContentFingerprint claimed, ContentFingerprint ordering)
    {
        Assert.Multiple(() =>
        {
            Assert.That(
                claimed.FirstDifferenceFrom(ordering) is null && claimed.Value != ordering.Value,
                Is.False,
                "the claim read as the ordering peer's content while fingerprinting differently");
            Assert.That(
                ordering.FirstDifferenceFrom(claimed) is null && ordering.Value != claimed.Value,
                Is.False,
                "the ordering peer's content read as the claim while fingerprinting differently");
        });
    }

    // The ordering peer as a list no load produces: its first pack named twice. Bytes can claim such a list,
    // so the comparison meets one whether or not a reader refuses it, and has to answer rather than index
    // past the end of the shorter side.
    private static ContentFingerprint OneOfItsPacksTwice(in Case plan)
    {
        var packs = PacksOf(in plan);
        FingerprintedPack[] withACopy = packs.Length == 0 ? [] : [packs[0], .. packs];
        return ContentFingerprint.Of(withACopy, Plays.Named(ModulesOf(in plan)), [], plan.ContentHash);
    }

    private static Gen<Case> Cases =>
        Gen.Select(
            Gen.Int[0, Shapes - 1],
            Gen.Int[0, MostClaimedModules],
            Gen.Int[0, MostClaimedPacks],
            Gen.Int[1, NamespacedId.MaxPackIdLength],
            Gen.Int[1, NamespacedId.MaxLength],
            Gen.Int[0, int.MaxValue - MostClaimedModules - 2],
            Gen.ULong,
            Gen.Byte.Array[1, MostRandomBytes],
            MessageDamage.Any,
            Gen.Int[0, int.MaxValue],
            Gen.Byte.Array[1, MessageDamage.MostBytesAddedOrLost],
            static (shape, modules, packs, packLength, nameLength, version, hash, random, damage, where, with) =>
                new Case(shape, modules, packs, packLength, nameLength, version, hash, random, damage, where, with));

    private static byte[] BytesOf(in Case plan) => plan.Damage(Whole(in plan), plan.Where, plan.With);

    // A whole message of the shape the case names: bytes of no meaning, or a claim written the way a peer
    // writes its own, so that the damage is what makes a claim bad and not the way it was built.
    private static byte[] Whole(in Case plan)
    {
        if (plan.Shape == RandomShape)
        {
            return plan.RandomBytes;
        }

        var writer = new ByteWriter(SessionStartClaim.MostBytes);
        SessionStartClaim.Write(writer, FingerprintOf(in plan));
        return writer.Written.ToArray();
    }

    // The content a case claims, as a peer's own load would give it: the packs it opened, the modules it
    // runs, and the hash of everything they resolved to.
    private static ContentFingerprint FingerprintOf(in Case plan) =>
        ContentFingerprint.Of(PacksOf(in plan), Plays.Named(ModulesOf(in plan)), [], plan.ContentHash);

    // The packs a case claims, each a letter further along the alphabet so that no two of them are the same
    // pack, at versions a peer could have written.
    private static FingerprintedPack[] PacksOf(in Case plan)
    {
        var packs = new FingerprintedPack[plan.PackCount];
        var part = plan.Version % (PackVersion.MaxPart + 1);
        for (var pack = 0; pack < packs.Length; pack++)
        {
            packs[pack] = new FingerprintedPack(
                new string((char)('a' + ((plan.Version + pack) % Letters)), plan.PackLength),
                new PackVersion(part, (part + pack) % (PackVersion.MaxPart + 1), part));
        }

        return packs;
    }

    // The modules a case claims: IDs of the lengths it drew, each module a letter further along the alphabet
    // so that no two of them are the same ID, and versions a peer could have written.
    private static IModule[] ModulesOf(in Case plan)
    {
        var modules = new IModule[plan.ModuleCount];
        var nameLength = int.Min(plan.NameLength, NamespacedId.MaxLength - plan.PackLength - 1);
        for (var module = 0; module < modules.Length; module++)
        {
            var pack = new string((char)('a' + ((plan.Version + module) % Letters)), plan.PackLength);
            var name = new string((char)('a' + ((plan.Version + module + 1) % Letters)), nameLength);
            modules[module] = new TradeRulesModule(
                new ModuleVersion(plan.Version, plan.Version + module, plan.Version + module + 1))
            {
                Named = new NamespacedId(pack + ":" + name),
            };
        }

        return modules;
    }

    private static string Text(Case plan) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"shape {plan.Shape}, {plan.ModuleCount} modules, {plan.PackCount} packs of {plan.PackLength}, "
            + $"name of {plan.NameLength}, version {plan.Version}, hash {plan.ContentHash}, damaged at "
            + $"{plan.Where} with "
            + $"{Convert.ToHexString(plan.With)}, over {Convert.ToHexString(plan.RandomBytes)}");

    // What one case reads: the shape of the message, the numbers written into it, and the damage done to it.
    private readonly record struct Case(
        int Shape,
        int ModuleCount,
        int PackCount,
        int PackLength,
        int NameLength,
        int Version,
        ulong ContentHash,
        byte[] RandomBytes,
        MessageDamage.Damage Damage,
        int Where,
        byte[] With);
}

// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The comparison a session start, a save and a replay all refuse by: the first of the three parts that
/// differs, named on both sides. Built from parts here rather than from packs on disk, because that is how a
/// fingerprint read off the wire arrives and because the parts are the whole of what the comparison sees.
/// </summary>
internal sealed class ContentFingerprintPartsTests
{
    private const ulong AContentHash = 0x0123_4567_89AB_CDEF;
    private const ulong AnotherContentHash = 0xFEDC_BA98_7654_3210;

    private static readonly FingerprintedPack BasePack = Pack("testpack.base", 1, 0, 0);
    private static readonly FingerprintedPack DataMod = Pack("testpack.mod", 2, 1, 0);
    private static readonly FingerprintedModule Stockroom = Module("testmod:stockroom", 1, 0, 0);

    [Test]
    public void FirstDifferenceFrom_APackTheOtherDidNotLoad_NamesItWithItsVersionAndMissingOnTheOther()
    {
        var with = ContentFingerprint.Of([BasePack, DataMod], [Stockroom], AContentHash);
        var without = ContentFingerprint.Of([BasePack], [Stockroom], AContentHash);

        var difference = with.FirstDifferenceFrom(without);

        Assert.Multiple(() =>
        {
            Assert.That(difference?.Part, Is.EqualTo("the pack list"));
            Assert.That(difference?.Expected, Is.EqualTo("pack 'testpack.mod' 2.1.0"));
            Assert.That(difference?.Found, Is.EqualTo("pack 'testpack.mod' missing"));
        });
    }

    [Test]
    public void FirstDifferenceFrom_APackThisOneDidNotLoad_NamesItMissingHere()
    {
        var without = ContentFingerprint.Of([BasePack], [Stockroom], AContentHash);
        var with = ContentFingerprint.Of([BasePack, DataMod], [Stockroom], AContentHash);

        var difference = without.FirstDifferenceFrom(with);

        Assert.Multiple(() =>
        {
            Assert.That(difference?.Expected, Is.EqualTo("pack 'testpack.mod' missing"));
            Assert.That(difference?.Found, Is.EqualTo("pack 'testpack.mod' 2.1.0"));
        });
    }

    [Test]
    public void FirstDifferenceFrom_TheSamePacksInAnotherLoadOrder_NamesThePacksOutOfPlace()
    {
        var order = ContentFingerprint.Of([BasePack, DataMod], [Stockroom], AContentHash);
        var swapped = ContentFingerprint.Of([DataMod, BasePack], [Stockroom], AContentHash);

        var difference = order.FirstDifferenceFrom(swapped);

        Assert.Multiple(() =>
        {
            Assert.That(difference?.Part, Is.EqualTo("the pack list"));
            Assert.That(difference?.Expected, Is.EqualTo("pack 'testpack.base' 1.0.0 at position 1 of 2"));
            Assert.That(difference?.Found, Is.EqualTo("pack 'testpack.mod' 2.1.0 at position 1 of 2"));
        });
    }

    [Test]
    public void FirstDifferenceFrom_APacksVersionChanged_NamesBothVersionsAtItsPosition()
    {
        var older = ContentFingerprint.Of([BasePack, DataMod], [Stockroom], AContentHash);
        var newer = ContentFingerprint.Of([BasePack, Pack("testpack.mod", 2, 2, 0)], [Stockroom], AContentHash);

        var difference = older.FirstDifferenceFrom(newer);

        Assert.Multiple(() =>
        {
            Assert.That(difference?.Expected, Is.EqualTo("pack 'testpack.mod' 2.1.0 at position 2 of 2"));
            Assert.That(difference?.Found, Is.EqualTo("pack 'testpack.mod' 2.2.0 at position 2 of 2"));
        });
    }

    // A pack list holding one pack twice cannot come from a load, which refuses duplicate pack IDs, so it
    // only arrives from bytes someone else wrote. The readers refuse it, and the comparison is public, so it
    // must answer rather than walk off the end of the shorter list.
    [Test]
    public void FirstDifferenceFrom_APackHeldTwiceAgainstTheSameListHoldingItOnce_NamesTheSecondCopyAsNoPackThere()
    {
        var twice = ContentFingerprint.Of([BasePack, BasePack], [Stockroom], AContentHash);
        var once = ContentFingerprint.Of([BasePack], [Stockroom], AContentHash);

        var difference = twice.FirstDifferenceFrom(once);

        Assert.Multiple(() =>
        {
            Assert.That(difference?.Part, Is.EqualTo("the pack list"));
            Assert.That(difference?.Expected, Is.EqualTo("pack 'testpack.base' 1.0.0 at position 2 of 2"));
            Assert.That(difference?.Found, Is.EqualTo("no pack at position 2 of 1"));
        });
    }

    [Test]
    public void FirstDifferenceFrom_APackListAgainstOneHoldingAPackTwice_NamesTheCopyTheOtherSideHas()
    {
        var once = ContentFingerprint.Of([BasePack], [Stockroom], AContentHash);
        var twice = ContentFingerprint.Of([BasePack, BasePack], [Stockroom], AContentHash);

        var difference = once.FirstDifferenceFrom(twice);

        Assert.Multiple(() =>
        {
            Assert.That(difference?.Part, Is.EqualTo("the pack list"));
            Assert.That(difference?.Expected, Is.EqualTo("no pack at position 2 of 1"));
            Assert.That(difference?.Found, Is.EqualTo("pack 'testpack.base' 1.0.0 at position 2 of 2"));
        });
    }

    [Test]
    public void FirstDifferenceFrom_AModuleTheOtherDidNotRegister_NamesItAndSaysTheOtherHasNone()
    {
        var with = ContentFingerprint.Of([BasePack], [Stockroom], AContentHash);
        var without = ContentFingerprint.Of([BasePack], [], AContentHash);

        var difference = with.FirstDifferenceFrom(without);

        Assert.Multiple(() =>
        {
            Assert.That(difference?.Part, Is.EqualTo("the module list"));
            Assert.That(difference?.Expected, Is.EqualTo("module 'testmod:stockroom' version 1.0.0"));
            Assert.That(difference?.Found, Is.EqualTo("no module 'testmod:stockroom'"));
        });
    }

    [Test]
    public void FirstDifferenceFrom_AModulesVersionChanged_NamesTheModuleAndBothVersions()
    {
        var older = ContentFingerprint.Of([BasePack], [Stockroom], AContentHash);
        var newer = ContentFingerprint.Of([BasePack], [Module("testmod:stockroom", 1, 0, 1)], AContentHash);

        var difference = older.FirstDifferenceFrom(newer);

        Assert.Multiple(() =>
        {
            Assert.That(difference?.Expected, Is.EqualTo("module 'testmod:stockroom' version 1.0.0"));
            Assert.That(difference?.Found, Is.EqualTo("module 'testmod:stockroom' version 1.0.1"));
        });
    }

    // The packs and the modules agree part for part by the time the hash is reached, which is what lets a
    // refusal say the two hold the same packs and modules and different content.
    [Test]
    public void FirstDifferenceFrom_OnlyTheContentOfAPackChanged_NamesTheContentHash()
    {
        var one = ContentFingerprint.Of([BasePack, DataMod], [Stockroom], AContentHash);
        var edited = ContentFingerprint.Of([BasePack, DataMod], [Stockroom], AnotherContentHash);

        var difference = one.FirstDifferenceFrom(edited);

        Assert.Multiple(() =>
        {
            Assert.That(difference?.Part, Is.EqualTo("the content hash"));
            Assert.That(difference?.Expected, Is.EqualTo("0x0123456789ABCDEF"));
            Assert.That(difference?.Found, Is.EqualTo("0xFEDCBA9876543210"));
        });
    }

    [Test]
    public void FirstDifferenceFrom_TheSameThreeParts_IsNull()
    {
        var one = ContentFingerprint.Of([BasePack, DataMod], [Stockroom], AContentHash);
        var same = ContentFingerprint.Of([BasePack, DataMod], [Stockroom], AContentHash);

        Assert.Multiple(() =>
        {
            Assert.That(one.FirstDifferenceFrom(same), Is.Null);
            Assert.That(same.Value, Is.EqualTo(one.Value));
        });
    }

    [Test]
    public void ReasonItDiffersFrom_APackTheOtherDidNotLoad_ReadsAsTheDifferenceDoes()
    {
        var with = ContentFingerprint.Of([BasePack, DataMod], [Stockroom], AContentHash);
        var without = ContentFingerprint.Of([BasePack], [Stockroom], AContentHash);

        Assert.That(
            with.ReasonItDiffersFrom(without),
            Is.EqualTo(with.FirstDifferenceFrom(without)?.Reason).And.EqualTo(
                "the pack list differs: pack 'testpack.mod' 2.1.0 here and pack 'testpack.mod' missing in the "
                + "other fingerprint."));
    }

    [Test]
    public void WithItsParts_AFingerprintOfAPackAndAModule_NamesTheNumberAndAllThreeParts()
    {
        var fingerprint = ContentFingerprint.Of([BasePack, DataMod], [Stockroom], AContentHash);

        Assert.That(
            fingerprint.WithItsParts(),
            Is.EqualTo(
                fingerprint + " (packs: 'testpack.base' 1.0.0, 'testpack.mod' 2.1.0; modules: 'testmod:stockroom' "
                + "1.0.0; content 0x0123456789ABCDEF)"));
    }

    [Test]
    public void WithItsParts_AFingerprintOfNeitherPacksNorModules_SaysSoRatherThanTrailingOff()
    {
        var fingerprint = ContentFingerprint.Of([], [], AContentHash);

        Assert.That(
            fingerprint.WithItsParts(),
            Is.EqualTo(fingerprint + " (packs: none; modules: none; content 0x0123456789ABCDEF)"));
    }

    // The modules are held by ID whoever hands them in, so a host that registered them in another order
    // claims the same number: two peers cannot be refused over an order that means nothing.
    [Test]
    public void Of_TheModulesInAnotherOrder_IsTheSameFingerprint()
    {
        var floor = Module("testmod:floor", 1, 0, 0);
        var one = ContentFingerprint.Of([BasePack], [Stockroom, floor], AContentHash);
        var other = ContentFingerprint.Of([BasePack], [floor, Stockroom], AContentHash);

        Assert.Multiple(() =>
        {
            Assert.That(other.Value, Is.EqualTo(one.Value));
            Assert.That(one.FirstDifferenceFrom(other), Is.Null);
        });
    }

    private static FingerprintedPack Pack(string id, int major, int minor, int patch) =>
        new(id, new PackVersion(major, minor, patch));

    private static FingerprintedModule Module(string id, int major, int minor, int patch) =>
        new(new Economicon.Core.NamespacedId(id), new ModuleVersion(major, minor, patch));
}

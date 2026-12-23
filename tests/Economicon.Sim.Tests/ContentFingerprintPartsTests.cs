// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The comparison a session start, a save and a replay all refuse by: the first of the parts that differs,
/// named on both sides. Built from parts here rather than from packs on disk, because that is how a
/// fingerprint read off the wire arrives and because the parts are the whole of what the comparison sees.
/// </summary>
internal sealed class ContentFingerprintPartsTests
{
    private const ulong AContentHash = 0x0123_4567_89AB_CDEF;
    private const ulong AnotherContentHash = 0xFEDC_BA98_7654_3210;

    private static readonly FingerprintedPack BasePack = Pack("testpack.base", 1, 0, 0);
    private static readonly FingerprintedPack DataMod = Pack("testpack.mod", 2, 1, 0);
    private static readonly FingerprintedModule Stockroom = Module("testmod:stockroom", 1, 0, 0);

    // Two builds of one mod's one file, which is what a modder who rebuilds without touching his version
    // leaves behind, and the private library beside it, which no manifest names.
    private static readonly FingerprintedCode ModBuilt =
        new("testpack.mod", "code/TestMod.dll", 0xAAAA_BBBB_CCCC_DDDD);

    private static readonly FingerprintedCode ModRebuilt =
        new("testpack.mod", "code/TestMod.dll", 0x1111_2222_3333_4444);

    private static readonly FingerprintedCode ModLibrary =
        new("testpack.mod", "code/TestLibrary.dll", 0x5555_6666_7777_8888);

    private static readonly FingerprintedCode BasePackCode =
        new("testpack.base", "code/Base.dll", 0x0909_0909_0909_0909);

    [Test]
    public void FirstDifferenceFrom_APackTheOtherDidNotLoad_NamesItWithItsVersionAndMissingOnTheOther()
    {
        var with = ContentFingerprint.Of([BasePack, DataMod], [Stockroom], [], AContentHash);
        var without = ContentFingerprint.Of([BasePack], [Stockroom], [], AContentHash);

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
        var without = ContentFingerprint.Of([BasePack], [Stockroom], [], AContentHash);
        var with = ContentFingerprint.Of([BasePack, DataMod], [Stockroom], [], AContentHash);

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
        var order = ContentFingerprint.Of([BasePack, DataMod], [Stockroom], [], AContentHash);
        var swapped = ContentFingerprint.Of([DataMod, BasePack], [Stockroom], [], AContentHash);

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
        var older = ContentFingerprint.Of([BasePack, DataMod], [Stockroom], [], AContentHash);
        var newer = ContentFingerprint.Of([BasePack, Pack("testpack.mod", 2, 2, 0)], [Stockroom], [], AContentHash);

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
        var twice = ContentFingerprint.Of([BasePack, BasePack], [Stockroom], [], AContentHash);
        var once = ContentFingerprint.Of([BasePack], [Stockroom], [], AContentHash);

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
        var once = ContentFingerprint.Of([BasePack], [Stockroom], [], AContentHash);
        var twice = ContentFingerprint.Of([BasePack, BasePack], [Stockroom], [], AContentHash);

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
        var with = ContentFingerprint.Of([BasePack], [Stockroom], [], AContentHash);
        var without = ContentFingerprint.Of([BasePack], [], [], AContentHash);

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
        var older = ContentFingerprint.Of([BasePack], [Stockroom], [], AContentHash);
        var newer = ContentFingerprint.Of([BasePack], [Module("testmod:stockroom", 1, 0, 1)], [], AContentHash);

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
        var one = ContentFingerprint.Of([BasePack, DataMod], [Stockroom], [], AContentHash);
        var edited = ContentFingerprint.Of([BasePack, DataMod], [Stockroom], [], AnotherContentHash);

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
        var one = ContentFingerprint.Of([BasePack, DataMod], [Stockroom], [], AContentHash);
        var same = ContentFingerprint.Of([BasePack, DataMod], [Stockroom], [], AContentHash);

        Assert.Multiple(() =>
        {
            Assert.That(one.FirstDifferenceFrom(same), Is.Null);
            Assert.That(same.Value, Is.EqualTo(one.Value));
        });
    }

    [Test]
    public void ReasonItDiffersFrom_APackTheOtherDidNotLoad_ReadsAsTheDifferenceDoes()
    {
        var with = ContentFingerprint.Of([BasePack, DataMod], [Stockroom], [], AContentHash);
        var without = ContentFingerprint.Of([BasePack], [Stockroom], [], AContentHash);

        Assert.That(
            with.ReasonItDiffersFrom(without),
            Is.EqualTo(with.FirstDifferenceFrom(without)?.Reason).And.EqualTo(
                "the pack list differs: pack 'testpack.mod' 2.1.0 here and pack 'testpack.mod' missing in the "
                + "other fingerprint."));
    }

    [Test]
    public void WithItsParts_AFingerprintOfAPackAndAModule_NamesTheNumberAndAllThreeParts()
    {
        var fingerprint = ContentFingerprint.Of([BasePack, DataMod], [Stockroom], [], AContentHash);

        Assert.That(
            fingerprint.WithItsParts(),
            Is.EqualTo(
                fingerprint + " (packs: 'testpack.base' 1.0.0, 'testpack.mod' 2.1.0; modules: 'testmod:stockroom' "
                + "1.0.0; content 0x0123456789ABCDEF)"));
    }

    [Test]
    public void WithItsParts_AFingerprintOfNeitherPacksNorModules_SaysSoRatherThanTrailingOff()
    {
        var fingerprint = ContentFingerprint.Of([], [], [], AContentHash);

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
        var one = ContentFingerprint.Of([BasePack], [Stockroom, floor], [], AContentHash);
        var other = ContentFingerprint.Of([BasePack], [floor, Stockroom], [], AContentHash);

        Assert.Multiple(() =>
        {
            Assert.That(other.Value, Is.EqualTo(one.Value));
            Assert.That(one.FirstDifferenceFrom(other), Is.Null);
        });
    }

    // The one difference a version cannot show: the same packs, the same modules and the same defs, and the
    // mod rebuilt. Without the code part the two sides would agree on every part and run different code.
    [Test]
    public void FirstDifferenceFrom_AModRebuiltUnderTheSameVersion_NamesThePackAndItsFileOnBothSides()
    {
        var built = ContentFingerprint.Of([BasePack, DataMod], [Stockroom], [ModBuilt], AContentHash);
        var rebuilt = ContentFingerprint.Of([BasePack, DataMod], [Stockroom], [ModRebuilt], AContentHash);

        var difference = built.FirstDifferenceFrom(rebuilt);

        Assert.Multiple(() =>
        {
            Assert.That(difference?.Part, Is.EqualTo("the pack code"));
            Assert.That(
                difference?.Expected,
                Is.EqualTo("pack 'testpack.mod' file 'code/TestMod.dll' 0xAAAABBBBCCCCDDDD"));
            Assert.That(
                difference?.Found,
                Is.EqualTo("pack 'testpack.mod' file 'code/TestMod.dll' 0x1111222233334444"));
            Assert.That(rebuilt.Value, Is.Not.EqualTo(built.Value));
        });
    }

    // The code is held by pack and then by file, so a pack that brought code on one side alone reads as that
    // pack: the files of every other pack after it in that order have not moved.
    [Test]
    public void FirstDifferenceFrom_ACodePackTheOtherDidNotLoad_NamesThatPackAndNotTheFilesAfterIt()
    {
        var with = ContentFingerprint.Of(
            [BasePack, DataMod], [Stockroom], [BasePackCode, ModBuilt], AContentHash);
        var without = ContentFingerprint.Of([BasePack, DataMod], [Stockroom], [ModBuilt], AContentHash);

        var difference = with.FirstDifferenceFrom(without);

        Assert.Multiple(() =>
        {
            Assert.That(difference?.Part, Is.EqualTo("the pack code"));
            Assert.That(difference?.Expected, Is.EqualTo("the code of pack 'testpack.base'"));
            Assert.That(difference?.Found, Is.EqualTo("no code from pack 'testpack.base'"));
        });
    }

    [Test]
    public void FirstDifferenceFrom_ACodePackThisOneDidNotLoad_NamesItAsNoCodeHere()
    {
        var without = ContentFingerprint.Of([BasePack, DataMod], [Stockroom], [ModBuilt], AContentHash);
        var with = ContentFingerprint.Of(
            [BasePack, DataMod], [Stockroom], [BasePackCode, ModBuilt], AContentHash);

        var difference = without.FirstDifferenceFrom(with);

        Assert.Multiple(() =>
        {
            Assert.That(difference?.Expected, Is.EqualTo("no code from pack 'testpack.base'"));
            Assert.That(difference?.Found, Is.EqualTo("the code of pack 'testpack.base'"));
        });
    }

    // A private library the mod's new build needs and its old one did not: the same pack on both sides, so
    // the difference is inside it and has to name the file.
    [Test]
    public void FirstDifferenceFrom_AFileOnePackGainedWithinTheSamePack_NamesTheFileAndSaysTheOtherHasItNot()
    {
        var withLibrary = ContentFingerprint.Of(
            [DataMod], [Stockroom], [ModBuilt, ModLibrary], AContentHash);
        var without = ContentFingerprint.Of([DataMod], [Stockroom], [ModBuilt], AContentHash);

        var difference = withLibrary.FirstDifferenceFrom(without);

        Assert.Multiple(() =>
        {
            Assert.That(
                difference?.Expected,
                Is.EqualTo("pack 'testpack.mod' file 'code/TestLibrary.dll' 0x5555666677778888"));
            Assert.That(difference?.Found, Is.EqualTo("pack 'testpack.mod' has no file 'code/TestLibrary.dll'"));
        });
    }

    // Rebuilding a mod usually edits its defs too. The code is walked before the content hash, so what a
    // player is told is the thing he did - the mod was rebuilt - and not a number he cannot act on.
    [Test]
    public void FirstDifferenceFrom_TheCodeAndTheContentHashBothChanged_NamesTheCode()
    {
        var built = ContentFingerprint.Of([DataMod], [Stockroom], [ModBuilt], AContentHash);
        var rebuilt = ContentFingerprint.Of([DataMod], [Stockroom], [ModRebuilt], AnotherContentHash);

        Assert.That(built.FirstDifferenceFrom(rebuilt)?.Part, Is.EqualTo("the pack code"));
    }

    // The code is held by pack and file whoever hands it in, as the modules are held by ID: a host that
    // listed its packs' files in another order claims the same number.
    [Test]
    public void Of_TheCodeInAnotherOrder_IsTheSameFingerprint()
    {
        var one = ContentFingerprint.Of([DataMod], [Stockroom], [ModBuilt, ModLibrary], AContentHash);
        var other = ContentFingerprint.Of([DataMod], [Stockroom], [ModLibrary, ModBuilt], AContentHash);

        Assert.Multiple(() =>
        {
            Assert.That(other.Value, Is.EqualTo(one.Value));
            Assert.That(one.FirstDifferenceFrom(other), Is.Null);
        });
    }

    [Test]
    public void WithItsParts_AFingerprintOfAPackThatBroughtCode_NamesTheCodeBesideTheOtherParts()
    {
        var fingerprint = ContentFingerprint.Of([DataMod], [Stockroom], [ModBuilt], AContentHash);

        Assert.That(
            fingerprint.WithItsParts(),
            Is.EqualTo(
                fingerprint + " (packs: 'testpack.mod' 2.1.0; modules: 'testmod:stockroom' 1.0.0; code: "
                + "'testpack.mod' 'code/TestMod.dll' 0xAAAABBBBCCCCDDDD; content 0x0123456789ABCDEF)"));
    }

    // A run no pack brought code to has no code to spell out, and a refusal of two such runs reads exactly
    // as it read before this part existed (work/m6-code-fingerprint/goal.md, *Nothing moves without code
    // mods*): the part is named only where there is code to name.
    [Test]
    public void WithItsParts_AFingerprintOfPacksThatBroughtNoCode_LeavesTheCodeOut()
    {
        var fingerprint = ContentFingerprint.Of([DataMod], [Stockroom], [], AContentHash);

        Assert.That(
            fingerprint.WithItsParts(),
            Is.EqualTo(
                fingerprint + " (packs: 'testpack.mod' 2.1.0; modules: 'testmod:stockroom' 1.0.0; "
                + "content 0x0123456789ABCDEF)"));
    }

    // Nothing of the part is taken on trust from the side that sent it: the number is folded from the parts
    // here, so a peer that claims a number its own code does not add up to is refused.
    [Test]
    public void Of_ACodePartAddedToTheSamePacksAndModules_IsADifferentNumber()
    {
        var without = ContentFingerprint.Of([DataMod], [Stockroom], [], AContentHash);
        var with = ContentFingerprint.Of([DataMod], [Stockroom], [ModBuilt], AContentHash);

        Assert.Multiple(() =>
        {
            Assert.That(with.Value, Is.Not.EqualTo(without.Value));
            Assert.That(with.Code, Is.EqualTo(new[] { ModBuilt }));
        });
    }

    private static FingerprintedPack Pack(string id, int major, int minor, int patch) =>
        new(id, new PackVersion(major, minor, patch));

    private static FingerprintedModule Module(string id, int major, int minor, int patch) =>
        new(new Economicon.Core.NamespacedId(id), new ModuleVersion(major, minor, patch));
}

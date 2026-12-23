// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// What a save records of the content its world was built from (design section 6): the fingerprint of the
/// load, whose pack list and content hash the head carries and whose module list is the one the head
/// already holds, so a save browser says which mods a save needs before any of its world is read.
/// </summary>
public class SaveContentTests
{
    /// <summary>The packs such a world loaded, in the order they were loaded in.</summary>
    internal static readonly FingerprintedPack[] Packs =
    [
        new("sample", new PackVersion(1, 0, 0)),
        new("weather", new PackVersion(2, 3, 4)),
    ];

    /// <summary>
    /// The code those packs brought, as a fingerprint holds it: which pack carried the file, which file of
    /// it, and the hash of the bytes that were loaded. Two entries, so a save proves it keeps a list.
    /// </summary>
    internal static readonly FingerprintedCode[] Code =
    [
        new("sample", "code/sample.dll", 0x1122_3344_5566_7788),
        new("weather", "code/weather.dll", 0x99AA_BBCC_DDEE_FF00),
    ];

    /// <summary>
    /// How many packs take more bytes to name than a head holds: each costs its length, its ID and its three
    /// version numbers, so this many of the IDs below are past the limit whatever else the head names.
    /// </summary>
    private const int PacksPastWhatAHeadHolds =
        (SaveFormat.HeadByteLimit / (sizeof(uint) + PackIdLength + (3 * sizeof(int)))) + 1;

    private const int PackIdLength = 40;

    // Some hash over the defs of those packs: what the hash is of is the content system's business, and what
    // a save does with it is carry it unchanged.
    private const ulong TheHashOfItsDefs = 0x0123_4567_89AB_CDEF;

    // The hash the first pack's assembly has after a rebuild: the same pack, version and file, other bytes.
    private const ulong TheHashOfTheRebuild = 0xFEDC_BA98_7654_3210;

    // The module a code mod of one of those packs registers, which a world without that mod has not got.
    private static readonly NamespacedId TheCodeModsModule = new("weather:season");

    /// <summary>The fingerprint of a world built over those packs, on the module such a world holds.</summary>
    internal static ContentFingerprint OfThosePacks() =>
        ContentFingerprint.Of(Packs, Saves.Fingerprinted(Saves.Modules), [], TheHashOfItsDefs);

    /// <summary>The same world, built over packs one of which carried code of its own.</summary>
    internal static ContentFingerprint OfThosePacksAndTheirCode() =>
        ContentFingerprint.Of(Packs, Saves.Fingerprinted(Saves.Modules), Code, TheHashOfItsDefs);

    // A save browser lists the mods a save needs without reading any of its world, so the pack list has to
    // come out of the head alone. The bug this test catches is a head that records the fingerprint as one
    // number: the packs would be in the save but unreadable without loading the content they name.
    [Test]
    public void ReadMetadata_OfASaveWrittenOverPacks_NamesEveryPackInLoadOrderWithTheFingerprintTheWorldHad()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        var content = OfThosePacks();
        using var saved = new MemoryStream(
            Saves.BytesOf(WorldSnapshot.Of(world), SavedStoreVersion.AllOf(world), session: null, content));

        var metadata = SaveReader.ReadMetadata(saved, Saves.Limits);

        Assert.Multiple(() =>
        {
            Assert.That(metadata.Content!.Packs, Is.EqualTo(Packs), "the packs the world loaded, in load order");
            Assert.That(metadata.Content.ContentHash, Is.EqualTo(TheHashOfItsDefs), "the hash over their defs");
            Assert.That(metadata.Content.Modules, Is.EqualTo(content.Modules), "the modules, from the head");
            Assert.That(metadata.Content.Value, Is.EqualTo(content.Value), "the fingerprint as one number");
        });
    }

    // A world built over no pack at all still has a fingerprint, and a save of it carries the hash an empty
    // load has rather than nothing: a build that loaded nothing either agrees with it.
    [Test]
    public void ReadMetadata_OfASaveWrittenOverNoPack_ReadsBackTheFingerprintOfALoadWithNoPack()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        var content = ContentFingerprint.Of([], Saves.Fingerprinted(Saves.Modules), [], TheHashOfItsDefs);
        using var saved = new MemoryStream(
            Saves.BytesOf(WorldSnapshot.Of(world), SavedStoreVersion.AllOf(world), session: null, content));

        var metadata = SaveReader.ReadMetadata(saved, Saves.Limits);

        Assert.Multiple(() =>
        {
            Assert.That(metadata.Content!.Packs, Is.Empty, "no pack was loaded");
            Assert.That(metadata.Content.ContentHash, Is.EqualTo(TheHashOfItsDefs));
            Assert.That(metadata.Content.Value, Is.EqualTo(content.Value), "the fingerprint as one number");
        });
    }

    // A host that fingerprints nothing writes a save with an empty fingerprint block, which is what every
    // save written before a build computed one holds: it reads back as a save naming no content, not as a
    // refusal and not as a fingerprint of nothing.
    [Test]
    public void ReadMetadata_OfASaveThatNamesNoContent_ReadsBackNoFingerprintAndAHeadOfTheSameBytes()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        using var saved = new MemoryStream(
            Saves.BytesOf(WorldSnapshot.Of(world), SavedStoreVersion.AllOf(world), session: null));

        var metadata = SaveReader.ReadMetadata(saved, Saves.Limits);

        Assert.Multiple(() =>
        {
            Assert.That(metadata.Content, Is.Null, "the save names no content");
            Assert.That(saved.Position, Is.EqualTo(Saves.HeadBytesOfSuchASave), "the head it always was");
        });
    }

    // A save made under other mods is not refused for that: the goal of this milestone is that a load says
    // what differs and goes on, and only state that needs content which is gone stops it (goal.md, "Done
    // when"). The bug this test catches is a loader that compares fingerprints and refuses on a mismatch.
    [Test]
    public void Load_OfASaveFingerprintedOverOtherContent_LoadsTheWorldAndOnlyReportsTheDifference()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        var save = Saves.BytesOf(
            WorldSnapshot.Of(world), SavedStoreVersion.AllOf(world), session: null, OfThosePacks());
        var loadedNow = ContentFingerprint.Of(
            [Packs[0]], Saves.Fingerprinted(Saves.Modules), [], TheHashOfItsDefs);
        using var loading = new SnapshotHost();
        var loaded = loading.Build(new TradeModule());

        var load = SaveReader.Load(new MemoryStream(save, writable: false), loaded, Saves.Limits);

        Assert.Multiple(() =>
        {
            Assert.That(
                WorldLook.StateHashOf(loaded),
                Is.EqualTo(world.FinalStateHash()),
                "the world loaded although the content differs");
            Assert.That(
                load.Metadata.Content!.ReasonItDiffersFrom(loadedNow),
                Does.Contain("weather"),
                "the pack the save had and the build has not");
        });
    }

    // The head holds 64 KiB, and a pack list is the one part of it a player's mod folder decides the size
    // of. The bug this test catches is a writer that grows the head to fit whatever it is given, which would
    // write a save no reader of this format takes.
    [Test]
    public void Write_OfMorePacksThanAHeadHolds_IsRefusedNamingTheLimitAndWritesNothing()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        var content = ContentFingerprint.Of(
            ManyPacks(PacksPastWhatAHeadHolds), Saves.Fingerprinted(Saves.Modules), [], TheHashOfItsDefs);
        using var written = new MemoryStream();

        var refusal = Assert.Throws<ByteFormatException>(() => SaveWriter.Write(
            written,
            new SaveContents
            {
                Snapshot = WorldSnapshot.Of(world),
                Modules = Saves.Modules,
                Stores = SavedStoreVersion.AllOf(world),
                Content = content,
            }))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.Message, Does.Contain("the limit is 65536"));
            Assert.That(written.Length, Is.Zero, "no save reached the stream");
            Assert.That(world.Tick, Is.EqualTo(Saves.FewTicks), "the world is as it was");
        });
    }

    // A load holds one pack of a name, so a head naming one twice was not written by a load: the file is
    // refused rather than read, which keeps every list a fingerprint comparison sees one pack to a name.
    [Test]
    public void ReadMetadata_OfASaveNamingAPackTwice_IsRefusedSayingWhereBothAre()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        var twice = ContentFingerprint.Of(
            [Packs[0], Packs[0]], Saves.Fingerprinted(Saves.Modules), [], TheHashOfItsDefs);
        using var saved = new MemoryStream(
            Saves.BytesOf(WorldSnapshot.Of(world), SavedStoreVersion.AllOf(world), session: null, twice));

        var refusal = Assert.Throws<ByteFormatException>(() => SaveReader.ReadMetadata(saved, Saves.Limits))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Is.EqualTo("pack"));
            Assert.That(refusal.Message, Does.Contain("'sample' twice, at positions 1 and 2"));
        });
    }

    // The fingerprint block holds the hash over the defs, which this build takes as eight bytes: a block of
    // any other length was written by something else, so it is refused rather than read as a hash of its
    // first bytes.
    [TestCase(4)]
    [TestCase(16)]
    public void ReadMetadata_OfASaveWhoseFingerprintIsNotAHash_IsRefusedNamingTheBytesItHolds(int bytes)
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        var save = Saves.WithAFingerprintOf(
            Saves.BytesOf(WorldSnapshot.Of(world), SavedStoreVersion.AllOf(world), session: null), bytes);

        var refusal = Assert.Throws<ByteFormatException>(() => SaveReader.ReadMetadata(
            new MemoryStream(save, writable: false), Saves.Limits))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Is.EqualTo("content fingerprint"));
            Assert.That(refusal.Offset, Is.EqualTo(Saves.FingerprintAt));
            Assert.That(refusal.Message, Does.Contain("8 bytes"));
        });
    }

    // A save browser says which mod code a save needs before a byte of its world is read, so the code part
    // comes out of the head as the packs do. The bug this test catches is a writer that drops the part: the
    // save would claim a run that loaded no code at all, and two builds of one mod would read as one run.
    [Test]
    public void ReadMetadata_OfASaveWrittenOverPacksThatBroughtCode_NamesEveryAssemblyWithTheHashItWasLoadedFrom()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        var content = OfThosePacksAndTheirCode();
        using var saved = new MemoryStream(
            Saves.BytesOf(WorldSnapshot.Of(world), SavedStoreVersion.AllOf(world), session: null, content));

        var metadata = SaveReader.ReadMetadata(saved, Saves.Limits);

        Assert.Multiple(() =>
        {
            Assert.That(metadata.Content!.Code, Is.EqualTo(Code), "every assembly the packs brought");
            Assert.That(metadata.Content.Value, Is.EqualTo(content.Value), "the fingerprint as one number");
            Assert.That(metadata.FormatVersion, Is.EqualTo(SaveFormat.Version), "the version that records code");
        });
    }

    // Nothing moves without code mods (goal.md): a save of packs that brought none is written at the version
    // that came before the code part, in the bytes that version wrote. The bug this test catches is a writer
    // that raises the version for every save, which would move the bytes of every save a game with no code
    // mods writes and make them unreadable to the build before this one.
    [Test]
    public void ReadMetadata_OfASaveOverPacksThatBroughtNoCode_IsOfTheFormatVersionFromBeforeTheCodePart()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        var content = OfThosePacks();
        using var saved = new MemoryStream(
            Saves.BytesOf(WorldSnapshot.Of(world), SavedStoreVersion.AllOf(world), session: null, content));

        var metadata = SaveReader.ReadMetadata(saved, Saves.Limits);

        Assert.Multiple(() =>
        {
            Assert.That(metadata.FormatVersion, Is.EqualTo(SaveFormat.VersionBeforeCode));
            Assert.That(metadata.Content!.Code, Is.Empty, "the packs brought no code");
            Assert.That(metadata.Content.Value, Is.EqualTo(content.Value), "the number it always was");
        });
    }

    // goal.md, "Saves": a mod rebuilt under the same version is not a changed module, so a save made with
    // one build and loaded with the other is not refused for that alone - and what the build owes the player
    // is to say so. The bug this test catches is either failure: a load that refuses every save made before
    // a mod update, and one that says nothing and plays the world out differently without a word.
    [Test]
    public void Load_OfASaveWhoseModWasRebuiltUnderTheSameVersion_LoadsTheWorldAndNamesThePackWhoseCodeChanged()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        var save = Saves.BytesOf(
            WorldSnapshot.Of(world), SavedStoreVersion.AllOf(world), session: null, OfThosePacksAndTheirCode());
        var rebuilt = ContentFingerprint.Of(
            Packs,
            Saves.Fingerprinted(Saves.Modules),
            [Code[0] with { Hash = TheHashOfTheRebuild }, Code[1]],
            TheHashOfItsDefs);
        using var loading = new SnapshotHost();
        var loaded = loading.Build(new TradeModule());

        var load = SaveReader.Load(new MemoryStream(save, writable: false), loaded, Saves.Limits);

        var changed = load.Metadata.Content!.TheCodeDifferenceFrom(rebuilt);
        Assert.Multiple(() =>
        {
            Assert.That(
                WorldLook.StateHashOf(loaded),
                Is.EqualTo(world.FinalStateHash()),
                "the world loaded although the mod was rebuilt");
            Assert.That(changed?.Part, Is.EqualTo(ContentDifference.ThePackCode));
            Assert.That(changed?.Expected, Does.Contain("pack 'sample' file 'code/sample.dll'"));
            Assert.That(changed?.Found, Does.Contain("pack 'sample' file 'code/sample.dll'"));
            Assert.That(changed?.Expected, Is.Not.EqualTo(changed?.Found), "the two builds hash differently");
        });
    }

    // goal.md, "Saves": a save whose code mod is gone is refused by the rule that was already there - the
    // world has not got the module that mod registered - and the code part changes nothing about it. The bug
    // this test catches is a reader that judges the code it reads before the modules the world must have.
    [Test]
    public void Load_OfASaveWhoseCodeModIsGone_IsRefusedByTheModuleListNamingTheModuleTheWorldHasNot()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        SavedModule[] withTheMod = [.. Saves.Modules, new(TheCodeModsModule, new ModuleVersion(1, 0, 0))];
        var save = Saves.BytesOf(
            WorldSnapshot.Of(world),
            withTheMod,
            SavedStoreVersion.AllOf(world),
            session: null,
            ContentFingerprint.Of(Packs, Saves.Fingerprinted(withTheMod), Code, TheHashOfItsDefs));
        using var loading = new SnapshotHost();
        var loaded = loading.Build(new TradeModule());

        var refusal = Assert.Throws<ByteFormatException>(
            () => SaveReader.Load(new MemoryStream(save, writable: false), loaded, Saves.Limits))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Is.EqualTo("modules"));
            Assert.That(refusal.Message, Does.Contain($"'{TheCodeModsModule}' 1.0.0 is in the save"));
            Assert.That(loaded.Tick, Is.Zero, "the world is as it was");
        });
    }

    // A save is untrusted input wherever it came from, so the code list is judged against the caller's own
    // numbers as every other list of the head is. The bug this test catches is a reader that makes an array
    // of whatever the file asks it for.
    [Test]
    public void ReadMetadata_OfASaveNamingMoreCodeFilesThanTheCallerAllows_IsRefusedNamingTheLimit()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        using var saved = new MemoryStream(Saves.BytesOf(
            WorldSnapshot.Of(world), SavedStoreVersion.AllOf(world), session: null, OfThosePacksAndTheirCode()));

        var refusal = Assert.Throws<ByteFormatException>(
            () => SaveReader.ReadMetadata(saved, Saves.Limits with { MaxCodeFiles = 1 }))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Is.EqualTo("pack code (Count)"));
            Assert.That(refusal.Message, Does.Contain("over the limit of 1"));
        });
    }

    /// <summary>
    /// As many packs as a test asks for, each with an ID of its own: what a head too small to hold a pack
    /// list needs, since a load of that many mods is not something a test can build.
    /// </summary>
    private static FingerprintedPack[] ManyPacks(int count)
    {
        var packs = new FingerprintedPack[count];
        for (var at = 0; at < count; at++)
        {
            var id = at.ToString(CultureInfo.InvariantCulture).PadLeft(PackIdLength - 3, '0');
            packs[at] = new FingerprintedPack("mod" + id, new PackVersion(1, 0, 0));
        }

        return packs;
    }
}

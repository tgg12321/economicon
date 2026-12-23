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
    /// How many packs take more bytes to name than a head holds: each costs its length, its ID and its three
    /// version numbers, so this many of the IDs below are past the limit whatever else the head names.
    /// </summary>
    private const int PacksPastWhatAHeadHolds =
        (SaveFormat.HeadByteLimit / (sizeof(uint) + PackIdLength + (3 * sizeof(int)))) + 1;

    private const int PackIdLength = 40;

    // Some hash over the defs of those packs: what the hash is of is the content system's business, and what
    // a save does with it is carry it unchanged.
    private const ulong TheHashOfItsDefs = 0x0123_4567_89AB_CDEF;

    /// <summary>The fingerprint of a world built over those packs, on the module such a world holds.</summary>
    internal static ContentFingerprint OfThosePacks() =>
        ContentFingerprint.Of(Packs, Saves.Fingerprinted(Saves.Modules), [], TheHashOfItsDefs);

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

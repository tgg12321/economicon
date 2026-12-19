// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A save comes off a disk, out of a cloud sync or from another player, which is untrusted input (design
/// section 8): every part of it is read under the limits the caller passed, so a host that trusts a save
/// less hands tighter numbers over and they reach every section of the file
/// (work/m2-saves/goal.md, "Untrusted bytes").
/// </summary>
public class SaveLimitTests
{
    /// <summary>A fingerprint longer than the limit a test passes, in the bytes a save writes it as.</summary>
    private const int FingerprintBytes = 16;

    // The fingerprint is the one block of a save's head whose length the bytes themselves choose, so it is
    // where a reader holding a default of its own instead of the caller's number would show. The bug this
    // test catches is a head read that takes a fingerprint of any size the file claims up to a limit no
    // caller chose.
    [Test]
    public void Load_AFingerprintLongerThanTheLimit_IsRefusedNamingTheLimitAndTheSection()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        var save = Saves.WithAFingerprintOf(
            Saves.BytesOf(WorldSnapshot.Of(world), SavedStoreVersion.AllOf(world), session: null),
            FingerprintBytes);
        using var loading = new SnapshotHost();
        var loaded = loading.Build(new TradeModule());

        var refusal = Assert.Throws<ByteFormatException>(() => SaveReader.Load(
            new MemoryStream(save, writable: false),
            loaded,
            Saves.Limits with { MaxFingerprintBytes = FingerprintBytes - 1 }))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Is.EqualTo("content fingerprint (Block)"));
            Assert.That(refusal.Message, Does.Contain("length 16 is over the limit of 15"));
            Assert.That(refusal.Offset, Is.EqualTo(Saves.FingerprintAt));
        });
    }

    // The pack list is the head's other count the bytes themselves choose: the bug this test catches is a
    // head read that takes as many packs as a file names rather than as many as the caller allows.
    [Test]
    public void Load_MorePacksThanTheLimit_IsRefusedNamingTheLimitAndTheSection()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        var save = Saves.BytesOf(
            WorldSnapshot.Of(world),
            SavedStoreVersion.AllOf(world),
            session: null,
            SaveContentTests.OfThosePacks());
        using var loading = new SnapshotHost();
        var loaded = loading.Build(new TradeModule());

        var refusal = Assert.Throws<ByteFormatException>(() => SaveReader.Load(
            new MemoryStream(save, writable: false),
            loaded,
            Saves.Limits with { MaxPacks = SaveContentTests.Packs.Length - 1 }))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Is.EqualTo("packs (Count)"));
            Assert.That(refusal.Message, Does.Contain("count 2 is over the limit of 1"));
        });
    }

    // A save's session names one sequence number per player slot, and the count comes before the numbers:
    // the bug this test catches is a session read that takes any count a chunk claims rather than the slots
    // the caller allows.
    [Test]
    public void Load_MorePlayerSlotsThanTheLimit_IsRefusedNamingTheLimitAndTheSection()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        var save = Saves.BytesOf(
            WorldSnapshot.Of(world), SavedStoreVersion.AllOf(world), Saves.SessionOfThreeSlots());
        using var loading = new SnapshotHost();
        var loaded = loading.Build(new TradeModule());

        var refusal = Assert.Throws<ByteFormatException>(() => SaveReader.Load(
            new MemoryStream(save, writable: false),
            loaded,
            Saves.Limits with { MaxPlayerSlots = Saves.NextSequencePerSlot.Length - 1 }))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Is.EqualTo("slot count (Count)"));
            Assert.That(refusal.Message, Does.Contain("count 3 is over the limit of 2"));
        });
    }

    // Listing a save must respect the file byte budget too: a head cut off by that budget is refused,
    // including a budget of zero, without reading bytes past it.
    [TestCase(0)]
    [TestCase(Saves.HeadBytesOfSuchASave - 1)]
    public void ReadMetadata_AHeadLongerThanTheSaveByteLimit_IsRefusedWithoutReadingPastTheLimit(int limit)
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        using var saved = new MemoryStream(
            Saves.BytesOf(WorldSnapshot.Of(world), SavedStoreVersion.AllOf(world), session: null));

        Assert.Throws<ByteFormatException>(() => SaveReader.ReadMetadata(
            saved, Saves.Limits with { MaxSaveBytes = limit }));

        Assert.That(saved.Position, Is.EqualTo(limit));
    }

    // The budget bounds the head read, so a head that fits exactly remains readable even when the world
    // after it is larger than the budget: browsing does not read the whole save.
    [Test]
    public void ReadMetadata_AHeadExactlyAtTheSaveByteLimit_ReadsTheHead()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        using var saved = new MemoryStream(
            Saves.BytesOf(WorldSnapshot.Of(world), SavedStoreVersion.AllOf(world), session: null));

        var metadata = SaveReader.ReadMetadata(
            saved, Saves.Limits with { MaxSaveBytes = Saves.HeadBytesOfSuchASave });

        Assert.Multiple(() =>
        {
            Assert.That(metadata.Tick, Is.EqualTo(world.Tick));
            Assert.That(saved.Position, Is.EqualTo(Saves.HeadBytesOfSuchASave));
        });
    }
}

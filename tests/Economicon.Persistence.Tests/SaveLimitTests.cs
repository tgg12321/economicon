// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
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
    /// <summary>
    /// Which byte of a save its content fingerprint starts at: the opening bytes, the layout version, the
    /// simulation version and the tick, written out by hand so a change to the layout fails a test.
    /// </summary>
    private const int FingerprintAt = 4 + sizeof(byte) + sizeof(uint) + sizeof(long);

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
        var save = WithAFingerprintOf(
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
            Assert.That(refusal.Offset, Is.EqualTo(FingerprintAt));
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

    // The same save with a content fingerprint of its own: the writer leaves the block empty until M3 hashes
    // the content packs, so a test of the limit on it splices one in where the empty block was.
    private static byte[] WithAFingerprintOf(byte[] save, int bytes)
    {
        var spliced = new byte[save.Length + bytes];
        save.AsSpan(0, FingerprintAt).CopyTo(spliced);
        BinaryPrimitives.WriteUInt32LittleEndian(spliced.AsSpan(FingerprintAt), (uint)bytes);
        save.AsSpan(FingerprintAt + sizeof(uint)).CopyTo(spliced.AsSpan(FingerprintAt + sizeof(uint) + bytes));
        return spliced;
    }
}

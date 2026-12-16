// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Sim;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A save comes off a disk, out of a cloud sync or from another player, so it is untrusted input (design
/// section 8): one larger than the caller's limit, one cut short, one whose world is damaged and one
/// carrying bytes past its last chunk are each refused with <see cref="ByteFormatException"/> saying where,
/// and a refused load allocates by how many bytes the file has, never by what the file claims
/// (work/m2-saves/goal.md, "Untrusted bytes").
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class BadSaveTests
{
    /// <summary>
    /// What a refused load may allocate past twice the file's own bytes: a reader, a decompressor and the
    /// refusal's exception, message and stack trace. The four refusals here measure between 832 and 4,488
    /// bytes against a save of 491 bytes (work/m2-saves/progress.md, T6).
    /// </summary>
    private const int BytesARefusedLoadMayAllocatePastTheFile = 4 * 1024;

    [Test]
    public void Load_OfASaveLargerThanTheCallersLimit_IsRefusedNamingTheLimitAndTheFile()
    {
        var save = ASave();
        var limit = save.Length - 1;
        var limits = Saves.Limits with { MaxSaveBytes = limit };

        var refusal = Assert.Throws<ByteFormatException>(() => Loading(save, limits))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Is.EqualTo("the save"));
            Assert.That(
                refusal.Message,
                Does.Contain(string.Create(CultureInfo.InvariantCulture, $"limit of {limit} bytes")));
            Assert.That(
                BytesARefusedLoadAllocates(save, limits),
                Is.LessThan(WhatARefusedLoadMayAllocate(save)),
                "the bytes a refused load allocates");
        });
    }

    // The last bytes of a save are the end of its session chunk, so a save cut short stops inside a chunk
    // whose length the file already stated: the bug this test catches is a reader that takes the length and
    // reads past what arrived.
    [Test]
    public void Load_OfASaveCutShort_IsRefusedNamingWhereItStops()
    {
        var whole = ASave();
        var cutShort = whole[..^4];

        var refusal = Assert.Throws<ByteFormatException>(() => Loading(cutShort, Saves.Limits))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Does.Contain("chunk"));
            Assert.That(refusal.Offset, Is.InRange(Saves.HeadBytesOfSuchASave, cutShort.Length));
            Assert.That(refusal.Message, Does.Contain("left"));
            Assert.That(
                BytesARefusedLoadAllocates(cutShort, Saves.Limits),
                Is.LessThan(WhatARefusedLoadMayAllocate(cutShort)),
                "the bytes a refused load allocates");
        });
    }

    // A save's world is compressed, and each of its chunks carries a hash of its own bytes: a flipped bit in
    // the first chunk's compressed bytes is what a half-written file or a damaged disk leaves behind.
    [Test]
    public void Load_OfASaveWhoseWorldIsDamaged_IsRefusedNamingTheChunkTheDamageIsIn()
    {
        var damaged = WithABitFlippedAt(
            ASave(),
            Saves.HeadBytesOfSuchASave
                + SaveFormat.ChunkHeaderBytes
                + WrittenSnapshot.FirstChunkHeader
                + WrittenSnapshot.ChunkHeaderBytes);

        var refusal = Assert.Throws<ByteFormatException>(() => Loading(damaged, Saves.Limits))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Does.StartWith("a chunk's"));
            Assert.That(refusal.Offset, Is.EqualTo(WrittenSnapshot.FirstChunkHeader), "where the chunk began");
            Assert.That(
                BytesARefusedLoadAllocates(damaged, Saves.Limits),
                Is.LessThan(WhatARefusedLoadMayAllocate(damaged)),
                "the bytes a refused load allocates");
        });
    }

    // Chunks run to the end of the file, so bytes after the last one are bytes that cannot open a chunk of
    // their own: too few to say what kind they are and how long. A whole chunk of a kind this build does not
    // know is not this - a reader steps over that by design (SaveFormat).
    [Test]
    public void Load_OfASaveWithBytesAfterItsLastChunk_IsRefusedNamingWhereTheyStart()
    {
        var whole = ASave();
        byte[] withStrayBytes = [.. whole, 9, 9, 9];

        var refusal = Assert.Throws<ByteFormatException>(() => Loading(withStrayBytes, Saves.Limits))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Does.Contain("chunk"));
            Assert.That(refusal.Offset, Is.EqualTo(whole.Length + sizeof(byte)));
            Assert.That(
                BytesARefusedLoadAllocates(withStrayBytes, Saves.Limits),
                Is.LessThan(WhatARefusedLoadMayAllocate(withStrayBytes)),
                "the bytes a refused load allocates");
        });
    }

    /// <summary>
    /// What a refused load of <paramref name="save"/> may allocate: the file copied in, which a stream of
    /// unknown length grows into and so may take twice, the snapshot bytes its chunks are joined into, and
    /// what the refusal itself costs. Stated against the file's own length, so a read that allocates by what
    /// the bytes claim rather than by how many of them arrived fails it.
    /// </summary>
    private static long WhatARefusedLoadMayAllocate(byte[] save) =>
        (2 * save.Length) + BytesARefusedLoadMayAllocatePastTheFile;

    private static byte[] ASave()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        return Saves.BytesOf(
            WorldSnapshot.Of(world), SavedStoreVersion.AllOf(world), Saves.SessionOfThreeSlots());
    }

    private static byte[] WithABitFlippedAt(byte[] bytes, int offset)
    {
        var changed = bytes.ToArray();
        changed[offset] ^= 0x01;
        return changed;
    }

    private static void Loading(byte[] save, SaveReadLimits limits)
    {
        using var loading = new SnapshotHost();
        _ = SaveReader.Load(
            new MemoryStream(save, writable: false), loading.Build(new TradeModule()), limits);
    }

    // The world is built once, outside the measurement: a refused load never restores into it, so the same
    // world serves the warm-up run and the measured one.
    private static long BytesARefusedLoadAllocates(byte[] save, SaveReadLimits limits)
    {
        using var loading = new SnapshotHost();
        var into = loading.Build(new TradeModule());
        return Allocation.Measure(1, 1, _ => Refusing(save, into, limits));
    }

    private static void Refusing(byte[] save, World into, SaveReadLimits limits)
    {
        try
        {
            _ = SaveReader.Load(new MemoryStream(save, writable: false), into, limits);
        }
        catch (ByteFormatException)
        {
            // What the test asserted above; here only the bytes it allocates are of interest.
        }
    }
}

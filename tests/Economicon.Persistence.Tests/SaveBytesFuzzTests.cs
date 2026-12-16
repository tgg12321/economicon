// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Buffers.Binary;
using CsCheck;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A save comes off a disk, out of a cloud sync or from another player, which is untrusted input (design
/// section 8). Whatever its bytes are, loading one restores the world or refuses with
/// <see cref="ByteFormatException"/>: it never fails any other way, never runs on without end, and never
/// takes memory by what the bytes claim rather than by the limits its caller passed.
/// </summary>
/// <remarks>
/// Two runs, because a save carries its world compressed and with a hash of every chunk: damage anywhere in
/// the file is nearly always caught by a hash, so the second run damages the world's own uncompressed bytes
/// and writes the file around them as a writer would (work/m2-snapshots/progress.md, T6 follow-up). The
/// first run is the file as it lies on a disk; the second is the state a reader gets out of it.
/// </remarks>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class SaveBytesFuzzTests
{
    /// <summary>
    /// The limits every case is read under: small, so what a case may take is small, and small enough that
    /// a drawn number lands on them.
    /// </summary>
    private static readonly SaveReadLimits Limits = new()
    {
        MaxSaveBytes = 8 * 1024,
        MaxChunkBytes = 4 * 1024,
        MaxSnapshotBytes = 16 * 1024,
        MaxModules = 8,
        MaxStores = 16,
        MaxFingerprintBytes = 64,
        MaxPlayerSlots = 8,
        MaxTurnBytes = 256,
    };

    /// <summary>
    /// What one case may allocate. It is set by the limits above and not by the input's length, which is the
    /// point: a save may claim up to <see cref="SaveReadLimits.MaxSaveBytes"/> of file, whose chunks may
    /// claim up to <see cref="SaveReadLimits.MaxSnapshotBytes"/> of world, so the room a case takes is capped
    /// there however many bytes the input has. The rest is the reader itself, its decompressor, the arrays a
    /// restored world reads its stores into and a refusal's exception, message and stack trace. The worst
    /// case of a fast run measures 8 KiB over the file and 11 KiB over the world's own bytes
    /// (work/m2-saves/progress.md, T6), so this leaves room for a claim up to the snapshot limit and no more.
    /// </summary>
    private const int BytesACaseMayAllocate = 64 * 1024;

    private const int MostRandomBytes = 400;

    /// <summary>
    /// The chunk size the world's own bytes are written back at in the second run: small, so a drawn damage
    /// lands in a chunk's header as often as in its bytes.
    /// </summary>
    private const int WorldChunkSizeBytes = 128;

    // What a length, a count or a version is set to: the values where a width, a sign or a limit turns.
    private static readonly uint[] PrefixEdges =
    [
        0,
        1,
        2,
        0x7F,
        0x80,
        0xFF,
        0x100,
        0xFFFF,
        0x1_0000,
        int.MaxValue - 1,
        int.MaxValue,
        0x8000_0000,
        uint.MaxValue,
        (uint)Limits.MaxSaveBytes,
        (uint)Limits.MaxSaveBytes + 1,
        (uint)Limits.MaxChunkBytes,
        (uint)Limits.MaxChunkBytes + 1,
        (uint)Limits.MaxSnapshotBytes,
        (uint)Limits.MaxStores,
        (uint)Limits.MaxPlayerSlots,
    ];

    // The save the damaged inputs start from, written once: writing one for each of 100,000 cases would take
    // minutes and prove nothing more.
    private static readonly SaveParts Parts = PartsOfASave();

    private static readonly byte[][] Written = [Parts.Whole];

    private static readonly byte[][] WorldsOwnBytes = [Parts.World];

    [Test]
    public void Load_RandomAndDamagedFiles_IsRefusedOrRestoredWithinItsTimeAndMemory() =>
        AssertEveryCaseIsRefusedOrReadWithinItsBounds(Files(), Fuzzing.FastCases);

    [Test]
    [Category("Slow")]
    public void Load_ManyRandomAndDamagedFiles_IsRefusedOrRestoredWithinItsTimeAndMemory() =>
        AssertEveryCaseIsRefusedOrReadWithinItsBounds(Files(), Fuzzing.SlowCases);

    /// <summary>
    /// The measurement itself, under what a loaded machine does to it. A Gen2 collection trims the shared
    /// <see cref="ArrayPool{T}"/>, and a read whose copy chunk is no longer in the pool is charged the
    /// 131,096 bytes its rent costs, though the read before it had taken the same chunk and given it back:
    /// 133,128 B against a bound of 65,536 on a save of three bytes (adversary round 1, finding 2). The trim
    /// is done here by taking that chunk out of the pool after the warm-up read, which is what a trim leaves
    /// behind, and the case must still be measured within its bound.
    /// </summary>
    [Test]
    public void Load_WithTheCopyChunkTakenOutOfThePoolAfterTheWarmUpRead_IsStillMeasuredWithinItsBound()
    {
        using var host = new SnapshotHost();
        var into = host.Build(new TradeModule());
        byte[]? taken = null;

        Fuzzing.AssertEveryCaseIsRefusedOrReadWithinItsBounds(
            Gen.Const(Parts.Whole),
            cases: 1,
            BytesACaseMayAllocate,
            "a save",
            save =>
            {
                Load(save, into);
                taken ??= ArrayPool<byte>.Shared.Rent(WholeFile.CopyChunkBytes);
            });

        ArrayPool<byte>.Shared.Return(taken!);
    }

    [Test]
    public void Load_AFileWhoseWorldsOwnBytesAreRandomOrDamaged_IsRefusedOrRestoredWithinItsTimeAndMemory() =>
        AssertEveryCaseIsRefusedOrReadWithinItsBounds(FilesOfADamagedWorld(), Fuzzing.FastCases);

    [Test]
    [Category("Slow")]
    public void Load_ManyFilesWhoseWorldsOwnBytesAreRandomOrDamaged_IsRefusedOrRestoredWithinItsTimeAndMemory() =>
        AssertEveryCaseIsRefusedOrReadWithinItsBounds(FilesOfADamagedWorld(), Fuzzing.SlowCases);

    private static Gen<byte[]> Files() => Fuzzing.RandomOrDamaged(Written, PrefixEdges, MostRandomBytes);

    private static Gen<byte[]> FilesOfADamagedWorld() =>
        Fuzzing.RandomOrDamaged(WorldsOwnBytes, PrefixEdges, MostRandomBytes).Select(FileHolding);

    private static void AssertEveryCaseIsRefusedOrReadWithinItsBounds(Gen<byte[]> inputs, int cases)
    {
        // One world for the whole run: a refused load leaves the world it was given untouched, and a load
        // read whole leaves it the world the bytes held, which is a world a save loads into as any other is.
        using var host = new SnapshotHost();
        var into = host.Build(new TradeModule());

        Fuzzing.AssertEveryCaseIsRefusedOrReadWithinItsBounds(
            inputs,
            cases,
            BytesACaseMayAllocate,
            "a save",
            save => Load(save, into));
    }

    private static void Load(byte[] save, World into) =>
        _ = SaveReader.Load(new MemoryStream(save, writable: false), into, Limits);

    /// <summary>
    /// A save holding <paramref name="world"/> as the world's own bytes: the head and the session of a save a
    /// writer gave, and between them those bytes compressed and hashed into chunks as the form says, so that
    /// a damage done to them reaches the reader of the state rather than dying on a chunk's hash.
    /// </summary>
    private static byte[] FileHolding(byte[] world)
    {
        var chunked = WrittenSnapshot.ChunkedFrom(world, WorldChunkSizeBytes);
        var header = new byte[SaveFormat.ChunkHeaderBytes];
        header[0] = SaveFormat.SnapshotChunk;
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(sizeof(byte)), (uint)chunked.Length);
        return [.. Parts.Head, .. header, .. chunked, .. Parts.Session];
    }

    // A save a writer gave, taken apart: the head, the world's own bytes with the chunking undone, and the
    // chunks that follow the world, which carry the session. Every write of a snapshot becomes a chunk of
    // its own (FileChunks), so the world of a save is in as many chunks as the snapshot wrote, joined here
    // the way a reader joins them.
    private static SaveParts PartsOfASave()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        var save = Saves.BytesOf(
            WorldSnapshot.Of(world), SavedStoreVersion.AllOf(world), Saves.SessionOfThreeSlots());

        var chunked = new MemoryStream();
        var at = Saves.HeadBytesOfSuchASave;
        while (at < save.Length && save[at] == SaveFormat.SnapshotChunk)
        {
            var length = (int)BinaryPrimitives.ReadUInt32LittleEndian(save.AsSpan(at + sizeof(byte)));
            at += SaveFormat.ChunkHeaderBytes;
            chunked.Write(save.AsSpan(at, length));
            at += length;
        }

        if (chunked.Length == 0)
        {
            throw new InvalidOperationException(
                "A save of this world holds no chunk of a world where its head ends: the head's own length, which this test takes the world's bytes from, is no longer what it was.");
        }

        return new SaveParts(save, save[..Saves.HeadBytesOfSuchASave], WrittenSnapshot.Uncompressed(chunked.ToArray()), save[at..]);
    }

    private sealed record SaveParts(byte[] Whole, byte[] Head, byte[] World, byte[] Session);
}

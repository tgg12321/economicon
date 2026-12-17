// SPDX-License-Identifier: AGPL-3.0-only

using CsCheck;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A snapshot's bytes come out of a save, a replay or another player, which is untrusted input (design
/// section 8). Whatever the bytes are, reading one gives a saved world or refuses with
/// <see cref="ByteFormatException"/>: it never fails any other way, never runs on without end, and never
/// takes memory by what the bytes claim rather than by the limits its caller passed.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class SnapshotBytesFuzzTests
{
    /// <summary>The limits every case is read under: small, so what a case may take is small.</summary>
    private const int MaxChunkBytes = 1024;
    private const int MaxUncompressedBytes = 4 * 1024;

    private const int MostRandomBytes = 400;

    /// <summary>The chunk sizes the snapshots the damaged inputs start from are written at.</summary>
    private static readonly int[] ChunkSizes = [64, 128, 1024];

    /// <summary>
    /// What one case may allocate. It is set by the limits above and not by the input's length, which is the
    /// point: a chunk may claim up to <see cref="MaxChunkBytes"/> uncompressed bytes and a snapshot up
    /// to <see cref="MaxUncompressedBytes"/>, so the room a case takes for them is capped there however
    /// many bytes the input has, and what the state read out of those bytes then costs (the ID table's
    /// arrays, lookups and the strings of every ID) is capped with it. The rest is the reader itself, its
    /// decompressor, the list of chunk sizes and a refusal's exception, message and stack trace.
    /// </summary>
    private const int BytesACaseMayAllocate = 192 * 1024;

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
        MaxChunkBytes,
        MaxChunkBytes + 1,
        MaxUncompressedBytes,
        MaxUncompressedBytes + 1,
    ];

    // The snapshots the damaged inputs start from, written once: a world of every store kind, at chunk
    // sizes that make one chunk, a few and many. Building a world for each of 100,000 cases would take
    // minutes and prove nothing more.
    private static readonly byte[][] Written = WrittenSnapshots();

    [Test]
    public void ReadFrom_RandomAndDamagedBytes_IsRefusedOrReadWithinItsTimeAndMemory() =>
        AssertEveryCaseIsRefusedOrReadWithinItsBounds(Fuzzing.FastCases);

    [Test]
    [Category("Slow")]
    public void ReadFrom_ManyRandomAndDamagedBytes_IsRefusedOrReadWithinItsTimeAndMemory() =>
        AssertEveryCaseIsRefusedOrReadWithinItsBounds(Fuzzing.SlowCases);

    private static void AssertEveryCaseIsRefusedOrReadWithinItsBounds(int cases) =>
        Fuzzing.AssertEveryCaseIsRefusedOrReadWithinItsBounds(
            Fuzzing.RandomOrDamaged(Written, PrefixEdges, MostRandomBytes),
            cases,
            BytesACaseMayAllocate,
            "a snapshot",
            input => _ = WrittenSnapshot.ReadBack(input, MaxChunkBytes, MaxUncompressedBytes));

    private static byte[][] WrittenSnapshots()
    {
        using var host = new SnapshotHost();
        var world = host.Build(new TradeModule());
        world.Advance();
        world.Advance();
        return [.. ChunkSizes.Select(chunk => WrittenSnapshot.BytesOf(world, chunk))];
    }
}

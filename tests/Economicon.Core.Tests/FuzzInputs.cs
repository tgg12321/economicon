// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using CsCheck;

namespace Economicon.Core.Tests;

/// <summary>
/// The inputs of the byte format's fuzz tests: bytes of no meaning, and bytes the writer gave with the
/// damage a file or a peer can do to them (work/m2-binary-format/progress.md, T4).
/// </summary>
internal static class FuzzInputs
{
    private const int MostRandomBytes = 96;

    private const int MostBytesAddedOrLost = 4;

    private const int BitsInAByte = 8;

    // Bytes of no meaning almost never get past a length (three of its four bytes must be zero), so they are
    // one input in four and the rest start from what the writer gave.
    private const int RandomShare = 1;
    private const int ChangedShare = 3;

    private static readonly Gen<byte[]> RandomBytes = Gen.Byte.Array[0, MostRandomBytes];

    // What a length or a count is set to, given what was written there and how many bytes follow it: the
    // numbers either side of the true one, the most bytes and the most eight-byte elements the input could
    // hold and one more of each, and the values where a width, a sign or a limit turns.
    private static readonly PrefixEdge[] PrefixEdges =
    [
        static (written, _) => unchecked(written - 1),
        static (written, _) => unchecked(written + 1),
        static (_, bytesAfter) => unchecked(bytesAfter - 1),
        static (_, bytesAfter) => bytesAfter,
        static (_, bytesAfter) => bytesAfter + 1,
        static (_, bytesAfter) => bytesAfter / sizeof(long),
        static (_, bytesAfter) => (bytesAfter / sizeof(long)) + 1,
        .. new uint[]
        {
            0,
            1,
            0x7F,
            0x80,
            0xFF,
            0x100,
            0xFFFF,
            0x1_0000,
            int.MaxValue - 1,
            int.MaxValue,
            0x8000_0000,
            uint.MaxValue - 1,
            uint.MaxValue,
            NamespacedId.MaxLength,
            NamespacedId.MaxLength + 1,
            ByteLimits.DefaultTextBytes,
            ByteLimits.DefaultTextBytes + 1,
            ByteLimits.DefaultBlockBytes,
            ByteLimits.DefaultBlockBytes + 1,
            ByteLimits.DefaultCount,
            ByteLimits.DefaultCount + 1,
        }.Select(static value => (PrefixEdge)((_, _) => value)),
    ];

    private static readonly Damage[] Damages = [FlipABit, CutShort, AddBytes, LoseBytes];

    // As often left alone as changed, so that some inputs are still whole and some carry one change only.
    private static readonly Gen<PrefixEdge> AnyPrefixEdge =
        Gen.OneOf(Gen.Const<PrefixEdge>(static (written, _) => written), Gen.OneOf(PrefixEdges));

    private static readonly Gen<Damage> AnyDamage =
        Gen.Frequency((1, Gen.Const<Damage>(static (bytes, _, _) => bytes)), (Damages.Length, Gen.OneOf(Damages)));

    private delegate uint PrefixEdge(uint written, uint bytesAfter);

    private delegate byte[] Damage(byte[] bytes, int where, byte[] with);

    public static Gen<byte[]> Of(FuzzedRead read) =>
        Gen.Frequency((RandomShare, RandomBytes), (ChangedShare, Changed(read.Samples)));

    /// <summary>
    /// What the writer gave, with one of its lengths or counts set to an edge, or not, and then with a bit
    /// flipped, its end cut off, bytes added or bytes lost, or none of these.
    /// </summary>
    private static Gen<byte[]> Changed(Gen<WrittenSample> samples) =>
        Gen.Select(
            samples,
            AnyPrefixEdge,
            Gen.Int[0, int.MaxValue],
            AnyDamage,
            Gen.Int[0, int.MaxValue],
            Gen.Byte.Array[1, MostBytesAddedOrLost],
            static (sample, edge, whichPrefix, damage, where, with) =>
                damage(WithAPrefixAtAnEdge(sample, edge, whichPrefix), where, with));

    private static byte[] WithAPrefixAtAnEdge(WrittenSample sample, PrefixEdge edge, int which)
    {
        if (sample.Prefixes.Length == 0)
        {
            return sample.Bytes;
        }

        var start = sample.Prefixes[which % sample.Prefixes.Length];
        var end = start + sizeof(uint);
        var written = BinaryPrimitives.ReadUInt32LittleEndian(sample.Bytes.AsSpan(start));
        var changed = new byte[sizeof(uint)];
        BinaryPrimitives.WriteUInt32LittleEndian(changed, edge(written, (uint)(sample.Bytes.Length - end)));
        return [.. sample.Bytes[..start], .. changed, .. sample.Bytes[end..]];
    }

    private static byte[] FlipABit(byte[] bytes, int where, byte[] with)
    {
        var at = where % bytes.Length;
        return [.. bytes[..at], (byte)(bytes[at] ^ (1 << (with[0] % BitsInAByte))), .. bytes[(at + 1)..]];
    }

    private static byte[] CutShort(byte[] bytes, int where, byte[] with) => bytes[..(where % bytes.Length)];

    private static byte[] AddBytes(byte[] bytes, int where, byte[] with)
    {
        var at = where % (bytes.Length + 1);
        return [.. bytes[..at], .. with, .. bytes[at..]];
    }

    private static byte[] LoseBytes(byte[] bytes, int where, byte[] with)
    {
        var at = where % bytes.Length;
        return [.. bytes[..at], .. bytes[int.Min(at + with.Length, bytes.Length)..]];
    }
}

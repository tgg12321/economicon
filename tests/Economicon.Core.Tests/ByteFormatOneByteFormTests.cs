// SPDX-License-Identifier: AGPL-3.0-only

using CsCheck;
using NUnit.Framework;

namespace Economicon.Core.Tests;

// One value, one byte form: whatever bytes the reader accepts are exactly the bytes the writer gives for the
// value they read as. Without it two different files could hold the same world, and a hash of a world's
// bytes would stop being a hash of the world.
public class ByteFormatOneByteFormTests
{
    // Enough draws that a one-byte kind sees every byte it can hold many times over.
    private const int Cases = 5_000;

    // Any byte, and as often one of the bytes a rule turns on (a bool's 0 and 1 and the first byte past them,
    // the sign bit set and clear), so the inputs a reader accepts are not left to one draw in 128.
    private static readonly Gen<byte> BytesNearTheRules =
        Gen.OneOf<byte>(Gen.Byte, Gen.OneOf<byte>(0, 1, 2, 0x7F, 0x80, 0xFF));

    // Any byte, and as often one that UTF-8 or the ID rule turns on: the first and last bytes of each length
    // of character, the bytes that spell a character the long way or half a surrogate pair, a colon, a
    // capital letter.
    private static readonly Gen<byte> BytesNearTheTextRules = Gen.OneOf<byte>(
        Gen.Byte,
        Gen.OneOf<byte>(
            0x00, 0x7F, 0x80, 0xBF, 0xC0, 0xC1, 0xC2, 0xDF, 0xE0, 0xED, 0xA0, 0xEF, 0xF0, 0xF4, 0x90, 0xF5, 0xFF, (byte)':', (byte)'A'));

    [TestCaseSource(typeof(FixedSizeKind), nameof(FixedSizeKind.All))]
    public void Read_OfAnyBytesTheReaderAccepts_WritesBackAsTheSameBytes(FixedSizeKind kind) =>
        BytesNearTheRules.Array[kind.Size].Sample(input => IsRefusedOrWritesBackTheSame(kind, input), iter: Cases);

    // Random bytes almost never get past a length, so the inputs are what the writer gives, changed a little:
    // one byte replaced (in the length or after it), the end cut off, a byte added. The reader may refuse
    // them or take them; what it takes must be the bytes the writer gives for the value it read.
    [TestCaseSource(typeof(VariableSizeKind), nameof(VariableSizeKind.AllWithAPrefix))]
    public void Read_OfAnyChangedEncodingTheReaderAccepts_WritesBackAsTheSameBytes(VariableSizeKind kind)
    {
        var accepted = 0;

        ChangedALittle(kind.Encodings).Sample(
            input =>
            {
                var same = WritesBackTheSameUnlessRefused(kind, input);
                Interlocked.Add(ref accepted, same is null ? 0 : 1);
                return same ?? true;
            },
            iter: Cases);

        // The property says nothing about inputs the reader refuses, so a good share must get through.
        Assert.That(accepted, Is.GreaterThan(Cases / 4));
    }

    private static Gen<byte[]> ChangedALittle(Gen<byte[]> encodings) =>
        Gen.Select(encodings, Gen.Int[0, 3], Gen.Int[0, int.MaxValue], BytesNearTheTextRules, Change);

    private static byte[] Change(byte[] encoding, int change, int where, byte with) =>
        change switch
        {
            0 => encoding,
            1 => [.. encoding[..(where % encoding.Length)], with, .. encoding[((where % encoding.Length) + 1)..]],
            2 => encoding[..(where % encoding.Length)],
            _ => [.. encoding, with],
        };

    // Null when the input was refused; otherwise whether the bytes read were written back as they were.
    private static bool? WritesBackTheSameUnlessRefused(VariableSizeKind kind, byte[] input)
    {
        var writer = new ByteWriter(input.Length);
        try
        {
            var reader = new ByteReader(input);
            kind.Copy(ref reader, "value", writer);
            return writer.Written.SequenceEqual(input.AsSpan(0, input.Length - reader.Remaining));
        }
        catch (ByteFormatException)
        {
            return null;
        }
    }

    private static bool IsRefusedOrWritesBackTheSame(FixedSizeKind kind, byte[] input)
    {
        var writer = new ByteWriter(input.Length);
        try
        {
            var reader = new ByteReader(input);
            kind.Copy(ref reader, "value", writer);
        }
        catch (ByteFormatException)
        {
            return true;
        }

        return writer.Written.SequenceEqual(input);
    }
}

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

    [TestCaseSource(typeof(FixedSizeKind), nameof(FixedSizeKind.All))]
    public void Read_OfAnyBytesTheReaderAccepts_WritesBackAsTheSameBytes(FixedSizeKind kind) =>
        BytesNearTheRules.Array[kind.Size].Sample(input => IsRefusedOrWritesBackTheSame(kind, input), iter: Cases);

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

// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace Economicon.Sim.Tests;

/// <summary>
/// The input of the test module's posting action: an amount for one row of the ledger. As a command's payload
/// it is 12 bytes, the row (4) then the amount (8), little-endian.
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct Posting(int Row, long Amount)
{
    internal const int ByteCount = 12;

    private const int AmountOffset = 4;

    /// <summary>The posting a command's payload holds, or false when the bytes are not one.</summary>
    internal static bool TryRead(ReadOnlySpan<byte> payload, out Posting posting)
    {
        if (payload.Length != ByteCount)
        {
            posting = default;
            return false;
        }

        posting = new Posting(
            BinaryPrimitives.ReadInt32LittleEndian(payload),
            BinaryPrimitives.ReadInt64LittleEndian(payload[AmountOffset..]));
        return true;
    }

    internal byte[] ToBytes()
    {
        var bytes = new byte[ByteCount];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, Row);
        BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(AmountOffset), Amount);
        return bytes;
    }
}

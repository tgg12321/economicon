// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;

namespace Economicon.UI.Tests;

/// <summary>
/// Broken copies of a real font file, for the tests that prove a font file is treated as untrusted input
/// (design section 8). Every copy is made the same way on every machine, so a failure can be read back.
/// </summary>
internal static class CorruptedFonts
{
    private const int TableDirectory = 12;
    private const int TableRecord = 16;

    /// <summary>The first <paramref name="bytes"/> bytes of the file, as a download cut short gives.</summary>
    public static byte[] Truncated(byte[] font, int bytes) => font[..bytes];

    /// <summary>Bytes that are no font at all, from a counter run through a cheap mixer.</summary>
    public static byte[] RandomBytes(int count, uint seed)
    {
        var bytes = new byte[count];
        var state = seed | 1;
        for (var at = 0; at < count; at++)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            bytes[at] = (byte)state;
        }

        return bytes;
    }

    /// <summary>
    /// The file with one table's offset pointing far past its end, as a font whose directory was rewritten
    /// by something that did not understand it.
    /// </summary>
    public static byte[] WithTableOffsetPastTheFile(byte[] font, string table)
    {
        var copy = font[..];
        BinaryPrimitives.WriteUInt32BigEndian(copy.AsSpan(RecordOf(copy, table) + 8), 0x7FFF_0000);
        return copy;
    }

    /// <summary>The file with one whole table zeroed, so its numbers are there but meaningless.</summary>
    public static byte[] WithTableZeroed(byte[] font, string table)
    {
        var copy = font[..];
        var record = RecordOf(copy, table);
        var offset = (int)BinaryPrimitives.ReadUInt32BigEndian(copy.AsSpan(record + 8));
        var length = (int)BinaryPrimitives.ReadUInt32BigEndian(copy.AsSpan(record + 12));
        copy.AsSpan(offset, length).Clear();
        return copy;
    }

    /// <summary>The file with one byte replaced, which is what a fuzz run walks over.</summary>
    public static byte[] WithByteChanged(byte[] font, int at, byte value)
    {
        var copy = font[..];
        copy[at] = value;
        return copy;
    }

    /// <summary>Where the file's table directory describes <paramref name="table"/>.</summary>
    private static int RecordOf(byte[] font, string table)
    {
        var tables = BinaryPrimitives.ReadUInt16BigEndian(font.AsSpan(4));
        for (var at = 0; at < tables; at++)
        {
            var record = TableDirectory + (at * TableRecord);
            if (font.AsSpan(record, 4).SequenceEqual(System.Text.Encoding.ASCII.GetBytes(table)))
            {
                return record;
            }
        }

        throw new InvalidOperationException($"the test font has no {table} table.");
    }
}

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
    private const int IndexToLocFormatInHead = 51;

    /// <summary>The first <paramref name="bytes"/> bytes of the file, as a download cut short gives.</summary>
    public static byte[] Truncated(byte[] font, int bytes) => font[..bytes];

    /// <summary>
    /// How many bytes of the file its table directory takes, the header and one record per table. Every
    /// byte a reader follows to find a table is in here, which is what a scan of damaged offsets walks.
    /// </summary>
    public static int TableDirectoryBytes(byte[] font) =>
        TableDirectory + (BinaryPrimitives.ReadUInt16BigEndian(font.AsSpan(4)) * TableRecord);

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

    /// <summary>
    /// The file with the one byte in its header that says whether glyph locations are two bytes or four
    /// flipped, so every glyph's outline is read at the wrong place in a table that is really there.
    /// </summary>
    public static byte[] WithGlyphLocationFormatSwapped(byte[] font)
    {
        var head = (int)BinaryPrimitives.ReadUInt32BigEndian(font.AsSpan(RecordOf(font, "head") + 8));
        var at = head + IndexToLocFormatInHead;
        return WithByteChanged(font, at, (byte)(font[at] == 0 ? 1 : 0));
    }

    /// <summary>
    /// The file with every glyph's outline box written inside out (its right edge left of its left edge),
    /// which is one of the shapes a damaged outline table takes: the numbers are there and in range, and
    /// the box they describe is impossible. Only for a font whose glyph locations are two bytes each, which
    /// the committed test font's are.
    /// </summary>
    public static byte[] WithEveryGlyphBoxInsideOut(byte[] font)
    {
        var copy = font[..];
        var head = (int)BinaryPrimitives.ReadUInt32BigEndian(copy.AsSpan(RecordOf(copy, "head") + 8));
        if (BinaryPrimitives.ReadInt16BigEndian(copy.AsSpan(head + IndexToLocFormatInHead - 1)) != 0)
        {
            throw new InvalidOperationException("the test font stores its glyph locations in four bytes.");
        }

        var locations = (int)BinaryPrimitives.ReadUInt32BigEndian(copy.AsSpan(RecordOf(copy, "loca") + 8));
        var outlines = (int)BinaryPrimitives.ReadUInt32BigEndian(copy.AsSpan(RecordOf(copy, "glyf") + 8));
        var counts = (int)BinaryPrimitives.ReadUInt32BigEndian(copy.AsSpan(RecordOf(copy, "maxp") + 8));
        var glyphs = BinaryPrimitives.ReadUInt16BigEndian(copy.AsSpan(counts + 4));
        for (var glyph = 0; glyph < glyphs; glyph++)
        {
            var from = BinaryPrimitives.ReadUInt16BigEndian(copy.AsSpan(locations + (glyph * 2))) * 2;
            var to = BinaryPrimitives.ReadUInt16BigEndian(copy.AsSpan(locations + (glyph * 2) + 2)) * 2;
            if (to <= from)
            {
                continue;
            }

            var box = outlines + from + 2;
            var left = BinaryPrimitives.ReadInt16BigEndian(copy.AsSpan(box));
            BinaryPrimitives.WriteInt16BigEndian(copy.AsSpan(box + 4), (short)(left - 100));
        }

        return copy;
    }

    /// <summary>
    /// The file with one table renamed in its directory, so the table is still there and the reader cannot
    /// find it. A reader that looks a table up as it opens a file has to be given one it can.
    /// </summary>
    public static byte[] WithTableRenamed(byte[] font, string table)
    {
        var copy = font[..];
        copy[RecordOf(copy, table)] = (byte)'z';
        return copy;
    }

    /// <summary>
    /// The file with the number of glyphs it says it holds replaced, so its own table of code points points
    /// at glyphs the count says are not there. A damaged count is the ordinary shape of this: the count is
    /// one number in one table, and every glyph id in the file is measured against it.
    /// </summary>
    public static byte[] WithGlyphCountChanged(byte[] font, ushort glyphs)
    {
        var copy = font[..];
        var counts = (int)BinaryPrimitives.ReadUInt32BigEndian(copy.AsSpan(RecordOf(copy, "maxp") + 8));
        BinaryPrimitives.WriteUInt16BigEndian(copy.AsSpan(counts + 4), glyphs);
        return copy;
    }

    /// <summary>The file with one byte replaced, which is what a fuzz run walks over.</summary>
    public static byte[] WithByteChanged(byte[] font, int at, byte value)
    {
        var copy = font[..];
        copy[at] = value;
        return copy;
    }

    /// <summary>
    /// Reuses existing glyph slots for a chain with the requested number of composite levels. The last
    /// slot is a simple glyph, so excessive depth is tested independently of cycles.
    /// </summary>
    public static byte[] WithCompositeChain(byte[] font, int depth)
    {
        const int glyphHeader = 10;
        const int componentBytes = 6; // Flags, child glyph and two byte-sized arguments.
        const int shortLocationBytes = 2;
        var copy = font[..];
        var head = (int)BinaryPrimitives.ReadUInt32BigEndian(copy.AsSpan(RecordOf(copy, "head") + 8));
        if (BinaryPrimitives.ReadInt16BigEndian(copy.AsSpan(head + IndexToLocFormatInHead - 1)) != 0)
        {
            throw new InvalidOperationException("the test font stores its glyph locations in four bytes.");
        }

        var locations = (int)BinaryPrimitives.ReadUInt32BigEndian(copy.AsSpan(RecordOf(copy, "loca") + 8));
        var outlines = (int)BinaryPrimitives.ReadUInt32BigEndian(copy.AsSpan(RecordOf(copy, "glyf") + 8));
        var counts = (int)BinaryPrimitives.ReadUInt32BigEndian(copy.AsSpan(RecordOf(copy, "maxp") + 8));
        var glyphs = BinaryPrimitives.ReadUInt16BigEndian(copy.AsSpan(counts + 4));
        var slots = new List<(ushort Glyph, int At)>();
        // Leave .notdef alone: opening the face measures it as a separate readability probe.
        for (ushort glyph = 1; glyph < glyphs && slots.Count <= depth; glyph++)
        {
            var from = BinaryPrimitives.ReadUInt16BigEndian(
                copy.AsSpan(locations + (glyph * shortLocationBytes))) * shortLocationBytes;
            var to = BinaryPrimitives.ReadUInt16BigEndian(
                copy.AsSpan(locations + ((glyph + 1) * shortLocationBytes))) * shortLocationBytes;
            if (to - from >= glyphHeader + componentBytes)
            {
                slots.Add((glyph, outlines + from));
            }
        }

        if (slots.Count != depth + 1)
        {
            throw new InvalidOperationException("the test font has too few glyph slots for this composite chain.");
        }

        for (var level = 0; level < slots.Count; level++)
        {
            var at = slots[level].At;
            copy.AsSpan(at, glyphHeader + componentBytes).Clear();
            if (level < depth)
            {
                BinaryPrimitives.WriteInt16BigEndian(copy.AsSpan(at), -1);
                BinaryPrimitives.WriteUInt16BigEndian(
                    copy.AsSpan(at + glyphHeader + shortLocationBytes), slots[level + 1].Glyph);
            }
        }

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

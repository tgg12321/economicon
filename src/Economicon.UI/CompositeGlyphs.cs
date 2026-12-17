// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;

namespace Economicon.UI;

/// <summary>Checks TrueType component references before the reader can recurse through untrusted outlines.</summary>
internal sealed class CompositeGlyphs
{
    // maxp.maxComponentDepth describes this nesting, but an untrusted font can lie about it. A fixed,
    // small bound keeps both this walk and the rasterizer's later recursion within a safe stack depth.
    internal const int MaximumDepth = 16;

    private const int TableDirectory = 12;
    private const int TableCountInHeader = 4;
    private const int TableRecord = 16;
    private const int TableOffset = 8;
    private const int TableLength = 12;
    private const int LocationFormatInHead = 50;
    private const int GlyphHeader = 10;
    private const int ComponentHeader = 4;
    private const int WordBytes = 2;
    private const int LongBytes = 4;
    private const int ArgumentsAreWords = 0x0001;
    private const int HasScale = 0x0008;
    private const int MoreComponents = 0x0020;
    private const int HasSeparateScales = 0x0040;
    private const int HasMatrix = 0x0080;
    private const byte Visiting = 1;
    private const byte Checked = 2;

    private readonly byte[] _states;
    private readonly int[] _depths;

    private CompositeGlyphs(int glyphs)
    {
        _states = new byte[glyphs];
        _depths = new int[glyphs];
    }

    internal static void Validate(ReadOnlySpan<byte> file, int glyphs)
    {
        var outlines = Table(file, "glyf"u8, out var hasOutlines);
        if (!hasOutlines)
        {
            // Compact outlines do not use TrueType component references.
            return;
        }

        var locations = Table(file, "loca"u8, out _);
        var head = Table(file, "head"u8, out _);
        var format = BinaryPrimitives.ReadInt16BigEndian(Bytes(head, LocationFormatInHead, WordBytes));
        if (format is not 0 and not 1)
        {
            throw Unreadable("the glyph location format is neither short nor long");
        }

        var components = new CompositeGlyphs(glyphs);
        for (var glyph = 0; glyph < glyphs; glyph++)
        {
            components.DepthOf(glyph, 0, outlines, locations, format);
        }
    }

    private int DepthOf(
        int glyph,
        int depth,
        ReadOnlySpan<byte> outlines,
        ReadOnlySpan<byte> locations,
        int format)
    {
        if ((uint)glyph >= (uint)_states.Length)
        {
            throw Unreadable($"a component names missing glyph {glyph}");
        }

        if (_states[glyph] == Visiting)
        {
            throw Unreadable($"composite glyph {glyph} contains a cycle");
        }

        if (depth > MaximumDepth || (_states[glyph] == Checked && depth + _depths[glyph] > MaximumDepth))
        {
            throw Unreadable($"composite glyph nesting exceeds the limit of {MaximumDepth}");
        }

        if (_states[glyph] == Checked)
        {
            return _depths[glyph];
        }

        _states[glyph] = Visiting;
        var start = Location(locations, glyph, format);
        var end = Location(locations, glyph + 1, format);
        if (start > end || end > (uint)outlines.Length)
        {
            throw Unreadable($"glyph {glyph} has an offset outside its outline table");
        }

        var nesting = start == end
            ? 0
            : NestingOf(Bytes(outlines, (int)start, (int)(end - start)), depth, outlines, locations, format);
        _depths[glyph] = nesting;
        _states[glyph] = Checked;
        return nesting;
    }

    /// <summary>How many composite levels sit under one outline; a simple outline has none.</summary>
    private int NestingOf(
        ReadOnlySpan<byte> outline,
        int depth,
        ReadOnlySpan<byte> outlines,
        ReadOnlySpan<byte> locations,
        int format)
    {
        var header = Bytes(outline, 0, GlyphHeader);
        if (BinaryPrimitives.ReadInt16BigEndian(header) >= 0)
        {
            return 0;
        }

        var nesting = 0;
        var at = GlyphHeader;
        int flags;
        do
        {
            var component = Bytes(outline, at, ComponentHeader);
            flags = BinaryPrimitives.ReadUInt16BigEndian(component);
            var child = BinaryPrimitives.ReadUInt16BigEndian(component[WordBytes..]);
            nesting = Math.Max(nesting, 1 + DepthOf(child, depth + 1, outlines, locations, format));
            at += ComponentHeader;
            var rest = ArgumentBytes(flags) + TransformBytes(flags);
            _ = Bytes(outline, at, rest);
            at += rest;
        }
        while ((flags & MoreComponents) != 0);

        return nesting;
    }

    private static int ArgumentBytes(int flags) => (flags & ArgumentsAreWords) != 0 ? LongBytes : WordBytes;

    // These alternatives follow the rasterizer's interpretation of the component flags.
    private static int TransformBytes(int flags) =>
        (flags & HasScale) != 0 ? WordBytes
        : (flags & HasSeparateScales) != 0 ? LongBytes
        : (flags & HasMatrix) != 0 ? LongBytes * 2 : 0;

    private static uint Location(ReadOnlySpan<byte> locations, int glyph, int format) => format == 0
        ? (uint)BinaryPrimitives.ReadUInt16BigEndian(Bytes(locations, glyph * WordBytes, WordBytes)) * WordBytes
        : BinaryPrimitives.ReadUInt32BigEndian(Bytes(locations, glyph * LongBytes, LongBytes));

    private static ReadOnlySpan<byte> Table(ReadOnlySpan<byte> file, ReadOnlySpan<byte> tag, out bool found)
    {
        var count = BinaryPrimitives.ReadUInt16BigEndian(Bytes(file, TableCountInHeader, WordBytes));
        for (var table = 0; table < count; table++)
        {
            var record = Bytes(file, TableDirectory + (table * TableRecord), TableRecord);
            if (!record[..LongBytes].SequenceEqual(tag))
            {
                continue;
            }

            var offset = BinaryPrimitives.ReadUInt32BigEndian(record[TableOffset..]);
            var length = BinaryPrimitives.ReadUInt32BigEndian(record[TableLength..]);
            if (offset > (uint)file.Length || length > (uint)file.Length - offset)
            {
                throw Unreadable("an outline table runs past the file's bytes");
            }

            found = true;
            return Bytes(file, (int)offset, (int)length);
        }

        found = false;
        return [];
    }

    private static ReadOnlySpan<byte> Bytes(ReadOnlySpan<byte> bytes, int at, int length)
    {
        if (at < 0 || length < 0 || at > bytes.Length || length > bytes.Length - at)
        {
            throw Unreadable("an outline or glyph location reads past its table's bytes");
        }

        return bytes.Slice(at, length);
    }

    private static InvalidDataException Unreadable(string reason) => new($"this font is unreadable: {reason}.");
}

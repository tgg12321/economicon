// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using FontStashSharp.Rasterizers.StbTrueTypeNext;

namespace Economicon.UI;

/// <summary>
/// The engine's own <see cref="FontFileReader"/>: reads a TrueType or OpenType file into a face, through
/// FontStashSharp's rasterizer interface over the pure-managed StbTrueTypeNext reader. Nothing above this
/// file names the library, so changing rasterizer is a change to one file.
/// </summary>
public static class TrueTypeFonts
{
    /// <summary>The size the read reads a glyph's metrics at, to see the file's tables are readable.</summary>
    private const int ProbeSize = 16;

    private const int TableDirectory = 12;
    private const int TableRecord = 16;

    /// <summary>
    /// Reads a font file. The face keeps its own copy of the bytes, which the reader reads lazily as glyphs
    /// are asked for.
    /// </summary>
    /// <exception cref="InvalidDataException">
    /// The bytes are not a font this reader can read. A font file is untrusted input (design section 8), so
    /// the read looks at the tables a face needs before returning one: a file that would be read past here
    /// fails at the read, not at the first glyph a frame wants.
    /// </exception>
    public static IFontFace Read(ReadOnlyMemory<byte> file)
    {
        var glyphs = GlyphCount(file.Span);
        var loader = new StbTrueTypeNextLoader(new StbTrueTypeNextSettings());
        var source = loader.Load(file.ToArray());
        var face = new TrueTypeFace(source, glyphs);

        var metrics = face.Metrics(ProbeSize);
        if (metrics.Ascent + metrics.Descent <= 0)
        {
            throw new InvalidDataException(
                $"this font reports no height: ascent {metrics.Ascent}, descent {metrics.Descent}.");
        }

        // Reads the glyph outline tables, where a corrupt table offset shows up.
        face.MetricsOf(TrueTypeFace.NotDefined, ProbeSize);
        return face;
    }

    /// <summary>
    /// How many glyphs the file says it holds, from its <c>maxp</c> table. The rasterizer takes a glyph by
    /// index and trusts it, so the face needs the font's own count to refuse one it has no glyph for.
    /// </summary>
    private static int GlyphCount(ReadOnlySpan<byte> file)
    {
        if (file.Length < TableDirectory)
        {
            throw new InvalidDataException(
                $"a font file starts with a table directory of {TableDirectory} bytes; this one is " +
                $"{file.Length} bytes long.");
        }

        var tables = BinaryPrimitives.ReadUInt16BigEndian(file[4..]);
        for (var table = 0; table < tables; table++)
        {
            var record = TableDirectory + (table * TableRecord);
            if (file.Length < record + TableRecord)
            {
                throw new InvalidDataException(
                    $"this font's table directory names {tables} tables, which do not fit in its " +
                    $"{file.Length} bytes.");
            }

            if (!file.Slice(record, 4).SequenceEqual("maxp"u8))
            {
                continue;
            }

            var maxp = BinaryPrimitives.ReadUInt32BigEndian(file[(record + 8)..]);
            if (maxp + 6 > (uint)file.Length)
            {
                throw new InvalidDataException(
                    $"this font's glyph count table starts at byte {maxp}, past its {file.Length} bytes.");
            }

            var glyphs = BinaryPrimitives.ReadUInt16BigEndian(file[(int)(maxp + 4)..]);
            if (glyphs == 0)
            {
                throw new InvalidDataException("this font holds no glyphs.");
            }

            return glyphs;
        }

        throw new InvalidDataException(
            "these bytes are not a font this reader can read: they have no glyph count table.");
    }
}

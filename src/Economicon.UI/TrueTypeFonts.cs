// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Text;
using FontStashSharp.Rasterizers.StbTrueTypeNext;

namespace Economicon.UI;

/// <summary>
/// The engine's own <see cref="FontFileReader"/>: reads a TrueType or OpenType file into a face, through
/// FontStashSharp's rasterizer interface over the pure-managed StbTrueTypeNext reader. Nothing above this
/// file names the library, so changing rasterizer is a change to one file.
/// </summary>
public static class TrueTypeFonts
{
    /// <summary>The size the read reads metrics and a glyph at, to see the file's tables are readable.</summary>
    private const int ProbeSize = 16;

    private const int TableDirectory = 12;
    private const int TableRecord = 16;
    private const int TableTag = 4;

    /// <summary>Where <c>maxp</c> holds its glyph count, and the bytes of it the read needs.</summary>
    private const int GlyphCountInMaxp = 4;
    private const int MaxpBytesNeeded = 6;

    /// <summary>Where <c>head</c> holds the two numbers that say the table is a font header at all.</summary>
    private const int MagicNumberInHead = 12;
    private const int UnitsPerEmInHead = 18;
    private const int HeadBytesNeeded = 20;
    private const uint HeadMagicNumber = 0x5F0F_3CF5;

    /// <summary>The range the format allows a font's units per em, which a rasterizer divides by.</summary>
    private const int SmallestUnitsPerEm = 16;
    private const int LargestUnitsPerEm = 16384;

    /// <summary>
    /// Reads a font file. The face keeps its own copy of the bytes, which the reader reads lazily as glyphs
    /// are asked for.
    /// </summary>
    /// <exception cref="InvalidDataException">
    /// The bytes are not a font this reader can read, whatever is wrong with them: this is the only failure
    /// a caller sees. A font file is untrusted input (design section 8), so the read looks the file's tables
    /// over and reads metrics and one glyph before returning a face: a file whose tables lie outside it, or
    /// whose offsets point at the wrong place inside it, fails at the read, not at the first glyph a frame
    /// wants.
    /// </exception>
    public static IFontFace Read(ReadOnlyMemory<byte> file)
    {
        var glyphs = GlyphsTheFileHolds(file.Span);
        var (face, metrics) = FaceReadFrom(file, glyphs);
        if (metrics.Ascent + metrics.Descent <= 0)
        {
            throw new InvalidDataException(
                $"this font reports no height: ascent {metrics.Ascent}, descent {metrics.Descent}.");
        }

        return face;
    }

    /// <summary>
    /// The face and the metrics the probe read, with every read the rasterizer makes behind one refusal.
    /// The directory check above sees that each table lies inside the file; it cannot see that an offset
    /// inside the file points at that table, and an offset that points at the wrong place leaves the
    /// rasterizer reading numbers that are there and are nonsense. What it throws then is its own business
    /// - an index out of range from one read, a bare exception naming a table it could not find from
    /// another - and the list cannot be written down (work/m4-text/progress.md, T11). A font file is
    /// untrusted input (design section 8), so this is the boundary that turns all of it into the one
    /// refusal <see cref="Read"/> promises.
    /// </summary>
    private static (IFontFace Face, FontMetrics Metrics) FaceReadFrom(ReadOnlyMemory<byte> file, int glyphs)
    {
        try
        {
            var bytes = file.ToArray();
            // Validate the copy the reader will retain: no outline may reach its unbounded recursion first.
            CompositeGlyphs.Validate(bytes, glyphs);
            var loader = new StbTrueTypeNextLoader(new StbTrueTypeNextSettings());
            var face = new TrueTypeFace(loader.Load(bytes), glyphs);
            var metrics = face.Metrics(ProbeSize);

            // Reads the glyph outline tables, where the rest of a broken file shows up.
            face.MetricsOf(TrueTypeFace.NotDefined, ProbeSize);
            return (face, metrics);
        }
        catch (Exception refused) when (refused is not InvalidDataException)
        {
            throw new InvalidDataException(
                "these bytes are not a font this reader can read: reading its tables failed with " +
                $"{refused.GetType().Name}: {refused.Message}",
                refused);
        }
    }

    /// <summary>
    /// How many glyphs the file says it holds, from its <c>maxp</c> table, after seeing that the file holds
    /// every table the reader goes looking for and that each lies inside it. The rasterizer takes a glyph by
    /// index and reads the file lazily, so the face needs the font's own count to refuse a glyph it has none
    /// of, and the file has to be whole before any glyph is read at all.
    /// </summary>
    private static int GlyphsTheFileHolds(ReadOnlySpan<byte> file)
    {
        if (file.Length < TableDirectory)
        {
            throw new InvalidDataException(
                $"a font file starts with a table directory of {TableDirectory} bytes; this one is " +
                $"{file.Length} bytes long.");
        }

        var tables = Directory(file);
        var maxp = StartOf(tables, "maxp", file, MaxpBytesNeeded);
        ThrowIfNotAFontHeader(file[StartOf(tables, "head", file, HeadBytesNeeded)..]);
        // The three tables beside maxp and head the reader looks up the moment it opens a file, each of
        // which it fails its own way without. Outlines are checked apart: a font holds one of two kinds.
        _ = StartOf(tables, "hhea", file, bytesNeeded: 0);
        _ = StartOf(tables, "hmtx", file, bytesNeeded: 0);
        _ = StartOf(tables, "cmap", file, bytesNeeded: 0);

        ThrowIfNoOutlines(tables);
        var glyphs = BinaryPrimitives.ReadUInt16BigEndian(file[(maxp + GlyphCountInMaxp)..]);
        if (glyphs == 0)
        {
            throw new InvalidDataException("this font holds no glyphs.");
        }

        return glyphs;
    }

    /// <summary>
    /// Where each table in the file's directory starts, having seen that each ends inside the file. A table
    /// that lies outside it is what a file cut short and a file whose directory was rewritten both come to.
    /// </summary>
    private static Dictionary<string, int> Directory(ReadOnlySpan<byte> file)
    {
        var count = BinaryPrimitives.ReadUInt16BigEndian(file[4..]);
        var tables = new Dictionary<string, int>(count, StringComparer.Ordinal);
        for (var table = 0; table < count; table++)
        {
            var record = TableDirectory + (table * TableRecord);
            if (record + TableRecord > file.Length)
            {
                throw new InvalidDataException(
                    $"this font's table directory names {count} tables, which do not fit in its " +
                    $"{file.Length} bytes.");
            }

            var tag = Encoding.ASCII.GetString(file.Slice(record, TableTag));
            var offset = BinaryPrimitives.ReadUInt32BigEndian(file[(record + 8)..]);
            var length = BinaryPrimitives.ReadUInt32BigEndian(file[(record + 12)..]);
            if (offset + (long)length > file.Length)
            {
                throw new InvalidDataException(
                    $"this font's {tag} table runs from byte {offset} for {length} bytes, past its " +
                    $"{file.Length} bytes.");
            }

            tables[tag] = (int)offset;
        }

        return tables;
    }

    /// <summary>
    /// Where a table the reader needs starts. The reader looks each of these up as it opens the file and
    /// throws its own way when one is missing, so a file without one is refused here, before a face exists.
    /// </summary>
    private static int StartOf(
        Dictionary<string, int> tables,
        string table,
        ReadOnlySpan<byte> file,
        int bytesNeeded)
    {
        if (!tables.TryGetValue(table, out var start) || start + bytesNeeded > file.Length)
        {
            throw new InvalidDataException(
                $"these bytes are not a font this reader can read: they hold no {table} table of their own.");
        }

        return start;
    }

    /// <summary>
    /// A font holds its outlines either as TrueType ones, in a pair of tables, or as compact ones in a
    /// single table. The reader reads a file with neither nowhere.
    /// </summary>
    private static void ThrowIfNoOutlines(Dictionary<string, int> tables)
    {
        if (!tables.ContainsKey("CFF ") && (!tables.ContainsKey("glyf") || !tables.ContainsKey("loca")))
        {
            throw new InvalidDataException(
                "these bytes are not a font this reader can read: they hold no glyph outlines, neither the " +
                "pair of TrueType tables nor the compact one.");
        }
    }

    /// <summary>
    /// The two numbers a font header has to hold. A header of zeros passes every bounds check and still
    /// says a font is a thousandth of its size, so the numbers themselves are read.
    /// </summary>
    private static void ThrowIfNotAFontHeader(ReadOnlySpan<byte> head)
    {
        var magic = BinaryPrimitives.ReadUInt32BigEndian(head[MagicNumberInHead..]);
        if (magic != HeadMagicNumber)
        {
            throw new InvalidDataException(
                $"this font's header does not start with the number every font header holds: {magic:X8}.");
        }

        var unitsPerEm = BinaryPrimitives.ReadUInt16BigEndian(head[UnitsPerEmInHead..]);
        if (unitsPerEm is < SmallestUnitsPerEm or > LargestUnitsPerEm)
        {
            throw new InvalidDataException(
                $"this font is drawn on a grid of {unitsPerEm} units per em, outside the " +
                $"{SmallestUnitsPerEm} to {LargestUnitsPerEm} the format allows.");
        }
    }
}

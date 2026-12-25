// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// What a font file answered about its glyphs, kept so a frame reads the file once for each answer instead
/// of once for each character it lays out. A face's answers are a pure function of its bytes, so an answer
/// never goes stale and nothing here is ever evicted. Every table is made with the face, on the thread that
/// read the font, so laying a font out for the first time costs the frame thread nothing; what each table
/// costs and how far it reaches is listed on it below, and together they are 456 KiB for a font of 1,400
/// glyphs.
/// <para>
/// Layout reads measurements on the frame thread while a glyph is rasterized on another (see
/// <see cref="IFontFace"/>), so two threads read and fill one of these at once. It is safe without a lock
/// on the reading path, and never answers one key's question with another key's answer, because the two
/// threads write the same bytes for the same key and every entry is published with a single write the
/// reader sees whole. A write a second thread overwrites is a lost answer, never a wrong one: the caller
/// reads the file and remembers it again.
/// </para>
/// </summary>
internal sealed class GlyphMeasurements
{
    /// <summary>The last code point Unicode has, which is as far as the table below reaches.</summary>
    private const int LargestCodePoint = 0x10FFFF;

    /// <summary>
    /// Code points cached at once, in one table made with the face: a power of two, so a slot is a mask
    /// away, and far more than the scripts of one screen of text reach, so the table answers every code
    /// point on it. 64 KiB a face.
    /// </summary>
    private const int CodePointsCached = 8_192;

    /// <summary>
    /// Kerned pairs cached at one size: a power of two, so the slot is a mask away, and roughly ten times
    /// the pairs a page of Latin text uses, so the table answers nearly every pair it is asked. 64 KiB a
    /// size.
    /// </summary>
    private const int KernedPairs = 8_192;

    /// <summary>
    /// How far a pair is looked for from its own slot before the table gives up on it. Bounds what the
    /// frame spends on a pair the table has no room for: it is read from the file instead.
    /// </summary>
    private const int SlotsSearched = 8;

    /// <summary>
    /// A glyph id has to fit the 16 bits a kerned pair's key gives each of its two glyphs, and the 16 a
    /// cached code point's entry gives the glyph it maps to.
    /// </summary>
    private const int LargestGlyphCached = ushort.MaxValue - 1;

    /// <summary>
    /// How many pixel sizes a face keeps its answers at. Every one of their tables is made with the face, on
    /// the thread that read the font, because a font read while frames draw - a game adding a language, the
    /// refilling text scene's second font - is laid out for the first time inside a measured frame, and the
    /// frame thread allocates nothing (work/m4-frame-bench/goal.md, *Loading and refill remain inside the
    /// measured proof*). A screen lays text out at a handful of sizes and the engine's own at two, so four
    /// leaves room; text at a fifth size is measured from the file every time instead, which is slower and
    /// allocates nothing either.
    /// </summary>
    private const int SizesKept = 4;

    /// <summary>The <see cref="AtOneSize.PixelSize"/> of a set of tables no size has claimed yet.</summary>
    private const int Unclaimed = 0;

    /// <summary>Held only while a size claims its tables, never while a frame reads a measurement.</summary>
    private readonly Lock _claimingASize = new();

    /// <summary>
    /// The glyph each code point maps to: the code point, one more than its own number, in the high bits of
    /// its entry, and the glyph in the low 16, so an entry of 0 is an empty slot and one write carries a
    /// code point and its glyph together. Made with the face, so a code point mapped inside a frame costs
    /// the frame thread nothing.
    /// </summary>
    private readonly long[] _glyphOfCodePoint = new long[CodePointsCached];

    /// <summary>
    /// One entry a pixel size, claimed in the order the sizes were first asked for: a frame lays text out at
    /// a handful of sizes, so a new size appears while a screen is built and the list is walked, not hashed.
    /// Made whole with the face, so a frame claims a size without allocating and a reader walks a list
    /// nobody replaces.
    /// </summary>
    private readonly AtOneSize[] _sizes;

    internal GlyphMeasurements(int glyphs)
    {
        _sizes = new AtOneSize[SizesKept];
        for (var slot = 0; slot < _sizes.Length; slot++)
        {
            _sizes[slot] = new AtOneSize(glyphs);
        }
    }

    internal bool TryGlyphFor(int codePoint, out int glyph)
    {
        glyph = 0;
        var key = CodePointKeyOf(codePoint);
        if (key == 0)
        {
            return false;
        }

        for (var slot = 0; slot < SlotsSearched; slot++)
        {
            var entry = Volatile.Read(ref _glyphOfCodePoint[SlotOf(key, slot, CodePointsCached)]);
            if (entry == 0)
            {
                return false;
            }

            if ((entry >> 16) == key)
            {
                glyph = (int)(entry & ushort.MaxValue);
                return true;
            }
        }

        return false;
    }

    internal void RememberGlyphFor(int codePoint, int glyph)
    {
        var key = CodePointKeyOf(codePoint);
        if (key == 0 || (uint)glyph > LargestGlyphCached)
        {
            return;
        }

        var entry = (key << 16) | (uint)glyph;
        for (var slot = 0; slot < SlotsSearched; slot++)
        {
            var index = SlotOf(key, slot, CodePointsCached);
            var held = Volatile.Read(ref _glyphOfCodePoint[index]);
            if (held == entry)
            {
                return;
            }

            if (held == 0 || (held >> 16) == key)
            {
                // One write carries the code point and its glyph together, so no reader ever sees a glyph
                // sitting under another code point's key.
                Volatile.Write(ref _glyphOfCodePoint[index], entry);
                return;
            }
        }
    }

    internal bool TryMetricsOf(int glyph, int pixelSize, out GlyphMetrics box)
    {
        var size = SizeAlreadyAsked(pixelSize);
        if (size is null || !Volatile.Read(ref size.Measured[glyph]))
        {
            box = default;
            return false;
        }

        box = size.Boxes[glyph];
        return true;
    }

    internal void RememberMetricsOf(int glyph, int pixelSize, GlyphMetrics box)
    {
        if (SizeAskedFor(pixelSize) is not { } size)
        {
            return;
        }

        size.Boxes[glyph] = box;

        // Publishes the box: a reader that sees this flag set sees the box whole, and a second thread
        // measuring the same glyph writes the same bytes, so the two writes cannot cross into a third box.
        Volatile.Write(ref size.Measured[glyph], true);
    }

    internal bool TryKerning(int previousGlyph, int glyph, int pixelSize, out int kerning)
    {
        kerning = 0;
        var key = KeyOf(previousGlyph, glyph);
        var size = key == 0 ? null : SizeAlreadyAsked(pixelSize);
        if (size is null)
        {
            return false;
        }

        for (var slot = 0; slot < SlotsSearched; slot++)
        {
            var entry = Volatile.Read(ref size.Kernings[SlotOf(key, slot, KernedPairs)]);
            if (entry == 0)
            {
                return false;
            }

            if ((entry >> 16) == key)
            {
                kerning = (short)entry;
                return true;
            }
        }

        return false;
    }

    internal void RememberKerning(int previousGlyph, int glyph, int pixelSize, int kerning)
    {
        var key = KeyOf(previousGlyph, glyph);
        if (key == 0 || kerning is < short.MinValue or > short.MaxValue)
        {
            return;
        }

        var entry = (key << 16) | (ushort)(short)kerning;
        if (SizeAskedFor(pixelSize) is not { } size)
        {
            return;
        }

        for (var slot = 0; slot < SlotsSearched; slot++)
        {
            var index = SlotOf(key, slot, KernedPairs);
            var held = Volatile.Read(ref size.Kernings[index]);
            if (held == entry)
            {
                return;
            }

            if (held == 0 || (held >> 16) == key)
            {
                // One write carries the pair and its kerning together, so no reader ever sees a kerning
                // sitting under another pair's key.
                Volatile.Write(ref size.Kernings[index], entry);
                return;
            }
        }
    }

    /// <summary>
    /// A code point's key: one more than the code point, so that code point 0 is not an empty slot either;
    /// 0 for a number Unicode does not reach, which is then not cached.
    /// </summary>
    private static long CodePointKeyOf(int codePoint) =>
        (uint)codePoint > LargestCodePoint ? 0 : codePoint + 1;

    /// <summary>
    /// The pair, in the high bits of its entry so that an entry of 0 means an empty slot. One more than
    /// each glyph's id, so the pair of glyph 0 with itself is not an empty slot either; 0 for a glyph too
    /// far for the key, which is then not cached.
    /// </summary>
    private static long KeyOf(int previousGlyph, int glyph) =>
        previousGlyph > LargestGlyphCached || glyph > LargestGlyphCached
            ? 0
            : ((long)(previousGlyph + 1) << 16) | (uint)(glyph + 1);

    /// <summary>
    /// Where a key sits in a table of <paramref name="slots"/>, and the slots after it when another key
    /// holds that one. Knuth's multiplicative hash spreads the keys, which are small numbers, or two of them
    /// side by side, and would otherwise land in the same few slots.
    /// </summary>
    private static int SlotOf(long key, int slot, int slots) =>
        (int)((((ulong)key * 2654435761UL) >> 16) + (uint)slot) & (slots - 1);

    private AtOneSize? SizeAlreadyAsked(int pixelSize)
    {
        foreach (var size in _sizes)
        {
            if (Volatile.Read(ref size.PixelSize) == pixelSize)
            {
                return size;
            }
        }

        return null;
    }

    /// <summary>
    /// The tables of <paramref name="pixelSize"/>, claiming a set for it where none holds it yet, and
    /// nothing at all once every set a face keeps is spoken for: the answers at a size past them are read
    /// from the file every time rather than allocating tables inside a frame.
    /// </summary>
    private AtOneSize? SizeAskedFor(int pixelSize)
    {
        if (SizeAlreadyAsked(pixelSize) is { } already)
        {
            return already;
        }

        lock (_claimingASize)
        {
            if (SizeAlreadyAsked(pixelSize) is { } claimedMeanwhile)
            {
                return claimedMeanwhile;
            }

            foreach (var spare in _sizes)
            {
                if (spare.PixelSize == Unclaimed)
                {
                    // The size is published last, so a reader that sees it sees tables that hold nothing
                    // yet - an answer it reads from the file, never another size's answer.
                    Volatile.Write(ref spare.PixelSize, pixelSize);
                    return spare;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// What the file answered at one pixel size. The arrays are as long as the font has glyphs, so one set
    /// costs the font's glyph count times 24 bytes plus the kerned pairs: 98 KiB for a font of 1,400 glyphs,
    /// and <see cref="SizesKept"/> of them with every face. The size is the one that claimed them, or
    /// <see cref="Unclaimed"/> while none has: a pixel size is always positive
    /// (<see cref="GlyphAtlas.PixelSizeFor"/>), so zero is no size's number.
    /// </summary>
    private sealed class AtOneSize(int glyphs)
    {
        internal int PixelSize = Unclaimed;

        internal GlyphMetrics[] Boxes { get; } = new GlyphMetrics[glyphs];

        internal bool[] Measured { get; } = new bool[glyphs];

        internal long[] Kernings { get; } = new long[KernedPairs];
    }
}

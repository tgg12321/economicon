// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// What a font file answered about its glyphs, kept so a frame reads the file once for each answer instead
/// of once for each character it lays out. A face's answers are a pure function of its bytes, so an answer
/// never goes stale and nothing here is ever evicted; what it costs is listed on each table below.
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
    /// <summary>The last code point Unicode has, which is as far as the blocks below reach.</summary>
    private const int LargestCodePoint = 0x10FFFF;

    /// <summary>Code points are cached in blocks of this many, so a block is one 1 KiB array.</summary>
    private const int CodePointsPerBlock = 256;
    private const int CodePointBlocks = (LargestCodePoint + 1) / CodePointsPerBlock;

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

    /// <summary>A glyph id has to fit the 16 bits a kerned pair's key gives each of its two glyphs.</summary>
    private const int LargestGlyphCached = ushort.MaxValue - 1;

    private readonly int _glyphs;

    /// <summary>Held only while a size is added to the list, never while a frame reads a measurement.</summary>
    private readonly Lock _addingASize = new();

    /// <summary>The glyph each code point maps to, one more than its id so that 0 means "not asked yet".</summary>
    private readonly int[]?[] _glyphBlocks = new int[CodePointBlocks][];

    /// <summary>
    /// One entry a pixel size, in the order the sizes were first asked for: a frame lays text out at a
    /// handful of sizes, so a new size appears while a screen is built and the list is walked, not hashed.
    /// Replaced whole when a size is added, so a reader walks a list nobody writes into.
    /// </summary>
    private AtOneSize[] _sizes = [];

    internal GlyphMeasurements(int glyphs) => _glyphs = glyphs;

    internal bool TryGlyphFor(int codePoint, out int glyph)
    {
        glyph = 0;
        if ((uint)codePoint > LargestCodePoint)
        {
            return false;
        }

        var block = Volatile.Read(ref _glyphBlocks[codePoint / CodePointsPerBlock]);
        var remembered = block?[codePoint % CodePointsPerBlock] ?? 0;
        glyph = remembered - 1;
        return remembered != 0;
    }

    internal void RememberGlyphFor(int codePoint, int glyph)
    {
        if ((uint)codePoint > LargestCodePoint)
        {
            return;
        }

        var index = codePoint / CodePointsPerBlock;
        var block = Volatile.Read(ref _glyphBlocks[index]);
        if (block is null)
        {
            block = new int[CodePointsPerBlock];
            Volatile.Write(ref _glyphBlocks[index], block);
        }

        block[codePoint % CodePointsPerBlock] = glyph + 1;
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
        var size = SizeAskedFor(pixelSize);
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
            var entry = Volatile.Read(ref size.Kernings[SlotOf(key, slot)]);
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
        var size = SizeAskedFor(pixelSize);
        for (var slot = 0; slot < SlotsSearched; slot++)
        {
            var index = SlotOf(key, slot);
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
    /// The pair, in the high bits of its entry so that an entry of 0 means an empty slot. One more than
    /// each glyph's id, so the pair of glyph 0 with itself is not an empty slot either; 0 for a glyph too
    /// far for the key, which is then not cached.
    /// </summary>
    private static long KeyOf(int previousGlyph, int glyph) =>
        previousGlyph > LargestGlyphCached || glyph > LargestGlyphCached
            ? 0
            : ((long)(previousGlyph + 1) << 16) | (uint)(glyph + 1);

    /// <summary>
    /// Where a pair sits, and the slots after it when another pair holds that one. Knuth's multiplicative
    /// hash spreads the pairs, whose keys are two small numbers side by side and would otherwise land in
    /// the same few slots.
    /// </summary>
    private static int SlotOf(long key, int slot) =>
        (int)((((ulong)key * 2654435761UL) >> 16) + (uint)slot) & (KernedPairs - 1);

    private AtOneSize? SizeAlreadyAsked(int pixelSize)
    {
        var sizes = Volatile.Read(ref _sizes);
        foreach (var size in sizes)
        {
            if (size.PixelSize == pixelSize)
            {
                return size;
            }
        }

        return null;
    }

    private AtOneSize SizeAskedFor(int pixelSize)
    {
        lock (_addingASize)
        {
            var size = SizeAlreadyAsked(pixelSize);
            if (size is null)
            {
                size = new AtOneSize(pixelSize, _glyphs);
                Volatile.Write(ref _sizes, [.. _sizes, size]);
            }

            return size;
        }
    }

    /// <summary>
    /// What the file answered at one pixel size. The arrays are as long as the font has glyphs, so a size
    /// a screen uses costs the font's glyph count times 24 bytes, plus the kerned pairs: 98 KiB for a font
    /// of 1,400 glyphs. Allocated when a size is first laid out, never while a frame is measured.
    /// </summary>
    private sealed class AtOneSize(int pixelSize, int glyphs)
    {
        internal int PixelSize { get; } = pixelSize;

        internal GlyphMetrics[] Boxes { get; } = new GlyphMetrics[glyphs];

        internal bool[] Measured { get; } = new bool[glyphs];

        internal long[] Kernings { get; } = new long[KernedPairs];
    }
}

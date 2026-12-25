// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// The glyphs a run of text draws from, rasterized once each and kept on pages of 8-bit coverage
/// (design section 10: glyphs are cached in an atlas). Looking a cached glyph up allocates nothing and
/// happens on the frame thread; rasterizing one never does, because it is heavy one-off work (section 4.2).
/// </summary>
/// <remarks>
/// The page size, the page count and the padding are the caller's, so a game or a mod can tune them without
/// a rewrite, and the atlas holds no state of its own outside the instance.
/// </remarks>
public sealed class GlyphAtlas
{
    /// <summary>
    /// How many sizes the atlas keeps between one size and twice it. A size someone asks for is rounded up
    /// to the next one it keeps, so a size that grows smoothly - a label zooming, a tooltip opening - does
    /// not rasterize a fresh set of glyphs for every pixel it passes through, while the size it is drawn at
    /// is never more than a sixty-fourth away from the size asked for. Below 64 pixels, where nearly all
    /// text on screen lives, every whole size is kept.
    /// </summary>
    private const int SizesPerDoubling = 64;

    private const int ChannelsPerPixel = 3;

    private readonly AtlasPage[] _pages;

    // The rows of each page that have been rasterized into since whoever sends the page to the GPU last took
    // them. One range a page, so two glyphs far apart on a page send the rows between them as well, which
    // costs bandwidth once and never correctness. An empty range is _pageSize to 0.
    private readonly int[] _writtenFrom;
    private readonly int[] _writtenTo;

    // Whether each page holds rows nobody has taken for the GPU yet. The frame thread reads it to know that
    // a glyph it can draw is not on the GPU as the atlas holds it, and the range above cannot tell it that:
    // two fields cannot be read as one, so a frame could catch a mark half made.
    private readonly int[] _rowsWaiting;

    // The refill each page was last cleared by. Whoever sends a page to the GPU compares it against the
    // refill whose pixels have landed, so a page cleared under the GPU's copy of it is drawn from again only
    // once the cleared page itself has reached the GPU. Read on the frame thread, so both ways go through
    // Volatile.
    private readonly int[] _pageRefill;
    private readonly Dictionary<GlyphKey, AtlasGlyph> _cached = [];
    private readonly int _pageSize;
    private readonly int _padding;
    private int _rasterizedThisFrame;
    private int _evicted;
    private int _refills;

    /// <summary>Builds an atlas of empty pages.</summary>
    /// <param name="pageSize">The width and the height of every page, in pixels.</param>
    /// <param name="pageCount">How many pages the atlas may open.</param>
    /// <param name="padding">
    /// The pixels of no coverage kept between a glyph and its neighbours, and between a glyph and the edge of
    /// its page.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A page is not at least one pixel square, the atlas has no pages, the padding is negative, or a page
    /// has no room for a glyph once its padding is taken.
    /// </exception>
    public GlyphAtlas(int pageSize, int pageCount, int padding)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageSize);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageCount);
        ArgumentOutOfRangeException.ThrowIfNegative(padding);
        if (2 * padding >= pageSize)
        {
            throw new ArgumentOutOfRangeException(
                nameof(padding),
                padding,
                FormattableString.Invariant(
                    $"A page of {pageSize} pixels has no room for a glyph padded {padding} on every side."));
        }

        _pageSize = pageSize;
        _padding = padding;

        // A glyph with anything to draw is at least one pixel square, so with its padding it takes at least
        // this much of a page, and no page can hold more glyphs than its area divided by it. Whoever keeps a
        // map of where the atlas's glyphs sit sizes it from this, so the map cannot grow while it is filled
        // (GlyphSupply, the frame thread's own map).
        var smallestGlyph = (long)(1 + (2 * padding)) * (1 + (2 * padding));
        var perPage = (long)pageSize * pageSize / smallestGlyph;
        GlyphsItHasRoomFor = (int)Math.Min(int.MaxValue, perPage * pageCount);
        _pages = new AtlasPage[pageCount];
        _writtenFrom = new int[pageCount];
        _writtenTo = new int[pageCount];
        _rowsWaiting = new int[pageCount];
        _pageRefill = new int[pageCount];
        Array.Fill(_writtenFrom, pageSize);
        for (var page = 0; page < pageCount; page++)
        {
            _pages[page] = new AtlasPage(pageSize);
        }
    }

    /// <summary>
    /// How many glyphs the atlas's pages have room for before it has to be emptied and filled again. It is
    /// what the pages could hold if every glyph on them were the smallest a glyph with anything to draw can
    /// be, so an atlas never holds more than this and usually holds far fewer. A glyph with nothing to draw -
    /// a space - is cached without taking room on a page and is not counted here.
    /// </summary>
    internal int GlyphsItHasRoomFor { get; }

    /// <summary>The width and the height of every page, in pixels.</summary>
    public int PageSize => _pageSize;

    /// <summary>How many pages the atlas may open.</summary>
    public int PageCount => _pages.Length;

    /// <summary>The pixels of no coverage the atlas keeps around every glyph.</summary>
    public int Padding => _padding;

    /// <summary>What the atlas can say about itself. Reading it allocates nothing.</summary>
    public AtlasStatistics Statistics
    {
        get
        {
            var pages = 0;
            long reserved = 0;
            foreach (var page in _pages)
            {
                if (!page.InUse)
                {
                    continue;
                }

                pages++;
                reserved += page.ReservedArea;
            }

            var used = pages == 0 ? 0 : reserved / (pages * (double)_pageSize * _pageSize);
            return new AtlasStatistics(
                pages, used, _cached.Count, _rasterizedThisFrame, 0, _evicted, _refills);
        }
    }

    /// <summary>
    /// The size the atlas rasterizes and keeps a glyph at when someone asks for
    /// <paramref name="wantedPixelSize"/>. Whoever lays text out at a size asks for this size first and lays
    /// it out at that, so the metrics the layout used and the glyph the atlas holds are the same size.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The size is not positive, or larger than <see cref="TextLayout.LargestPixelSize"/>.
    /// </exception>
    public static int PixelSizeFor(int wantedPixelSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(wantedPixelSize);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(wantedPixelSize, TextLayout.LargestPixelSize);

        var step = Math.Max(
            1, (int)BitOperations.RoundUpToPowerOf2((uint)wantedPixelSize) / SizesPerDoubling);
        return (wantedPixelSize + step - 1) / step * step;
    }

    /// <summary>
    /// Where a glyph the atlas already holds sits, for the frame thread: it never rasterizes and never
    /// allocates, so a glyph nothing has rasterized yet simply is not here.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The size is not one <see cref="PixelSizeFor"/> accepts.
    /// </exception>
    public bool TryFind(int font, int pixelSize, int glyph, out AtlasGlyph placed) =>
        _cached.TryGetValue(new GlyphKey(font, PixelSizeFor(pixelSize), glyph), out placed);

    /// <summary>
    /// Where a glyph sits, rasterizing it onto a page first if the atlas does not hold it yet. Rasterizing is
    /// heavy one-off work, so this is called off the frame thread; it answers false when no page has room
    /// left for the glyph.
    /// </summary>
    /// <param name="font">Which font the glyph belongs to; the caller's own numbering.</param>
    /// <param name="pixelSize">The size asked for, which <see cref="PixelSizeFor"/> rounds.</param>
    /// <param name="glyph">The glyph, as <see cref="IFontFace.GlyphFor"/> gave it.</param>
    /// <param name="face">The face of <paramref name="font"/>, which rasterizes the glyph.</param>
    /// <param name="placed">Where the glyph sits, or the default where no page had room.</param>
    /// <exception cref="ArgumentNullException"><paramref name="face"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The size is not one <see cref="PixelSizeFor"/> accepts, or the face has no such glyph.
    /// </exception>
    public bool TryRasterize(int font, int pixelSize, int glyph, IFontFace face, out AtlasGlyph placed)
    {
        ArgumentNullException.ThrowIfNull(face);

        var size = PixelSizeFor(pixelSize);
        var key = new GlyphKey(font, size, glyph);
        if (_cached.TryGetValue(key, out placed))
        {
            return true;
        }

        var box = face.MetricsOf(glyph, size);
        if (box.Width == 0 || box.Height == 0)
        {
            // A space, and anything else with nothing to draw: it takes no room on a page, and it is cached
            // so that asking for it again does not ask the face again.
            placed = default;
            _cached[key] = placed;
            return true;
        }

        foreach (var page in _pages)
        {
            if (!page.TryReserve(box.Width + (2 * _padding), box.Height + (2 * _padding), out var x, out var y))
            {
                continue;
            }

            var number = Array.IndexOf(_pages, page);
            placed = new AtlasGlyph(
                number, x + _padding, y + _padding, box.Width, box.Height, box.Left, box.Top);
            face.Rasterize(glyph, size, page.From(placed.X, placed.Y), _pageSize);
            MarkWritten(number, placed.Y, placed.Height);
            _cached[key] = placed;
            _rasterizedThisFrame++;
            return true;
        }

        placed = default;
        return false;
    }

    /// <summary>Starts counting <see cref="AtlasStatistics.RasterizedThisFrame"/> again from nothing.</summary>
    public void StartFrame() => _rasterizedThisFrame = 0;

    /// <summary>
    /// Throws every cached glyph out and empties every page, so the atlas can be filled again with the
    /// glyphs still in use. The pages keep the memory they have taken, because an atlas that has been full
    /// once will be filled again. Whoever asks for a glyph after this is given a new place for it, so no
    /// place from before a call to this means anything afterwards.
    /// </summary>
    public void Clear()
    {
        _evicted += _cached.Count;
        _refills++;
        _cached.Clear();
        for (var page = 0; page < _pages.Length; page++)
        {
            if (_pages[page].InUse)
            {
                // Whoever sent this page to the GPU holds pixels that are no longer on it, so the whole
                // cleared page has to reach the GPU again before anything is drawn from it.
                MarkWritten(page, 0, _pageSize);
                Volatile.Write(ref _pageRefill[page], _refills);
            }

            _pages[page].Clear();
        }
    }

    /// <summary>
    /// One page's coverage, a byte a pixel, rows from the top of the page. Empty until a glyph lands on it.
    /// </summary>
    internal ReadOnlySpan<byte> CoverageOf(int page) => _pages[page].Coverage;

    /// <summary>
    /// The rows of a page that have been rasterized into since this was last called, which whoever sends the
    /// page to the GPU is taking on by asking. It answers false when no row is waiting, and then nothing is
    /// taken, so rows a sender could not take yet are still waiting for the next one.
    /// </summary>
    internal bool TryTakeWrittenRows(int page, out int firstRow, out int rows)
    {
        firstRow = _writtenFrom[page];
        rows = _writtenTo[page] - firstRow;
        if (rows <= 0)
        {
            firstRow = 0;
            rows = 0;
            return false;
        }

        _writtenFrom[page] = _pageSize;
        _writtenTo[page] = 0;
        return true;
    }

    /// <summary>
    /// The refill that last cleared this page, for whoever sends pages to the GPU: nothing on the page may be
    /// drawn until the whole page as that refill left it has reached the GPU.
    /// </summary>
    internal int RefillOf(int page) => Volatile.Read(ref _pageRefill[page]);

    /// <summary>
    /// Whether this page holds rows that have not been given to the renderer yet, for the frame thread: a
    /// glyph rasterized onto a page the GPU already has is drawn from it at once, so until the rows it wrote
    /// are on their way the GPU still shows what the page held there before.
    /// </summary>
    internal bool HasRowsWaitingForTheGpu(int page) => Volatile.Read(ref _rowsWaiting[page]) != 0;

    /// <summary>
    /// Says that the rows taken from this page have been given to the renderer, so the wait on them is the
    /// renderer's from now on. Called by the sender, on the thread that rasterizes, after the rows are handed
    /// over and not when they are taken: between the two the frame thread may draw a glyph whose pixels are
    /// nowhere yet.
    /// </summary>
    internal void RowsSentToTheGpu(int page) => Volatile.Write(ref _rowsWaiting[page], 0);

    private void MarkWritten(int page, int firstRow, int rows)
    {
        _writtenFrom[page] = Math.Min(_writtenFrom[page], firstRow);
        _writtenTo[page] = Math.Max(_writtenTo[page], firstRow + rows);

        // Published after the rows themselves and before the glyph that wrote them is handed to the frame
        // thread, so a frame that can draw that glyph can see its rows waiting.
        Volatile.Write(ref _rowsWaiting[page], 1);
    }

    /// <summary>
    /// Writes one page as a grey PNG, every channel of a pixel the coverage there, so an agent can open it
    /// and see which glyphs the atlas holds and how they are laid out. It reads a whole page and compresses
    /// it, so it runs off the frame thread, and nothing may rasterize onto that page while it runs.
    /// </summary>
    /// <param name="page">The page to write, from 0.</param>
    /// <param name="destination">
    /// The stream to write to, which the caller owns: this neither closes it nor rewinds it, and leaves it
    /// positioned after the last byte written.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="destination"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The atlas has no such page.</exception>
    public void WritePage(int page, Stream destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentOutOfRangeException.ThrowIfNegative(page);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(page, _pages.Length);

        var pixels = new byte[_pageSize * _pageSize * ChannelsPerPixel];
        var coverage = _pages[page].Coverage;
        for (var pixel = 0; pixel < coverage.Length; pixel++)
        {
            pixels.AsSpan(pixel * ChannelsPerPixel, ChannelsPerPixel).Fill(coverage[pixel]);
        }

        new PngEncoder().Write(destination, _pageSize, _pageSize, pixels);
    }
}

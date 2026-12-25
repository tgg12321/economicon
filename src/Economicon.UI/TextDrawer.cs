// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// Draws laid-out text through the renderer: each atlas page is a texture the renderer carries to the GPU
/// inside its per-frame upload limit, and each glyph is one sprite of its page, tinted and sorted by the
/// caller (design section 10). The camera is the caller's: text is drawn into the pass it asks for, under
/// the camera that pass already has.
/// </summary>
/// <remarks>
/// The frame thread calls <see cref="StartFrame"/> and <see cref="Draw"/>, which allocate nothing and never
/// wait for an upload. A thread of the caller's own calls <see cref="SendGlyphsToTheGpu"/>, where the
/// rasterizing and the expanding of a page's coverage into colours happen, because both are heavy one-off
/// work (design section 4.2). A glyph whose page has not reached the GPU yet is not drawn and is counted
/// pending, so a later frame draws it and no frame waits for it.
/// </remarks>
public sealed class TextDrawer : IDisposable
{
    // More than most runs hold; a longer one goes to the renderer in as many parts as it takes.
    private const int GlyphsHandedOverTogether = 64;

    private readonly IRenderer _renderer;
    private readonly GlyphSupply _supply;
    private readonly Sprite[] _sprites = new Sprite[GlyphsHandedOverTogether];

    // Written by the thread that sends pages, read by the frame thread, so both go through Volatile.
    private readonly Texture?[] _pages;

    // Each page's coverage expanded into premultiplied white: coverage in every channel times a sprite's
    // tint is the glyph in that colour, so text needs no texture format or shader of its own. A buffer is
    // kept as long as its page lives, because the renderer reads these bytes on its upload thread until the
    // rows it was given have landed.
    private readonly byte[][] _colours;

    // The refill whose whole page has reached the GPU, and the refill the page on its way there will leave it
    // at. A page cleared by a later refill than has landed still shows the GPU glyphs that are no longer on
    // it, so nothing is drawn from it until the cleared page itself has landed. Only the thread that sends
    // pages promotes one, and only once the renderer says the write it was given has gone, so a frame can
    // never take a write that was only just handed over for one that has landed.
    private readonly int[] _landedRefill;
    private readonly int[] _sendingRefill;

    private int _glyphsDrawn;
    private int _glyphsPending;

    // Written by the thread that writes the pictures, read by the frame thread through the report.
    private string[] _pageFiles = [];

    /// <summary>Draws the glyphs <paramref name="supply"/> holds through <paramref name="renderer"/>.</summary>
    /// <exception cref="ArgumentNullException">Either argument is null.</exception>
    public TextDrawer(IRenderer renderer, GlyphSupply supply)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        ArgumentNullException.ThrowIfNull(supply);

        _renderer = renderer;
        _supply = supply;
        _pages = new Texture?[supply.Atlas.PageCount];
        _colours = new byte[supply.Atlas.PageCount][];
        _landedRefill = new int[supply.Atlas.PageCount];
        _sendingRefill = new int[supply.Atlas.PageCount];
    }

    /// <summary>What this frame's text drawing has done so far. Reading it allocates nothing.</summary>
    public TextFrameReport Report
    {
        get
        {
            var waiting = 0;
            for (var page = 0; page < _pages.Length; page++)
            {
                var texture = Volatile.Read(ref _pages[page]);
                if (texture is not null
                    && (texture.IsCarryingAWrite
                        || _supply.Atlas.HasRowsWaitingForTheGpu(page)
                        || !MayDrawFrom(texture, page)))
                {
                    waiting++;
                }
            }

            return new TextFrameReport(
                _glyphsDrawn, _glyphsPending, waiting, _supply.Statistics, Volatile.Read(ref _pageFiles));
        }
    }

    private int PageSize => _supply.Atlas.PageSize;

    private int BytesPerRow => PageSize * OffscreenTarget.BytesPerPixel;

    /// <summary>
    /// Opens a frame on the frame thread: it starts this frame's counts again from nothing and takes in the
    /// glyphs the rasterizing has placed since the last one (<see cref="GlyphSupply.StartFrame"/>).
    /// </summary>
    /// <exception cref="InvalidOperationException">Another thread has already started a frame.</exception>
    public void StartFrame()
    {
        _glyphsDrawn = 0;
        _glyphsPending = 0;
        _supply.StartFrame();
    }

    /// <summary>
    /// Draws laid-out glyphs, on the frame thread. The glyphs are where <see cref="TextLayout.Of"/> put
    /// them, relative to <paramref name="origin"/>: a pen on the first line's baseline. Allocates nothing.
    /// </summary>
    /// <param name="pass">The pass the text is drawn into, which already has its camera.</param>
    /// <param name="glyphs">The glyphs a layout wrote, in the order it wrote them.</param>
    /// <param name="font">The number the glyphs' font was registered under.</param>
    /// <param name="pixelSize">The size the glyphs were laid out at.</param>
    /// <param name="origin">Where the pen starts: the left edge and the first line's baseline.</param>
    /// <param name="tint">The colour the glyphs are drawn in, alpha premultiplied.</param>
    /// <param name="sortKey">The sort key every glyph is drawn with, as any other sprite.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// No font is registered under <paramref name="font"/>, or the size is not one
    /// <see cref="GlyphAtlas.PixelSizeFor"/> accepts.
    /// </exception>
    /// <exception cref="InvalidOperationException">No frame is running, or the pass has no camera.</exception>
    public void Draw(
        RenderPass pass,
        ReadOnlySpan<LaidOutGlyph> glyphs,
        int font,
        int pixelSize,
        Vector2 origin,
        Rgba tint,
        int sortKey = 0)
    {
        if (glyphs.IsEmpty)
        {
            return;
        }

        var size = GlyphAtlas.PixelSizeFor(pixelSize);
        Texture? page = null;
        var pageNumber = -1;
        var held = 0;
        foreach (var glyph in glyphs)
        {
            if (!_supply.TryGet(new GlyphKey(font, size, glyph.Glyph), out var placed))
            {
                _glyphsPending++;
                continue;
            }

            if (placed.Width == 0)
            {
                // A glyph with nothing to draw, such as a space, which is on no page.
                continue;
            }

            // Neighbouring glyphs share a page, so the page is judged once for them and they go to the
            // renderer together, which judges its texture, pass and material once for them too.
            if (placed.Page != pageNumber || held == _sprites.Length)
            {
                DrawTheHeld(pass, page, held);
                held = 0;
                pageNumber = placed.Page;
                page = Volatile.Read(ref _pages[pageNumber]);
                page = page is not null && MayDrawFrom(page, pageNumber) ? page : null;
            }

            if (page is null)
            {
                _glyphsPending++;
                continue;
            }

            _sprites[held++] = new Sprite(
                origin + new Vector2(glyph.X + placed.Left, glyph.Y + placed.Top),
                new Vector2(placed.Width, placed.Height),
                new TexelRect(placed.X, placed.Y, placed.Width, placed.Height),
                tint,
                sortKey);
        }

        DrawTheHeld(pass, page, held);
    }

    private void DrawTheHeld(RenderPass pass, Texture? page, int held)
    {
        if (page is null || held == 0)
        {
            return;
        }

        // Coverage is sampled one texel to one pixel, so point sampling is exact and never bleeds in a
        // neighbour's padding.
        _renderer.DrawSprites(pass, page, new Material(TextureFilter.Nearest), _sprites.AsSpan(0, held));
        _glyphsDrawn += held;
    }

    /// <summary>
    /// Rasterizes what this frame's budget allows and gives the rows that landed on a page to the renderer,
    /// on the thread that calls it: rasterizing a glyph and expanding a page's coverage into colours are
    /// heavy one-off work, so neither runs on the frame thread (design section 4.2). Answers how many glyphs
    /// it rasterized.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The frame thread called it, or another thread is rasterizing for this atlas already.
    /// </exception>
    public int SendGlyphsToTheGpu()
    {
        var rasterized = _supply.Rasterize();
        for (var page = 0; page < _pages.Length; page++)
        {
            Send(page);
        }

        return rasterized;
    }

    /// <summary>
    /// Writes every atlas page that holds a glyph as a PNG picture in <paramref name="folder"/>, one file
    /// named <c>atlas-page-&lt;page&gt;.png</c> each, so an agent can open them and see what the atlas is
    /// holding. Answers the paths it wrote, in page order, which <see cref="Report"/> carries from then on.
    /// </summary>
    /// <remarks>
    /// It reads whole pages, compresses them and writes files, so it runs on a thread of the caller's own
    /// and never on the frame thread (design section 4.2), and nothing may rasterize while it runs.
    /// </remarks>
    /// <param name="folder">The folder the pictures are written in, which must already be there.</param>
    /// <exception cref="ArgumentNullException"><paramref name="folder"/> is null.</exception>
    public ReadOnlyMemory<string> WritePages(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);

        var pages = _supply.Atlas.Statistics.Pages;
        var written = new string[pages];
        for (var page = 0; page < pages; page++)
        {
            var path = Path.Combine(folder, FormattableString.Invariant($"atlas-page-{page}.png"));
            using (var file = File.Create(path))
            {
                _supply.Atlas.WritePage(page, file);
            }

            written[page] = path;
        }

        Volatile.Write(ref _pageFiles, written);
        return written;
    }

    /// <summary>
    /// Gives the pages' textures up. A page with rows still on their way to the GPU refuses, so run frames
    /// until <see cref="TextFrameReport.PagesWaitingForTheGpu"/> is zero before disposing.
    /// </summary>
    public void Dispose()
    {
        for (var page = 0; page < _pages.Length; page++)
        {
            var texture = Volatile.Read(ref _pages[page]);
            Volatile.Write(ref _pages[page], null);
            texture?.Dispose();
        }
    }

    private void Send(int page)
    {
        var texture = Volatile.Read(ref _pages[page]);
        if (texture is null)
        {
            // The whole page goes first, so the room between the glyphs on it is the nothing the atlas holds
            // there and not whatever the GPU's memory held.
            if (!_supply.Atlas.TryTakeWrittenRows(page, out _, out _))
            {
                return;
            }

            var whole = Colours(page);
            Expand(page, 0, PageSize, whole);
            _sendingRefill[page] = _supply.Atlas.RefillOf(page);
            Volatile.Write(ref _pages[page], _renderer.CreateTexture(PageSize, PageSize, whole));
            _supply.Atlas.RowsSentToTheGpu(page);
            return;
        }

        // A page whose last rows are still on their way keeps the rows that landed since for the next call:
        // the renderer carries one write of a texture at a time.
        if (!texture.IsReady || texture.IsCarryingAWrite)
        {
            return;
        }

        // Everything handed to the renderer before now is on the GPU, so the page stands at the refill the
        // last write left it at and frames may draw from it again.
        Volatile.Write(ref _landedRefill[page], _sendingRefill[page]);

        if (!_supply.Atlas.TryTakeWrittenRows(page, out var firstRow, out var rows))
        {
            return;
        }

        // Only the whole page brings it up to its refill: a refill takes every glyph off the page, so until
        // all of it has been sent the GPU still holds pixels of glyphs that are no longer there.
        if (firstRow == 0 && rows == PageSize)
        {
            _sendingRefill[page] = _supply.Atlas.RefillOf(page);
        }

        var colours = Colours(page);
        Expand(page, firstRow, rows, colours);
        _renderer.WriteTexture(
            texture, firstRow, rows, colours.AsMemory(firstRow * BytesPerRow, rows * BytesPerRow));
        _supply.Atlas.RowsSentToTheGpu(page);
    }

    // Whether a frame may draw from this page: it is on the GPU and the refill that last cleared it has
    // reached the GPU whole. A write still on its way is no reason to hold a glyph back: its own rows draw as
    // the padding the page holds there until they land, which costs one frame of one glyph rather than every
    // glyph on the page.
    private bool MayDrawFrom(Texture texture, int page) =>
        texture.IsReady && Volatile.Read(ref _landedRefill[page]) >= _supply.Atlas.RefillOf(page);

    private byte[] Colours(int page) =>
        _colours[page] ??= new byte[PageSize * PageSize * OffscreenTarget.BytesPerPixel];

    private void Expand(int page, int firstRow, int rows, byte[] colours)
    {
        var coverage = _supply.Atlas.CoverageOf(page);
        for (var pixel = firstRow * PageSize; pixel < (firstRow + rows) * PageSize; pixel++)
        {
            colours.AsSpan(pixel * OffscreenTarget.BytesPerPixel, OffscreenTarget.BytesPerPixel)
                .Fill(coverage[pixel]);
        }
    }
}

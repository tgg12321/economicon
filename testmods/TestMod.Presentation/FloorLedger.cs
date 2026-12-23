// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Economicon.UI;

namespace TestMod.Presentation;

/// <summary>
/// The stand-in for a presentation mod's own screen (design principle 3): the ledger a widget workshop keeps
/// of its floor, a table of every cell and how warm it is, inside a bordered panel of the mod's own. It
/// builds the widget tree, the table and its row source through the engine's public API alone, so a screen
/// the engine's own code can lay out and draw but a mod cannot does not exist.
/// </summary>
public sealed class FloorLedger : IDisposable
{
    /// <summary>How wide the ledger's picture is, in pixels.</summary>
    public const int Width = 96;

    /// <summary>How tall the ledger's picture is, in pixels.</summary>
    public const int Height = 64;

    /// <summary>How wide the panel the table sits in is, in logical units.</summary>
    public const int ContainerWidth = 64;

    /// <summary>How tall the panel is, in logical units: less than the table, so the panel shows part of it.</summary>
    public const int ContainerHeight = 48;

    /// <summary>The space the panel keeps between its own edges and the table, on every side.</summary>
    public const int ContainerPadding = 4;

    /// <summary>How tall one row of the table is, in logical units.</summary>
    public const int RowHeight = 10;

    /// <summary>
    /// How wide each of the table's columns is. The two together reach past what the panel shows, so the
    /// right column is cut at the panel's edge and not squeezed into it.
    /// </summary>
    public const int ColumnWidth = 32;

    // The cell's number and its warmth.
    private const int Columns = 2;

    // Small enough that a cell's whole number fits inside a column this wide at the floor's size.
    private const int PixelSize = 8;

    // A table lays out the rows its box shows and up to two beyond it, so the buffers handed to it are sized
    // for that many rows and never grown again.
    private const int RowsBeyondTheArea = 2;

    private const int RowSlots = ((ContainerHeight - (2 * ContainerPadding)) / RowHeight) + RowsBeyondTheArea;

    // One row background and one box a cell, and one glyph run a cell.
    private const int MostQuads = RowSlots * (1 + Columns);

    private const int MostGlyphRuns = RowSlots * Columns;

    // One page, big enough for every digit at this size, so the whole ledger's text is one draw call.
    private const int PageSize = 128;

    // A pixel of nothing around each glyph, so sampling one never reaches its neighbour.
    private const int GlyphPadding = 1;

    // The whole page's worth of glyphs in one go: the ledger rasterizes its digits once at load, and a budget
    // that spread this over frames would only delay the first drawn ledger.
    private const int PixelBudgetPerFrame = PageSize * PageSize;

    // The biggest font file this mod would ever ship, which the library refuses to read past.
    private const int LargestFontBytes = 1024 * 1024;

    private readonly Renderer _renderer;
    private readonly OffscreenTarget _picture;
    private readonly FontLibrary _fonts;
    private readonly GlyphAtlas _atlas;
    private readonly GlyphSupply _glyphs;
    private readonly TextDrawer _text;
    private readonly UiDrawer _drawer;
    private readonly WidgetTree _tree;
    private readonly UiDrawList _list;
    private readonly FloorRows _rows;
    private readonly int _font;
    private readonly int _container;

    private TableWidget? _table;
    private int _tableWidget = WidgetTree.NoWidget;

    /// <summary>
    /// Opens the ledger on the GPU device <paramref name="app"/> owns and registers <paramref name="file"/>
    /// as the mod's own font. The font is read, and the table built over it, by <see cref="ReadItsFont"/>.
    /// </summary>
    public FloorLedger(App app, JsonLinesLog log, ReadOnlyMemory<byte> file)
    {
        ArgumentNullException.ThrowIfNull(log);

        // The most glyphs one frame can write, and with the quads beside them the most sprites it can send,
        // since each reaches the GPU as a sprite of its own. Worked out here and not as a constant because a
        // presentation assembly holds no static field of its own.
        var mostGlyphs = MostGlyphRuns * TableWidget.CharactersPerCell;
        var mostSprites = MostQuads + mostGlyphs;

        // The engine numbers a game or mod tunes, passed in rather than read from a constant inside the
        // renderer (goal.md *Moddability*). One frame in flight: a ledger is drawn on demand, so it wants the
        // shortest path to its pixels.
        _renderer = new Renderer(
            app,
            new RendererSettings(FramesInFlight: 1, mostSprites, RendererSettings.DefaultUploadBytesPerFrame),
            log);
        _picture = _renderer.CreateOffscreenTarget(Width, Height);

        var logger = log.CreateLogger(FontId.ToString());
        _fonts = new FontLibrary(TrueTypeFonts.Read, LargestFontBytes, logger);
        _font = _fonts.Register(FontId, file);
        _atlas = new GlyphAtlas(PageSize, pageCount: 1, GlyphPadding);
        _glyphs = new GlyphSupply(_atlas, _fonts, PixelBudgetPerFrame, logger);
        _text = new TextDrawer(_renderer, _glyphs);
        _drawer = new UiDrawer(_renderer, _text);

        _rows = new FloorRows(FloorModule.Width * FloorModule.Height);

        // The panel is centred on the picture and keeps its padding clear, and it scrolls, which is what makes
        // it show part of a table taller than itself and cut the rest (goal.md *Clipping*).
        // Built with the mod's own kinds registered beside the engine's, so the mod's screen can hold a
        // widget kind of its own (WarmthBarType) through the registry the engine's own kinds go through.
        _tree = new WidgetTree(WarmthBarType.RegisteredBesideTheEngineKinds());
        _tree.SetLayout(
            WidgetTree.Root,
            new WidgetLayout { MainAlignment = MainAlignment.Centre, CrossAlignment = CrossAlignment.Centre });
        _container = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Scroll),
            new WidgetLayout
            {
                Width = ContainerWidth,
                Height = ContainerHeight,
                Padding = new Padding(
                    ContainerPadding, ContainerPadding, ContainerPadding, ContainerPadding),
            });

        // The buffers are the mod's own, sized once for the most a frame can write and never grown.
        _list = new UiDrawList(
            new DrawQuad[MostQuads], new DrawGlyphRun[MostGlyphRuns], new LaidOutGlyph[mostGlyphs]);
    }

    /// <summary>The ID the mod's font is registered under, which is the mod's own namespace.</summary>
    public static NamespacedId FontId => new("testmod:floor-ledger");

    /// <summary>What the picture is cleared to, which is every pixel the ledger's panel does not reach.</summary>
    public static Rgba Background => new(12, 12, 12, 255);

    /// <summary>
    /// The colours the table draws in, which a mod reads from its own content and hands in per frame. Three
    /// that no blend of two of them can reach, so a pixel of the picture says which of them drew it.
    /// </summary>
    public static TableTints Tints => new(
        new Rgba(255, 0, 0, 255),
        new Rgba(0, 0, 255, 255),
        new Rgba(255, 255, 255, 255),
        new Rgba(0, 255, 0, 255),
        new Rgba(255, 255, 0, 255),
        new Rgba(0, 255, 255, 255));

    /// <summary>Where the last drawn frame put the panel, in logical units.</summary>
    public LaidOutRect ContainerRectangle => _tree.RectangleOf(_container);

    /// <summary>Where the last drawn frame put the table, which reaches past the panel that holds it.</summary>
    public LaidOutRect TableRectangle => _tree.RectangleOf(_tableWidget);

    /// <summary>What the panel shows of the table: its content box, inside its padding.</summary>
    public LaidOutRect TableClip => _tree.ClipOf(_tableWidget);

    /// <summary>The cells the last drawn frame laid out, row by row and column by column.</summary>
    public ReadOnlySpan<LaidOutCell> TableCells => _table is null ? default : _table.Cells;

    /// <summary>The rows the last drawn frame laid out, which is what the panel shows of the floor.</summary>
    public int RowsLaidOut => _table?.RowsLaidOut ?? 0;

    /// <summary>What the last drawn frame's text drawing did, glyph by glyph and page by page.</summary>
    public TextFrameReport Text => _text.Report;

    /// <summary>
    /// Reads the font file registered with the ledger and builds the table over it. Runs on a thread of the
    /// caller's own, as a game's loading thread would: reading a font file is heavy one-off work the engine
    /// refuses on the frame thread, and a table needs its font's face to measure a cell. Answers how many
    /// fonts it read.
    /// </summary>
    /// <exception cref="InvalidOperationException">The mod's own font did not read.</exception>
    public int ReadItsFont()
    {
        var read = _fonts.Load();
        if (!_fonts.TryFace(_font, out var face))
        {
            throw new InvalidOperationException("The floor ledger's own font did not read.");
        }

        Span<int> columnWidths = stackalloc int[Columns];
        columnWidths.Fill(ColumnWidth);
        _table = new TableWidget(_rows, columnWidths, RowHeight, face!, PixelSize);

        // The table asks for the whole floor's height, which is taller than the panel: the rows past the
        // panel's content box are the ones it has to leave out.
        _tableWidget = _tree.Add(
            _container,
            _tree.KindFor(WidgetTree.Table),
            new WidgetLayout { Height = _rows.RowCount * RowHeight },
            _table);
        return read;
    }

    /// <summary>
    /// Rasterizes the glyphs the drawn ledgers have asked for and gives the pages that hold them to the
    /// renderer. Runs on a thread of the caller's own, for the same reason as <see cref="ReadItsFont"/>.
    /// Answers how many glyphs it rasterized.
    /// </summary>
    public int RasterizeAndCarryGlyphs() => _text.SendGlyphsToTheGpu();

    /// <summary>
    /// Draws the ledger over <paramref name="floor"/> and reads its pixels back. A glyph whose page has not
    /// reached the GPU yet is left out, which <see cref="Text"/> says, so drawing never waits for one.
    /// </summary>
    /// <exception cref="InvalidOperationException">The ledger's font has not been read yet.</exception>
    public FrameReport Paint(ReadOnlySpan<FloorCell> floor, Span<byte> pixels)
    {
        if (_table is null)
        {
            throw new InvalidOperationException(
                "The floor ledger has no table until its font is read; call ReadItsFont first.");
        }

        _rows.Take(floor);
        _tree.LayOut(Width, Height);
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list, WidgetLooks.Neutral with { Table = Tints });

        _text.StartFrame();
        _renderer.BeginFrame(_picture, Background, clears: 1);
        _renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(Width, Height));
        _drawer.Draw(_list, UiScale.One, _font);
        var report = _renderer.EndFrame();
        _picture.ReadPixels(pixels);
        return report;
    }

    /// <summary>Closes the ledger.</summary>
    public void Dispose()
    {
        _text.Dispose();
        _picture.Dispose();
        _renderer.Dispose();
    }
}

// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Render.Tests;
using Economicon.UI;
using Economicon.UI.Tests;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace TestMod.Presentation.Tests;

/// <summary>
/// The stand-in presentation mod laying out a table of its own (goal.md *Moddability*,
/// work/m5-layout-tree/plan.json T9): it builds a container and a table over its own rows with the engine's
/// public types alone, the boxes it lays them out in are the hand-computed ones, and the picture it paints
/// shows the table inside its container's padding and nothing of it outside.
/// </summary>
// One App at a time in a process, so this fixture never runs beside another that makes one.
[NonParallelizable]
public class FloorLedgerTests
{
    // The glyphs reach the GPU a page at a time, a bounded share of the upload a frame, so the first frames
    // have nothing to draw from. The cap turns an upload that never finishes into a failed test rather than
    // a test that hangs.
    private const int MostUploadFrames = 200;

    private const int Columns = 2;

    /// <summary>The rows the mod's floor has, which is the table's own row count.</summary>
    private const int SourceRows = FloorModule.Width * FloorModule.Height;

    /// <summary>What the container's padding leaves the table: the box every row is laid out inside.</summary>
    private static readonly LaidOutRect ContentBox = new(
        (FloorLedger.Width - FloorLedger.ContainerWidth) / 2 + FloorLedger.ContainerPadding,
        (FloorLedger.Height - FloorLedger.ContainerHeight) / 2 + FloorLedger.ContainerPadding,
        FloorLedger.ContainerWidth - (2 * FloorLedger.ContainerPadding),
        FloorLedger.ContainerHeight - (2 * FloorLedger.ContainerPadding));

    /// <summary>How many whole rows the content box holds, which is what the table lays out.</summary>
    private const int VisibleRows = 4;

    /// <summary>The fill behind a whole row, which the cell boxes are drawn over and cover exactly.</summary>
    private static readonly Rgba RowBackground = new(255, 0, 0, 255);

    /// <summary>The fill of one cell, which only the glyphs are drawn over.</summary>
    private static readonly Rgba CellBox = new(0, 0, 255, 255);

    /// <summary>
    /// The theme the mod hands its own screen, read as pack content the way a modder's would be. Colours no
    /// blend of two of them can reach, so a pixel of the picture says which of them drew it.
    /// </summary>
    private static readonly string TableStyle = Themes.Style(WidgetTree.Table, """
        "background": "#ff0000",
        "surface": "#0000ff",
        "foreground": "#ffffff",
        "accent": "#00ffff"
        """);

    private App _app;
    private JsonLinesLog _log;
    private FloorLedger _ledger;
    private FloorCell[] _cells;
    private byte[] _pixels;

    [OneTimeSetUp]
    public void OpenTheLedgerAndCarryItsGlyphsToTheGpu()
    {
        _app = new App();
        _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        _ledger = new FloorLedger(_app, _log, TestFonts.Syncopate());
        _cells = new FloorCell[SourceRows];
        for (var cell = 0; cell < _cells.Length; cell++)
        {
            // A warmth of its own per cell, so a row drawn from another row's values shows as wrong text.
            _cells[cell].Warmth = cell * 2;
        }

        _pixels = new byte[FloorLedger.Width * FloorLedger.Height * OffscreenTarget.BytesPerPixel];

        // Reading the font file and rasterizing its glyphs are the mod's loading work, which the engine
        // refuses on the thread that opens the frames (design section 4.2), so a thread of its own does them
        // here as a game's loading thread would.
        new ThreadOfItsOwn(() => _ledger.ReadItsFont()).Join();

        // The mod's screen takes its colours from its own theme, not from values the mod passes per frame.
        _ledger.Restyle(Themes.Resolved(TableStyle));

        var frames = 0;
        while (!EveryGlyphIsDrawnFromAPageTheGpuHas() && ++frames < MostUploadFrames)
        {
            new ThreadOfItsOwn(() => _ledger.RasterizeAndCarryGlyphs()).Join();
        }

        Assert.That(frames, Is.LessThan(MostUploadFrames), "The ledger's glyphs never reached the GPU.");
    }

    [OneTimeTearDown]
    public void CloseTheLedgerAndDisposeTheLogAndTheApp()
    {
        _ledger.Dispose();
        _log.Dispose();
        _app.Dispose();
    }

    [Test]
    public void Paint_TheModsOwnTableInItsOwnContainer_LaysItOutInsideTheContainersPadding()
    {
        _ledger.Paint(_cells, _pixels);

        Assert.Multiple(() =>
        {
            Assert.That(
                _ledger.ContainerRectangle,
                Is.EqualTo(new LaidOutRect(16, 8, FloorLedger.ContainerWidth, FloorLedger.ContainerHeight)),
                "the container's own box");
            Assert.That(
                _ledger.TableRectangle,
                Is.EqualTo(new LaidOutRect(20, 12, ContentBox.Width, SourceRows * FloorLedger.RowHeight)),
                "the table's box inside the container's padding");
            Assert.That(_ledger.TableClip, Is.EqualTo(ContentBox), "what the container shows of the table");
            Assert.That(_ledger.RowsLaidOut, Is.EqualTo(VisibleRows), "the rows the container shows");
        });
    }

    [Test]
    public void Paint_TheModsOwnTableInItsOwnContainer_PutsEveryCellWhereTheRowAndColumnSay()
    {
        _ledger.Paint(_cells, _pixels);
        var cells = _ledger.TableCells;

        Assert.That(cells.Length, Is.EqualTo(VisibleRows * Columns), "the cells the layout laid out");
        for (var cell = 0; cell < cells.Length; cell++)
        {
            var row = cell / Columns;
            var column = cell % Columns;
            Assert.That(
                cells[cell].Rectangle,
                Is.EqualTo(new LaidOutRect(
                    ContentBox.X + (column * FloorLedger.ColumnWidth),
                    ContentBox.Y + (row * FloorLedger.RowHeight),
                    FloorLedger.ColumnWidth,
                    FloorLedger.RowHeight)),
                FormattableString.Invariant($"the box of row {row}, column {column}"));
        }
    }

    [Test]
    public void Paint_TheModsOwnTableInItsOwnContainer_ShowsItsCellsAndGlyphsInsideTheContainerAlone()
    {
        _ledger.Paint(_cells, _pixels);

        Assert.Multiple(() =>
        {
            AssertNothingIsPaintedOutsideTheContainersPadding();

            // The cell boxes are drawn over their rows' backgrounds and cover them exactly, so a pixel of the
            // row background anywhere says a box was not drawn over it.
            Assert.That(
                PaintedOtherThan(ContentBox, RowBackground),
                Is.EqualTo(ContentBox.Width * ContentBox.Height),
                "the pixels of the content box the cell boxes covered");
            Assert.That(
                PaintedOtherThan(ContentBox, CellBox),
                Is.GreaterThan(0),
                "the pixels the glyphs drew over the cell boxes");
            Assert.That(
                _ledger.Text.GlyphsDrawn,
                Is.EqualTo(VisibleRows * Columns),
                "the glyph runs the cells drew");
            Assert.That(_ledger.Text.GlyphsPending, Is.Zero, "the glyphs waiting for a page");
        });
    }

    // The ledger paints the whole picture in its background and draws its interface over it, so a pixel of
    // any other colour outside the content box says the table or its container leaked past the padding.
    private void AssertNothingIsPaintedOutsideTheContainersPadding()
    {
        Assert.That(
            PaintedOtherThan(new LaidOutRect(0, 0, FloorLedger.Width, ContentBox.Y), FloorLedger.Background),
            Is.Zero,
            "the picture above the content box");
        Assert.That(
            PaintedOtherThan(
                new LaidOutRect(
                    0,
                    ContentBox.Y + ContentBox.Height,
                    FloorLedger.Width,
                    FloorLedger.Height - ContentBox.Y - ContentBox.Height),
                FloorLedger.Background),
            Is.Zero,
            "the picture below the content box");
        Assert.That(
            PaintedOtherThan(new LaidOutRect(0, ContentBox.Y, ContentBox.X, ContentBox.Height), FloorLedger.Background),
            Is.Zero,
            "the picture left of the content box");
        Assert.That(
            PaintedOtherThan(
                new LaidOutRect(
                    ContentBox.X + ContentBox.Width,
                    ContentBox.Y,
                    FloorLedger.Width - ContentBox.X - ContentBox.Width,
                    ContentBox.Height),
                FloorLedger.Background),
            Is.Zero,
            "the picture right of the content box");
    }

    private bool EveryGlyphIsDrawnFromAPageTheGpuHas()
    {
        _ledger.Paint(_cells, _pixels);
        var text = _ledger.Text;
        return text.GlyphsDrawn > 0 && text.GlyphsPending == 0 && text.PagesWaitingForTheGpu == 0;
    }

    private int PaintedOtherThan(LaidOutRect box, Rgba colour) =>
        Pixels.CountOtherThan(
            _pixels, FloorLedger.Width, new PixelBlock(box.X, box.Y, box.Width, box.Height), colour);
}

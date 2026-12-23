// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Render.Tests;
using Economicon.UI.Tests;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.UI.Rendering.Tests;

/// <summary>
/// The picture a table in a scroll container makes: its cell boxes and its glyphs where the layout put them,
/// nothing of it outside the container's clip, the scene still showing around it, and the text back after the
/// glyph atlas has thrown everything out (work/m5-layout-tree/plan.json, T7).
/// </summary>
// One App at a time in a process, so this fixture never runs beside another that makes one.
[NonParallelizable]
public class TablePictureTests
{
    // Room for the container with scene showing to the right of it and below it, and small enough that a
    // frame on a software GPU stays well inside a fast test's second.
    private const int TargetWidth = 32;
    private const int TargetHeight = 32;

    private const int PageSize = 64;
    private const int Pages = 2;
    private const int Padding = 1;

    // The box font's 'A' at this size is a 4 by 4 box on a baseline 6 down, so a row 8 high holds it with two
    // empty pixel rows under it that a test can read the cell's own colour from.
    private const int Size = 8;
    private const int GlyphBox = 4;
    private const int Baseline = Size * 3 / 4;
    private const int GlyphTop = Baseline - GlyphBox;

    /// <summary>Every box of the face starts one pixel right of the pen.</summary>
    private const int LeftSideBearing = 1;

    private const int Font = 0;
    private const int PixelBudget = 64 * 1024;

    private const int RowHeight = 8;
    private const int ContainerWidth = 16;
    private const int ContainerHeight = 16;
    private const int SourceRows = 6;
    private const int VisibleRows = ContainerHeight / RowHeight;

    // Wider and taller than the container in both directions, so everything the clip cuts away would be in
    // the picture if it leaked: the second column reaches four pixels past the container's right edge and
    // four of the six rows past its bottom.
    private const int TableWidth = FirstColumn + SecondColumn;
    private const int TableHeight = SourceRows * RowHeight;
    private const int FirstColumn = 8;
    private const int SecondColumn = 12;
    private const int Columns = 2;

    private const int Quads = VisibleRows * (1 + Columns);
    private const int Runs = VisibleRows * Columns;

    // Guard against failure to converge: a page is rasterized, staged and carried over as many frames as the
    // per-frame upload limit takes, so a test draws until its glyphs are on the GPU.
    private const int MostFramesWaitingForTheGlyphs = 64;

    private static readonly int[] ColumnWidths = [FirstColumn, SecondColumn];

    private App _app;
    private JsonLinesLog _log;
    private BoxFontFace _face;
    private Renderer _renderer;
    private OffscreenTarget _target;
    private byte[] _pixels;
    private byte[] _refilled;
    private GlyphAtlas _atlas;
    private GlyphSupply _supply;
    private TextDrawer _text;
    private UiDrawer _drawer;
    private TableWidget _table;
    private WidgetTree _tree;
    private UiDrawList _list;

    [OneTimeSetUp]
    public void CreateTheApp()
    {
        _app = new App();
        _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
    }

    [OneTimeTearDown]
    public void DisposeTheLogAndTheApp()
    {
        _log.Dispose();
        _app.Dispose();
    }

    // A renderer, an atlas and a screen of their own for every test, so each starts with an empty atlas, an
    // empty upload queue and a table that has not been laid out.
    [SetUp]
    public void CreateTheRendererTheDrawersAndTheScreen()
    {
        _face = new BoxFontFace();
        _renderer = new Renderer(_app, Settings, _log);
        _target = _renderer.CreateOffscreenTarget(TargetWidth, TargetHeight);
        _pixels = new byte[TargetWidth * TargetHeight * OffscreenTarget.BytesPerPixel];
        _refilled = new byte[_pixels.Length];
        _atlas = new GlyphAtlas(PageSize, Pages, Padding);
        _supply = new GlyphSupply(
            _atlas,
            BoxFonts.Ready(_log.CreateLogger("engine:text"), face: _face),
            PixelBudget,
            _log.CreateLogger("engine:text"));
        _text = new TextDrawer(_renderer, _supply);
        _drawer = new UiDrawer(_renderer, _text);
        CreateTheScreen();

        // The texel the renderer fills rectangles from reaches the GPU before the first picture is read.
        Uploads.Finish(_renderer, _target);
    }

    [TearDown]
    public void DisposeTheDrawerTheTargetAndTheRenderer()
    {
        FinishThePageUploads();
        _text.Dispose();
        _target.Dispose();
        _renderer.Dispose();
    }

    private static RendererSettings Settings =>
        new(
            RendererSettings.DefaultFramesInFlight,
            RendererSettings.DefaultSpritesPerFrame,
            RendererSettings.DefaultUploadBytesPerFrame);

    private static Rgba ClearColour => new(32, 64, 128, 255);

    private static Rgba White => new(255, 255, 255, 255);

    /// <summary>What the scene pass fills the whole picture with, under the interface.</summary>
    private static Rgba Scene => new(10, 120, 200, 255);

    // The cell boxes cover their row's background exactly, so a pixel of the background colour anywhere says
    // the boxes were not drawn over it. White text over a box never makes either colour.
    private static Rgba RowBackground => new(255, 0, 0, 255);

    private static Rgba CellBox => new(0, 0, 255, 255);

    /// <summary>The theme the table is drawn in: those two colours, the header strip and white text.</summary>
    private static ResolvedTheme Theme => Themes.Resolved(
        Themes.Style(
            WidgetTree.Table,
            """
            "background": "#ff0000",
            "surface": "#0000ff",
            "foreground": "#ffffff",
            "accent": "#00ffff"
            """),
        Themes.Style(
            WidgetTree.Table,
            """
            "surface": "#00ff00",
            "accent": "#ffff00"
            """,
            TableWidget.HeaderStyleClass));

    /// <summary>The container's clip, which everything the table draws must stay inside.</summary>
    private static PixelBlock Clip => new(0, 0, ContainerWidth, ContainerHeight);

    [Test]
    public void Draw_ATableInAScrollContainerOverTheScene_ShowsItsCellsAndGlyphsInsideTheClipAlone()
    {
        var report = DrawUntilTheGlyphsAreDrawn(Runs);

        Assert.Multiple(() =>
        {
            Assert.That(_table.RowsLaidOut, Is.EqualTo(VisibleRows), "the rows the container shows");
            Assert.That(
                report.Passes[(int)RenderPass.Ui].SpritesDrawn,
                Is.EqualTo(Quads + Runs),
                "the quads and glyphs the interface pass drew");

            AssertTheSceneIsUntouchedOutsideTheClip();
            AssertTheCellBoxesCoverTheirRows();
            AssertEveryGlyphIsOnItsBaselineInItsCell(_pixels);
        });
    }

    [Test]
    public void Draw_AfterTheAtlasThrowsEveryGlyphOut_ShowsTheTextAgainWithoutRebuildingTheCellText()
    {
        DrawUntilTheGlyphsAreDrawn(Runs);
        _pixels.CopyTo(_refilled.AsSpan());
        var rebuilt = _table.CellTextsRebuilt;

        _atlas.Clear();
        DrawUntilTheGlyphsAreDrawn(Runs);

        Assert.Multiple(() =>
        {
            Assert.That(_supply.Statistics.Refills, Is.EqualTo(1), "the refills the atlas went through");
            Assert.That(_table.CellTextsRebuilt, Is.EqualTo(rebuilt), "the cell texts built since the layout");

            // Held against the picture before the refill, which the test above proves holds the text, so this
            // is a comparison of two pictures of a table and not of two empty frames.
            AssertEveryGlyphIsOnItsBaselineInItsCell(_pixels);
            Assert.That(
                Pixels.CountDifferingFrom(_refilled, _pixels),
                Is.Zero,
                "the pixels of the refilled picture differing from the first");
        });
    }

    /// <summary>
    /// A screen of one scroll container with a table in it, laid out over the whole picture and written into
    /// a draw list with room for exactly what the container shows.
    /// </summary>
    private void CreateTheScreen()
    {
        var texts = new string[SourceRows];
        Array.Fill(texts, "A");
        _table = new TableWidget(new WrittenRows([texts, texts]), ColumnWidths, RowHeight, _face, Size);
        _tree = new WidgetTree();
        _tree.Restyle(Theme);
        var container = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Scroll),
            new WidgetLayout { Width = ContainerWidth, Height = ContainerHeight });
        _tree.Add(
            container,
            _tree.KindFor(WidgetTree.Table),
            new WidgetLayout { Width = TableWidth, Height = TableHeight },
            _table);
        _tree.LayOut(TargetWidth, TargetHeight);
        _list = new UiDrawList(
            new DrawQuad[Quads],
            new DrawGlyphRun[Runs],
            new LaidOutGlyph[Runs * TableWidget.CharactersPerCell]);
    }

    /// <summary>
    /// The scene fills the picture and the interface is drawn over it, so a pixel of the scene's own colour
    /// inside the clip says the table left a hole and one of any other colour outside it says the table leaked.
    /// </summary>
    private void AssertTheSceneIsUntouchedOutsideTheClip()
    {
        Assert.That(
            Pixels.CountOtherThan(
                _pixels, TargetWidth, new PixelBlock(ContainerWidth, 0, TargetWidth - ContainerWidth, TargetHeight),
                Scene),
            Is.Zero,
            "the picture right of the container");
        Assert.That(
            Pixels.CountOtherThan(
                _pixels,
                TargetWidth,
                new PixelBlock(0, ContainerHeight, ContainerWidth, TargetHeight - ContainerHeight),
                Scene),
            Is.Zero,
            "the picture below the container");
        Assert.That(
            Pixels.CountOtherThan(_pixels, TargetWidth, Clip, Scene),
            Is.EqualTo(ContainerWidth * ContainerHeight),
            "the pixels of the clip the interface covered");
    }

    /// <summary>
    /// Under every row's glyphs the cell boxes are all there is, and the row background they were drawn over
    /// shows nowhere.
    /// </summary>
    private void AssertTheCellBoxesCoverTheirRows()
    {
        for (var row = 0; row < VisibleRows; row++)
        {
            Assert.That(
                Pixels.CountOtherThan(
                    _pixels,
                    TargetWidth,
                    new PixelBlock(0, (row * RowHeight) + Baseline, ContainerWidth, RowHeight - Baseline),
                    CellBox),
                Is.Zero,
                FormattableString.Invariant($"the pixel rows under the baseline of row {row}"));
        }

        Assert.That(
            Pixels.CountOtherThan(_pixels, TargetWidth, Clip, RowBackground),
            Is.EqualTo(ContainerWidth * ContainerHeight),
            "the pixels of the clip the cell boxes covered");
    }

    // Every cell's text is one box of full coverage around its edge, so the top row of the box is the text's
    // own colour where the layout put the cell: a pixel right of the cell's left edge and the glyph's height
    // above its baseline.
    private static void AssertEveryGlyphIsOnItsBaselineInItsCell(byte[] picture)
    {
        for (var row = 0; row < VisibleRows; row++)
        {
            for (var column = 0; column < Columns; column++)
            {
                var box = new PixelBlock(
                    (column * FirstColumn) + LeftSideBearing, (row * RowHeight) + GlyphTop, GlyphBox, 1);
                Assert.That(
                    Pixels.CountOtherThan(picture, TargetWidth, box, White),
                    Is.Zero,
                    FormattableString.Invariant($"the top row of the glyph of row {row}, column {column}"));
            }
        }
    }

    // The scene under the interface, then the frame's interface over it, read once the glyphs have landed.
    private FrameReport DrawUntilTheGlyphsAreDrawn(int glyphs)
    {
        for (var frame = 0; frame < MostFramesWaitingForTheGlyphs; frame++)
        {
            var report = DrawOneFrame();
            var text = _text.Report;
            if (text.GlyphsDrawn == glyphs && text.PagesWaitingForTheGpu == 0)
            {
                _renderer.WaitForSubmittedFrames();
                _target.ReadPixels(_pixels);
                return report;
            }

            RasterizeAndSendOnAThreadOfItsOwn();
            GlyphUploads.WaitForAChunk(_renderer);
        }

        throw new InvalidOperationException(FormattableString.Invariant(
            $"{MostFramesWaitingForTheGlyphs} frames drew fewer than {glyphs} glyphs from pages the GPU has."));
    }

    // A frame of the whole screen. The tree is written again every frame and laid out none of them, as a game
    // whose screen has not changed does.
    private FrameReport DrawOneFrame()
    {
        _text.StartFrame();
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list, WidgetLooks.Neutral);
        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(TargetWidth, TargetHeight));
        _renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(TargetWidth, TargetHeight));
        _renderer.DrawRectangle(
            RenderPass.Scene, Vector2.Zero, new Vector2(TargetWidth, TargetHeight), Scene);
        _drawer.Draw(_list, UiScale.One, Font);
        return _renderer.EndFrame();
    }

    // Rasterizing a glyph and sending a page are heavy one-off work the engine refuses on the thread that
    // opens the frames (design section 4.2), so a test does them where a game's loading thread would.
    private void RasterizeAndSendOnAThreadOfItsOwn()
    {
        var work = new ThreadOfItsOwn(() => _text.SendGlyphsToTheGpu());
        work.Join();
    }

    // A page texture still carrying rows refuses to be disposed, and only a frame carries them.
    private void FinishThePageUploads()
    {
        for (var frame = 0;
            frame < MostFramesWaitingForTheGlyphs && _text.Report.PagesWaitingForTheGpu > 0;
            frame++)
        {
            GlyphUploads.WaitForAChunk(_renderer);
            _renderer.BeginFrame(_target, ClearColour, clears: 1);
            _renderer.EndFrame();
        }
    }
}

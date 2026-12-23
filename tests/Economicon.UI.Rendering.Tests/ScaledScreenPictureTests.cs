// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Numerics;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Quality.Tests;
using Economicon.Render;
using Economicon.Render.Tests;
using Economicon.UI.Tests;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.UI.Rendering.Tests;

/// <summary>
/// The picture one nested screen of numbered rows makes at the three resolutions the goal names, written out
/// for the owner to look at: the same widgets, the same visible rows and the same logical rectangles every
/// time, cell boxes where the layout put them, nothing of the table outside its container's clip, and the
/// scene still showing around it (work/m5-layout-tree/plan.json, T12).
/// </summary>
/// <remarks>
/// The resolution is this fixture's parameter rather than a constant of a load scene, so the screen is laid
/// out and drawn at each of the three through the same path a scene uses: <see cref="WidgetTree.LayOut(int,
/// int, UiScale)"/>, <see cref="WidgetTree.WriteDrawList"/> and <see cref="UiDrawer.Draw"/>.
/// </remarks>
// One App at a time in a process, so this fixture never runs beside another that makes one.
[NonParallelizable]
public class ScaledScreenPictureTests
{
    /// <summary>
    /// The logical screen all three resolutions come to: 1920x1080 at scale 1, 2560x1440 at 4/3 and
    /// 3840x2160 at 2 are the same screen in logical units, which is why they show the same widgets.
    /// </summary>
    private const int LogicalWidth = 1_920;
    private const int LogicalHeight = 1_080;

    // The sidebar of ScaledLayoutTests, whose widths are the ones that do not divide by three: 305 units is
    // 406 2/3 pixels at 4/3, so the pictures carry the rounding that fixture states as rectangles.
    private const int SidebarWidth = 305;
    private const int HeaderHeight = 25;
    private const int SidebarGap = 5;

    private const int RowHeight = 30;
    private const int SourceRows = 60;
    private const int Columns = 3;
    private const int RowWidth = 1_000;

    // Shorter than the rows it holds, so the clip cuts the table off part way down a row and everything
    // below would be in the picture if it leaked.
    private const int ClipHeight = 1_000;

    private const int TableHeight = SourceRows * RowHeight;
    private const int VisibleRows = (ClipHeight / RowHeight) + 1;
    private const int Quads = VisibleRows * (1 + Columns);
    private const int Runs = VisibleRows * Columns;

    /// <summary>The root, the screen, the sidebar, its header and body, the container and the table.</summary>
    private const int Widgets = 7;

    private const int Font = 0;
    private const int PixelSize = 12;
    private const int AtlasPageSize = 512;
    private const int Padding = 1;
    private const int PixelBudget = 64 * 1024;
    private const int LargestFontBytes = 4 * 1024 * 1024;

    /// <summary>
    /// Pixel rows below a cell's baseline that may still hold the ink of its text: the face draws digits and
    /// capitals, which sit on the baseline, and a rasterized edge reaches a pixel past it.
    /// </summary>
    private const int InkBelowTheBaseline = 2;

    // Guard against failure to converge: a page is rasterized, staged and carried over as many frames as the
    // per-frame upload limit takes, so a test draws until its glyphs are on the GPU.
    private const int MostFramesWaitingForTheGlyphs = 64;

    private static readonly int[] ColumnWidths = [400, 300, 300];
    private static readonly NamespacedId FontId = new("testpack:ui");

    private App _app;
    private JsonLinesLog _log;
    private Renderer _renderer = null!;
    private OffscreenTarget _target = null!;
    private byte[] _pixels = null!;
    private GlyphAtlas _atlas = null!;
    private TextDrawer _text = null!;
    private UiDrawer _drawer = null!;
    private TableWidget _table = null!;
    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;
    private int _screen;
    private int _sidebar;
    private int _header;
    private int _body;
    private int _container;
    private int _tableWidget;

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

    [TearDown]
    public void DisposeTheDrawerTheTargetAndTheRenderer()
    {
        FinishThePageUploads();
        _text.Dispose();
        _target.Dispose();
        _renderer.Dispose();
    }

    /// <summary>What the frame is cleared to, which the scene pass then covers everywhere.</summary>
    private static Rgba ClearColour => new(0, 0, 0, 255);

    /// <summary>The neutral grey the scene pass fills the whole picture with, under the interface.</summary>
    private static Rgba Scene => new(16, 16, 16, 255);

    // Neutral greys far enough apart to tell by eye and by pixel. The cell boxes cover their row's background
    // exactly, so a pixel of the background colour anywhere says the boxes were not drawn over it, and text
    // over a box is a blend of the box and the text colour, which is never either of the other two.
    private static Rgba RowBackground => new(48, 48, 48, 255);

    private static Rgba CellBox => new(96, 96, 96, 255);

    /// <summary>The theme those greys reach the picture as: style defs loaded as a pack's own are.</summary>
    private static ResolvedTheme Theme => Themes.Resolved(
        Themes.Style(
            WidgetTree.Table,
            """
            "background": "#303030",
            "surface": "#606060",
            "foreground": "#e8e8e8",
            "accent": "#c8c8c8"
            """),
        Themes.Style(
            WidgetTree.Table,
            """
            "surface": "#909090",
            "accent": "#b0b0b0"
            """,
            TableWidget.HeaderStyleClass));

    /// <summary>The container's clip in logical units, which everything the table draws stays inside.</summary>
    private static LaidOutRect Clip => new(SidebarWidth, 0, RowWidth, ClipHeight);

    [TestCase(1_920, 1_080, 1, 1)]
    [TestCase(2_560, 1_440, 4, 3)]
    [TestCase(3_840, 2_160, 2, 1)]
    public void Draw_TheNestedScreenAtAResolution_ShowsTheSameRowsInsideTheClipOverTheScene(
        int width, int height, int numerator, int denominator)
    {
        var scale = UiScale.OfRatio(numerator, denominator);
        BuildTheSceneAndTheScreen(width, height);

        _tree.LayOut(width, height, scale);
        var glyphs = GlyphsTheCellsLaidOut();
        var report = DrawUntilTheGlyphsAreDrawn(glyphs, width, height, scale);
        var picture = SaveThePicture(width, height);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.Count, Is.EqualTo(Widgets), "the widgets of the screen");
            AssertEveryWidgetIsWhereTheLogicalScreenPutsIt();
            Assert.That(_table.RowsLaidOut, Is.EqualTo(VisibleRows), "the rows the container shows");
            Assert.That(
                report.Passes[(int)RenderPass.Ui].SpritesDrawn,
                Is.EqualTo(Quads + glyphs),
                "the quads and glyphs the interface pass drew");

            AssertTheSceneShowsOutsideTheClipAndNowhereInside(width, height, scale);
            AssertTheCellBoxesCoverEveryRowUnderItsText(width, scale);
            AssertEveryVisibleCellHasText(width, scale);
            Assert.That(File.Exists(picture), Is.True, picture);
        });

        TestContext.Out.WriteLine(picture);
    }

    /// <summary>
    /// A screen of a sidebar beside a scroll container holding a table of numbered rows, drawn into a target
    /// of this pixel size with a renderer, an atlas and a tree of its own.
    /// </summary>
    private void BuildTheSceneAndTheScreen(int width, int height)
    {
        _renderer = new Renderer(_app, Settings, _log);
        _target = _renderer.CreateOffscreenTarget(width, height);
        _pixels = new byte[width * height * OffscreenTarget.BytesPerPixel];
        var logger = _log.CreateLogger("engine:text");
        var fonts = new FontLibrary(TrueTypeFonts.Read, LargestFontBytes, logger);
        fonts.Register(FontId, TestFonts.Syncopate());

        // Read here rather than on the work thread: the table lays its cells out in this face as it is built.
        fonts.Load();
        if (!fonts.TryFace(Font, out var face))
        {
            throw new InvalidOperationException("The screen's font could not be read.");
        }

        _atlas = new GlyphAtlas(AtlasPageSize, pageCount: 1, Padding);
        _text = new TextDrawer(_renderer, new GlyphSupply(_atlas, fonts, PixelBudget, logger));
        _drawer = new UiDrawer(_renderer, _text);
        CreateTheScreen(face);

        // The texel the renderer fills rectangles from reaches the GPU before the first picture is read.
        Uploads.Finish(_renderer, _target);
    }

    private void CreateTheScreen(IFontFace face)
    {
        _table = new TableWidget(NumberedRows(), ColumnWidths, RowHeight, face, PixelSize);
        _tree = new WidgetTree();
        _tree.Restyle(Theme);
        var row = _tree.KindFor(WidgetTree.Row);
        var column = _tree.KindFor(WidgetTree.Column);
        _screen = _tree.Add(
            WidgetTree.Root, row, new WidgetLayout { Grow = 1, CrossAlignment = CrossAlignment.Stretch });
        _sidebar = _tree.Add(
            _screen,
            column,
            new WidgetLayout { Width = SidebarWidth, Gap = SidebarGap, CrossAlignment = CrossAlignment.Stretch });

        // All of a widget's children go in together: the tree keeps them as one span.
        _container = _tree.Add(
            _screen,
            _tree.KindFor(WidgetTree.Scroll),
            new WidgetLayout { Width = RowWidth, Height = ClipHeight });
        _header = _tree.Add(_sidebar, row, new WidgetLayout { Height = HeaderHeight });
        _body = _tree.Add(_sidebar, row, new WidgetLayout { Grow = 1 });
        _tableWidget = _tree.Add(
            _container,
            _tree.KindFor(WidgetTree.Table),
            new WidgetLayout { Width = RowWidth, Height = TableHeight },
            _table);
        _list = new UiDrawList(
            new DrawQuad[Quads],
            new DrawGlyphRun[Runs],
            new LaidOutGlyph[Runs * TableWidget.CharactersPerCell]);
    }

    /// <summary>Rows the owner can count in the picture: each one says its own number three ways.</summary>
    private static WrittenRows NumberedRows()
    {
        var names = new string[SourceRows];
        var numbers = new long[SourceRows];
        var sevens = new long[SourceRows];
        for (var row = 0; row < SourceRows; row++)
        {
            names[row] = string.Format(CultureInfo.InvariantCulture, "ROW {0}", row);
            numbers[row] = row;
            sevens[row] = row * 7L;
        }

        return new WrittenRows([names, numbers, sevens]);
    }

    private static RendererSettings Settings =>
        new(
            RendererSettings.DefaultFramesInFlight,
            RendererSettings.DefaultSpritesPerFrame,
            RendererSettings.DefaultUploadBytesPerFrame);

    private int GlyphsTheCellsLaidOut()
    {
        var glyphs = 0;
        foreach (var cell in _table.Cells)
        {
            glyphs += _table.GlyphsOf(cell).Length;
        }

        return glyphs;
    }

    /// <summary>
    /// Where this fixture's own layout puts every widget, in logical units: the same rectangles whichever of
    /// the three resolutions drew the picture, which is what ScaledLayoutTests proves about the rectangles
    /// and what makes the three pictures pictures of one screen.
    /// </summary>
    private void AssertEveryWidgetIsWhereTheLogicalScreenPutsIt()
    {
        Assert.That(
            _tree.RectangleOf(WidgetTree.Root),
            Is.EqualTo(new LaidOutRect(0, 0, LogicalWidth, LogicalHeight)),
            "the root");
        Assert.That(
            _tree.RectangleOf(_screen),
            Is.EqualTo(new LaidOutRect(0, 0, LogicalWidth, LogicalHeight)),
            "the screen");
        Assert.That(
            _tree.RectangleOf(_sidebar),
            Is.EqualTo(new LaidOutRect(0, 0, SidebarWidth, LogicalHeight)),
            "the sidebar");
        Assert.That(
            _tree.RectangleOf(_header),
            Is.EqualTo(new LaidOutRect(0, 0, SidebarWidth, HeaderHeight)),
            "the sidebar's header");
        Assert.That(
            _tree.RectangleOf(_body),
            Is.EqualTo(new LaidOutRect(
                0, HeaderHeight + SidebarGap, SidebarWidth, LogicalHeight - HeaderHeight - SidebarGap)),
            "the sidebar's body");
        Assert.That(_tree.RectangleOf(_container), Is.EqualTo(Clip), "the scroll container");
        Assert.That(
            _tree.RectangleOf(_tableWidget),
            Is.EqualTo(new LaidOutRect(SidebarWidth, 0, RowWidth, TableHeight)),
            "the table");
        Assert.That(_tree.ClipOf(_tableWidget), Is.EqualTo(Clip), "the table's clip");
    }

    /// <summary>
    /// The scene fills the picture and the interface is drawn over it, so a pixel of the scene's own colour
    /// inside the clip says the table left a hole and one of any other colour outside it says it leaked.
    /// </summary>
    private void AssertTheSceneShowsOutsideTheClipAndNowhereInside(int width, int height, UiScale scale)
    {
        var clip = BlockOf(scale.PixelsOf(Clip));
        Assert.That(
            Pixels.CountOtherThan(_pixels, width, clip, Scene),
            Is.EqualTo(clip.Width * clip.Height),
            "the pixels of the clip the interface covered");
        Assert.That(
            Pixels.CountOtherThan(_pixels, width, new PixelBlock(0, 0, width, height), Scene),
            Is.EqualTo(clip.Width * clip.Height),
            "the pixels of the whole picture the interface covered");
    }

    /// <summary>
    /// Under every row's text the cell boxes are all there is, so each cell is where the layout put it, and
    /// the row background they were drawn over shows nowhere.
    /// </summary>
    private void AssertTheCellBoxesCoverEveryRowUnderItsText(int width, UiScale scale)
    {
        foreach (var cell in _table.Cells)
        {
            var bottom = scale.PixelsOf(cell.Rectangle.Y + cell.Rectangle.Height);
            var under = scale.PixelsOf(cell.Baseline) + InkBelowTheBaseline;
            if (bottom > scale.PixelsOf(Clip.Y + Clip.Height))
            {
                continue;
            }

            var left = scale.PixelsOf(cell.Rectangle.X);
            var box = new PixelBlock(
                left, under, scale.PixelsOf(cell.Rectangle.X + cell.Rectangle.Width) - left, bottom - under);
            Assert.That(
                Pixels.CountOtherThan(_pixels, width, box, CellBox),
                Is.Zero,
                FormattableString.Invariant($"the pixels under the text of row {cell.Row}, column {cell.Column}"));
        }

        var clip = BlockOf(scale.PixelsOf(Clip));
        Assert.That(
            Pixels.CountOtherThan(_pixels, width, clip, RowBackground),
            Is.EqualTo(clip.Width * clip.Height),
            "the pixels of the clip the cell boxes covered");
    }

    /// <summary>
    /// Every cell the container shows whole has text in it: the face is antialiased, so its ink is a blend
    /// of the text colour and the box under it rather than the text colour itself, and what a test can say
    /// is that the cell is not the box colour everywhere.
    /// </summary>
    private void AssertEveryVisibleCellHasText(int width, UiScale scale)
    {
        foreach (var cell in _table.Cells)
        {
            var box = BlockOf(scale.PixelsOf(cell.Rectangle));
            if (box.Top + box.Height > scale.PixelsOf(Clip.Y + Clip.Height))
            {
                continue;
            }

            Assert.That(
                Pixels.CountOtherThan(_pixels, width, box, CellBox),
                Is.Positive,
                FormattableString.Invariant($"the ink of row {cell.Row}, column {cell.Column}"));
        }
    }

    /// <summary>
    /// Writes the picture where the owner can open it, beside the goal's own files, and answers the path so
    /// the test reports it and the summary can link it.
    /// </summary>
    private string SaveThePicture(int width, int height)
    {
        var folder = Path.Combine(Worktree.Root, "work", "m5-layout-tree", "pictures");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(
            folder, FormattableString.Invariant($"screen-{width}x{height}.png"));
        using var writes = new PictureWrites();
        writes.Save(_target, path);
        writes.WaitForEveryPicture();
        return path;
    }

    private static PixelBlock BlockOf(LaidOutRect pixels) =>
        new(pixels.X, pixels.Y, pixels.Width, pixels.Height);

    // The scene under the interface, then the frame's interface over it, read once the glyphs have landed.
    private FrameReport DrawUntilTheGlyphsAreDrawn(int glyphs, int width, int height, UiScale scale)
    {
        for (var frame = 0; frame < MostFramesWaitingForTheGlyphs; frame++)
        {
            var report = DrawOneFrame(width, height, scale);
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
    private FrameReport DrawOneFrame(int width, int height, UiScale scale)
    {
        _text.StartFrame();
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list, WidgetLooks.Neutral);
        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(width, height));
        _renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(width, height));
        _renderer.DrawRectangle(RenderPass.Scene, Vector2.Zero, new Vector2(width, height), Scene);
        _drawer.Draw(_list, scale, Font);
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

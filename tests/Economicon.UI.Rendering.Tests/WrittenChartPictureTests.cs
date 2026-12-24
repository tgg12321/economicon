// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using Economicon.Core.Tests;
using Economicon.Platform;
using Economicon.Quality.Tests;
using Economicon.Render;
using Economicon.Render.Tests;
using Economicon.UI.Tests;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.UI.Rendering.Tests;

/// <summary>
/// The pictures a line chart and a bar chart of generated values make, written out beside the goal's own
/// files for the owner to look at: the grid and the labels of both axes, the series sweeping the plot, and
/// bars standing on the zero line above it and below it (work/m5-charts/plan.json, T5).
/// </summary>
// One App at a time in a process, so this fixture never runs beside another that makes one.
[NonParallelizable]
public class WrittenChartPictureTests
{
    // Big enough for the owner to read the labels and follow the lines, and small enough that a frame on a
    // software GPU stays well inside a fast test's second.
    private const int Width = 960;
    private const int Height = 540;

    private const int Font = 0;
    private const int PixelSize = 14;
    private const int AtlasPageSize = 512;
    private const int Padding = 1;
    private const int PixelBudget = 64 * 1024;
    private const int LargestFontBytes = 4 * 1024 * 1024;
    private const int MostFramesWaitingForTheGlyphs = 64;

    /// <summary>How long the pointer rests on the chart before its note opens.</summary>
    private const int NoteDelay = 100;

    /// <summary>What the note wraps at, and the space between its text and its edges.</summary>
    private const int NoteWidestLine = 300;

    /// <summary>The history the line chart shows: three series long enough to need reducing.</summary>
    private const int SeriesCount = 3;
    private const int PointsAppended = 4_000;

    /// <summary>
    /// The value the flat series holds at every tick. Above every generated reading, so the chart's value
    /// axis puts it along the top of the plot, which is the band the note opens in.
    /// </summary>
    private const double FlatValue = 400;

    /// <summary>The list the bar chart shows: two years of a quantity that swings either side of zero.</summary>
    private const int BarCount = 24;

    private static readonly NamespacedId FontId = new("testpack:ui");

    private static readonly ChartStyle Style = ChartStyle.Neutral with
    {
        PlotBackground = new Rgba(18, 20, 28, 255),
        Grid = new Rgba(52, 56, 68, 255),
        Labels = new Rgba(208, 212, 220, 255),
        LineWidth = 2,
        GridWidth = 1,
        BarGap = 3,
        LabelGap = 6,
        ValueGutter = 70,
        TickGutter = 22,
        TargetTicks = 6,
    };

    private static readonly Rgba[] SeriesInks =
    [
        new Rgba(236, 112, 99, 255),
        new Rgba(130, 224, 170, 255),
        new Rgba(133, 193, 233, 255),
    ];

    private static readonly Rgba BarInk = new(241, 196, 15, 255);

    /// <summary>
    /// The colour of the series laid flat across the band the note opens in, which nothing else in the
    /// picture is drawn in: a pixel of it inside the note's box is a line drawn over the note.
    /// </summary>
    private static readonly Rgba FlatInk = new(255, 0, 255, 255);

    /// <summary>The fill of the open note, which nothing else in the picture is drawn in.</summary>
    private static readonly Rgba NoteBackground = new(246, 246, 250, 255);

    /// <summary>
    /// The theme the note is drawn in, loaded as a pack's own styles are: only the tooltip kind is styled, so
    /// the charts themselves keep the style the test sets on them.
    /// </summary>
    private static ResolvedTheme NoteTheme => Themes.Resolved(
        Themes.Style(
            WidgetTree.Tooltip,
            $$"""
            "background": "#f6f6fa",
            "foreground": "#0a0a0e",
            "delay": { "milliseconds": {{NoteDelay}} }
            """));

    private App _app;
    private JsonLinesLog _log;
    private Renderer _renderer = null!;
    private OffscreenTarget _target = null!;
    private byte[] _pixels = null!;
    private TextDrawer _text = null!;
    private UiDrawer _drawer = null!;
    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;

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

    [SetUp]
    public void CreateTheRendererAndTheDrawers()
    {
        _renderer = new Renderer(_app, Settings, _log);
        _target = _renderer.CreateOffscreenTarget(Width, Height);
        _pixels = new byte[Width * Height * OffscreenTarget.BytesPerPixel];
        _tree = new WidgetTree();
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

    private static Rgba ClearColour => new(0, 0, 0, 255);

    [Test]
    public void Draw_ALineChartOfGeneratedValues_WritesItsPictureOutForTheOwner()
    {
        var chart = new LineChartWidget(TheFace(), PixelSize) { Style = Style };
        for (var series = 0; series < SeriesCount; series++)
        {
            chart.Add(GeneratedHistory(series), SeriesInks[series]);
        }

        _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.LineChart),
            new WidgetLayout { Width = Width, Height = Height },
            chart);
        _list = ADrawListFor(quads: 256, lines: SeriesCount, points: SeriesCount * 2 * Width);
        _tree.LayOut(Width, Height);
        DrawUntilTheGlyphsAreDrawn();
        var picture = SaveThePicture("line-chart");

        Assert.Multiple(() =>
        {
            Assert.That(chart.Report.PointsHeld, Is.EqualTo(SeriesCount * PointsAppended));
            Assert.That(chart.Report.Segments, Is.GreaterThan(SeriesCount), "every series was drawn");
            foreach (var ink in SeriesInks)
            {
                Assert.That(PixelsOf(ink), Is.GreaterThan(0), "pixels of a series");
            }

            AssertThePictureIsThere(picture);
        });

        TestContext.Out.WriteLine(picture);
    }

    [Test]
    public void Draw_ABarChartOfGeneratedValues_WritesItsPictureOutForTheOwner()
    {
        var chart = new BarChartWidget(TheFace(), PixelSize) { Style = Style };
        chart.Show(GeneratedValues(), BarInk);

        _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.BarChart),
            new WidgetLayout { Width = Width, Height = Height },
            chart);
        _list = ADrawListFor(quads: 256 + BarCount, lines: 1, points: 2);
        _tree.LayOut(Width, Height);
        DrawUntilTheGlyphsAreDrawn();
        var picture = SaveThePicture("bar-chart");

        Assert.Multiple(() =>
        {
            Assert.That(chart.Report.PointsDrawn, Is.EqualTo(BarCount), "every bar was drawn");
            Assert.That(PixelsOf(BarInk), Is.GreaterThan(0), "pixels of a bar");
            AssertThePictureIsThere(picture);
        });

        TestContext.Out.WriteLine(picture);
    }

    // The same list, shown by a chart nothing hands values to: a binding reads it out of the view model's
    // published rows. The picture must be the one the chart's own Show would have drawn from those values.
    [Test]
    public void Draw_ABarChartBoundToAPublishedList_WritesThePictureItsOwnValuesWouldHave()
    {
        var view = new HarvestView();
        view.Harvests.Take(GeneratedHarvests());
        var chart = new BarChartWidget(TheFace(), PixelSize) { Style = Style };
        new BoundValues<HarvestView>(view).Charts(
            chart, nameof(HarvestView.Harvests), column: 0, BarInk, view.Rows);

        _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.BarChart),
            new WidgetLayout { Width = Width, Height = Height },
            chart);
        _list = ADrawListFor(quads: 256 + BarCount, lines: 1, points: 2);
        _tree.LayOut(Width, Height);
        DrawUntilTheGlyphsAreDrawn();
        var picture = SaveThePicture("bar-chart-bound");

        Assert.Multiple(() =>
        {
            Assert.That(chart.Report.PointsDrawn, Is.EqualTo(BarCount), "every bar was drawn");
            Assert.That(PixelsOf(BarInk), Is.GreaterThan(0), "pixels of a bar");
            AssertThePictureIsThere(picture);
        });

        TestContext.Out.WriteLine(picture);
    }

    [Test]
    public void Draw_ALineChartThePointerRestsOn_WritesItsPictureWithTheNoteOpen()
    {
        _tree.Restyle(NoteTheme);
        var face = TheFace();
        var chart = new LineChartWidget(face, PixelSize) { Style = Style };
        for (var series = 0; series < SeriesCount; series++)
        {
            chart.Add(GeneratedHistory(series), SeriesInks[series]);
        }

        // A series laid flat along the top of the plot, which is where the note opens: before the note was
        // given a layer of its own the series were drawn over it, and this one crosses its box.
        chart.Add(AFlatHistory(), FlatInk);

        var note = new TooltipWidget(
            string.Empty, face, PixelSize, NoteWidestLine, new Padding(8, 5, 8, 5));
        chart.Note = note;
        _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.LineChart),
            new WidgetLayout { Width = Width, Height = Height },
            chart);
        _tree.Add(WidgetTree.Root, _tree.KindFor(WidgetTree.Tooltip), new WidgetLayout(), note);
        _list = ADrawListFor(quads: 256, lines: SeriesCount + 1, points: (SeriesCount + 1) * 2 * Width);
        _tree.LayOut(Width, Height);

        // The pointer points at the chart of the frame before it, and then rests the delay out over a column
        // in the middle of the plot, where all three lines have a reading to show.
        DrawUntilTheGlyphsAreDrawn();
        PointAtTheChart(Width / 2, 0);
        PointAtTheChart(Width / 2, NoteDelay);
        _tree.LayOut(Width, Height);
        DrawUntilTheGlyphsAreDrawn();
        var picture = SaveThePicture("line-chart-tooltip");

        Assert.Multiple(() =>
        {
            Assert.That(note.IsOpen(_tree, NoteDelay), Is.True, "the note the pointer rested for");
            Assert.That(
                note.Text.Text.Split('\n'),
                Has.Length.EqualTo(SeriesCount + 1),
                "one reading a series: " + note.Text.Text);
            Assert.That(PixelsOf(NoteBackground), Is.GreaterThan(0), "pixels of the note");
            Assert.That(
                PixelsOfTheFlatSeries(BesideTheNote(note.Box)),
                Is.GreaterThan(0),
                "the flat series runs through the rows the note opened in, so it does cross its box");
            Assert.That(
                PixelsOfTheFlatSeries(Inside(note.Box)),
                Is.Zero,
                "no pixel of a series inside the open note: the note is drawn over the lines");
            AssertThePictureIsThere(picture);
        });

        TestContext.Out.WriteLine(picture);
    }

    /// <summary>
    /// A history the owner can follow: a slow swing with a faster one on top of it, each series offset from
    /// the last, so the three lines sweep the plot without lying on each other.
    /// </summary>
    private static ChartSeries GeneratedHistory(int series)
    {
        var points = new ChartSeries(PointsAppended, plotColumns: 2);
        for (var tick = 0L; tick < PointsAppended; tick++)
        {
            var slow = Math.Sin((tick / 420.0) + series);
            var fast = Math.Sin(tick / 23.0) / 5;
            points.Append(tick, 100 + (40 * (series + 1) * (slow + fast)));
        }

        return points;
    }

    /// <summary>A history that never moves, so its line is drawn flat across the plot.</summary>
    private static ChartSeries AFlatHistory()
    {
        var points = new ChartSeries(PointsAppended, plotColumns: 2);
        for (var tick = 0L; tick < PointsAppended; tick++)
        {
            points.Append(tick, FlatValue);
        }

        return points;
    }

    /// <summary>A list that swings either side of zero, so the picture shows bars both ways from it.</summary>
    private static double[] GeneratedValues()
    {
        var values = new double[BarCount];
        for (var bar = 0; bar < BarCount; bar++)
        {
            values[bar] = Math.Round(60 * Math.Sin(bar / 2.4)) + (bar % 3) - 1;
        }

        return values;
    }

    /// <summary>The same list as rows a view model publishes, which is what the bound chart is read from.</summary>
    private static Harvest[] GeneratedHarvests()
    {
        var values = GeneratedValues();
        var rows = new Harvest[values.Length];
        for (var bar = 0; bar < values.Length; bar++)
        {
            rows[bar] = new Harvest { Tonnes = (long)values[bar] };
        }

        return rows;
    }

    private void PointAtTheChart(int x, long atMilliseconds) =>
        _tree.ReportPointer(new PointerFrame(x, Height / 2) { AtMilliseconds = atMilliseconds });

    private static UiDrawList ADrawListFor(int quads, int lines, int points) =>
        new(
            new DrawQuad[quads],
            new DrawGlyphRun[128],
            new LaidOutGlyph[128 * ChartAxis.LongestLabel],
            new DrawPolyline[lines],
            new Vector2[points]);

    /// <summary>
    /// The real font the other drawing tests read, with the drawers that put it on the GPU. Read on this
    /// thread because a chart lays its labels out in the face as it is written into the draw list.
    /// </summary>
    private IFontFace TheFace()
    {
        var logger = _log.CreateLogger("engine:text");
        var fonts = new FontLibrary(TrueTypeFonts.Read, LargestFontBytes, logger);
        fonts.Register(FontId, TestFonts.Syncopate());
        fonts.Load();
        if (!fonts.TryFace(Font, out var face))
        {
            throw new InvalidOperationException("The chart's font could not be read.");
        }

        _text = new TextDrawer(_renderer, new GlyphSupply(new GlyphAtlas(AtlasPageSize, 1, Padding), fonts, PixelBudget, logger));
        _drawer = new UiDrawer(_renderer, _text);

        // The texel the renderer fills rectangles from reaches the GPU before the first picture is read.
        Uploads.Finish(_renderer, _target);
        return face;
    }

    /// <summary>The note's own box, as a block of the picture's pixels.</summary>
    private static PixelBlock Inside(LaidOutRect box) => new(box.X, box.Y, box.Width, box.Height);

    /// <summary>
    /// The rows the note opened in, right of it: where the flat series is drawn and nothing covers it, so a
    /// picture with the series in those rows proves the line really crosses the note's box.
    /// </summary>
    private static PixelBlock BesideTheNote(LaidOutRect box) =>
        new(box.X + box.Width, box.Y, Width - box.X - box.Width, box.Height);

    /// <summary>How many pixels of one block of the picture are the flat series' own colour.</summary>
    private int PixelsOfTheFlatSeries(PixelBlock block) =>
        (block.Width * block.Height)
        - Pixels.CountOtherThan(_pixels, Width, block, FlatInk);

    /// <summary>How many pixels of the picture are exactly one colour.</summary>
    private int PixelsOf(Rgba ink) =>
        (Width * Height) - Pixels.CountOtherThan(_pixels, ink.Red, ink.Green, ink.Blue, ink.Alpha);

    private static void AssertThePictureIsThere(string path)
    {
        Assert.That(File.Exists(path), Is.True, path);
        var written = PngFile.Read(File.ReadAllBytes(path));
        Assert.That((written.Width, written.Height), Is.EqualTo((Width, Height)), "the picture's size");
    }

    /// <summary>
    /// Writes the picture where the owner can open it, beside the goal's own files, and answers the path so
    /// the test reports it and the summary can link it.
    /// </summary>
    private string SaveThePicture(string name)
    {
        var folder = Path.Combine(Worktree.Root, "work", "m5-charts", "pictures");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, name + ".png");
        using var writes = new PictureWrites();
        writes.Save(_target, path);
        writes.WaitForEveryPicture();
        return path;
    }

    // The frame's interface over a cleared target, read once the glyphs have landed.
    private void DrawUntilTheGlyphsAreDrawn()
    {
        for (var frame = 0; frame < MostFramesWaitingForTheGlyphs; frame++)
        {
            DrawOneFrame();
            var text = _text.Report;
            if (text.GlyphsDrawn == _list.Glyphs.Length && text.PagesWaitingForTheGpu == 0)
            {
                _renderer.WaitForSubmittedFrames();
                _target.ReadPixels(_pixels);
                return;
            }

            RasterizeAndSendOnAThreadOfItsOwn();
            GlyphUploads.WaitForAChunk(_renderer);
        }

        throw new InvalidOperationException(FormattableString.Invariant(
            $"{MostFramesWaitingForTheGlyphs} frames never drew every glyph from pages the GPU has."));
    }

    private void DrawOneFrame()
    {
        _text.StartFrame();
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list);
        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(Width, Height));
        _drawer.Draw(_list, UiScale.One, Font);
        _renderer.EndFrame();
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

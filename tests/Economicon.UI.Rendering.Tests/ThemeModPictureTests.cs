// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Numerics;
using Economicon.Content;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Quality.Tests;
using Economicon.Render;
using Economicon.Sim;
using Economicon.UI.Tests;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.UI.Rendering.Tests;

/// <summary>
/// The pictures the owner opens for this goal: one screen of a label, a table and a chart, drawn from the
/// committed pack that stands in for a game's own look, in each of its two test languages, and again with
/// the committed data mod loaded beside it (goal.md, <i>How the owner will check it</i>). Everything is loaded
/// through the one content load a game runs, so a colour edited in either pack changes the picture this
/// writes.
/// </summary>
// One App at a time in a process, so this fixture never runs beside another that makes one.
[NonParallelizable]
public class ThemeModPictureTests
{
    private const int Width = 240;
    private const int Height = 200;

    private const int PixelSize = 8;
    private const int AtlasPageSize = 256;
    private const int AtlasPadding = 1;
    private const int PixelBudget = 64 * 1024;
    private const int LargestFontBytes = 4 * 1024;

    private const int MostQuads = 64;
    private const int MostGlyphRuns = 32;
    private const int MostGlyphs = 512;
    private const int MostLines = 2;
    private const int MostLinePoints = 4 * Width;

    private const int LabelHeight = 16;
    private const int RowHeight = 16;
    private const int HeaderHeight = 16;
    private const int Rows = 3;

    /// <summary>How tall the chart under the table is, and how many readings it shows.</summary>
    private const int ChartHeight = 72;

    private const int ChartPoints = 12;

    private const int MostFramesWaitingForTheGlyphs = 64;

    /// <summary>The goal folder the pictures are written under, beside its own files.</summary>
    private const string Goal = "m5-themes-text";

    private const string PlainTheme = "testpack.themes:plain";
    private const string PlainLine = "testpack.themes:plain-line";

    private static readonly int[] ColumnWidths = [120, 80];
    private static readonly string[] TableHeaders = ["one", "two"];
    private static readonly object[] TableRows =
        [new[] { "first", "second", "third" }, new long[] { 3, 1, 4 }];

    private App _app = null!;

    /// <summary>The fill of a cell box the mod patches the base pack's table style to.</summary>
    private static Rgba ModSurface => new(75, 107, 50, 255);

    /// <summary>The grid across the chart's plot the mod patches the base pack's chart style to.</summary>
    private static Rgba ModChartGrid => new(217, 79, 43, 255);

    /// <summary>The line the chart's one series is drawn in, which is the screen's own and no theme's.</summary>
    private static Rgba SeriesInk => new(236, 112, 99, 255);

    /// <summary>
    /// The geometry the screen gives the chart. Its three colours are left at the neutral default, so the
    /// theme in use sets them and the mod's patch of the grid reaches the picture.
    /// </summary>
    private static ChartStyle ChartGeometry => ChartStyle.Neutral with
    {
        LineWidth = 2,
        GridWidth = 1,
        LabelGap = 4,
        ValueGutter = 40,
        TickGutter = 14,
        TargetTicks = 3,
    };

    private static Rgba ClearColour => new(16, 16, 16, 255);

    private static ImmutableArray<string> BasePack => [PackPath("testpack-themes-base")];

    private static ImmutableArray<string> BasePackAndTheMod =>
        [PackPath("testpack-themes-base"), PackPath("testpack-themes-mod")];

    [OneTimeSetUp]
    public void CreateTheApp() => _app = new App();

    [OneTimeTearDown]
    public void DisposeTheApp() => _app.Dispose();

    /// <summary>
    /// The screen in both test languages and with the data mod loaded: the three pictures differ from one
    /// another, and the cell fill and the chart grid the mod patches show in the mod's picture and in
    /// neither of the others. A theme or a wording a pack set no longer reached would leave two of these the
    /// same bytes.
    /// </summary>
    [Test]
    public void Draw_TheCommittedPacksWithAndWithoutTheDataMod_WritesAPictureOfEachAndTheyDiffer()
    {
        var english = Drawn(BasePack, "en", "themes-base-pack");
        var second = Drawn(BasePack, "xx", "themes-base-pack-second-language");
        var withTheMod = Drawn(BasePackAndTheMod, "en", "themes-with-the-mod");

        Assert.Multiple(() =>
        {
            Assert.That(english.Picture, Is.Not.EqualTo(second.Picture), "the two test languages");
            Assert.That(english.Picture, Is.Not.EqualTo(withTheMod.Picture), "the base look against the mod's");
            Assert.That(
                withTheMod.PixelsOfTheModsSurface,
                Is.GreaterThan(0),
                "the cell fill the mod patched, in the mod's own picture");
            Assert.That(
                english.PixelsOfTheModsSurface,
                Is.Zero,
                "and nowhere in the picture of the base pack alone");
            Assert.That(
                withTheMod.PixelsOfTheModsChartGrid,
                Is.GreaterThan(0),
                "the grid across the chart the mod patched, in the mod's own picture");
            Assert.That(
                english.PixelsOfTheModsChartGrid,
                Is.Zero,
                "and nowhere in the picture of the base pack alone");
        });
    }

    private static string PackPath(string pack) =>
        Path.Combine(AppContext.BaseDirectory, "testpacks", pack);

    /// <summary>
    /// Builds the screen from those packs in that language, draws it until its glyphs are on the GPU, and
    /// writes the picture where the owner can open it. Everything the variant needs is its own: another
    /// pack set numbers its fonts differently, so a library, an atlas and a drawer are made per picture.
    /// </summary>
    private (byte[] Picture, int PixelsOfTheModsSurface, int PixelsOfTheModsChartGrid) Drawn(
        ImmutableArray<string> folders, string language, string name)
    {
        using var log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        using var packs = PackSet.Open(folders);
        Assert.That(packs.Errors, Is.Empty);
        var themes = new ThemeLibrary();
        var texts = new TextLibrary(log.CreateLogger("engine:text"));
        var load = ContentLoad.Of(
            packs,
            ModuleDefTypes.Of(new ThemeModule()),
            new RuleValueCatalogue([]),
            themes.Load,
            texts.Load);
        Assert.That(load.Errors, Is.Empty);

        using var renderer = new Renderer(_app, Settings, log, new PackArt(packs.Lookup).Open);
        using var target = renderer.CreateOffscreenTarget(Width, Height);
        var logger = log.CreateLogger("engine:text");
        var fonts = new FontLibrary(BoxFontFile.Read, LargestFontBytes, logger);
        var content = new PresentationContent(themes, fonts, packs.Lookup, renderer.LoadTexture);
        var faults = new List<ContentError>();
        content.RegisterTheFontsTheStylesName(faults);
        Assert.That(faults, Is.Empty, "the packs hold the font files their styles name");

        // Read here rather than on the work thread: the widgets lay their text out as they are built.
        fonts.Load();
        var theme = themes.Resolve(new NamespacedId(PlainTheme));
        var art = ThemeArt.Of(theme, fonts, packs.Lookup, renderer.LoadTexture, faults);
        Assert.That(faults, Is.Empty, "the packs hold the font and the picture the plain theme names");
        var font = art.FontOf(theme.StyleOf(WidgetTree.Table, null));
        if (!fonts.TryFace(font, out var face))
        {
            throw new InvalidOperationException($"The theme's font for '{name}' could not be read.");
        }

        var tree = BuildTheScreen(face!, texts, language);
        tree.Restyle(theme);
        using var text = new TextDrawer(renderer, new GlyphSupply(new GlyphAtlas(
            AtlasPageSize, pageCount: 1, AtlasPadding), fonts, PixelBudget, logger));
        var drawer = new UiDrawer(renderer, text);
        var pixels = new byte[Width * Height * OffscreenTarget.BytesPerPixel];
        DrawUntilTheGlyphsAreDrawn(renderer, target, tree, drawer, text, font, pixels);
        var written = SaveThePicture(target, name);
        FinishThePageUploads(renderer, target, text);
        return (
            written,
            PixelsOfTheColour(pixels, ModSurface),
            PixelsOfTheColour(pixels, ModChartGrid));
    }

    private static RendererSettings Settings =>
        new(
            RendererSettings.DefaultFramesInFlight,
            MostQuads + MostGlyphs,
            RendererSettings.DefaultUploadBytesPerFrame);

    /// <summary>
    /// A label saying the pack's one plain text in the language in use, and a table of rows under it: the
    /// label shows which language a picture was drawn in and the table shows the style the mod patches.
    /// </summary>
    private static WidgetTree BuildTheScreen(IFontFace face, TextLibrary texts, string language)
    {
        texts.Choose(language);
        var into = new char[256];
        var filled = texts.Fill(texts.NumberOf(new NamespacedId(PlainLine)), into);
        var tree = new WidgetTree();
        tree.SetLayout(WidgetTree.Root, new WidgetLayout { Padding = new Padding(4, 4, 4, 4), Gap = 4 });
        tree.Add(
            WidgetTree.Root,
            tree.KindFor(WidgetTree.Text),
            new WidgetLayout { Height = LabelHeight },
            new TextWidget(new string(into.AsSpan(0, filled)), face, PixelSize));
        tree.Add(
            WidgetTree.Root,
            tree.KindFor(WidgetTree.Table),
            new WidgetLayout
            {
                Width = ColumnWidths[0] + ColumnWidths[1],
                Height = HeaderHeight + (Rows * RowHeight),
            },
            new TableWidget(
                new WrittenRows(TableRows), ColumnWidths, RowHeight, face, PixelSize, TableHeaders));
        tree.Add(
            WidgetTree.Root,
            tree.KindFor(WidgetTree.LineChart),
            new WidgetLayout { Height = ChartHeight },
            AChart(face));
        tree.LayOut(Width, Height);
        return tree;
    }

    /// <summary>
    /// A chart of one rising series, whose plot, grid and labels the theme sets: the look a pack gives a
    /// chart is what the owner sees change between the two pictures.
    /// </summary>
    private static LineChartWidget AChart(IFontFace face)
    {
        var chart = new LineChartWidget(face, PixelSize) { Style = ChartGeometry };
        var series = new ChartSeries(ChartPoints, Width);
        for (var tick = 0L; tick < ChartPoints; tick++)
        {
            series.Append(tick, tick * tick);
        }

        chart.Add(series, SeriesInk);
        return chart;
    }

    private static int PixelsOfTheColour(byte[] pixels, Rgba colour)
    {
        var found = 0;
        for (var at = 0; at < pixels.Length; at += OffscreenTarget.BytesPerPixel)
        {
            if (pixels[at] == colour.Red
                && pixels[at + 1] == colour.Green
                && pixels[at + 2] == colour.Blue
                && pixels[at + 3] == colour.Alpha)
            {
                found++;
            }
        }

        return found;
    }

    /// <summary>
    /// Writes the picture beside the goal's own files twice and answers the bytes, having checked the two
    /// writes made the same file, so the committed picture is the picture this screen always draws.
    /// </summary>
    private static byte[] SaveThePicture(OffscreenTarget target, string name)
    {
        var folder = Path.Combine(Worktree.Root, "work", Goal, "pictures");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, FormattableString.Invariant($"{name}.png"));
        var first = Written(target, path);
        var again = Written(target, path);
        Assert.That(again, Is.EqualTo(first), FormattableString.Invariant($"{name} written twice"));
        return first;
    }

    private static byte[] Written(OffscreenTarget target, string path)
    {
        using var writes = new PictureWrites();
        writes.Save(target, path);
        writes.WaitForEveryPicture();
        return File.ReadAllBytes(path);
    }

    private static void DrawUntilTheGlyphsAreDrawn(
        Renderer renderer,
        OffscreenTarget target,
        WidgetTree tree,
        UiDrawer drawer,
        TextDrawer text,
        int font,
        byte[] pixels)
    {
        var list = new UiDrawList(
            new DrawQuad[MostQuads],
            new DrawGlyphRun[MostGlyphRuns],
            new LaidOutGlyph[MostGlyphs],
            new DrawPolyline[MostLines],
            new Vector2[MostLinePoints]);
        for (var frame = 0; frame < MostFramesWaitingForTheGlyphs; frame++)
        {
            DrawOneFrame(renderer, target, tree, drawer, text, font, list);
            var report = text.Report;
            if (report.GlyphsDrawn > 0 && report.GlyphsPending == 0 && report.PagesWaitingForTheGpu == 0)
            {
                renderer.WaitForSubmittedFrames();
                target.ReadPixels(pixels);
                return;
            }

            // Rasterizing a glyph and sending a page are heavy one-off work the engine refuses on the thread
            // that opens the frames (design section 4.2), so a test does them where a loading thread would.
            new ThreadOfItsOwn(() => text.SendGlyphsToTheGpu()).Join();
            GlyphUploads.WaitForAChunk(renderer);
        }

        throw new InvalidOperationException(FormattableString.Invariant(
            $"{MostFramesWaitingForTheGlyphs} frames left glyphs waiting for pages the GPU has."));
    }

    private static void DrawOneFrame(
        Renderer renderer,
        OffscreenTarget target,
        WidgetTree tree,
        UiDrawer drawer,
        TextDrawer text,
        int font,
        UiDrawList list)
    {
        text.StartFrame();
        tree.LayOut(Width, Height);
        list.StartFrame(tree.RectangleOf(WidgetTree.Root));
        tree.WriteDrawList(list);
        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(Width, Height));
        drawer.Draw(list, UiScale.One, font);
        renderer.EndFrame();
    }

    // A page texture still carrying rows refuses to be disposed, and only a frame carries them.
    private static void FinishThePageUploads(
        Renderer renderer, OffscreenTarget target, TextDrawer text)
    {
        for (var frame = 0;
            frame < MostFramesWaitingForTheGlyphs && text.Report.PagesWaitingForTheGpu > 0;
            frame++)
        {
            GlyphUploads.WaitForAChunk(renderer);
            renderer.BeginFrame(target, ClearColour, clears: 1);
            renderer.EndFrame();
        }
    }
}

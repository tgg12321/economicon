// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Numerics;
using Economicon.Content;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Render.Tests;
using Economicon.UI.Tests;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.UI.Rendering.Tests;

/// <summary>
/// Drawing a font that came from a pack (work/m4-text/plan.json, T14): the base pack holds a real TrueType
/// file the rasterizer in use reads, the data mod beside it replaces that file with a second real font, and
/// what reaches the pixels is the file the layered lookup chose. The two fonts' advances differ by most of
/// their width, so the pen the layout gave and the quads the drawing put down both say which of the two the
/// font was read from.
/// </summary>
// One App at a time in a process, so this fixture never runs beside another that makes one.
[NonParallelizable]
public class PackFontDrawingTests
{
    /// <summary>The font the base pack holds and the mod replaces: one font ID, two files.</summary>
    private const string RealFont = "testpack.fonts-base:real";

    /// <summary>The only font either library registers, so its number is the first one.</summary>
    private const int Font = 0;

    private const int Size = 16;

    // Room for either font's two letters under the origin and no more: a frame of a target this size on a
    // software GPU stays well inside a fast test's 1 s.
    private const int TargetWidth = 32;
    private const int TargetHeight = 40;

    private const int PageSize = 64;
    private const int Pages = 1;
    private const int Padding = 1;

    private const int PixelBudget = 64 * 1024;

    /// <summary>
    /// One wide letter and one narrow one, so the two boxes differ and neither is the other's, and short
    /// enough that both fonts lay them out on one line of the target.
    /// </summary>
    private const string TwoLetters = "Hi";

    /// <summary>
    /// What "Hi" is wide at <see cref="Size"/> in the font the base pack holds, and in the one the mod
    /// replaces it with: measured from the committed files (work/m4-text/progress.md, T14). The replacement
    /// is almost twice as wide, so a width says which file was read without any tolerance.
    /// </summary>
    private const int TwoLettersInTheBasePacksFont = 10;
    private const int TwoLettersInTheModsFont = 18;

    // Guard against failure to converge: request/rasterize/enqueue, then upload staged chunks, then draw.
    // The per-frame upload limit can split a page; waiting for staging costs time rather than frames.
    private const int MostFramesWaitingForTheGlyphs = 64;

    private App _app;
    private JsonLinesLog _log;
    private Renderer _renderer;
    private OffscreenTarget _target;
    private byte[] _pixels;
    // Which packs the font comes from is the test's own choice, so these wait for it rather than for setup.
    private GlyphAtlas _atlas = null!;
    private GlyphSupply _supply = null!;
    private TextDrawer _drawer = null!;
    private IFontFace _face = null!;

    private static string PacksRoot => Path.Combine(AppContext.BaseDirectory, "testpacks");

    private static ImmutableArray<string> BasePackAlone =>
        [Path.Combine(PacksRoot, "testpack-base-game-fonts")];

    private static ImmutableArray<string> BasePackAndTheMod =>
        [Path.Combine(PacksRoot, "testpack-base-game-fonts"), Path.Combine(PacksRoot, "testpack-mod-fonts")];

    private static RendererSettings Settings =>
        new(
            RendererSettings.DefaultFramesInFlight,
            RendererSettings.DefaultSpritesPerFrame,
            RendererSettings.DefaultUploadBytesPerFrame);

    private static Rgba ClearColour => new(32, 64, 128, 255);

    private static Rgba White => new(255, 255, 255, 255);

    private static Vector2 Origin => new(3, 4);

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

    // A renderer of its own for every test, so each starts with an empty upload queue. The atlas and the
    // drawer wait for the test to say which packs the font comes from.
    [SetUp]
    public void CreateTheRenderer()
    {
        _renderer = new Renderer(_app, Settings, _log);
        _target = _renderer.CreateOffscreenTarget(TargetWidth, TargetHeight);
        _pixels = new byte[TargetWidth * TargetHeight * OffscreenTarget.BytesPerPixel];
    }

    [TearDown]
    public void DisposeTheDrawerTheTargetAndTheRenderer()
    {
        FinishThePageUploads();
        _drawer?.Dispose();
        _drawer = null!;
        _target.Dispose();
        _renderer.Dispose();
    }

    [Test]
    public void Draw_AFontTheBasePackHolds_PutsItsCoverageOnlyInsideTheBoxesItsOwnMetricsMeasured()
    {
        ReadTheFontFrom(BasePackAlone);
        var glyphs = new LaidOutGlyph[2];
        var text = TextLayout.Of(TwoLetters, _face, Size, TargetWidth, glyphs);
        var boxes = BoxesOf(glyphs);

        var report = DrawUntilThePagesHaveTheGlyphs(glyphs);
        var insideTheBoxes = boxes.Sum(PixelsChangedIn);

        Assert.Multiple(() =>
        {
            Assert.That(text.Lines, Is.EqualTo(1));
            Assert.That(text.Width, Is.EqualTo(TwoLettersInTheBasePacksFont));
            Assert.That(report.GlyphsDrawn, Is.EqualTo(glyphs.Length));
            Assert.That(insideTheBoxes, Is.GreaterThan(0), "the pixels the letters drew");

            // The boxes do not overlap, so counting them one by one counts every changed pixel exactly once:
            // as many changed pixels in them as in the whole target means none landed outside a letter's box.
            Assert.That(
                Pixels.CountOtherThan(
                    _pixels, ClearColour.Red, ClearColour.Green, ClearColour.Blue, ClearColour.Alpha),
                Is.EqualTo(insideTheBoxes),
                "the pixels the text changed");
        });
    }

    [Test]
    public void Draw_AFontAModReplaces_LaysOutAndDrawsWithTheModsFileAndNotTheBasePacks()
    {
        ReadTheFontFrom(BasePackAndTheMod);
        var glyphs = new LaidOutGlyph[2];
        var text = TextLayout.Of(TwoLetters, _face, Size, TargetWidth, glyphs);
        var boxes = BoxesOf(glyphs);

        var report = DrawUntilThePagesHaveTheGlyphs(glyphs);
        var insideTheBoxes = boxes.Sum(PixelsChangedIn);

        Assert.Multiple(() =>
        {
            // The layout: the replacement's advances, which are not the base pack's.
            Assert.That(text.Width, Is.EqualTo(TwoLettersInTheModsFont));
            Assert.That(text.Width, Is.Not.EqualTo(TwoLettersInTheBasePacksFont));

            // The drawing: every changed pixel is inside a box the replacement's own metrics measured.
            Assert.That(report.GlyphsDrawn, Is.EqualTo(glyphs.Length));
            Assert.That(insideTheBoxes, Is.GreaterThan(0), "the pixels the letters drew");
            Assert.That(
                Pixels.CountOtherThan(
                    _pixels, ClearColour.Red, ClearColour.Green, ClearColour.Blue, ClearColour.Alpha),
                Is.EqualTo(insideTheBoxes),
                "the pixels the text changed");

            // And some of them are past the column the base pack's font would have ended at, so the quads
            // came from the replacement's metrics and not from a file that merely laid out differently.
            Assert.That(
                Pixels.CountOtherThan(
                    _pixels,
                    TargetWidth,
                    PastWhereTheBasePacksFontEnds,
                    ClearColour.Red,
                    ClearColour.Green,
                    ClearColour.Blue,
                    ClearColour.Alpha),
                Is.GreaterThan(0),
                "the pixels drawn past the base pack's font");
        });
    }

    /// <summary>
    /// Everything right of the last column the base pack's font puts a pixel in: the origin plus what it
    /// lays "Hi" out as. Only the wider replacement reaches it.
    /// </summary>
    private static PixelBlock PastWhereTheBasePacksFontEnds
    {
        get
        {
            var ends = (int)Origin.X + TwoLettersInTheBasePacksFont;
            return new PixelBlock(ends, 0, TargetWidth - ends, TargetHeight);
        }
    }

    /// <summary>
    /// Registers the font from the packs given, reads it off the frame thread as the library asks, and
    /// builds the atlas and the drawer over the face that came back.
    /// </summary>
    private void ReadTheFontFrom(ImmutableArray<string> packFolders)
    {
        using var packs = PackSet.Open(packFolders);
        Assert.That(packs.Ok, Is.True, "the committed font packs load");

        var fonts = new FontLibrary(
            TrueTypeFonts.Read, BoxFonts.LargestFontBytes, _log.CreateLogger("engine:text"));
        var registered = fonts.RegisterFromPacks(packs.Lookup, new NamespacedId(RealFont));
        Assert.That(registered.Error, Is.Null, "the font is read from a pack");

        // On a thread of its own, because the library refuses to read a font on the thread that draws the
        // frames, and this test's own thread becomes that one as soon as it opens a frame.
        new ThreadOfItsOwn(() => fonts.Load()).Join();
        Assert.That(fonts.Registered(registered.Font).State, Is.EqualTo(FontState.Ready));
        Assert.That(fonts.TryFace(registered.Font, out var face), Is.True);
        Assert.That(registered.Font, Is.EqualTo(Font));

        _face = face!;
        _atlas = new GlyphAtlas(PageSize, Pages, Padding);
        _supply = new GlyphSupply(_atlas, fonts, PixelBudget, _log.CreateLogger("engine:text"));
        _drawer = new TextDrawer(_renderer, _supply);
    }

    // Where the layout and the font's own metrics say each glyph's coverage goes, which is where the drawing
    // must put it: the pen and the baseline the layout gave, plus the glyph's bearings, from the origin.
    private PixelBlock[] BoxesOf(LaidOutGlyph[] glyphs)
    {
        var boxes = new PixelBlock[glyphs.Length];
        for (var index = 0; index < glyphs.Length; index++)
        {
            var metrics = _face.MetricsOf(glyphs[index].Glyph, Size);
            boxes[index] = new PixelBlock(
                (int)Origin.X + glyphs[index].X + metrics.Left,
                (int)Origin.Y + glyphs[index].Y + metrics.Top,
                metrics.Width,
                metrics.Height);
        }

        return boxes;
    }

    private int PixelsChangedIn(PixelBlock box) =>
        Pixels.CountOtherThan(
            _pixels, TargetWidth, box, ClearColour.Red, ClearColour.Green, ClearColour.Blue, ClearColour.Alpha);

    private TextFrameReport DrawUntilThePagesHaveTheGlyphs(LaidOutGlyph[] glyphs)
    {
        for (var frame = 0; frame < MostFramesWaitingForTheGlyphs; frame++)
        {
            DrawOneFrame(glyphs);
            var report = _drawer.Report;
            if (report.GlyphsDrawn == glyphs.Length && report.PagesWaitingForTheGpu == 0)
            {
                _target.ReadPixels(_pixels);
                return report;
            }

            // Rasterizing a glyph and sending a page are heavy one-off work the engine refuses on the thread
            // that opens the frames (design section 4.2), so a test does them where a game's loading thread
            // would.
            new ThreadOfItsOwn(() => _drawer.SendGlyphsToTheGpu()).Join();
            GlyphUploads.WaitForAChunk(_renderer);
        }

        Assert.Fail(FormattableString.Invariant(
            $"{MostFramesWaitingForTheGlyphs} frames drew fewer than {glyphs.Length} glyphs from pages the GPU has."));
        return default;
    }

    private void DrawOneFrame(LaidOutGlyph[] glyphs)
    {
        _drawer.StartFrame();
        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(TargetWidth, TargetHeight));
        _drawer.Draw(RenderPass.Ui, glyphs, Font, Size, Origin, White);
        _renderer.EndFrame();
    }

    // A page texture still carrying rows refuses to be disposed, and only a frame carries them.
    private void FinishThePageUploads()
    {
        for (var frame = 0;
            frame < MostFramesWaitingForTheGlyphs && _drawer?.Report.PagesWaitingForTheGpu > 0;
            frame++)
        {
            GlyphUploads.WaitForAChunk(_renderer);
            _renderer.BeginFrame(_target, ClearColour, clears: 1);
            _renderer.EndFrame();
        }
    }
}

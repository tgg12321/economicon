// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using Economicon.Core.Tests;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Render.Tests;
using Economicon.Testing;
using Economicon.UI.Tests;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.UI.Rendering.Tests;

/// <summary>
/// Drawing laid-out text: the atlas's pages reach the GPU as textures the renderer carries, and every glyph
/// is a quad of the page it was rasterized into (work/m4-text/plan.json, T9).
/// </summary>
// One App at a time in a process, so this fixture never runs beside another that makes one.
[NonParallelizable]
public class TextDrawerTests
{
    // Big enough for two lines of the box font at 16 pixels, small enough that a frame on a software GPU
    // stays well inside a fast test's 1 s.
    private const int TargetWidth = 32;
    private const int TargetHeight = 40;

    private const int PageSize = 64;
    private const int Pages = 2;
    private const int Padding = 1;

    private const int Size = 16;
    private const int Font = 0;

    // The committed real font is the second font of the library, so every other test keeps font 0.
    private const int RealFont = 1;

    // Two letters of the real font: one wide and tall, one narrow, so their boxes differ and neither is
    // the other's. Short enough that they fit one line of the target.
    private const string TwoRealLetters = "Hi";

    private const int PixelBudget = 64 * 1024;

    // Enough glyphs that one draw call per glyph would be plain in the frame report, and few enough that a
    // frame of them on a software GPU stays well inside a fast test's 1 s.
    private const int ManyGlyphs = 1_000;

    // Two lines of the box font, broken where the text itself says.
    private const string TwoLines = """
        AB
        C
        """;

    // Guard against failure to converge: request/rasterize/enqueue, then upload staged chunks, then draw.
    // The per-frame upload limit can split a page; waiting for staging costs time rather than frames.
    private const int MostFramesWaitingForTheGlyphs = 64;

    private App _app;
    private JsonLinesLog _log;
    private IFontFace _realFace;
    private BoxFontFace _face;
    private Renderer _renderer;
    private OffscreenTarget _target;
    private byte[] _pixels;
    private GlyphAtlas _atlas;
    private GlyphSupply _supply;
    private TextDrawer _drawer;
    private Texture _block;

    [OneTimeSetUp]
    public void CreateTheApp()
    {
        _app = new App();
        _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);

        // Reading a font file is the same work for every test, and a face holds no state of its own.
        _realFace = TrueTypeFonts.Read(TestFonts.Syncopate());
    }

    [OneTimeTearDown]
    public void DisposeTheLogAndTheApp()
    {
        _log.Dispose();
        _app.Dispose();
    }

    // A renderer, an atlas and a drawer of their own for every test, so each starts with an empty atlas and
    // an empty upload queue.
    [SetUp]
    public void CreateTheRendererAndTheDrawer()
    {
        _face = new BoxFontFace();
        _renderer = new Renderer(_app, Settings, _log);
        _target = _renderer.CreateOffscreenTarget(TargetWidth, TargetHeight);
        _pixels = new byte[TargetWidth * TargetHeight * OffscreenTarget.BytesPerPixel];
        _atlas = new GlyphAtlas(PageSize, Pages, Padding);
        _supply = new GlyphSupply(
            _atlas,
            BoxFonts.Ready(_log.CreateLogger("engine:text"), new FontFiles(), _face, _realFace),
            PixelBudget,
            _log.CreateLogger("engine:text"));
        _drawer = new TextDrawer(_renderer, _supply);

        // One opaque texel, for the sprite the sort-key tests draw under and over the text.
        _block = _renderer.CreateTexture(
            1, 1, new byte[] { SpriteColour.Red, SpriteColour.Green, SpriteColour.Blue, SpriteColour.Alpha });
        Uploads.Finish(_renderer, _target, _block);
    }

    [TearDown]
    public void DisposeTheDrawerTheTargetAndTheRenderer()
    {
        FinishThePageUploads();
        _drawer.Dispose();
        _block.Dispose();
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

    // A tint of its own in every channel, so a pixel in it cannot be mistaken for the coverage, the clear
    // colour or white.
    private static Rgba Tint => new(200, 100, 50, 255);

    // A colour of its own in every channel, so a pixel of the sprite cannot be mistaken for a pixel of a
    // glyph, the tint or the clear colour.
    private static Rgba SpriteColour => new(0, 200, 100, 255);

    private static Material PointSampled => new(TextureFilter.Nearest);

    private static Vector2 Origin => new(3, 4);

    // Where the pen (0), the glyph's left bearing (1) and the origin's x (3) put the box, and where the
    // baseline (12), the glyph's top (-8) and the origin's y (4) put it.
    private static PixelBlock GlyphBox => new(4, 8, 8, 8);

    // 'A' of "AB" on the first line: the same box as above, since the pen starts a line at 0.
    private static PixelBlock FirstBox => GlyphBox;

    // 'B' after 'A''s advance of 10 (its 8 pixels, its bearing and the 1 pixel to its right), no kerning
    // between them, and 10 pixels tall above the first baseline (12) from the origin's y (4).
    private static PixelBlock SecondBox => new(14, 6, 10, 10);

    // 'C' at the pen of the second line, whose baseline is a line height (12 + 4 + 2) below the first.
    private static PixelBlock ThirdBox => new(4, 26, 5, 8);

    [Test]
    public void Draw_AGlyphOnAPageTheGpuHas_PutsItsCoverageWhereTheLayoutPutIt()
    {
        var glyphs = new LaidOutGlyph[1];
        var text = TextLayout.Of("A", _face, Size, TargetWidth, glyphs);

        var report = DrawUntilThePagesHaveTheGlyphs(glyphs.Length, () => DrawOneFrame(glyphs, White));

        Assert.Multiple(() =>
        {
            Assert.That(text.GlyphCount, Is.EqualTo(1));
            Assert.That(report.GlyphsDrawn, Is.EqualTo(1));
            Assert.That(report.GlyphsPending, Is.Zero);

            // The box's top row is fully covered, so a white tint leaves it exactly white.
            Assert.That(
                Pixels.CountOtherThan(
                    _pixels,
                    TargetWidth,
                    new PixelBlock(GlyphBox.Left, GlyphBox.Top, GlyphBox.Width, 1),
                    255,
                    255,
                    255,
                    255),
                Is.Zero,
                "the top row of the box");

            // The box, and nothing outside it, is something other than what the frame cleared to.
            Assert.That(
                Pixels.CountOtherThan(_pixels, ClearColour.Red, ClearColour.Green, ClearColour.Blue, ClearColour.Alpha),
                Is.EqualTo(GlyphBox.Width * GlyphBox.Height),
                "the pixels the glyph changed");
        });
    }

    [Test]
    public void Draw_TextOverTwoLines_PutsEveryBoxWhereTheLayoutPutItInTheTint()
    {
        var glyphs = new LaidOutGlyph[3];
        var text = TextLayout.Of(TwoLines, _face, Size, TargetWidth, glyphs);

        var report = DrawUntilThePagesHaveTheGlyphs(glyphs.Length, () => DrawOneFrame(glyphs, Tint));

        Assert.Multiple(() =>
        {
            Assert.That(text.Lines, Is.EqualTo(2));
            Assert.That(text.GlyphCount, Is.EqualTo(3));
            Assert.That(report.GlyphsDrawn, Is.EqualTo(3));
            Assert.That(report.GlyphsPending, Is.Zero);

            // A fully covered pixel takes the tint itself; a channel may be 1 out, as the GPU rounds in its
            // own fixed-point maths (Economicon.Render.Tests, T3).
            Assert.That(TopRowFurthestFromTheTint(FirstBox), Is.LessThanOrEqualTo(1), "the top row of 'A'");
            Assert.That(TopRowFurthestFromTheTint(SecondBox), Is.LessThanOrEqualTo(1), "the top row of 'B'");
            Assert.That(TopRowFurthestFromTheTint(ThirdBox), Is.LessThanOrEqualTo(1), "the top row of 'C'");

            // Every pixel of every box is drawn over, and no pixel outside them is: the three boxes hold as
            // many changed pixels as the whole target does.
            Assert.That(PixelsChangedIn(FirstBox), Is.EqualTo(Area(FirstBox)), "the pixels 'A' changed");
            Assert.That(PixelsChangedIn(SecondBox), Is.EqualTo(Area(SecondBox)), "the pixels 'B' changed");
            Assert.That(PixelsChangedIn(ThirdBox), Is.EqualTo(Area(ThirdBox)), "the pixels 'C' changed");
            Assert.That(
                Pixels.CountOtherThan(_pixels, ClearColour.Red, ClearColour.Green, ClearColour.Blue, ClearColour.Alpha),
                Is.EqualTo(Area(FirstBox) + Area(SecondBox) + Area(ThirdBox)),
                "the pixels the text changed");
        });
    }

    [Test]
    public void Draw_AGlyphWithNoCoverage_DrawsNothingAndWaitsForNothing()
    {
        // Layout leaves a space out of the glyphs it writes, so only a caller that lays out glyphs itself
        // hands one to the drawer.
        var glyphs = new[] { new LaidOutGlyph(_face.GlyphFor(' '), 0, 12) };

        DrawOneFrame(glyphs, White);
        RasterizeAndSendOnAThreadOfItsOwn();
        DrawOneFrame(glyphs, White);
        var report = _drawer.Report;
        _target.ReadPixels(_pixels);

        Assert.Multiple(() =>
        {
            Assert.That(report.GlyphsDrawn, Is.Zero);
            Assert.That(report.GlyphsPending, Is.Zero, "a glyph on no page is not pending");
            Assert.That(
                Pixels.CountOtherThan(_pixels, ClearColour.Red, ClearColour.Green, ClearColour.Blue, ClearColour.Alpha),
                Is.Zero,
                "the pixels the space changed");
        });
    }

    // A glyph rasterized onto a page the GPU already has is drawn from that page straight away, which is
    // what keeps one new glyph from holding every glyph beside it back. Its own rows reach the GPU after the
    // frame that drew it, so whoever waits for a settled picture has to be able to see that the page is not
    // on the GPU as that glyph left it.
    [Test]
    public void Report_AGlyphRasterizedOntoAPageTheGpuHasAndNotSentYet_CountsThatPageWaiting()
    {
        var first = new LaidOutGlyph[1];
        TextLayout.Of("A", _face, Size, TargetWidth, first);
        DrawUntilThePagesHaveTheGlyphs(first.Length, () => DrawOneFrame(first, White));
        var both = new LaidOutGlyph[2];
        TextLayout.Of("AB", _face, Size, TargetWidth, both);

        // The frame asks for the second glyph, the rasterizing places it on the page the first one settled
        // on, and nobody sends the rows it wrote: the frame after it draws that glyph out of a page whose
        // pixels there are still the nothing the atlas held.
        DrawOneFrame(both, White);
        RasterizeOnAThreadOfItsOwn();
        DrawOneFrame(both, White);
        var report = _drawer.Report;

        Assert.Multiple(() =>
        {
            Assert.That(report.GlyphsDrawn, Is.EqualTo(both.Length));
            Assert.That(report.GlyphsPending, Is.Zero);
            Assert.That(report.PagesWaitingForTheGpu, Is.EqualTo(1));
        });

        // The rows go on their way, so the page lets go of its texture when the fixture ends.
        RasterizeAndSendOnAThreadOfItsOwn();
    }

    [Test]
    public void MeshScene_GlyphsSpritesAndMeshesRespectKeysTiesAndPasses()
    {
        using var mesh = _renderer.CreateMesh(3, 3);
        Vector3[] points = [new(0, 0, 0), new(1024, 0, 0), new(0, 1024, 0)];
        mesh.UpdateAsync(points, new Vector3[3], new Vector2[3], new uint[] { 0, 1, 2 }).GetAwaiter().GetResult();
        Assert.That(_renderer.WaitUntilATextureChunkIsStaged(TimeSpan.FromSeconds(3)), Is.True);
        _renderer.BeginFrame(_target, default, 1);
        _renderer.EndFrame();
        _renderer.WaitForSubmittedFrames();
        var glyphs = new LaidOutGlyph[1];
        TextLayout.Of("A", _face, Size, TargetWidth, glyphs);
        DrawUntilThePagesHaveTheGlyphs(1, () => DrawOneFrame(glyphs, White));
        Check(0, 0, RenderPass.Scene, RenderPass.Scene, Tint);
        Check(1, 0, RenderPass.Scene, RenderPass.Scene, White);
        Check(0, 1, RenderPass.Scene, RenderPass.Scene, SpriteColour);
        Check(0, -1, RenderPass.Scene, RenderPass.Overlays, SpriteColour);
        Check(-2, -1, RenderPass.Ui, RenderPass.Overlays, White);

        void Check(int textKey, int spriteKey, RenderPass text, RenderPass sprite, Rgba expected)
        {
            _drawer.StartFrame();
            _renderer.BeginFrame(_target, ClearColour, 1);
            var camera = OrthographicCamera.OverPixels(TargetWidth, TargetHeight);
            _renderer.UseCamera(RenderPass.Scene, camera);
            _renderer.UseCamera(RenderPass.Overlays, camera);
            _renderer.UseCamera(RenderPass.Ui, camera);
            _renderer.DrawSprite(sprite, _block, PointSampled,
                new Sprite(Vector2.Zero, new Vector2(32), new TexelRect(0, 0, 1, 1), White, spriteKey));
            _drawer.Draw(text, glyphs, Font, Size, Origin, White, textKey);
            _renderer.DrawMesh(mesh, new MeshMaterial(White), Matrix4x4.CreateTranslation(0, 0, .5f), Tint);
            _renderer.EndFrame();
            _target.ReadPixels(_pixels);
            var row = new PixelBlock(GlyphBox.Left, GlyphBox.Top, GlyphBox.Width, 1);
            Assert.That(Pixels.CountOtherThan(_pixels, TargetWidth, row,
                expected.Red, expected.Green, expected.Blue, expected.Alpha), Is.Zero);
        }
    }

    // The glyph's sort key is above the sprite's, so the sprite is drawn first and the glyph's fully
    // covered pixels are white over it, whatever order the two were given in.
    [Test]
    public void Draw_TextOnAHigherSortKeyThanASprite_LeavesTheGlyphOverTheSprite()
    {
        var glyphs = new LaidOutGlyph[1];
        TextLayout.Of("A", _face, Size, TargetWidth, glyphs);

        DrawUntilThePagesHaveTheGlyphs(
            glyphs.Length, () => DrawOneFrameOfTextAndASprite(glyphs, textKey: 1, spriteKey: 0));

        Assert.That(
            Pixels.CountOtherThan(
                _pixels,
                TargetWidth,
                new PixelBlock(GlyphBox.Left, GlyphBox.Top, GlyphBox.Width, 1),
                255,
                255,
                255,
                255),
            Is.Zero,
            "the top row of the box");
    }

    [Test]
    public void Draw_TextOnALowerSortKeyThanASprite_LeavesTheSpriteOverTheGlyph()
    {
        var glyphs = new LaidOutGlyph[1];
        TextLayout.Of("A", _face, Size, TargetWidth, glyphs);

        DrawUntilThePagesHaveTheGlyphs(
            glyphs.Length, () => DrawOneFrameOfTextAndASprite(glyphs, textKey: 0, spriteKey: 1));

        Assert.Multiple(() =>
        {
            // The sprite is opaque and covers the box exactly, so no pixel of the glyph is left.
            Assert.That(
                Pixels.CountOtherThan(
                    _pixels,
                    TargetWidth,
                    GlyphBox,
                    SpriteColour.Red,
                    SpriteColour.Green,
                    SpriteColour.Blue,
                    SpriteColour.Alpha),
                Is.Zero,
                "the box");
            Assert.That(
                Pixels.CountOtherThan(_pixels, ClearColour.Red, ClearColour.Green, ClearColour.Blue, ClearColour.Alpha),
                Is.EqualTo(Area(GlyphBox)),
                "the pixels the sprite and the glyph changed");
        });
    }

    // Every glyph of one page is one quad of one texture with one material, so a thousand of them cost the
    // frame a single draw call.
    [Test]
    public void Draw_ManyGlyphsFromOnePage_IsOneDrawCallInTheFrame()
    {
        var glyphs = OneLetterLaidOutManyTimes(ManyGlyphs);

        var text = DrawUntilThePagesHaveTheGlyphs(glyphs.Length, () => DrawOneFrame(glyphs, White));
        var frame = DrawOneFrame(glyphs, White);

        Assert.Multiple(() =>
        {
            Assert.That(text.GlyphsDrawn, Is.EqualTo(ManyGlyphs));
            Assert.That(frame.SpritesDrawn, Is.EqualTo(ManyGlyphs));
            Assert.That(frame.Batches, Is.EqualTo(1));
            Assert.That(frame.DrawCalls, Is.EqualTo(1));
        });
    }

    // A run whose glyphs change page and back: each glyph is drawn from its own page, in the run's order. A
    // glyph drawn from its neighbour's page would show whatever that page holds in the same place.
    [Test]
    public void Draw_ARunThatCrossesPagesAndBack_DrawsEachGlyphFromItsOwnPage()
    {
        // More letters than one page has room for, so the last of them is on the second.
        var alphabet = new LaidOutGlyph['z' - 'A' + 1];
        for (var letter = 0; letter < alphabet.Length; letter++)
        {
            alphabet[letter] = new LaidOutGlyph(_face.GlyphFor('A' + letter), 0, 12);
        }

        DrawUntilThePagesHaveTheGlyphs(alphabet.Length, () => DrawOneFrame(alphabet, Tint));
        var first = _face.GlyphFor('A');
        var last = _face.GlyphFor('z');
        _supply.TryGet(Font, Size, first, out var onTheFirstPage);
        _supply.TryGet(Font, Size, last, out var onTheSecondPage);

        LaidOutGlyph[] run = [new(first, 0, 12), new(last, 12, 12), new(first, 0, 30)];
        var frame = DrawOneFrame(run, Tint);
        _target.ReadPixels(_pixels);

        Assert.Multiple(() =>
        {
            Assert.That(onTheSecondPage.Page, Is.Not.EqualTo(onTheFirstPage.Page), "the pages of the two letters");
            Assert.That(_drawer.Report.GlyphsDrawn, Is.EqualTo(run.Length));
            Assert.That(frame.Batches, Is.EqualTo(run.Length), "one batch each time the page changes");
            foreach (var box in BoxesOf(run, _face))
            {
                Assert.That(TopRowFurthestFromTheTint(box), Is.LessThanOrEqualTo(1), $"the top row of {box}");
                Assert.That(PixelsChangedIn(box), Is.EqualTo(Area(box)), $"the pixels changed in {box}");
            }
        });
    }

    // Laying a frame's text into sprites runs on the frame thread every frame, so it must take no memory
    // at all.
    [Test]
    public void Draw_FrameAfterFrame_AllocatesNothing()
    {
        // As few frames as the other frame loops in this project, for the same reason: a frame is slow where
        // the GPU is software, and only the very first frame was ever seen to allocate.
        const int WarmUpFrames = 4;
        const int MeasuredFrames = 16;
        var glyphs = new LaidOutGlyph[3];
        TextLayout.Of(TwoLines, _face, Size, TargetWidth, glyphs);
        DrawUntilThePagesHaveTheGlyphs(glyphs.Length, () => DrawOneFrame(glyphs, Tint));

        // A sort key the frame's own number turns around, so no frame draws exactly what the one before did.
        var allocated = Allocation.Measure(
            WarmUpFrames, MeasuredFrames, frame => DrawOneFrame(glyphs, Tint, frame % 2));

        Assert.That(allocated, Is.Zero);
    }

    // The pictures are how an agent sees what the atlas holds, so the drawing must say where they went.
    [Test]
    public void WritePages_AfterGlyphsLanded_WritesEveryPageInUseAndNamesItInTheReport()
    {
        var glyphs = new LaidOutGlyph[3];
        TextLayout.Of(TwoLines, _face, Size, TargetWidth, glyphs);
        DrawUntilThePagesHaveTheGlyphs(glyphs.Length, () => DrawOneFrame(glyphs, Tint));
        using var folder = AtlasPagesFolder.Create();

        var written = WritePagesOnAThreadOfItsOwn(folder.Path);

        var page = PngFile.Read(File.ReadAllBytes(written.Span[0]));
        Assert.Multiple(() =>
        {
            // The three boxes of "AB" and "C" fit one page of 64 by 64, so one page is in use.
            Assert.That(written.Length, Is.EqualTo(1));
            Assert.That(
                written.Span[0],
                Is.EqualTo(Path.Combine(folder.Path, "atlas-page-0.png")),
                "the page's path");
            Assert.That(
                _drawer.Report.AtlasPages.ToArray(), Is.EqualTo(written.ToArray()), "the report's paths");
            Assert.That(page.Width, Is.EqualTo(PageSize));
            Assert.That(page.Height, Is.EqualTo(PageSize));
            Assert.That(page.Pixels, Has.Some.GreaterThan(0), "the page holds the glyphs' coverage");
        });
    }

    [Test]
    public void WritePages_BeforeAGlyphHasLanded_WritesNoPageAndNamesNone()
    {
        using var folder = AtlasPagesFolder.Create();

        var written = WritePagesOnAThreadOfItsOwn(folder.Path);

        Assert.Multiple(() =>
        {
            Assert.That(written.Length, Is.Zero);
            Assert.That(_drawer.Report.AtlasPages.Length, Is.Zero);
            Assert.That(Directory.GetFiles(folder.Path), Is.Empty);
        });
    }

    [Test]
    public void WritePages_ToNoFolder_Throws() =>
        Assert.That(() => _drawer.WritePages(null!), Throws.ArgumentNullException);

    // The box font proves the drawing puts coverage where the layout asked of glyphs that are all solid
    // blocks. A real font says the same of boxes that differ one letter from the next.
    [Test]
    public void Draw_TextFromTheCommittedFont_ChangesPixelsOnlyInsideTheBoxesTheLayoutMeasured()
    {
        var glyphs = new LaidOutGlyph[2];
        var text = TextLayout.Of(TwoRealLetters, _realFace, Size, TargetWidth, glyphs);
        var boxes = BoxesOf(glyphs, _realFace);

        var report = DrawUntilThePagesHaveTheGlyphs(
            glyphs.Length, () => DrawOneFrame(glyphs, White, font: RealFont));
        var insideTheBoxes = boxes.Sum(PixelsChangedIn);

        Assert.Multiple(() =>
        {
            Assert.That(text.Lines, Is.EqualTo(1));
            Assert.That(text.GlyphCount, Is.EqualTo(glyphs.Length));
            Assert.That(report.GlyphsDrawn, Is.EqualTo(glyphs.Length));
            Assert.That(insideTheBoxes, Is.GreaterThan(0), "the pixels the letters drew");

            // The boxes do not overlap, so counting them one by one counts every changed pixel exactly once:
            // as many changed pixels in them as in the whole target means none landed outside a letter's box.
            Assert.That(
                Pixels.CountOtherThan(_pixels, ClearColour.Red, ClearColour.Green, ClearColour.Blue, ClearColour.Alpha),
                Is.EqualTo(insideTheBoxes),
                "the pixels the text changed");
        });
    }

    private static int Area(PixelBlock box) => box.Width * box.Height;

    // Where the layout and the font's own metrics say each glyph's coverage goes, which is where the drawing
    // must put it: the pen and the baseline the layout gave, plus the glyph's bearings, from the origin.
    private static PixelBlock[] BoxesOf(LaidOutGlyph[] glyphs, IFontFace face)
    {
        var boxes = new PixelBlock[glyphs.Length];
        for (var index = 0; index < glyphs.Length; index++)
        {
            var metrics = face.MetricsOf(glyphs[index].Glyph, Size);
            boxes[index] = new PixelBlock(
                (int)Origin.X + glyphs[index].X + metrics.Left,
                (int)Origin.Y + glyphs[index].Y + metrics.Top,
                metrics.Width,
                metrics.Height);
        }

        return boxes;
    }

    // One letter over and over, spread over the target so the glyphs are real quads rather than a stack of
    // one: every one of them is on the page that letter was rasterized into.
    private LaidOutGlyph[] OneLetterLaidOutManyTimes(int count)
    {
        var letter = _face.GlyphFor('A');
        var glyphs = new LaidOutGlyph[count];
        for (var index = 0; index < count; index++)
        {
            glyphs[index] = new LaidOutGlyph(letter, index % 20, 12 + (index % 8));
        }

        return glyphs;
    }

    private int TopRowFurthestFromTheTint(PixelBlock box) =>
        Pixels.FurthestChannelFrom(
            _pixels, TargetWidth, new PixelBlock(box.Left, box.Top, box.Width, 1), Tint);

    private int PixelsChangedIn(PixelBlock box) =>
        Pixels.CountOtherThan(
            _pixels, TargetWidth, box, ClearColour.Red, ClearColour.Green, ClearColour.Blue, ClearColour.Alpha);

    private TextFrameReport DrawUntilThePagesHaveTheGlyphs(int glyphs, Action drawFrame)
    {
        for (var frame = 0; frame < MostFramesWaitingForTheGlyphs; frame++)
        {
            drawFrame();
            var report = _drawer.Report;
            if (report.GlyphsDrawn == glyphs && report.PagesWaitingForTheGpu == 0)
            {
                _target.ReadPixels(_pixels);
                return report;
            }

            RasterizeAndSendOnAThreadOfItsOwn();
            GlyphUploads.WaitForAChunk(_renderer);
        }

        Assert.Fail(FormattableString.Invariant(
            $"{MostFramesWaitingForTheGlyphs} frames drew fewer than {glyphs} glyphs from pages the GPU has."));
        return default;
    }

    private FrameReport DrawOneFrame(LaidOutGlyph[] glyphs, Rgba tint, int sortKey = 0, int font = Font)
    {
        _drawer.StartFrame();
        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(TargetWidth, TargetHeight));
        _drawer.Draw(RenderPass.Ui, glyphs, font, Size, Origin, tint, sortKey);
        return _renderer.EndFrame();
    }

    // The same frame with the one-texel sprite over the first glyph's box, so the pixels of that box say
    // which of the two the renderer drew last.
    private void DrawOneFrameOfTextAndASprite(LaidOutGlyph[] glyphs, int textKey, int spriteKey)
    {
        _drawer.StartFrame();
        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(TargetWidth, TargetHeight));
        _renderer.DrawSprite(
            RenderPass.Ui,
            _block,
            PointSampled,
            new Sprite(
                new Vector2(GlyphBox.Left, GlyphBox.Top),
                new Vector2(GlyphBox.Width, GlyphBox.Height),
                new TexelRect(0, 0, 1, 1),
                White,
                spriteKey));
        _drawer.Draw(RenderPass.Ui, glyphs, Font, Size, Origin, White, textKey);
        _renderer.EndFrame();
    }

    // Reading a whole page and compressing it is far too much work for a frame (design section 4.2), so a
    // test writes the pictures where a game's loading thread would.
    private ReadOnlyMemory<string> WritePagesOnAThreadOfItsOwn(string folder)
    {
        var written = ReadOnlyMemory<string>.Empty;
        var work = new ThreadOfItsOwn(() => written = _drawer.WritePages(folder));
        work.Join();
        return written;
    }

    // Rasterizing without sending, which is how a test holds a page's new rows back: a frame that draws a
    // glyph whose rows nobody has taken yet sees the page as the GPU has it and not as the atlas holds it.
    private void RasterizeOnAThreadOfItsOwn()
    {
        var work = new ThreadOfItsOwn(() => _supply.Rasterize());
        work.Join();
    }

    // Rasterizing a glyph and sending a page are heavy one-off work the engine refuses on the thread that
    // opens the frames (design section 4.2), so a test does them where a game's loading thread would.
    private void RasterizeAndSendOnAThreadOfItsOwn()
    {
        var work = new ThreadOfItsOwn(() => _drawer.SendGlyphsToTheGpu());
        work.Join();
    }

    // A page texture still carrying rows refuses to be disposed, and only a frame carries them.
    private void FinishThePageUploads()
    {
        for (var frame = 0;
            frame < MostFramesWaitingForTheGlyphs && _drawer.Report.PagesWaitingForTheGpu > 0;
            frame++)
        {
            GlyphUploads.WaitForAChunk(_renderer);
            _renderer.BeginFrame(_target, ClearColour, clears: 1);
            _renderer.EndFrame();
        }
    }
}

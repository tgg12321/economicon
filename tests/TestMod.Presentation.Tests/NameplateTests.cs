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
/// The stand-in presentation mod drawing text for real (goal.md *Moddability*, work/m4-text/plan.json T9):
/// it registers a font under its own ID, lays the text out and draws it through the engine's public API
/// alone, and the pixels it drew are read back here, so text a mod cannot register, lay out or draw fails.
/// </summary>
// One App at a time in a process, so this fixture never runs beside another.
[NonParallelizable]
public class NameplateTests
{
    // The glyphs reach the GPU a page at a time, a bounded share of the upload a frame, so the first frames
    // have nothing to draw from. The cap turns an upload that never finishes into a failed test rather than
    // a test that hangs.
    private const int MostUploadFrames = 200;

    // The name painted on the plate: letters the committed font has, few enough to fit one line between the
    // plate's margins, so the layout breaks no line and leaves no glyph out.
    private const string Name = "Widgets";

    private App _app;
    private JsonLinesLog _log;
    private Nameplate _plate;
    private byte[] _pixels;

    [OneTimeSetUp]
    public void HangThePlateAndCarryItsGlyphsToTheGpu()
    {
        _app = new App();
        _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        _plate = new Nameplate(_app, _log, TestFonts.Syncopate());
        _pixels = new byte[Nameplate.Width * Nameplate.Height * OffscreenTarget.BytesPerPixel];

        // Reading the font file and rasterizing its glyphs are the mod's loading work, which the engine
        // refuses on the thread that opens the frames (design section 4.2), so a thread of its own does them
        // here as a game's loading thread would.
        new ThreadOfItsOwn(() => _plate.ReadItsFont()).Join();

        var frames = 0;
        while (!EveryGlyphIsDrawnFromAPageTheGpuHas() && ++frames < MostUploadFrames)
        {
            new ThreadOfItsOwn(() => _plate.RasterizeAndCarryGlyphs()).Join();
        }

        Assert.That(frames, Is.LessThan(MostUploadFrames), "The plate's glyphs never reached the GPU.");
    }

    [OneTimeTearDown]
    public void TakeThePlateDownAndDisposeTheLogAndTheApp()
    {
        _plate.Dispose();
        _log.Dispose();
        _app.Dispose();
    }

    // A colour of its own in every channel, so a pixel of a letter cannot be mistaken for the plate's own
    // background or for white.
    private static Rgba Ink => new(200, 100, 50, 255);

    [Test]
    public void ReadItsFont_OfTheModsOwnFile_LeavesTheFontReadyUnderTheModsOwnId()
    {
        var font = _plate.Font;

        Assert.Multiple(() =>
        {
            Assert.That(font.Id, Is.EqualTo(Nameplate.FontId));
            Assert.That(font.State, Is.EqualTo(FontState.Ready));
        });
    }

    [Test]
    public void Paint_AName_DrawsEveryGlyphTheLayoutMeasuredAndWaitsForNone()
    {
        _plate.Paint(Name, Ink, _pixels);

        Assert.Multiple(() =>
        {
            Assert.That(_plate.LaidOut.GlyphCount, Is.EqualTo(Name.Length));
            Assert.That(_plate.LaidOut.MissingGlyphCount, Is.Zero);
            Assert.That(_plate.Text.GlyphsDrawn, Is.EqualTo(_plate.LaidOut.GlyphCount));
            Assert.That(_plate.Text.GlyphsPending, Is.Zero);
        });
    }

    [Test]
    public void Paint_AName_ChangesPixelsOnlyInsideTheTextTheLayoutMeasured()
    {
        _plate.Paint(Name, Ink, _pixels);

        var text = new PixelBlock(Nameplate.Margin, Nameplate.Margin, _plate.LaidOut.Width, _plate.LaidOut.Height);
        var insideTheText = PixelsChangedIn(text);

        Assert.Multiple(() =>
        {
            Assert.That(insideTheText, Is.GreaterThan(0), "the pixels the name drew");

            // As many changed pixels inside the text's own box as in the whole plate: the mod drew its name
            // where it measured it and nowhere else.
            Assert.That(
                Pixels.CountOtherThan(
                    _pixels,
                    Nameplate.Background.Red,
                    Nameplate.Background.Green,
                    Nameplate.Background.Blue,
                    Nameplate.Background.Alpha),
                Is.EqualTo(insideTheText),
                "the pixels the plate changed");
        });
    }

    private bool EveryGlyphIsDrawnFromAPageTheGpuHas()
    {
        _plate.Paint(Name, Ink, _pixels);
        var text = _plate.Text;
        return text.GlyphsDrawn == _plate.LaidOut.GlyphCount && text.PagesWaitingForTheGpu == 0;
    }

    private int PixelsChangedIn(PixelBlock box) =>
        Pixels.CountOtherThan(
            _pixels,
            Nameplate.Width,
            box,
            Nameplate.Background.Red,
            Nameplate.Background.Green,
            Nameplate.Background.Blue,
            Nameplate.Background.Alpha);
}

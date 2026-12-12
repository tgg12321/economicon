// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace TestMod.Presentation.Tests;

/// <summary>
/// The stand-in presentation mod drawing for real (goal.md *Moddability*): it reaches the renderer through
/// the engine's public API alone, and the pixels it drew are read back here, so a mod that cannot make a
/// texture, give a pass a camera or draw a sprite fails.
/// </summary>
// One App at a time in a process, so this fixture never runs beside another.
[NonParallelizable]
public class WidgetSignTests
{
    // The grades the sign is painted in, which are the columns of the mod's own two-pixel texture.
    private const int Blue = 0;
    private const int Amber = 1;

    // The sign's pixels reach the GPU on the renderer's own upload thread, a bounded share a frame, so the
    // first frames have nothing to draw from. The cap turns an upload that never finishes into a failed test
    // rather than a test that hangs.
    private const int MostUploadFrames = 200;

    private App _app;
    private JsonLinesLog _log;
    private WidgetSign _sign;
    private byte[] _pixels;

    [OneTimeSetUp]
    public void CreateTheSignAndCarryItsPixelsToTheGpu()
    {
        _app = new App();
        _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        _sign = new WidgetSign(_app, _log);
        _pixels = new byte[WidgetSign.Width * WidgetSign.Height * OffscreenTarget.BytesPerPixel];

        var frames = 0;
        while (_sign.Paint(Blue, _pixels).SpritesDrawn == 0 && ++frames < MostUploadFrames)
        {
        }

        Assert.That(frames, Is.LessThan(MostUploadFrames), "The sign's pixels never reached the GPU.");
    }

    [OneTimeTearDown]
    public void DisposeTheSignTheLogAndTheApp()
    {
        _sign.Dispose();
        _log.Dispose();
        _app.Dispose();
    }

    [TestCase(Blue)]
    [TestCase(Amber)]
    public void Paint_OfAGrade_PutsThatGradesOwnPixelOverTheSignsSquare(int grade)
    {
        _sign.Paint(grade, _pixels);

        Assert.That(
            ColoursOf(left: 0, WidgetSign.Height, WidgetSign.Height),
            Is.All.EqualTo(ColourOfGrade(grade)));
    }

    [Test]
    public void Paint_BesideTheSignsSquare_LeavesTheBackgroundTheSignWasClearedTo()
    {
        _sign.Paint(Blue, _pixels);

        Assert.That(
            ColoursOf(WidgetSign.Height, WidgetSign.Width - WidgetSign.Height, WidgetSign.Height),
            Is.All.EqualTo(WidgetSign.Background));
    }

    // A mod sees what it drew the way the engine's own code does (goal.md *Visibility*).
    [Test]
    public void Paint_OnceTheSignsPixelsAreOnTheGpu_ReportsOneSpriteDrawnOnTheSignsOwnPixelSize()
    {
        var report = _sign.Paint(Amber, _pixels);

        Assert.Multiple(() =>
        {
            Assert.That(report.SpritesDrawn, Is.EqualTo(1));
            Assert.That(report.SpritesSkipped, Is.Zero);
            Assert.That(report.TargetWidth, Is.EqualTo(WidgetSign.Width));
            Assert.That(report.TargetHeight, Is.EqualTo(WidgetSign.Height));
        });
    }

    private static Rgba ColourOfGrade(int grade)
    {
        var pixels = WidgetSign.GradePixels;
        var at = grade * OffscreenTarget.BytesPerPixel;
        return new Rgba(pixels[at], pixels[at + 1], pixels[at + 2], pixels[at + 3]);
    }

    // The colours of one block of the sign, which starts at the sign's top because the sign is one row of
    // squares.
    private IEnumerable<Rgba> ColoursOf(int left, int width, int height) =>
        from row in Enumerable.Range(0, height)
        from column in Enumerable.Range(left, width)
        let at = ((row * WidgetSign.Width) + column) * OffscreenTarget.BytesPerPixel
        select new Rgba(_pixels[at], _pixels[at + 1], _pixels[at + 2], _pixels[at + 3]);
}

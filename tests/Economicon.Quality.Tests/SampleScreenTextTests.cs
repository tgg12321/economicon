// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Economicon.Core;
using Economicon.Render;
using Economicon.Sim;
using Economicon.UI;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using NUnit.Framework.Constraints;
using SampleScreen.Presentation;
using SampleScreen.Run;
using SampleScreenPack;

namespace Economicon.Quality.Tests;

/// <summary>
/// The sample screen's words reach its picture: the program is started as a player's own machine would start
/// it, and the picture it wrote is read for the ink of the screen's own text inside the boxes three of its
/// widgets were laid out in (work/m5-sample-screen/goal.md, T11). A run that rasterized no glyph, or
/// rasterized them and never carried their atlas page to the GPU, draws every box of this screen and none of
/// its labels, which is what these find.
/// </summary>
/// <remarks>
/// Slow, not fast: the run loads packs, makes a device and draws until its text has settled
/// (.claude/rules/tests.md). The screen is drawn at the size its layout file is written in, because its
/// widgets carry that size and a smaller target covers most of them.
/// </remarks>
[Category("Slow")]
public class SampleScreenTextTests
{
    // The size the layout file is written in, which is the size the run draws at when its line names none.
    private const int Width = 1920;
    private const int Height = 1080;

    /// <summary>A tick the screen reaches in a moment, so the table and the chart have something to say.</summary>
    private const int RunTick = 2;

    private const string Heading = "samplescreen:heading";
    private const string Button = "samplescreen:step";
    private const string Table = "samplescreen:entries";

    /// <summary>A device, a pack and a few seconds of frames; half a minute means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromSeconds(60));

    private static readonly string Sample = Path.Combine(AppContext.BaseDirectory, "SampleScreen.Run.dll");

    /// <summary>
    /// What the run says its text drawing did, which is what a reference comparison on another machine is
    /// read beside: a picture whose words are missing is a picture of a run whose glyphs never arrived.
    /// </summary>
    [Test]
    public async Task SampleScreenProgram_AskedForAPicture_ReportsEveryGlyphItAskedForDrawnAndNoPageWaiting()
    {
        using var folder = ScratchFolder.Create();
        var picture = folder.PathOf("screen.png");

        var run = await CaptureAsync(picture);

        Assert.That(run.ExitCode, Is.Zero, run.Output);
        using var report = JsonDocument.Parse(run.StandardOutput);
        var text = report.RootElement.GetProperty("text");
        Assert.Multiple(() =>
        {
            Assert.That(
                text.GetProperty("glyphsDrawn").GetInt32(),
                Is.GreaterThan(0),
                "the frame the picture came from handed the renderer no glyph at all");
            Assert.That(
                text.GetProperty("glyphsPending").GetInt32(),
                Is.Zero,
                "the frame the picture came from was still waiting for glyphs it asked to draw");
            Assert.That(
                text.GetProperty("pagesWaitingForTheGpu").GetInt32(),
                Is.Zero,
                "a page of the atlas had not reached the GPU when the picture was taken");
            Assert.That(
                text.GetProperty("atlas").GetProperty("glyphsCached").GetInt32(),
                Is.GreaterThan(0),
                "the atlas behind the text holds no glyph, so nothing was ever rasterized");
        });
    }

    /// <summary>
    /// And the picture itself holds them: inside the heading's box, inside a button's box and inside the
    /// rows of the ten-thousand-row table there are pixels of the ink the screen's text is drawn in. The
    /// boxes come from the same packs the run drew from, laid out at the same size, so a layout that moves
    /// moves these with it.
    /// </summary>
    [Test]
    public async Task SampleScreenPicture_OfTheScreenAsItIsCaptured_HoldsTheInkOfItsHeadingButtonAndRows()
    {
        using var folder = ScratchFolder.Create();
        var picture = folder.PathOf("screen.png");

        var run = await CaptureAsync(picture);

        Assert.That(run.ExitCode, Is.Zero, run.Output);
        var drawn = new PngDecoder().Read(File.ReadAllBytes(picture), picture);
        var boxes = TheBoxesTheScreenIsLaidOutIn();
        Assert.Multiple(() =>
        {
            Assert.That(InkIn(drawn, boxes.Heading), IsSomeInk, "the heading's own box holds no text");
            Assert.That(InkIn(drawn, boxes.Button), IsSomeInk, "the button's own box holds no text");
            Assert.That(InkIn(drawn, boxes.TableRows), IsSomeInk, "the table's rows hold no text");
        });
    }

    private static Constraint IsSomeInk => Is.GreaterThan(0);

    // One run of the program, written to a picture, as a player's own machine would run it: the program from
    // beside these tests, at the size its layout file is written in.
    private static Task<CommandResult> CaptureAsync(string picture) =>
        Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "dotnet",
            [
                Sample,
                "--capture",
                picture,
                "--tick",
                RunTick.ToString(CultureInfo.InvariantCulture),
                "--size",
                FormattableString.Invariant($"{Width}x{Height}"),
            ]);

    // How many pixels of the screen's own ink stand in this part of the picture. The engine draws text in a
    // neutral grey over neutral grey faces, and a glyph's pixel is that ink blended into the face under it by
    // how much of the pixel the glyph covers, so a pixel is the text's where its three channels are equal and
    // it has come most of the way to the ink. Every face this screen draws is far darker than that; the
    // colours in it that are not grey at all are the chart's two series, which no box here holds.
    private static int InkIn(PngImage picture, LaidOutRect box)
    {
        var pixels = picture.Pixels.Span;
        var found = 0;
        for (var y = box.Y; y < box.Y + box.Height; y++)
        {
            for (var x = box.X; x < box.X + box.Width; x++)
            {
                var at = ((y * picture.Width) + x) * OffscreenTarget.BytesPerPixel;
                var grey = pixels[at];
                if (grey == pixels[at + 1]
                    && grey == pixels[at + 2]
                    && pixels[at + 3] == byte.MaxValue
                    && grey >= MostOfTheWayToTheInk
                    && grey <= NeutralLook.Text.Red)
                {
                    found++;
                }
            }
        }

        return found;
    }

    // How bright a grey has to be to be a glyph's rather than a face's: three quarters of the way from
    // nothing to the ink. The brightest face the engine draws on this screen is a hovered button's at 78,
    // which is nowhere near it, and a glyph's own stems reach the ink itself.
    private static int MostOfTheWayToTheInk => NeutralLook.Text.Red * 3 / 4;

    // Where the screen puts the three widgets whose text the picture has to hold, read off the same packs the
    // run drew from and laid out at the same size rather than written down here, so a layout that moves moves
    // these with it. The table's own header is one row at the top of its box, so the lower half of that box is
    // its rows and nothing else.
    private static (LaidOutRect Heading, LaidOutRect Button, LaidOutRect TableRows)
        TheBoxesTheScreenIsLaidOutIn()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var packs = SampleScreenRun.OpenPacks(modded: false, SampleScreenRun.BesideTheProgram);
        var (screens, themes, _) = SampleScreenRun.TheScreensOf(packs);
        var fonts = new FontLibrary(
            TrueTypeFonts.Read, SampleScreenRun.LargestFontBytes, log.CreateLogger("engine:text"));
        var font = SampleScreenRun.TheFontOf(packs, fonts);
        var view = new ScreenView(
            screens,
            new NamespacedId(SampleScreenArguments.DefaultScreen),
            SampleScreenRun.TheFaceOf(fonts, font),
            SampleScreenRun.PixelSize,
            SampleScreenModule.DefaultLines,
            SampleScreenModule.DefaultEntries,
            PublicationHandover<PublishedLine>.MinimumBufferCount,
            themes.Resolve(SampleScreenRun.ScreenTheme),
            () => Assert.Fail("The screen ordered a step from a test that wired none."));
        view.Draw(Width, Height, UiScale.One, ADrawList());
        var table = BoxOf(view, Table);
        return (BoxOf(view, Heading),
            BoxOf(view, Button),
            new LaidOutRect(
                table.X, table.Y + (table.Height / 2), table.Width, table.Height - (table.Height / 2)));
    }

    private static LaidOutRect BoxOf(ScreenView view, string id) =>
        view.Tree.PixelRectangleOf(view.Tree.WidgetOf(id));

    // Room for everything a frame of this screen writes, sized as generously as a test laying it out once
    // needs: nothing here is measured, only the boxes the layout put the widgets in.
    private static UiDrawList ADrawList() =>
        new(new DrawQuad[8192],
            new DrawGlyphRun[8192],
            new LaidOutGlyph[8192 * TableWidget.CharactersPerCell],
            new DrawPolyline[4],
            new Vector2[4 * Width]);
}

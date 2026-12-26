// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Core;
using Economicon.Render;
using NUnit.Framework;
using SampleScene.Presentation;

namespace Economicon.Quality.Tests;

/// <summary>
/// What the sample game needs at runtime travels with the program that runs it. The pack is referenced, not
/// copied by hand, so these tests are what says the reference carries the pictures, the font and the notices
/// that have to stay with it, and that a player who starts the program from anywhere still gets them.
/// </summary>
public class SampleSceneContentTests
{
    // The sample pack as it is beside a built program: this test project references the program, so the pack
    // reached this folder the same way it reaches the program's own.
    private static string PackBesideTheProgram =>
        Path.Combine(AppContext.BaseDirectory, "samples", "SampleBasePack", "pack");

    private const string BaseVariant = "base";
    private const string ModdedVariant = "modded";

    // The packs the sample game itself is made of, in load order: the engine's own audio pack holding the
    // volume buses, the pack holding the scene's sounds, the sample's own and the one holding its look. The
    // data packs the modded run adds are modders' packs as far as the engine and its tests are concerned, so
    // nothing here names them: the modded run is known by the further packs it loads after these, which is
    // what "loads last" means.
    private static readonly string[] TheScenesOwnPacks =
        ["economicon.audio", "sample.sound", "sample", "sample.scene"];

    // The engine's own pack every variant loads after everything else: the note box a moment report is written
    // in and the binding its key is asked for on. It comes after the scene's own packs and after the data packs
    // a modded run puts over them, so what it says about its own screen and key is the last word on them.
    private static readonly string[] ThePacksTheEngineAddsLast = ["economicon.moments"];

    // The engine's own packs the development tools bring with them, which a capture loads none of: they are
    // composed only in mod-development mode and this helper's line does not ask for it, so a capture of
    // either variant is the game exactly as it ships (work/m5-mod-dev-mode/plan.json, T1). A run in the mode
    // loads them last, which ToolsOverTheSampleTests is what shows.
    private static readonly string[] TheToolsOwnPacks = ["economicon.devtools", "economicon.ui"];

    // The tint a figure the simulation has not recoloured carries, which the press moves one step on.
    private const long Untinted = 0;

    // A capture asked for in sizes and a tick none of the program's defaults would give, so a report that
    // agrees with them is a report of what this command line asked for.
    private const int CaptureSeed = 3;
    private const int CaptureTick = 2;
    private const int CaptureWidth = 320;
    private const int CaptureHeight = 192;

    // A line of text is the font's ascent, descent and line gap together, and no font puts those at more
    // than twice the size it is asked for, so this many rows of the picture's own height hold the tick.
    private const int RowsATickLineCanReach = 2;

    // A captured picture is red, green, blue and the transparency the frame left behind.
    private const int BytesAPixel = 4;

    // The press marker's colour as a captured picture holds it, byte for byte.
    private static readonly byte[] TheMarkersOwnPixel =
    [
        SceneView.PressMarkerColour.Red,
        SceneView.PressMarkerColour.Green,
        SceneView.PressMarkerColour.Blue,
        SceneView.PressMarkerColour.Alpha,
    ];

    /// <summary>A run draws a handful of frames in about a second; half a minute means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromSeconds(30));

    [TestCase("pack.json", TestName = "SamplePackBesideTheProgram_HoldsItsManifest")]
    [TestCase("art/sample/figure.png", TestName = "SamplePackBesideTheProgram_HoldsTheFigurePicture")]
    [TestCase("fonts/sample/syncopate.ttf", TestName = "SamplePackBesideTheProgram_HoldsItsFont")]
    [TestCase("fonts/sample/syncopate-LICENSE.txt", TestName = "SamplePackBesideTheProgram_HoldsTheFontLicence")]
    [TestCase("fonts/sample/syncopate-README.md", TestName = "SamplePackBesideTheProgram_HoldsTheFontNotice")]
    public void SamplePackBesideTheProgram_HoldsTheFileThePackNames(string file)
    {
        var path = Path.Combine(PackBesideTheProgram, file.Replace('/', Path.DirectorySeparatorChar));

        Assert.That(File.Exists(path), Is.True, $"{file} did not ship beside the program");
        Assert.That(new FileInfo(path).Length, Is.GreaterThan(0), $"{file} shipped empty");
    }

    [TestCase(
        SampleSceneContentTests.BaseVariant,
        0,
        TestName = "SampleSceneProgram_StartedOutsideTheCheckout_FindsItsContentAndCapturesTheBaseScene")]
    [TestCase(
        SampleSceneContentTests.ModdedVariant,
        3,
        TestName = "SampleSceneProgram_StartedOutsideTheCheckout_FindsItsContentAndCapturesTheModdedScene")]
    [Category("Slow")]
    public async Task SampleSceneProgram_StartedOutsideTheCheckout_FindsItsContentAndCapturesTheScene(
        string variant, int packsOverTheScenesOwn)
    {
        var elsewhere = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "economicon-sample-scene-tests", Guid.NewGuid().ToString("N"))).FullName;
        var picture = Path.Combine(elsewhere, "scene.png");
        try
        {
            var run = await CaptureTheScene(elsewhere, picture, variant);

            Assert.That(run.StandardError, Is.Empty);
            Assert.That(run.ExitCode, Is.Zero, run.Output);
            using var report = JsonDocument.Parse(run.StandardOutput);
            var scene = report.RootElement;
            var drawn = new PngDecoder().Read(File.ReadAllBytes(picture), picture);
            using var beside = JsonDocument.Parse(File.ReadAllText(Path.ChangeExtension(picture, ".json")));
            var kept = beside.RootElement;
            var packs = scene.GetProperty("packs").EnumerateArray().Select(pack => pack.GetString()).ToArray();
            Assert.Multiple(() =>
            {
                Assert.That(
                    scene.GetProperty("contentRoot").GetString(),
                    Is.EqualTo(PackBesideTheProgram),
                    "the program looked for its content somewhere other than beside itself");
                Assert.That(
                    packs.Take(TheScenesOwnPacks.Length),
                    Is.EqualTo(TheScenesOwnPacks),
                    "the program loaded something other than the sample's own packs first");
                Assert.That(
                    packs,
                    Has.Length.EqualTo(
                        TheScenesOwnPacks.Length + packsOverTheScenesOwn + ThePacksTheEngineAddsLast.Length),
                    "this variant loaded a different number of packs than it is made of");
                Assert.That(
                    packs.TakeLast(ThePacksTheEngineAddsLast.Length),
                    Is.EqualTo(ThePacksTheEngineAddsLast),
                    "the program did not load the engine's own pack last");
                Assert.That(
                    packs,
                    Has.None.AnyOf(TheToolsOwnPacks),
                    "a capture that did not ask for mod-development mode loaded a pack of the tools");
                Assert.That(scene.GetProperty("variant").GetString(), Is.EqualTo(variant));
                Assert.That(scene.GetProperty("seed").GetInt32(), Is.EqualTo(CaptureSeed));
                Assert.That(scene.GetProperty("width").GetInt32(), Is.EqualTo(CaptureWidth));
                Assert.That(scene.GetProperty("height").GetInt32(), Is.EqualTo(CaptureHeight));
                // The figures are the scene's own sprites, counted apart from the glyphs and markers the
                // interface pass draws.
                Assert.That(
                    scene.GetProperty("figuresDrawn").GetInt32(),
                    Is.EqualTo(SampleBasePack.SampleSceneModule.DefaultFigures));
                Assert.That(scene.GetProperty("spritesSkipped").GetInt32(), Is.Zero);
                Assert.That(scene.GetProperty("glyphsDrawn").GetInt32(), Is.GreaterThan(0));
                Assert.That(scene.GetProperty("glyphsPending").GetInt32(), Is.Zero);
                Assert.That(
                    scene.GetProperty("requestedTick").GetInt64(),
                    Is.EqualTo(CaptureTick),
                    "the report named a different tick than the command line asked for");
                Assert.That(
                    scene.GetProperty("publicationTick").GetInt64(),
                    Is.EqualTo(CaptureTick),
                    "the picture showed another tick than the one it was asked for");
                Assert.That(
                    scene.GetProperty("gpuBackend").GetString(),
                    Is.Not.Empty,
                    "the report does not say which backend drew the picture");
                Assert.That(drawn.Width, Is.EqualTo(CaptureWidth));
                Assert.That(drawn.Height, Is.EqualTo(CaptureHeight));
                Assert.That(
                    SomethingWasDrawn(drawn),
                    Is.True,
                    "every pixel of the picture is the same colour: nothing was drawn into it");

                // The report kept beside the picture is what a reviewer who only has the two files reads, so
                // it has to name the picture it belongs to and agree with the capture that was asked for.
                Assert.That(kept.GetProperty("capture").GetString(), Is.EqualTo(picture));
                Assert.That(kept.GetProperty("variant").GetString(), Is.EqualTo(variant));
                Assert.That(kept.GetProperty("width").GetInt32(), Is.EqualTo(drawn.Width));
                Assert.That(kept.GetProperty("height").GetInt32(), Is.EqualTo(drawn.Height));
                Assert.That(kept.GetProperty("publicationTick").GetInt64(), Is.EqualTo(CaptureTick));
            });
        }
        finally
        {
            FolderRemoval.Delete(elsewhere);
        }
    }

    /// <summary>
    /// The whole way from a key to the pixels that answer it, through the program a player runs: the press
    /// goes in on the frame the picture is captured from, the scene marks it, and the report beside the
    /// picture says that frame pumped the press, answered it, and how long the GPU took to finish it. The
    /// same capture without the press leaves that pixel the background, so the marker is the press's.
    /// Each variant is pressed the key its own packs bind, which is a different key where a pack rebinds it,
    /// and the program is given the same command line either way.
    /// </summary>
    [TestCase(
        SampleSceneContentTests.BaseVariant,
        TestName = "SampleSceneProgram_AskedToPressTheKeyTheBasePacksBind_AnswersItInTheCapturedPicture")]
    [TestCase(
        SampleSceneContentTests.ModdedVariant,
        TestName = "SampleSceneProgram_AskedToPressTheKeyTheModdedPacksBind_AnswersItInTheCapturedPicture")]
    [Category("Slow")]
    public async Task SampleSceneProgram_AskedToPressTheBoundKey_AnswersItInTheCapturedPicture(string variant)
    {
        var elsewhere = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "economicon-sample-scene-tests", Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            var pressed = Path.Combine(elsewhere, "pressed.png");
            var untouched = Path.Combine(elsewhere, "untouched.png");
            var run = await CaptureTheScene(elsewhere, pressed, variant, press: true);

            Assert.That(run.StandardError, Is.Empty);
            Assert.That(run.ExitCode, Is.Zero, run.Output);
            using var report = JsonDocument.Parse(run.StandardOutput);
            var host = report.RootElement.GetProperty("host");
            var frame = host.GetProperty("hostFrame").GetInt64();

            // The tick the press's own command ran in, which the capture nobody pressed a key in is then
            // asked for too: the figures walk every tick, so two pictures of the same tick differ by what
            // the press did and nothing else.
            var recoloured = report.RootElement.GetProperty("publicationTick").GetInt64();
            var quiet = await CaptureTheScene(elsewhere, untouched, variant, tick: recoloured);
            Assert.That(quiet.ExitCode, Is.Zero, quiet.Output);
            using var without = JsonDocument.Parse(quiet.StandardOutput);
            var marker = new PngDecoder().Read(File.ReadAllBytes(pressed), pressed);
            var nothing = new PngDecoder().Read(File.ReadAllBytes(untouched), untouched);
            var at = (X: CaptureWidth - (SceneView.MarkerPixels / 2), Y: SceneView.MarkerPixels / 2);
            Assert.Multiple(() =>
            {
                Assert.That(
                    host.GetProperty("pumpedFrame").GetInt64(),
                    Is.EqualTo(frame),
                    "the captured frame did not pump the press");
                Assert.That(
                    host.GetProperty("responseFrame").GetInt64(),
                    Is.EqualTo(frame),
                    "the captured frame did not answer the press");
                Assert.That(
                    host.GetProperty("responseLatencyMilliseconds").GetDouble(),
                    Is.GreaterThan(0),
                    "the report does not say how long the answer took");
                Assert.That(
                    host.GetProperty("refusedOrders").GetInt32(),
                    Is.Zero,
                    "the command the press sent was refused");
                Assert.That(
                    PixelAt(marker, at.X, at.Y),
                    Is.EqualTo(TheMarkersOwnPixel),
                    "the captured picture carries no marker where the press puts one");
                Assert.That(
                    PixelAt(nothing, at.X, at.Y),
                    Is.Not.EqualTo(TheMarkersOwnPixel),
                    "a capture nobody pressed a key in carries the marker anyway");
                Assert.That(
                    recoloured,
                    Is.GreaterThan(CaptureTick),
                    "the capture stopped before the tick the press's own command was scheduled for");
                Assert.That(
                    WhereTheColourIs(nothing, SceneView.ColourOf(Untinted)),
                    Is.Not.Empty,
                    "the scene the simulation left alone drew no untinted figure for the press to recolour");
                Assert.That(
                    WhereTheColourIs(marker, SceneView.ColourOf(Untinted + SceneView.RecolourStep)),
                    Is.EqualTo(WhereTheColourIs(nothing, SceneView.ColourOf(Untinted))),
                    "the untinted figures are not the ones a step further on after the press");
                Assert.That(
                    WhereTheTickIsInked(marker),
                    Is.Not.Empty.And.EqualTo(WhereTheTickIsInked(nothing)),
                    "the pressed picture does not ink the tick the quiet picture of that tick inks");

                // The marker is a sprite of the interface pass, where the tick's glyphs are drawn too, so a
                // pressed capture counts the scene's own figures and no more than a quiet one does.
                Assert.That(
                    report.RootElement.GetProperty("figuresDrawn").GetInt32(),
                    Is.EqualTo(SampleBasePack.SampleSceneModule.DefaultFigures),
                    "the press marker was counted as a figure of the scene");
                Assert.That(
                    without.RootElement.GetProperty("figuresDrawn").GetInt32(),
                    Is.EqualTo(SampleBasePack.SampleSceneModule.DefaultFigures),
                    "the quiet capture of the same tick counted something other than the scene's figures");
            });
        }
        finally
        {
            FolderRemoval.Delete(elsewhere);
        }
    }

    [Category("Slow")]
    [Test]
    public async Task SampleSceneProgram_RunTwiceAtTheSameSeedAndTick_WritesTheSamePicture()
    {
        var elsewhere = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "economicon-sample-scene-tests", Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            var first = Path.Combine(elsewhere, "once.png");
            var again = Path.Combine(elsewhere, "twice.png");
            var once = await CaptureTheScene(elsewhere, first, BaseVariant);
            var twice = await CaptureTheScene(elsewhere, again, BaseVariant);

            Assert.That(once.ExitCode, Is.Zero, once.Output);
            Assert.That(twice.ExitCode, Is.Zero, twice.Output);
            Assert.That(
                File.ReadAllBytes(again),
                Is.EqualTo(File.ReadAllBytes(first)),
                "the same seed and tick drew a different picture the second time");
        }
        finally
        {
            FolderRemoval.Delete(elsewhere);
        }
    }

    // One capture of the scene, as a player's own machine would run it: the program from beside these tests,
    // started in a folder of its own outside the checkout.
    private static Task<CommandResult> CaptureTheScene(
        string elsewhere, string picture, string variant, bool press = false, long tick = CaptureTick)
    {
        string[] line =
        [
            Path.Combine(AppContext.BaseDirectory, "SampleScene.Run.dll"),
            "--capture",
            picture,
            "--seed",
            CaptureSeed.ToString(CultureInfo.InvariantCulture),
            "--tick",
            tick.ToString(CultureInfo.InvariantCulture),
            "--size",
            $"{CaptureWidth}x{CaptureHeight}",
            "--variant",
            variant,
            .. press ? (string[])["--press"] : [],
        ];

        return Command.RunAsync(elsewhere, RunTimeout, "dotnet", line);
    }

    // The pixel the press marker's own colour fills, as the bytes a captured picture holds it in.
    private static byte[] PixelAt(PngImage picture, int x, int y) =>
        picture.Pixels.Span.Slice((((y * picture.Width) + x) * BytesAPixel), BytesAPixel).ToArray();

    // Where a picture holds exactly one colour, by pixel. A recolour moves every figure one colour on and
    // leaves it where it stands, so in two pictures of the same tick the figures one colour covers in the
    // quiet one are exactly the ones the next colour covers in the pressed one. Comparing those two places
    // says the recolour reached the picture, without the test having to know where the seed put a figure.
    private static List<int> WhereTheColourIs(PngImage picture, Rgba colour)
    {
        byte[] wanted = [colour.Red, colour.Green, colour.Blue, colour.Alpha];
        var pixels = picture.Pixels.Span;
        var found = new List<int>();
        for (var at = 0; at < pixels.Length; at += BytesAPixel)
        {
            if (pixels.Slice(at, BytesAPixel).SequenceEqual(wanted))
            {
                found.Add(at / BytesAPixel);
            }
        }

        return found;
    }

    // The tick's digits, by pixel. The scene writes the tick along the bottom, so only the rows a line of
    // its text can reach are looked at, and there the digits are the only thing brighter than the background:
    // a figure is drawn in its tint, which is grey for one tint alone, and a picture a pack replaces may be
    // darker than the background but never lighter. Reading the font's own white instead would make this a
    // check of how heavy a pack's font is.
    private static List<int> WhereTheTickIsInked(PngImage picture)
    {
        var background = picture.Pixels.Span[0];
        var unlit = SceneView.ColourOf(Untinted).Red;
        var firstRow = picture.Height - (SceneView.TickPixels * RowsATickLineCanReach);
        var pixels = picture.Pixels.Span;
        var found = new List<int>();
        for (var at = firstRow * picture.Width * BytesAPixel; at < pixels.Length; at += BytesAPixel)
        {
            var grey = pixels[at];
            if (grey == pixels[at + 1] && grey == pixels[at + 2] && grey > background && grey != unlit)
            {
                found.Add(at / BytesAPixel);
            }
        }

        return found;
    }

    // A picture of one colour is what a run that rendered nothing would leave behind, so a scene with figures
    // and a tick over them has to differ from its own first pixel somewhere.
    private static bool SomethingWasDrawn(PngImage picture)
    {
        var pixels = picture.Pixels.Span;
        var first = pixels[..BytesAPixel];
        for (var at = BytesAPixel; at < pixels.Length; at += BytesAPixel)
        {
            if (!pixels.Slice(at, BytesAPixel).SequenceEqual(first))
            {
                return true;
            }
        }

        return false;
    }
}

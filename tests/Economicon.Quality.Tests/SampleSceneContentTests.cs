// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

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

    // The packs the sample game itself is made of, in load order. The data pack the modded run adds is a
    // modder's pack as far as the engine and its tests are concerned, so nothing here names it: the modded
    // run is known by the one further pack it loads after these, which is what "loads last" means.
    private static readonly string[] TheScenesOwnPacks = ["sample", "sample.scene"];

    // A capture asked for in sizes and a tick none of the program's defaults would give, so a report that
    // agrees with them is a report of what this command line asked for.
    private const int CaptureSeed = 3;
    private const int CaptureTick = 2;
    private const int CaptureWidth = 320;
    private const int CaptureHeight = 192;

    // A captured picture is red, green, blue and the transparency the frame left behind.
    private const int BytesAPixel = 4;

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
        1,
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
            var run = await Command.RunAsync(
                elsewhere,
                RunTimeout,
                "dotnet",
                Path.Combine(AppContext.BaseDirectory, "SampleScene.Run.dll"),
                "--capture",
                picture,
                "--seed",
                CaptureSeed.ToString(CultureInfo.InvariantCulture),
                "--tick",
                CaptureTick.ToString(CultureInfo.InvariantCulture),
                "--size",
                $"{CaptureWidth}x{CaptureHeight}",
                "--variant",
                variant);

            Assert.That(run.StandardError, Is.Empty);
            Assert.That(run.ExitCode, Is.Zero, run.Output);
            using var report = JsonDocument.Parse(run.StandardOutput);
            var scene = report.RootElement;
            var drawn = new PngDecoder().Read(File.ReadAllBytes(picture), picture);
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
                    Has.Length.EqualTo(TheScenesOwnPacks.Length + packsOverTheScenesOwn),
                    "this variant loaded a different number of packs than it is made of");
                Assert.That(scene.GetProperty("variant").GetString(), Is.EqualTo(variant));
                Assert.That(scene.GetProperty("seed").GetInt32(), Is.EqualTo(CaptureSeed));
                Assert.That(scene.GetProperty("width").GetInt32(), Is.EqualTo(CaptureWidth));
                Assert.That(scene.GetProperty("height").GetInt32(), Is.EqualTo(CaptureHeight));
                // The glyphs of the tick are sprites of the same pass, so the figures are counted apart.
                Assert.That(
                    scene.GetProperty("figuresDrawn").GetInt32(),
                    Is.EqualTo(SampleBasePack.SampleSceneModule.DefaultFigures));
                Assert.That(scene.GetProperty("spritesSkipped").GetInt32(), Is.Zero);
                Assert.That(scene.GetProperty("glyphsDrawn").GetInt32(), Is.GreaterThan(0));
                Assert.That(scene.GetProperty("glyphsPending").GetInt32(), Is.Zero);
                Assert.That(
                    scene.GetProperty("publicationTick").GetInt64(),
                    Is.GreaterThanOrEqualTo(CaptureTick),
                    "the picture showed an earlier tick than the one it was asked for");
                Assert.That(drawn.Width, Is.EqualTo(CaptureWidth));
                Assert.That(drawn.Height, Is.EqualTo(CaptureHeight));
                Assert.That(
                    SomethingWasDrawn(drawn),
                    Is.True,
                    "every pixel of the picture is the same colour: nothing was drawn into it");
            });
        }
        finally
        {
            FolderRemoval.Delete(elsewhere);
        }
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

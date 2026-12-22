// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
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

    /// <summary>The packs a run loads, in load order: the sample's own, then the look of its scene.</summary>
    private static readonly string[] TheSamplesPacks = ["sample", "sample.scene"];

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

    [Test]
    [Category("Slow")]
    public async Task SampleSceneProgram_StartedOutsideTheCheckout_FindsItsContentAndDrawsEveryFigure()
    {
        var elsewhere = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "economicon-sample-scene-tests", Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            var run = await Command.RunAsync(
                elsewhere, RunTimeout, "dotnet", Path.Combine(AppContext.BaseDirectory, "SampleScene.Run.dll"));

            Assert.That(run.StandardError, Is.Empty);
            Assert.That(run.ExitCode, Is.Zero, run.Output);
            using var report = JsonDocument.Parse(run.StandardOutput);
            var scene = report.RootElement;
            Assert.Multiple(() =>
            {
                Assert.That(
                    scene.GetProperty("contentRoot").GetString(),
                    Is.EqualTo(PackBesideTheProgram),
                    "the program looked for its content somewhere other than beside itself");
                Assert.That(
                    scene.GetProperty("packs").EnumerateArray().Select(pack => pack.GetString()),
                    Is.EqualTo(TheSamplesPacks),
                    "the program loaded packs other than the sample's and the look of its scene");
                // The glyphs of the tick are sprites of the same pass, so the figures are counted apart.
                Assert.That(
                    scene.GetProperty("figuresDrawn").GetInt32(),
                    Is.EqualTo(SampleBasePack.SampleSceneModule.DefaultFigures));
                Assert.That(scene.GetProperty("spritesSkipped").GetInt32(), Is.Zero);
                Assert.That(scene.GetProperty("glyphsDrawn").GetInt32(), Is.GreaterThan(0));
                Assert.That(scene.GetProperty("glyphsPending").GetInt32(), Is.Zero);
                Assert.That(
                    scene.GetProperty("publicationTick").GetInt64(),
                    Is.GreaterThanOrEqualTo(0),
                    "the picture showed no completed publication");
            });
        }
        finally
        {
            FolderRemoval.Delete(elsewhere);
        }
    }
}

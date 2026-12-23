// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Core.Tests;
using Economicon.UI.Rendering.Tests;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The text scenario <c>econ bench presentation</c> runs, started and ticked the way the verb ticks it: the
/// frames it draws are the scene goal.md states, at its own size, and the report it hands back carries both
/// the frame's numbers and the text fields beside them. A fixture of its own because it builds an App of the
/// scenario's own, and SDL allows one in a process at a time.
/// </summary>
[NonParallelizable]
public class TextLoadScenarioTests
{
    // Measured on a machine of its own, so no baseline of the PC this runs on takes any part: the one thing
    // wrong with this run is that no baseline exists, which fails nothing. The host says the build is
    // optimised because the tests themselves are not, and the verb measures nothing on an unoptimised
    // build (BenchCommand).
    private static readonly Func<BenchmarkHost> OnAMachineOfItsOwn =
        static () => new BenchmarkHost(
            new Machine("Fake CPU 1 GHz", "x64", "linux", 4), "0-3 (mask 0xF)", UnoptimisedAssembly: null);

    // Few frames at a small size, for the one test here that runs the verb rather than a scenario: what it
    // reads back is the scene's report, which the shipped run's size and length change nothing about.
    private const int WarmUpFrames = 1;
    private const int MeasuredFrames = 2;
    private const int SmallWidth = 320;
    private const int SmallHeight = 200;

    // Slow: the first tick fills the atlas with every glyph of the scene before it draws, and a frame of
    // 20,000 glyphs at 2,560 by 1,440 is milliseconds on a GPU and far more on a software one. The thousand
    // measured frames and the budget are proved by the owner's own run (progress.md, T10), not here.
    [Test]
    [Category("Slow")]
    public void TextLoadScenario_StartedAndTicked_DrawsTheSceneAtItsOwnSizeAndReportsItsTextBesideTheFrame()
    {
        using var presentation = new PresentationSuite();
        var scenario = presentation.Scenarios()
            .Single(one => string.Equals(one.Name, PresentationSuite.TextLoadName, StringComparison.Ordinal));

        var runTick = scenario.Start(TimeProvider.System);
        runTick(0);
        runTick(1);

        using var report = JsonDocument.Parse(scenario.LastTickJson?.Invoke() ?? "null");
        var frame = report.RootElement.GetProperty("frame");
        var text = report.RootElement.GetProperty("text");
        Assert.Multiple(() =>
        {
            Assert.That(frame.GetProperty("targetWidth").GetInt32(), Is.EqualTo(TextLoad.SceneWidth));
            Assert.That(frame.GetProperty("targetHeight").GetInt32(), Is.EqualTo(TextLoad.SceneHeight));
            Assert.That(frame.GetProperty("spritesDrawn").GetInt32(), Is.EqualTo(TextLoad.Glyphs));
            Assert.That(frame.GetProperty("spritesSkipped").GetInt32(), Is.Zero);

            // The text fields the report carries beside the frame's: every glyph of the scene drawn, none
            // left waiting, and the atlas holding them all (goal.md, *Visibility*).
            Assert.That(text.GetProperty("glyphsDrawn").GetInt32(), Is.EqualTo(TextLoad.Glyphs));
            Assert.That(text.GetProperty("glyphsPending").GetInt32(), Is.Zero);
            Assert.That(text.GetProperty("atlas").GetProperty("refills").GetInt32(), Is.Zero);

            // The glyphs the pass drew and what it drew them on, in the field a scenario says what it
            // produced in: a frame that drew fewer would leave the count short.
            Assert.That(presentation.TextLoadFramesRun, Is.EqualTo(2));
            Assert.That(presentation.TextLoadGlyphsDrawn, Is.EqualTo(2L * TextLoad.Glyphs));
            Assert.That(scenario.Produced?.Invoke(), Does.Contain("over 2 frames from 2 fonts on "));
        });
    }

    // Slow for the same reason, and the whole point of it: one pass of the suite starts its scenarios one
    // after another, and each of them owns SDL for the life of its pass.
    [Test]
    [Category("Slow")]
    public void Scenarios_StartedOneAfterAnother_EachGetSdlFromThePassBeforeThem()
    {
        using var presentation = new PresentationSuite();
        var scenarios = presentation.Scenarios();

        foreach (var scenario in scenarios)
        {
            var runTick = scenario.Start(TimeProvider.System);
            runTick(0);

            // Starting the next scenario disposes this pass, including its frame counters.
            if (scenario.Name is PresentationSuite.TextLoadName or PresentationSuite.TextLoadRefillName)
            {
                Assert.That(presentation.TextLoadFramesRun, Is.EqualTo(1));
            }
            else if (scenario.Name.StartsWith("presentation:host-", StringComparison.Ordinal))
            {
                using var report = JsonDocument.Parse(scenario.LastTickJson!());
                var frame = report.RootElement.GetProperty("frame").GetProperty("render");
                var submitted = frame.GetProperty("submittedFrame").GetInt64();
                var completed = frame.GetProperty("completedFrame").GetInt64();

                // The pass holds a frame queue of its own (progress.md, T4), so completion trails
                // submission by up to the frames it keeps in flight and no further: a pass that took SDL
                // but drew nothing retires none, and one that lost its slot bookkeeping trails further.
                Assert.That(submitted, Is.Positive);
                Assert.That(completed, Is.Positive);
                Assert.That(submitted - completed, Is.InRange(0, PresentationSuite.HostFramesInFlight));
            }
        }
    }

    // What a reader of `econ bench <suite> --json` gets back (goal.md, *Visibility*): the scene's own text
    // fields, as numbers under an object, not as text to be parsed out of a line. The verb is run here over
    // the real scene, shortened to a few frames at a small size, because the join this proves is the scene's
    // report reaching the JSON and not the size of the shipped run.
    [Test]
    [Category("Slow")]
    public void BenchJson_OverTheTextScene_CarriesItsTextFieldsUnderTheLastTick()
    {
        // A file of its own that is never written, so the repo's baselines are neither read nor touched.
        var baselines = Path.Combine(
            Path.GetTempPath(), FormattableString.Invariant($"economicon-text-json-{Guid.NewGuid():N}.jsonl"));
        using var load = TextLoad.Cached(SmallWidth, SmallHeight);
        using var output = new StringWriter();
        using var error = new StringWriter();
        var scenario = ShortRunOf(load);

        Program.Run(
            ["bench", "bench-text", "--json", "--baselines", baselines],
            output, error, TimeProvider.System, OnAMachineOfItsOwn, scenario);

        // Said before the report is read, so a command line the verb turned down reads as the message it
        // wrote and not as a JSON document that is not there.
        Assert.That(error.ToString(), Is.Empty);

        using var report = JsonDocument.Parse(output.ToString());
        var lastTick = report.RootElement.GetProperty("scenarios")[0].GetProperty("lastTick");
        var text = lastTick.GetProperty("text");
        Assert.Multiple(() =>
        {
            Assert.That(lastTick.GetProperty("frame").GetProperty("spritesDrawn").GetInt32(), Is.EqualTo(TextLoad.Glyphs));
            Assert.That(text.GetProperty("glyphsDrawn").GetInt32(), Is.EqualTo(TextLoad.Glyphs));
            Assert.That(text.GetProperty("glyphsPending").GetInt32(), Is.Zero);
            Assert.That(text.GetProperty("atlas").GetProperty("glyphsCached").GetInt32(), Is.Positive);

            // Nothing asked for the pictures, so none was written and none is named: a run that does not
            // ask pays nothing for them (T13).
            Assert.That(text.GetProperty("atlasPages").EnumerateArray(), Is.Empty);
        });
    }

    // What `econ bench <suite> --json --pictures <folder>` leaves behind (goal.md, *Visibility*): the atlas's
    // pages as pictures an agent or the owner can open, named in the report by the path they were written to.
    // Run over the real scene for the same reason the test above is.
    [Test]
    [Category("Slow")]
    public void BenchJson_AskedForPictures_WritesEveryAtlasPageAndNamesItUnderTheLastTick()
    {
        var baselines = Path.Combine(
            Path.GetTempPath(), FormattableString.Invariant($"economicon-text-json-{Guid.NewGuid():N}.jsonl"));
        using var folder = AtlasPagesFolder.Create();
        using var load = TextLoad.Cached(SmallWidth, SmallHeight);
        using var output = new StringWriter();
        using var error = new StringWriter();
        var scenario = ShortRunOf(load);

        Program.Run(
            ["bench", "bench-text", "--json", "--baselines", baselines, "--pictures", folder.Path],
            output, error, TimeProvider.System, OnAMachineOfItsOwn, scenario);

        Assert.That(error.ToString(), Is.Empty);
        using var report = JsonDocument.Parse(output.ToString());
        var pages = report.RootElement.GetProperty("scenarios")[0]
            .GetProperty("lastTick").GetProperty("text").GetProperty("atlasPages")
            .EnumerateArray().Select(page => page.GetString()!).ToArray();
        var pictures = pages.Select(page => PngFile.Read(File.ReadAllBytes(page))).ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(pages, Is.Not.Empty, "the pages the report names");
            Assert.That(
                pages,
                Is.EqualTo(Directory.GetFiles(folder.Path, "*.png", SearchOption.AllDirectories)
                    .Order(StringComparer.Ordinal).ToArray()),
                "the pictures in the folder");
            Assert.That(
                pages,
                Is.All.StartWith(Path.Combine(folder.Path, "bench-text", "scene") + Path.DirectorySeparatorChar),
                "each scenario writes under a folder of its own, named as its ID is");
            Assert.That(pictures.Select(page => page.Width), Is.All.Positive);
            Assert.That(
                pictures[0].Pixels, Has.Some.GreaterThan(0), "the first page holds the glyphs' coverage");
        });
    }

    // The scenario `econ bench presentation` runs is the one that has to answer --pictures: the hook is the
    // only way the verb reaches the atlas of a scene it does not own (BenchmarkScenario.WritePictures).
    [Test]
    [Category("Slow")]
    public void TextLoadScenario_AskedForItsPictures_WritesTheAtlasPagesAndNamesThemInItsReport()
    {
        using var folder = AtlasPagesFolder.Create();
        using var presentation = new PresentationSuite();
        var scenario = presentation.Scenarios()
            .Single(one => string.Equals(one.Name, PresentationSuite.TextLoadName, StringComparison.Ordinal));
        var runTick = scenario.Start(TimeProvider.System);
        runTick(0);

        scenario.WritePictures?.Invoke(folder.Path);

        using var report = JsonDocument.Parse(scenario.LastTickJson?.Invoke() ?? "null");
        var pages = report.RootElement.GetProperty("text").GetProperty("atlasPages")
            .EnumerateArray().Select(page => page.GetString()!).ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(scenario.WritePictures, Is.Not.Null, "the scenario answers --pictures");
            Assert.That(pages, Is.Not.Empty, "the pages the report names");
            Assert.That(
                pages,
                Is.EqualTo(Directory.GetFiles(folder.Path, "*.png").Order(StringComparer.Ordinal).ToArray()));
            Assert.That(
                PngFile.Read(File.ReadAllBytes(pages[0])).Pixels,
                Has.Some.GreaterThan(0),
                "the first page holds the glyphs' coverage");
        });
    }

    // The shipped scene at a size and a length a test can afford, under a budget wide enough that only a
    // machine that cannot draw at all breaks it: what this run is for is the report, not the frame time.
    private static BenchmarkScenario ShortRunOf(TextLoad load) =>
        new(
            "bench-text:scene",
            WarmUpFrames,
            MeasuredFrames,
            new TickBudget(
                Median: TimeSpan.FromSeconds(1),
                Percentile99: TimeSpan.FromSeconds(1),
                Maximum: TimeSpan.FromSeconds(1)),
            _ => _ => load.RunTick())
        {
            LastTickJson = () => load.LastFrameJson,
            WritePictures = load.WriteAtlasPages,
        };
}

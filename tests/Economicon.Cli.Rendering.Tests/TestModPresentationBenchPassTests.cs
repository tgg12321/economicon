// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Cli.Tests;
using NUnit.Framework;
using TestMod;
using TestMod.Presentation;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The passes of the stand-in presentation mod's drawn benchmark that really draw
/// (testmods/TestMod.Presentation): what its frames put in the picture, that they allocate nothing, and what
/// <c>econ bench</c> reports and judges of them. What the mod declares without drawing is tested in
/// TestModPresentationBenchTests, which runs on every system; these need a GPU device.
/// </summary>
// SDL's state is process-wide and one App may exist at a time, so these passes never run beside another
// fixture; the byte count of a measured frame is exact only there too
// (work/m1-measurement/progress.md, T2).
[NonParallelizable]
public class TestModPresentationBenchPassTests
{
    private const string FileName = "baselines.jsonl";

    // An engine scene's baseline recorded beside the mod's, with numbers nothing of the mod's could reach:
    // a lookup that read the machine alone, or the first entry of the file, would quote these.
    private const string AnEngineScene = "presentation:frame-load";

    private static readonly ScenarioBaseline TheEngineScenesBaseline = new(777_000, 888_000, 999_000);

    // The mod's own baseline, told apart from the engine scene's by every one of its three numbers.
    private static readonly ScenarioBaseline TheModsBaseline = new(111_000, 222_000, 333_000);

    // The stove's own cell of the mod's floor, which gains the most each tick, and the floor's far corner,
    // which gains the least: the two ends of the gradient the mod's system writes (TestModPublicationTests).
    private const int StoveX = 5;
    private const int StoveY = 1;

    /// <summary>
    /// What the frames really drew: the cells of the mod's own floor, in the warmth the mod's system wrote
    /// for the tick each frame showed. A static fixture over a running but unused world would draw the same
    /// picture whatever the publication said, so the picture is read back and compared against the warmth the
    /// mod computes for the tick the frame reports showing. Opens a window and a GPU device, which takes
    /// about a second, so it is of the slow tier.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void FloorFrame_AFewFrames_DrawTheWarmthTheModsOwnPublicationCarried()
    {
        using var mod = new FloorBenchmark();
        var scenario = mod.Scenario();
        var frame = scenario.Start(TimeProvider.System);

        frame(0);
        frame(1);
        var picture = new byte[FloorBenchmark.PictureBytes];
        mod.ReadTheLastPicture(picture);

        // The publication a frame draws is taken before the tick it is reported under has advanced, so the
        // warmth in it is the floor's after one tick more (Economicon.Host's GameHostTests reads it the same
        // way).
        var shown = mod.LastShownTick;
        var warmth = FloorModule.WarmthAfter(shown + 1);
        Assert.Multiple(() =>
        {
            // Which tick these two frames drew is the machine's business - the world turns at its own speed
            // beside them - but they drew one, and the warmth below is that tick's.
            Assert.That(shown, Is.Not.Negative, "the frames drew a published tick of the mod's floor");
            Assert.That(mod.Frames, Is.EqualTo(2));
            Assert.That(mod.CellsDrawnLastFrame, Is.EqualTo(FloorBenchmark.Cells));

            // The stove's own cell and the far corner: the brightest and the dimmest of the floor, each the
            // warmth the mod's system wrote for that tick, saturated into a byte as the mod's view does.
            Assert.That(
                RedAt(picture, StoveX, StoveY),
                Is.EqualTo(byte.CreateSaturating(warmth[(StoveY * FloorModule.Width) + StoveX])));
            Assert.That(
                RedAt(picture, 0, FloorModule.Height - 1),
                Is.EqualTo(byte.CreateSaturating(warmth[(FloorModule.Height - 1) * FloorModule.Width])));

            // Beyond the floor the frame drew nothing of the mod's: the cells are the mod's contribution and
            // not the whole picture.
            Assert.That(RedAt(picture, FloorModule.Width, 0), Is.Zero);
        });
    }

    /// <summary>
    /// One real pass of the mod's scene, on the real clock: every measured frame drew the whole floor from a
    /// publication of its own, the floor went on publishing while they drew, and the frame thread allocated
    /// not one byte over the epic's ten thousand frames. How long the frames took is the machine's business
    /// and is judged by <c>econ bench</c> on a quiet PC, not here. Of the slow tier: a pass opens a window
    /// and a GPU device and draws 10,752 frames.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void FloorFrame_OnePass_DrawsTheWholeFloorEveryMeasuredFrameAndAllocatesNothing()
    {
        using var mod = new FloorBenchmark();
        var scenario = mod.Scenario();

        var measurement = ScenarioMeasurement.Of(scenario, TimeProvider.System);

        Assert.Multiple(() =>
        {
            Assert.That(measurement.AllocatedBytes, Is.Zero);
            Assert.That(measurement.MedianNanoseconds, Is.Positive);

            // The scene's own promises: the whole floor, from a published tick, every measured frame, and a
            // floor that kept publishing new ticks while they drew.
            Assert.That(scenario.Faults!.Invoke(), Is.Empty);
            Assert.That(mod.Frames, Is.EqualTo(scenario.WarmUpTicks + scenario.MeasuredTicks));
            Assert.That(mod.CellsDrawnLastFrame, Is.EqualTo(FloorBenchmark.Cells));
        });
    }

    /// <summary>
    /// One real pass of the mod's scene through <c>econ bench</c>: the report lists its namespaced scene with
    /// its own measurements and what its frames drew, judges it against the baseline stored under its own
    /// name and not the engine scene's beside it, and exits zero. The clock stands still, so every frame
    /// reads as no time at all and nothing here is judged on the speed of the machine the tests run on, as
    /// the engine's own drawn scenes are not (PresentationSuiteTests); what a pass really costs is measured
    /// by <c>econ bench</c> and recorded in progress.md. A pass is the epic's ten thousand frames, so it is
    /// of the slow tier.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void BenchJson_TheModsDrawnScene_ReportsItsOwnNumbersDrawingAndBaseline_AndExitsZero()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(TestBench.Machine, AnEngineScene, TheEngineScenesBaseline);
        BaselineFile.ReadFrom(path).Record(
            TestBench.Machine, FloorBenchmark.ScenarioName, TheModsBaseline, ShapeOfTheModsScene(path));
        using var mod = new FloorBenchmark();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "testmod", "--json", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [mod.Scenario()]);

        Assert.That(output.ToString(), Is.Not.Empty, $"exit {exitCode}: {error}");
        using var report = JsonDocument.Parse(output.ToString());
        var scenario = report.RootElement.GetProperty("scenarios").EnumerateArray().Single();
        var drawn = scenario.GetProperty("lastTick");
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.Zero, error.ToString());
            Assert.That(report.RootElement.GetProperty("suite").GetString(), Is.EqualTo("testmod"));
            Assert.That(scenario.GetProperty("scenario").GetString(), Is.EqualTo(FloorBenchmark.ScenarioName));
            Assert.That(scenario.GetProperty("passes").GetBoolean(), Is.True);
            Assert.That(scenario.GetProperty("medianNanoseconds").GetInt64(), Is.Zero);
            Assert.That(scenario.GetProperty("percentile99Nanoseconds").GetInt64(), Is.Zero);
            Assert.That(scenario.GetProperty("maximumNanoseconds").GetInt64(), Is.Zero);

            // A frame of the mod's floor allocates nothing, which is the rule a measured frame is held to.
            Assert.That(scenario.GetProperty("allocatedBytes").GetInt64(), Is.Zero);

            // Its own baseline and not the engine scene's recorded beside it.
            Assert.That(
                scenario.GetProperty("baseline").GetProperty("medianNanoseconds").GetInt64(),
                Is.EqualTo(TheModsBaseline.MedianNanoseconds));
            Assert.That(
                scenario.GetProperty("baseline").GetProperty("percentile99Nanoseconds").GetInt64(),
                Is.EqualTo(TheModsBaseline.Percentile99Nanoseconds));

            // What the frames drew, in the scene's own object: the cells of the mod's floor, every measured
            // frame, and the published ticks they showed.
            Assert.That(drawn.GetProperty("cells").GetInt32(), Is.EqualTo(FloorBenchmark.Cells));
            Assert.That(
                drawn.GetProperty("cellsDrawn").GetInt32(), Is.EqualTo(FloorBenchmark.Cells));
            Assert.That(drawn.GetProperty("width").GetInt32(), Is.EqualTo(FloorBenchmark.FrameWidth));
            Assert.That(drawn.GetProperty("height").GetInt32(), Is.EqualTo(FloorBenchmark.FrameHeight));
            Assert.That(drawn.GetProperty("lastShownTick").GetInt64(), Is.Positive);
            Assert.That(
                drawn.GetProperty("firstMeasuredShownTick").GetInt64(),
                Is.LessThan(drawn.GetProperty("lastShownTick").GetInt64()),
                "the mod's floor published new ticks while the measured frames drew");

            // The times of this scene are the frame's own CPU time and are never read as the interval
            // between GPU completions (goal.md, *Visibility*).
            Assert.That(drawn.GetProperty("measuredFrameTime").GetString(), Does.StartWith("CPU"));
        });
    }

    // What the mod's scene is measured under on this machine, read off a pass of its own: a scene that
    // declares a shape says what it was measured under only after a pass has drawn
    // (BenchmarkScenario.MeasuredUnder), because the backend is the device's own answer, so no test can name
    // the identity its baseline is stored under beforehand. The pass records nothing.
    private static string ShapeOfTheModsScene(string path)
    {
        const string under = " measured under ";

        // A scene of its own for the reading, released before the judged pass starts: one mod's metrics are
        // registered once, so the same object cannot be measured twice in a process.
        using var mod = new FloorBenchmark();
        using var output = new StringWriter();
        using var error = new StringWriter();

        Program.Run(
            ["bench", "testmod", "--json", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [mod.Scenario()]);

        using var report = JsonDocument.Parse(output.ToString());
        var identity = report.RootElement.GetProperty("scenarios").EnumerateArray().Single()
            .GetProperty("judged").GetProperty("baselineIdentity").GetString()!;
        return identity[(identity.IndexOf(under, StringComparison.Ordinal) + under.Length)..];
    }

    // The red channel of the pixel at (x, y), which is the warmth the mod's view draws a cell in.
    private static byte RedAt(byte[] picture, int x, int y) =>
        picture[((y * FloorBenchmark.FrameWidth) + x) * 4];
}

// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;
using TestMod;
using TestMod.Presentation;

namespace Economicon.Cli.Tests;

/// <summary>
/// The stand-in presentation mod's own drawn benchmark (testmods/TestMod.Presentation), handed to
/// <c>econ bench</c> in-process the way the mod's tick scenarios are: the mod declares the scene through the
/// public <see cref="BenchmarkScenario"/> contract, draws it through the engine's public host and renderer,
/// reads its own publication inside the frame, and is measured, reported and judged against a baseline of its
/// own name. No engine file names this mod (work/m4-frame-bench/goal.md, <c>A presentation mod supplies its
/// own benchmark</c>).
/// </summary>
// SDL's state is process-wide and one App may exist at a time, so these passes never run beside another
// fixture; the byte count of a measured frame is exact only there too
// (work/m1-measurement/progress.md, T2).
[NonParallelizable]
public class TestModPresentationBenchTests
{
    private const string FileName = "baselines.jsonl";

    // The row the engine's acceptance suite measures the mod's scene under: the acceptance's pack, with the
    // mod's own pack kept inside the name (PresentationAcceptance).
    private const string TheModsAcceptanceRow = "presentation-acceptance:testmod-floor-frame";

    private const int UsageError = 2;

    // The engine's own rows of the acceptance inventory, which a run that asks for them alone leaves the
    // mod's row out of (PresentationAcceptanceTests holds the whole inventory).
    private static readonly string[] TheEnginesAcceptanceRows =
    [
        "presentation-acceptance:heaviest-world",
        "presentation-acceptance:sprites-load",
        "presentation-acceptance:art-load",
        "presentation-acceptance:mesh-load",
        "presentation-acceptance:mesh-upload",
        "presentation-acceptance:text-load",
        "presentation-acceptance:text-load-refill",
        "presentation-acceptance:frame-load",
    ];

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

    // The budget the epic sets for a drawn scene: a 99th percentile of the 6.9 ms frame a game at 144 fps has
    // and no frame over twice it (goal.md, *Performance*).
    private static readonly TickBudget TheEpicsFrame = new(
        Median: TimeSpan.FromMilliseconds(2),
        Percentile99: TimeSpan.FromMilliseconds(6.9),
        Maximum: TimeSpan.FromMilliseconds(13.9));

    [Test]
    public void Scenario_TheModsDrawnScene_IsTestmodFloorFrameAtTheEpicsSizeWindowAndBudget()
    {
        using var mod = new FloorBenchmark();

        var scenario = mod.Scenario();

        Assert.Multiple(() =>
        {
            Assert.That(scenario.Name, Is.EqualTo(FloorBenchmark.ScenarioName));
            Assert.That(scenario.Name, Does.StartWith("testmod:"));

            // The frame the epic measures every drawn scene at, and the 10,000 measured frames it asks of
            // each of them (goal.md, *Done when*, item 1).
            Assert.That(FloorBenchmark.FrameWidth, Is.EqualTo(2560));
            Assert.That(FloorBenchmark.FrameHeight, Is.EqualTo(1440));
            Assert.That(scenario.MeasuredTicks, Is.GreaterThanOrEqualTo(10_000));

            // The budget travels with the scenario the mod declared, so the verb holds none of its own.
            Assert.That(scenario.Budget, Is.EqualTo(TheEpicsFrame));

            // A frame of the mod's floor allocates nothing, as a frame of the engine's own scenes does not.
            Assert.That(scenario.BytesAllowedPerTick, Is.Zero);
            Assert.That(scenario.MayAllocate, Is.False);

            // Nothing runs until econ bench starts it: no window, no device, no world.
            Assert.That(mod.Frames, Is.Zero);
            Assert.That(mod.LastShownTick, Is.EqualTo(-1));
        });
    }

    /// <summary>
    /// The mod's drawn scene in the engine's presentation acceptance inventory: the caller hands it to
    /// <c>econ bench presentation-acceptance</c> in-process, as it hands it to the mod's own suite, and the
    /// acceptance measures it over its own window at the epic's size with the heaviest simulation turning
    /// beside it, like every other row but the heaviest world's own (goal.md, *Done when*, item 1; the
    /// owner's check, step 6). The acceptance's row keeps the mod's pack inside its own name, so the mod's
    /// baseline is stored under an identity no engine row and no other pack's scene can share. Nothing runs
    /// here: no window, no device, no world.
    /// </summary>
    [Test]
    public void Scenarios_TheAcceptanceHandedTheModsScene_MeasureTheModsFloorBesideTheHeaviestWorld()
    {
        using var mod = new FloorBenchmark();
        using var acceptance = new PresentationAcceptance(drawnScenesFromTheCaller: [mod.Scenario()]);

        var row = acceptance.Scenarios()[^1];

        Assert.Multiple(() =>
        {
            Assert.That(row.Name, Is.EqualTo(TheModsAcceptanceRow));
            Assert.That(acceptance.RequiredScenes, Has.Member(TheModsAcceptanceRow));

            // The acceptance's own window at the epic's size, with the heaviest world beside it.
            Assert.That(row.MeasuredTicks, Is.EqualTo(PresentationAcceptance.MeasuredFrames));
            Assert.That(FloorBenchmark.FrameWidth, Is.EqualTo(2560));
            Assert.That(FloorBenchmark.FrameHeight, Is.EqualTo(1440));
            Assert.That(row.MeasuredUnder!(), Does.Contain("beside the heaviest world"));
            Assert.That((object?)row.Faults, Is.Not.Null);

            // Too light to be judged against its baseline, which the mod says itself; its budget still holds.
            Assert.That(row.JudgedAgainstItsBaseline, Is.False);
            Assert.That(row.Budget, Is.EqualTo(TheEpicsFrame));

            // Baselines apart: the mod's row is no engine row of this suite, and it is not the row the mod's
            // own suite measures the same scene under either.
            Assert.That(row.Name, Is.Not.EqualTo(FloorBenchmark.ScenarioName));
            Assert.That(
                acceptance.RequiredScenes.Take(acceptance.RequiredScenes.Count - 1),
                Has.None.Contains("testmod").IgnoreCase);
        });
    }

    /// <summary>
    /// The one command the owner runs for the whole drawn inventory, driven from inside: the mod's bench
    /// program hands econ the mod's drawn scene, so <c>bench presentation-acceptance</c> requires the mod's
    /// row of that pass. This run asks for the engine's eight rows alone, which leaves the mod's scene out,
    /// and the suite measures nothing and names it: without the hand-off there would be no such row to miss
    /// (goal.md, the owner's check, step 6).
    /// </summary>
    [Test]
    public void TheModsBenchProgram_AskedForTheEnginesRowsAlone_StillRequiresTheModsRowAndMeasuresNothing()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = global::TestMod.Presentation.Bench.Program.Run(
            ["bench", PresentationAcceptance.Name, .. TheEnginesAcceptanceRows.SelectMany(row => new[] { "--only", row })],
            output,
            error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error.ToString(), Does.Contain(TheModsAcceptanceRow));
            Assert.That(error.ToString(), Does.Contain("Nothing was measured"));
            Assert.That(output.ToString(), Is.Empty);
        });
    }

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

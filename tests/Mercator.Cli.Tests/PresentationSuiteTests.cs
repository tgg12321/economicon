// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Mercator.Core;
using NUnit.Framework;

namespace Mercator.Cli.Tests;

/// <summary>
/// The engine's presentation benchmark suite: what <c>econ bench presentation</c> holds, that the engine's own
/// suite holds none of it, and what one pass of its frame scenario really runs.
/// </summary>
// SDL's state is process-wide and one App may exist at a time, so the pass below never runs beside another
// fixture; the byte count of a measured frame is exact only there too
// (work/m1-measurement/progress.md, T2).
[NonParallelizable]
public class PresentationSuiteTests
{
    private const string InputFrame = "presentation:input-frame";

    [Test]
    public void Scenarios_OfThePresentationSuite_AreEveryDrawnSceneInTheOrderAPassRunsThem()
    {
        using var presentation = new PresentationSuite();

        Assert.That(
            presentation.Scenarios().Select(scenario => scenario.Name),
            Is.EqualTo([InputFrame, "presentation:mesh-load", "presentation:mesh-upload",
                PresentationSuite.PlanetLoadName, PresentationSuite.PlanetLoadOffTheFrameName,
                PresentationSuite.TextLoadName, PresentationSuite.TextLoadRefillName,
                "presentation:host-10", "presentation:host-20", "presentation:host-40", "presentation:host-paused",
                PresentationSuite.HeaviestWorldName, PresentationSuite.FrameLoadName,
                PresentationSuite.LayoutLoadName, PresentationSuite.LayoutLoadFrameName, PresentationSuite.TableLoadName,
                PresentationSuite.ThemeSwitchName,
                PresentationSuite.BindLoadTickNoViewName, PresentationSuite.BindLoadTickName, PresentationSuite.BindLoadName,
                PresentationSuite.WidgetsLoadName, PresentationSuite.TypingLoadName, PresentationSuite.ChartLoadName,
                PresentationSuite.UiFrameLoadName, PresentationSuite.TreeReadName,
                PresentationSuite.DevToolsConsoleClosedName, PresentationSuite.DevToolsConsoleName,
                PresentationSuite.DevToolsInspectorName,
                PresentationSuite.ModDevModeOffName, PresentationSuite.ModDevModeName,
                PresentationSuite.MomentReportName, PresentationSuite.ReplayScrubName]));
    }

    // econ bench engine must stay free of SDL, so the frame scenario is in no suite of the headless engine's
    // (goal.md, *Decisions already made*).
    [Test]
    public void Scenarios_OfTheEnginesSuite_NameNoPresentationScenario()
    {
        using var engine = new EngineSuite();

        Assert.That(
            engine.Scenarios().Select(scenario => scenario.Name),
            Has.None.StartsWith($"{PresentationSuite.Name}:"));
    }

    // The budget the epic set for a frame of input: a median of a tenth of a millisecond and no byte
    // allocated (goal.md, *Performance*).
    [Test]
    public void InputFrame_StatesTheEpicsBudgetAndAllowsNoByte()
    {
        using var presentation = new PresentationSuite();

        var scenario = ScenarioNamed(presentation, InputFrame);
        Assert.Multiple(() =>
        {
            Assert.That(scenario.Budget.Median, Is.LessThanOrEqualTo(TimeSpan.FromMilliseconds(0.1)));
            Assert.That(scenario.BytesAllowedPerTick, Is.Zero);
            Assert.That(scenario.MayAllocate, Is.False);
        });
    }

    /// <summary>
    /// The budget the text epic set for a frame of the text scene: a median of 2 ms, a 99th percentile of the
    /// 6.9 ms frame a game at 144 fps has and a maximum of twice that frame
    /// (work/m4-text/goal.md, *Performance*). Once its glyphs are cached the frame allocates nothing, on its
    /// own thread or on the ones it hands glyphs to, and the scene runs the thousand frames the goal asks for.
    /// </summary>
    [Test]
    public void TextLoad_StatesTheEpicsBudgetAndAllowsNoByteOnAnyThread()
    {
        using var presentation = new PresentationSuite();

        var scenario = ScenarioNamed(presentation, PresentationSuite.TextLoadName);
        Assert.Multiple(() =>
        {
            Assert.That(scenario.Budget.Median, Is.LessThanOrEqualTo(TimeSpan.FromMilliseconds(2)));
            Assert.That(scenario.Budget.Percentile99, Is.LessThanOrEqualTo(TimeSpan.FromMilliseconds(6.9)));
            Assert.That(scenario.Budget.Maximum, Is.LessThanOrEqualTo(TimeSpan.FromMilliseconds(13.9)));
            Assert.That(scenario.BytesAllowedPerTick, Is.Zero);
            Assert.That(scenario.MayAllocate, Is.False);
            Assert.That(scenario.MeasuredTicks, Is.GreaterThanOrEqualTo(1_000));

            // The bytes of the threads the frame hands glyphs to are counted beside the frame thread's own,
            // and read as none before a pass has run.
            Assert.That(scenario.AllocatedOnOtherThreads!.Invoke(), Is.Zero);
        });
    }

    /// <summary>
    /// The refill run is held to the same maximum as the cached one, because the epic's <i>Done when</i> says
    /// a full refill and a font load cause no frame over twice the 144 fps frame. The threads it rasterizes
    /// and reads on allocate by definition, so their bytes are reported and judged by no rule; its frame
    /// thread is judged all the same, at zero, because no scenario-wide allowance may exempt it
    /// (goal.md, <i>Loading and refill remain inside the measured proof</i>).
    /// </summary>
    [Test]
    public void TextLoadRefill_IsHeldToTheSameMaximumAndToNoByteOnItsFrameThread()
    {
        using var presentation = new PresentationSuite();

        var refill = ScenarioNamed(presentation, PresentationSuite.TextLoadRefillName);
        var cached = ScenarioNamed(presentation, PresentationSuite.TextLoadName);
        Assert.Multiple(() =>
        {
            Assert.That(refill.Budget.Maximum, Is.EqualTo(cached.Budget.Maximum));
            Assert.That(refill.MayAllocate, Is.True);
            Assert.That(refill.TickThreadMustAllocateNothing, Is.True);
            Assert.That(refill.BytesAllowedPerTick, Is.Zero);
            Assert.That(refill.MeasuredTicks, Is.GreaterThanOrEqualTo(1_000));
            Assert.That(refill.AllocatedOnOtherThreads!.Invoke(), Is.Zero);
        });
    }

    // The second font is read while the frames that are measured draw, not during the warm-up: the maximum
    // the refill run is held to is a promise about the frame a font load lands in (goal.md, *Performance*).
    [Test]
    public void TextLoadRefill_ReadsItsSecondFontInAMeasuredFrame()
    {
        using var presentation = new PresentationSuite();

        var refill = ScenarioNamed(presentation, PresentationSuite.TextLoadRefillName);
        Assert.Multiple(() =>
        {
            Assert.That(
                refill.WarmUpTicks, Is.LessThan(PresentationSuite.TextLoadRefillSecondFontFrame));
            Assert.That(
                refill.WarmUpTicks + refill.MeasuredTicks,
                Is.GreaterThan(PresentationSuite.TextLoadRefillSecondFontFrame));
        });
    }

    // A refilling pass whose font was never read draws not one glyph, and a frame that draws nothing reads
    // 35 to 60 times faster than one that draws the scene - far under the stored row, so the acceptance
    // passed while proving nothing (progress.md, adversary round 1, finding 1). The scenario says so itself,
    // because no rule above it can tell a fast frame from an empty one.
    [Test]
    public void TextLoadRefill_WhoseFramesDrewNoGlyphs_FailsThePassSayingWhatItDrew()
    {
        using var presentation = new PresentationSuite();

        var refill = ScenarioNamed(presentation, PresentationSuite.TextLoadRefillName);

        Assert.That(refill.Faults!.Invoke(), Has.One.Contains("drew no glyphs"));
    }

    /// <summary>
    /// What <c>econ bench presentation --json</c> reports for the frame scenario: its median, 99th
    /// percentile, maximum and the bytes a frame, judged against the baseline stored for the machine, as
    /// every scenario of the engine's own suite is. The clock stands still, so every frame reads as no time
    /// at all and nothing here is judged on the speed of the machine the tests run on. Only the frame of
    /// input is handed to the verb: the text scenes need a GPU, which the gate on macOS has none of.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void Bench_ThePresentationSuite_ReportsTheFramesFourNumbersAgainstTheStoredBaseline()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");
        BaselineFile.ReadFrom(path).Record(TestBench.Machine, InputFrame, new ScenarioBaseline(0, 0, 0));
        using var presentation = new PresentationSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", PresentationSuite.Name, "--baselines", path, "--json"],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [ScenarioNamed(presentation, InputFrame)]);

        using var report = JsonDocument.Parse(output.ToString());
        var scenario = report.RootElement.GetProperty("scenarios")[0];
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.Zero, error.ToString());
            Assert.That(scenario.GetProperty("scenario").GetString(), Is.EqualTo(InputFrame));
            Assert.That(scenario.GetProperty("medianNanoseconds").GetInt64(), Is.Zero);
            Assert.That(scenario.GetProperty("percentile99Nanoseconds").GetInt64(), Is.Zero);
            Assert.That(scenario.GetProperty("maximumNanoseconds").GetInt64(), Is.Zero);
            Assert.That(scenario.GetProperty("allocatedBytes").GetInt64(), Is.Zero);
            Assert.That(scenario.GetProperty("passes").GetBoolean(), Is.True);

            // The frames of the pass, in the field a scenario says what it produced in.
            Assert.That(
                scenario.GetProperty("produced").GetString(),
                Does.StartWith($"{PresentationSuite.InputFrameFrames} frames, "));
        });
    }

    /// <summary>
    /// One real pass of the frame scenario: every frame drains the burst the scenario injects before it, and
    /// the thread that pumps allocates nothing. The pass opens a hidden window and starts SDL, which takes
    /// about a second for the machine's gamepads, so this is of the slow tier.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void InputFrame_OnePass_PumpsEveryFrameOfItsBurstAndAllocatesNothing()
    {
        using var presentation = new PresentationSuite();
        var scenario = ScenarioNamed(presentation, InputFrame);

        var measurement = ScenarioMeasurement.Of(scenario, TimeProvider.System);

        Assert.Multiple(() =>
        {
            Assert.That(measurement.AllocatedBytes, Is.Zero);
            Assert.That(measurement.MedianNanoseconds, Is.Positive);

            // The frames of the latest pass and the last one's input state: a pass that skipped a frame
            // would reach another count, and a burst that stopped arriving another state. The last measured
            // frame is an odd-numbered one, which pushes the pad's left stick right over and lets its
            // button go; the window's own two events end the frame, so the keyboard is lost and every held
            // key reads released.
            var produced = scenario.Produced?.Invoke();
            Assert.That(produced, Does.StartWith($"{scenario.WarmUpTicks + scenario.MeasuredTicks} frames, "));
            Assert.That(produced, Does.Contain($"\"frame\":{scenario.WarmUpTicks + scenario.MeasuredTicks + 1}"));
            Assert.That(produced, Does.Contain("\"focused\":false").And.Contain("\"closeRequested\":true"));
            Assert.That(produced, Does.Contain("\"keys\":{\"held\":[],\"pressed\":[\"A\",\"D\",\"Q\",\"S\",\"W\",\"Space\",\"LeftShift\"]"));
            Assert.That(produced, Does.Contain("\"x\":64,\"y\":28").And.Contain("\"wheelY\":2"));
            Assert.That(produced, Does.Contain($"\"name\":\"{PresentationSuite.InputFramePadName}\"").And.Contain("\"leftX\":1"));

            // The actions the pack bound, resolved from that same frame: the keys of moving about were
            // pressed and let go of in it, and the pad's stick is right over.
            Assert.That(produced, Does.Contain($"{{\"id\":\"{PresentationSuite.InputFrameActionPack}:back\",\"held\":false,\"pressed\":true,\"released\":true,\"value\":0}}"));
            Assert.That(produced, Does.Contain($"{{\"id\":\"{PresentationSuite.InputFrameActionPack}:steer-x\",\"held\":false,\"pressed\":false,\"released\":false,\"value\":1}}"));
        });
    }


    /// <summary>
    /// The heaviest-world scene states the epic's budget for a drawn acceptance scene, allows a frame no
    /// byte, measures at least the 10,000 frames the acceptance asks for, and may go on past them until its
    /// window has held a heavy tick and a snapshot (work/m4-frame-bench/goal.md, <c>Heaviest tick</c>). A
    /// window stated as a count alone would pass on a machine whose frames outran the simulation's events.
    /// </summary>
    [Test]
    public void HeaviestWorld_StatesTheEpicsBudgetAndAWindowThatCanWaitForItsEvents()
    {
        using var presentation = new PresentationSuite();

        var scenario = ScenarioNamed(presentation, PresentationSuite.HeaviestWorldName);
        Assert.Multiple(() =>
        {
            Assert.That(scenario.Budget.Percentile99, Is.LessThanOrEqualTo(TimeSpan.FromMilliseconds(6.9)));
            Assert.That(scenario.Budget.Maximum, Is.LessThanOrEqualTo(TimeSpan.FromMilliseconds(13.9)));
            Assert.That(scenario.BytesAllowedPerTick, Is.Zero);
            Assert.That(scenario.MayAllocate, Is.False);
            Assert.That(scenario.MeasuredTicks, Is.GreaterThanOrEqualTo(10_000));
            Assert.That(scenario.MostMeasuredTicks, Is.GreaterThan(scenario.MeasuredTicks));
            Assert.That(scenario.MoreMeasuredTicksNeeded is null, Is.False);
        });
    }

    // Both scenes exist to be measured while a hundred textures arrive, and on a machine without a GPU of its
    // own the nightly's 512 frames ended with 41 to 73 of them there. They go on until all have arrived, and
    // fail by their own fault if that never happens; the owner's pass, whose window is the scene's own, is
    // over long after the last of them.
    [TestCase("presentation-acceptance:art-load")]
    [TestCase("presentation-acceptance:frame-load")]
    public void ASceneMeasuredUnderAnArtLoad_OnANightlyPass_MayWaitForAllOfItsArt(string name)
    {
        using var acceptance = new PresentationAcceptance(nightly: true);

        var scenario = acceptance.Scenarios().Single(
            scene => string.Equals(scene.Name, name, StringComparison.Ordinal));
        Assert.Multiple(() =>
        {
            Assert.That(scenario.MeasuredTicks, Is.EqualTo(512));
            Assert.That(scenario.MostMeasuredTicks, Is.GreaterThan(2 * scenario.MeasuredTicks));
            Assert.That(scenario.MoreMeasuredTicksNeeded is null, Is.False);
        });
    }

    // The eight simulation workers the goal names, counted the way the scheduler counts them, and the frame
    // thread among none of them: the host's earlier rows run two workers, and inheriting that silently is
    // what the goal's *Heaviest tick* forbids.
    [Test]
    public void HeaviestWorld_RunsTheEightWorkersCoreLoadIsMeasuredOn()
    {
        Assert.Multiple(() =>
        {
            Assert.That(HeaviestWorldLoad.Workers, Is.EqualTo(EngineSuite.CoreLoadThreads));
            Assert.That(HeaviestWorldLoad.Rate, Is.EqualTo(40));
            Assert.That(HeaviestWorldLoad.HeavyEveryTicks, Is.EqualTo(100));
            Assert.That(HeaviestWorldLoad.HeavyTickLength, Is.GreaterThanOrEqualTo(TimeSpan.FromMilliseconds(50)));
        });
    }

    /// <summary>
    /// The combined frame measures the acceptance's own scene: the full 2560 by 1440 target with every load
    /// shape at its stated size, the epic's budget, no byte allowed, and at least the 10,000 frames the
    /// acceptance asks for after a warm-up (work/m4-frame-bench/goal.md, <c>frame-load</c>). What a measured
    /// frame of it really draws is checked where a GPU is (<c>FrameLoadScenarioTests</c>); pinning the
    /// numbers here is what keeps a pass of a smaller scene from standing in for the acceptance's.
    /// </summary>
    [Test]
    public void FrameLoad_StatesTheEpicsBudgetAndTheAcceptancesOwnSceneAndWindow()
    {
        using var presentation = new PresentationSuite();

        var scenario = ScenarioNamed(presentation, PresentationSuite.FrameLoadName);
        Assert.Multiple(() =>
        {
            Assert.That(scenario.Budget.Percentile99, Is.LessThanOrEqualTo(TimeSpan.FromMilliseconds(6.9)));
            Assert.That(scenario.Budget.Maximum, Is.LessThanOrEqualTo(TimeSpan.FromMilliseconds(13.9)));
            Assert.That(scenario.BytesAllowedPerTick, Is.Zero);
            Assert.That(scenario.MeasuredTicks, Is.GreaterThanOrEqualTo(10_000));
            Assert.That(scenario.WarmUpTicks, Is.EqualTo(FrameLoad.Warmup));

            // The frames load while they draw, so the loading threads' bytes are reported and judged by no
            // rule, and the frame thread's own are judged all the same, at zero
            // (goal.md, "Loading and refill remain inside the measured proof").
            Assert.That(scenario.MayAllocate, Is.True);
            Assert.That(scenario.TickThreadMustAllocateNothing, Is.True);
            Assert.That(scenario.AllocatedOnOtherThreads is not null, Is.True);

            // The scene itself: the acceptance's target and the three load shapes at the sizes goal.md names.
            Assert.That(FrameLoad.SceneWidth, Is.EqualTo(2_560));
            Assert.That(FrameLoad.SceneHeight, Is.EqualTo(1_440));
            Assert.That(FrameLoad.SceneSprites, Is.EqualTo(100_000));
            Assert.That(FrameLoad.MeshInstancesAFrame, Is.GreaterThanOrEqualTo(10_000));
            Assert.That(TextScreen.Glyphs, Is.EqualTo(20_000));
            Assert.That(TextScreen.ChangingGlyphs, Is.EqualTo(2_000));

            // And the resource work the measured window has to contain, at the art-load scenario's own shape:
            // a hundred pack textures of 1,024 by 1,024, the merged mesh-update shape, and a refill asked for
            // on a measured frame (goal.md, "Loading and refill remain inside the measured proof").
            Assert.That(EngineSuite.ArtLoadTextures, Is.EqualTo(100));
            Assert.That(EngineSuite.ArtLoadTextureSide, Is.EqualTo(1_024));
            Assert.That(UploadRun.Count, Is.EqualTo(16));
            Assert.That(
                FrameLoad.ResourceWorkAtMeasuredFrame,
                Is.InRange(1, scenario.MeasuredTicks - 1));
        });
    }

    /// <summary>
    /// The combined scene saves a picture of what its pass drew. It is the one scene the goal asks the owner
    /// to look at by eye - the whole inventory in one frame - and <c>econ bench --pictures</c> asks each
    /// scenario for its own, so a scene that declares none leaves that folder with every row's picture but
    /// the combined one's (goal.md, *Visibility*, and "Open a saved combined-scene picture").
    /// </summary>
    [Test]
    public void FrameLoad_SavesAPictureOfWhatItsPassDrew()
    {
        using var presentation = new PresentationSuite();

        var scenario = ScenarioNamed(presentation, PresentationSuite.FrameLoadName);

        Assert.That(scenario.SavePicture is not null, Is.True);
    }

    private static BenchmarkScenario ScenarioNamed(PresentationSuite suite, string name) =>
        suite.Scenarios().Single(scenario => string.Equals(scenario.Name, name, StringComparison.Ordinal));
}

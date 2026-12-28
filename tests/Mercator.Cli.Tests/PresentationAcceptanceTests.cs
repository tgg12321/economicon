// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Mercator.Core;
using NUnit.Framework;

namespace Mercator.Cli.Tests;

/// <summary>
/// The presentation acceptance suite (<see cref="PresentationAcceptance"/>): the one entry point that runs
/// every drawn scene the epic covers, from both of the suites that declare them, over the acceptance's own
/// window. Nothing here starts a pass, so no fixture's clock or byte count is disturbed by it.
/// </summary>
// A suite holds the latest pass of its scenes, which own SDL's process-wide state, so the suites made here
// never stand beside another fixture's.
[NonParallelizable]
public class PresentationAcceptanceTests
{
    private const int UsageError = 2;

    private const int EngineError = 3;

    /// <summary>What a host that refuses to be read says, so a run that got as far as reading one says it.</summary>
    private const string TheHostWasRead = "The host of this run was read.";

    /// <summary>
    /// The whole drawn inventory the epic covers, in the order one acceptance pass runs it: the heaviest
    /// world first, then the two scenes the engine's rendering suite declares, then the presentation suite's
    /// own, the composed scene frame, the interface's own load shapes and the composed interface frame last
    /// (work/m4-frame-bench/progress.md, T5; work/m5-acceptance/progress.md, T3).
    /// </summary>
    private static readonly string[] TheDrawnInventory =
    [
        "presentation-acceptance:heaviest-world",
        "presentation-acceptance:sprites-load",
        "presentation-acceptance:art-load",
        "presentation-acceptance:mesh-load",
        "presentation-acceptance:mesh-upload",
        "presentation-acceptance:planet-load",
        "presentation-acceptance:text-load",
        "presentation-acceptance:text-load-refill",
        "presentation-acceptance:frame-load",
        "presentation-acceptance:layout-load-frame",
        "presentation-acceptance:drawn-table-load",
        "presentation-acceptance:widgets-load",
        "presentation-acceptance:typing-load",
        "presentation-acceptance:theme-switch",
        "presentation-acceptance:chart-load",
        "presentation-acceptance:bind-load",
        "presentation-acceptance:ui-frame-load",
    ];

    // The stand-in for a mod's drawn scene below, and the row the acceptance measures it under: its own pack
    // kept inside the acceptance's, so no two packs' scenes of one name share a row or a baseline.
    private const string TheCallersScene = "callerpack:floor-frame";

    private const string TheCallersAcceptanceRow = "presentation-acceptance:callerpack-floor-frame";

    // The epic's frame, which every drawn scene states: a 99th percentile of the 6.9 ms a game at 144 fps has
    // and no frame over twice it (goal.md, *Performance*).
    private static readonly TickBudget TheEpicsFrame = new(
        Median: TimeSpan.FromMilliseconds(2),
        Percentile99: TimeSpan.FromMilliseconds(6.9),
        Maximum: TimeSpan.FromMilliseconds(13.9));

    [Test]
    public void Scenarios_OfTheAcceptanceSuite_AreTheWholeDrawnInventoryOfBothSuites()
    {
        using var acceptance = new PresentationAcceptance();

        Assert.That(acceptance.Scenarios().Select(scenario => scenario.Name), Is.EqualTo(TheDrawnInventory));
    }

    // Every row of this suite but the lightest, whose times are too small for it (questions.md of
    // work/m4-frame-bench, Q17), is held to the baseline the machine stored for it: a median a tenth over or a
    // 99th percentile a quarter over fails the run (goal.md, *Owner-PC baselines*). Without this the rows
    // would report a slowdown and pass, as every other suite's rows do.
    [Test]
    public void Scenarios_OfTheAcceptanceSuite_AreEachJudgedAgainstTheirStoredBaselineButTheLightest()
    {
        using var acceptance = new PresentationAcceptance();

        Assert.That(
            acceptance.Scenarios()
                .Where(scenario => !scenario.JudgedAgainstItsBaseline)
                .Select(scenario => scenario.Name),
            Is.EqualTo(["presentation-acceptance:heaviest-world"]));
    }

    // Every row says what it was measured under, so its baseline is stored under an identity no other run
    // shares. The line itself is read after a pass, as everything else a scenario says about its pass is:
    // what is checked here is that no row goes without one (BenchmarkScenario.MeasuredUnder).
    [Test]
    public void Scenarios_OfTheAcceptanceSuite_EachSayWhatItWasMeasuredUnder()
    {
        using var acceptance = new PresentationAcceptance();

        Assert.That(acceptance.Scenarios().Select(scenario => scenario.MeasuredUnder), Has.None.Null);
    }

    // A row whose scene declares nothing of its own - the rendering suite's two, whose baselines were
    // recorded before a run's shape was part of the identity - still has the acceptance's own window and the
    // load it ran beside in its line, so it cannot share an identity with the scene's own shorter row.
    [TestCase("presentation-acceptance:sprites-load")]
    [TestCase("presentation-acceptance:art-load")]
    public void Scenarios_AnAcceptanceRowWhoseSceneDeclaresNoShape_SaysTheWindowAndTheLoadBesideIt(string row)
    {
        using var acceptance = new PresentationAcceptance();

        var shape = acceptance.Scenarios()
            .Single(scenario => string.Equals(scenario.Name, row, StringComparison.Ordinal))
            .MeasuredUnder!();

        Assert.That(
            shape,
            Is.EqualTo($"{PresentationAcceptance.MeasuredFrames} measured frames, beside the heaviest world"));
    }

    // The inventory the suite requires of a pass is the inventory it declares: a scene dropped from either
    // suite's registration leaves the acceptance short, and the pass says so rather than passing with less.
    [Test]
    public void RequiredScenes_OfTheAcceptanceSuite_AreExactlyTheScenesItDeclares()
    {
        using var acceptance = new PresentationAcceptance();

        Assert.Multiple(() =>
        {
            Assert.That(acceptance.RequiredScenes, Is.EqualTo(TheDrawnInventory));
            Assert.That(
                acceptance.Scenarios().Select(scenario => scenario.Name),
                Is.EquivalentTo(acceptance.RequiredScenes));
        });
    }

    /// <summary>
    /// Every acceptance row measures at least the 10,000 frames the acceptance asks of a drawn scene and
    /// keeps the warm-up of the scene it measures: a scene whose own loading, upload or refill lands on a
    /// frame counted from its start would miss its measured window under a longer warm-up
    /// (goal.md, "One documented presentation acceptance run covers the drawn workloads").
    /// </summary>
    [Test]
    public void Scenarios_OfTheAcceptanceSuite_MeasureTenThousandFramesAndKeepEachScenesOwnWarmUp()
    {
        using var acceptance = new PresentationAcceptance();
        var origins = EveryDeclaredScene();

        Assert.Multiple(() =>
        {
            foreach (var scenario in acceptance.Scenarios())
            {
                var origin = origins[SceneOf(scenario.Name)];
                Assert.That(scenario.MeasuredTicks, Is.GreaterThanOrEqualTo(10_000), scenario.Name);
                Assert.That(scenario.WarmUpTicks, Is.EqualTo(origin.WarmUpTicks), scenario.Name);
            }
        });
    }

    /// <summary>
    /// A nightly pass measures every row over the nightly window, whether the scene's own window is longer or
    /// shorter, and keeps each scene's own warm-up: the machines the nightly runs on have no GPU and cannot
    /// draw the owner's window in a night (<see cref="PresentationAcceptance.NightlyFrames"/>). Nothing else
    /// about a scene moves, so a row whose work shrank with its window would fail here.
    /// </summary>
    [Test]
    public void Scenarios_OfANightlyAcceptancePass_MeasureTheNightlyWindowAndKeepEachScenesOwnWarmUp()
    {
        using var acceptance = new PresentationAcceptance(nightly: true);
        var origins = EveryDeclaredScene();

        Assert.Multiple(() =>
        {
            foreach (var scenario in acceptance.Scenarios())
            {
                var origin = origins[SceneOf(scenario.Name)];
                Assert.That(
                    scenario.MeasuredTicks,
                    Is.EqualTo(PresentationAcceptance.NightlyFrames),
                    scenario.Name);
                Assert.That(scenario.WarmUpTicks, Is.EqualTo(origin.WarmUpTicks), scenario.Name);
                Assert.That(scenario.JudgedAgainstItsBaseline, Is.True, scenario.Name);
            }
        });
    }

    /// <summary>
    /// A nightly row says the window it measured, so the baseline it is stored under is never the one the
    /// owner's own longer window recorded. Without the frame count on the line the two passes of one scene
    /// would share an identity and a nightly run would read the owner's numbers as its own history. The rows
    /// read here are the two whose scene declares no shape of its own, because every other scene reads its
    /// device for its own part of the line and has none until a pass has run.
    /// </summary>
    [TestCase("presentation-acceptance:sprites-load")]
    [TestCase("presentation-acceptance:art-load")]
    public void Scenarios_OfANightlyAcceptancePass_SayTheNightlyWindowInWhatTheyWereMeasuredUnder(string row)
    {
        using var acceptance = new PresentationAcceptance(nightly: true);

        var shape = acceptance.Scenarios()
            .Single(scenario => string.Equals(scenario.Name, row, StringComparison.Ordinal))
            .MeasuredUnder!();

        Assert.That(
            shape,
            Is.EqualTo($"{PresentationAcceptance.NightlyFrames} measured frames, beside the heaviest world"));
    }

    // Every drawn scene of the inventory draws into the acceptance's own target, 2,560 by 1,440 offscreen,
    // which is each scene's own and not something the acceptance changes: the mesh field reaches it from its
    // hundred columns and rows (goal.md, *Performance*).
    [Test]
    public void TheDrawnInventory_DrawsIntoTheAcceptancesOwnTarget()
    {
        using var meshField = new MeshField(100, 100);

        Assert.Multiple(() =>
        {
            Assert.That((SpritesLoad.SceneWidth, SpritesLoad.SceneHeight), Is.EqualTo((2_560, 1_440)));
            Assert.That((TextLoad.SceneWidth, TextLoad.SceneHeight), Is.EqualTo((2_560, 1_440)));
            Assert.That((FrameLoad.SceneWidth, FrameLoad.SceneHeight), Is.EqualTo((2_560, 1_440)));
            Assert.That((meshField.Width, meshField.Height), Is.EqualTo((2_560, 1_440)));
            Assert.That((PlanetLoad.SceneWidth, PlanetLoad.SceneHeight), Is.EqualTo((2_560, 1_440)));
        });
    }

    /// <summary>
    /// Every acceptance row is held to the epic's frame and to the scene's own limits at once: a 99th
    /// percentile of the 6.9 ms frame a game at 144 fps has, a maximum of twice it, and whatever stricter
    /// figure the scene already states (goal.md, *Performance*). A budget may be tightened from evidence and
    /// never loosened, so no acceptance row may be looser than the row it measures.
    /// </summary>
    [Test]
    public void Scenarios_OfTheAcceptanceSuite_AreNoLooserThanTheirSceneAndWithinTheEpicsFrame()
    {
        using var acceptance = new PresentationAcceptance();
        var origins = EveryDeclaredScene();

        Assert.Multiple(() =>
        {
            foreach (var scenario in acceptance.Scenarios())
            {
                var origin = origins[SceneOf(scenario.Name)];
                Assert.That(scenario.Budget.Median, Is.LessThanOrEqualTo(origin.Budget.Median), scenario.Name);
                Assert.That(
                    scenario.Budget.Percentile99,
                    Is.LessThanOrEqualTo(TimeSpan.FromMilliseconds(6.9)),
                    scenario.Name);
                Assert.That(
                    scenario.Budget.Maximum,
                    Is.LessThanOrEqualTo(TimeSpan.FromMilliseconds(13.9)),
                    scenario.Name);
                Assert.That(
                    scenario.BytesAllowedPerTick, Is.EqualTo(origin.BytesAllowedPerTick), scenario.Name);
                Assert.That(scenario.MayAllocate, Is.EqualTo(origin.MayAllocate), scenario.Name);
                Assert.That(
                    scenario.TickThreadMustAllocateNothing,
                    Is.EqualTo(origin.TickThreadMustAllocateNothing),
                    scenario.Name);
            }
        });
    }

    /// <summary>
    /// Every acceptance row is judged by the world turning beside it as well as by itself: the load shapes
    /// state no faults of their own, and their acceptance rows state some all the same. A row that stated
    /// none would pass on frames measured beside a world that had stopped turning, which is not the
    /// acceptance's load at all.
    /// </summary>
    [Test]
    public void Scenarios_OfTheAcceptanceSuite_StateFaultsEvenWhereTheirSceneStatesNone()
    {
        using var acceptance = new PresentationAcceptance();
        var origins = EveryDeclaredScene();
        var scenesThatStateNone = origins
            .Where(scene => scene.Value.Faults is null)
            .Select(scene => scene.Key)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Multiple(() =>
        {
            Assert.That(
                scenesThatStateNone,
                Has.Member("mesh-load").And.Member("text-load").And.Member("sprites-load"),
                "the load shapes state no faults of their own, which is what makes this test bite.");
            foreach (var scenario in acceptance.Scenarios())
            {
                Assert.That((object?)scenario.Faults, Is.Not.Null, scenario.Name);
            }
        });
    }

    // The acceptance measures the scenes the suites declare and replaces none of them: every existing
    // scenario name is still there under its own suite, with its own window, and its own command still runs
    // it (goal.md, "Preserve existing scenario names and individual commands where possible").
    [Test]
    public void Scenarios_OfTheAcceptanceSuite_LeaveEveryExistingSceneUnderItsOwnName()
    {
        using var presentation = new PresentationSuite();
        using var engine = new EngineSuite();

        Assert.Multiple(() =>
        {
            Assert.That(
                engine.Scenarios().Select(scenario => scenario.Name),
                Has.Member(EngineSuite.SpritesLoadName).And.Member(EngineSuite.ArtLoadName));
            Assert.That(
                presentation.Scenarios().Select(scenario => scenario.Name),
                Has.Member(PresentationSuite.FrameLoadName).And.Member(PresentationSuite.HeaviestWorldName));
            Assert.That(
                engine.Scenarios().Concat(presentation.Scenarios()).Select(scenario => scenario.Name),
                Has.None.StartsWith($"{PresentationAcceptance.Name}:"));
        });
    }

    /// <summary>
    /// A run that would leave a required scene out measures nothing and exits nonzero naming it: the goal
    /// asks for one entry point that runs the complete inventory with no omissions, so a narrowed pass is not
    /// an acceptance run. Narrowing is what <c>--only</c> does here; a scene dropped from either suite's
    /// registration goes missing the same way and is named the same way.
    /// </summary>
    [Test]
    public void Bench_TheAcceptanceWithASceneLeftOut_MeasuresNothingAndExitsNamingTheMissingScenes()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", PresentationAcceptance.Name, "--only", "presentation-acceptance:frame-load"],
            output,
            error,
            new StandingClock());

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error.ToString(), Does.Contain("presentation-acceptance:heaviest-world"));
            Assert.That(error.ToString(), Does.Contain("presentation-acceptance:sprites-load"));
            Assert.That(error.ToString(), Does.Contain("Nothing was measured"));
            Assert.That(error.ToString(), Does.Not.Contain("presentation-acceptance:frame-load:"));
            Assert.That(output.ToString(), Is.Empty);
        });
    }

    /// <summary>
    /// A child measuring one scene for a parent that is measuring every one of them is not a narrowed
    /// acceptance run: the parent has already been held to the whole inventory, so the rule stands down and
    /// the run goes on to read the host it would measure on (goal.md, <c>Done when</c>, item 1). The host
    /// here refuses to be read, which is how the test tells a run that got past the rule from one the rule
    /// stopped: the rule is checked before anything reads a host.
    /// </summary>
    [Test]
    public void Bench_TheAcceptanceForASuiteRunWithOneScene_IsNotRefusedAndGoesOnToReadTheHost()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = BenchSuites.Bench(
            [
                PresentationAcceptance.Name, "--for-a-suite-run", "--only",
                $"{PresentationAcceptance.Name}:frame-load",
            ],
            output,
            error,
            new StandingClock(),
            static () => throw new InvalidOperationException(TheHostWasRead),
            []);

        Assert.Multiple(() =>
        {
            Assert.That(error.ToString(), Does.Not.Contain("is not an acceptance run"));
            Assert.That(error.ToString(), Does.Contain(TheHostWasRead));
            Assert.That(exitCode, Is.EqualTo(EngineError));
            Assert.That(output.ToString(), Is.Empty);
        });
    }

    /// <summary>
    /// A paused host row cannot stand in for the active heaviest-world proof: the acceptance requires the
    /// heaviest world itself, and the host rows - the paused one among them - are none of its inventory. The
    /// epic's own words: "A paused host row does not replace the active heaviest-world proof."
    /// </summary>
    [Test]
    public void Bench_TheAcceptanceWithThePausedHostRowInstead_StillMissesTheHeaviestWorld()
    {
        using var presentation = new PresentationSuite();
        using var presentationAcceptance = new PresentationAcceptance();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", PresentationAcceptance.Name, "--only", "presentation-acceptance:host-paused"],
            output,
            error,
            new StandingClock());

        Assert.Multiple(() =>
        {
            // The paused host row exists, under its own suite, with its own command - and is no scene of the
            // acceptance, so asking for it there is a scenario this suite does not know.
            Assert.That(
                presentation.Scenarios().Select(scenario => scenario.Name),
                Has.Member("presentation:host-paused"));
            Assert.That(
                presentationAcceptance.RequiredScenes,
                Has.Member("presentation-acceptance:heaviest-world")
                    .And.None.Contain("host-paused"));
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error.ToString(), Does.Contain("presentation-acceptance:heaviest-world"));
            Assert.That(output.ToString(), Is.Empty);
        });
    }

    /// <summary>
    /// What <c>econ bench --json</c> carries for every scene of an acceptance pass: its three times, its
    /// hitch count and the exact bytes a frame allocated, beside the window it was measured over, the budget
    /// it was judged by, the identity its baseline is stored under on this machine, and the build the
    /// numbers were measured on (goal.md, <c>Visibility</c>). A drawn scene's own dimensions, variant,
    /// backend, GPU and queue depth are in the object the scene itself reports
    /// (<c>FrameLoad.Report</c>); what is checked here is what the verb carries for every row of any suite.
    /// </summary>
    [Test]
    public void BenchJson_AnAcceptancePass_ReportsEachScenesWindowItsPolicyItsBaselineIdentityAndTheBuild()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");
        var row = $"{PresentationAcceptance.Name}:mesh-load";

        var (exitCode, output, error) = TestBench.Run(
            ["bench", PresentationAcceptance.Name, "--baselines", path, "--json"],
            clock => [TestBench.FiftyMicrosecondTicks(clock, row)]);

        using var report = JsonDocument.Parse(output);
        var scenario = report.RootElement.GetProperty("scenarios")[0];
        var judged = scenario.GetProperty("judged");
        var build = report.RootElement.GetProperty("build");
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.Not.EqualTo(2), error);
            Assert.That(scenario.GetProperty("scenario").GetString(), Is.EqualTo(row));
            Assert.That(scenario.GetProperty("medianNanoseconds").GetInt64(), Is.EqualTo(50_000));
            Assert.That(scenario.GetProperty("percentile99Nanoseconds").GetInt64(), Is.EqualTo(50_000));
            Assert.That(scenario.GetProperty("maximumNanoseconds").GetInt64(), Is.EqualTo(50_000));
            Assert.That(scenario.GetProperty("hitches").GetInt32(), Is.Zero);
            Assert.That(scenario.GetProperty("allocatedBytes").GetInt64(), Is.Zero);

            // The window and the policy.
            Assert.That(judged.GetProperty("warmUpTicks").GetInt32(), Is.EqualTo(TestBench.WarmUpTicks));
            Assert.That(judged.GetProperty("measuredTicks").GetInt32(), Is.EqualTo(TestBench.MeasuredTicks));
            Assert.That(judged.GetProperty("mostMeasuredTicks").GetInt32(), Is.EqualTo(TestBench.MeasuredTicks));
            Assert.That(
                judged.GetProperty("budgetMaximumNanoseconds").GetInt64(),
                Is.EqualTo((long)TestBench.Budget.Maximum.TotalMilliseconds * 1_000_000));
            Assert.That(
                judged.GetProperty("baselineIdentity").GetString(),
                Is.EqualTo($"{row} on {TestBench.Machine}"));
            Assert.That(judged.GetProperty("aBaselineDifferenceFailsTheRun").GetBoolean(), Is.False);

            // The build the numbers were measured on.
            Assert.That(build.GetProperty("engine").GetString(), Is.EqualTo(EngineInfo.Name));
            Assert.That(
                build.GetProperty("contractVersion").GetInt32(), Is.EqualTo(EngineInfo.ContractVersion));
            Assert.That(
                build.GetProperty("simulationVersion").GetInt32(), Is.EqualTo(EngineInfo.SimulationVersion));
            Assert.That(build.GetProperty("runtime").GetString(), Is.Not.Empty);
            Assert.That(build.GetProperty("aheadOfTime").GetBoolean(), Is.False);
        });
    }

    /// <summary>
    /// The acceptance measures the drawn scenes its caller handed in beside the engine's own, in the pack of
    /// the suite and after the engine's rows: a mod's drawn scene reaches this inventory the way a mod's
    /// scenario reaches <c>econ bench</c>, handed in-process until the mod loader exists
    /// (<see cref="Program.Run(string[], TextWriter, TextWriter, TimeProvider, IReadOnlyList{BenchmarkScenario})"/>;
    /// goal.md, "A caller hands the mod's registration in-process"). Its own pack stays inside the row's
    /// name, so two packs' scenes of one name cannot collide and a reader sees whose scene a row measured.
    /// </summary>
    [Test]
    public void Scenarios_OfTheAcceptanceHandedACallersScene_MeasureItAfterTheEnginesOwnUnderItsOwnPack()
    {
        using var acceptance = new PresentationAcceptance(drawnScenesFromTheCaller: [ACallersDrawnScene()]);

        Assert.That(
            acceptance.Scenarios().Select(scenario => scenario.Name),
            Is.EqualTo(TheDrawnInventory.Append(TheCallersAcceptanceRow)));
    }

    /// <summary>
    /// A caller's scene is measured under the acceptance's own window, budget and load like every other row:
    /// the acceptance's frames, the scene's own warm-up, the heaviest world turning beside it with its
    /// troubles failing the row, and the row judged against the baseline stored for it. Without this a mod's
    /// scene would sit in the inventory measured as its own suite measures it, which is not the acceptance.
    /// </summary>
    [Test]
    public void Scenarios_ACallersSceneInTheAcceptance_IsMeasuredAtTheAcceptancesWindowBesideTheHeaviestWorld()
    {
        var declared = ACallersDrawnScene();
        using var acceptance = new PresentationAcceptance(drawnScenesFromTheCaller: [declared]);

        var row = acceptance.Scenarios().Single(scenario =>
            string.Equals(scenario.Name, TheCallersAcceptanceRow, StringComparison.Ordinal));

        Assert.Multiple(() =>
        {
            Assert.That(row.MeasuredTicks, Is.EqualTo(PresentationAcceptance.MeasuredFrames));
            Assert.That(row.WarmUpTicks, Is.EqualTo(declared.WarmUpTicks));
            Assert.That(row.JudgedAgainstItsBaseline, Is.True);
            Assert.That((object?)row.Faults, Is.Not.Null, "the world beside it fails the row");
            Assert.That(
                row.MeasuredUnder!(),
                Does.Contain($"{PresentationAcceptance.MeasuredFrames} measured frames")
                    .And.Contain("beside the heaviest world"));
        });
    }

    /// <summary>
    /// A caller's scene is one of the scenes the pass must measure: a run that would leave it out measures
    /// nothing and exits nonzero naming it, exactly as it does for a scene of the engine's own. Without the
    /// requirement a pass could report the engine's eight rows and call itself an acceptance while the mod's
    /// scene went unmeasured (goal.md, "runs the complete inventory without omissions").
    /// </summary>
    [Test]
    public void Bench_TheAcceptanceWithACallersSceneLeftOut_MeasuresNothingAndExitsNamingIt()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", PresentationAcceptance.Name, .. TheDrawnInventory.SelectMany(row => new[] { "--only", row })],
            output,
            error,
            new StandingClock(),
            [ACallersDrawnScene()]);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error.ToString(), Does.Contain(TheCallersAcceptanceRow));
            Assert.That(error.ToString(), Does.Contain("Nothing was measured"));
            Assert.That(output.ToString(), Is.Empty);
        });
    }

    // A stand-in for a mod's drawn scene: a scenario of a pack of its own, declared through the public
    // contract alone, which is all the acceptance knows of a caller's scene. Nothing of it runs here: no pass
    // of this file's suites starts.
    private static BenchmarkScenario ACallersDrawnScene() =>
        new(TheCallersScene, warmUpTicks: 8, measuredTicks: 16, TheEpicsFrame, _ => _ => { });

    // Every scene either suite declares, by the name after its own pack, so an acceptance row can be read
    // against the row it measures.
    private static Dictionary<string, BenchmarkScenario> EveryDeclaredScene()
    {
        using var presentation = new PresentationSuite();
        using var engine = new EngineSuite();

        return engine.Scenarios()
            .Concat(presentation.Scenarios())
            .ToDictionary(scenario => SceneOf(scenario.Name), StringComparer.Ordinal);
    }

    private static string SceneOf(string name) => name[(name.IndexOf(':', StringComparison.Ordinal) + 1)..];
}

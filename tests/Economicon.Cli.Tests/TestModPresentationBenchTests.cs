// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;
using TestMod.Presentation;

namespace Economicon.Cli.Tests;

/// <summary>
/// The stand-in presentation mod's own drawn benchmark (testmods/TestMod.Presentation), handed to
/// <c>econ bench</c> in-process the way the mod's tick scenarios are: the mod declares the scene through the
/// public <see cref="BenchmarkScenario"/> contract, draws it through the engine's public host and renderer,
/// reads its own publication inside the frame, and is measured, reported and judged against a baseline of its
/// own name. No engine file names this mod (work/m4-frame-bench/goal.md, <c>A presentation mod supplies its
/// own benchmark</c>). Nothing here draws, so it runs on every system; the passes that do are
/// TestModPresentationBenchPassTests, beside the engine's own drawn scenes.
/// </summary>
public class TestModPresentationBenchTests
{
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
}

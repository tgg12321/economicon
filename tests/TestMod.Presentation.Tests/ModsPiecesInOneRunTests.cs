// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Content.Tests;
using Economicon.Render;
using NUnit.Framework;

namespace TestMod.Presentation.Tests;

/// <summary>
/// Every piece of the stand-in presentation mod working together in one run (goal.md, <i>A mod end to
/// end</i>): the generated view model over the store the mod's simulation side publishes, the widget kind
/// the mod registered in code and a layout file of its own pack names by ID, the screen that pack declares
/// over that view model, the style class the mod's own theme gives that kind, the panel the mod declares on
/// the engine's development tools, and the drawn scene the mod hands <c>econ bench</c>. Each piece has tests
/// of its own; what this adds is that one game holds all of them at once, with both of its screens read and
/// driven by widget ID through the control API alone.
/// </summary>
// The mod's drawn scene owns a window and a GPU device, and SDL allows one application a process, so this
// never runs beside another fixture that draws.
[NonParallelizable]
public class ModsPiecesInOneRunTests
{
    /// <summary>The warmth the mod's own pack says the bar on its screen is full at.</summary>
    private const long TheWarmthItIsFullAt = 20;

    /// <summary>A tool of the engine's own, which the mod's panel sits in the strip beside.</summary>
    private const string AToolOfTheEngines = "economicon.devtools:profiler";

    /// <summary>The ink the mod's own theme gives its kind, and the ink its style class gives it.</summary>
    private static readonly Rgba TheTrack = new(0x20, 0x20, 0x20, 0xFF);

    private static readonly Rgba TheClassesFill = new(0xE0, 0x4B, 0x2B, 0xFF);

    /// <summary>The ink the style under the class would have filled it in, which no quad may carry.</summary>
    private static readonly Rgba TheStylesFill = new(0x3A, 0x4E, 0x6C, 0xFF);

    /// <summary>The 99th percentile the epic allows a drawn frame, which the mod's scene declares for itself.</summary>
    private static readonly TimeSpan TheEpicsPercentile99 = TimeSpan.FromMilliseconds(6.9);

    /// <summary>
    /// What <c>econ bench</c> says of any scene on a machine that has recorded no baseline for it, and the
    /// code it leaves then: the one line this run's report carries and the one reason it is not zero.
    /// </summary>
    private const string TheOnlyLineAFreshMachineGets =
        "testmod:floor-frame: the baseline for this machine is missing, so nothing says whether it got "
        + "slower. Record it on a quiet machine.";

    private const int ExitCodeOfAMissingBaseline = 1;

    /// <summary>
    /// One run with all six pieces in it. The screens are driven by widget ID through the control methods a
    /// game's program hands its own screens to, and the mod's drawn scene is measured after that run has
    /// closed, because <c>econ bench</c> opens a window and a GPU device of its own.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void TheModsPieces_InOneRun_WorkTogetherAndAreDrivenByWidgetId()
    {
        TheModsScreenAndItsPanel();
        TheModsDrawnSceneInABenchReport();
    }

    private static void TheModsScreenAndItsPanel()
    {
        using var run = new ModsPiecesInOneRun();

        // The mod's own screen as an agent reads it: its widgets under the IDs its own pack wrote, the bar of
        // the kind the mod registered in code, and the two widgets the pack bound to the mod's view model by
        // name, showing the publication the mod's simulation side handed over.
        using var screen = JsonDocument.Parse(run.Ask("ui:tree"));
        var widgets = ModsPiecesInOneRun.WidgetsOf(screen);
        var bar = ModsPiecesInOneRun.Widget(widgets, ModsPiecesInOneRun.TheBar);
        TestContext.Out.WriteLine(ModsPiecesInOneRun.Widget(widgets, ModsPiecesInOneRun.TakenAt).ToString());
        TestContext.Out.WriteLine(ModsPiecesInOneRun.Widget(widgets, ModsPiecesInOneRun.TheCells).ToString());
        TestContext.Out.WriteLine(bar.ToString());
        Assert.Multiple(() =>
        {
            Assert.That(
                bar.GetProperty("kind").GetString(),
                Is.EqualTo(WarmthBarType.Kind.ToString()),
                "the widget kind the mod registered of its own, named by ID in its own layout file");
            Assert.That(
                bar.GetProperty("state").GetProperty("warmest").GetInt64(),
                Is.EqualTo(TheWarmthItIsFullAt),
                "full at the warmth its own def type carries");
            Assert.That(
                ModsPiecesInOneRun.Widget(widgets, ModsPiecesInOneRun.TakenAt).GetProperty("text").GetString(),
                Is.EqualTo(run.Readings.Tick.ToString(CultureInfo.InvariantCulture)),
                "the tick the mod's generated view model was filled from, bound to a label by name");
            Assert.That(
                ModsPiecesInOneRun.Widget(widgets, ModsPiecesInOneRun.TheCells)
                    .GetProperty("state").GetProperty("rowCount").GetInt64(),
                Is.EqualTo(FloorModule.Width * FloorModule.Height),
                "and a row of the table for every cell the store the mod's module publishes holds");
        });

        // Driven by ID: the click goes through the tree's own hit testing, and the kind the mod wrote answers
        // it with the warmth the place of the click reads as.
        using var clicked = JsonDocument.Parse(
            run.Ask("ui:click", $$"""{"widget":"{{ModsPiecesInOneRun.TheBar}}"}"""));
        using var warmed = JsonDocument.Parse(run.Ask("ui:tree"));
        var inks = run.Drawn.Quads.ToArray().Select(quad => quad.Tint).ToArray();
        TestContext.Out.WriteLine(string.Join(", ", inks.Distinct()));
        Assert.Multiple(() =>
        {
            Assert.That(clicked.RootElement.GetProperty("refusal").GetString(), Is.EqualTo("none"));
            Assert.That(
                ModsPiecesInOneRun.Widget(
                    ModsPiecesInOneRun.WidgetsOf(warmed), ModsPiecesInOneRun.TheBar)
                    .GetProperty("state").GetProperty("warmth").GetInt64(),
                Is.GreaterThan(0),
                "the warmth the click left the bar at, read off the tree with no picture of it");

            // The style class the mod's own theme declares over its own kind: the frame fills the bar in the
            // class's ink and keeps the track the style under it gave, which is what a class means.
            Assert.That(inks, Has.Member(TheClassesFill), "the fill the mod's style class asks for");
            Assert.That(inks, Has.Member(TheTrack), "over the track the style under that class gave it");
            Assert.That(inks, Has.None.EqualTo(TheStylesFill), "and never the fill of the style alone");
        });

        // The mod's own panel in the engine's development tools, over the very same run: a column, a heading
        // and a widget of the mod's own kind, each declared in the mod's own pack, read and driven through
        // the same control methods the screen above was.
        run.OpenTheTools();
        using var tools = JsonDocument.Parse(run.Ask("ui:tree"));
        var inTheTools = ModsPiecesInOneRun.WidgetsOf(tools);
        using var clickedInTheTools = JsonDocument.Parse(
            run.Ask("ui:click", $$"""{"widget":"{{ModsPiecesInOneRun.ThePanelsBar}}"}"""));
        using var warmedInTheTools = JsonDocument.Parse(run.Ask("ui:tree"));
        Assert.Multiple(() =>
        {
            Assert.That(
                inTheTools.Select(widget => widget.GetProperty("id").GetString()),
                Is.SupersetOf(
                    new[] { ModsPiecesInOneRun.ThePanel, ModsPiecesInOneRun.ThePanelsBar, AToolOfTheEngines }),
                "the mod's panel under its own IDs, beside the tools the engine's own pack declared");
            Assert.That(
                ModsPiecesInOneRun.Widget(inTheTools, ModsPiecesInOneRun.ThePanel)
                    .GetProperty("bounds").GetProperty("width").GetInt32(),
                Is.GreaterThan(0),
                "laid out in the strip the engine's tools sit in");
            Assert.That(clickedInTheTools.RootElement.GetProperty("refusal").GetString(), Is.EqualTo("none"));
            Assert.That(
                ModsPiecesInOneRun.Widget(
                    ModsPiecesInOneRun.WidgetsOf(warmedInTheTools), ModsPiecesInOneRun.ThePanelsBar)
                    .GetProperty("state").GetProperty("warmth").GetInt64(),
                Is.GreaterThan(0),
                "and its own kind answering a click by ID there too");
        });
    }

    // The machine this report is written for: this one, with the optimizer check left out. A test binary is
    // built without optimization, which econ refuses to measure on; nothing of the speed of these frames is
    // claimed here, because the clock the pass reads stands still.
    private static Economicon.Cli.BenchmarkHost TheHostOfThisRun() =>
        new(
            Economicon.Cli.Machine.OfThisProcess(),
            Economicon.Cli.AllowedProcessors.OfThisProcess(),
            UnoptimisedAssembly: null);

    // The sixth piece: the drawn scene the mod declares, handed to econ bench in-process the way the mod's
    // own bench program hands it in, and reported under the mod's own name. The clock stands still, so every
    // frame reads as no time at all and nothing here is judged on the speed of the machine the tests run on,
    // as the engine's own drawn scenes are not; what a pass really costs is measured by econ bench itself.
    private static void TheModsDrawnSceneInABenchReport()
    {
        using var folder = TestFolder.Create();

        var (exitCode, written) = TheModsSceneMeasuredInto(Path.Combine(folder.Path, "baselines.jsonl"));

        using var report = JsonDocument.Parse(written);
        var scene = report.RootElement.GetProperty("scenarios").EnumerateArray().Single();
        TestContext.Out.WriteLine(scene.GetProperty("judged").ToString());
        Assert.Multiple(() =>
        {
            Assert.That(scene.GetProperty("scenario").GetString(), Is.EqualTo(FloorBenchmark.ScenarioName));
            Assert.That(
                scene.GetProperty("judged").GetProperty("baselineIdentity").GetString(),
                Does.StartWith(FloorBenchmark.ScenarioName),
                "read against a baseline of the mod's own scene and not of an engine row beside it");
            Assert.That(
                scene.GetProperty("judged").GetProperty("budgetPercentile99Nanoseconds").GetInt64(),
                Is.EqualTo(TheEpicsPercentile99.TotalNanoseconds),
                "and against the budget the mod's own scene declares");
            Assert.That(
                scene.GetProperty("allocatedBytes").GetInt64(),
                Is.Zero,
                "a measured frame of the mod's floor allocates nothing");
            Assert.That(
                scene.GetProperty("lastTick").GetProperty("cellsDrawn").GetInt32(),
                Is.EqualTo(FloorBenchmark.Cells),
                "every measured frame drew the whole floor the mod's own publication carried");

            // Nothing of the scene itself is held against it: the one line the report carries is that this
            // machine has no recorded baseline for it, which a run on the owner's own quiet PC records
            // (goal.md, Performance) and which every engine scene gets on a machine that has none either.
            Assert.That(
                scene.GetProperty("failures").EnumerateArray().Select(line => line.GetString()).ToArray(),
                Is.EqualTo(new[] { TheOnlyLineAFreshMachineGets }));
            Assert.That(exitCode, Is.EqualTo(ExitCodeOfAMissingBaseline));
        });
    }

    // One pass of the mod's scene through econ bench, into a baseline file of this test's own, which holds
    // none: what this test asks of the report is the mod's own row and not this machine's speed.
    private static (int ExitCode, string Written) TheModsSceneMeasuredInto(string baselines)
    {
        using var mod = new FloorBenchmark();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Economicon.Cli.Program.Run(
            ["bench", "testmod", "--json", "--baselines", baselines],
            output,
            error,
            new AClockThatStandsStill(),
            TheHostOfThisRun,
            mod.Scenario());

        Assert.That(output.ToString(), Is.Not.Empty, $"exit {exitCode}: {error}");
        return (exitCode, output.ToString());
    }
}

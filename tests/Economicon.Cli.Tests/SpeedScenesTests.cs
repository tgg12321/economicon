// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The one command that measures every speed scene of the developer tools, the sample game and the report
/// flow (<c>econ bench speed-scenes</c>): the inventory it runs, the passes it asks <c>econ bench</c> for,
/// and what it leaves behind. Each pass is driven here over short versions of its own scenes - the real scene names,
/// measured through the real verb on a fake clock (<see cref="TestBench"/>) - so what the command does with a
/// pass is tested without a GPU, a quiet PC or a wall clock (work/tool-speed-scenes/plan.json, T8).
/// </summary>
public class SpeedScenesTests
{
    // A scene whose short version is given ticks far over the rig's budget, so its result is a miss and not a
    // report nothing failed in. Every other short scene is given a baseline of its own measurement below, so
    // this is the one scene of a short pass that misses anything.
    private const string TheSceneThatMissesItsLimit = PresentationSuite.DevToolsInspectorName;

    // What a short scene of this rig measures for each of its three times (TestBench.FiftyMicrosecondTicks),
    // which is what a baseline is recorded at so the pass is read against a baseline it is exactly at.
    private const long ShortSceneNanoseconds = 50_000;

    private string _folder = null!;
    private string _baselines = null!;

    [SetUp]
    public void RecordABaselineForEveryShortScene()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"economicon-scenes-{Guid.NewGuid():N}");
        _baselines = Path.Combine(_folder, "baselines.jsonl");
        Directory.CreateDirectory(_folder);

        var baselines = BaselineFile.ReadFrom(_baselines);
        var measured = new ScenarioBaseline(
            ShortSceneNanoseconds, ShortSceneNanoseconds, ShortSceneNanoseconds);
        foreach (var scene in TheGoalsScenes)
        {
            baselines.Record(TestBench.Machine, scene, measured);
        }
    }

    [TearDown]
    public void RemoveTheFolder() => Directory.Delete(_folder, recursive: true);

    /// <summary>
    /// The inventory holds every scene this goal added, each under the suite that declares it: a scene added
    /// to a suite and left out of the command would never be measured by the one command the goal asks for.
    /// </summary>
    [Test]
    public void Passes_OfTheSpeedScenes_HoldEverySceneTheGoalAdded()
    {
        var scenes = SpeedScenes.Passes.SelectMany(pass => pass.Scenes);

        Assert.That(scenes, Is.EqualTo(TheGoalsScenes));
    }

    /// <summary>
    /// Every scene of the inventory is a scenario its suite really declares, so a renamed row cannot leave
    /// the command asking for a scene that no longer exists.
    /// </summary>
    [Test]
    public void Passes_OfTheSpeedScenes_NameOnlyScenariosTheirSuitesDeclare()
    {
        var declared = TheScenariosOfTheSuites();

        Assert.That(SpeedScenes.Passes.SelectMany(pass => pass.Scenes), Is.SubsetOf(declared));
    }

    /// <summary>
    /// The scene whose cost is read against another scene's pass is measured after that scene and in the
    /// same pass: its limit says nothing at all when that scene did not run before it there
    /// (<see cref="AddedCost"/>), which is why the command runs passes of scenes and not one scene at a time.
    /// </summary>
    [Test]
    public void Passes_OfTheSceneWhoseCostIsReadAgainstAnother_HoldBothInOneOfThem()
    {
        var pass = SpeedScenes.Passes.Single(
            pass => pass.Scenes.Contains(PresentationSuite.DevToolsConsoleName, StringComparer.Ordinal));

        Assert.That(
            pass.Scenes.IndexOf(PresentationSuite.DevToolsConsoleClosedName),
            Is.LessThan(pass.Scenes.IndexOf(PresentationSuite.DevToolsConsoleName)));
    }

    /// <summary>
    /// A pass asks <c>econ bench</c> for its suite, for a JSON report, and for each of its scenes by name,
    /// with whatever else that pass needs: the report flow's acceptance asks for a visible window, which is
    /// why that scene is a pass of its own.
    /// </summary>
    [Test]
    public void Arguments_OfAPass_AskBenchForItsSuiteEverySceneOfItAndWhateverElseItNeeds()
    {
        var reportFlow = SpeedScenes.Passes.Single(
            pass => pass.Scenes.Contains(PresentationSuite.MomentReportName, StringComparer.Ordinal));

        Assert.That(
            reportFlow.BenchArguments(),
            Is.EqualTo(new[]
            {
                "bench", PresentationSuite.Name, "--json", "--visible-window",
                "--only", PresentationSuite.MomentReportName,
            }));
    }

    /// <summary>
    /// Whatever the run is asked for is asked of every pass, so one command records a run of every scene
    /// (<c>--record</c>) and reads whatever baselines it is given. The two options that would leave the
    /// inventory short or judge this build against another one are refused instead of quietly handed on, so
    /// a run that measured fewer than every scene cannot be mistaken for this command's answer.
    /// </summary>
    [Test]
    public void Bench_TheSpeedScenesAskedForOneSceneOnly_IsRefusedAndMeasuresNothing()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", SpeedScenesRun.Name, "--only", PresentationSuite.TreeReadName], output, error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(2));
            Assert.That(error.ToString(), Does.Contain("--only"));
            Assert.That(output.ToString(), Is.Empty);
        });
    }

    /// <summary>
    /// The command leaves a result for every scene it ran, in the order it ran them, and the result says
    /// whether every limit that scene names held.
    /// </summary>
    [Test]
    public void Measured_OverShortVersionsOfTheScenes_LeavesAResultForEveryScene()
    {
        using var text = new StringWriter();

        var report = SpeedScenesRun.Measured(SpeedScenes.Passes, ShortVersionOfThePass, text);

        Assert.That(report.Scenes.Select(scene => scene.Scene), Is.EqualTo(TheGoalsScenes));
    }

    /// <summary>
    /// A scene that misses a limit is reported as a miss and the scenes after it are measured all the same:
    /// one missed limit in a window of the owner's must not cost the measurements of every scene behind it.
    /// </summary>
    [Test]
    public void Measured_WhenASceneMissesALimit_LeavesAResultForTheScenesAfterItToo()
    {
        using var text = new StringWriter();

        var report = SpeedScenesRun.Measured(SpeedScenes.Passes, ShortVersionOfThePass, text);

        var missed = report.Scenes.Single(
            scene => string.Equals(scene.Scene, TheSceneThatMissesItsLimit, StringComparison.Ordinal));
        Assert.Multiple(() =>
        {
            Assert.That(missed.Passed, Is.False);
            Assert.That(missed.Measured!.Failures, Is.Not.Empty);
            Assert.That(report.Scenes, Has.Count.EqualTo(TheGoalsScenes.Length));
            Assert.That(report.Missed, Is.EqualTo(1));
            Assert.That(report.Passed, Is.EqualTo(TheGoalsScenes.Length - 1));
            Assert.That(report.TheExitCode, Is.EqualTo(1));
        });
    }

    /// <summary>
    /// A pass that could not be measured at all leaves every scene of it reported as such, and the passes
    /// after it are measured all the same.
    /// </summary>
    [Test]
    public void Measured_WhenAPassCouldNotBeMeasured_SaysSoOfItsScenesAndMeasuresTheRest()
    {
        using var text = new StringWriter();

        var report = SpeedScenesRun.Measured(
            SpeedScenes.Passes,
            pass => ReferenceEquals(pass, SpeedScenes.Passes[0])
                ? new Printed(3, string.Empty, "The scene threw.")
                : ShortVersionOfThePass(pass),
            text);

        Assert.Multiple(() =>
        {
            Assert.That(report.CouldNotBeMeasured, Is.EqualTo(SpeedScenes.Passes[0].Scenes.Length));
            Assert.That(report.Scenes, Has.Count.EqualTo(TheGoalsScenes.Length));
            Assert.That(report.Scenes[0].CouldNotBeMeasured, Does.Contain("The scene threw"));
            Assert.That(report.Scenes[^1].Measured, Is.Not.Null);
            Assert.That(report.TheExitCode, Is.EqualTo(3));
        });
    }

    /// <summary>
    /// The report an agent reads is one JSON object holding a result per scene, each saying whether every
    /// limit that scene names held and what the pass measured for it (.claude/rules/visibility.md).
    /// </summary>
    [Test]
    public void Json_OfTheReport_HoldsEverySceneWithItsVerdictAndWhatWasMeasuredForIt()
    {
        using var text = new StringWriter();
        var report = SpeedScenesRun.Measured(SpeedScenes.Passes, ShortVersionOfThePass, text);

        var json = JsonSerializer.Serialize(report, EconJsonContext.Default.ScenesReport);

        var scenes = JsonDocument.Parse(json).RootElement.GetProperty("scenes");
        Assert.Multiple(() =>
        {
            Assert.That(scenes.GetArrayLength(), Is.EqualTo(TheGoalsScenes.Length));
            Assert.That(scenes[0].GetProperty("scene").GetString(), Is.EqualTo(TheGoalsScenes[0]));
            Assert.That(scenes[0].GetProperty("suite").GetString(), Is.EqualTo(PresentationSuite.Name));
            Assert.That(scenes[0].GetProperty("passed").GetBoolean(), Is.True);
            Assert.That(
                scenes[0].GetProperty("measured").GetProperty("medianNanoseconds").GetInt64(),
                Is.EqualTo(ShortSceneNanoseconds));
            Assert.That(scenes[0].GetProperty("couldNotBeMeasured").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    /// <summary>
    /// Every option a pass asks <c>econ bench</c> for beyond its scene names is named in that verb's own
    /// usage, so an agent who reads the CLI can find it (.claude/rules/visibility.md). Help's option list and
    /// the usage are held to each other in both directions by <c>HelpAgreesWithTheBinaryTests</c>, so an
    /// option named here is named in <c>econ help</c> too, and one dropped from either list fails.
    /// </summary>
    [Test]
    public void Usage_OfBench_NamesEveryOptionAPassOfTheScenesAsksFor()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        Program.Run(["bench"], output, error);

        var usage = error.ToString();
        var missing = TheOptionsThePassesAskFor().Where(
            option => !usage.Contains(option, StringComparison.Ordinal));
        Assert.That(missing, Is.Empty);
    }

    /// <summary>
    /// The document an agent reads to run the command names every option a pass asks for beyond its scenes:
    /// an option that changes what a pass measures, and is explained in no document, is one a reader of the
    /// repository cannot find out the meaning of.
    /// </summary>
    [Test]
    public void Documentation_OfTheCommand_NamesEveryOptionAPassAsksFor()
    {
        var document = File.ReadAllText(Path.Combine(TheRepository(), "benchmarks", "speed-scenes.md"));

        var missing = TheOptionsThePassesAskFor().Where(
            option => !document.Contains(option, StringComparison.Ordinal));
        Assert.That(missing, Is.Empty);
    }

    /// <summary>
    /// The documentation an agent reads to run the command names every scene it runs: a scene added to the
    /// command and left out of the document would be measured and never explained.
    /// </summary>
    [Test]
    public void Documentation_OfTheCommand_NamesEverySceneItRuns()
    {
        var document = File.ReadAllText(Path.Combine(TheRepository(), "benchmarks", "speed-scenes.md"));

        var missing = TheGoalsScenes.Where(scene => !document.Contains(scene, StringComparison.Ordinal));
        Assert.That(missing, Is.Empty);
    }

    // The scenes this goal added, named here rather than read from the command, so a scene dropped from the
    // command fails this fixture instead of agreeing with it.
    private static readonly ImmutableArray<string> TheGoalsScenes =
    [
        "presentation:tree-read",
        "presentation:devtools-console-closed",
        "presentation:devtools-console",
        "presentation:devtools-inspector",
        "presentation:mod-dev-mode-off",
        "presentation:mod-dev-mode",
        "presentation:replay-scrub",
        "presentation:moment-report",
        "idle:frame-workshops",
        "idle:frame-market",
        "idle:frame-upgrades",
        "idle:frame-settings",
        "idle:frame-saving",
        "idle:frame-catch-up",
    ];

    // Every scenario the two suites declare, which is what the inventory's names are held to. Nothing of a
    // suite runs until a pass starts, so neither of these opens a window (BenchSuitesTests).
    private static string[] TheScenariosOfTheSuites()
    {
        using var presentation = new PresentationSuite();
        using var idle = new IdleGameSuite();
        return
        [
            .. presentation.Scenarios().Select(scenario => scenario.Name),
            .. idle.Scenarios().Select(scenario => scenario.Name),
        ];
    }

    // One pass of the command as this fixture measures it: the pass's own scenes, each as a short scenario of
    // the rig, run through the real verb. What it prints is what a pass of another process would print.
    private Printed ShortVersionOfThePass(SpeedScenePass pass)
    {
        var (exitCode, output, error) = TestBench.Run(
            ["bench", pass.Suite, "--json", "--baselines", _baselines],
            clock => [.. pass.Scenes.Select(scene => ShortVersionOfTheScene(clock, scene))]);
        return new Printed(exitCode, output, error);
    }

    // The options the passes ask econ bench for beyond the suite, the JSON report and their scene names,
    // read from the inventory itself so an option a pass gains is held to the same two lists.
    private static IEnumerable<string> TheOptionsThePassesAskFor() =>
        SpeedScenes.Passes.SelectMany(pass => pass.AlsoAsks).Distinct(StringComparer.Ordinal);

    private static BenchmarkScenario ShortVersionOfTheScene(FakeClock clock, string scene) =>
        string.Equals(scene, TheSceneThatMissesItsLimit, StringComparison.Ordinal)
            ? TestBench.ScenarioOf(clock, scene, static _ => 5_000)
            : TestBench.FiftyMicrosecondTicks(clock, scene);

    // The folder the repository's own files sit in, found from the test assembly's place inside it, as the
    // tests that read a document of the repository find it (HelpAgreesWithTheBinaryTests).
    private static string TheRepository()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !Directory.Exists(Path.Combine(folder.FullName, "benchmarks")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName ?? throw new DirectoryNotFoundException("No folder above the tests holds benchmarks.");
    }
}

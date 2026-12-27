// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Cli;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// A suite of several scenarios measured one real child econ per scenario: that a child is really started for
/// each of them, in the suite's own order, and that what each child came back with is in the report where
/// that scenario's own pass used to be (goal.md, <c>Done when</c>, item 1). Which process a scenario is
/// measured in at all is read without starting one in <c>BenchChildPerScenarioTests</c>.
/// </summary>
[Category("Slow")]
public class BenchChildPerScenarioProcessTests
{
    /// <summary>
    /// The suite the children below are asked for is one no econ has, so every child refuses the command line
    /// before it reads its host: the one answer a child of any build gives, in a build of any configuration. A
    /// scenario of the suite's own code could not be measured in a Debug build, and what is read here is that
    /// there was a child for each scenario, in the suite's order, each asked for its own scenario alone.
    /// </summary>
    private const string ASuiteNoEconHas = "no-such-suite-8c4d21";

    private static readonly string[] ThreeScenarios =
        [$"{ASuiteNoEconHas}:one", $"{ASuiteNoEconHas}:two", $"{ASuiteNoEconHas}:three"];

    /// <summary>The machine the pass is reported on; no baseline of it is read, because no child measures.</summary>
    private static readonly Machine AMachine = new("Fake CPU 1 GHz", "x64", "linux", 4);

    // econ.dll is beside these tests because the project references Economicon.Cli, so it is the one the
    // solution build produced in this configuration. A child of it is started the way a run started through
    // the dotnet on the path starts one: that dotnet, pointed at the assembly.
    private static readonly EconLaunch TheBuild =
        new("dotnet", [Path.Combine(AppContext.BaseDirectory, "econ.dll")]);

    /// <summary>A cold base build measured 4.0 s on the owner's PC (work/bench-ab/progress.md, T5).</summary>
    private static readonly TimeSpan BuildTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(2));

    private static string _builds = null!;

    [OneTimeSetUp]
    public void MakeAFolderForTheOptimisedBuild() =>
        _builds = Directory.CreateDirectory(
                Path.Combine(
                    TempFolder.Path, "economicon-child-per-scenario-tests", Guid.NewGuid().ToString("N")))
            .FullName;

    [OneTimeTearDown]
    public void RemoveTheOptimisedBuild() => FolderRemoval.Delete(_builds);

    // An optimised econ of this commit, which is what a child has to be to measure anything: nothing is
    // measured on a build the JIT did not optimise (BenchCommand.RunSuite).
    private static string AnOptimisedEcon() =>
        new BaseBuildCache(Worktree.Root, _builds, BuildTimeout).Of("HEAD").Econ;

    [Test]
    public void Run_ASuiteOfThreeScenarios_WritesEachChildsLinesAsItComesBack()
    {
        var (exitCode, output, error, baselines) = ThePassOfThreeScenarios(asJson: []);

        Assert.That(exitCode, Is.EqualTo(1), error);
        Assert.That(
            output,
            Does.Contain($"{ThreeScenarios[0]}:")
                .And.Contain($"{ThreeScenarios[1]}:")
                .And.Contain($"{ThreeScenarios[2]}:")
                .And.Contain("3 scenarios: 0 passed, 3 failed."));
        Assert.That(TheScenariosWhoseChildWasAsked(output, baselines), Is.EqualTo(ThreeScenarios));
        Assert.That(output.IndexOf(ThreeScenarios[0], StringComparison.Ordinal),
            Is.LessThan(output.IndexOf(ThreeScenarios[2], StringComparison.Ordinal)));
    }

    [Test]
    public void Run_ASuiteOfThreeScenariosAsJson_PrintsOneObjectHoldingAllThreeInTheSuitesOrder()
    {
        var (exitCode, output, error, baselines) = ThePassOfThreeScenarios(asJson: ["--json"]);

        Assert.That(exitCode, Is.EqualTo(1), error);
        var report = JsonSerializer.Deserialize(output, EconJsonContext.Default.BenchReport)!;
        Assert.That(report.Suite, Is.EqualTo(ASuiteNoEconHas));
        Assert.That(
            report.Scenarios.Select(static scenario => scenario.Scenario), Is.EqualTo(ThreeScenarios));
        Assert.That(report.Failed, Is.EqualTo(3));
        Assert.That(report.Passed, Is.Zero);
        Assert.That(
            TheScenariosWhoseChildWasAsked(
                string.Join(
                    Environment.NewLine, report.Scenarios.SelectMany(static scenario => scenario.Failures)),
                baselines),
            Is.EqualTo(ThreeScenarios));
    }

    // One pass of the three scenarios, each measured in a child of this build, and what it wrote to each
    // stream.
    private static (int ExitCode, string Output, string Error, string Baselines) ThePassOfThreeScenarios(
        string[] asJson)
    {
        using var folder = ScratchFolder.Create();
        using var output = new StringWriter();
        using var error = new StringWriter();
        var baselines = folder.PathOf("baselines.jsonl");

        var exitCode = BenchCommand.Run(
            [ASuiteNoEconHas, "--baselines", baselines, .. asJson],
            output,
            error,
            TimeProvider.System,
            static () => new BenchmarkHost(AMachine, "0-3 (mask 0xF)", UnoptimisedAssembly: null),
            [.. ThreeScenarios.Select(MeasuredNowhere)],
            TheBuild,
            askedForOneProcess: false);

        return (exitCode, output.ToString(), error.ToString(), baselines);
    }

    // The scenarios whose own child was really started, in the order the text says so: each child's command
    // line is carried into the failure its scenario is left with, and it names the suite, the baseline file
    // the parent resolved and the one scenario that child was asked for.
    private static string[] TheScenariosWhoseChildWasAsked(string said, string baselines) =>
        [.. ThreeScenarios
            .Where(name => said.Contains(
                $"bench {ASuiteNoEconHas} --json --for-a-suite-run --baselines {baselines} --only {name}",
                StringComparison.Ordinal))
            .OrderBy(name => said.IndexOf(name, StringComparison.Ordinal))];

    /// <summary>
    /// A suite whose middle scenario dies is three scenarios, two of them measured: a child that cannot
    /// measure its scenario is one failed scenario and the scenarios after it still run (goal.md,
    /// <c>Done when</c>, item 3). The children here are an optimised econ, because an unoptimised build
    /// measures no scenario at all, and the two that measure are the engine suite's two cheapest.
    /// </summary>
    [Test]
    public void Run_ASuiteWhoseMiddleScenarioDies_ReportsThreeWithTheOtherTwoMeasured()
    {
        using var folder = ScratchFolder.Create();
        using var output = new StringWriter();
        using var error = new StringWriter();
        string[] names = ["engine:entity-ids", "engine:no-such-scenario-5e7b93", "engine:fixed-math"];

        var exitCode = BenchCommand.Run(
            ["engine", "--baselines", folder.PathOf("baselines.jsonl"), "--json"],
            output,
            error,
            TimeProvider.System,
            static () => new BenchmarkHost(AMachine, "0-3 (mask 0xF)", UnoptimisedAssembly: null),
            [.. names.Select(MeasuredNowhere)],
            new EconLaunch("dotnet", [AnOptimisedEcon()]),
            askedForOneProcess: false);

        Assert.That(exitCode, Is.EqualTo(1), error.ToString());
        var report = JsonSerializer.Deserialize(output.ToString(), EconJsonContext.Default.BenchReport)!;
        Assert.That(report.Scenarios.Select(static scenario => scenario.Scenario), Is.EqualTo(names));
        Assert.That(
            report.Scenarios[1].Failures[0],
            Does.Contain("measured in a process of its own, which measured nothing")
                .And.Contain($"Unknown scenario '{names[1]}'"));

        // The two that ran: a median of their own, which only a measured pass has. Their verdict is failed,
        // because this machine has no baseline for them in the empty file the parent was given.
        Assert.That(report.Scenarios[0].MedianNanoseconds, Is.GreaterThan(0));
        Assert.That(report.Scenarios[2].MedianNanoseconds, Is.GreaterThan(0));

        // Each measured row says which process it was measured in, as the child that measured it wrote it
        // (goal.md, Done when, item 2). The one that measured nothing says it in its reason instead.
        Assert.That(report.Scenarios[0].MeasuredIn, Is.EqualTo(ScenarioReport.AProcessOfItsOwn));
        Assert.That(report.Scenarios[2].MeasuredIn, Is.EqualTo(ScenarioReport.AProcessOfItsOwn));
        Assert.That(report.Scenarios[1].MeasuredIn, Is.Null);
    }

    /// <summary>
    /// A scenario that limits its median to a share of another's, measured in a child of its own while the
    /// one it names was measured in a child of its own before it: the run hands the child what that scenario
    /// measured, so the reading is of the very number the earlier child reported (goal.md,
    /// <c>Done when</c>, item 2). The engine's own jobs-load pair, because the limit has to be declared on
    /// both sides - the parent reads it to know what to hand over, and the child reads its own copy of the
    /// scenario to judge it - and in the engine both sides are the one declaration.
    /// </summary>
    [Test]
    public void Run_AScenarioLimitedToAShareOfAnotherMeasuredInItsOwnChild_ReadsItAgainstWhatThatChildMeasured()
    {
        using var folder = ScratchFolder.Create();
        using var output = new StringWriter();
        using var error = new StringWriter();
        var clock = TimeProvider.System;

        var exitCode = BenchCommand.Run(
            ["engine", "--baselines", folder.PathOf("baselines.jsonl"), "--json"],
            output,
            error,
            clock,
            static () => new BenchmarkHost(AMachine, "0-3 (mask 0xF)", UnoptimisedAssembly: null),
            [
                MeasuredNowhere(JobsLoadOnOneThread),
                LimitedToAShareOf(JobsLoadOnEightThreads, JobsLoadOnOneThread),
            ],
            new EconLaunch("dotnet", [AnOptimisedEcon()]),
            askedForOneProcess: false);

        Assert.That(exitCode, Is.EqualTo(1), error.ToString());
        var report = JsonSerializer.Deserialize(output.ToString(), EconJsonContext.Default.BenchReport)!;
        var read = report.Scenarios[1].MedianLimit;
        Assert.That(read, Is.Not.Null);
        Assert.That(read.OfScenario, Is.EqualTo(JobsLoadOnOneThread));

        // The very number the first child reported, which is the whole of what the hand-over carries.
        Assert.That(read.OfMedianNanoseconds, Is.EqualTo(report.Scenarios[0].MedianNanoseconds));
        Assert.That(report.Scenarios[0].MedianNanoseconds, Is.GreaterThan(0));
    }

    private const string JobsLoadOnOneThread = "engine:jobs-load-1-thread";
    private const string JobsLoadOnEightThreads = "engine:jobs-load-8-threads";

    /// <summary>What the eight-thread scenario allows itself of the one-thread median, as the engine says.</summary>
    private const int HalfTheOneThreadMedian = 50;

    // The same, limiting its median to half of the named scenario's, as the engine's own eight-thread
    // scenario does: the parent reads the limit to know what to hand its child over.
    private static BenchmarkScenario LimitedToAShareOf(string name, string ofScenario) =>
        MeasuredNowhere(name, new MedianLimit(ofScenario, HalfTheOneThreadMedian));

    // A scenario whose tick is never run here: every pass of this suite happens in a child, which refuses it.
    private static BenchmarkScenario MeasuredNowhere(string name) => MeasuredNowhere(name, limit: null);

    private static BenchmarkScenario MeasuredNowhere(string name, MedianLimit? limit) =>
        new(
            name,
            warmUpTicks: 1,
            measuredTicks: 1,
            new TickBudget(
                TimeSpan.FromMilliseconds(1), TimeSpan.FromMilliseconds(1), TimeSpan.FromMilliseconds(1)),
            static _ => static _ => { })
        {
            MedianLimit = limit,
        };
}

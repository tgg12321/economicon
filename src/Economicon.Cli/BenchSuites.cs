// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The benchmark suites econ itself brings, and which of them one command line of <c>bench</c> asked for.
/// Apart from <see cref="BenchCommand"/>, which runs a pass of whichever suite's scenarios it is handed,
/// because a suite is made only once the command line has named it: the presentation suite's scenarios open a
/// window and start SDL, and a verb that does not render must load neither
/// (<c>SdlStaysUnloadedTests</c>).
/// </summary>
internal static class BenchSuites
{
    // The host is read for bench alone and not where the program starts, so econ info and econ diag still run
    // on a machine whose CPU model cannot be read (questions.md, A12). The suite is disposed after the pass:
    // it holds what the pass made. The engine's suite runs alone in this process, so it judges the budgets that
    // are read off the whole process's counters (EngineSuite.AloneInItsProcess).
    public static int Bench(
        string[] options, TextWriter output, TextWriter error, TimeProvider time, Func<BenchmarkHost> host,
        IReadOnlyList<BenchmarkScenario> drawnScenesFromTheCaller)
    {
        // A word starting with '-' in the suite's place is a mistyped option and no suite at all, which the
        // verb itself reports as the usage error it is.
        if (options is not [var suite, ..] || suite.StartsWith('-'))
        {
            return BenchCommand.Run(
                options, output, error, time, host, scenarios: default, childLaunch: null,
                askedForOneProcess: false);
        }

        if (string.Equals(suite, PresentationSuite.Name, StringComparison.Ordinal))
        {
            return BenchPresentation(options, output, error, time, host, suite);
        }

        // The acceptance measures the drawn scenes of both of the suites below and whatever drawn scenes the
        // caller handed in, so it is made before either of them is and holds them itself: one process, one
        // pass, the whole drawn inventory
        // (goal.md, "One documented presentation acceptance run covers the drawn workloads").
        if (string.Equals(suite, PresentationAcceptance.Name, StringComparison.Ordinal))
        {
            return BenchTheAcceptance(
                options, output, error, time, host, suite, drawnScenesFromTheCaller);
        }

        // The sample game's own suite, which the binary holds because it holds the game's module
        // (ModuleCatalog): a game in a repo of its own declares its suite the same way and hands it to the
        // verb the same way (IdleGameSuite).
        if (string.Equals(suite, IdleGameSuite.Name, StringComparison.Ordinal))
        {
            using var idle = new IdleGameSuite();
            return BenchTheBuildsOwn(options, output, error, time, host, idle.Scenarios());
        }

        // Both suites out of the one list: the engine declares its own scenarios and the rendering scene
        // together, and the verb keeps whichever the asked-for name belongs to, so the scene that needs a GPU
        // is reached only by asking for the rendering suite (questions.md, A5).
        if (string.Equals(suite, EngineSuite.Name, StringComparison.Ordinal)
            || string.Equals(suite, EngineSuite.RenderSuiteName, StringComparison.Ordinal))
        {
            using var engine = new EngineSuite { AloneInItsProcess = true };
            return BenchTheBuildsOwn(options, output, error, time, host, engine.Scenarios());
        }

        // Said here, before a suite is made, so the message names every suite of the engine where the one that
        // was built could only name its own.
        return BenchCommand.UnknownSuite(error, suite, EverySuiteOfTheEngine);
    }

    // Every suite econ itself brings, in the order they are looked for above.
    private static string EverySuiteOfTheEngine =>
        $"{EngineSuite.Name}, {EngineSuite.RenderSuiteName}, {IdleGameSuite.Name}, "
        + $"{PresentationSuite.Name}, {PresentationAcceptance.Name}";

    // A suite econ itself brings, declared in this build: a child of this build knows each of its scenarios
    // by name, so a pass over several of them measures each in a child of its own (ScenarioPass). None when
    // there is no assembly beside this build to start a child from, which is an ahead-of-time or single-file
    // published econ (EconLaunch).
    //
    // A parent that asked for the whole suite in one process is the one run that shares a process because it
    // was told to, which is also what its rows are stored and looked up under (BenchInOneProcess,
    // BenchCommand.BesideTheRestOf).
    private static int BenchTheBuildsOwn(
        string[] options, TextWriter output, TextWriter error, TimeProvider time, Func<BenchmarkHost> host,
        ReadOnlySpan<BenchmarkScenario> scenarios) =>
        BenchCommand.Run(
            options, output, error, time, host, scenarios, EconLaunch.OfThisBuild(),
            BenchInOneProcess.Asked());

    // The host rows' queue depth and fence trace are read here, because a scenario is declared before the
    // verb reads the line that chose them (work/m4-d3d12-frame-budget, T2). A line the verb will refuse
    // leaves the rows at their own defaults: nothing is measured from it.
    private static int BenchPresentation(
        string[] options, TextWriter output, TextWriter error, TimeProvider time, Func<BenchmarkHost> host,
        string suite)
    {
        var asked = BenchOptions.Of(suite, options[1..]);
        using var presentation = new PresentationSuite
        {
            FramesInFlight = asked?.FramesInFlight ?? PresentationSuite.HostFramesInFlight,
            TraceFences = asked?.TraceFences ?? false,
        };
        return BenchTheBuildsOwn(options, output, error, time, host, presentation.Scenarios());
    }

    // The acceptance holds both suites for the life of its pass, so a scene of either goes before a scene of
    // the other starts (PresentationAcceptance).
    private static int BenchTheAcceptance(
        string[] options, TextWriter output, TextWriter error, TimeProvider time, Func<BenchmarkHost> host,
        string suite, IReadOnlyList<BenchmarkScenario> drawnScenesFromTheCaller)
    {
        var asked = BenchOptions.Of(suite, options[1..]);
        using var acceptance = new PresentationAcceptance(
            asked?.FramesInFlight ?? PresentationSuite.HostFramesInFlight,
            asked?.TraceFences ?? false,
            asked?.Nightly ?? false,
            drawnScenesFromTheCaller);
        var scenarios = acceptance.Scenarios();

        // A line the verb will refuse has no --only to read, and it is the verb that reports it as the usage
        // error it is; what is checked here is a line that holds up and would still leave the inventory short.
        // A child measuring one scene for a parent that is measuring every one of them is not such a line:
        // the parent has already been held to the whole inventory (--for-a-suite-run).
        if (asked is { ForASuiteRun: false } line
            && acceptance.ScenesItWouldMiss(scenarios, line.Only) is { } missing)
        {
            error.WriteLine(
                $"econ bench {suite} measures every drawn scene of the engine's presentation and rendering "
                + $"suites and every drawn scene its caller handed in, and this run would measure none of: "
                + $"{missing}. A pass that measures fewer of them "
                + $"is not an acceptance run. Drop --only, or measure one scene under its own suite. "
                + "Nothing was measured.");
            return ExitCode.UsageError;
        }

        // A scene the caller handed in is in no econ's own suites, so no child could be asked for it: an
        // acceptance run that holds one measures every scene in the process it was started in.
        return drawnScenesFromTheCaller.Count == 0
            ? BenchTheBuildsOwn(options, output, error, time, host, scenarios)
            : BenchCommand.Run(
                options, output, error, time, host, scenarios, childLaunch: null, askedForOneProcess: false);
    }
}

// SPDX-License-Identifier: AGPL-3.0-only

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
        string[] options, TextWriter output, TextWriter error, TimeProvider time, Func<BenchmarkHost> host)
    {
        // A word starting with '-' in the suite's place is a mistyped option and no suite at all, which the
        // verb itself reports as the usage error it is.
        if (options is not [var suite, ..] || suite.StartsWith('-'))
        {
            return BenchCommand.Run(options, output, error, time, host, scenarios: default);
        }

        if (string.Equals(suite, PresentationSuite.Name, StringComparison.Ordinal))
        {
            // The host rows' queue depth and fence trace are read here, because a scenario is declared before
            // the verb reads the line that chose them (work/m4-d3d12-frame-budget, T2). A line the verb will
            // refuse leaves the rows at their own defaults: nothing is measured from it.
            var asked = BenchOptions.Of(suite, options[1..]);
            using var presentation = new PresentationSuite
            {
                FramesInFlight = asked?.FramesInFlight ?? PresentationSuite.HostFramesInFlight,
                TraceFences = asked?.TraceFences ?? false,
            };
            return BenchCommand.Run(options, output, error, time, host, presentation.Scenarios());
        }

        // The sample game's own suite, which the binary holds because it holds the game's module
        // (ModuleCatalog): a game in a repo of its own declares its suite the same way and hands it to the
        // verb the same way (IdleGameSuite).
        if (string.Equals(suite, IdleGameSuite.Name, StringComparison.Ordinal))
        {
            using var idle = new IdleGameSuite();
            return BenchCommand.Run(options, output, error, time, host, idle.Scenarios());
        }

        // Both suites out of the one list: the engine declares its own scenarios and the rendering scene
        // together, and the verb keeps whichever the asked-for name belongs to, so the scene that needs a GPU
        // is reached only by asking for the rendering suite (questions.md, A5).
        if (string.Equals(suite, EngineSuite.Name, StringComparison.Ordinal)
            || string.Equals(suite, EngineSuite.RenderSuiteName, StringComparison.Ordinal))
        {
            using var engine = new EngineSuite { AloneInItsProcess = true };
            return BenchCommand.Run(options, output, error, time, host, engine.Scenarios());
        }

        // Said here, before a suite is made, so the message names every suite of the engine where the one that
        // was built could only name its own.
        return BenchCommand.UnknownSuite(
            error,
            suite,
            $"{EngineSuite.Name}, {EngineSuite.RenderSuiteName}, {IdleGameSuite.Name}, "
                + PresentationSuite.Name);
    }
}

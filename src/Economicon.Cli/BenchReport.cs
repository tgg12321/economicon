// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What <c>econ bench &lt;suite&gt; --json</c> prints: one object holding what the text report prints, the
/// machine it ran on, the build of econ it measured, the processors it was allowed to use and, per scenario,
/// the window it was measured over, the policy it was judged by and the baseline it was compared with. Every time is a whole number of
/// nanoseconds, the unit its field name states, so nothing is rounded and nothing is read through a culture.
/// Its <c>baselineFile</c> is the full path of the file the baselines were read from.
/// </summary>
internal sealed record BenchReport(
    string Suite,
    Machine Machine,
    BenchBuild Build,
    string AllowedProcessors,
    string BaselineFile,
    int Passed,
    int Failed,
    IReadOnlyList<ScenarioReport> Scenarios)
{
    /// <summary>
    /// The report of one pass over <paramref name="suite"/>, its scenarios in the order they ran
    /// (work/m1-measurement/questions.md, A8).
    /// </summary>
    public static BenchReport Of(
        string suite, Machine machine, BenchBuild build, string allowedProcessors, string baselineFile,
        IReadOnlyList<ScenarioReport> scenarios)
    {
        var failed = 0;
        foreach (var scenario in scenarios)
        {
            failed += scenario.Passes ? 0 : 1;
        }

        return new BenchReport(
            suite, machine, build, allowedProcessors, baselineFile, scenarios.Count - failed, failed,
            scenarios);
    }
}

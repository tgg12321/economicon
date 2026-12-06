// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What <c>econ bench &lt;suite&gt; --json</c> prints: one object holding what the text report prints, the
/// machine it ran on and, per scenario, the baseline it was compared with. Every time is a whole number of
/// nanoseconds, the unit its field name states, so nothing is rounded and nothing is read through a culture.
/// Its <c>baselineFile</c> is the full path of the file the baselines were read from.
/// </summary>
internal sealed record BenchReport(
    string Suite,
    Machine Machine,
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
        string suite, Machine machine, string baselineFile, IReadOnlyList<ScenarioJudgement> judgements)
    {
        var scenarios = new List<ScenarioReport>(judgements.Count);
        var failed = 0;
        foreach (var judgement in judgements)
        {
            scenarios.Add(ScenarioReport.Of(judgement));
            failed += judgement.Passes ? 0 : 1;
        }

        return new BenchReport(suite, machine, baselineFile, judgements.Count - failed, failed, scenarios);
    }
}

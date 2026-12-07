// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// What <c>econ bench &lt;suite&gt; --against &lt;commit&gt;</c> reports: the commit this build was judged
/// against, the processors the runs were allowed to use, how the pairs were ordered and judged, and what the
/// pairs said about each scenario. Every time is
/// a whole number of nanoseconds, the unit its field name states, as <see cref="BenchReport"/>'s are. No
/// stored baseline takes any part in it (work/bench-ab/questions.md, A2).
/// </summary>
internal sealed record ComparisonReport(
    string Suite,
    Machine Machine,
    string AllowedProcessors,
    string BaseCommit,
    bool BaseBuiltNow,
    string Test,
    int TolerancePercent,
    int Seed,
    int Passed,
    int Failed,
    IReadOnlyList<ScenarioComparison> Scenarios)
{
    /// <summary>
    /// What <paramref name="runs"/> pairs of runs of two builds say about every scenario they measured.
    /// <paramref name="ofTheSuite"/> is the suite as this build declares it, which is where each scenario's
    /// own budget comes from: the builds report the times, and only the parent knows what they may be.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// A scenario's pairs cannot be judged (<see cref="ScenarioComparison.Of"/>), or the builds measured a
    /// scenario the suite does not declare, so nothing says what its budget is.
    /// </exception>
    public static ComparisonReport Of(
        string suite,
        Machine machine,
        string allowedProcessors,
        BaseBuild baseBuild,
        PairedRuns runs,
        IReadOnlyList<BenchmarkScenario> ofTheSuite)
    {
        ArgumentNullException.ThrowIfNull(baseBuild);
        ArgumentNullException.ThrowIfNull(runs);
        ArgumentNullException.ThrowIfNull(ofTheSuite);

        var scenarios = new List<ScenarioComparison>(runs.Scenarios.Count);
        var failed = 0;
        foreach (var pairs in runs.Scenarios)
        {
            var compared = ScenarioComparison.Of(pairs, Declaring(ofTheSuite, pairs.Scenario));
            failed += compared.Passes ? 0 : 1;
            scenarios.Add(compared);
        }

        return new ComparisonReport(
            suite,
            machine,
            allowedProcessors,
            baseBuild.Sha,
            baseBuild.Built,
            PairedComparison.Test,
            PairedComparison.TolerancePercent,
            runs.Seed,
            scenarios.Count - failed,
            failed,
            scenarios);
    }

    // The scenario of the suite the two builds both measured under this name. Both passes are this engine's
    // econ run on the same suite, so a name neither build's suite declares cannot arise from a pass - but
    // the times come from another program's report, and a comparison that judged a scenario on the ratio
    // alone would be reporting a budget it never applied.
    private static BenchmarkScenario Declaring(IReadOnlyList<BenchmarkScenario> ofTheSuite, string scenario)
    {
        foreach (var declared in ofTheSuite)
        {
            if (string.Equals(declared.Name, scenario, StringComparison.Ordinal))
            {
                return declared;
            }
        }

        throw new ArgumentException(
            $"The builds measured '{scenario}', which this build's suite does not declare, so nothing says "
            + "what its budget is and it cannot be judged.",
            nameof(scenario));
    }

    /// <summary>
    /// Writes the whole text report: what was compared and how, then a line per scenario, then the count.
    /// </summary>
    public void WriteTo(TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(output);

        output.WriteLine($"econ bench {Suite} --against {BaseCommit} on {Machine}");
        output.WriteLine($"processors this run may use: {AllowedProcessors}");
        output.WriteLine(BaseBuiltNow
            ? "base build: built for this run"
            : "base build: already built, and reused");
        output.WriteLine($"each pair's order drawn from seed {Seed}");
        output.WriteLine($"judged by {Test}; tolerance {TolerancePercent} %");

        // Said plainly, because without --against the same verb does judge this machine's stored baseline and
        // a reader of one report should not have to guess which rules the other ran under. The second
        // judgement is said as plainly: a scenario's line below is "ok" only when both of them are.
        output.WriteLine("no stored baseline is read in this mode: the base build is what this one is judged against");
        output.WriteLine(
            "this build's own runs are still held to each scenario's budget and to the zero-byte rule");
        output.WriteLine();

        foreach (var scenario in Scenarios)
        {
            scenario.WriteTo(output, BaseCommit);
        }

        output.WriteLine();
        var scenarioOrScenarios = Scenarios.Count == 1 ? "scenario" : "scenarios";
        output.WriteLine($"{Scenarios.Count} {scenarioOrScenarios}: {Passed} passed, {Failed} failed.");
    }
}

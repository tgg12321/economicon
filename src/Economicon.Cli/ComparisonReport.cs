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
    IReadOnlyList<ScenarioComparison> Scenarios,
    IReadOnlyList<ScenarioNotCompared> NotCompared)
{
    /// <summary>
    /// What <paramref name="runs"/> pairs of runs of two builds say about every scenario they measured.
    /// <paramref name="ofTheSuite"/> is the suite as this build declares it, which is where each scenario's
    /// own budget comes from: the builds report the times, and only the parent knows what they may be.
    /// Under <paramref name="nightly"/> a slowdown is reported and fails nothing
    /// (<see cref="ScenarioComparison.ASlowdownIsANote"/>).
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
        IReadOnlyList<BenchmarkScenario> ofTheSuite,
        bool nightly = false)
    {
        ArgumentNullException.ThrowIfNull(baseBuild);
        ArgumentNullException.ThrowIfNull(runs);
        ArgumentNullException.ThrowIfNull(ofTheSuite);

        var scenarios = Compared(runs.Scenarios, ofTheSuite, nightly);
        var notCompared = NotComparable(runs.OnlyOneBuildMeasured, ofTheSuite);
        var failed = scenarios.Count(static compared => !compared.Passes)
            + notCompared.Count(static only => !only.Passes);

        return new ComparisonReport(
            suite,
            machine,
            allowedProcessors,
            baseBuild.Sha,
            baseBuild.Built,
            PairedComparison.Test,
            PairedComparison.TolerancePercent,
            runs.Seed,
            scenarios.Count + notCompared.Count - failed,
            failed,
            scenarios,
            notCompared);
    }

    private static List<ScenarioComparison> Compared(
        IReadOnlyList<ScenarioPairs> pairedScenarios, IReadOnlyList<BenchmarkScenario> ofTheSuite,
        bool nightly)
    {
        var scenarios = new List<ScenarioComparison>(pairedScenarios.Count);
        foreach (var pairs in pairedScenarios)
        {
            scenarios.Add(ScenarioComparison.Of(pairs, Declaring(ofTheSuite, pairs.Scenario)) with
            {
                ASlowdownIsANote = nightly,
            });
        }

        return scenarios;
    }

    // The scenarios only one build has. The one this build has still has its own budget reported, so its
    // name must be a name this build's suite declares - it measured it, after all; the one only the base
    // build has is not, because this build's suite has no such scenario to declare.
    private static List<ScenarioNotCompared> NotComparable(
        IReadOnlyList<ScenarioOfOneBuild> onlyOneBuildMeasured, IReadOnlyList<BenchmarkScenario> ofTheSuite)
    {
        var scenarios = new List<ScenarioNotCompared>(onlyOneBuildMeasured.Count);
        foreach (var only in onlyOneBuildMeasured)
        {
            scenarios.Add(only.MeasuredBy == ComparedBuild.Head
                ? ScenarioNotCompared.OfThisBuild(only, Declaring(ofTheSuite, only.Scenario))
                : ScenarioNotCompared.OfTheBaseBuild(only));
        }

        return scenarios;
    }

    // The scenario of the suite the two builds both measured under this name. Both passes are this engine's
    // econ run on the same suite, so a name neither build's suite declares cannot arise from a pass - but
    // the times come from another program's report, and a comparison with no budget to read would print no
    // budget for that scenario while printing one for every other, which is a silent gap in the report
    // rather than a verdict (the budgets fail nothing here: the owner's answer to Q3).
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
            + "what its budget is and it would be the one scenario of this report with no budget line "
            + "under it.",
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
        // does fail on each scenario's budget, and a reader of one report should not have to guess which rules
        // the other ran under. A scenario's line below is "ok" when the tolerance and the zero-byte rule say
        // so (the owner's answer to Q3, work/bench-ab/questions.md).
        output.WriteLine("no stored baseline is read in this mode: the base build is what this one is judged against");
        output.WriteLine(
            "this build's own runs are still held to the zero-byte rule; their times are reported against "
            + "each scenario's budget and do not fail a comparison");
        output.WriteLine();

        foreach (var scenario in Scenarios)
        {
            scenario.WriteTo(output, BaseCommit);
        }

        // After the compared ones, so a reader meets the ratios the run was for first.
        foreach (var scenario in NotCompared)
        {
            scenario.WriteTo(output, BaseCommit);
        }

        output.WriteLine();
        var measured = Scenarios.Count + NotCompared.Count;
        var scenarioOrScenarios = measured == 1 ? "scenario" : "scenarios";
        var andNotCompared = NotCompared.Count == 0
            ? "."
            : $", {NotCompared.Count} of them not compared.";
        output.WriteLine(
            $"{measured} {scenarioOrScenarios}: {Passed} passed, {Failed} failed{andNotCompared}");
    }
}

// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The window one scenario of a pass was measured over and the policy it was judged by: the warm-up and
/// measured tick counts the scenario states, the most it could extend to, the budget each of its three times
/// was held to - the maximum of which is also what a hitch is counted over - the identity a baseline for it
/// is stored under on this machine, and whether a difference from that baseline fails the run. A report of
/// an unlike window or an unlike policy is not comparable with another, so each row says which it was
/// (work/m4-frame-bench/goal.md, <c>Visibility</c>). A budget is none where the scenario states no limit on
/// that time, which is how a scene the goal asks nothing of a typical frame of declares itself
/// (<c>EngineSuite.Budgets</c>, art-load).
/// </summary>
internal sealed record ScenarioJudged(
    int WarmUpTicks,
    int MeasuredTicks,
    int MostMeasuredTicks,
    long? BudgetMedianNanoseconds,
    long? BudgetPercentile99Nanoseconds,
    long? BudgetMaximumNanoseconds,
    string BaselineIdentity,
    bool ABaselineDifferenceFailsTheRun)
{
    /// <summary>
    /// Whether the three budgets above were judged, which every run but a nightly one does. A nightly run
    /// reports them and notes how the row reads against its own runner baseline, because the budgets are the
    /// owner's GPU's and a hosted software driver is not held to them
    /// (<see cref="ScenarioJudgement.TimeBudgetsJudged"/>).
    /// </summary>
    public bool TimeBudgetsJudged { get; init; } = true;

    // A nanosecond is a hundred of the ticks a TimeSpan counts, so the conversion is exact and nothing is
    // read through a culture, as every other time in the report is written.
    private const long NanosecondsATick = 1_000_000_000 / TimeSpan.TicksPerSecond;

    /// <summary>
    /// What <paramref name="scenario"/> was measured over and judged by in a pass on
    /// <paramref name="machine"/>. <paramref name="judgedAgainstABuild"/> says whether the run judges this
    /// build against another one, which is one of the two modes where a difference from a stored measurement
    /// fails it (<c>BenchCommand</c>, <c>--against</c>); the other is a scenario that declares its own
    /// baseline judges it (<see cref="BenchmarkScenario.JudgedAgainstItsBaseline"/>), outside a nightly run,
    /// which notes a difference and fails on none.
    /// <paramref name="measuredUnder"/> is the shape the pass measured it under, which is part of the
    /// identity its baseline is stored under, and none for a scenario that declares no shape.
    /// </summary>
    public static ScenarioJudged Of(
        BenchmarkScenario scenario, Machine machine, bool judgedAgainstABuild, string? measuredUnder = null,
        bool timeBudgetsJudged = true)
    {
        ArgumentNullException.ThrowIfNull(scenario);

        return new ScenarioJudged(
            scenario.WarmUpTicks,
            scenario.MeasuredTicks,
            scenario.MostMeasuredTicks,
            Nanoseconds(scenario.Budget.Median),
            Nanoseconds(scenario.Budget.Percentile99),
            Nanoseconds(scenario.Budget.Maximum),
            measuredUnder is { } shape
                ? $"{scenario.Name} on {machine} measured under {shape}"
                : $"{scenario.Name} on {machine}",
            judgedAgainstABuild || (timeBudgetsJudged && scenario.JudgedAgainstItsBaseline))
        {
            TimeBudgetsJudged = timeBudgetsJudged,
        };
    }

    // A budget of the longest time there is states no limit at all, and its nanoseconds would not fit in the
    // number a report carries; said as none, which is what it means.
    private static long? Nanoseconds(TimeSpan budget) =>
        budget == TimeSpan.MaxValue ? null : budget.Ticks * NanosecondsATick;
}

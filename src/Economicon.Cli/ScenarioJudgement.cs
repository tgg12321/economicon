// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// What `econ bench` makes of one scenario's measured ticks: nothing to say when every time is within the
/// scenario's own budget and within the regression budget of the baseline stored for this machine, and no
/// byte was allocated; one line for each of those that was broken when one was.
/// </summary>
public sealed record ScenarioJudgement(
    string Scenario,
    ScenarioMeasurement Measurement,
    ScenarioBaseline? Baseline,
    IReadOnlyList<string> Failures)
{
    // The regression budget, one rule for every scenario: a median at most a tenth over the baseline, a 99th
    // percentile at most a quarter over (work/m1-measurement/progress.md, T1 — 0 of 21,170 judgements of a
    // quiet run fail at these). Private, because loosening it is the owner's and no scenario may set it
    // (goal.md, *Moddability*).
    private const int MedianPercentOfBaseline = 110;
    private const int Percentile99PercentOfBaseline = 125;

    private const string Median = "median";
    private const string Percentile99 = "99th percentile";

    public bool Passes => Failures.Count == 0;

    /// <summary>
    /// Whether the pass is within the scenario's own budget and allocated nothing, and the only thing wrong
    /// with it is that this machine has no baseline for the scenario yet: what a run must be before its times
    /// may be stored towards one (<see cref="BaselineRecording"/>). A missing baseline is one failure, so it
    /// is the only one when there is one failure.
    /// </summary>
    public bool OnlyTheBaselineIsMissing => Baseline is null && Failures.Count == 1;

    /// <summary>
    /// Judges one pass of <paramref name="scenario"/> against its own budget, the zero-byte rule and
    /// <paramref name="baseline"/>, which is none when this machine has no baseline for the scenario yet.
    /// </summary>
    public static ScenarioJudgement Of(
        BenchmarkScenario scenario, ScenarioMeasurement measurement, ScenarioBaseline? baseline)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(measurement);

        var name = scenario.Name;
        var failures = new List<string>();
        foreach (var brokenBudget in WhatItsOwnBudgetSays(scenario, measurement))
        {
            // Which scenario it was is said once here, where the name is: the lines themselves do not carry
            // it, because an A/B comparison says whose run it was instead (ScenarioComparison).
            failures.Add($"{name}: {brokenBudget}");
        }

        if (baseline is null)
        {
            failures.Add(
                $"{name}: the baseline for this machine is missing, so nothing says whether it got slower. "
                + "Record it on a quiet machine.");
        }
        else
        {
            // Only the median and the 99th percentile are held to the baseline. The maximum swung between 487
            // and 992 µs on unchanged code in M0, so it is held to the scenario's budget alone (goal.md,
            // *Performance*).
            AddIfOverBaseline(
                failures, name, Median, measurement.MedianNanoseconds, baseline.MedianNanoseconds,
                MedianPercentOfBaseline);
            AddIfOverBaseline(
                failures, name, Percentile99, measurement.Percentile99Nanoseconds, baseline.Percentile99Nanoseconds,
                Percentile99PercentOfBaseline);
        }

        return new ScenarioJudgement(name, measurement, baseline, failures);
    }

    /// <summary>
    /// What the scenario's own budget and the zero-byte rule make of one pass: a line for each of them it
    /// broke, and nothing at all when it broke none. This is the whole of what
    /// <c>--against</c> holds the judged build's runs to, where no stored baseline takes part
    /// (work/bench-ab/questions.md, A2). The lines do not name the scenario: whoever reports them says which
    /// pass they are about.
    /// </summary>
    internal static List<string> WhatItsOwnBudgetSays(
        BenchmarkScenario scenario, ScenarioMeasurement measurement)
    {
        var broken = new List<string>();
        AddIfOverBudget(broken, Median, measurement.MedianNanoseconds, scenario.Budget.Median);
        AddIfOverBudget(broken, Percentile99, measurement.Percentile99Nanoseconds, scenario.Budget.Percentile99);
        AddIfOverBudget(broken, "maximum", measurement.MaximumNanoseconds, scenario.Budget.Maximum);

        // Exact: zero bytes on the tick's thread, no tolerance (goal.md, *Decisions already made*).
        if (measurement.AllocatedBytes != 0)
        {
            broken.Add(
                $"the measured ticks allocated {measurement.AllocatedBytes} bytes on the tick's thread, "
                + "where the budget is zero.");
        }

        return broken;
    }

    private static void AddIfOverBudget(
        List<string> failures, string time, long nanoseconds, TimeSpan budget)
    {
        // Through 128 bits: the longest TimeSpan in nanoseconds does not fit 64 (ScenarioMeasurement).
        var budgetNanoseconds = (Int128)budget.Ticks * TimeSpan.NanosecondsPerTick;
        if (nanoseconds > budgetNanoseconds)
        {
            failures.Add($"the {time} of {nanoseconds} ns is over its budget of {budgetNanoseconds} ns.");
        }
    }

    private static void AddIfOverBaseline(
        List<string> failures, string scenario, string time, long nanoseconds, long baselineNanoseconds, int percent)
    {
        // Whole nanoseconds times a whole percent, so a time exactly at the limit is exactly at the limit and
        // not a rounded double. Through 128 bits because a stored time times 125 can pass 64.
        if ((Int128)nanoseconds * 100 > (Int128)baselineNanoseconds * percent)
        {
            failures.Add(
                $"{scenario}: the {time} of {nanoseconds} ns is more than {percent - 100} % over its baseline of "
                + $"{baselineNanoseconds} ns.");
        }
    }
}

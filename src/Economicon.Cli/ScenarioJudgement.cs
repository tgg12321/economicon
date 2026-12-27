// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// What `econ bench` makes of one scenario's measured ticks: nothing to say when every time is within the
/// scenario's own budget and no byte was allocated, one line for each of those that was broken when one was,
/// and, beside either, what the baseline stored for this machine says about the same times - which is
/// information and never a failure (goal.md, *Done when*, item 4), except for a scenario that declares it is
/// judged against its baseline, whose row an acceptance run fails on a difference beyond the shares below
/// (work/m4-frame-bench/goal.md, *Owner-PC baselines*).
/// </summary>
public sealed partial record ScenarioJudgement(
    string Scenario,
    ScenarioMeasurement Measurement,
    long BytesAllowed,
    ScenarioBaseline? Baseline,
    IReadOnlyList<string> Failures,
    IReadOnlyList<string> AgainstTheBaseline)
{
    private const string Median = "median";
    private const string Percentile99 = "99th percentile";

    public bool Passes => Failures.Count == 0;

    /// <summary>
    /// What the scenario's limit on its median was read against in this pass; none when it declares no limit,
    /// or the scenario the limit names had not run.
    /// </summary>
    public MedianLimitReading? MedianLimit { get; init; }

    /// <summary>
    /// Whether the scenario's three absolute time budgets were judged, which every run but a nightly one
    /// does. A nightly run reports them and judges the row against its own runner baseline instead, because
    /// the budgets are the owner's GPU's and a hosted software driver is not held to them
    /// (work/m4-frame-bench/goal.md, nightly CPU statistics).
    /// </summary>
    public bool TimeBudgetsJudged { get; init; } = true;

    /// <summary>
    /// What this scenario's tick cost over the tick of the scenario its allowance names, and the most its
    /// median was allowed to add. None when it declares no allowance, or the scenario the allowance names
    /// had not run.
    /// </summary>
    public AddedCost? AddedCost { get; init; }

    /// <summary>
    /// Whether the pass is within the scenario's own budget and allocated nothing, and the only thing wrong
    /// with it is that this machine has no baseline for the scenario yet: what a run must be before its times
    /// may be stored towards one (<see cref="BaselineRecording"/>). A missing baseline is one failure, so it
    /// is the only one when there is one failure, or one note of a nightly run.
    /// </summary>
    public bool OnlyTheBaselineIsMissing => Baseline is null && Failures.Count + Notes.Count == 1;

    /// <summary>
    /// What a nightly run says about the pass's speed without failing on it: a baseline this runner does not
    /// have, a time beyond the share of the one it has, and a cost or a median past what another scenario of
    /// the pass allows it. Empty for every other run, which fails on them. A hosted runner is another
    /// processor from one night to the next, so speed is judged on the owner's PC and a night only points at
    /// it (the owner, 2026-12-27).
    /// </summary>
    public IReadOnlyList<string> Notes { get; init; } = [];

    /// <summary>
    /// Judges one pass of <paramref name="scenario"/> against its own budget and the zero-byte rule, and reads
    /// it against <paramref name="baseline"/>, which is none when this machine has no baseline for the
    /// scenario yet. A scenario that limits its median to a share of another's is read against
    /// <paramref name="limitedBy"/>, what that other scenario measured earlier in the same pass, which is
    /// none when it had not run. A scenario that allows its median to add a share of another's is read the
    /// same way against <paramref name="addedCostOver"/>. <paramref name="nightly"/> says the run is judged
    /// by the nightly policy: the scenario's three absolute time budgets are the owner's own frame budgets
    /// and a hosted software driver is not held to them, so they are reported and not judged, while every
    /// row is read against its own runner baseline by the looser nightly shares
    /// (<see cref="NightlyMedianPercentOfBaseline"/>) and whatever that finds is a note
    /// (<see cref="Notes"/>), as a time past what another scenario of the pass allows is. The zero-byte rule,
    /// the scenario's own faults and a scenario that did not run are judged as they always are.
    /// </summary>
    public static ScenarioJudgement Of(
        BenchmarkScenario scenario, ScenarioMeasurement measurement, ScenarioBaseline? baseline,
        ScenarioMeasurement? limitedBy = null, ScenarioMeasurement? addedCostOver = null,
        BaselineShape? shape = null, bool nightly = false)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(measurement);

        var name = scenario.Name;
        // Which scenario it was is said once here, where the name is: the lines themselves do not carry it,
        // because an A/B comparison says whose run it was instead (ScenarioComparison). The plain verb fails
        // on both halves, which is what it is for.
        var failures = new List<string>();
        var notes = new List<string>();
        var aboutItsSpeed = nightly ? notes : failures;
        if (!nightly)
        {
            foreach (var brokenBudget in WhatItsTimeBudgetsSay(scenario, measurement))
            {
                failures.Add($"{name}: {brokenBudget}");
            }
        }

        if (WhatTheZeroByteRuleSays(scenario, measurement) is { } allocated)
        {
            failures.Add($"{name}: {allocated}");
        }

        AddWhatTheScenarioFoundWrongWithItself(failures, scenario);

        var medianLimit = ReadItsMedianLimit(scenario, measurement, limitedBy, failures, aboutItsSpeed);
        var addedCost = ReadItsAddedCost(scenario, measurement, addedCostOver, failures, aboutItsSpeed);

        var againstTheBaseline = WhatTheBaselineSays(scenario, measurement, baseline, shape, aboutItsSpeed, nightly);

        return new ScenarioJudgement(
            name, measurement, BytesAllowedOf(scenario), baseline, failures, againstTheBaseline)
        {
            MedianLimit = medianLimit,
            AddedCost = addedCost,
            TimeBudgetsJudged = !nightly,
            Notes = notes,
        };
    }

    // What only the scenario could check about its own pass, which fails it as its own budgets do: it is
    // read here, after the pass, so nothing it does is measured (BenchmarkScenario.Faults).
    private static void AddWhatTheScenarioFoundWrongWithItself(List<string> failures, BenchmarkScenario scenario)
    {
        foreach (var fault in scenario.Faults?.Invoke() ?? [])
        {
            failures.Add($"{scenario.Name}: {fault}");
        }
    }

    // What a scenario's median may add over another's is a budget like the scenario's own three, so going
    // over it fails the scenario, and an allowance with nothing to be read against fails it too, as a median
    // limit does: an allowance quietly not checked would read as one that held. The two other differences
    // are reported and judged by nothing (AddedCost; questions.md, Q1 and A41).
    private static AddedCost? ReadItsAddedCost(
        BenchmarkScenario scenario, ScenarioMeasurement measurement, ScenarioMeasurement? over,
        List<string> failures, List<string> aboutItsSpeed)
    {
        if (scenario.AddedCostLimit is not { } limit)
        {
            return null;
        }

        if (over is null)
        {
            failures.Add(
                $"{scenario.Name}: its median may add {WhatItMayAdd(limit)}, which did not run before it in "
                + "this pass, so nothing says whether it is within the allowance.");
            return null;
        }

        var added = AddedCost.Of(limit, measurement, over);
        // Against whole nanoseconds, so a cost exactly at the allowance is exactly at it and not a rounded
        // double: a share rounded down fails at the same nanosecond as the share taken in 128 bits would.
        if (added.MedianNanoseconds > added.AllowedMedianNanoseconds)
        {
            aboutItsSpeed.Add(
                $"{scenario.Name}: its median adds {added.MedianNanoseconds} ns over {limit.OfScenario}'s "
                + $"median of {over.MedianNanoseconds} ns, more than "
                + $"{TheAllowanceItIsOver(limit, added.AllowedMedianNanoseconds)}.");
        }

        AddWhatItsPercentile99Allowance(limit, added, over, scenario.Name, aboutItsSpeed);
        return added;
    }

    // The 99th percentile is judged only where the scenario allowed it a share of the other's, which is
    // where the two passes are the same work over the same ticks; otherwise it is reported and nothing else
    // (AddedCostLimit).
    private static void AddWhatItsPercentile99Allowance(
        AddedCostLimit limit, AddedCost added, ScenarioMeasurement over, string name, List<string> aboutItsSpeed)
    {
        if (limit.PercentOfItsPercentile99 == 0)
        {
            return;
        }

        // Whole nanoseconds times a whole percent, as the median's allowance and the median limit are taken,
        // so a cost exactly at the allowance is exactly at it. Through 128 bits because a time times a
        // percent can pass 64.
        var allowed = (Int128)over.Percentile99Nanoseconds * limit.PercentOfItsPercentile99 / 100;
        if (added.Percentile99Nanoseconds > allowed)
        {
            aboutItsSpeed.Add(
                $"{name}: its 99th percentile adds {added.Percentile99Nanoseconds} ns over "
                + $"{limit.OfScenario}'s 99th percentile of {over.Percentile99Nanoseconds} ns, more than the "
                + $"{limit.PercentOfItsPercentile99} % of it that it may add, which is {allowed} ns.");
        }
    }

    // The allowance as a failure that could not read it names it: a share of the other scenario's median, or
    // a time of its own, in the nanoseconds every other number of the report is in.
    private static string WhatItMayAdd(AddedCostLimit limit) =>
        limit.AtMostOnItsMedian is { } time
            ? FormattableString.Invariant($"{AddedCost.NanosecondsOf(time)} ns over {limit.OfScenario}'s")
            : $"{limit.PercentOfItsMedian} % of {limit.OfScenario}'s";

    // And as a failure that measured a cost over it names it. A share says both the share and what it came
    // to on this machine; a time is the same number on every machine and says itself alone.
    private static string TheAllowanceItIsOver(AddedCostLimit limit, long allowedNanoseconds) =>
        limit.AtMostOnItsMedian is null
            ? FormattableString.Invariant(
                $"the {limit.PercentOfItsMedian} % of it that it may add, which is {allowedNanoseconds} ns")
            : FormattableString.Invariant($"the {allowedNanoseconds} ns that it may add");

    // A limit on the median as a share of another scenario's is a budget like the scenario's own three, so
    // going over it fails the scenario. A limit with nothing to be read against fails it too: a limit that
    // was quietly not checked would read as one that held.
    private static MedianLimitReading? ReadItsMedianLimit(
        BenchmarkScenario scenario, ScenarioMeasurement measurement, ScenarioMeasurement? limitedBy,
        List<string> failures, List<string> aboutItsSpeed)
    {
        if (scenario.MedianLimit is not { } limit)
        {
            return null;
        }

        if (limitedBy is null)
        {
            failures.Add(
                $"{scenario.Name}: its median is limited to {limit.Percent} % of {limit.OfScenario}'s, which "
                + "did not run before it in this pass, so nothing says whether it is within the limit.");
            return null;
        }

        // Whole nanoseconds times a whole percent, so a median exactly at the limit is exactly at it and not
        // a rounded double. Through 128 bits because a time times a percent can pass 64.
        if ((Int128)measurement.MedianNanoseconds * 100 > (Int128)limitedBy.MedianNanoseconds * limit.Percent)
        {
            aboutItsSpeed.Add(
                $"{scenario.Name}: the median of {measurement.MedianNanoseconds} ns is over its limit of "
                + $"{limit.Percent} % of {limit.OfScenario}'s median of {limitedBy.MedianNanoseconds} ns.");
        }

        return MedianLimitReading.Of(limit, measurement.MedianNanoseconds, limitedBy.MedianNanoseconds);
    }

    /// <summary>
    /// What the scenario's own time budgets make of one pass: a line for each of the median, the 99th
    /// percentile and the maximum the pass is over, and nothing at all where it is over none. Apart from
    /// <see cref="WhatTheZeroByteRuleSays"/> because an A/B comparison reads the two differently - it fails
    /// on the zero-byte rule and reports these (the owner's answer to Q3, work/bench-ab/questions.md) -
    /// where this verb fails on both. The lines do not name the scenario: whoever reports them says which
    /// pass they are about.
    /// </summary>
    internal static List<string> WhatItsTimeBudgetsSay(
        BenchmarkScenario scenario, ScenarioMeasurement measurement)
    {
        var broken = new List<string>();
        AddIfOverBudget(broken, Median, measurement.MedianNanoseconds, scenario.Budget.Median);
        AddIfOverBudget(broken, Percentile99, measurement.Percentile99Nanoseconds, scenario.Budget.Percentile99);
        AddIfOverBudget(broken, "maximum", measurement.MaximumNanoseconds, scenario.Budget.Maximum);
        return broken;
    }

    /// <summary>
    /// What the zero-byte rule makes of one pass: the line saying how much the measured ticks allocated, and
    /// nothing where they allocated nothing. Exact: zero bytes on the tick's thread, no tolerance (goal.md,
    /// *Decisions already made*). A scenario that states a
    /// <see cref="BenchmarkScenario.BytesAllowedPerTick"/> is read against that allowance over its measured
    /// ticks instead, and the line then says both numbers so a reader sees what was allowed as well as what
    /// was spent. Nothing either way for a scenario that may allocate, which measures loading rather than a
    /// tick (<see cref="BenchmarkScenario.MayAllocate"/>): its bytes are reported and judged by no rule. The
    /// bytes of a scenario that counts its other threads' are the sum over all of them
    /// (<see cref="BenchmarkScenario.AllocatedOnOtherThreads"/>), and the line says so: whoever reads it
    /// should not look for them on the tick's thread alone.
    /// </summary>
    internal static string? WhatTheZeroByteRuleSays(
        BenchmarkScenario scenario, ScenarioMeasurement measurement)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(measurement);

        var allowed = BytesAllowedOf(scenario);
        if (scenario.MayAllocate)
        {
            // The one rule a scenario-wide MayAllocate cannot switch off: a scenario that loads while its
            // frames draw reports the loading threads' bytes and still allows the frame thread none
            // (BenchmarkScenario.TickThreadMustAllocateNothing).
            return scenario.TickThreadMustAllocateNothing
                && measurement.AllocatedOnTheTickThread > allowed
                ? $"the measured ticks allocated {measurement.AllocatedOnTheTickThread} bytes on the tick's thread alone, where the budget is zero."
                : null;
        }

        if (measurement.AllocatedBytes <= allowed)
        {
            return null;
        }

        var where = scenario.AllocatedOnOtherThreads is null
            ? "on the tick's thread"
            : "on the tick's thread and the threads the scenario counts itself";
        return allowed == 0
            ? $"the measured ticks allocated {measurement.AllocatedBytes} bytes {where}, where the budget is zero."
            : $"the measured ticks allocated {measurement.AllocatedBytes} bytes {where}, where "
                + $"{scenario.MeasuredTicks} ticks allowed {scenario.BytesAllowedPerTick} bytes each, "
                + $"which is {allowed}.";
    }

    /// <summary>
    /// The bytes a whole pass of <paramref name="scenario"/> may allocate: its stated allowance over its
    /// measured ticks, and zero for every scenario that states none, which is the bench's rule.
    /// </summary>
    internal static long BytesAllowedOf(BenchmarkScenario scenario)
    {
        ArgumentNullException.ThrowIfNull(scenario);

        return (long)scenario.BytesAllowedPerTick * scenario.MeasuredTicks;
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

}

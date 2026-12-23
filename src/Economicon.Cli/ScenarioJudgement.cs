// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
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
public sealed record ScenarioJudgement(
    string Scenario,
    ScenarioMeasurement Measurement,
    long BytesAllowed,
    ScenarioBaseline? Baseline,
    IReadOnlyList<string> Failures,
    IReadOnlyList<string> AgainstTheBaseline)
{
    // The tolerance the difference from the stored baseline is read against: a median a tenth over it, a 99th
    // percentile a quarter over (work/m1-measurement/progress.md, T1 — 0 of 21,170 judgements of a quiet run
    // are beyond these). For every scenario it decides what the report calls a difference worth a reader's
    // eye; a run beyond it still passes, because on this PC background load alone moves the 99th percentile
    // about 15 % (work/m1-measurement/questions.md, Q1) and only --against can tell load from a slowdown.
    // The one exception is a scenario that declares itself judged against its baseline, where the same two
    // shares are the epic's regression rule and a difference beyond them fails the row
    // (BenchmarkScenario.JudgedAgainstItsBaseline). Private either way, because no scenario may set the
    // shares themselves (goal.md, *Moddability*).
    private const int MedianPercentOfBaseline = 110;
    private const int Percentile99PercentOfBaseline = 125;

    private const string Median = "median";
    private const string Percentile99 = "99th percentile";

    public bool Passes => Failures.Count == 0;

    /// <summary>
    /// What the scenario's limit on its median was read against in this pass; none when it declares no limit,
    /// or the scenario the limit names had not run.
    /// </summary>
    public MedianLimitReading? MedianLimit { get; init; }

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
    /// is the only one when there is one failure.
    /// </summary>
    public bool OnlyTheBaselineIsMissing => Baseline is null && Failures.Count == 1;

    /// <summary>
    /// Judges one pass of <paramref name="scenario"/> against its own budget and the zero-byte rule, and reads
    /// it against <paramref name="baseline"/>, which is none when this machine has no baseline for the
    /// scenario yet. A scenario that limits its median to a share of another's is read against
    /// <paramref name="limitedBy"/>, what that other scenario measured earlier in the same pass, which is
    /// none when it had not run. A scenario that allows its median to add a share of another's is read the
    /// same way against <paramref name="addedCostOver"/>.
    /// </summary>
    public static ScenarioJudgement Of(
        BenchmarkScenario scenario, ScenarioMeasurement measurement, ScenarioBaseline? baseline,
        ScenarioMeasurement? limitedBy = null, ScenarioMeasurement? addedCostOver = null,
        BaselineShape? shape = null)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(measurement);

        var name = scenario.Name;
        // Which scenario it was is said once here, where the name is: the lines themselves do not carry it,
        // because an A/B comparison says whose run it was instead (ScenarioComparison). The plain verb fails
        // on both halves, which is what it is for.
        var failures = new List<string>();
        foreach (var brokenBudget in WhatItsTimeBudgetsSay(scenario, measurement))
        {
            failures.Add($"{name}: {brokenBudget}");
        }

        if (WhatTheZeroByteRuleSays(scenario, measurement) is { } allocated)
        {
            failures.Add($"{name}: {allocated}");
        }

        AddWhatTheScenarioFoundWrongWithItself(failures, scenario);

        var medianLimit = ReadItsMedianLimit(scenario, measurement, limitedBy, failures);
        var addedCost = ReadItsAddedCost(scenario, measurement, addedCostOver, failures);

        var againstTheBaseline = WhatTheBaselineSays(scenario, measurement, baseline, shape, failures);

        return new ScenarioJudgement(
            name, measurement, BytesAllowedOf(scenario), baseline, failures, againstTheBaseline)
        {
            MedianLimit = medianLimit,
            AddedCost = addedCost,
        };
    }

    // What the baseline stored for this machine says about the pass, and the one failure a missing one is.
    private static List<string> WhatTheBaselineSays(
        BenchmarkScenario scenario, ScenarioMeasurement measurement, ScenarioBaseline? baseline,
        BaselineShape? shape, List<string> failures)
    {
        var name = scenario.Name;
        var againstTheBaseline = new List<string>();
        if (baseline is null)
        {
            // Still a failure, and the one failure this goal leaves alone: a run nothing can be read against
            // measured no history at all, and --record is how the machine gets one. A machine that holds the
            // scenario under other shapes is told apart from one that holds it under none, because the two
            // ask different things of whoever reads the run (T8).
            failures.Add($"{name}: {WhyThereIsNoBaseline(shape)}");
            return againstTheBaseline;
        }

        // Only the median and the 99th percentile are read against the baseline. The maximum swung between
        // 487 and 992 µs on unchanged code in M0, so it is held to the scenario's budget alone (goal.md,
        // *Performance*).
        var fails = scenario.JudgedAgainstItsBaseline ? failures : null;
        AddTheDifference(
            againstTheBaseline, name, Median, measurement.MedianNanoseconds, baseline.MedianNanoseconds,
            MedianPercentOfBaseline, fails);
        AddTheDifference(
            againstTheBaseline, name, Percentile99, measurement.Percentile99Nanoseconds,
            baseline.Percentile99Nanoseconds, Percentile99PercentOfBaseline, fails);
        return againstTheBaseline;
    }

    // Why nothing could be read against the pass: this machine has no baseline for the scenario at all, or
    // it has baselines of work this run is not comparable with. The second names both shapes, because the
    // entries it holds are history and are never written over - a baseline under this shape is recorded
    // beside them (goal.md, "a workload or metric that is not comparable must be named distinctly").
    private static string WhyThereIsNoBaseline(BaselineShape? shape)
    {
        if (shape is not { StoredUnderOtherShapes.Count: > 0 } other)
        {
            return "the baseline for this machine is missing, so nothing says whether it got slower. "
                + "Record it on a quiet machine.";
        }

        var held = string.Join("; ", other.StoredUnderOtherShapes);
        return $"this machine's baselines hold it measured under {held}, which is not comparable with this "
            + $"run, measured under {other.MeasuredUnder ?? BaselineFile.NoShape}. Record a baseline for this "
            + "shape on a quiet machine; the stored ones are never written over.";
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
        List<string> failures)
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
            failures.Add(
                $"{scenario.Name}: its median adds {added.MedianNanoseconds} ns over {limit.OfScenario}'s "
                + $"median of {over.MedianNanoseconds} ns, more than "
                + $"{TheAllowanceItIsOver(limit, added.AllowedMedianNanoseconds)}.");
        }

        AddWhatItsPercentile99Allowance(limit, added, over, scenario.Name, failures);
        return added;
    }

    // The 99th percentile is judged only where the scenario allowed it a share of the other's, which is
    // where the two passes are the same work over the same ticks; otherwise it is reported and nothing else
    // (AddedCostLimit).
    private static void AddWhatItsPercentile99Allowance(
        AddedCostLimit limit, AddedCost added, ScenarioMeasurement over, string name, List<string> failures)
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
            failures.Add(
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
        List<string> failures)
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
            failures.Add(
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

    // What the stored baseline says about one of the pass's times: the baseline, the difference from it, and
    // whether the difference is beyond the tolerance. Always a line, whichever way the difference went: the
    // baseline is the report's information about this machine's history and a reader can only read what is
    // printed.
    private static void AddTheDifference(
        List<string> againstTheBaseline, string scenario, string time, long nanoseconds, long baselineNanoseconds,
        int percent, List<string>? fails)
    {
        // Whole nanoseconds times a whole percent, so a time exactly at the tolerance is exactly at it and not
        // a rounded double. Through 128 bits because a stored time times 125 can pass 64.
        var beyondTheTolerance = (Int128)nanoseconds * 100 > (Int128)baselineNanoseconds * percent;

        // A baseline file may hold a time of 0 ns (BaselineEntry reads every time from 0 upwards) and nothing
        // is a percentage of zero, so that case says what it has instead of printing an infinity. It ends its
        // own sentence: after "a percentage of", the other branch's trailing clause would read as part of that
        // phrase rather than as the verdict on the difference.
        var tolerance = percent - 100;
        againstTheBaseline.Add(baselineNanoseconds == 0
            ? $"{scenario}: the {time} of {nanoseconds} ns has a baseline of 0 ns, which nothing can be a "
                + "percentage of" + (beyondTheTolerance ? $"; it is beyond the {tolerance} % tolerance." : ".")
            : $"{scenario}: the {time} of {nanoseconds} ns is {Signed(nanoseconds, baselineNanoseconds)} % "
                + $"against its baseline of {baselineNanoseconds} ns"
                + (beyondTheTolerance ? $", more than the {tolerance} % tolerance." : "."));

        // The same line is the verdict where the scenario declares that its baseline judges it: an acceptance
        // row beyond either share is a regression this machine's own history shows, and the run says so in
        // its exit code as well as in the report (goal.md, *Owner-PC baselines*).
        if (beyondTheTolerance)
        {
            fails?.Add(againstTheBaseline[^1]);
        }
    }

    // One decimal with its sign always shown, and invariantly: a tenth of a percent is finer than either
    // tolerance, the sign is the whole point of a difference, and a report is never read through a culture.
    private static string Signed(long nanoseconds, long baselineNanoseconds) =>
        ((nanoseconds - baselineNanoseconds) * 100.0 / baselineNanoseconds)
            .ToString("+0.0;-0.0", CultureInfo.InvariantCulture);
}

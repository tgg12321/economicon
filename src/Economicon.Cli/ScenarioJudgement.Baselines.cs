// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// What this machine's stored baseline says about one pass of a scenario: the shares a difference from it is
/// read against, the looser pair a nightly run reads it against, and the lines the report carries. The lines
/// are information for every run but the two where a difference is the verdict - a scenario that declares its
/// baseline judges it, and a nightly run, where every row is judged that way
/// (work/m4-frame-bench/goal.md, *Owner-PC baselines* and the nightly timing policy).
/// </summary>
public sealed partial record ScenarioJudgement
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

    /// <summary>
    /// The looser share a nightly run's median is read against its own runner baseline by (<c>--nightly</c>).
    /// A hosted runner shares its host with other tenants and its CPU changes under the same label, so the
    /// owner's tenth would redden a nightly run on load alone; the evidence for this figure is the repeated
    /// runner measurements in work/m4-frame-bench/progress.md, T9. Internal rather than private only so a
    /// test can state the boundary it proves: a constant is nothing a scenario can set.
    /// </summary>
    internal const int NightlyMedianPercentOfBaseline = 150;

    /// <summary>
    /// The looser share a nightly run's 99th percentile is read against its own runner baseline by, for the
    /// same reason and from the same measurements as <see cref="NightlyMedianPercentOfBaseline"/>.
    /// </summary>
    internal const int NightlyPercentile99PercentOfBaseline = 200;
    // What the baseline stored for this machine says about the pass, and the one failure a missing one is.
    private static List<string> WhatTheBaselineSays(
        BenchmarkScenario scenario, ScenarioMeasurement measurement, ScenarioBaseline? baseline,
        BaselineShape? shape, List<string> failures, bool nightly)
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
        // A nightly run is the second place a baseline difference is the verdict, and there it is the verdict
        // for every row: the runner's own history is the only thing that can tell its noise from a slowdown,
        // because the absolute budgets are the owner's GPU's.
        var fails = nightly || scenario.JudgedAgainstItsBaseline ? failures : null;
        AddTheDifference(
            againstTheBaseline, name, Median, measurement.MedianNanoseconds, baseline.MedianNanoseconds,
            nightly ? NightlyMedianPercentOfBaseline : MedianPercentOfBaseline, fails);
        AddTheDifference(
            againstTheBaseline, name, Percentile99, measurement.Percentile99Nanoseconds,
            baseline.Percentile99Nanoseconds,
            nightly ? NightlyPercentile99PercentOfBaseline : Percentile99PercentOfBaseline, fails);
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

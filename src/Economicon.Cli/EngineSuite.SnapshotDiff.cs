// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The suite's snapshot-diff scenario: two snapshots of <c>autosave-load</c>'s world on disk, a few cells of
/// its million-row grid apart, compared from the two files to the finished page of differences and its
/// total. The pass measures the comparison alone; the worlds, their fill and the two files are written
/// before the first tick (<see cref="DiffLoad"/>).
/// </summary>
public sealed partial class EngineSuite
{
    /// <summary>The scenario's name in the suite and in the baselines.</summary>
    public const string SnapshotDiffName = $"{Name}:snapshot-diff";

    // Five warm-up comparisons and twenty-one measured ones, snapshot-query's counts, which this scenario
    // shares the shape of: a tool path over one world's state, run again and again out of the same two
    // files. The first comparison of a pass is the slow one - 208.7 ms against the 167.9 to 178.2 ms of the
    // six after it, timed on their own (progress.md, T4) - so one warm-up would do; five cost a second and
    // keep the two scenarios of the shape the same. Because this measurement takes percentiles at the
    // nearest rank (ScenarioMeasurement.AtPercent), the 99th percentile of twenty-one samples is the
    // slowest of them, which is why the budget holds both to one figure.
    private const int SnapshotDiffWarmUpTicks = 5;
    private const int SnapshotDiffMeasuredTicks = 21;

    // The goal's provisional budget was 10 s for the whole comparison, set without a measurement. Seven
    // Release passes of the suite on the owner's PC, while he was playing a game on it, measured medians of
    // 224.0 to 377.0 ms and a slowest comparison of 440.5 ms, over two files of 7.46 MB holding 36.5 MB of
    // state each (progress.md, T4), so the budget is tightened to a tenth of the provisional figure: 2.7x
    // the slowest median and 2.3x the slowest comparison measured on a machine under load, the same margin
    // the suite's other budgets keep (EngineSuite.Budgets: 1.9x the median, 2.5x the worst). It is not
    // tightened further because the owner games on this PC while agents work, and a budget that only holds
    // on an idle PC is wrong. All three figures are the same number, as field-image's are: a comparison of
    // two saves is a tool path between ticks of a world and never part of one, so its slowest run is not a
    // hitch in a frame and has no reason to be held to a looser figure than its median. A provisional budget
    // may be tightened and never loosened (goal.md, *Performance*).
    private static readonly TickBudget SnapshotDiffBudget = new(
        Median: TimeSpan.FromSeconds(1),
        Percentile99: TimeSpan.FromSeconds(1),
        Maximum: TimeSpan.FromSeconds(1));

    private DiffLoad? _snapshotDiff;

    private BenchmarkScenario SnapshotDiffScenario() =>
        new(
            SnapshotDiffName,
            SnapshotDiffWarmUpTicks,
            SnapshotDiffMeasuredTicks,
            SnapshotDiffBudget,
            StartSnapshotDiff)
        {
            Produced = () => _snapshotDiff!.WhatItCompared(),

            // Reading two saves back is loading and not a tick: a comparison decompresses both states into
            // buffers of their own, which the report says and nothing judges.
            MayAllocate = true,
        };

    private Action<long> StartSnapshotDiff(TimeProvider time)
    {
        // The pool and the thread count core-load's and autosave-load's worlds are built on, so these worlds
        // are the same world at the same size.
        var load = new DiffLoad(
            time,
            _coreLoadJobs,
            CoreLoadThreads,
            AutosaveLoadSaving,
            SnapshotBounds.TheLimits.FirstPage);

        _snapshotDiff?.Dispose();
        _snapshotDiff = load;

        return _ => load.RunDiff();
    }

    // The worlds, the two files and the report stream of the last pass, in one method so the suite's Dispose
    // stays inside the branch count the build allows.
    private void DisposeSnapshotDiff() => _snapshotDiff?.Dispose();
}

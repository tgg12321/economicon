// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The suite's snapshot-query scenario: the default page of <c>autosave-load</c>'s large grid answered from
/// that world's snapshot on disk, timed from opening the file to the finished JSON. The pass measures the
/// query alone; the world, its fill and the file it reads are made before the first tick
/// (<see cref="SnapshotQueryLoad"/>).
/// </summary>
public sealed partial class EngineSuite
{
    /// <summary>The scenario's name in the suite and in the baselines.</summary>
    public const string SnapshotQueryName = $"{Name}:snapshot-query";

    // A query of tens of milliseconds gets one of the suite's short counts: 21 measured ticks put the median
    // on the eleventh, and the slowest tick is also the 99th percentile, which judges it no more loosely,
    // because all three of the budget's numbers are the same 100 ms.
    private const int SnapshotQueryWarmUpTicks = 5;
    private const int SnapshotQueryMeasuredTicks = 21;

    private SnapshotQueryLoad? _snapshotQuery;

    /// <summary>The size of the snapshot file the last pass's queries read, or zero before a pass.</summary>
    public long SnapshotQueryFileBytes => _snapshotQuery?.FileBytes ?? 0;

    /// <summary>What the last query read of that file, or zero before a pass.</summary>
    public long SnapshotQueryBytesRead => _snapshotQuery?.BytesRead ?? 0;

    private BenchmarkScenario SnapshotQueryScenario() =>
        new(
            SnapshotQueryName,
            SnapshotQueryWarmUpTicks,
            SnapshotQueryMeasuredTicks,
            QueryBudget,
            StartSnapshotQuery)
        {
            Produced = () => _snapshotQuery!.WhatItAnswered(),

            // Reading a save back is loading and not a tick: a query decompresses the snapshot's opening and
            // the chunks its page sits in into buffers of their own, which the report says and nothing judges.
            MayAllocate = true,
        };

    private Action<long> StartSnapshotQuery(TimeProvider time)
    {
        // The pool and the thread count core-load's and autosave-load's worlds are built on, so this world
        // is the same world at the same size.
        var load = new SnapshotQueryLoad(
            time,
            _coreLoadJobs,
            CoreLoadThreads,
            AutosaveLoadSaving,
            AStoreQueryOf(AutosaveLoadModule.GridId),
            InspectCommand.TheLimits.FirstPage);

        _snapshotQuery?.Dispose();
        _snapshotQuery = load;

        return _ => load.RunQuery();
    }

    // The world, the file and the answer stream of the last pass, in one method so the suite's Dispose stays
    // inside the branch count the build allows.
    private void DisposeSnapshotQuery() => _snapshotQuery?.Dispose();
}

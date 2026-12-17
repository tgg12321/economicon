// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The suite's multi-peer load: four full-size <c>core-load</c> worlds played as the four peers of one
/// lockstep game at a turn delay of two, and the same four worlds advanced alone on the same pool of eight
/// threads. The peered half says what it costs over the four alone, which is the measurement the goal's
/// budget is a promise about (work/m2-multi-peer-checks/goal.md, *Performance*, the <c>peers-load</c> row).
/// In a file of their own, as the eight-world variants are (EngineSuite.CoreLoadWorlds.cs).
/// </summary>
public sealed partial class EngineSuite
{
    /// <summary>The four worlds advanced alone: what the peered half is read against.</summary>
    public const string CoreLoadFourWorldsName = $"{Name}:core-load-4-worlds";

    /// <summary>The same four worlds played as the four peers of one game.</summary>
    public const string PeersLoadName = $"{Name}:peers-load";

    // The report's name for how many peers' state differed from peer 0's, which with the checkpoints compared
    // beside it is what says the peered half really checked its peers and agreed (goal.md, *Done when*).
    private const string PeerMismatchesCountName = "peerMismatches";

    // The hundred measured ticks the goal's row names, and five warm-up ticks to fill caches where there is
    // no compilation tier to climb out of (TieredCompilation is off), as the eight-world variants have. A
    // tick of four full-size worlds costs tens of milliseconds, so a hundred of them are a few seconds of a
    // pass; the median lands on a real tick at any count, because a percentile of a pass is the tick at that
    // rank and never an average of two (ScenarioMeasurement).
    private const int PeersLoadWarmUpTicks = 5;
    private const int PeersLoadMeasuredTicks = 100;

    // The chunks one tick of either half cuts its work into, and the pool it cuts them for: each world's ten
    // visit systems split its 100,000 entities and its fold splits its 65,536-row field store, four worlds
    // over, all at the chunk size the scenario hands in (CoreLoadModule.ScenarioChunkSize). Both halves run
    // the same worlds, so both put these chunks on the suite's one core-load pool.
    private static readonly ParallelWork PeersLoadWork = CoreLoadPeers.WorkOn(CoreLoadThreads);

    // A tenth over the four worlds alone: the goal's row asks the peered run to take at most 1.1 times what
    // four solo worlds take, and the median alone is judged, as the diagnostics allowance judges it
    // (EngineSuite.Budgets.cs, AFifthOfTheNoDiagnosticsMedian: the 99th percentile of a difference swings
    // with the machine). The four alone are measured first in the same pass, so the median this reads is one
    // the same run measured.
    private static readonly AddedCostLimit ATenthOverTheFourWorldsAlone =
        new(CoreLoadFourWorldsName, PercentOfItsMedian: 10);

    private CoreLoadPeers? _fourWorldsAlone;
    private CoreLoadPeers? _fourPeers;

    // The four alone first: the peered half reports what it costs over the median the same pass measured.
    private BenchmarkScenario[] PeersLoadPair() =>
    [
        PeersLoadHalf(CoreLoadFourWorldsName, StartTheFourWorldsAlone, () => _fourWorldsAlone),
        PeersLoadHalf(PeersLoadName, StartTheFourPeers, () => _fourPeers, ATenthOverTheFourWorldsAlone),
    ];

    // One half of the pair. Neither has a tick budget: what the goal set for this row is the allowance above,
    // so no time of either half is judged on its own and no tick of either counts as a hitch (NoTickBudget).
    // The report carries what each system of the four worlds cost the process's tick, the four worlds' folded
    // state hash, which both halves leave at the same number, and what the half's run really did.
    private static BenchmarkScenario PeersLoadHalf(
        string name, Func<TimeProvider, Action<long>> start, Func<CoreLoadPeers?> latestPass,
        AddedCostLimit? addedCostLimit = null) =>
        new(name, PeersLoadWarmUpTicks, PeersLoadMeasuredTicks, NoTickBudget, start)
        {
            ParallelWork = PeersLoadWork,
            AddedCostLimit = addedCostLimit,
            Systems = () => latestPass()?.SystemTimes() ?? [],
            StateHashes = () => StateHashesOf(latestPass()),
            Counts = () => WhatThePeersDid(latestPass()),
        };

    private Action<long> StartTheFourWorldsAlone(TimeProvider time) =>
        ANewPassOf(ref _fourWorldsAlone, time, peered: false);

    private Action<long> StartTheFourPeers(TimeProvider time) => ANewPassOf(ref _fourPeers, time, peered: true);

    // A pass of its own for every start, as the eight-world variants have: four worlds built and filled here,
    // and the game they play put together once they stand at the size the load measures. The pass before it
    // is disposed first, so its samplers' meters and its logs' threads are gone before the next four run.
    private Action<long> ANewPassOf(ref CoreLoadPeers? latestPass, TimeProvider time, bool peered)
    {
        latestPass?.Dispose();
        var pass = new CoreLoadPeers(
            new CoreLoadModule(), _coreLoadJobs, time, peered, PeersLoadMeasuredTicks);
        latestPass = pass;
        pass.Filled();

        return _ => pass.RunTick();
    }

    // What the half's latest pass left its four worlds at, which every scenario that runs a world says
    // (work/m1-table-stores-hashing/goal.md, *Done when*, item 6). Before a pass there are no worlds, as
    // there is no world for the suite's one-world scenarios.
    private static ScenarioStateHashes StateHashesOf(CoreLoadPeers? latestPass) =>
        (latestPass ?? throw new InvalidOperationException(
            "The scenario has not run, so its worlds have no hashes.")).StateHashes();

    // What a half's run really did: the entities its four worlds hold, and the checkpoints its peers compared
    // with the mismatches they found, which are zero on the half that plays no game.
    private static Dictionary<string, long> WhatThePeersDid(CoreLoadPeers? latestPass) =>
        new(StringComparer.Ordinal)
        {
            [LiveEntityCountName] = latestPass?.LiveEntityCount ?? 0,
            [CheckpointsComparedCountName] = latestPass?.CheckpointsCompared ?? 0,
            [PeerMismatchesCountName] = latestPass?.MismatchCount ?? 0,
        };

    // The last pass of each half holds four worlds whose logs and samplers end with the suite. The pool they
    // ran on is the suite's own and ends with the eight-world variants (DisposeCoreLoadWorlds).
    private void DisposePeersLoad()
    {
        _fourWorldsAlone?.Dispose();
        _fourPeers?.Dispose();
    }
}

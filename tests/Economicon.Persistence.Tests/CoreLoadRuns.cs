// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence.Tests;

/// <summary>
/// Recordings of the <c>core-load</c> world for the tests that pin what a bisect of two runs costs: the
/// scenario's shape - its archetypes, its ten visit passes, its churn and its folded field store - at a size
/// a test can play in seconds, with the desync demo beside it so that one run can be made to part ways from
/// the other at a chosen tick by the one command the demo registers.
/// </summary>
internal static class CoreLoadRuns
{
    /// <summary>How often these runs checkpoint, which is the interval the goal's count is stated for.</summary>
    internal const int CheckpointInterval = 100;

    /// <summary>The run plants nothing and so holds the state the other one parts ways from.</summary>
    internal const long NothingPlanted = -1;

    // The scenario's shape at a size a test can play: the entities spread over its four archetypes, the churn
    // over them too, and a field store small enough to fold in a tick (as BenchWorldHashCadenceTests runs it).
    private const int Entities = 400;
    private const int ChurnPerTick = 40;
    private const int FieldRows = 64;

    // The load's entities, the four the demo spawns, and room for a tick's spawns before its removals.
    private const int MaximumLiveEntityIds = 1_024;

    private const int Slot = 0;

    private static readonly NamespacedId[] CommandTypes = [DesyncDemoModule.PlantId];

    /// <summary>The modules these runs are played by, which a playback must be given under these ids.</summary>
    internal static IModule? TheLoadAndTheDemo(NamespacedId id) =>
        id == new NamespacedId("engine:core-load") ? new CoreLoadModule(Entities, ChurnPerTick, FieldRows)
        : id == new NamespacedId("engine:desync-demo") ? new DesyncDemoModule()
        : null;

    /// <summary>
    /// Records <paramref name="ticks"/> ticks of the load, planting one more in the demo's ledger at tick
    /// <paramref name="plantedAt"/>: from that tick on this run's state differs from a run of the same
    /// length that planted nothing, in that one field and in no other.
    /// </summary>
    internal static Replay ReplayOf(int ticks, long plantedAt = NothingPlanted)
    {
        using var host = new SnapshotHost(
            checkpointInterval: CheckpointInterval, maximumLiveEntityIds: MaximumLiveEntityIds);
        var load = new CoreLoadModule(Entities, ChurnPerTick, FieldRows);
        var demo = new DesyncDemoModule();
        var builder = host.Builder(load, demo);
        var world = builder.Build();
        var inputs = ReplayWorldInputs.Of(builder);
        using var written = new MemoryStream();
        using (var replay = new ReplayWriter(
            written, inputs, ModulesOf(load, demo), CommandTypes, commandLogCopy: null))
        {
            Recorded(replay, world, ticks, plantedAt);
        }

        return Replays.ReadFrom(written.ToArray());
    }

    private static ReplayModule[] ModulesOf(CoreLoadModule load, DesyncDemoModule demo) =>
        [new(load.Id, load.Version), new(demo.Id, demo.Version)];

    private static void Recorded(ReplayWriter replay, World world, int ticks, long plantedAt)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            if (tick == plantedAt)
            {
                world.Submit(
                    DesyncDemoModule.PlantId,
                    Slot,
                    tick,
                    tick,
                    new DesyncPlant(DesyncDemoModule.PlantsInTheLedger),
                    DesyncPlant.Write);
                replay.CommandLog.Record(world.GetQueuedCommand(world.QueuedCommandCount - 1));
            }

            world.Advance();
            Checkpointed(replay, world, tick, ticks);
        }
    }

    // The rule econ run records a replay by: every checkpoint tick's final hash, and the last tick's own hash
    // so that a run ending between checkpoints still says where it ended.
    private static void Checkpointed(ReplayWriter replay, World world, long tick, long ticks)
    {
        if (tick % CheckpointInterval == 0)
        {
            replay.Checkpoint(tick, world.FinalStateHash());
        }
        else if (tick == ticks - 1)
        {
            replay.Checkpoint(tick, world.StateHashNow());
        }
    }
}

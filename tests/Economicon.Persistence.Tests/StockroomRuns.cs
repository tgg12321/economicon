// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A recording of the stand-in mod's own scenario, for the tests that scrub one from the tools: the mod's
/// module alone, at the seed, the length and the checkpoint interval its scenario file asks for
/// (<c>testmods/TestMod/scenarios/stockroom.json</c>), recorded the way <c>econ run</c> records a replay.
/// The mod registers a store, a metric series and a system of its own through the public module API, so a
/// playback of this holds all three and the tools show them beside the engine's own
/// (work/m5-replay-scrubber/goal.md, <i>Moddability</i>).
/// </summary>
internal static class StockroomRuns
{
    /// <summary>The ticks the mod's scenario runs, which is the recording's length.</summary>
    internal const int Ticks = 10;

    /// <summary>The checkpoint interval the mod's scenario asks for, which a playback compares its hash at.</summary>
    internal const int CheckpointInterval = 5;

    /// <summary>The seed the mod's scenario runs at.</summary>
    private const ulong Seed = 11;

    /// <summary>
    /// The module the recording is played by, which a playback must be given under the ID the mod's own
    /// scenario names it by. Nothing of the engine names it: the recording carries the ID and a program
    /// building a playback hands back the module behind it, which is what a game does for a mod.
    /// </summary>
    internal static IModule? TheMod(NamespacedId id) =>
        id == new NamespacedId(TestMod.StockroomModule.Named) ? new TestMod.StockroomModule() : null;

    /// <summary>Records the mod's scenario as a run of it, with no command of any kind in it.</summary>
    internal static Replay ReplayOfTheScenario()
    {
        using var host = new SnapshotHost(checkpointInterval: CheckpointInterval, seed: Seed);
        var stockroom = new TestMod.StockroomModule();
        var builder = host.Builder(stockroom);
        var world = builder.Build();
        using var written = new MemoryStream();
        using (var replay = new ReplayWriter(
            written,
            ReplayWorldInputs.Of(builder),
            [new ReplayModule(stockroom.Id, stockroom.Version)],
            commandTypes: [],
            commandLogCopy: null))
        {
            for (var tick = 0; tick < Ticks; tick++)
            {
                world.Advance();
                Checkpointed(replay, world, tick);
            }
        }

        return Replays.ReadFrom(written.ToArray());
    }

    // The rule econ run records a replay by: every checkpoint tick's final hash, and the last tick's own hash
    // so that a run ending between checkpoints still says where it ended.
    private static void Checkpointed(ReplayWriter replay, World world, long tick)
    {
        if (tick % CheckpointInterval == 0)
        {
            replay.Checkpoint(tick, world.FinalStateHash());
        }
        else if (tick == Ticks - 1)
        {
            replay.Checkpoint(tick, world.StateHashNow());
        }
    }
}

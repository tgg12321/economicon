// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Jobs;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The hash cadence the worlds <c>econ bench</c> measures are built with, for the hosts that build a world
/// of their own rather than through the suite: the per-store hash of every tick belongs to a debug run, as
/// the store access check does, so a pass measures the tick players get (work/m2-replays/goal.md, *Done
/// when*, "off in <c>econ bench</c>'s Release runs, the same switch as M1's store access check"). The
/// suite's own worlds are covered beside the store access check in <see cref="EngineSuiteTests"/>.
/// </summary>
public class BenchWorldHashCadenceTests
{
    // The autosave-load run's shape at a size the fast tier can build, as the writer tests use it.
    private const int Entities = 400;
    private const int ChurnPerTick = 40;
    private const int FieldRows = 64;
    private const int ChunkSize = 16;
    private const int Threads = 2;
    private const int GridWidth = 8;
    private const int GridHeight = 4;
    private const int WarmUpTicks = 30;
    private const int MeasuredTicks = 100;
    private const int SaveEveryTicks = 10;
    private const int SaveCount = (WarmUpTicks + MeasuredTicks) / SaveEveryTicks;
    private const int ChunkBytes = 64;

    // The bug this catches: the run's world built with the hash-every-store-every-tick switch left on, which
    // is a cadence no release run has, so its budget would be measured against work players never pay for
    // and the release cadence would be measured nowhere (adversary round 1, finding 5).
    [Test]
    public void AutosaveLoad_TheWorldItBuilds_DoesNotHashEveryStoreEveryTick()
    {
        using var jobs = new JobScheduler(Threads);
        using var load = new AutosaveLoad(
            TimeProvider.System,
            jobs,
            new AutosaveLoadRun(
                new CoreLoadModule(Entities, ChurnPerTick, FieldRows),
                new AutosaveLoadModule(GridWidth, GridHeight),
                Threads,
                ChunkSize,
                WarmUpTicks,
                MeasuredTicks),
            new AutosaveSaving(
                EveryTicks: SaveEveryTicks,
                PooledCopies: SaveCount,
                ChunkSizeBytes: ChunkBytes,
                MaxChunkBytes: ChunkBytes,
                MaxUncompressedBytes: 1 << 20),
            static () => new MemoryStream());

        Assert.Multiple(() =>
        {
            Assert.That(load.World.HashesEveryStoreEveryTick, Is.False, "hashes every store every tick");

            // And that it changes no hash the run compares: every tick of the run is a checkpoint, and a
            // checkpoint hashes every store whatever its interval.
            Assert.That(load.World.CheckpointInterval, Is.EqualTo(1), "checkpoint interval");
        });
    }
}

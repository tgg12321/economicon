// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// A hash interval of a mod's own (testmods/TestMod, FloorModule): the mod asks for its grid store to be
/// hashed every few ticks through the same registration the engine's own modules use, and the world honours
/// it exactly as it honours the engine's. The checkpoints the trail records still hold the mod's store at
/// every one of them, so what two runs of the mod are compared by does not change
/// (work/m2-replays/goal.md, "A mod can use it").
/// </summary>
public class FloorHashIntervalTests
{
    // Far enough apart that tick 0 is the only checkpoint the first test reaches, so what it watches is the
    // hashing between checkpoints and nothing else.
    private const int CheckpointsFarApart = 100;

    private const int Ticks = 9;

    // A checkpoint interval the mod's own does not line up with, so a checkpoint falls on a tick the floor
    // is not due to be hashed at.
    private const int CheckpointsEveryThird = 3;

    [Test]
    public void Advance_OfARunAtItsOwnStoreHashInterval_HashesTheModsFloorAtTheIntervalTheModAskedFor()
    {
        using var world = WorldOfTheModsFloor(CheckpointsFarApart, hashesEveryStoreEveryTick: false);

        Advance(world.World, Ticks);

        Assert.That(
            world.World.GetStore(FloorModule.Floor).HashCount,
            Is.EqualTo(3),
            $"ticks 0, {FloorModule.HashedEvery} and {FloorModule.HashedEvery * 2} of the nine");
    }

    [Test]
    public void Advance_ToACheckpointTheModsIntervalDoesNotFallOn_HashesTheModsFloorThere()
    {
        using var world = WorldOfTheModsFloor(CheckpointsEveryThird, hashesEveryStoreEveryTick: false);

        Advance(world.World, CheckpointsEveryThird + 1);

        var floor = world.World.GetStore(FloorModule.Floor);
        Assert.Multiple(() =>
        {
            Assert.That(floor.HashCount, Is.EqualTo(2), "tick 0 and the checkpoint of tick 3");
            Assert.That(floor.WrittenSinceItsLastHash, Is.False, "the checkpoint hashed what tick 3 wrote");
            Assert.That(
                TheTrailOf(world.World),
                Does.Contain(new HashTrailEntry(CheckpointsEveryThird, FloorModule.Floor, floor.Hash())),
                "the checkpoint holds the mod's store, as it holds every store");
        });
    }

    [Test]
    public void Advance_OfARunThatHashesEveryStoreEveryTickAndOneAtTheModsInterval_RecordsTheSameCheckpoints()
    {
        using var everyTick = WorldOfTheModsFloor(CheckpointsEveryThird, hashesEveryStoreEveryTick: true);
        using var atTheModsInterval = WorldOfTheModsFloor(CheckpointsEveryThird, hashesEveryStoreEveryTick: false);

        Advance(everyTick.World, Ticks);
        Advance(atTheModsInterval.World, Ticks);

        var recorded = TheTrailOf(everyTick.World);
        Assert.That(recorded, Is.Not.Empty);
        Assert.That(TheTrailOf(atTheModsInterval.World), Is.EqualTo(recorded));
    }

    private static HashTrailEntry[] TheTrailOf(World world)
    {
        var trail = world.HashTrail;
        var entries = new HashTrailEntry[trail.Count];
        for (var entry = 0; entry < entries.Length; entry++)
        {
            entries[entry] = trail[entry];
        }

        return entries;
    }

    private static void Advance(World world, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }
    }

    // A world of the mod's floor alone, built the way any host builds one, with the hash settings a run of
    // the engine's own binary leaves at their defaults named here instead.
    private static ModsWorld WorldOfTheModsFloor(int checkpointInterval, bool hashesEveryStoreEveryTick)
    {
        var time = TimeProvider.System;
        var metrics = new MetricSampler(capacity: 1);
        var jobs = new JobScheduler(threadCount: 1);
        var world = new WorldBuilder([new FloorModule()])
        {
            Seed = new WorldSeed(7),
            Time = time,
            Log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information),
            Metrics = metrics,
            Profiler = new Profiler(time, capacity: 64),
            Jobs = jobs,
            ChunkSize = 1,
            MaximumLiveEntityIds = 1,
            TimedTickCapacity = 8,
            CheckpointInterval = checkpointInterval,
            StoreHashInterval = 1,
            HashesEveryStoreEveryTick = hashesEveryStoreEveryTick,
        }.Build();
        return new ModsWorld(world, metrics, jobs);
    }

    private sealed record ModsWorld(World World, MetricSampler Metrics, JobScheduler Jobs) : IDisposable
    {
        public void Dispose()
        {
            Jobs.Dispose();
            Metrics.Dispose();
        }
    }
}

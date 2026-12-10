// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// The stand-in mod's own orders (testmods/TestMod, DispatchModule): an action with its own validation, a
/// command type that runs it, and a system of the mod that runs the same action directly, all through the
/// public API of Economicon.Core and Economicon.Sim alone. The world applies the mod's command in the tick
/// it targets, refuses what the mod's validation refuses for the mod's own reason, and reports that refusal
/// in its log as it reports the engine's own.
/// </summary>
public class DispatchTests
{
    private const int Lane = 1;
    private const long Crates = 3;

    // Ticks enough for the mod's own system to fill its lane and be refused after that.
    private const int TicksPastTheLimit = (int)DispatchModule.CratesALaneHolds + 2;

    [Test]
    public void World_GivenTheModsCommand_DispatchesInTheTickItTargets()
    {
        using var run = new DispatchRun();

        run.Dispatch(tick: 1, Lane, Crates);
        run.World.Advance();
        var beforeItsTick = run.Dispatched(Lane);
        run.World.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(beforeItsTick, Is.Zero);
            Assert.That(run.Dispatched(Lane), Is.EqualTo(Crates));
            Assert.That(run.World.QueuedCommandCount, Is.Zero);
        });
    }

    [Test]
    public void World_GivenTheModsCommandOverItsLimit_ChangesNoStoreAndReportsTheModsOwnReason()
    {
        using var run = new DispatchRun();

        run.Dispatch(tick: 0, Lane, DispatchModule.CratesALaneHolds + 1);
        run.World.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(run.Dispatched(Lane), Is.Zero);
            Assert.That(run.Reasons(), Is.EqualTo(new[] { DispatchModule.LaneFull }));
        });
    }

    /// <summary>
    /// The mod's validation is part of the simulation, so two runs of the same commands reach the same state
    /// and report the same refusals: a mod that refused by what the host happened to do would part the two.
    /// </summary>
    [Test]
    public void World_GivenTheSameCommandsTwice_ReachesTheSameTrailAndTheSameReasons()
    {
        using var first = new DispatchRun();
        using var second = new DispatchRun();

        foreach (var run in new[] { first, second })
        {
            run.Dispatch(tick: 0, Lane, Crates);
            run.Dispatch(tick: 1, Lane, DispatchModule.CratesALaneHolds);
            Advance(run.World, ticks: 2);
        }

        Assert.Multiple(() =>
        {
            Assert.That(TrailOf(second.World), Is.EqualTo(TrailOf(first.World)));
            Assert.That(second.Reasons(), Is.EqualTo(first.Reasons()));
            Assert.That(first.Reasons(), Is.EqualTo(new[] { DispatchModule.LaneFull }));
        });
    }

    /// <summary>
    /// The mod's own system runs the same action, as a mod's AI does: its calls change the world without a
    /// command, and once the lane it fills is full its own calls are refused and change nothing, with
    /// nothing queued and no refusal reported.
    /// </summary>
    [Test]
    public void Run_CalledByTheModsOwnSystem_DispatchesWithoutACommandUntilItsLaneIsFull()
    {
        using var run = new DispatchRun();

        Advance(run.World, TicksPastTheLimit);

        Assert.Multiple(() =>
        {
            Assert.That(run.Dispatched(DispatchModule.LaneTheModFills), Is.EqualTo(DispatchModule.CratesALaneHolds));
            Assert.That(run.World.QueuedCommandCount, Is.Zero);
            Assert.That(run.Reasons(), Is.Empty);
        });
    }

    private static void Advance(World world, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }
    }

    private static ulong[] TrailOf(World world)
    {
        var hashes = new ulong[world.HashTrail.Count];
        for (var i = 0; i < hashes.Length; i++)
        {
            hashes[i] = world.HashTrail[i].Hash;
        }

        return hashes;
    }

    // One run of a world of the mod's dispatch desk, built the way any host builds one, with its log kept so
    // the test reads the lines the world wrote.
    private sealed class DispatchRun : IDisposable
    {
        private readonly MemoryStream _written = new();
        private readonly MetricSampler _metrics = new(capacity: 4);
        private readonly JsonLinesLog _log;
        private readonly JobScheduler _jobs = new(threadCount: 1);

        internal DispatchRun()
        {
            var time = TimeProvider.System;
            _log = new JsonLinesLog(_written, world: 1, LogLevel.Information);
            World = new WorldBuilder([new DispatchModule()])
            {
                Seed = new WorldSeed(7),
                Time = time,
                Log = _log,
                Metrics = _metrics,
                Profiler = new Profiler(time, capacity: 64),
                Jobs = _jobs,
                ChunkSize = 1,
                MaximumLiveEntityIds = 1,
                TimedTickCapacity = 8,
            }.Build();
        }

        internal World World { get; }

        internal void Dispatch(long tick, int lane, long crates) =>
            World.Submit(new Command(
                DispatchModule.Dispatch, playerSlot: 0, tick, sequence: 0, new Dispatch(lane, crates).ToBytes()));

        internal long Dispatched(int lane) =>
            ((TableStore)World.GetStore(DispatchModule.Desk)).Read<long>(DispatchModule.CratesColumn)[lane];

        // The reason on each line the world wrote, in the order they were written.
        internal string[] Reasons()
        {
            _log.Flush();
            var lines = Encoding.UTF8.GetString(_written.ToArray())
                .Split('\n', StringSplitOptions.RemoveEmptyEntries);
            var reasons = new string[lines.Length];
            for (var i = 0; i < lines.Length; i++)
            {
                using var line = JsonDocument.Parse(lines[i]);
                var message = line.RootElement.GetProperty("message").GetString()!;
                reasons[i] = message[(message.LastIndexOf(": ", StringComparison.Ordinal) + 2)..];
            }

            return reasons;
        }

        public void Dispose()
        {
            _jobs.Dispose();
            _metrics.Dispose();
            _log.Dispose();
            _written.Dispose();
        }
    }
}

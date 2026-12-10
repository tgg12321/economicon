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

    /// <summary>
    /// A pack outside the mod reacts to it: the mod publishes its own sim event when crates go down a lane,
    /// and a module that names only the event type's ID reads it in the tick it was published in - the
    /// command's dispatch in the tick the command targeted, and the mod's own system's in every tick.
    /// </summary>
    [Test]
    public void World_GivenTheModsCommand_PublishesTheModsEventToAnotherPackInTheSameTick()
    {
        var seen = new List<(long Tick, Dispatched Dispatch)>();
        using var run = new DispatchRun(new CrateWatchModule(seen));

        run.Dispatch(tick: 1, Lane, Crates);
        Advance(run.World, ticks: 2);

        Assert.That(seen, Is.EqualTo(new[]
        {
            (0L, new Dispatched(DispatchModule.LaneTheModFills, Crates: 1)),
            (1L, new Dispatched(Lane, Crates)),
            (1L, new Dispatched(DispatchModule.LaneTheModFills, Crates: 1)),
        }));
    }

    // The mod's event type is outbound, so the host takes the tick's dispatches when the tick closes, as
    // presentation and a log do.
    [Test]
    public void World_AfterATickOfTheModsDispatches_GivesTheHostThatTicksEvents()
    {
        var watch = new CrateWatchModule([]);
        using var run = new DispatchRun(watch);

        run.Dispatch(tick: 0, Lane, Crates);
        run.World.Advance();

        Assert.That(watch.Dispatches!.OutboundLastTick.ToArray(), Is.EqualTo(new[]
        {
            new Dispatched(Lane, Crates),
            new Dispatched(DispatchModule.LaneTheModFills, Crates: 1),
        }));
    }

    /// <summary>
    /// A refused dispatch of the mod's leaves the engine's rejection event carrying the mod's own reason, so
    /// a pack or a host learns why without reading the log. The mod's validation is part of the simulation,
    /// so two runs of the same command give the same event.
    /// </summary>
    [Test]
    public void World_GivenTheModsCommandOverItsLimit_GivesTheHostARejectionCarryingTheModsOwnReason()
    {
        var watch = new CrateWatchModule([]);
        var twinWatch = new CrateWatchModule([]);
        using var run = new DispatchRun(watch);
        using var twin = new DispatchRun(twinWatch);

        run.Dispatch(tick: 0, Lane, DispatchModule.CratesALaneHolds + 1);
        twin.Dispatch(tick: 0, Lane, DispatchModule.CratesALaneHolds + 1);
        run.World.Advance();
        twin.World.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(watch.Rejections!.OutboundLastTick.ToArray(), Is.EqualTo(new[]
            {
                new CommandRejected(
                    DispatchModule.Dispatch.Key,
                    PlayerSlot: 0,
                    TargetTick: 0,
                    Sequence: 0,
                    new NamespacedId(DispatchModule.LaneFull).Key),
            }));
            Assert.That(
                twinWatch.Rejections!.OutboundLastTick.ToArray(),
                Is.EqualTo(watch.Rejections!.OutboundLastTick.ToArray()));
        });
    }

    /// <summary>
    /// The mod's own tunable, registered through the public API alone: a set of it applies in the tick the
    /// command targets, before the mod's system runs, so what the mod does in that tick changes. The bug
    /// this catches is a value read once at the world's build, or one that lands a tick late.
    /// </summary>
    [Test]
    public void World_GivenASetOfTheModsTunable_ChangesWhatItsOwnSystemSendsInTheTargetTick()
    {
        using var run = new DispatchRun();

        run.SetCratesATick(tick: 1, DispatchModule.MostCratesATick);
        run.World.Advance();
        var afterTheDefaultTick = run.Dispatched(DispatchModule.LaneTheModFills);
        run.World.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(afterTheDefaultTick, Is.EqualTo(DispatchModule.CratesATickByDefault));
            Assert.That(
                run.Dispatched(DispatchModule.LaneTheModFills),
                Is.EqualTo(DispatchModule.CratesATickByDefault + DispatchModule.MostCratesATick));
        });
    }

    /// <summary>
    /// The mod's tunable is on the world for a host or an agent to read, with the range and the default the
    /// mod named and the value the commands left: nothing of the engine's knows what the mod's tunable is.
    /// </summary>
    [Test]
    public void GetTunable_OfAWorldOfTheMod_ListsTheModsTunableWithItsRangeAndValue()
    {
        using var run = new DispatchRun();

        run.SetCratesATick(tick: 0, DispatchModule.MostCratesATick);
        run.World.Advance();

        var listed = new TunableSetting[run.World.TunableCount];
        for (var i = 0; i < listed.Length; i++)
        {
            listed[i] = run.World.GetTunable(i);
        }

        Assert.That(listed, Is.EqualTo(new[]
        {
            new TunableSetting(
                DispatchModule.CratesATick,
                TunableValueType.Whole,
                DispatchModule.FewestCratesATick,
                DispatchModule.MostCratesATick,
                DispatchModule.MostCratesATick),
        }));
    }

    /// <summary>
    /// A set outside the range the mod named is refused by the engine, not by the mod: the mod states its
    /// range once in its registration and never checks a value again.
    /// </summary>
    [Test]
    public void World_GivenASetOfTheModsTunableOutsideItsRange_ChangesNothingAndReportsTheEnginesReason()
    {
        using var run = new DispatchRun();

        run.SetCratesATick(tick: 0, DispatchModule.MostCratesATick + 1);
        run.World.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(
                run.Dispatched(DispatchModule.LaneTheModFills),
                Is.EqualTo(DispatchModule.CratesATickByDefault));
            Assert.That(run.Reasons(), Is.EqualTo(new[] { Tunables.OutOfRange }));
        });
    }

    /// <summary>
    /// The mod's own payload struct, read by the reader the build generated into it: bytes that are not one
    /// of its dispatches are rejected with the engine's reason and change nothing, so a peer or an old
    /// command log cannot fail a tick of the mod's world. The mod writes no check of its own.
    /// </summary>
    [TestCase(Dispatch.ByteCount - 1, TestName = "cut short of its last byte")]
    [TestCase(Dispatch.ByteCount + 1, TestName = "with a byte after it")]
    public void World_GivenBytesThatAreNotOneOfTheModsDispatches_ChangesNothingAndReportsTheEnginesReason(
        int bytes)
    {
        using var run = new DispatchRun();

        run.World.Submit(new Command(
            DispatchModule.Dispatch, playerSlot: 0, targetTick: 0, sequence: 0, new byte[bytes]));
        run.World.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(
                run.Dispatched(DispatchModule.LaneTheModFills),
                Is.EqualTo(DispatchModule.CratesATickByDefault));
            Assert.That(run.Reasons(), Is.EqualTo(new[] { CommandRejections.UnreadablePayload }));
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

        internal DispatchRun(params IModule[] alongside)
        {
            var time = TimeProvider.System;
            _log = new JsonLinesLog(_written, world: 1, LogLevel.Information);
            World = new WorldBuilder([new DispatchModule(), .. alongside])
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
            World.Submit(
                DispatchModule.Dispatch,
                playerSlot: 0,
                tick,
                sequence: 0,
                new Dispatch(lane, crates),
                TestMod.Dispatch.Write);

        /// <summary>Sets the mod's tunable for <paramref name="tick"/>, as a host or a console does.</summary>
        internal void SetCratesATick(long tick, long crates) =>
            World.Submit(
                new NamespacedId(Tunables.CommandType),
                playerSlot: 0,
                tick,
                sequence: 0,
                SetTunable.Of(DispatchModule.CratesATick, crates),
                SetTunable.Write);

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

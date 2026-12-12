// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The engine module that runs the <c>command-load</c> world: what one of its ticks really applies, rejects,
/// publishes and reads, that two runs of the same commands leave the same state, and that submitting and
/// applying a tick's full load allocate nothing. The scenario built on it is in Economicon.Cli.
/// </summary>
// Allocation.Measure counts one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class CommandLoadTests
{
    // 100 measured ticks after warm-up of the module's own per-tick load - 1,000 commands and 10,000 events -
    // which keeps the allocation proof inside the fast tier's second. The scenario runs 1,001 of them.
    private const int WarmUpTicks = 10;
    private const int MeasuredTicks = 100;

    /// <summary>The ticks of the trail the two-world proof compares.</summary>
    private const int HashTicksKept = 8;

    /// <summary>The commands of one tick that the action applies: nine in ten of those submitted.</summary>
    private const int AppliedPerTick = CommandLoadModule.OrdersPerTick - CommandLoadModule.RejectedPerTick;

    [Test]
    public void Advance_WithATicksCommandsAndEvents_AppliesNineInTenAndRejectsTheRest()
    {
        using var host = new CommandLoadWorld();
        var world = host.World;

        host.SubmitATicksOrders();
        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(host.Module.CommandsApplied, Is.EqualTo(AppliedPerTick));
            Assert.That(host.Module.CommandsRejected, Is.EqualTo(CommandLoadModule.RejectedPerTick));
            Assert.That(host.Module.EventsPublished, Is.EqualTo(CommandLoadModule.EventsPerTick));
            Assert.That(host.Module.EventsRead, Is.EqualTo(CommandLoadModule.EventsPerTick));

            // A tenth of what was submitted, which is the shape the scenario's report states.
            Assert.That(
                host.Module.CommandsRejected * 10, Is.EqualTo((long)CommandLoadModule.OrdersPerTick));

            // The applied orders reached the store, and the events the reader folded reached theirs: a tick
            // that counted its work without doing it is caught here.
            Assert.That(host.Module.OrderTotal, Is.Not.Zero);
            Assert.That(host.Module.EventTotal, Is.Not.Zero);

            // The queue is empty again: a command of tick 0 does not apply twice.
            Assert.That(world.QueuedCommandCount, Is.Zero);
        });
    }

    // The row comes from a payload a player, a peer or a save wrote, so an order for a row the load does not
    // have is rejected and changes nothing: without that check the apply step would reach past the store's
    // rows for whatever number the bytes held and fail the tick instead.
    [Test]
    public void Advance_WithAnOrderForARowTheLoadDoesNotHave_RejectsItAndChangesNoStore()
    {
        using var host = new CommandLoadWorld();

        host.SubmitOneOrder(new CommandLoadOrder(CommandLoadModule.Rows, Amount: 5));
        host.World.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(host.Module.CommandsApplied, Is.Zero);
            Assert.That(host.Module.CommandsRejected, Is.EqualTo(1));
            Assert.That(host.Module.OrderTotal, Is.Zero);
        });
    }

    /// <summary>
    /// Two worlds given the same commands tick by tick leave the same hash trail, so the scenario measures a
    /// run that is the same on every machine (the determinism rule).
    /// </summary>
    [Test]
    public void Advance_WithTheSameCommandsInTwoWorlds_LeavesTheSameHashTrail()
    {
        using var first = new CommandLoadWorld();
        using var second = new CommandLoadWorld();

        var one = first.AdvancedThrough(ticks: 3);
        var other = second.AdvancedThrough(ticks: 3);

        Assert.That(other, Is.EqualTo(one));
    }

    /// <summary>
    /// Submitting a tick's thousand commands and running the tick that applies them, publishes its ten
    /// thousand events and reads them all allocate nothing after warm-up. A byte here is a byte every tick
    /// of a game would allocate (goal.md, *Performance*); the same zero at the scenario's size, on the tick
    /// thread and the pool's, is held by <c>econ bench</c>.
    /// </summary>
    [Test]
    public void SubmitAndAdvance_OfACommandLoadTickAfterWarmUp_AllocatesNothing()
    {
        using var host = new CommandLoadWorld();

        var allocated = Allocation.Measure(WarmUpTicks, MeasuredTicks, _ => host.SubmitAndAdvance());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);

            // Nothing was skipped: every run submitted and applied its tick's load.
            Assert.That(host.World.Tick, Is.EqualTo(WarmUpTicks + MeasuredTicks));
            Assert.That(
                host.Module.CommandsApplied, Is.EqualTo((long)AppliedPerTick * (WarmUpTicks + MeasuredTicks)));
        });
    }

    /// <summary>
    /// A world of the <c>command-load</c> module alone, built the way the benchmark scenario builds one: the
    /// queue holds exactly a tick of commands, the event types a tick of events, and the log allows every
    /// rejection line of a tick.
    /// </summary>
    private sealed class CommandLoadWorld : IDisposable
    {
        private readonly JobScheduler _jobs = new(threadCount: 1);
        private readonly JsonLinesLog _log;
        private readonly MetricSampler _metrics;

        // Read once here, as a host reads the ID of every command type it submits: building one per submit
        // allocates 72 bytes a call, which is 10.4 MB over this proof's ticks (progress.md, T9 and T10).
        private readonly NamespacedId _orderType = CommandLoadModule.OrderId;

        internal CommandLoadWorld()
        {
            _log = new JsonLinesLog(
                Stream.Null, world: 1, LogLevel.Information, CommandLoadModule.LogLinesPerTick);
            _metrics = new MetricSampler(capacity: 8);
            Module = new CommandLoadModule();
            World = new WorldBuilder([Module])
            {
                Seed = new WorldSeed(1),
                Time = TimeProvider.System,
                Log = _log,
                Metrics = _metrics,
                Profiler = new Profiler(TimeProvider.System, capacity: 8),
                Jobs = _jobs,
                ChunkSize = 1_024,
                MaximumLiveEntityIds = 1,
                TimedTickCapacity = 1,
                CheckpointInterval = 1,

                // Several ticks of the trail, so the proof of two equal runs compares more than one tick;
                // the scenario's own world keeps the one tick its report reads.
                HashTickCapacity = HashTicksKept,
                CommandCapacity = CommandLoadModule.OrdersPerTick,
                CommandPayloadByteCapacity = CommandLoadModule.OrdersPerTick * CommandLoadOrder.ByteCount,
                EventCapacity = CommandLoadModule.EventsPerTick,
            }.Build();
        }

        internal CommandLoadModule Module { get; }

        internal World World { get; }

        /// <summary>Queues the thousand orders of the world's next tick, as the scenario's host does.</summary>
        internal void SubmitATicksOrders()
        {
            for (var sequence = 0; sequence < CommandLoadModule.OrdersPerTick; sequence++)
            {
                World.Submit(
                    _orderType, playerSlot: 0, World.Tick, sequence,
                    CommandLoadModule.OrderOf(sequence), CommandLoadOrder.Write);
            }
        }

        /// <summary>Queues one order of the world's next tick, for a test that submits its own.</summary>
        internal void SubmitOneOrder(in CommandLoadOrder order) =>
            World.Submit(_orderType, playerSlot: 0, World.Tick, sequence: 0, in order, CommandLoadOrder.Write);

        /// <summary>One tick of the scenario: its orders submitted, then the tick that applies them.</summary>
        internal void SubmitAndAdvance()
        {
            SubmitATicksOrders();
            World.Advance();
        }

        /// <summary>The hash trail of <paramref name="ticks"/> ticks of the world under its full load.</summary>
        internal ulong[] AdvancedThrough(int ticks)
        {
            for (var tick = 0; tick < ticks; tick++)
            {
                SubmitAndAdvance();
            }

            var trail = World.HashTrail;
            var hashes = new ulong[trail.Count];
            for (var entry = 0; entry < trail.Count; entry++)
            {
                hashes[entry] = trail[entry].Hash;
            }

            return hashes;
        }

        // The log before the stream it writes: its own thread ends once every line is in the stream.
        public void Dispose()
        {
            _jobs.Dispose();
            _metrics.Dispose();
            _log.Dispose();
        }
    }
}

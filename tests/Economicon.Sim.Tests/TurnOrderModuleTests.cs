// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The engine module whose commands do not commute: each mark one applies is written onto the end of the
/// world's trail, so the trail reads as the order its marks were applied in and two marks in the other order
/// leave another number. The multi-slot scenario built on it is in Economicon.Cli, and its proof that a tick
/// applies its commands in (player slot, sequence) order rests on this.
/// </summary>
public class TurnOrderModuleTests
{
    // Two marks a tick, from one slot or from two: enough for the order to be readable in the trail.
    private const int FirstMark = 1;
    private const int SecondMark = 2;

    // More marks than the trail's digits, so every one of them holds the highest mark.
    private const int MarksPastTheBound = 20;

    [Test]
    public void Advance_WithTwoMarksOfOneSlot_LeavesThemOnTheTrailInSequenceOrder()
    {
        using var host = new TurnOrderWorld();

        host.Submit(slot: 0, sequence: 0, FirstMark);
        host.Submit(slot: 0, sequence: 1, SecondMark);
        host.World.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(host.Module.Trail, Is.EqualTo(12));
            Assert.That(host.Module.MarksApplied, Is.EqualTo(2));
        });
    }

    /// <summary>
    /// The same two marks with their sequence numbers swapped leave another trail: the module's commands do
    /// not commute, which is what makes the multi-slot scenario's claims a proof of the order a tick applies
    /// its commands in. The bug this catches is an apply that adds or counts rather than records the order.
    /// </summary>
    [Test]
    public void Advance_WithTheSameTwoMarksInTheOtherSequenceOrder_LeavesAnotherTrail()
    {
        using var host = new TurnOrderWorld();

        host.Submit(slot: 0, sequence: 0, SecondMark);
        host.Submit(slot: 0, sequence: 1, FirstMark);
        host.World.Advance();

        Assert.That(host.Module.Trail, Is.EqualTo(21));
    }

    // The same two marks from two slots, submitted in the order the later slot's comes first: the tick
    // applies them by player slot, so the trail reads in slot order whatever order they were submitted in.
    [Test]
    public void Advance_WithAMarkOfEachOfTwoSlots_LeavesThemOnTheTrailInSlotOrder()
    {
        using var host = new TurnOrderWorld();

        host.Submit(slot: 1, sequence: 0, SecondMark);
        host.Submit(slot: 0, sequence: 0, FirstMark);
        host.World.Advance();

        Assert.That(host.Module.Trail, Is.EqualTo(12));
    }

    /// <summary>
    /// A mark comes from a payload a player, a peer or a scenario file wrote, so one the module does not have
    /// is rejected and leaves the trail alone. Without the check the trail would carry a number no reader
    /// could tell from a mark, and a scenario could not script an order the world refuses.
    /// </summary>
    [TestCase(0, TestName = "Advance_WithAMarkUnderTheLowestOne_RejectsItAndLeavesTheTrail")]
    [TestCase(TurnOrderModule.HighestMark + 1, TestName = "Advance_WithAMarkOverTheHighestOne_RejectsItAndLeavesTheTrail")]
    public void Advance_WithAMarkTheModuleDoesNotHave_RejectsItAndLeavesTheTrail(int mark)
    {
        using var host = new TurnOrderWorld();

        host.Submit(slot: 0, sequence: 0, FirstMark);
        host.Submit(slot: 0, sequence: 1, mark);
        host.World.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(host.Module.Trail, Is.EqualTo(FirstMark));
            Assert.That(host.Module.MarksApplied, Is.EqualTo(1));
            Assert.That(host.World.RejectedCommandCount, Is.EqualTo(1));
            Assert.That(
                host.World.GetRejectedCommand(0).Reason.ToString(), Is.EqualTo(TurnOrderModule.NoSuchMark));
        });
    }

    /// <summary>
    /// The trail keeps only the digits it is bound to, so a run of any length writes marks onto it without
    /// it ever climbing out of a <c>long</c>: simulation arithmetic is checked, and a number that grew
    /// without a bound would fail a tick rather than wrap.
    /// </summary>
    [Test]
    public void Advance_WithMoreMarksThanTheTrailKeeps_KeepsItsLatestOnes()
    {
        using var host = new TurnOrderWorld();

        host.MarkEveryTick(TurnOrderModule.HighestMark, ticks: MarksPastTheBound);

        Assert.That(host.Module.Trail, Is.EqualTo(TurnOrderModule.TrailBound - 1));
    }

    /// <summary>A world of the turn-order module alone, as the multi-slot scenario builds one.</summary>
    private sealed class TurnOrderWorld : IDisposable
    {
        // A tick of the multi-slot scenario hands out at most a mark for each of its four slots and a few
        // more of one slot: eight is over what any tick of it submits.
        private const int CommandsATickHolds = 8;

        private readonly JobScheduler _jobs = new(threadCount: 1);
        private readonly JsonLinesLog _log;
        private readonly MetricSampler _metrics;

        // Read once here, as a host reads the ID of every command type it submits (CommandLoadTests).
        private readonly NamespacedId _markType = TurnOrderModule.MarkId;

        internal TurnOrderWorld()
        {
            _log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information, CommandsATickHolds);
            _metrics = new MetricSampler(capacity: 8);
            Module = new TurnOrderModule();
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
                HashTickCapacity = 2,
                CommandCapacity = CommandsATickHolds,
                CommandPayloadByteCapacity = CommandsATickHolds * TurnOrderMark.ByteCount,
                EventCapacity = CommandsATickHolds,
            }.Build();
        }

        internal TurnOrderModule Module { get; }

        internal World World { get; }

        internal void Submit(int slot, long sequence, int mark) =>
            World.Submit(_markType, slot, World.Tick, sequence, new TurnOrderMark(mark), TurnOrderMark.Write);

        /// <summary>One mark of slot 0 in each of <paramref name="ticks"/> ticks.</summary>
        internal void MarkEveryTick(int mark, int ticks)
        {
            for (var tick = 0; tick < ticks; tick++)
            {
                Submit(slot: 0, sequence: 0, mark);
                World.Advance();
            }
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

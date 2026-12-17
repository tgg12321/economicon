// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The synthetic module the desync demo is built on: a ledger of four rows and four entities with a stock,
/// all of which one system raises every tick, and one command that plants a single difference - in the
/// ledger, in a stock, or nothing at all. Nothing the world does reads the planted value, so a run that
/// planted differs from one that did not in exactly the field that was planted, which is what the diff and
/// the bisect are demonstrated on (work/m2-diff-bisect/goal.md, The desync demo).
/// </summary>
public class DesyncDemoModuleTests
{
    // Far enough in that every row and every stock has moved several times, and the planted difference has
    // ticks to spread if anything the world does reads it.
    private const int TicksBeforeThePlant = 5;
    private const int TicksAfterThePlant = 5;

    [Test]
    public void Plant_WithNothingToPlant_LeavesTheWorldWhereAnUnplantedRunLeavesIt()
    {
        using var planted = new DesyncDemoWorld();
        using var unplanted = new DesyncDemoWorld();

        planted.PlantAfter(TicksBeforeThePlant, DesyncDemoModule.PlantsNothing);
        planted.Advance(TicksAfterThePlant);
        unplanted.Advance(TicksBeforeThePlant + TicksAfterThePlant + 1);

        Assert.Multiple(() =>
        {
            Assert.That(planted.Ledger(), Is.EqualTo(unplanted.Ledger()));
            Assert.That(planted.Stocks(), Is.EqualTo(unplanted.Stocks()));
        });
    }

    /// <summary>
    /// The ledger plant: one row of the table store ends one higher than the unplanted run leaves it, and
    /// every other row and every stock ends where the unplanted run leaves it. The bug this catches is a
    /// demo whose planted value is read by the tick that follows it, which would spread the difference over
    /// the world and leave the diff more than the one field that was planted.
    /// </summary>
    [Test]
    public void Plant_InTheLedger_MovesThatOneRowAndNothingElse()
    {
        using var planted = new DesyncDemoWorld();
        using var unplanted = new DesyncDemoWorld();

        planted.PlantAfter(TicksBeforeThePlant, DesyncDemoModule.PlantsInTheLedger);
        planted.Advance(TicksAfterThePlant);
        unplanted.Advance(TicksBeforeThePlant + TicksAfterThePlant + 1);

        Assert.Multiple(() =>
        {
            Assert.That(
                planted.Ledger(),
                Is.EqualTo(OneHigherAt(unplanted.Ledger(), DesyncDemoModule.PlantedRow)));
            Assert.That(planted.Stocks(), Is.EqualTo(unplanted.Stocks()));
        });
    }

    /// <summary>
    /// The stock plant: one entity's component ends one higher and nothing else moves, as the ledger plant
    /// leaves one row. It is the second of the demo's two places a difference can sit, so that the diff is
    /// shown naming an entity as well as a row of a table.
    /// </summary>
    [Test]
    public void Plant_InAStock_MovesThatOneEntitysStockAndNothingElse()
    {
        using var planted = new DesyncDemoWorld();
        using var unplanted = new DesyncDemoWorld();

        planted.PlantAfter(TicksBeforeThePlant, DesyncDemoModule.PlantsInAStock);
        planted.Advance(TicksAfterThePlant);
        unplanted.Advance(TicksBeforeThePlant + TicksAfterThePlant + 1);

        Assert.Multiple(() =>
        {
            Assert.That(planted.Ledger(), Is.EqualTo(unplanted.Ledger()));
            Assert.That(
                planted.Stocks(),
                Is.EqualTo(OneHigherAt(unplanted.Stocks(), DesyncDemoModule.PlantedEntity)));
        });
    }

    /// <summary>
    /// A plant the module has no place for is refused and leaves the world alone: the value arrives in a
    /// payload a scenario file, a peer or a player wrote, so the module states which three it has rather
    /// than reaching for whatever the bytes held.
    /// </summary>
    [TestCase(-1, TestName = "Plant_WithSomethingUnderTheThreeItHas_RefusesItAndLeavesTheWorld")]
    [TestCase(
        DesyncDemoModule.PlantsInAStock + 1,
        TestName = "Plant_WithSomethingOverTheThreeItHas_RefusesItAndLeavesTheWorld")]
    public void Plant_WithSomethingTheModuleHasNoPlaceFor_RefusesItAndLeavesTheWorld(int plants)
    {
        using var refused = new DesyncDemoWorld();
        using var unplanted = new DesyncDemoWorld();

        refused.PlantAfter(TicksBeforeThePlant, plants);
        unplanted.Advance(TicksBeforeThePlant + 1);

        Assert.Multiple(() =>
        {
            Assert.That(refused.Ledger(), Is.EqualTo(unplanted.Ledger()));
            Assert.That(refused.Stocks(), Is.EqualTo(unplanted.Stocks()));
            Assert.That(refused.World.RejectedCommandCount, Is.EqualTo(1));
            Assert.That(
                refused.World.GetRejectedCommand(0).Reason.ToString(),
                Is.EqualTo(DesyncDemoModule.NoSuchPlant));
        });
    }

    // What an unplanted run's values read as once a plant has raised the one at that place: the whole
    // expected state of a planted run, so a test names every value it expects to stand still as well.
    private static long[] OneHigherAt(long[] values, int at)
    {
        values[at] += DesyncDemoModule.PlantedAmount;
        return values;
    }

    /// <summary>A world of the desync demo alone, as each of its three scenario files builds one.</summary>
    private sealed class DesyncDemoWorld : IDisposable
    {
        // The demo plants at most one difference in a run, so one command is every command a tick of it holds.
        private const int CommandsATickHolds = 1;

        private readonly JobScheduler _jobs = new(threadCount: 1);
        private readonly JsonLinesLog _log;
        private readonly MetricSampler _metrics;

        // Read once here, as a host reads the ID of every command type it submits (CommandLoadTests).
        private readonly NamespacedId _plantType = DesyncDemoModule.PlantId;

        internal DesyncDemoWorld()
        {
            _log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information, CommandsATickHolds);
            _metrics = new MetricSampler(capacity: 8);
            Module = new DesyncDemoModule();
            World = new WorldBuilder([Module])
            {
                Seed = new WorldSeed(1),
                Time = TimeProvider.System,
                Log = _log,
                Metrics = _metrics,
                Profiler = new Profiler(TimeProvider.System, capacity: 8),
                Jobs = _jobs,
                ChunkSize = 1_024,
                MaximumLiveEntityIds = DesyncDemoModule.Entities,
                StartingEntityRows = DesyncDemoModule.Entities,
                StartingEntityCommands = DesyncDemoModule.Entities,
                TimedTickCapacity = 1,
                CheckpointInterval = 1,
                HashTickCapacity = 2,
                CommandCapacity = CommandsATickHolds,
                CommandPayloadByteCapacity = CommandsATickHolds * DesyncPlant.ByteCount,
                EventCapacity = CommandsATickHolds,
            }.Build();
        }

        internal DesyncDemoModule Module { get; }

        internal World World { get; }

        /// <summary>The ledger's rows as the world's ticks have left them.</summary>
        internal long[] Ledger() => Read(DesyncDemoModule.LedgerRows, Module.LedgerAt);

        /// <summary>The entities' stocks in entity order, as the world's ticks have left them.</summary>
        internal long[] Stocks() => Read(DesyncDemoModule.Entities, Module.StockAt);

        internal void Advance(int ticks)
        {
            for (var tick = 0; tick < ticks; tick++)
            {
                World.Advance();
            }
        }

        /// <summary>
        /// Runs <paramref name="ticks"/> ticks and then one more that plants <paramref name="plants"/>, as a
        /// scenario file's one command does at the tick it names.
        /// </summary>
        internal void PlantAfter(int ticks, int plants)
        {
            Advance(ticks);
            World.Submit(_plantType, playerSlot: 0, World.Tick, sequence: 0, new DesyncPlant(plants), DesyncPlant.Write);
            World.Advance();
        }

        // The log before the stream it writes: its own thread ends once every line is in the stream.
        public void Dispose()
        {
            _jobs.Dispose();
            _metrics.Dispose();
            _log.Dispose();
        }

        private static long[] Read(int count, Func<int, long> at)
        {
            var values = new long[count];
            for (var value = 0; value < count; value++)
            {
                values[value] = at(value);
            }

            return values;
        }
    }
}

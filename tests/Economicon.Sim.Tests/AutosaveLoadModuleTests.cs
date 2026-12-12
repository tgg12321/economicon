// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The module that gives the <c>autosave-load</c> world its one large slow-changing grid: the store it
/// registers, the values the setup fill leaves in it, and the tunable that gives the world a tunables store
/// for a snapshot to carry (work/m2-snapshots/goal.md, <c>autosave-load</c>).
/// </summary>
public class AutosaveLoadModuleTests
{
    // A grid the fast tier can fill in microseconds, of the same four 8-byte columns as the scenario's.
    private const int Width = 8;
    private const int Height = 4;

    [Test]
    public void Register_AtTheScenariosSize_AddsAMillionRowGridOfFourEightByteColumns()
    {
        var module = new AutosaveLoadModule();

        Assert.Multiple(() =>
        {
            Assert.That(module.Rows, Is.EqualTo(1_000_000));
            Assert.That(module.Shape, Is.EqualTo(new GridShape(1_000, 1_000)));
            Assert.That(AutosaveLoadModule.Columns, Is.EqualTo(4));
        });
    }

    [Test]
    public void Register_OfTheModule_GivesTheWorldItsGridAsAGridShapedStoreAndOneTunable()
    {
        var module = new AutosaveLoadModule(Width, Height);
        using var host = new WorldHost();
        var world = host.Build(module);

        Assert.Multiple(() =>
        {
            Assert.That(module.Grid.RowCount, Is.EqualTo(Width * Height));
            Assert.That(module.Grid.Shape, Is.EqualTo(new GridShape(Width, Height)));
            Assert.That(world.TunableCount, Is.EqualTo(1));
            Assert.That(world.GetTunable(0).Id, Is.EqualTo(AutosaveLoadModule.FillStepId));
        });
    }

    [Test]
    public void Register_OfTheModule_FillsEveryRowOfEveryGridColumnFromTheFillStep()
    {
        var module = new AutosaveLoadModule(Width, Height);
        using var host = new WorldHost();

        host.Build(module);

        var step = module.FillStep.Value;

        Assert.Multiple(() =>
        {
            for (var column = 0; column < AutosaveLoadModule.Columns; column++)
            {
                var values = module.Grid.Read<long>(column);
                Assert.That(values[0], Is.EqualTo(column), $"column {column}, row 0");
                Assert.That(
                    values[^1],
                    Is.EqualTo(((Width * Height) - 1) * step + column),
                    $"column {column}, last row");
            }
        });
    }

    [Test]
    public void Register_OfTwoModulesOfTheSameSize_FillsTheirGridsToTheSameHash()
    {
        var one = new AutosaveLoadModule(Width, Height);
        var other = new AutosaveLoadModule(Width, Height);
        using var oneHost = new WorldHost();
        using var otherHost = new WorldHost();

        oneHost.Build(one);
        otherHost.Build(other);

        Assert.That(one.Grid.Hash(), Is.EqualTo(other.Grid.Hash()));
    }

    [Test]
    public void Grid_BeforeAWorldIsBuiltFromTheModule_SaysThereIsNoGridToRead()
    {
        var module = new AutosaveLoadModule(Width, Height);

        var threw = Assert.Throws<InvalidOperationException>(() => _ = module.Grid);

        Assert.That(threw!.Message, Does.Contain(AutosaveLoadModule.GridId.ToString()));
    }

    [Test]
    public void Advance_OfAWorldOfTheModule_RehashesTheFilledGridNoMoreThanOnce()
    {
        var module = new AutosaveLoadModule(Width, Height);
        using var host = new WorldHost();
        var world = host.Build(module);
        world.Advance();
        var hashesAfterTheFirstTick = module.Grid.HashCount;

        world.Advance();
        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(module.Grid.WrittenSinceItsLastHash, Is.False);
            Assert.That(module.Grid.HashCount, Is.EqualTo(hashesAfterTheFirstTick));
        });
    }

    // A world of the module alone: nothing spawns, nothing splits its work, and every store is hashed every
    // tick, as the scenario's world hashes its own.
    private sealed class WorldHost : IDisposable
    {
        private readonly JobScheduler _jobs = new(threadCount: 1);
        private readonly JsonLinesLog _log = new(Stream.Null, world: 1, LogLevel.Information);
        private readonly MetricSampler _metrics = new(capacity: 4);

        internal World Build(AutosaveLoadModule module) =>
            new WorldBuilder([module])
            {
                Seed = new WorldSeed(1),
                Time = TimeProvider.System,
                Log = _log,
                Metrics = _metrics,
                Profiler = new Profiler(TimeProvider.System, capacity: 4),
                Jobs = _jobs,
                ChunkSize = 16,
                MaximumLiveEntityIds = 1,
                TimedTickCapacity = 1,
                HashTickCapacity = 2,
            }.Build();

        public void Dispose()
        {
            _jobs.Dispose();
            _metrics.Dispose();
            _log.Dispose();
        }
    }
}

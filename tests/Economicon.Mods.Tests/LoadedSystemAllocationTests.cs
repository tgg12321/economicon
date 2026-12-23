// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Content.Tests;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Mods.Tests;

/// <summary>
/// A mod's system costs a tick no more than an engine one: a world whose schedule holds a system that came
/// out of a pack folder allocates nothing per tick (.claude/rules/performance.md; work/m6-mod-loader/goal.md).
/// Loading reads bytes, hashes them for the fingerprint, makes a context and reflects over a type, all of
/// which allocate; none of that may reach the tick, and a delegate, a boxed value or a closure left on the
/// path from the loaded module into the schedule would show here as bytes per tick.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class LoadedSystemAllocationTests
{
    // Enough ticks that a single byte per tick shows on the count, and few enough that a floor of 40 cells
    // runs them inside the fast tier's second.
    private const int WarmUpRuns = 100;
    private const int MeasuredRuns = 10_000;

    // The pack ID the stand-in mod's module IDs sit under, and the module whose system warms its floor
    // every tick. The test knows them as text: it never names a type of the mod's.
    private const string PackId = "testmod";
    private static readonly NamespacedId TheFloorModule = new("testmod:workshop-floor");
    private static readonly NamespacedId TheFloorStore = new("testmod:floor");

    [Test]
    public void Advance_OfAWorldHoldingASystemLoadedFromAPackFolder_AllocatesNothingPerTick()
    {
        using var folder = TestFolder.Create();
        using var packs = PackSet.Open([StandInPacks.CodePackAt(folder, PackId, StandInPacks.Lockstep)]);
        var code = LoadedCode.Of(packs);
        var loaded = PackModules.Of(code);
        var floor = loaded.Modules.Single(module => module.Id == TheFloorModule).New();
        using var host = new WorldUnderTest();
        var world = host.Build([floor]);

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ => world.Advance());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(world.Tick, Is.EqualTo(WarmUpRuns + MeasuredRuns));

            // The pack's code was hashed, and hashed at load: the bytes were read and folded once, before
            // the first tick, so none of those bytes is on the count above.
            Assert.That(code.Packs.Single().Hashed.Single().Hash, Is.Not.Zero);

            // The ticks ran the mod's own system, not an empty schedule: every cell of its floor has warmed.
            Assert.That(
                ((TableStore)world.GetStore(TheFloorStore)).Read<long>(0).ToArray(),
                Has.All.GreaterThan(0));
        });
    }

    /// <summary>
    /// What a host hands the world of this test. Economicon.Sim.Tests has a fuller one of these, which is
    /// internal to that project; this is the little a floor needs.
    /// </summary>
    private sealed class WorldUnderTest : IDisposable
    {
        private readonly MemoryStream _written = new();
        private readonly JsonLinesLog _log;
        private readonly MetricSampler _metrics;
        private readonly JobScheduler _jobs = new(threadCount: 1);

        public WorldUnderTest()
        {
            _log = new JsonLinesLog(_written, world: 1, LogLevel.Information);
            _metrics = new MetricSampler(capacity: 8, ticksPerSample: 1);
        }

        public World Build(IReadOnlyList<IModule> modules) =>
            new WorldBuilder(modules)
            {
                Seed = new WorldSeed(20_261_222),
                Time = TimeProvider.System,
                Log = _log,
                Metrics = _metrics,
                Profiler = new Profiler(TimeProvider.System, capacity: 64),
                Jobs = _jobs,
                ChunkSize = 16,
                MaximumLiveEntityIds = 64,
                TimedTickCapacity = 8,
            }.Build();

        // The log before the stream it writes: its own thread ends once every line is in the stream.
        public void Dispose()
        {
            _jobs.Dispose();
            _metrics.Dispose();
            _log.Dispose();
            _written.Dispose();
        }
    }
}

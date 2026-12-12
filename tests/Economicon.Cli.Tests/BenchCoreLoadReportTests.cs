// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.IO.Hashing;
using System.Text.Json;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What <c>econ bench --json</c> reports about a <c>core-load</c> world, at a size the fast tier can run: the
/// order its systems ran in, each system's median, 99th percentile and maximum, and the world's final state
/// hash, which is the fold of the last tick's trail entry and nothing the bench works out for itself
/// (goal.md, *Done when*, "Visibility"). The full-size pass of the suite's own scenario is in EngineSuiteTests.
/// </summary>
// Apart from the fixtures that run in parallel: a measured pass reads its own byte count (TestBench).
[NonParallelizable]
public class BenchCoreLoadReportTests
{
    private const string Scenario = "test:core-load";

    // The size the shape tests of the load run at (work/m1-acceptance/progress.md, T1): 400 entities over the
    // four archetypes, 40 of them removed and spawned a tick, a field store of 64 rows, in chunks of 16 over
    // two worker threads. Ten fill ticks bring a new world to that size.
    private const int Entities = 400;
    private const int ChurnPerTick = 40;
    private const int FieldRows = 64;
    private const int ChunkSize = 16;
    private const int Threads = 2;

    /// <summary>The world's seed, which the pass and the world run beside it are both built with.</summary>
    private const ulong Seed = 7;

    /// <summary>The stores of a core-load world: the load's five and the world's own store of entity IDs.</summary>
    private const int Stores = 6;

    // Wide enough that the pass is judged on nothing but its work: a tick here costs what the clock's own
    // readings make it, and no speed is claimed from this rig (TestBench).
    private static readonly TickBudget Budget = new(
        Median: TimeSpan.FromMilliseconds(100),
        Percentile99: TimeSpan.FromMilliseconds(100),
        Maximum: TimeSpan.FromMilliseconds(100));

    // The twelve systems of the load in the order its schedule runs them: the field fold and the ten visits
    // in Update, then the churn in PostUpdate.
    private static readonly string[] TwelveSystemsInRunOrder =
    [
        DiagWorld.CommandStep,
        CoreLoadModule.FoldSystemId.ToString(),
        CoreLoadModule.VisitId(0).ToString(), CoreLoadModule.VisitId(1).ToString(),
        CoreLoadModule.VisitId(2).ToString(), CoreLoadModule.VisitId(3).ToString(),
        CoreLoadModule.VisitId(4).ToString(), CoreLoadModule.VisitId(5).ToString(),
        CoreLoadModule.VisitId(6).ToString(), CoreLoadModule.VisitId(7).ToString(),
        CoreLoadModule.VisitId(8).ToString(), CoreLoadModule.VisitId(9).ToString(),
        CoreLoadModule.ChurnId.ToString(),
    ];

    [Test]
    public void BenchJson_ACoreLoadPass_CarriesEverySystemInRunOrderWithItsThreeTimes()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");
        BaselineFile.ReadFrom(path).Record(TestBench.Machine, Scenario, new ScenarioBaseline(0, 0, 0));
        using var pass = new SmallCoreLoadScenario();

        var run = TestBench.Run(["bench", "test", "--json", "--baselines", path], clock => [pass.Scenario(clock)]);

        Assert.That(run.Error, Is.Empty);
        using var report = JsonDocument.Parse(run.Output);
        var systems = report.RootElement.GetProperty("scenarios").EnumerateArray().Single()
            .GetProperty("systems");

        Assert.That(
            systems.EnumerateArray().Select(system => system.GetProperty("system").GetString()),
            Is.EqualTo(TwelveSystemsInRunOrder));

        // The clock is a microsecond later at each reading, so every system of every tick took time: a
        // report that read no time for a system, or read one tick's time for all of them, is caught here.
        foreach (var system in systems.EnumerateArray())
        {
            var median = system.GetProperty("medianNanoseconds").GetInt64();
            Assert.That(median, Is.GreaterThan(0), system.GetProperty("system").GetString());
            Assert.That(system.GetProperty("percentile99Nanoseconds").GetInt64(), Is.GreaterThanOrEqualTo(median));
            Assert.That(
                system.GetProperty("maximumNanoseconds").GetInt64(),
                Is.GreaterThanOrEqualTo(system.GetProperty("percentile99Nanoseconds").GetInt64()));
        }

        Assert.That(run.ExitCode, Is.Zero);
    }

    /// <summary>
    /// The final state hash the report carries is the fold of the last tick's trail entry, and the fold of a
    /// world of the same seed and size advanced the same number of ticks outside the bench - its fill ticks,
    /// then the pass's warm-up and measured ticks - reaches the same number. Each pass starts a new world, so
    /// the hash says exactly which ticks ran.
    /// </summary>
    [Test]
    public void BenchJson_ACoreLoadPass_CarriesTheFoldOfTheLastTrailEntryOfThatWorldsTicks()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");
        BaselineFile.ReadFrom(path).Record(TestBench.Machine, Scenario, new ScenarioBaseline(0, 0, 0));
        using var pass = new SmallCoreLoadScenario();
        using var beside = new SmallCoreLoadScenario();

        var run = TestBench.Run(["bench", "test", "--json", "--baselines", path], clock => [pass.Scenario(clock)]);
        var world = beside.AWorldAdvanced(TestBench.WarmUpTicks + TestBench.MeasuredTicks);

        Assert.That(run.Error, Is.Empty);
        using var report = JsonDocument.Parse(run.Output);
        var scenario = report.RootElement.GetProperty("scenarios").EnumerateArray().Single();

        Assert.That(
            scenario.GetProperty("finalStateHash").GetString(), Is.EqualTo(Text(FoldOfTheLastTrailEntry(world))));

        // Every store of the world in that entry, in the order the fold combines them: the load's five and
        // the world's own store of entity IDs, each hashed in the last tick because every one of them was
        // written in it.
        Assert.That(scenario.GetProperty("storeHashes").GetArrayLength(), Is.EqualTo(Stores));
        Assert.That(run.ExitCode, Is.Zero);
    }

    private static string Text(ulong hash) => FormattableString.Invariant($"0x{hash:X16}");

    // xxHash3, by the package itself, of the hashes the trail's last entry holds, each written out as eight
    // little-endian bytes: the number is worked out here from the trail's public read, not by the world.
    private static ulong FoldOfTheLastTrailEntry(World world)
    {
        var trail = world.HashTrail;
        var bytes = new byte[trail.StoreCount * sizeof(ulong)];
        for (var store = 0; store < trail.StoreCount; store++)
        {
            var entry = trail[trail.Count - trail.StoreCount + store];
            BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(store * sizeof(ulong)), entry.Hash);
        }

        return XxHash3.HashToUInt64(bytes);
    }

    /// <summary>
    /// A scenario whose tick is one tick of a small <c>core-load</c> world, built through the public API of
    /// Economicon.Core and Economicon.Sim alone, as a mod's world scenario is, and reporting its systems and
    /// its state through the one path every world scenario answers by.
    /// </summary>
    private sealed class SmallCoreLoadScenario : IDisposable
    {
        private readonly CoreLoadModule _module = new(Entities, ChurnPerTick, FieldRows);
        private readonly JobScheduler _jobs = new(Threads);
        private MetricSampler? _metrics;
        private JsonLinesLog? _log;
        private World? _world;

        public BenchmarkScenario Scenario(TimeProvider time) =>
            new(BenchCoreLoadReportTests.Scenario, TestBench.WarmUpTicks, TestBench.MeasuredTicks, Budget,
                _ => Start(time))
            {
                Systems = () => WorldSystemTimes.Of(_world!),
                StateHashes = () => WorldStateHashes.Of(_world!),
            };

        /// <summary>
        /// A world of this shape, filled and then advanced <paramref name="ticks"/> times: what a pass of the
        /// scenario leaves, built outside the bench and on a clock of its own.
        /// </summary>
        public World AWorldAdvanced(int ticks)
        {
            var world = Build(TimeProvider.System);
            for (var tick = 0; tick < ticks; tick++)
            {
                world.Advance();
            }

            return world;
        }

        // The log before the stream it writes: its own thread ends once every line is in the stream.
        public void Dispose()
        {
            _jobs.Dispose();
            _metrics?.Dispose();
            _log?.Dispose();
        }

        private Action<long> Start(TimeProvider time)
        {
            var world = Build(time);
            return _ => world.Advance();
        }

        // A world of its own for every build, filled by its own ticks, which are its setup and no tick a pass
        // measures. The pass before it is disposed: a sampler holds its meters and a log its own thread.
        private World Build(TimeProvider time)
        {
            var metrics = new MetricSampler(capacity: 8);
            var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
            var world = new WorldBuilder([_module])
            {
                Seed = new WorldSeed(Seed),
                Time = time,
                Log = log,
                Metrics = metrics,
                Profiler = new Profiler(time, capacity: 64, Threads),
                Jobs = _jobs,
                ChunkSize = ChunkSize,
                MaximumLiveEntityIds = _module.Entities,
                StartingEntityRows = _module.EntitiesPerArchetype,
                StartingEntityCommands = _module.ChurnPerTick,
                TimedTickCapacity = TestBench.MeasuredTicks,

                // Every store hashed every tick, and the one hash tick the report reads: the suite's own
                // core-load world is built the same way (EngineSuite.CoreLoad.cs).
                CheckpointInterval = 1,
                HashTickCapacity = 1,
                ChecksStoreAccess = false,
            }.Build();
            for (var fill = 0; fill < _module.FillTicks; fill++)
            {
                world.Advance();
            }

            _metrics?.Dispose();
            _log?.Dispose();
            _metrics = metrics;
            _log = log;
            _world = world;

            return world;
        }
    }
}

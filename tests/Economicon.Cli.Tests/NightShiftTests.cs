// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// The stand-in mod's module in a <c>core-load</c> world (testmods/TestMod, <see cref="NightShiftModule"/>):
/// a world built from the engine's load and the mod's own pack runs the mod's system between the two engine
/// systems it named by ID, hashes the mod's store and its component into the world's trail, and leaves the
/// same trail on one worker thread and on eight. The mod's own world scenario is handed to <c>econ bench</c>
/// beside the engine suite's and is in the report with its systems and its state hash. Everything the mod
/// does here goes through the public API of Economicon.Core and Economicon.Sim, which is all a mod has.
/// </summary>
// Apart from the fixtures that run in parallel: a measured pass reads its own byte count (TestBench).
[NonParallelizable]
public class NightShiftTests
{
    // The small core-load world the mod's shift joins: 400 entities over the four archetypes, 40 of them
    // removed and spawned a tick, a field store of 64 rows, in chunks of 16. Ten fill ticks bring a new
    // world to that size, and the fast tier runs the whole of it (BenchCoreLoadReportTests runs this size).
    private const int Entities = 400;
    private const int ChurnPerTick = 40;
    private const int FieldRows = 64;
    private const int ChunkSize = 16;

    // The ticks the world runs past its fill, enough that the shift's crates are stacked, written and
    // hashed in several ticks of their own.
    private const int Ticks = 8;

    private const ulong Seed = 3;

    private const string Scenario = "testmod:night-shift";

    /// <summary>The one module the mod's own names as its dependency, by ID.</summary>
    private static readonly string[] TheEngineModule = ["engine:core-load"];

    // The thirteen systems of the world in the order its schedule runs them: the load's field fold and its
    // ten visits in Update, with the mod's shift between the last two visits, where its own before/after
    // constraint puts it, and the load's churn in PostUpdate.
    private static readonly string[] SystemsInRunOrder =
    [
        DiagWorld.CommandStep,
        CoreLoadModule.FoldSystemId.ToString(),
        CoreLoadModule.VisitId(0).ToString(), CoreLoadModule.VisitId(1).ToString(),
        CoreLoadModule.VisitId(2).ToString(), CoreLoadModule.VisitId(3).ToString(),
        CoreLoadModule.VisitId(4).ToString(), CoreLoadModule.VisitId(5).ToString(),
        CoreLoadModule.VisitId(6).ToString(), CoreLoadModule.VisitId(7).ToString(),
        CoreLoadModule.VisitId(8).ToString(),
        NightShiftModule.System.ToString(),
        CoreLoadModule.VisitId(9).ToString(),
        CoreLoadModule.ChurnId.ToString(),
    ];

    [Test]
    public void Module_TheModsOwn_IsNamedInItsOwnPackWithItsOwnVersionAndOneDependencyByName()
    {
        var mod = new NightShiftModule();

        Assert.Multiple(() =>
        {
            Assert.That(mod.Id.ToString(), Is.EqualTo("testmod:nights"));

            // The mod's own version, which is not the engine's: a pack versions itself.
            Assert.That(mod.Version, Is.EqualTo(new ModuleVersion(4, 2, 0)));
            Assert.That(mod.DependsOn.Select(module => module.ToString()), Is.EqualTo(TheEngineModule));
        });
    }

    /// <summary>
    /// The dependency is the world's to enforce, not the mod's to hope for: a world built from the mod's
    /// module without the engine module it names fails to load and says which module is missing.
    /// </summary>
    [Test]
    public void World_OfTheModsModuleWithoutTheLoad_FailsToLoadNamingTheModuleItDependsOn()
    {
        using var jobs = new JobScheduler(threadCount: 1);
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        using var metrics = new MetricSampler(capacity: 1);
        var builder = new WorldBuilder([new NightShiftModule()])
        {
            Seed = new WorldSeed(Seed),
            ChunkSize = ChunkSize,
            MaximumLiveEntityIds = NightShiftModule.Crates,
            TimedTickCapacity = 1,
            Time = TimeProvider.System,
            Log = log,
            Metrics = metrics,
            Profiler = new Profiler(TimeProvider.System, capacity: 1),
            Jobs = jobs,
        };

        Assert.That(
            () => builder.Build(),
            Throws.TypeOf<WorldLoadException>().With.Message.Contains("engine:core-load"));
    }

    [Test]
    public void World_OfTheLoadAndTheModsModule_RunsTheModsSystemBetweenTheTwoSystemsItNamedById()
    {
        using var host = new ModdedCoreLoad(threads: 1);

        var world = host.Advanced(Ticks);

        Assert.That(RunOrderOf(world), Is.EqualTo(SystemsInRunOrder));
    }

    [Test]
    public void World_OfTheLoadAndTheModsModule_HashesTheModsStoreIntoItsTrailAtEveryTick()
    {
        using var host = new ModdedCoreLoad(threads: 1);

        var world = host.Advanced(Ticks);

        Assert.That(
            TicksHashing(world, NightShiftModule.Tally),
            Is.EqualTo(Enumerable.Range(0, host.FillTicks + Ticks)));
    }

    /// <summary>
    /// The mod's entity component is hashed in every tick from the one its crates reach the world: the
    /// shift stacks them in the world's first tick through the command buffer, which the world applies in
    /// that same tick's structural-change phase, and every tick after it adds to what each crate holds.
    /// </summary>
    [Test]
    public void World_OfTheLoadAndTheModsModule_HashesTheModsComponentFromTheTickItsCratesAreStacked()
    {
        using var host = new ModdedCoreLoad(threads: 1);

        var world = host.Advanced(Ticks);

        Assert.That(
            TicksHashing(world, NightShiftModule.Crate),
            Is.EqualTo(Enumerable.Range(0, host.FillTicks + Ticks)));
    }

    [Test]
    public void World_OfTheLoadAndTheModsModule_HoldsTheCratesTheShiftStacked()
    {
        using var host = new ModdedCoreLoad(threads: 1);

        var world = host.Advanced(Ticks);

        Assert.That(world.Entities.LiveCount, Is.EqualTo(Entities + NightShiftModule.Crates));
    }

    [Test]
    public void Advance_OfTheLoadAndTheModsModule_LeavesTheTrailOneWorkerThreadLeaves()
    {
        var onOneThread = TrailOn(threads: 1);

        var onEight = TrailOn(threads: 8);

        Assert.That(onEight, Is.EqualTo(onOneThread));
    }

    /// <summary>
    /// The mod's own world scenario, handed to <c>econ bench</c> beside the engine suite's scenarios the way
    /// a mod's scenario is handed in until the mod loader exists (M6): the report lists it with the systems
    /// of its world in run order - the mod's own among them - and the world's final state hash, through the
    /// one path every world scenario answers by.
    /// </summary>
    [Test]
    public void BenchJson_TheModsWorldScenarioBesideTheEnginesSuite_ListsItWithItsSystemsAndItsStateHash()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");
        BaselineFile.ReadFrom(path).Record(TestBench.Machine, Scenario, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var mod = new NightShiftBenchmark();

        var run = TestBench.Run(
            ["bench", "testmod", "--json", "--baselines", path],
            _ => [.. engine.Scenarios(), mod.Scenario()]);

        Assert.That(run.Error, Is.Empty);
        using var report = JsonDocument.Parse(run.Output);
        var scenario = report.RootElement.GetProperty("scenarios").EnumerateArray().Single();
        Assert.Multiple(() =>
        {
            Assert.That(scenario.GetProperty("scenario").GetString(), Is.EqualTo(Scenario));
            Assert.That(scenario.GetProperty("passes").GetBoolean(), Is.True);
            Assert.That(
                scenario.GetProperty("systems").EnumerateArray()
                    .Select(system => system.GetProperty("system").GetString()),
                Is.EqualTo(SystemsInRunOrder));
            Assert.That(scenario.GetProperty("finalStateHash").GetString(), Is.Not.Empty);

            // The mod's own store and its component are among the hashes the world's last tick folded into
            // that number: a mod's state is hashed and reported like the engine's.
            Assert.That(
                scenario.GetProperty("storeHashes").EnumerateArray()
                    .Select(store => store.GetProperty("store").GetString()),
                Is.SupersetOf([NightShiftModule.Tally.ToString(), NightShiftModule.Crate.ToString()]));

            // Every tick of the pass tallied its stations: the number says so, and nothing in the mod's
            // system can be dropped while it is read here.
            Assert.That(scenario.GetProperty("produced").GetString(), Is.EqualTo(mod.Tallied.ToString(CultureInfo.InvariantCulture)));
        });
        Assert.That(run.ExitCode, Is.Zero);
    }

    private static string[] RunOrderOf(World world) =>
        [.. Enumerable.Range(0, world.SystemCount).Select(order => world.GetSystem(order).ToString())];

    // The ticks the world hashed one store in, read from the trail as a host reads it.
    private static int[] TicksHashing(World world, NamespacedId store)
    {
        var ticks = new List<int>();
        for (var entry = 0; entry < world.HashTrail.Count; entry++)
        {
            if (world.HashTrail[entry].Store == store)
            {
                ticks.Add((int)world.HashTrail[entry].Tick);
            }
        }

        return [.. ticks];
    }

    private static HashTrailEntry[] TrailOn(int threads)
    {
        using var host = new ModdedCoreLoad(threads);
        var world = host.Advanced(Ticks);
        var trail = new HashTrailEntry[world.HashTrail.Count];
        for (var entry = 0; entry < trail.Length; entry++)
        {
            trail[entry] = world.HashTrail[entry];
        }

        return trail;
    }

    /// <summary>
    /// A world of the engine's <c>core-load</c> module and the mod's own, built the way a host builds one,
    /// with the world's check on which stores a system touches left on: the mod's system is held to what it
    /// declared, as an engine system is.
    /// </summary>
    private sealed class ModdedCoreLoad : IDisposable
    {
        private readonly CoreLoadModule _load = new(Entities, ChurnPerTick, FieldRows);
        private readonly JobScheduler _jobs;
        private readonly JsonLinesLog _log;
        private readonly MetricSampler _metrics;
        private readonly World _world;

        public ModdedCoreLoad(int threads)
        {
            _jobs = new JobScheduler(threads);
            _log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
            _metrics = new MetricSampler(capacity: 4);
            _world = new WorldBuilder([_load, new NightShiftModule()])
            {
                Seed = new WorldSeed(Seed),
                Time = TimeProvider.System,
                Log = _log,
                Metrics = _metrics,
                Profiler = new Profiler(TimeProvider.System, capacity: 64, threads),
                Jobs = _jobs,
                ChunkSize = ChunkSize,
                MaximumLiveEntityIds = _load.Entities + NightShiftModule.Crates,
                StartingEntityRows = _load.EntitiesPerArchetype,
                StartingEntityCommands = _load.ChurnPerTick + NightShiftModule.Crates,
                TimedTickCapacity = 1,
                CheckpointInterval = 1,
                HashTickCapacity = _load.FillTicks + Ticks,
            }.Build();
        }

        /// <summary>The ticks a new world of this load takes to reach the size it churns at.</summary>
        public int FillTicks => _load.FillTicks;

        /// <summary>The world after its fill ticks and <paramref name="ticks"/> ticks more.</summary>
        public World Advanced(int ticks)
        {
            for (var tick = 0; tick < _load.FillTicks + ticks; tick++)
            {
                _world.Advance();
            }

            return _world;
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

// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.IO.Hashing;
using System.Text.Json;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What <c>econ bench</c> reports about an <c>autosave-load</c> run, at a size the fast tier can run: every
/// save it took with the tick it was taken in, what the background thread cost it, the bytes it was and
/// became, the collections of its measured ticks, and that each of its saves restores to the world of its own
/// tick (work/m2-snapshots/goal.md, <c>autosave-load</c>). The full-size pass is the suite's own scenario.
/// </summary>
// Apart from the fixtures that run in parallel: a measured pass reads its own byte count, and the
// collections it counts are the whole process's (TestBench).
[NonParallelizable]
public class BenchAutosaveLoadReportTests
{
    private const string Scenario = "test:autosave-load";

    // The size the shape tests of core-load run at (BenchCoreLoadReportTests), beside a grid of 32 cells.
    private const int Entities = 400;
    private const int ChurnPerTick = 40;
    private const int FieldRows = 64;
    private const int ChunkSize = 16;
    private const int Threads = 2;
    private const int GridWidth = 8;
    private const int GridHeight = 4;

    // The ticks a new world of this size takes to reach its entities, before the warm-up's own.
    private const int FillTicks = Entities / ChurnPerTick;

    // Ten saves of the measured ticks, which is the shape the suite's own thousand ticks have, and three of
    // the warm-up's.
    private const int WarmUpTicks = 30;
    private const int MeasuredTicks = 100;
    private const int SaveEveryTicks = 10;
    private const int MeasuredSaves = MeasuredTicks / SaveEveryTicks;
    private const int WarmUpSaves = WarmUpTicks / SaveEveryTicks;

    // The smallest chunk a snapshot may be written at, so even this small world is several chunks.
    private const int ChunkBytes = 64;
    private const int MaxUncompressedBytes = 1 << 20;

    private const string FileName = "baselines.jsonl";

    // Design section 9: 0 a pass.
    private const int Ok = 0;

    // Wide enough that the pass is judged on nothing but its work: a tick here costs what the clock's own
    // readings make it, and no speed is claimed from this rig.
    private static readonly TickBudget Budget = new(
        Median: TimeSpan.FromSeconds(1),
        Percentile99: TimeSpan.FromSeconds(1),
        Maximum: TimeSpan.FromSeconds(1));

    // A pooled copy for every save the run takes: ten ticks of a world this small are faster than one save
    // of it, where the suite's own hundred ticks are several times a save, so a smaller pool here would
    // refuse saves for a reason the scenario never meets.
    private static readonly AutosaveSaving Saving = new(
        EveryTicks: SaveEveryTicks,
        PooledCopies: MeasuredSaves + WarmUpSaves,
        ChunkSizeBytes: ChunkBytes,
        MaxChunkBytes: ChunkBytes,
        MaxUncompressedBytes: MaxUncompressedBytes);

    [Test]
    public void Bench_AnAutosaveLoadPass_ReportsOneSaveForEveryAutosaveOfItsMeasuredTicks()
    {
        using var pass = new SmallAutosaveLoadScenario();
        var run = Measured(pass);

        var saves = SavesIn(run.Output);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(saves, Has.Length.EqualTo(MeasuredSaves));
            Assert.That(
                NumberIn(saves[0], "tick"),
                Is.EqualTo(FillTicks + WarmUpTicks + SaveEveryTicks),
                "the tick the first measured save was taken at");
            Assert.That(
                NumberIn(saves[^1], "tick"),
                Is.EqualTo(FillTicks + WarmUpTicks + MeasuredTicks),
                "the tick the last one was taken at");
        });
    }

    [Test]
    public void Bench_AnAutosaveLoadPass_ReportsWhatEverySaveCostAndTheBytesItBecame()
    {
        using var pass = new SmallAutosaveLoadScenario();
        var run = Measured(pass);

        var first = SavesIn(run.Output)[0];

        Assert.Multiple(() =>
        {
            Assert.That(NumberIn(first, "tickNanoseconds"), Is.GreaterThan(0), "the save tick's own time");
            Assert.That(NumberIn(first, "backgroundNanoseconds"), Is.GreaterThan(0), "the background's time");
            Assert.That(NumberIn(first, "uncompressedBytes"), Is.GreaterThan(0), "the snapshot's bytes");
            Assert.That(NumberIn(first, "compressedBytes"), Is.GreaterThan(0), "the bytes written");
            Assert.That(
                NumberIn(first, "backgroundAllocatedBytes"),
                Is.GreaterThanOrEqualTo(0),
                "what the background allocated");
        });
    }

    [Test]
    public void Bench_AnAutosaveLoadPass_ReportsItsCollectionsByGenerationAndWhatTheyPausedFor()
    {
        using var pass = new SmallAutosaveLoadScenario();
        var run = Measured(pass);

        var counts = CountsIn(run.Output);

        Assert.Multiple(() =>
        {
            Assert.That(NumberIn(counts, "collectionsOfGeneration0"), Is.GreaterThanOrEqualTo(0));
            Assert.That(NumberIn(counts, "collectionsOfGeneration1"), Is.GreaterThanOrEqualTo(0));
            Assert.That(NumberIn(counts, "collectionsOfGeneration2"), Is.GreaterThanOrEqualTo(0));
            Assert.That(NumberIn(counts, "collectionPauseNanoseconds"), Is.GreaterThanOrEqualTo(0));
        });
    }

    [Test]
    public void Bench_AnAutosaveLoadPass_WroteEverySaveItAskedForAndRefusedNone()
    {
        using var pass = new SmallAutosaveLoadScenario();
        var run = Measured(pass);

        var counts = CountsIn(run.Output);

        Assert.Multiple(() =>
        {
            Assert.That(NumberIn(counts, "savesRefused"), Is.Zero, "saves refused");
            Assert.That(
                NumberIn(counts, "savesWritten"),
                Is.EqualTo(MeasuredSaves + WarmUpSaves),
                "saves written, the warm-up's among them");
            Assert.That(
                NumberIn(counts, "saveProgressDoneBytes"),
                Is.EqualTo(NumberIn(counts, "saveProgressTotalBytes")),
                "every byte of the last save done");
        });
    }

    // The bug this catches is the large slow-changing grid being rehashed every tick, which would cost the
    // suite's own pass most of its budget at the size it runs the grid (AutosaveLoadModule).
    [Test]
    public void Bench_AnAutosaveLoadPass_HashesTheLargeGridNoMoreOverItsMeasuredTicks()
    {
        using var pass = new SmallAutosaveLoadScenario();
        var run = Measured(pass);

        Assert.That(NumberIn(CountsIn(run.Output), "largeGridHashCount"), Is.Zero);
    }

    // The item this proves: each of the saves the run takes restores to a world whose state hash equals the
    // run's hash at the tick it was taken (goal.md, autosave-load, "Loads back").
    [Test]
    public void Bench_EverySaveOfAnAutosaveLoadPass_RestoresToTheWorldOfItsOwnTick()
    {
        using var pass = new SmallAutosaveLoadScenario();
        Measured(pass);
        var load = pass.Load;
        using var into = new SmallAutosaveLoadScenario();
        var restored = new ulong[MeasuredSaves];
        var ofTheRun = new ulong[MeasuredSaves];

        for (var save = 0; save < MeasuredSaves; save++)
        {
            var bytes = ((MemoryStream)load.SaveStream(save)).ToArray();
            load.ReadBack(new MemoryStream(bytes, writable: false)).RestoreInto(into.Load.World);
            restored[save] = StateHashOf(into.Load.World);
            ofTheRun[save] = load.StateHashAtSave(save);
        }

        Assert.That(restored, Is.EqualTo(ofTheRun));
    }

    // One econ bench over the one scenario, with a baseline stored for it so the missing one is not a
    // failure under test.
    private static (int ExitCode, string Output, string Error) Measured(SmallAutosaveLoadScenario pass)
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(TestBench.Machine, Scenario, new ScenarioBaseline(0, 0, 0));
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "test", "--json", "--baselines", path],
            output,
            error,
            TimeProvider.System,
            TestBench.Host,
            [pass.Scenario()]);

        return (exitCode, output.ToString(), error.ToString());
    }

    private static ulong StateHashOf(World world)
    {
        var hashes = new byte[world.StoreCount * sizeof(ulong)];
        for (var store = 0; store < world.StoreCount; store++)
        {
            BinaryPrimitives.WriteUInt64LittleEndian(
                hashes.AsSpan(store * sizeof(ulong)), world.GetStore(store).Hash());
        }

        return XxHash3.HashToUInt64(hashes);
    }

    private static JsonElement[] SavesIn(string json) =>
        [.. JsonDocument.Parse(json).RootElement
            .GetProperty("scenarios")[0]
            .GetProperty("saves")
            .EnumerateArray()];

    private static JsonElement CountsIn(string json) =>
        JsonDocument.Parse(json).RootElement.GetProperty("scenarios")[0].GetProperty("counts");

    private static long NumberIn(JsonElement of, string name) => of.GetProperty(name).GetInt64();

    // The scenario at the size above, with the run of its latest pass kept so a test can read its saves
    // back, as the small core-load scenario keeps its world (BenchCoreLoadReportTests).
    private sealed class SmallAutosaveLoadScenario : IDisposable
    {
        private readonly JobScheduler _jobs = new(Threads);
        private AutosaveLoad? _load;

        /// <summary>The run of the latest pass, which a test reads the saves of after it.</summary>
        internal AutosaveLoad Load => _load ??= Start(TimeProvider.System);

        internal BenchmarkScenario Scenario() =>
            new(BenchAutosaveLoadReportTests.Scenario, WarmUpTicks, MeasuredTicks, Budget, Of)
            {
                Counts = () => Load.Counts(),
                Saves = () => Load.Saves(),
                Faults = () => Load.Faults(),
            };

        public void Dispose()
        {
            _load?.Dispose();
            _jobs.Dispose();
        }

        private Action<long> Of(TimeProvider time)
        {
            _load?.Dispose();
            _load = null;
            return Start(time).RunTick;
        }

        private AutosaveLoad Start(TimeProvider time)
        {
            _load = new AutosaveLoad(
                time,
                _jobs,
                new AutosaveLoadRun(
                    new CoreLoadModule(Entities, ChurnPerTick, FieldRows),
                    new AutosaveLoadModule(GridWidth, GridHeight),
                    Threads,
                    ChunkSize,
                    WarmUpTicks,
                    MeasuredTicks),
                Saving,
                static () => new MemoryStream());
            return _load;
        }
    }
}

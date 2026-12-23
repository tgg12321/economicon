// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Mods;
using Economicon.Sim;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The built sample mod in a run: its pack loaded beside the sample base pack through the mod loader, its
/// module named by a scenario, and the store its system writes read back out of the run's snapshot with
/// <c>econ inspect</c> (work/m6-sample-mod/goal.md, *Done when*). Two runs of the same scenario at different
/// tick counts say what the store does from tick to tick, which one snapshot alone cannot.
/// </summary>
// Slow because the pack it reads is built from the packed feed; Allocation.Measure counts the bytes of one
// thread, so nothing else may run beside this fixture.
[Category("Slow")]
[NonParallelizable]
public class SampleCodeModRunTests
{
    /// <summary>The ticks the shorter run of the pair takes.</summary>
    private const int FewTicks = 3;

    /// <summary>The ticks the longer run takes; the difference is what the store's growth is read over.</summary>
    private const int MoreTicks = 7;

    /// <summary>
    /// What the mod's system adds to its tally each tick, as the mod's own source writes it. Held here as a
    /// number of its own: a run whose tally grew by anything else did not run the system this mod ships.
    /// </summary>
    private const long TalliedPerTick = 3;

    // Enough ticks that a single byte per tick shows on the count, and few enough that a store of one row
    // runs them in well under a second.
    private const int WarmUpTicks = 100;
    private const int MeasuredTicks = 10_000;

    // The mod's store and the one value of it this reads, written as a state query
    // (docs/formats/state-query.md): the store's ID, the row and the column.
    private const string TheTally = "sample.code:tallies/0/0";

    // The mod's module and store as text: nothing here names a type of the mod's, which is only in its pack.
    private static readonly NamespacedId TheModsModule = new("sample.code:tally");
    private static readonly NamespacedId TheModsStore = new("sample.code:tallies");

    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(3));

    // The econ built beside these tests, which is the program a player's game runs.
    private static readonly string Econ = Path.Combine(AppContext.BaseDirectory, "econ.dll");

    private ScratchFolder _folder = null!;
    private BuildResult _build = null!;
    private CommandResult _shortRun = null!;
    private CommandResult _longRun = null!;
    private CommandResult _shortTally = null!;
    private CommandResult _longTally = null!;

    [OneTimeSetUp]
    public async Task RunTheBuiltModAndReadItsStoreAsync()
    {
        _folder = ScratchFolder.CreateOutsideTheRepository();
        _build = await SampleCodeModBuild.InAsync(_folder);
        if (_build.ExitCode != 0)
        {
            return;
        }

        _shortRun = await RunAsync(FewTicks);
        _longRun = await RunAsync(MoreTicks);
        _shortTally = await InspectAsync(FewTicks);
        _longTally = await InspectAsync(MoreTicks);
    }

    [OneTimeTearDown]
    public void RemoveTheFolder() => _folder.Dispose();

    [Test]
    public void ScenarioNamingTheModsModule_BuildsTheWorldAndTicksIt()
    {
        // The module the scenario names is in no binary here: it came out of the pack the build laid out, so
        // a run that starts at all is a run the mod loader brought the mod into.
        Assert.That(_build.ExitCode, Is.Zero, _build.Output);
        Assert.Multiple(() =>
        {
            Assert.That(_shortRun.ExitCode, Is.Zero, _shortRun.Output);
            Assert.That(_longRun.ExitCode, Is.Zero, _longRun.Output);

            // The run's own report says which packs' code it was played with, hashed at load: a run that
            // named the module but found it in no pack would not be in this list.
            Assert.That(
                File.ReadAllText(TheReportOf(FewTicks)),
                Does.Contain("\"pack\":\"sample.code\""),
                _shortRun.Output);
        });
    }

    [Test]
    public void InspectOfTheRun_ShowsTheModsStoreGrowingFromTickToTick()
    {
        // The mod's own arithmetic, read out of the run's snapshot: the tally after seven ticks is four
        // steps past the tally after three. A store nobody wrote would read the same in both.
        Assert.That(_build.ExitCode, Is.Zero, _build.Output);
        Assert.Multiple(() =>
        {
            Assert.That(_shortTally.ExitCode, Is.Zero, _shortTally.Output);
            Assert.That(_longTally.ExitCode, Is.Zero, _longTally.Output);
            Assert.That(TalliedIn(_shortTally), Is.EqualTo(FewTicks * TalliedPerTick), _shortTally.Output);
            Assert.That(TalliedIn(_longTally), Is.EqualTo(MoreTicks * TalliedPerTick), _longTally.Output);
        });
    }

    [Test]
    public void AdvanceOfAWorldHoldingTheMod_AllocatesNothingPerTick()
    {
        // A mod's system costs a tick no more than an engine one (.claude/rules/performance.md). The module
        // comes out of the pack the build laid out, as it does in a run; only the ticking is in this process,
        // because the bytes of one tick can be counted on one thread alone.
        Assert.That(_build.ExitCode, Is.Zero, _build.Output);
        using var packs = PackSet.Open([TheModsPack]);
        var loaded = PackModules.Of(LoadedCode.Of(packs));
        var tally = loaded.Modules.Single(module => module.Id == TheModsModule).New();
        using var host = new WorldUnderTest();
        var world = host.Build([tally]);

        var allocated = Allocation.Measure(WarmUpTicks, MeasuredTicks, _ => world.Advance());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(world.Tick, Is.EqualTo(WarmUpTicks + MeasuredTicks));

            // The ticks ran the mod's own system and not an empty schedule: its tally has grown by a step
            // for every one of them.
            Assert.That(
                ((TableStore)world.GetStore(TheModsStore)).Read<long>(0).ToArray(),
                Is.All.EqualTo((WarmUpTicks + MeasuredTicks) * TalliedPerTick));
        });
    }

    /// <summary>The value <c>econ inspect</c> answered a query of one field with.</summary>
    private static long TalliedIn(CommandResult inspect)
    {
        using var answer = JsonDocument.Parse(inspect.StandardOutput);
        return answer.RootElement.GetProperty("value").GetInt64();
    }

    /// <summary>
    /// The sample base pack as it sits in the checkout, and the pack the mod's build laid out, both as paths
    /// a scenario file written anywhere can name.
    /// </summary>
    private static string TheBasePack => Path.Combine(Worktree.Root, "samples/SampleBasePack/pack");

    private string TheModsPack => SampleCodeModBuild.PackIn(_folder);

    private string RunsFolderFor(int ticks) =>
        _folder.PathOf(FormattableString.Invariant($"runs-{ticks}"));

    // A scenario naming the engine's def types, the base pack's module and the mod's own, over both packs.
    // The paths are rooted, which a scenario file leaves as it is, and written with forward slashes, which
    // Windows reads as well as JSON does.
    private string WriteTheScenario(int ticks) =>
        _folder.Write(
            FormattableString.Invariant($"tally-{ticks}.json"),
            FormattableString.Invariant($$"""
                {
                  "formatVersion": 3,
                  "name": "sample:code-mod",
                  "modules": [
                    { "id": "engine:defs", "version": "1.0.0" },
                    { "id": "sample:base", "version": "1.0.0" },
                    { "id": "sample.code:tally", "version": "1.0.0" }
                  ],
                  "packs": ["{{Slashed(TheBasePack)}}", "{{Slashed(TheModsPack)}}"],
                  "seed": 1,
                  "ticks": {{ticks}}
                }
                """));

    private static string Slashed(string path) => path.Replace('\\', '/');

    private async Task<CommandResult> RunAsync(int ticks) =>
        await Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "dotnet",
            [Econ, "run", WriteTheScenario(ticks), "--snapshot", "--runs", RunsFolderFor(ticks)]);

    // The snapshot the run kept, answered on with the mod's pack named: the store belongs to the mod's
    // module, so inspect needs the pack's code to build a world that holds it.
    private async Task<CommandResult> InspectAsync(int ticks) =>
        await Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "dotnet",
            [
                Econ, "inspect", TheSnapshotOf(ticks), TheTally, "--json",
                "--pack", TheBasePack, "--pack", TheModsPack,
            ]);

    private string TheSnapshotOf(int ticks) => TheRunFile(ticks, "world.snapshot");

    private string TheReportOf(int ticks) => TheRunFile(ticks, "report.json");

    // A run makes a folder named after the run inside the one it was given, so the file is found rather than
    // spelled out: which run folder it is belongs to the run, not to this test.
    private string TheRunFile(int ticks, string name) =>
        Directory.EnumerateFiles(RunsFolderFor(ticks), name, SearchOption.AllDirectories).Single();

    /// <summary>
    /// What a host hands the world the tick is counted on. Economicon.Sim.Tests has a fuller one of these,
    /// which is internal to that project; this is the little a store of one row needs.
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
                Seed = new WorldSeed(20_261_223),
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

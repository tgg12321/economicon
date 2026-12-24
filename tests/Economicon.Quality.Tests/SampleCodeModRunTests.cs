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
/// module named by a scenario, the def type its own code brings read back with <c>econ content def</c>, and
/// the store its system writes read out of the run's snapshot with <c>econ inspect</c>
/// (work/m6-sample-mod/goal.md, *Done when*). Two runs of the same scenario at different tick counts say what
/// the store does from tick to tick, which one snapshot alone cannot.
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

    // The runs of this fixture, each with a scenario, a run folder and a snapshot of its own.
    private const string Few = "few";
    private const string More = "more";
    private const string Patched = "patched";

    /// <summary>
    /// What each of the mod's defs says its row starts at and what one tick adds to it, as the mod's own def
    /// file writes them. Held here as numbers of their own: a run whose tallies grew by anything else did not
    /// read the defs this mod ships, and two rows growing by one step would not tell a per-row step from a
    /// single one.
    /// </summary>
    private static readonly (long Start, long Step)[] TheParts = [(0, 3), (10, 5)];

    /// <summary>
    /// What the data-only pack patches the first part's step to, as that pack's own def file writes it. It
    /// is none of the steps the mod ships, so a run growing by it is a run that grew by the patch.
    /// </summary>
    private const long ThePatchedStep = 7;

    // Enough ticks that a single byte per tick shows on the count, and few enough that a store of one row
    // runs them in well under a second.
    private const int WarmUpTicks = 100;
    private const int MeasuredTicks = 10_000;

    // The mod's store and the values of it this reads, written as state queries
    // (docs/formats/state-query.md): the store's ID, the row and the column.
    private const string TheFirstTally = "sample.code:tallies/0/0";

    private const string TheSecondTally = "sample.code:tallies/1/0";

    // The step column of each row: what the part's def says one tick adds, as the module read it while the
    // world was built. A patch of that field of that def is read back here.
    private const string TheFirstStep = "sample.code:tallies/0/1";

    private const string TheSecondStep = "sample.code:tallies/1/1";

    /// <summary>The def of the mod's own def type whose numbers the first row of the store starts from.</summary>
    private const string TheFirstPart = "sample.code:part-001";

    /// <summary>The def type the mod's own code registers, as its def file names it.</summary>
    private const string ThePartType = "sample.code:part";

    /// <summary>The ID of the mod's own pack, which everything it brings is named inside.</summary>
    private const string ThePacksOwnId = "sample.code";

    /// <summary>The file of the mod's pack its defs are written in, as the pack holds it.</summary>
    private const string ThePartsFile = "defs/parts.json";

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
    private CommandResult _secondTally = null!;
    private CommandResult _thePartsDef = null!;
    private CommandResult _patchedRun = null!;
    private CommandResult _patchedTally = null!;
    private CommandResult _patchedStep = null!;
    private CommandResult _unpatchedStep = null!;

    [OneTimeSetUp]
    public async Task RunTheBuiltModAndReadItsStoreAsync()
    {
        _folder = ScratchFolder.CreateOutsideTheRepository();
        _build = await SampleCodeModBuild.InAsync(_folder);
        if (_build.ExitCode != 0)
        {
            return;
        }

        string[] thePackAndTheMod = [TheBasePack, TheModsPack];
        string[] andThePatch = [.. thePackAndTheMod, ThePatchPack()];

        _shortRun = await RunAsync(Few, FewTicks, thePackAndTheMod);
        _longRun = await RunAsync(More, MoreTicks, thePackAndTheMod);
        _shortTally = await InspectAsync(Few, TheFirstTally, thePackAndTheMod);
        _longTally = await InspectAsync(More, TheFirstTally, thePackAndTheMod);
        _secondTally = await InspectAsync(More, TheSecondTally, thePackAndTheMod);
        _thePartsDef = await ContentDefAsync(TheFirstPart);

        // A run that did not finish left no snapshot to inspect; the test says what it printed instead.
        _patchedRun = await RunAsync(Patched, MoreTicks, andThePatch);
        if (_patchedRun.ExitCode != 0)
        {
            return;
        }

        _patchedTally = await InspectAsync(Patched, TheFirstTally, andThePatch);
        _patchedStep = await InspectAsync(Patched, TheFirstStep, andThePatch);
        _unpatchedStep = await InspectAsync(Patched, TheSecondStep, andThePatch);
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
                File.ReadAllText(TheReportOf(Few)),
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
            Assert.That(ValueIn(_shortTally), Is.EqualTo(TalliedAfter(FewTicks, 0)), _shortTally.Output);
            Assert.That(ValueIn(_longTally), Is.EqualTo(TalliedAfter(MoreTicks, 0)), _longTally.Output);
        });
    }

    [Test]
    public void InspectOfTheRun_ShowsEachRowStartedFromItsOwnDef()
    {
        // The second row starts where its own def says and grows by its own step, which the first row's
        // numbers do not reach: a module that read one def for every row, or none at all, would be caught
        // here and nowhere else (goal.md, *Done when*).
        Assert.That(_build.ExitCode, Is.Zero, _build.Output);
        Assert.Multiple(() =>
        {
            Assert.That(_secondTally.ExitCode, Is.Zero, _secondTally.Output);
            Assert.That(ValueIn(_secondTally), Is.EqualTo(TalliedAfter(MoreTicks, 1)), _secondTally.Output);
            Assert.That(TalliedAfter(MoreTicks, 1), Is.Not.EqualTo(TalliedAfter(MoreTicks, 0)));
        });
    }

    [Test]
    public void RunOfThePackTheModAndThePatch_ShowsThePatchedValueInTheModsStore()
    {
        // A mod can be modded: a pack carrying no code at all patches a def of the code mod's own def type,
        // and the mod's store holds the patched number instead of the one the mod shipped - the step column
        // as its def wrote it, and the tally that step drove over the run (goal.md, *Done when*).
        // The second row is the control: the patch names one def, so the other part keeps its own step, and
        // a patch that reached every def of the type would be caught here.
        Assert.That(_build.ExitCode, Is.Zero, _build.Output);
        Assert.That(_patchedRun.ExitCode, Is.Zero, _patchedRun.Output);
        Assert.Multiple(() =>
        {
            Assert.That(_patchedStep.ExitCode, Is.Zero, _patchedStep.Output);
            Assert.That(ValueIn(_patchedStep), Is.EqualTo(ThePatchedStep), _patchedStep.Output);
            Assert.That(ValueIn(_unpatchedStep), Is.EqualTo(TheParts[1].Step), _unpatchedStep.Output);

            // The patched step is what every tick of the run added, not only what the store recorded.
            Assert.That(
                ValueIn(_patchedTally),
                Is.EqualTo(TheParts[0].Start + (MoreTicks * ThePatchedStep)),
                _patchedTally.Output);

            // And the same run without the patch pack came out different, so the numbers above are the
            // patch's doing and not the mod's.
            Assert.That(ValueIn(_patchedTally), Is.Not.EqualTo(ValueIn(_longTally)));

            // Three packs went into the world, not two: a pack folder a run cannot make anything of is a
            // run played without it, and this run's numbers alone would not say which happened.
            Assert.That(_patchedRun.StandardOutput, Does.Contain("World built from 3 packs"), _patchedRun.Output);
        });
    }

    [Test]
    public void ContentOfTheModsPack_ShowsItsOwnDefTypeAndItsDefsWithThePackTheyCameFrom()
    {
        // The def type is registered by the mod's own code and by nothing in the binary this runs, so a def
        // printed under it is a def read against a def type the pack brought with it (goal.md, *Done when*).
        Assert.That(_build.ExitCode, Is.Zero, _build.Output);
        using var answer = JsonDocument.Parse(_thePartsDef.StandardOutput);
        var def = answer.RootElement.GetProperty("def");
        Assert.Multiple(() =>
        {
            Assert.That(_thePartsDef.ExitCode, Is.Zero, _thePartsDef.Output);
            Assert.That(def.GetProperty("type").GetString(), Is.EqualTo(ThePartType));
            Assert.That(def.GetProperty("id").GetString(), Is.EqualTo(TheFirstPart));
            Assert.That(def.GetProperty("pack").GetString(), Is.EqualTo("sample.code"));
            Assert.That(def.GetProperty("file").GetString(), Is.EqualTo(ThePartsFile));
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

        // The pack's own defs, read against the def type its own code registers, as a run reads them: the
        // store's rows start from them, so a world built without them would tick a tally of nothing.
        var content = ContentLoad.Of(packs, ModuleDefTypes.Of(tally), ModuleRuleValues.Of(tally));
        Assert.That(content.Errors, Is.Empty, string.Join("; ", content.Errors));
        using var host = new WorldUnderTest();
        var world = host.Build([tally], content);

        var allocated = Allocation.Measure(WarmUpTicks, MeasuredTicks, _ => world.Advance());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(world.Tick, Is.EqualTo(WarmUpTicks + MeasuredTicks));

            // The ticks ran the mod's own system and not an empty schedule: every row has grown by its own
            // def's step for every one of them.
            Assert.That(
                ((TableStore)world.GetStore(TheModsStore)).Read<long>(0).ToArray(),
                Is.EqualTo(TalliedAfterTheMeasuredTicks()));
        });
    }

    /// <summary>What the row of <paramref name="part"/> holds after <paramref name="ticks"/> ticks.</summary>
    private static long TalliedAfter(int ticks, int part) =>
        TheParts[part].Start + (ticks * TheParts[part].Step);

    private static long[] TalliedAfterTheMeasuredTicks() =>
        [.. TheParts.Select((_, part) => TalliedAfter(WarmUpTicks + MeasuredTicks, part))];

    /// <summary>The value <c>econ inspect</c> answered a query of one field with.</summary>
    private static long ValueIn(CommandResult inspect)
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

    /// <summary>
    /// The data-only sample pack that mods this one, found by the dependency its own manifest declares
    /// rather than named: no test but that pack's own may name a sample data pack
    /// (<see cref="SamplePackNamesTests"/>), and a game finds it the same way - one folder of packs among
    /// the others, with nothing of the engine's or of this fixture's knowing which one it is.
    /// </summary>
    private static string ThePatchPack()
    {
        var packs = Directory
            .EnumerateDirectories(Path.Combine(Worktree.Root, "samples"))
            .Select(sample => Path.Combine(sample, "pack"))
            .Where(pack => File.Exists(Path.Combine(pack, PackManifest.FileName))
                && DependenciesOf(pack).Contains(ThePacksOwnId, StringComparer.Ordinal))
            .ToArray();

        Assert.That(packs, Has.Length.EqualTo(1), "one sample pack depends on the mod's pack");
        return packs[0];
    }

    private static string[] DependenciesOf(string pack) =>
        [.. PackManifest
            .Read(pack, File.ReadAllBytes(Path.Combine(pack, PackManifest.FileName)))
            .Manifest!
            .Dependencies
            .Select(dependency => dependency.Id)];

    private string RunsFolderFor(string run) => _folder.PathOf("runs-" + run);

    // A scenario naming the engine's def types, the base pack's module and the mod's own, over the packs it
    // is given. The paths are rooted, which a scenario file leaves as it is, and written with forward
    // slashes, which Windows reads as well as JSON does.
    private string WriteTheScenario(string run, int ticks, IReadOnlyList<string> packs) =>
        _folder.Write(
            "tally-" + run + ".json",
            FormattableString.Invariant($$"""
                {
                  "formatVersion": 3,
                  "name": "sample:code-mod",
                  "modules": [
                    { "id": "engine:defs", "version": "1.0.0" },
                    { "id": "sample:base", "version": "1.0.0" },
                    { "id": "sample.code:tally", "version": "1.0.0" }
                  ],
                  "packs": [{{Quoted(packs)}}],
                  "seed": 1,
                  "ticks": {{ticks}}
                }
                """));

    private static string Quoted(IReadOnlyList<string> packs) =>
        string.Join(", ", packs.Select(pack => '"' + Slashed(pack) + '"'));

    private static string Slashed(string path) => path.Replace('\\', '/');

    private async Task<CommandResult> RunAsync(string run, int ticks, IReadOnlyList<string> packs) =>
        await Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "dotnet",
            [Econ, "run", WriteTheScenario(run, ticks, packs), "--snapshot", "--runs", RunsFolderFor(run)]);

    // The snapshot the run kept, answered on with that run's own packs named: the store belongs to the mod's
    // module, so inspect needs the pack's code to build a world that holds it - and the patch pack as well,
    // because the content a snapshot is read against is the content the run was played with.
    private async Task<CommandResult> InspectAsync(string run, string query, IReadOnlyList<string> packs) =>
        await Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "dotnet",
            [
                Econ, "inspect", TheSnapshotOf(run), query, "--json",
                .. packs.SelectMany(pack => new[] { "--pack", pack }),
            ]);

    // The mod's pack alone: the def type its defs are read against is the one its own code brings, so naming
    // the base pack beside it would say nothing about where that def type came from.
    private async Task<CommandResult> ContentDefAsync(string id) =>
        await Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "dotnet",
            [Econ, "content", "def", "--id", id, TheModsPack, "--json"]);

    private string TheSnapshotOf(string run) => TheRunFile(run, "world.snapshot");

    private string TheReportOf(string run) => TheRunFile(run, "report.json");

    // A run makes a folder named after the run inside the one it was given, so the file is found rather than
    // spelled out: which run folder it is belongs to the run, not to this test.
    private string TheRunFile(string run, string name) =>
        Directory.EnumerateFiles(RunsFolderFor(run), name, SearchOption.AllDirectories).Single();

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

        public World Build(IReadOnlyList<IModule> modules, ContentLoad content) =>
            new WorldBuilder(modules)
            {
                Defs = content.Database!,
                Rules = content.Rules,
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

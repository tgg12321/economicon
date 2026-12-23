// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core.Jobs;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// A scenario whose packs carry the code of the module it names (work/m6-mod-loader/goal.md, Done when, item
/// 1): <c>econ run</c> loads that pack's assembly, builds the module out of it and runs the world on it, with
/// no module of the mod in the catalog the host handed in. The run it plays is the run the same module
/// compiled into the catalog plays, which its state hash is what says.
/// </summary>
public class ScenarioModPackTests
{
    private const int Ok = 0;

    private const int ContentFaults = 1;

    // The module of the stand-in mod this plays, which the pack's assembly declares and the catalog below
    // deliberately has not: it reaches the world through the loader or not at all.
    private const string TheModulesId = "testmod:dispatch-desk";

    private const string ThePackCarryingIt = "testmod";

    // A second code pack of the same run, whose named assembly is not an assembly at all.
    private const string TheBrokenPack = "brokenmod";

    // How many presentation assemblies the pack of the paging test names beside its mod: more than that
    // scenario's page holds, so what the answer names is a page of them and not all of them.
    private const int ScreensBesideTheMod = 10;

    private static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    [Test]
    public void Run_WithAScenarioWhosePackCarriesItsModule_ExitsZero_AndTheRunsModuleListNamesThatModule()
    {
        using var packs = PackFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(DispatchScenario([packs.PackCarrying(ThePackCarryingIt, TheModsAssembly)]));

        var exitCode = RunScenario(path, new ModuleCatalog(), out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(output, Does.Contain($"1 pack: {ThePackCarryingIt} 1.0.0"));
            Assert.That(TheModulesOf(TheReportOfTheRunIn(output)), Is.EqualTo(new[] { TheModulesId }));
        });
    }

    // Done when, item 1: the module a pack brings plays the run the same module compiled into the catalog
    // plays. The hash is of the world's whole state after the last tick, so nothing the loader did to get
    // the module there - another load context, another copy of the assembly - may show up in it.
    [Test]
    public void Run_WithItsModuleFromAPack_EndsAtTheStateHashOfTheSameModuleCompiledIn()
    {
        using var packs = PackFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var fromThePack = scenarios.Write(DispatchScenario([packs.PackCarrying(ThePackCarryingIt, TheModsAssembly)]));
        var compiledIn = scenarios.Write(DispatchScenario([]));

        var loaded = RunScenario(fromThePack, new ModuleCatalog(), out var loadedSaid, out var loadedError);
        var compiled = RunScenario(
            compiledIn, new ModuleCatalog(() => new TestMod.DispatchModule()), out var compiledSaid,
            out var compiledError);

        Assert.Multiple(() =>
        {
            Assert.That((loaded, loadedError), Is.EqualTo((Ok, string.Empty)));
            Assert.That((compiled, compiledError), Is.EqualTo((Ok, string.Empty)));
            Assert.That(
                TheLastHashOf(TheReportOfTheRunIn(loadedSaid)),
                Is.EqualTo(TheLastHashOf(TheReportOfTheRunIn(compiledSaid))));
        });
    }

    // What reading the packs' code cost, which the report says so a host can see it; no budget stands over
    // it (work/m6-mod-loader/goal.md, Performance). The test clock answers a microsecond later each time it
    // is read, so a run that loaded a pack's code reports more than none, and one whose module was compiled
    // in reports none at all because nothing of it was loaded.
    [Test]
    public void Run_WithItsModuleFromAPack_ReportsWhatLoadingThatCodeCost_AndNoneWhereNoPackCarriesIt()
    {
        using var packs = PackFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var fromThePack = scenarios.Write(DispatchScenario([packs.PackCarrying(ThePackCarryingIt, TheModsAssembly)]));
        var compiledIn = scenarios.Write(DispatchScenario([]));

        var loaded = RunScenario(fromThePack, new ModuleCatalog(), out var loadedSaid, out var loadedError);
        var compiled = RunScenario(
            compiledIn, new ModuleCatalog(() => new TestMod.DispatchModule()), out var compiledSaid, out _);

        Assert.Multiple(() =>
        {
            Assert.That((loaded, loadedError), Is.EqualTo((Ok, string.Empty)));
            Assert.That(TheCodeLoadOf(TheReportOfTheRunIn(loadedSaid)), Is.GreaterThan(0));
            Assert.That(TheCodeLoadOf(TheReportOfTheRunIn(compiledSaid)), Is.Zero);
            Assert.That(compiled, Is.EqualTo(Ok));
        });
    }

    // T9: a pack carrying a mod and the private library that mod is built on plays the same run as a folder
    // and as an archive. The mod reads its library only when it registers into a world, which a host does
    // after it has made its modules and closed the packs, so an archive's files are gone by then unless the
    // bytes of everything the pack's code is built on were taken while the pack was open. The shelf the run
    // asserts on is as wide as the library says, so the run only reaches its last tick if the library was read.
    [Test]
    public void Run_WithAZipPackCarryingTheLibraryItsModIsBuiltOn_EndsAtTheStateHashOfTheSamePackAsAFolder()
    {
        using var packs = PackFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var asAFolder = scenarios.Write(ShelfScenario(
            packs.PackCarryingItsOwnLibrary(ThePackWithALibrary, TheLateLibraryMod, TheLibraryItIsBuiltOn)));
        var asAZip = scenarios.Write(ShelfScenario(packs.ZippedUp(ThePackWithALibrary)));

        var folder = RunScenario(asAFolder, new ModuleCatalog(), out var folderSaid, out var folderError);
        var zipped = RunScenario(asAZip, new ModuleCatalog(), out var zippedSaid, out var zippedError);

        Assert.Multiple(() =>
        {
            Assert.That((folder, folderError), Is.EqualTo((Ok, string.Empty)));
            Assert.That((zipped, zippedError), Is.EqualTo((Ok, string.Empty)));
            Assert.That(TheModulesOf(TheReportOfTheRunIn(zippedSaid)), Is.EqualTo(new[] { TheShelfModulesId }));
            Assert.That(
                TheLastHashOf(TheReportOfTheRunIn(zippedSaid)),
                Is.EqualTo(TheLastHashOf(TheReportOfTheRunIn(folderSaid))));
        });
    }

    /// <summary>
    /// The packs block of a run's answer says which assemblies each pack it read carries, and a pack may
    /// name any number of them, so that list is a page with its total beside it: the scenario's page size
    /// bounds the whole answer and not only how many packs it names (.claude/rules/visibility.md).
    /// </summary>
    [Test]
    public void Run_WithJsonOfAScenarioWhosePackNamesManyAssemblies_PagesThatPacksAssemblies()
    {
        using var packs = PackFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(DispatchScenario(
            [packs.PackCarryingManyAssemblies(ThePackCarryingIt, TheModsAssembly, ScreensBesideTheMod)],
            pageSize: 2));

        var exitCode = RunScenario(path, new ModuleCatalog(), out var output, out var error, "--json");

        using var summary = JsonDocument.Parse(output);
        var assemblies = summary.RootElement.GetProperty("packs")
            .GetProperty("shown")[0].GetProperty("assemblies");
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(assemblies.GetProperty("total").GetInt32(), Is.EqualTo(ScreensBesideTheMod + 1));
            Assert.That(assemblies.GetProperty("skipped").GetInt32(), Is.Zero);
            Assert.That(assemblies.GetProperty("limit").GetInt32(), Is.EqualTo(2));
            Assert.That(assemblies.GetProperty("shown").GetArrayLength(), Is.EqualTo(2));
            Assert.That(
                assemblies.GetProperty("shown")[0].GetProperty("path").GetString(),
                Is.EqualTo(PackFolder.CodePath));
        });
    }

    // A pack that brings a module the binary was already built with: the run would hold two modules of one
    // ID, which no world can tell apart, and the pack's is not the host's to replace. Refused at load, with
    // the pack named, the way any other content fault of a pack is.
    [Test]
    public void Run_WithAPackBringingAModuleTheProgramAlreadyHas_IsRefused_NamingThePack()
    {
        using var packs = PackFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(DispatchScenario([packs.PackCarrying(ThePackCarryingIt, TheModsAssembly)]));

        var exitCode = RunScenario(
            path, new ModuleCatalog(() => new TestMod.DispatchModule()), out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ContentFaults));
            Assert.That(error, Does.Contain("duplicate-module-id").And.Contains(ThePackCarryingIt));
            Assert.That(error, Does.Contain($"declares the module '{TheModulesId}', which this program already has"));
        });
    }

    // One broken pack of a run does not take the run down without saying which pack it was: the fault names
    // the pack whose file is not an assembly and nothing else of the set, and no world is built at all, so a
    // player who installed two mods is told which one to take out.
    [Test]
    public void Run_WithOneBrokenCodePackBesideAGoodOne_IsRefused_NamingTheBrokenPackAndBuildingNoWorld()
    {
        using var packs = PackFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(DispatchScenario([
            packs.PackCarrying(ThePackCarryingIt, TheModsAssembly),
            packs.PackCarrying(TheBrokenPack, NotAnAssembly)]));

        var exitCode = RunScenario(path, new ModuleCatalog(), out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ContentFaults));
            Assert.That(error, Does.Contain("file-is-not-an-assembly").And.Contains(TheBrokenPack));
            Assert.That(error, Does.Not.Contain(ThePackCarryingIt));
            Assert.That(_runs.Runs(), Is.Empty, "a refused pack leaves no run behind");
        });
    }

    /// <summary>
    /// The run's report lists every code pack with the files its bytes became an assembly from and the hash
    /// of each, beside what reading that code cost: an agent reads off the report which build of a mod the
    /// run was made with, without opening the replay (work/m6-code-fingerprint/goal.md, Done when, last item).
    /// The private library the mod is built on is in it, because its bytes ran too.
    /// </summary>
    [Test]
    public void Report_OfARunWhosePackCarriesAModAndItsLibrary_ListsBothFilesWithTheirHashes()
    {
        using var packs = PackFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(ShelfScenario(
            packs.PackCarryingItsOwnLibrary(ThePackWithALibrary, TheLateLibraryMod, TheLibraryItIsBuiltOn)));

        var exitCode = RunScenario(path, new ModuleCatalog(), out var output, out var error);

        var code = TheCodeOf(TheReportOfTheRunIn(output));
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(code.GetArrayLength(), Is.EqualTo(1));
            Assert.That(code[0].GetProperty("pack").GetString(), Is.EqualTo(ThePackWithALibrary));
            Assert.That(
                PathsOf(code[0]),
                Is.EqualTo(new[] { PackFolder.LibraryPath, PackFolder.CodePath }),
                "sorted by path, as the fingerprint holds them");
            Assert.That(HashesOf(code[0]), Is.All.Match("^0x[0-9A-F]{16}$"));
            Assert.That(HashesOf(code[0])[0], Is.Not.EqualTo(HashesOf(code[0])[1]));
        });
    }

    // A run whose scenario names no pack brought no code, and says so with an empty list rather than
    // leaving the field out: a reader never has to tell a run with no mods from a report that predates it.
    [Test]
    public void Report_OfARunWhoseScenarioNamesNoPack_ListsNoCode()
    {
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(DispatchScenario([]));

        var exitCode = RunScenario(
            path, new ModuleCatalog(() => new TestMod.DispatchModule()), out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(TheCodeOf(TheReportOfTheRunIn(output)).GetArrayLength(), Is.Zero);
        });
    }

    // The fingerprint a run of this scenario takes is of the code its pack actually brought, not only of
    // what the pack's manifest and the mod's own version say: the assemblies the loader read are hashed and
    // carried through to the number a save, a replay and a joining peer compare
    // (work/m6-code-fingerprint/goal.md, Done when, item 1).
    [Test]
    public void Start_OfAScenarioWhosePackCarriesCode_TakesAFingerprintNamingThatPacksAssembly()
    {
        using var packs = PackFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var scenario = ScenarioFile.ReadFrom(
            scenarios.Write(DispatchScenario([packs.PackCarrying(ThePackCarryingIt, TheModsAssembly)])));
        var modules = ScenarioCode.AddedTo(ModuleCatalog.OfTheEngine, scenario, TimeProvider.System);
        using var jobs = new JobScheduler(threadCount: 1);

        using var run = ScenarioRun.Start(
            scenario, modules.Catalog, RunFolder.New(_runs.Path, TimeProvider.System), TimeProvider.System,
            jobs, writesTrace: false, capturesHitches: false, hashedCode: modules.Hashed);

        var code = run.Fingerprint.Code;

        // Nothing is ticked and the run is not finished: what this test is of is the fingerprint the start
        // took, and finishing would bundle a run whose claims no tick has met yet.
        Assert.Multiple(() =>
        {
            Assert.That(code.Select(assembly => assembly.PackId), Is.EqualTo(new[] { ThePackCarryingIt }));
            Assert.That(code.Single().Path, Is.EqualTo(PackFolder.CodePath));
            Assert.That(code.Single().Hash, Is.Not.Zero);
            Assert.That(run.Fingerprint.WithItsParts(), Does.Contain($"code: '{ThePackCarryingIt}'"));
        });
    }

    // The pack of the test above, carrying a mod and its own library.
    private const string ThePackWithALibrary = "testlatelibrary";

    // The module that pack brings, and the shelf it registers: as many places as its private library says.
    private const string TheShelfModulesId = "testlatelibrary:shelf";
    private const string TheShelf = "testlatelibrary:shelf-places";

    // The mod and the library it is built on, read from the folder the build staged them in. Neither lies
    // beside the tests, so the only copy a run can reach is the one the pack carries.
    private static byte[] TheLateLibraryMod =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "latelibrary", "TestMod.LateLibrary.dll"));

    private static byte[] TheLibraryItIsBuiltOn =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "latelibrary", "TestLibrary.dll"));

    // A run of the shelf module over one pack: its own system fills a place a tick, so the shelf's count is
    // what the run got through and the assertion fails on any tick the run did not reach.
    private static string ShelfScenario(string pack) =>
        $$"""
        {
          "formatVersion": 3,
          "name": "test:a-shelf-from-a-pack",
          "packs": [{{TheList([pack])}}],
          "modules": [{ "id": "{{TheShelfModulesId}}", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 4,
          "settings": { "checkpointInterval": 1 },
          "assertions": [
            { "select": "{{TheShelf}}/0/0", "expected": 4, "tick": 3 }
          ]
        }
        """;

    private static byte[] NotAnAssembly => "the source, under the build's name"u8.ToArray();

    private static string TheList(string[] packs) =>
        string.Join(", ", packs.Select(pack => $"\"{pack.Replace('\\', '/')}\""));

    // The mod's assembly as any pack's bytes: read off the disk beside the tests and written into a pack
    // folder, never loaded from where the test's own reference to it put it.
    private static byte[] TheModsAssembly =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "TestMod.dll"));

    // The dispatch desk's own scenario, whose claims are what says the mod's system ran: a world where
    // nothing registered the module could not take its commands at all, let alone answer for the desk.
    private static string DispatchScenario(string[] packs, int pageSize = ScenarioSettings.DefaultPageSize) =>
        $$"""
        {
          "formatVersion": 3,
          "name": "test:dispatch-from-a-pack",
          {{(packs.Length == 0 ? "" : $"\"packs\": [{TheList(packs)}],")}}
          "modules": [{ "id": "{{TheModulesId}}", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 4,
          "slots": 2,
          "settings": { "checkpointInterval": 1, "pageSize": {{pageSize}} },
          "commands": [
            { "slot": 0, "afterTick": 0, "type": "testmod:dispatch", "payload": "010000000400000000000000" },
            { "slot": 1, "afterTick": 1, "type": "testmod:dispatch", "payload": "010000000700000000000000" }
          ],
          "assertions": [
            { "select": "testmod:desk/1/0", "expected": 4, "tick": 1 },
            { "select": "testmod:desk/0/0", "expected": 4, "tick": 3 }
          ]
        }
        """;

    private static string[] TheModulesOf(JsonElement report) =>
    [
        .. report.GetProperty("scenario").GetProperty("modules").EnumerateArray()
            .Select(module => module.GetProperty("id").GetString()!),
    ];

    private static long TheCodeLoadOf(JsonElement report) =>
        report.GetProperty("run").GetProperty("codeLoadNanoseconds").GetInt64();

    // The code packs of the run as its report lists them, beside the cost of reading that code.
    private static JsonElement TheCodeOf(JsonElement report) =>
        report.GetProperty("run").GetProperty("code");

    private static string[] PathsOf(JsonElement pack) =>
        [.. pack.GetProperty("assemblies").EnumerateArray().Select(file => file.GetProperty("path").GetString()!)];

    private static string[] HashesOf(JsonElement pack) =>
        [.. pack.GetProperty("assemblies").EnumerateArray().Select(file => file.GetProperty("hash").GetString()!)];

    private static string TheLastHashOf(JsonElement report) =>
        report.GetProperty("hashTrail").EnumerateArray().Last().GetProperty("hash").GetString()!;

    // The run folder the verb says it wrote, which is the only thing that tells two runs of one tests
    // folder apart: a run ID carries random digits, so neither the name nor the order says which is which.
    private static JsonElement TheReportOfTheRunIn(string output)
    {
        const string WrittenTo = " written to ";
        var said = output.Split(Environment.NewLine).First(line => line.Contains(WrittenTo, StringComparison.Ordinal));
        var folder = said[(said.IndexOf(WrittenTo, StringComparison.Ordinal) + WrittenTo.Length)..];
        return JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, "report.json"))).RootElement;
    }

    private int RunScenario(
        string path, ModuleCatalog catalog, out string output, out string error, params string[] more)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["run", path, "--runs", _runs.Path, "--threads", "1", .. more],
            written,
            problems,
            new FakeClock(Now),
            catalog);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }
}

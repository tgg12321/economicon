// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Sim;
using Economicon.Testing;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Cli.Tests;

/// <summary>
/// The packs a scenario names (docs/formats/scenario-file.md, format 3): <c>econ run</c> loads them through
/// the same public call a mod's pack goes through and builds the world from the database that comes out, so a
/// world of a scenario reads the defs of the packs its file named. A scenario that names none runs as it did
/// before, and a pack that is missing or faulty refuses the run with the faults <c>econ content validate</c>
/// reports and the exit code it gives them.
/// </summary>
public class ScenarioPackTests
{
    private const int Ok = 0;

    // Design section 9: a scenario whose packs do not load is refused with content faults, the exit code
    // econ content validate gives the same faults, and not with the usage error a bad scenario file gives.
    private const int ContentFaults = 1;

    // How many defs the sample base pack holds, and what the thing the shelf module reads counts.
    private const int DefsOfTheSamplePack = 10;
    private const int CountOfTheThing = 2;

    // A manifest that stops in the middle of its first and only line: the fault of reading it names the
    // pack, pack.json inside it and the line, and no path of the machine it was read on.
    private const string TheManifestThatStops = """{ "id": "broken", """;

    // The def of the sample base pack that another of its defs names in a field of its own, and the change a
    // pack loaded after it makes to take that def away: the reference is then to a def no pack of the load
    // leaves, which is a fault of the pack that holds the reference.
    private const string ThePackTheRemovalIsAbout = "sample";

    private const string TheDefThatRefersToTheRemovedOne = "sample:thing-001";

    private const string TheRemovalOfADefStillReferredTo = """
        [
          { "type": "sample:thing", "id": "sample:thing-002", "remove": { } }
        ]
        """;

    private static readonly DateTimeOffset Now = new(2026, 12, 14, 18, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    [Test]
    public void Run_WithAScenarioNamingAPack_ExitsZero_AndItsWorldReadsTheDefsOfThatPack()
    {
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(ShelfScenario(
            format: 3,
            packs: $"\"{RelativeToTheScenario(scenarios, BasePack.Folder)}\"",
            defCount: DefsOfTheSamplePack,
            thingCount: CountOfTheThing));

        var exitCode = RunScenario(path, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(output, Does.Contain("test:shelf"));
        });
    }

    // Acceptance of the format bump: a file of the format before this one reads exactly as it did, and its
    // world holds the database a world with no content holds.
    [Test]
    public void Run_WithAScenarioOfTheFormatBefore_ExitsZero_AndItsWorldHoldsNoDefs()
    {
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(ShelfScenario(format: 2, packs: null, defCount: 0, thingCount: 0));

        var exitCode = RunScenario(path, out _, out var error);

        Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
    }

    /// <summary>
    /// A pack a scenario names that is not on disk: the run is refused before any tick with the fault
    /// reading a pack set gives, naming where it looked, and the exit code content faults have everywhere
    /// else. Nothing of the run is written and nothing is said on the output a tool reads.
    /// </summary>
    [Test]
    public void Run_WithAScenarioNamingAPackThatIsNotThere_ExitsOne_AndSaysWhereItLookedForIt()
    {
        using var packs = PackFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(ShelfScenario(
            format: 3,
            packs: Named(packs.PathOf("gone")),
            defCount: DefsOfTheSamplePack,
            thingCount: CountOfTheThing));

        var exitCode = RunScenario(path, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ContentFaults));
            Assert.That(error, Does.Contain("pack-not-found").And.Contain("gone"));
            Assert.That(output, Is.Empty);
        });
    }

    /// <summary>
    /// A pack a scenario names that is there but faulty: the run is refused with that pack's own fault,
    /// which names the pack, the file inside it and the line, as econ content validate names them.
    /// </summary>
    [Test]
    public void Run_WithAScenarioNamingAPackWithAFault_ExitsOne_AndNamesThePackTheFileAndTheLine()
    {
        using var packs = PackFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(ShelfScenario(
            format: 3,
            packs: Named(packs.Pack("broken", TheManifestThatStops)),
            defCount: DefsOfTheSamplePack,
            thingCount: CountOfTheThing));

        var exitCode = RunScenario(path, out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ContentFaults));
            Assert.That(error, Does.Contain("broken").And.Contain("pack.json").And.Contain("1"));
        });
    }

    /// <summary>
    /// What <c>econ run --json</c> says of a scenario it refuses over its packs, field for field: that the
    /// run did not pass, the line a person reads and every fault with its pack, its file and its line, the
    /// same record econ content validate writes. It names no path of this machine, so two hosts refusing the
    /// same scenario print the same thing.
    /// </summary>
    [Test]
    public void Run_WithJsonOfAScenarioNamingAPackWithAFault_SaysWhatIsWrongFieldForField()
    {
        using var packs = PackFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(ShelfScenario(
            format: 3,
            packs: Named(packs.Pack("broken", TheManifestThatStops)),
            defCount: DefsOfTheSamplePack,
            thingCount: CountOfTheThing));

        var exitCode = RunScenario(path, out var output, out _, "--json");

        Assert.That(exitCode, Is.EqualTo(ContentFaults));
        Golden.Verify(output, "RunRefusedJson");
    }

    /// <summary>
    /// A pack that removes a def the pack before it still refers to: the load is refused with the fault that
    /// names the pack and the file the reference is written in, the line it is on, and the def that holds it,
    /// so a modder is told which of his defs to look at and not only which field. Nothing of the run is
    /// written: the world is never built.
    /// </summary>
    [Test]
    public void Run_WithAScenarioNamingAPackThatRemovesADefStillReferredTo_NamesTheReferringDef_AndBuildsNoWorld()
    {
        using var packs = PackFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var cutter = packs.Pack(
            "cutter",
            PackFolder.Manifest("cutter", dependencies: ThePackTheRemovalIsAbout),
            ("defs/removes.json", TheRemovalOfADefStillReferredTo));
        var path = scenarios.Write(ShelfScenario(
            format: 3,
            packs: $"{Named(BasePack.Folder)}, {Named(cutter)}",
            defCount: DefsOfTheSamplePack,
            thingCount: CountOfTheThing));

        var exitCode = RunScenario(path, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ContentFaults));
            Assert.That(
                error,
                Does.Contain("missing-reference")
                    .And.Contain(ThePackTheRemovalIsAbout)
                    .And.Contain("things.json")
                    .And.Contain(TheDefThatRefersToTheRemovedOne),
                "the pack, the file, and the def whose field refers to what is gone");
            Assert.That(output, Is.Empty);
            Assert.That(TheFilesWrittenUnder(_runs), Is.Empty, "no world was built, so no run wrote anything");
        });
    }

    // A group is refused over its packs the way one world is: the same faults and the same exit code, and
    // not the usage error a scenario the modules cannot build gives. No peer is started, so this is fast.
    [Test]
    public void Run_WithPeersOfAScenarioNamingAPackThatIsNotThere_ExitsOne_AndSaysWhereItLookedForIt()
    {
        using var packs = PackFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(ShelfScenario(
            format: 3,
            packs: Named(packs.PathOf("gone")),
            defCount: DefsOfTheSamplePack,
            thingCount: CountOfTheThing));

        var exitCode = RunScenario(path, out var output, out var error, "--peers", "2");

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ContentFaults));
            Assert.That(error, Does.Contain("pack-not-found").And.Contain("gone"));
            Assert.That(output, Is.Empty);
        });
    }

    /// <summary>
    /// The same scenario played as a group: every peer's world is built over the database the scenario's
    /// packs hold, so the claims the shelf module answers hold on all of them. The bug this catches is a
    /// peer built with no content at all, which answers nothing of what the packs brought and desyncs from
    /// a single-world run of the same file. Slow-tier, as every multi-peer run is (goal.md, Constraints).
    /// </summary>
    [Test]
    [Category("Slow")]
    public void Run_WithPeersOfAScenarioNamingAPack_ExitsZero_AndEveryPeersWorldReadsThatPacksDefs()
    {
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(ShelfScenario(
            format: 3,
            packs: $"\"{RelativeToTheScenario(scenarios, BasePack.Folder)}\"",
            defCount: DefsOfTheSamplePack,
            thingCount: CountOfTheThing));

        var exitCode = RunScenario(path, out var output, out var error, "--peers", "2");

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(output, Does.Contain("as 2 peers"));
        });
    }

    /// <summary>
    /// What a run says its world was built from: the packs the scenario named, in load order, as the page
    /// econ content validate lists them in, so an agent reading a run's answer sees which content it ran on
    /// without opening the scenario file (.claude/rules/visibility.md).
    /// </summary>
    [Test]
    public void Run_WithJsonOfAScenarioNamingAPack_SaysWhichPacksTheWorldWasBuiltFrom()
    {
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(ShelfScenario(
            format: 3,
            packs: $"\"{RelativeToTheScenario(scenarios, BasePack.Folder)}\"",
            defCount: DefsOfTheSamplePack,
            thingCount: CountOfTheThing));

        var exitCode = RunScenario(path, out var output, out _, "--json");

        using var summary = JsonDocument.Parse(output);
        var packs = summary.RootElement.GetProperty("packs");
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok));
            Assert.That(packs.GetProperty("total").GetInt32(), Is.EqualTo(1));
            Assert.That(
                packs.GetProperty("shown")[0].GetProperty("id").GetString(),
                Is.EqualTo(ThePackTheRemovalIsAbout));
        });
    }

    // A run of a scenario that names no pack says so rather than leaving the field out: a tool reading two
    // runs' answers tells content-free from content-backed by the same field in both.
    [Test]
    public void Run_WithJsonOfAScenarioNamingNoPack_SaysItsWorldWasBuiltFromNoPack()
    {
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(ShelfScenario(format: 2, packs: null, defCount: 0, thingCount: 0));

        var exitCode = RunScenario(path, out var output, out _, "--json");

        using var summary = JsonDocument.Parse(output);
        var packs = summary.RootElement.GetProperty("packs");
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok));
            Assert.That(packs.GetProperty("total").GetInt32(), Is.Zero);
            Assert.That(packs.GetProperty("shown").GetArrayLength(), Is.Zero);
        });
    }

    // The same fact for a person: the line a run prints names the packs its world was built from.
    [Test]
    public void Run_WithAScenarioNamingAPack_PrintsThePacksTheWorldWasBuiltFrom()
    {
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(ShelfScenario(
            format: 3,
            packs: $"\"{RelativeToTheScenario(scenarios, BasePack.Folder)}\"",
            defCount: DefsOfTheSamplePack,
            thingCount: CountOfTheThing));

        var exitCode = RunScenario(path, out var output, out _);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok));
            Assert.That(output, Does.Contain("1 pack: sample 1.0.0"));
        });
    }

    // A scenario file names a pack where it lies, so a folder of scenarios and packs is moved or checked out
    // anywhere and still loads (progress.md, the decision of this task).
    private static string RelativeToTheScenario(ScenarioFolder scenarios, string pack) =>
        Path.GetRelativePath(scenarios.Path, pack).Replace('\\', '/');

    // One pack named in the JSON of a scenario file, where the separators of this machine are not the
    // escape JSON reads a backslash as.
    private static string Named(string pack) =>
        FormattableString.Invariant($"\"{pack.Replace('\\', '/')}\"");

    // Every file under the runs folder, however deep: a refused run leaves a folder of its own behind and
    // nothing in it, so this is empty whenever no world was built.
    private static string[] TheFilesWrittenUnder(RunsFolder runs) =>
        [.. Directory.GetFiles(runs.Path, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)];

    /// <summary>
    /// A scenario of the sample pack's module and the shelf module, claiming the two numbers the shelf module
    /// reads out of the database the run built.
    /// </summary>
    private static string ShelfScenario(int format, string? packs, int defCount, int thingCount) =>
        $$"""
        {
          "formatVersion": {{format}},
          "name": "test:shelf",
          {{(packs is null ? "" : $"\"packs\": [{packs}],")}}
          "modules": [
            { "id": "sample:base", "version": "1.0.0" },
            { "id": "shelf:mod", "version": "1.0.0" },
            { "id": "engine:defs", "version": "1.0.0" }
          ],
          "seed": 5,
          "ticks": 2,
          "assertions": [
            { "select": "shelf:stock/0/0", "expected": {{defCount}} },
            { "select": "shelf:stock/0/1", "expected": {{thingCount}} }
          ]
        }
        """;

    private int RunScenario(string path, out string output, out string error, params string[] more)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var catalog = new ModuleCatalog([() => new SampleModule(), () => new ShelfModule(), () => new EngineDefsModule()]);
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

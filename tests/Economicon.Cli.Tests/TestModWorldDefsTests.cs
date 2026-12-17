// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using NUnit.Framework;
using SampleBasePack;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// The stand-in mod's content inside a running world (work/m3-world-content/goal.md, "A mod can use it"): a
/// scenario names the base pack and the mod's pack after it, and a system of the mod reads its own defs, the
/// base defs they name by reference, and the tunable its pack sets the starting value of. A data mod's patch
/// of that pack's number reaches the same world, and the base pack alone leaves the mod's own numbers, so
/// what each run claims says where the value came from. Everything the mod does here goes through the public
/// API of Economicon.Core, Economicon.Sim and Economicon.Content alone.
/// </summary>
public class TestModWorldDefsTests
{
    private const int Ok = 0;

    /// <summary>What the mod's own def file writes as the batch of each widget it lists.</summary>
    private const int FirstWidgetsBatch = 7;
    private const int SecondWidgetsBatch = 5;

    /// <summary>
    /// What the base pack's own file writes as the count of the thing each widget is made in: the first
    /// widget names the second thing and the second widget the first, so a listing that read the wrong def
    /// cannot hold the right pair of numbers.
    /// </summary>
    private const int CountOfTheThingTheFirstWidgetIsMadeIn = 2;
    private const int CountOfTheThingTheSecondWidgetIsMadeIn = 1;

    /// <summary>What the mod's pack starts its tunable at, and what a data mod over that pack leaves it at.</summary>
    private const int AsTheModsPackSetsIt = 12;
    private const int AsTheDataModPatchesIt = 29;

    /// <summary>The def of the mod's pack that names the tunable, which a data mod patches.</summary>
    private const string TheTunablesDefault = "testmod:batches-ordered-default";

    private static readonly DateTimeOffset Now = new(2026, 12, 14, 18, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    // The bug this catches: a world that hands a mod's module a database its own defs are missing from, or a
    // reference of a mod's def type that cannot be followed to the def it names, which would leave the mod
    // reading nothing while every load stayed green.
    [Test]
    public void Run_WithAScenarioNamingTheBasePackAndTheModsPack_ListsTheModsOwnDefsAndTheBaseDefsTheyName()
    {
        using var packs = PackFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var modsPack = ModsPack(packs);
        var path = scenarios.Write(
            ScenarioWithTheModsContent(Both(BasePack.Folder, modsPack), AsTheModsPackSetsIt));

        var exitCode = RunScenario(path, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            // Every value the mod read is an assertion of the scenario file, so the report passing is the
            // report that all five of them held.
            Assert.That(output, Does.Contain("Pass."));
        });
    }

    // The bug this catches: a patch of a tunable's default that reaches the loaded defs but not the world
    // built from them, which would leave a data mod unable to change a number a mod's module registered.
    [Test]
    public void Run_WithAScenarioNamingADataModOverTheModsPack_StartsTheModsTunableAtThePatchedValue()
    {
        using var packs = PackFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var modsPack = ModsPack(packs);
        var dataMod = packs.Pack(
            "widget-tuning",
            PackFolder.Manifest("widget-tuning", dependencies: "testmod"),
            ("defs/tunables.json", $$"""
                [
                  {
                    "type": "engine:tunable-default-whole",
                    "id": "{{TheTunablesDefault}}",
                    "patch": { "value": {{AsTheDataModPatchesIt}} }
                  }
                ]
                """));
        var path = scenarios.Write(
            ScenarioWithTheModsContent(Both(BasePack.Folder, modsPack, dataMod), AsTheDataModPatchesIt));

        var exitCode = RunScenario(path, out _, out var error);

        Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
    }

    // The other side of both claims: with none of the mod's content loaded the listing holds the zeroes of a
    // widget nobody declared and the number the mod's own code named, so neither assertion above is about a
    // value the module would have held anyway.
    [Test]
    public void Run_WithAScenarioNamingTheBasePackAlone_ListsNothingForTheWidgetsAndTheModsOwnStartingValue()
    {
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(CatalogueScenario(
            Both(BasePack.Folder),
            firstBatch: 0,
            firstCount: 0,
            secondBatch: 0,
            secondCount: 0,
            CatalogueModule.BatchesOrderedByDefault));

        var exitCode = RunScenario(path, out _, out var error);

        Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
    }

    /// <summary>
    /// The mod's own pack: two widgets of the mod's def type, each naming a thing of the base pack it is made
    /// in, and the def that starts the mod's tunable somewhere other than where its code does.
    /// </summary>
    private static string ModsPack(PackFolder packs) =>
        packs.Pack(
            "testmod",
            PackFolder.Manifest("testmod", dependencies: "sample"),
            ("defs/widgets.json", $$"""
                [
                  {
                    "type": "{{WidgetPack.WidgetType}}",
                    "id": "{{WidgetPack.FirstWidget}}",
                    "batch": {{FirstWidgetsBatch}},
                    "price": 0.5,
                    "sold": false,
                    "name": "the first widget",
                    "madeIn": "sample:thing-002",
                    "trail": [1, 2],
                    "grade": { "weight": 0.25, "limit": 4 }
                  },
                  {
                    "type": "{{WidgetPack.WidgetType}}",
                    "id": "{{WidgetPack.SecondWidget}}",
                    "batch": {{SecondWidgetsBatch}},
                    "price": 1.5,
                    "sold": true,
                    "name": "the second widget",
                    "madeIn": "sample:thing-001",
                    "trail": [3],
                    "grade": { "weight": 0.75, "limit": 8 }
                  }
                ]
                """),
            ("defs/tunables.json", $$"""
                [
                  {
                    "type": "engine:tunable-default-whole",
                    "id": "{{TheTunablesDefault}}",
                    "tunable": "{{CatalogueModule.BatchesOrdered}}",
                    "value": {{AsTheModsPackSetsIt}}
                  }
                ]
                """));

    // The packs of a scenario file, where the separators of this machine are not the escape JSON reads a
    // backslash as.
    private static string Both(params string[] packs) =>
        string.Join(", ", packs.Select(pack => FormattableString.Invariant($"\"{pack.Replace('\\', '/')}\"")));

    /// <summary>The same scenario with the numbers the mod's own pack writes, which every run of it holds.</summary>
    private static string ScenarioWithTheModsContent(string packs, long batchesOrdered) =>
        CatalogueScenario(
            packs,
            FirstWidgetsBatch,
            CountOfTheThingTheFirstWidgetIsMadeIn,
            SecondWidgetsBatch,
            CountOfTheThingTheSecondWidgetIsMadeIn,
            batchesOrdered);

    private static string CatalogueScenario(
        string packs,
        long firstBatch,
        long firstCount,
        long secondBatch,
        long secondCount,
        long batchesOrdered) =>
        $$"""
        {
          "formatVersion": 3,
          "name": "test:catalogue",
          "packs": [{{packs}}],
          "modules": [
            { "id": "sample:base", "version": "1.0.0" },
            { "id": "testmod:widgets", "version": "1.0.0" },
            { "id": "{{CatalogueModule.Named}}", "version": "1.0.0" },
            { "id": "engine:defs", "version": "1.0.0" }
          ],
          "seed": 5,
          "ticks": 2,
          "assertions": [
            { "select": "{{CatalogueModule.Listing}}/0/{{CatalogueModule.BatchColumn}}",
              "expected": {{firstBatch}} },
            { "select": "{{CatalogueModule.Listing}}/0/{{CatalogueModule.MadeInCountColumn}}",
              "expected": {{firstCount}} },
            { "select": "{{CatalogueModule.Listing}}/1/{{CatalogueModule.BatchColumn}}",
              "expected": {{secondBatch}} },
            { "select": "{{CatalogueModule.Listing}}/1/{{CatalogueModule.MadeInCountColumn}}",
              "expected": {{secondCount}} },
            { "select": "{{CatalogueModule.Listing}}/0/{{CatalogueModule.BatchesOrderedColumn}}",
              "expected": {{batchesOrdered}} }
          ]
        }
        """;

    private int RunScenario(string path, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var catalog = new ModuleCatalog(
            [
                () => new SampleModule(),
                () => new WidgetModule(),
                () => new CatalogueModule(),
                () => new EngineDefsModule(),
            ]);
        var exitCode = Program.Run(
            ["run", path, "--runs", _runs.Path, "--threads", "1"],
            written,
            problems,
            new FakeClock(Now),
            catalog);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }
}

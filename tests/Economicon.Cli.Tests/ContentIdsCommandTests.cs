// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using System.Text.Json;
using NUnit.Framework;
using SampleBasePack;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// <c>econ content ids</c>: the table that maps the dense integer each loaded def got back to its
/// <c>pack:name</c>, in dense-ID order and bounded with a total and paging (.claude/rules/visibility.md). A
/// dense integer means nothing outside the run that assigned it, so this is how an agent reads what the
/// numbers in a save, a log or another verb's output name (goal.md, "The ID table"). The def types reach the
/// verb in-process until the mod loader exists (M6).
/// </summary>
public class ContentIdsCommandTests
{
    // Design section 9: 0 no faults, 1 content faults, 2 usage error.
    private const int ContentFaults = 1;

    private const int UsageError = 2;

    private const string ModId = "testmod";

    private const string ModDefs = "defs/widgets.json";

    private const string Widget = "testmod:widget-001";

    /// <summary>
    /// Every def of the two packs in dense-ID order: the sample pack's ten by their own IDs, then the
    /// mod's, which loads after the pack it depends on (questions.md, A4).
    /// </summary>
    private static readonly string[] TheSamplePacksDefsThenTheMods =
    [
        "sample:autosave-fill-step-default", "sample:group-001", "sample:thing-001", "sample:thing-002",
        "sample:thing-heir", "sample:thing-own", "sample:thing-parent", "sample:thing-spare",
        "sample:thing-swap", "sample:world", Widget,
    ];

    private static readonly int[] TheElevenDenseIds = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10];

    // A catalog whose one module brings no def type: the engine's own catalog no longer is one, because it
    // brings the world-settings def type (work/m3-world-content/progress.md, T4).
    private static ModuleCatalog NoModuleBringsADefType => new(() => new DiagModule());

    private static readonly string[] TheTwoAfterTheFirst = ["sample:group-001", "sample:thing-001"];

    private static readonly int[] TheTwoDenseIdsAfterTheFirst = [1, 2];

    /// <summary>Everything the verb says about one entry of the table, and nothing else.</summary>
    private static readonly string[] WhatAnEntrySays = ["denseId", "id"];

    [Test]
    public void ContentIds_ThePacksOfASamplePackAndAMod_PrintsEveryDefsDenseIdWithItsName()
    {
        using var folder = PackFolder.Create();

        var run = Run(Asking(folder, "--json"));

        using var report = JsonDocument.Parse(run.Output);
        var ids = report.RootElement.GetProperty("ids");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(ids.GetProperty("total").GetInt32(), Is.EqualTo(11), run.Output);
            Assert.That(NamesIn(ids), Is.EqualTo(TheSamplePacksDefsThenTheMods),
                "the sample pack's defs, then the mod's, in dense-ID order");
            Assert.That(DenseIdsIn(ids), Is.EqualTo(TheElevenDenseIds));
            Assert.That(NamesOf(ids.GetProperty("shown")[0]), Is.EqualTo(WhatAnEntrySays));
        });
    }

    [Test]
    public void ContentIds_APageOfTheTable_ShowsThatPageAndHowManyEntriesThereAreInAll()
    {
        using var folder = PackFolder.Create();

        var run = Run([.. Asking(folder, "--json"), "--skip", "1", "--limit", "2"]);

        using var report = JsonDocument.Parse(run.Output);
        var ids = report.RootElement.GetProperty("ids");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(ids.GetProperty("total").GetInt32(), Is.EqualTo(11));
            Assert.That(ids.GetProperty("skipped").GetInt32(), Is.EqualTo(1));
            Assert.That(ids.GetProperty("limit").GetInt32(), Is.EqualTo(2));
            Assert.That(NamesIn(ids), Is.EqualTo(TheTwoAfterTheFirst));
            Assert.That(DenseIdsIn(ids), Is.EqualTo(TheTwoDenseIdsAfterTheFirst),
                "the entries themselves carry the dense ID, so a page says what each number names");
        });
    }

    [Test]
    public void ContentIds_WithoutJson_PrintsATotalAndOneLinePerEntry()
    {
        using var folder = PackFolder.Create();

        var run = Run(Asking(folder));

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(run.Output, Does.Contain("11 content ids"));
            Assert.That(run.Output, Does.Contain("  0 sample:autosave-fill-step-default"));
            Assert.That(run.Output, Does.Contain($"  10 {Widget}"));
        });
    }

    // Without def types nothing says what fields a def has, so no def is bound and none is numbered: the
    // run says so rather than printing an empty table as if the packs held no content.
    [Test]
    public void ContentIds_WithNoDefTypesToBindAgainst_SaysNoDefWasNumbered()
    {
        using var folder = PackFolder.Create();

        var run = Run(Asking(folder, "--json"), NoModuleBringsADefType);

        using var report = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(report.RootElement.GetProperty("defsChecked").GetBoolean(), Is.False);
            Assert.That(report.RootElement.GetProperty("ids").GetProperty("total").GetInt32(), Is.Zero);
        });
    }

    // A load with a fault leaves no database (goal.md, *The database*), so there is no table to print: the
    // faults are what the run has to say, under the verb's own exit code.
    [Test]
    public void ContentIds_APackWhoseDefNamesNoKnownType_ReportsTheFaultAndNumbersNothing()
    {
        using var folder = PackFolder.Create();
        var mod = folder.Pack(
            "mod", PackFolder.Manifest(ModId, dependencies: "sample"), (ModDefs, $"[{AWidget("nowhere:kind")}]"));

        var run = Run(["content", "ids", BasePack.Folder, mod, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults), run.Output);
            Assert.That(report.RootElement.GetProperty("ids").GetProperty("total").GetInt32(), Is.Zero);
            Assert.That(report.RootElement.GetProperty("errors").GetProperty("total").GetInt32(),
                Is.GreaterThan(0));
        });
    }

    [Test]
    public void ContentIds_WithNoPackToRead_IsAUsageErrorNamingTheVerb()
    {
        var run = Run(["content", "ids", "--json"]);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(UsageError));
            Assert.That(run.Error, Does.Contain("econ content ids"));
        });
    }

    /// <summary>The sample base pack and a data-only mod that depends on it and brings one widget.</summary>
    private static string[] Asking(PackFolder folder, params string[] options)
    {
        var mod = folder.Pack(
            "mod",
            PackFolder.Manifest(ModId, dependencies: "sample"),
            (ModDefs, $"[{AWidget(WidgetPack.WidgetType.ToString())}]"));
        return ["content", "ids", BasePack.Folder, mod, .. options];
    }

    private static string AWidget(string type) => $$"""
        {
          "type": "{{type}}",
          "id": "{{Widget}}",
          "batch": 1,
          "price": 0.5,
          "sold": true,
          "name": "one",
          "madeIn": "sample:thing-001",
          "trail": [1, 2],
          "grade": { "weight": 0.25, "limit": 4 }
        }
        """;

    /// <summary>
    /// The modules whose def types the run has: the only place a verb's def types come from, as a mod's are.
    /// </summary>
    private static ModuleCatalog Catalog() =>
        new(() => new SampleModule(), () => new WidgetModule(), () => new EngineDefsModule());

    private static string[] NamesIn(JsonElement ids) =>
        [.. ids.GetProperty("shown").EnumerateArray().Select(entry => entry.GetProperty("id").GetString()!)];

    private static int[] DenseIdsIn(JsonElement ids) =>
        [.. ids.GetProperty("shown").EnumerateArray().Select(entry => entry.GetProperty("denseId").GetInt32())];

    private static string[] NamesOf(JsonElement entry) =>
        [.. entry.EnumerateObject().Select(field => field.Name)];

    /// <summary>
    /// Runs the verb and writes what it wrote into the test's own output, so the JSON of a run on this pack
    /// set can be read without a window: the def types reach the verb in-process until the mod loader
    /// exists, so there is no command line that shows this (.claude/rules/visibility.md).
    /// </summary>
    private static (int ExitCode, string Output, string Error) Run(string[] arguments) =>
        Run(arguments, Catalog());

    private static (int ExitCode, string Output, string Error) Run(
        string[] arguments, ModuleCatalog catalog)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(arguments, output, error, TimeProvider.System, catalog);
        TestContext.Out.WriteLine($"econ {string.Join(' ', arguments)} -> {exitCode}");
        TestContext.Out.WriteLine(output.ToString());
        return (exitCode, output.ToString(), error.ToString());
    }
}

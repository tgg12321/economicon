// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Sim;
using Economicon.Testing;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Cli.Tests;

/// <summary>
/// <c>econ content def</c>: one def of a loaded pack set printed by <c>pack:name</c> - its def type, its ID,
/// its slot and every field it was written with, each beside the pack, file and line its value came from. A
/// reference shows the target's <c>pack:name</c>, a long list is bounded with a total and paging, and an ID
/// nobody loaded exits non-zero naming it (work/m3-defs-database/goal.md, "Printing a def"). The def types
/// reach the verb in-process until the mod loader exists (M6); no engine file names the sample pack.
/// </summary>
public class ContentDefCommandTests
{
    // Design section 9: 0 no faults, 1 content faults, 2 usage error.
    private const int ContentFaults = 1;
    private const int UsageError = 2;

    /// <summary>Nothing of that name is loaded: the verb's own code, after the three it already had.</summary>
    private const int NothingOfThatName = 4;

    private const string Things = "defs/things.json";
    private const string Groups = "defs/groups.json";
    private const string Thing = "sample:thing-001";

    /// <summary>The pack a mod's code is carried in, named for the namespace that code's module is in.</summary>
    private const string TheModsPack = "testmod";

    private const string Widgets = "defs/widgets.json";
    private const string Widget = "testmod:widget-001";
    private const string Group = "sample:group-001";

    /// <summary>How much of a list one page holds where the command line asks for no other size.</summary>
    private const int DefaultPage = 50;

    /// <summary>Everything the verb says about one printed field, and nothing else.</summary>
    private static readonly string[] WhatAFieldSays = ["path", "kind", "value", "pack", "file", "line"];

    /// <summary>The same for a reference, which also says the dense ID of the def it names.</summary>
    private static readonly string[] WhatAReferenceSays =
        ["path", "kind", "value", "pack", "file", "line", "denseId"];

    [Test]
    public void ContentDef_ADefOfTheLoadedPacks_PrintsItsDefTypeItsIdAndItsSlot()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack("base", PackFolder.Manifest("base"), (Things, AThing()), (Groups, AGroup(2)));

        var run = Run(pack, Thing);

        using var report = JsonDocument.Parse(run.Output);
        var def = report.RootElement.GetProperty("def");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(def.GetProperty("type").GetString(), Is.EqualTo("sample:thing"));
            Assert.That(def.GetProperty("id").GetString(), Is.EqualTo(Thing));
            Assert.That(def.GetProperty("slot").GetInt32(), Is.EqualTo(1), "the group sorts before the thing");
            Assert.That(def.GetProperty("pack").GetString(), Is.EqualTo("base"));
            Assert.That(def.GetProperty("file").GetString(), Is.EqualTo(Things));
            Assert.That(def.GetProperty("line").GetInt32(), Is.EqualTo(2));
        });
    }

    // Every field kind of the sample def type, each with the value its file wrote and the line it wrote it
    // on: a reference prints the target's pack:name and nothing of the engine's own record types shows.
    [TestCase("count", "whole", "1", 5)]
    [TestCase("rate", "step", "0.5000000000", 6)]
    [TestCase("enabled", "truth", "true", 7)]
    [TestCase("label", "text", "one", 8)]
    [TestCase("steps", "list", "2", 10)]
    [TestCase("steps[1]", "whole", "2", 10)]
    [TestCase("measure", "record", "", 11)]
    [TestCase("measure.weight", "step", "0.2500000000", 11)]
    public void ContentDef_AFieldOfTheDef_PrintsItsValueAndThePackFileAndLineItCameFrom(
        string path, string kind, string value, int line)
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack("base", PackFolder.Manifest("base"), (Things, AThing()), (Groups, AGroup(2)));

        var run = Run(pack, Thing);

        using var report = JsonDocument.Parse(run.Output);
        var field = Field(report.RootElement.GetProperty("def"), path);
        Assert.Multiple(() =>
        {
            Assert.That(field.GetProperty("kind").GetString(), Is.EqualTo(kind));
            Assert.That(field.GetProperty("value").GetString(), Is.EqualTo(value));
            Assert.That(field.GetProperty("pack").GetString(), Is.EqualTo("base"));
            Assert.That(field.GetProperty("file").GetString(), Is.EqualTo(Things));
            Assert.That(field.GetProperty("line").GetInt32(), Is.EqualTo(line));
            Assert.That(Says(field), Is.EqualTo(WhatAFieldSays), "a printed field says this and nothing else");
        });
    }

    // A reference says both the pack:name its file wrote and the dense ID of the def that name belongs to:
    // the dense ID is what a world's state holds and what every other view of the load is keyed by, so an
    // agent reading a def can follow a reference without looking anything up (goal.md, T7).
    [TestCase("needs", Thing, 1, 9)]
    [TestCase("source.from", Group, 0, 12)]
    public void ContentDef_AReferenceFieldOfTheDef_PrintsTheNameAndTheDenseIdOfTheDefItNames(
        string path, string names, int denseId, int line)
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack("base", PackFolder.Manifest("base"), (Things, AThing()), (Groups, AGroup(2)));

        var run = Run(pack, Thing);

        using var report = JsonDocument.Parse(run.Output);
        var field = Field(report.RootElement.GetProperty("def"), path);
        Assert.Multiple(() =>
        {
            Assert.That(field.GetProperty("kind").GetString(), Is.EqualTo("reference"));
            Assert.That(field.GetProperty("value").GetString(), Is.EqualTo(names));
            Assert.That(field.GetProperty("denseId").GetInt32(), Is.EqualTo(denseId));
            Assert.That(field.GetProperty("pack").GetString(), Is.EqualTo("base"));
            Assert.That(field.GetProperty("file").GetString(), Is.EqualTo(Things));
            Assert.That(field.GetProperty("line").GetInt32(), Is.EqualTo(line));
            Assert.That(Says(field), Is.EqualTo(WhatAReferenceSays),
                "a printed reference says this and nothing else");
        });
    }

    // Bounded output says what it holds in all and which part of it this is
    // (.claude/rules/visibility.md), in the form the verb's other lists already take.
    [Test]
    public void ContentDef_ADefWhoseListIsLongerThanThePage_PrintsOnePageOfFieldsAndTheTotal()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack("base", PackFolder.Manifest("base"), (Things, AThing()), (Groups, AGroup(80)));

        var run = Run(pack, Group);

        using var report = JsonDocument.Parse(run.Output);
        var fields = report.RootElement.GetProperty("def").GetProperty("fields");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(fields.GetProperty("total").GetInt32(), Is.EqualTo(85), "80 members, their list and four empty lists");
            Assert.That(fields.GetProperty("shown").GetArrayLength(), Is.EqualTo(DefaultPage));
            Assert.That(fields.GetProperty("skipped").GetInt32(), Is.Zero);
            Assert.That(fields.GetProperty("limit").GetInt32(), Is.EqualTo(DefaultPage));
        });
    }

    [Test]
    public void ContentDef_ThePageAfterTheFirst_PrintsTheFieldsTheFirstPagePassedOver()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack("base", PackFolder.Manifest("base"), (Things, AThing()), (Groups, AGroup(80)));

        var run = Run(pack, Group, "--skip", "50", "--limit", "4");

        using var report = JsonDocument.Parse(run.Output);
        var fields = report.RootElement.GetProperty("def").GetProperty("fields");
        Assert.Multiple(() =>
        {
            Assert.That(fields.GetProperty("total").GetInt32(), Is.EqualTo(85));
            Assert.That(fields.GetProperty("skipped").GetInt32(), Is.EqualTo(50));
            Assert.That(fields.GetProperty("shown").GetArrayLength(), Is.EqualTo(4));
            Assert.That(fields.GetProperty("shown")[0].GetProperty("path").GetString(),
                Is.EqualTo("members[49]"));
        });
    }

    [Test]
    public void ContentDef_AnIdNobodyLoaded_ExitsWithTheVerbsOwnCodeNamingTheId()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack("base", PackFolder.Manifest("base"), (Things, AThing()), (Groups, AGroup(2)));

        var run = Run(pack, "sample:nobody");

        using var report = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(NothingOfThatName));
            Assert.That(run.Error, Does.Contain("sample:nobody"));
            Assert.That(report.RootElement.TryGetProperty("def", out _), Is.False, "no def is printed");
        });
    }

    [Test]
    public void ContentDef_WithNoIdToPrint_IsAUsageError()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack("base", PackFolder.Manifest("base"), (Things, AThing()), (Groups, AGroup(2)));

        var run = Run(["content", "def", pack, "--json"]);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(UsageError));
            Assert.That(run.Error, Does.Contain("--id"));
        });
    }

    [Test]
    public void ContentDef_AnIdThatIsNotAName_IsAUsageError()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack("base", PackFolder.Manifest("base"), (Things, AThing()), (Groups, AGroup(2)));

        var run = Run(pack, "Not A Name");

        Assert.That(run.ExitCode, Is.EqualTo(UsageError));
    }

    // Nothing loads from content a stage refused, so there is no def to print: the faults are what the run
    // reports (design section 7).
    [Test]
    public void ContentDef_APackSetWithAFault_ReportsTheFaultAndPrintsNoDef()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack(
            "base",
            PackFolder.Manifest("base"),
            (Things, AThing().Replace("\"count\": 1", "\"count\": 1.5", StringComparison.Ordinal)),
            (Groups, AGroup(2)));

        var run = Run(pack, Thing);

        using var report = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults), run.Error);
            Assert.That(report.RootElement.GetProperty("errors").GetProperty("total").GetInt32(), Is.EqualTo(1));
            Assert.That(report.RootElement.TryGetProperty("def", out _), Is.False);
        });
    }

    [Test]
    public void ContentDef_WithoutJson_WritesTheDefAndOneLinePerField()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack("base", PackFolder.Manifest("base"), (Things, AThing()), (Groups, AGroup(2)));

        var run = Run(["content", "def", "--id", Thing, pack]);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(run.Output, Does.Contain($"{Thing} sample:thing slot 1"));
            Assert.That(run.Output, Does.Contain("13 fields"));
            Assert.That(run.Output, Does.Contain($"needs reference {Thing} slot 1 at base {Things}:9"),
                "a reference says the dense ID of the def it names");
            Assert.That(run.Output, Does.Contain($"measure record at base {Things}:11"),
                "a record holds its parts and no value of its own");
        });
    }

    // Ordinal comparisons and invariant formatting throughout, so a printed def reads the same on a machine
    // whose own letter and number order differ (.claude/rules/determinism.md).
    [Test]
    public void ContentDef_UnderATurkishCulture_PrintsTheSameDef()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack("base", PackFolder.Manifest("base"), (Things, AThing()), (Groups, AGroup(2)));
        var invariant = Run(pack, Thing);

        using var turkish = new WhileTheCultureIs(new CultureInfo("tr-TR"));
        var run = Run(pack, Thing);

        Assert.That(run.Output, Is.EqualTo(invariant.Output));
    }

    /// <summary>
    /// A pack that carries code brings its own def types with it, so a def of a type only that pack's code
    /// registers is read and printed with the pack it came from, with nothing of the mod in the catalog the
    /// verb was started with (work/m6-sample-mod/goal.md, *Done when*). Until this, a modder checking their
    /// own pack was told its every def was of a type nobody registered.
    /// </summary>
    [Test]
    public void ContentDef_ADefOfATypeThePacksOwnCodeBrings_PrintsItWithThatPack()
    {
        using var folder = PackFolder.Create();
        var pack = folder.PackCarrying(TheModsPack, TheModsAssembly, (Widgets, $"[{AWidget()}]"));

        var run = Run(pack, Widget);

        using var report = JsonDocument.Parse(run.Output);
        var def = report.RootElement.GetProperty("def");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(def.GetProperty("type").GetString(), Is.EqualTo("testmod:widget"));
            Assert.That(def.GetProperty("id").GetString(), Is.EqualTo(Widget));
            Assert.That(def.GetProperty("pack").GetString(), Is.EqualTo(TheModsPack));
            Assert.That(def.GetProperty("file").GetString(), Is.EqualTo(Widgets));
        });
    }

    /// <summary>One printed field of a def, by its path, which is what the verb's own JSON holds it under.</summary>
    private static JsonElement Field(JsonElement def, string path)
    {
        var found = def.GetProperty("fields").GetProperty("shown").EnumerateArray()
            .Where(field => string.Equals(field.GetProperty("path").GetString(), path, StringComparison.Ordinal))
            .ToArray();
        Assert.That(found, Has.Length.EqualTo(1), path);
        return found[0];
    }

    private static string[] Says(JsonElement field) =>
        [.. field.EnumerateObject().Select(member => member.Name)];

    /// <summary>A def of the sample pack's first def type, with a field of every kind it holds.</summary>
    private static string AThing() => $$"""
        [
          {
            "type": "sample:thing",
            "id": "{{Thing}}",
            "count": 1,
            "rate": 0.5,
            "enabled": true,
            "label": "one",
            "needs": "{{Thing}}",
            "steps": [1, 2],
            "measure": { "weight": 0.25, "limit": 4 },
            "source": { "from": "{{Group}}" }
          }
        ]
        """;

    /// <summary>
    /// A def of the other def type, whose references are a list: <paramref name="members"/> of them, so a
    /// list longer than one page of the verb's output has something to be printed from.
    /// </summary>
    private static string AGroup(int members) => $$"""
        [
          {
            "type": "sample:group",
            "id": "{{Group}}",
            "members": [{{string.Join(", ", Enumerable.Repeat($"\"{Thing}\"", members))}}],
            "measures": [],
            "labels": [],
            "flags": [],
            "rates": []
          }
        ]
        """;

    /// <summary>A def of the def type the mod's own code registers, referring to itself.</summary>
    private static string AWidget() => $$"""
        {
          "type": "testmod:widget",
          "id": "{{Widget}}",
          "batch": 1,
          "price": 0.5,
          "sold": true,
          "name": "one",
          "madeIn": "{{Widget}}",
          "trail": [1, 2],
          "grade": { "weight": 0.25, "limit": 4 }
        }
        """;

    // The mod's assembly as any pack's bytes: read off the disk beside these tests and written into a pack
    // folder, so the verb reaches it the way it reaches a modder's.
    private static byte[] TheModsAssembly =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "TestMod.dll"));

    /// <summary>
    /// A catalog of the one module that brings the sample pack's def types, which is how a mod's def types
    /// reach a verb as well: the verb takes its def types from the modules and nothing else.
    /// </summary>
    private static ModuleCatalog Catalog() => new(() => new SampleModule(), () => new EngineDefsModule());

    private static (int ExitCode, string Output, string Error) Run(string pack, string id, params string[] paging)
        => Run(["content", "def", "--id", id, pack, "--json", .. paging]);

    /// <summary>
    /// Runs the verb and writes what it wrote into the test's own output, so the JSON of a seeded pack set
    /// can be read without a window (.claude/rules/visibility.md).
    /// </summary>
    private static (int ExitCode, string Output, string Error) Run(string[] arguments)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(arguments, output, error, TimeProvider.System, Catalog());
        TestContext.Out.WriteLine($"econ {string.Join(' ', arguments)} -> {exitCode}");
        TestContext.Out.WriteLine(output.ToString());
        return (exitCode, output.ToString(), error.ToString());
    }
}

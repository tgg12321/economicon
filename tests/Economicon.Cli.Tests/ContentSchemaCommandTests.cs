// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Tests;
using NUnit.Framework;
using SampleBasePack;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// <c>econ content schema &lt;folder&gt;</c>: the JSON Schema of every registered def type written as one
/// file each, for the editor a modder writes def files in. The def types reach the verb in-process until the
/// mod loader exists (M6), as they do for <c>econ content validate</c>, so these run the same entry point as
/// the binary with a registry handed in.
/// </summary>
public partial class ContentSchemaCommandTests
{
    // Design section 9: 0 the schemas were written, 2 a usage error, 3 an engine error.
    private const int UsageError = 2;
    private const int EngineError = 3;

    /// <summary>The schema of a whole def file, which points at each def type's own.</summary>
    private const string DefFile = "defs.schema.json";

    private static readonly string[] TheSampleAndTheModsFiles =
        ["defs.schema.json", "sample~group.schema.json", "sample~thing.schema.json", "testmod~widget.schema.json"];

    private static readonly string[] BothOfTheIdsANaiveMappingWouldMerge =
        ["sample.x~y.schema.json", "sample~x.y.schema.json"];

    private static readonly string[] TheSampleAndTheModsDefTypes =
    [
        "sample:thing sample~thing.schema.json",
        "sample:group sample~group.schema.json",
        "testmod:widget testmod~widget.schema.json",
    ];

    private static readonly string[] TheModsDefTypeAlone = ["testmod:widget testmod~widget.schema.json"];

    private static readonly int[] TheFourExitCodes = [0, 1, 2, 3];

    [Test]
    public void ContentSchema_WithTheSampleAndTheModsDefTypes_WritesOneFilePerDefTypeAndTheDefFilesOwn()
    {
        using var folder = SchemaFolder.Create();

        var run = Run(["content", "schema", folder.Written], Registered());

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(folder.Files(), Is.EqualTo(TheSampleAndTheModsFiles));
        });
    }

    [Test]
    public void ContentSchema_WithTheSampleDefTypes_WritesNothingOutsideTheFolderItWasGiven()
    {
        using var folder = SchemaFolder.Create();

        Run(["content", "schema", folder.Written], Registered());

        Assert.That(
            folder.Everything(), Is.EqualTo(TheSampleAndTheModsFiles.Select(Inside).Prepend("schemas")));
    }

    [Test]
    public void ContentSchema_ADefTypesSchema_IsTheOneTheBuilderStatesWithTheFilesOwnNameInIt()
    {
        using var folder = SchemaFolder.Create();
        var registry = Registered();

        Run(["content", "schema", folder.Written], registry);

        // Printed as it was written, so that what a modder's editor reads can be looked at without a window
        // (.claude/rules/visibility.md).
        TestContext.Out.WriteLine(folder.Text("sample~thing.schema.json"));
        using var written = JsonDocument.Parse(folder.Text("sample~thing.schema.json"));
        Assert.Multiple(() =>
        {
            Assert.That(written.RootElement.GetProperty("$id").GetString(), Is.EqualTo("sample~thing.schema.json"));
            Assert.That(
                Declaring(written.RootElement).GetProperty("properties").GetProperty("type")
                    .GetProperty("const").GetString(),
                Is.EqualTo("sample:thing"));
            Assert.That(
                Fields(Declaring(written.RootElement)),
                Is.EqualTo(Fields(Declaring(JsonDocument.Parse(
                    DefSchema.Of(registry, BasePack.ThingType).ToJsonString()).RootElement))));
        });
    }

    // One file mixes def types, so the schema of a whole def file is a list whose items pick the schema of
    // the type each def names.
    [Test]
    public void ContentSchema_TheDefFilesSchema_IsAListWhosePartsAreEveryDefTypesOwnFile()
    {
        using var folder = SchemaFolder.Create();

        Run(["content", "schema", folder.Written], Registered());

        using var written = JsonDocument.Parse(folder.Text(DefFile));
        Assert.Multiple(() =>
        {
            Assert.That(written.RootElement.GetProperty("$id").GetString(), Is.EqualTo(DefFile));
            Assert.That(written.RootElement.GetProperty("type").GetString(), Is.EqualTo("array"));
            Assert.That(
                written.RootElement.GetProperty("items").GetProperty("oneOf").EnumerateArray()
                    .Select(part => part.GetProperty("$ref").GetString())
                    .Order(StringComparer.Ordinal),
                Is.EqualTo(TheSampleAndTheModsFiles.Where(IsADefTypesFile)));
        });
    }

    // The colon becomes a character no ID may hold, so an ID whose pack holds the dot and one whose name
    // does are two names and not one file the second overwrites.
    [Test]
    public void ContentSchema_TwoDefTypeIdsANaiveMappingWouldMerge_GetTwoFiles()
    {
        using var folder = SchemaFolder.Create();
        var registry = OneDefTypePerId("sample:x.y", "sample.x:y");

        var run = Run(["content", "schema", folder.Written], registry);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(
                folder.Files().Where(IsADefTypesFile), Is.EqualTo(BothOfTheIdsANaiveMappingWouldMerge));
        });
    }

    // Names Windows keeps for its devices, a name the file system would trim, and a name that reads as a
    // step up a folder: each is a def type ID a pack may hold, so each gets a file of its own inside the
    // folder and nothing outside it (goal.md, Risks, "Cross-OS bytes and file names").
    [TestCase("con:thing", "con~thing.schema.json")]
    [TestCase("sample:nul", "sample~nul.schema.json")]
    [TestCase("con.x:y", "con.x~y.schema.json")]
    [TestCase("sample:thing.", "sample~thing..schema.json")]
    [TestCase("sample:a..b", "sample~a..b.schema.json")]
    [TestCase("..:..", "..~...schema.json")]
    public void ContentSchema_ADefTypeIdTheFileSystemWouldTripOver_GetsAFileInsideTheFolder(
        string typeId, string file)
    {
        using var folder = SchemaFolder.Create();

        var run = Run(["content", "schema", folder.Written], OneDefTypePerId(typeId));

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(folder.Files(), Does.Contain(file));
            Assert.That(folder.Everything(), Has.Length.EqualTo(3));
        });
    }

    [Test]
    public void ContentSchema_WithNoDefTypes_WritesNoFileAndSaysNoneReachedTheRun()
    {
        using var folder = SchemaFolder.Create();

        var run = Run(["content", "schema", folder.Written], defTypes: null);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(folder.Files(), Is.Empty);
            Assert.That(run.Output, Does.Contain("no def types"));
        });
    }

    // The bytes are the same whoever runs the verb and wherever: a schema holds the bounds of a whole number
    // and of a Fixed64, which a culture that writes a decimal comma would otherwise write its own way.
    [Test]
    public void ContentSchema_RunTwice_WritesTheSameBytesBothTimes()
    {
        using var folder = SchemaFolder.Create();
        Run(["content", "schema", folder.Written], Registered());
        var first = TheBytesOfEveryFile(folder);

        Run(["content", "schema", folder.Written], Registered());

        Assert.That(TheBytesOfEveryFile(folder), Is.EqualTo(first));
    }

    [Test]
    public void ContentSchema_UnderATurkishCulture_WritesTheSameBytesAsUnderTheInvariantOne()
    {
        using var folder = SchemaFolder.Create();
        Run(["content", "schema", folder.Written], Registered());
        var invariant = TheBytesOfEveryFile(folder);

        using var turkish = new WhileTheCultureIs(new CultureInfo("tr-TR"));
        Run(["content", "schema", folder.Written], Registered());

        Assert.That(TheBytesOfEveryFile(folder), Is.EqualTo(invariant));
    }

    // A golden copy compared byte for byte on three operating systems cannot hold the line ending of
    // whichever one wrote it.
    [Test]
    public void ContentSchema_EveryFileItWrites_EndsEveryLineWithOneNewlineAndNoCarriageReturn()
    {
        using var folder = SchemaFolder.Create();

        Run(["content", "schema", folder.Written], Registered());

        Assert.Multiple(() =>
        {
            foreach (var file in folder.Files())
            {
                var text = folder.Text(file);
                Assert.That(text, Does.Not.Contain("\r"), file);
                Assert.That(text, Does.EndWith("\n"), file);
                Assert.That(text, Does.Contain("\n  \"$id\""), file);
            }
        });
    }

    [Test]
    public void ContentSchema_WithJson_ListsEveryDefTypeWithItsFileAndTheDefFilesOwn()
    {
        using var folder = SchemaFolder.Create();

        var run = Run(["content", "schema", folder.Written, "--json"], Registered());

        using var report = JsonDocument.Parse(run.Output);
        var schemas = report.RootElement.GetProperty("schemas");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(schemas.GetProperty("folder").GetString(), Is.EqualTo(folder.Written));
            Assert.That(schemas.GetProperty("defFile").GetString(), Is.EqualTo(DefFile));
            Assert.That(schemas.GetProperty("total").GetInt32(), Is.EqualTo(3));
            Assert.That(Listed(schemas), Is.EqualTo(TheSampleAndTheModsDefTypes));
        });
    }

    // Bounded output: a page of it, what it holds in all, and how much of it was passed over
    // (.claude/rules/visibility.md).
    [Test]
    public void ContentSchema_WithJsonAndAPageAskedFor_ShowsThatPageWithTheTotalAndWhatWasPassedOver()
    {
        using var folder = SchemaFolder.Create();

        var run = Run(["content", "schema", folder.Written, "--json", "--limit", "1", "--skip", "2"],
            Registered());

        using var report = JsonDocument.Parse(run.Output);
        var schemas = report.RootElement.GetProperty("schemas");
        Assert.Multiple(() =>
        {
            Assert.That(schemas.GetProperty("total").GetInt32(), Is.EqualTo(3));
            Assert.That(schemas.GetProperty("skipped").GetInt32(), Is.EqualTo(2));
            Assert.That(schemas.GetProperty("limit").GetInt32(), Is.EqualTo(1));
            Assert.That(Listed(schemas), Is.EqualTo(TheModsDefTypeAlone));
        });
    }

    // The folder is the caller's: it may hold a modder's own schemas, or last week's copy of these.
    [Test]
    public void ContentSchema_OverAFolderThatHoldsOtherFiles_ReplacesItsOwnAndLeavesTheRestAlone()
    {
        using var folder = SchemaFolder.Create();
        Directory.CreateDirectory(folder.Written);
        File.WriteAllText(Path.Combine(folder.Written, "mine.schema.json"), "{}");
        File.WriteAllText(Path.Combine(folder.Written, "sample~thing.schema.json"), "{}");

        var run = Run(["content", "schema", folder.Written], Registered());

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(folder.Text("mine.schema.json"), Is.EqualTo("{}"));
            Assert.That(folder.Text("sample~thing.schema.json"), Is.Not.EqualTo("{}"));
        });
    }

    // One folder, and a folder with a name: none, two, and a name of no characters are each no command line.
    [TestCase("content schema", TestName = "ContentSchema_WithNoFolderAtAll_IsAUsageError")]
    [TestCase("content schema one two", TestName = "ContentSchema_WithTwoFolders_IsAUsageError")]
    [TestCase("content schema ", TestName = "ContentSchema_WithAFolderOfNoName_IsAUsageError")]
    public void ContentSchema_WithoutTheOneFolderItTakes_IsAUsageError(string commandLine)
    {
        var run = Run(commandLine.Split(' '), Registered());

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(UsageError));
            Assert.That(run.Error, Does.Contain("econ content schema <folder>"));
        });
    }

    [Test]
    public void ContentSchema_WhereAFileSitsAtTheFoldersOwnPath_IsAnEngineError()
    {
        using var folder = SchemaFolder.Create();
        File.WriteAllText(folder.Written, "not a folder");

        var run = Run(["content", "schema", folder.Written], Registered());

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(EngineError));
            Assert.That(run.Error, Is.Not.Empty);
        });
    }

    // An agent learns the verb from help alone (.claude/rules/visibility.md): one table is both what the
    // binary dispatches by and what help prints, so naming the sub-verb there is naming it in both.
    [Test]
    public void Help_TheContentVerb_NamesSchemaAndEveryExitCodeItCanReturn()
    {
        var run = Run(["help", "--json"], defTypes: null);

        using var report = JsonDocument.Parse(run.Output);
        var content = report.RootElement.GetProperty("verbs").EnumerateArray()
            .Single(verb => string.Equals(verb.GetProperty("name").GetString(), "content", StringComparison.Ordinal));
        Assert.Multiple(() =>
        {
            Assert.That(content.GetProperty("takes").GetString(), Does.Contain("schema <folder>"));
            Assert.That(content.GetProperty("usage").GetString(), Does.Contain("--json"));
            Assert.That(
                content.GetProperty("exitCodes").EnumerateArray().Select(code => code.GetProperty("code").GetInt32()),
                Is.EqualTo(TheFourExitCodes));
        });
    }

    private static byte[][] TheBytesOfEveryFile(SchemaFolder folder) =>
        [.. folder.Files().Select(folder.Bytes)];

    private static string[] Listed(JsonElement schemas) =>
        [.. schemas.GetProperty("shown").EnumerateArray()
            .Select(schema => $"{schema.GetProperty("type").GetString()} {schema.GetProperty("file").GetString()}")];

    private static bool IsADefTypesFile(string file) =>
        !string.Equals(file, DefFile, StringComparison.Ordinal);

    private static string Inside(string file) => Path.Combine("schemas", file);

    private static string[] Fields(JsonElement form) =>
        [.. form.GetProperty("properties").EnumerateObject().Select(field => field.Name)];

    // The names a pack writes an operation under, spelled out because these tests read a written file from
    // the outside, as a modder's editor does.
    private static readonly string[] Operations = ["add", "replace", "patch", "remove"];

    // A schema offers one form per way a def file entry can be written (DefSchemaOperationTests). The form
    // that declares a def whole is the one writing none of the operations, and it holds the def type's own
    // fields as its members.
    private static JsonElement Declaring(JsonElement schema)
        => schema.GetProperty("oneOf").EnumerateArray().Single(form =>
            !form.GetProperty("properties").EnumerateObject()
                .Any(member => Operations.Contains(member.Name, StringComparer.Ordinal)));

    /// <summary>
    /// A registry holding the sample base pack's two def types and the mod's one, each registered through
    /// the one public call every def type goes through, so the mod's kind of content is in the written
    /// schemas from its registration alone.
    /// </summary>
    private static DefTypeRegistry Registered()
    {
        var registry = new DefTypeRegistry();
        BasePack.Register(registry);
        WidgetPack.Register(registry);
        return registry;
    }

    /// <summary>
    /// One def type per ID, all of them the sample pack's record type: what a file is named by is the def
    /// type's ID, and the record behind it says nothing about the name.
    /// </summary>
    private static DefTypeRegistry OneDefTypePerId(params string[] typeIds)
    {
        var registry = new DefTypeRegistry();
        foreach (var typeId in typeIds)
        {
            registry.Add<ThingDef>(new NamespacedId(typeId), SampleDefs.Default);
        }

        return registry;
    }

    private static (int ExitCode, string Output, string Error) Run(
        string[] arguments, DefTypeRegistry? defTypes)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(arguments, output, error, defTypes);
        TestContext.Out.WriteLine($"econ {string.Join(' ', arguments)} -> {exitCode}");
        TestContext.Out.WriteLine(output.ToString());
        return (exitCode, output.ToString(), error.ToString());
    }
}

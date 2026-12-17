// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Content;
using Economicon.Sim;
using Economicon.Content.Tests;
using NUnit.Framework;
using SampleBasePack;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// <c>econ content write</c>: the loaded content written back out as packs in the canonical form, which is
/// what the content fingerprint is taken over (work/m3-fingerprint/goal.md). An agent that can write the
/// form can read it, diff two loads and see what a mod changed without a window
/// (.claude/rules/visibility.md). The def types reach the verb in-process until the mod loader exists (M6).
/// </summary>
public class ContentWriteCommandTests
{
    // Design section 9: 0 no faults, 1 content faults, 2 usage error, 3 engine error.
    private const int ContentFaults = 1;

    private const int UsageError = 2;

    private const int EngineError = 3;

    private const string ModId = "testmod";

    private const string ModDefs = "defs/widgets.json";

    private const string Widget = "testmod:widget-001";

    /// <summary>The sample pack's eight defs and the mod's one, each under the pack whose file declared it.</summary>
    private static readonly string[] TheTwoPacksAndTheirDefCounts = ["sample 10", "testmod 1"];

    /// <summary>Everything the verb says about one pack it wrote, and nothing else.</summary>
    private static readonly string[] WhatAPackSays = ["id", "defs"];

    [Test]
    public void ContentWrite_ThePacksOfASamplePackAndAMod_WritesAPackFolderPerPackWithItsOwnDefCount()
    {
        using var folder = PackFolder.Create();
        var into = folder.PathOf("written");

        var run = Run(Asking(folder, into, "--json"));

        using var report = JsonDocument.Parse(run.Output);
        var written = report.RootElement.GetProperty("written");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(written.GetProperty("folder").GetString(), Is.EqualTo(into));
            Assert.That(PacksIn(written), Is.EqualTo(TheTwoPacksAndTheirDefCounts));
            Assert.That(NamesOf(written.GetProperty("packs")[0]), Is.EqualTo(WhatAPackSays));
            Assert.That(File.Exists(Path.Combine(into, "sample", "pack.json")), Is.True);
            Assert.That(File.Exists(Path.Combine(into, ModId, "defs", "defs.json")), Is.True);
        });
    }

    // The point of the form: what it writes is a pack set again. A field kind written as text the loader
    // cannot read back would show up here as a fault and nowhere else.
    [Test]
    public void ContentWrite_TheFoldersItWrote_LoadAgainWithNoFaults()
    {
        using var folder = PackFolder.Create();
        var into = folder.PathOf("written");
        Run(Asking(folder, into));

        var reloaded = Run(
            ["content", "validate", Path.Combine(into, "sample"), Path.Combine(into, ModId), "--json"]);

        using var report = JsonDocument.Parse(reloaded.Output);
        Assert.Multiple(() =>
        {
            Assert.That(reloaded.ExitCode, Is.Zero, reloaded.Error);
            Assert.That(report.RootElement.GetProperty("packs").GetProperty("total").GetInt32(), Is.EqualTo(2));
        });
    }

    // Every field kind the mod's def type uses - a whole number, a Fixed64, truth, text, a reference, a list
    // and a nested record - comes back with the value it was written from, read through the printer that does
    // not go through the writer.
    [Test]
    public void ContentWrite_ADefOfTheWrittenPacks_HoldsTheFieldValuesTheDefItWasWrittenFromHeld()
    {
        using var folder = PackFolder.Create();
        var into = folder.PathOf("written");
        var sources = Asking(folder, into);
        var before = Run(["content", "def", "--id", Widget, sources[4], sources[5], "--json"]);
        Run(sources);

        var after = Run(
            ["content", "def", "--id", Widget, Path.Combine(into, "sample"), Path.Combine(into, ModId), "--json"]);

        Assert.That(FieldsIn(after.Output), Is.EqualTo(FieldsIn(before.Output)), after.Output);
    }

    // The mod's def type, registered through the same public registry a mod's def type goes through and
    // with no code in the mod beyond that registration: the content the command loaded against what the
    // folders it wrote load back as, def by def and field by field. The field test above asks one verb about
    // one def; this is the whole of both loads, which is what the fingerprint is taken over.
    [Test]
    [Category("Slow")]
    public void ContentWrite_TheFoldersItWrote_HoldEveryDefAtTheSameSlotWithTheSameFields()
    {
        using var folder = PackFolder.Create();
        var into = folder.PathOf("written");
        var sources = Asking(folder, into);
        var run = Run(sources);
        Assert.That(run.ExitCode, Is.Zero, run.Error);

        var registry = Registered();
        using var before = Opened(sources[4], sources[5]);
        using var after = Opened(Path.Combine(into, "sample"), Path.Combine(into, ModId));

        Assert.That(
            RoundTrip.ReasonTheWrittenContentDiffers(
                Loaded(before, registry), Loaded(after, registry), registry),
            Is.Null);
    }

    private static PackSet Opened(string pack, string mod)
    {
        var packs = PackSet.Open([pack, mod]);
        Assert.That(packs.Errors, Is.Empty, string.Join("; ", packs.Errors.Select(fault => fault.ToString())));
        return packs;
    }

    private static ContentLoad Loaded(PackSet packs, DefTypeRegistry registry)
    {
        var load = ContentLoad.Of(packs, registry, new RuleValueCatalogue([]));
        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));
        return load;
    }

    [Test]
    public void ContentWrite_WithoutJson_PrintsTheFolderAndOneLinePerPack()
    {
        using var folder = PackFolder.Create();
        var into = folder.PathOf("written");

        var run = Run(Asking(folder, into));

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(run.Output, Does.Contain($"2 packs written to {into}"));
            Assert.That(run.Output, Does.Contain("  sample 10 defs"));
            Assert.That(run.Output, Does.Contain($"  {ModId} 1 def"));
        });
    }

    // Where to write is the one thing the verb cannot guess, so a command line without it is a mistake in
    // what was asked for and nothing is read from disk.
    [Test]
    public void ContentWrite_WithNoFolderToWriteTo_IsAUsageErrorNamingTheVerb()
    {
        var run = Run(["content", "write", BasePack.Folder]);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(UsageError));
            Assert.That(run.Error, Does.Contain("econ content write"));
            Assert.That(run.Error, Does.Contain("--out"));
        });
    }

    // Without def types nothing says what fields a def has, so no def is bound and there is nothing to
    // write: the run says so and writes no folder rather than writing empty packs.
    [Test]
    public void ContentWrite_WithNoDefTypesToBindAgainst_WritesNothingAndSaysWhy()
    {
        using var folder = PackFolder.Create();
        var into = folder.PathOf("written");

        var run = Run(Asking(folder, into, "--json"), defTypes: null);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(EngineError));
            Assert.That(run.Error, Does.Contain("no def types"));
            Assert.That(Directory.Exists(into), Is.False);
        });
    }

    // Content that did not load has no canonical form: the faults are what the run has to say, and a half
    // written folder would be worse than none.
    [Test]
    public void ContentWrite_APackWhoseDefNamesNoKnownType_ReportsTheFaultAndWritesNothing()
    {
        using var folder = PackFolder.Create();
        var into = folder.PathOf("written");
        var mod = folder.Pack(
            "mod", PackFolder.Manifest(ModId, dependencies: "sample"), (ModDefs, $"[{AWidget("nowhere:kind")}]"));

        var run = Run(["content", "write", "--out", into, BasePack.Folder, mod, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults), run.Output);
            Assert.That(report.RootElement.GetProperty("errors").GetProperty("total").GetInt32(),
                Is.GreaterThan(0));
            Assert.That(Directory.Exists(into), Is.False);
        });
    }

    // A mod chooses its own ID, and the ID rule allows '.', so '..' is an ID a pack can declare. Written
    // through, its folder is the parent of the one asked for: the run would overwrite a pack already there
    // and still say ok. The refusal is the same whichever way the verb reports.
    [TestCase(true)]
    [TestCase(false)]
    public void ContentWrite_APackWhoseIdIsNotOnePlainFolderName_SaysWhyAndWritesNothing(bool json)
    {
        using var folder = PackFolder.Create();
        var into = folder.PathOf(Path.Combine("written", "keep"));
        var pack = folder.Pack("dots", PackFolder.Manifest(".."));
        string[] asking = json
            ? ["content", "write", "--out", into, pack, "--json"]
            : ["content", "write", "--out", into, pack];

        var run = Run(asking);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(EngineError), run.Output);
            Assert.That(run.Error, Does.Contain("'..'").And.Contain("folder name"));
            Assert.That(run.Output, Is.Empty);
            Assert.That(File.Exists(folder.PathOf(Path.Combine("written", "pack.json"))), Is.False);
            Assert.That(Directory.Exists(into), Is.False);
        });
    }

    /// <summary>
    /// The sample base pack and a data-only mod that depends on it and brings one widget, written into
    /// <paramref name="into"/>. The two pack paths are the last two words before the options, which a test
    /// that asks another verb about the same pack set reads back.
    /// </summary>
    private static string[] Asking(PackFolder folder, string into, params string[] options)
    {
        var mod = folder.Pack(
            "mod",
            PackFolder.Manifest(ModId, dependencies: "sample"),
            (ModDefs, $"[{AWidget(WidgetPack.WidgetType.ToString())}]"));
        return ["content", "write", "--out", into, BasePack.Folder, mod, .. options];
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

    private static DefTypeRegistry Registered()
    {
        var registry = ModuleDefTypes.Of(new SampleModule(), new WidgetModule(), new EngineDefsModule());
        return registry;
    }

    private static string[] PacksIn(JsonElement written) =>
        [.. written.GetProperty("packs").EnumerateArray().Select(
            pack => FormattableString.Invariant(
                $"{pack.GetProperty("id").GetString()} {pack.GetProperty("defs").GetInt32()}"))];

    /// <summary>
    /// Each field of a printed def as its path, kind and value, leaving out the pack, file and line: a
    /// written pack holds its values in files of its own, so only the values can be the same.
    /// </summary>
    private static string[] FieldsIn(string output)
    {
        using var report = JsonDocument.Parse(output);
        return [.. report.RootElement.GetProperty("def").GetProperty("fields").GetProperty("shown")
            .EnumerateArray()
            .Select(field => string.Join(
                ' ',
                field.GetProperty("path").GetString(),
                field.GetProperty("kind").GetString(),
                field.GetProperty("value").GetString()))];
    }

    private static string[] NamesOf(JsonElement entry) =>
        [.. entry.EnumerateObject().Select(field => field.Name)];

    private static (int ExitCode, string Output, string Error) Run(string[] arguments) =>
        Run(arguments, Registered());

    /// <summary>
    /// Runs the verb and writes what it wrote into the test's own output, so an agent reading this test's
    /// log sees the JSON of a real run (.claude/rules/visibility.md).
    /// </summary>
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

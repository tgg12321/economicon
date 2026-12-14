// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using System.Globalization;
using System.Text.Json;
using Economicon.Content;
using Economicon.Core.Tests;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Cli.Tests;

/// <summary>
/// <c>econ content validate</c> once the def types are known: stage (b), where every def of every pack is
/// bound to its record type and each fault names the pack, the file, the line, the stage, what is wrong and
/// the def type, def and field it is about. Until the mod loader exists (M6) the def types reach the verb
/// in-process, as a mod's module reaches <c>diag</c> and a mod's scenario reaches <c>bench</c>; no engine file
/// names the sample pack.
/// </summary>
public class ContentValidateDefsTests
{
    // Design section 9: 0 no faults, 1 content faults.
    private const int ContentFaults = 1;

    private const string Things = "defs/things.json";

    private const string OneDef = """
          {
            "type": "sample:thing",
            "id": "sample:thing-001",
            "count": 1,
            "rate": 0.5,
            "enabled": true,
            "label": "one",
            "needs": "sample:thing-001",
            "steps": [1, 2],
            "measure": { "weight": 0.25, "limit": 4 }
          }
        """;

    private const string OneThing = $"[\n{OneDef}\n]";

    /// <summary>Every fault kind stage (b) reports, each with a seeded def file of its own.</summary>
    private static readonly string[] EveryDefFault =
    [
        "unclosed-array", "unknown-field", "wrong-field-type", "missing-field", "malformed-number",
    ];

    private static readonly string[] BrokenFileThenTheOtherFault = ["unclosed-array", "malformed-number"];

    private static readonly string[] TheNumberThenTheWrongType = ["malformed-number", "wrong-field-type"];

    private static readonly string[] TheBasePackThenTheMod = ["zzz.base", "aaa.mod"];

    [Test]
    public void ContentValidate_TheSampleBasePack_ExitsZero_AndSaysTheDefsWereChecked()
    {
        var run = Run(["content", "validate", BasePack.Folder, "--json"], Catalog());

        using var report = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(report.RootElement.GetProperty("ok").GetBoolean(), Is.True);
            Assert.That(report.RootElement.GetProperty("defsChecked").GetBoolean(), Is.True);
            Assert.That(report.RootElement.GetProperty("errors").GetProperty("total").GetInt32(), Is.Zero);
        });
    }

    // Without def types nothing says what fields a def has, so the defs are not checked rather than reported
    // as a pack full of unknown types - the same way a pack's game versions go unchecked without a game.
    [Test]
    public void ContentValidate_WithNoModuleBringingDefTypes_ExitsZero_AndSaysTheDefsWereNotChecked()
    {
        var run = Run(["content", "validate", BasePack.Folder, "--json"], NoModuleBringsADefType);

        using var report = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(report.RootElement.GetProperty("defsChecked").GetBoolean(), Is.False);
            Assert.That(report.RootElement.GetProperty("errors").GetProperty("total").GetInt32(), Is.Zero);
        });
    }

    [TestCase("a field nobody declared", "unknown-field", 5, "nope")]
    [TestCase("a field of the wrong type", "wrong-field-type", 7, "enabled")]
    [TestCase("a field written as null", "wrong-field-type", 8, "label")]
    [TestCase("a reference that is not a name", "wrong-field-type", 9, "needs")]
    [TestCase("a def id that is not a name", "wrong-field-type", 4, "id")]
    [TestCase("a required field left out", "missing-field", 2, "enabled")]
    [TestCase("a required field left out of a nested record", "missing-field", 11, "measure.limit")]
    [TestCase("a count with a fraction", "malformed-number", 5, "count")]
    [TestCase("a rate past what a number holds", "malformed-number", 6, "rate")]
    public void ContentValidate_ADefSeededWithOneFault_ExitsOne_AndReportsItOnceAtItsLineWithWhatItIsAbout(
        string seed, string kind, int line, string field)
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack("base", PackFolder.Manifest("base"), (Things, DefsSeededWith(seed)));

        var run = Run(["content", "validate", pack, "--json"], Catalog());

        using var report = JsonDocument.Parse(run.Output);
        var errors = report.RootElement.GetProperty("errors");
        var only = Shown(errors, 0);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults), run.Error);
            Assert.That(errors.GetProperty("total").GetInt32(), Is.EqualTo(1), run.Output);
            Assert.That(only.GetProperty("kind").GetString(), Is.EqualTo(kind));
            Assert.That(only.GetProperty("stage").GetString(), Is.EqualTo("binding"));
            Assert.That(only.GetProperty("pack").GetString(), Is.EqualTo("base"));
            Assert.That(only.GetProperty("path").GetString(), Is.EqualTo(Things));
            Assert.That(only.GetProperty("line").GetInt32(), Is.EqualTo(line));
            Assert.That(Ids(only)[0], Is.EqualTo("sample:thing"), "the def type");
            Assert.That(Ids(only)[^1], Is.EqualTo(field), "the field path");
            Assert.That(only.GetProperty("message").GetString(), Is.Not.Empty);
        });
    }

    // The faults outside the epic's stage-(b) kinds: a boundary error apiece, with pack, file, line and a
    // plain message, and both lines where a modder has two to look at (goal.md, "Precise field errors").
    [TestCase("a field written twice", "repeated-key", 6, 5)]
    [TestCase("a def id the pack already used", "def-id-twice-in-pack", 13, 2)]
    [TestCase("a def type nobody registered", "unknown-def-type", 3, null)]
    [TestCase("a file nested deeper than a file may be", "nesting-too-deep", 1, null)]
    [TestCase("a list longer than a list may be", "list-too-long", 10, null)]
    [TestCase("text longer than text may be", "text-too-long", 8, null)]
    [TestCase("more digits than a number may have", "malformed-number", 6, null)]
    public void ContentValidate_APackSeededWithOneBoundaryFault_ExitsOne_AndReportsItAtItsLine(
        string seed, string kind, int line, int? alsoLine)
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack("base", PackFolder.Manifest("base"), (Things, DefsSeededWith(seed)));

        var run = Run(["content", "validate", pack, "--json"], Catalog());

        using var report = JsonDocument.Parse(run.Output);
        var errors = report.RootElement.GetProperty("errors");
        var only = Shown(errors, 0);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults), run.Error);
            Assert.That(errors.GetProperty("total").GetInt32(), Is.EqualTo(1), run.Output);
            Assert.That(only.GetProperty("kind").GetString(), Is.EqualTo(kind));
            Assert.That(only.GetProperty("stage").GetString(), Is.EqualTo("binding"));
            Assert.That(only.GetProperty("pack").GetString(), Is.EqualTo("base"));
            Assert.That(only.GetProperty("path").GetString(), Is.EqualTo(Things));
            Assert.That(only.GetProperty("line").GetInt32(), Is.EqualTo(line));
            Assert.That(only.GetProperty("message").GetString(), Is.Not.Empty);
            Assert.That(
                only.TryGetProperty("also", out var also) ? also.GetProperty("line").GetInt32() : (int?)null,
                Is.EqualTo(alsoLine),
                "a fault a modder has two lines to look at names both of them");
        });
    }

    [Test]
    public void ContentValidate_ADefFileWithASyntaxError_ExitsOne_AndReportsItAtItsLine()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack("base", PackFolder.Manifest("base"), (Things, DefsSeededWith("a def file nobody closed")));

        var run = Run(["content", "validate", pack, "--json"], Catalog());

        using var report = JsonDocument.Parse(run.Output);
        var only = Shown(report.RootElement.GetProperty("errors"), 0);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults), run.Error);
            Assert.That(report.RootElement.GetProperty("errors").GetProperty("total").GetInt32(), Is.EqualTo(1));
            Assert.That(only.GetProperty("kind").GetString(), Is.EqualTo("unclosed-array"));
            Assert.That(only.GetProperty("stage").GetString(), Is.EqualTo("binding"));
            Assert.That(only.GetProperty("path").GetString(), Is.EqualTo(Things));
        });
    }

    // The resolving stage through the verb: what a def inherits is worked out after every def's own fields
    // have bound, so a parent nothing declares is reported with its own stage and the line it is named on.
    // The rest of the stage's kinds, and a pack set holding all of them at once, are the next task's.
    [Test]
    public void ContentValidate_ADefNamingAParentNoPackDeclares_ExitsOne_AndReportsItAtTheResolvingStage()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack(
            "base", PackFolder.Manifest("base"), (Things, DefsSeededWith("a parent no pack declares")));

        var run = Run(["content", "validate", pack, "--json"], Catalog());

        using var report = JsonDocument.Parse(run.Output);
        var errors = report.RootElement.GetProperty("errors");
        var only = Shown(errors, 0);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults), run.Error);
            Assert.That(errors.GetProperty("total").GetInt32(), Is.EqualTo(1), run.Output);
            Assert.That(only.GetProperty("kind").GetString(), Is.EqualTo("missing-parent"));
            Assert.That(only.GetProperty("stage").GetString(), Is.EqualTo("resolving"));
            Assert.That(only.GetProperty("pack").GetString(), Is.EqualTo("base"));
            Assert.That(only.GetProperty("path").GetString(), Is.EqualTo(Things));
            Assert.That(only.GetProperty("line").GetInt32(), Is.EqualTo(5));
            Assert.That(Ids(only), Does.Contain("sample:nobody"));
        });
    }

    [Test]
    public void ContentValidate_EveryKindOfDefFaultOnePerFile_ReportsThemAllInOneRun()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack("base", PackFolder.Manifest("base"), FaultyFiles());

        var run = Run(["content", "validate", pack, "--json"], Catalog());

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults), run.Error);
            Assert.That(KindsReported(run.Output), Is.EquivalentTo(EveryDefFault));
        });
    }

    [Test]
    public void ContentValidate_TheSameFilesWithoutTheFaults_ExitsZeroWithNoError()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack("base", PackFolder.Manifest("base"), SoundFiles());

        var run = Run(["content", "validate", pack, "--json"], Catalog());

        using var report = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(report.RootElement.GetProperty("errors").GetProperty("total").GetInt32(), Is.Zero, run.Output);
            Assert.That(report.RootElement.GetProperty("defsChecked").GetBoolean(), Is.True);
        });
    }

    // A file nobody can parse has no defs to report anything else about, and the pack's other files are its
    // own: a reader that stopped at the first broken file would hide every other fault of the pack.
    [Test]
    public void ContentValidate_ADefFileWithASyntaxError_StillChecksThePacksOtherFiles()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack(
            "base",
            PackFolder.Manifest("base"),
            ("defs/broken.json", DefsSeededWith("a def file nobody closed")),
            (Things, DefsSeededWith("a count with a fraction")));

        var run = Run(["content", "validate", pack, "--json"], Catalog());

        Assert.That(KindsReported(run.Output), Is.EqualTo(BrokenFileThenTheOtherFault));
    }

    [Test]
    public void ContentValidate_OneDefWithTwoDifferentFaults_ReportsBoth()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack("base", PackFolder.Manifest("base"), (Things, DefsSeededWith("two faults at once")));

        var run = Run(["content", "validate", pack, "--json"], Catalog());

        Assert.That(KindsReported(run.Output), Is.EqualTo(TheNumberThenTheWrongType));
    }

    // Stage (b) runs only once stage (a) found nothing: a pack whose manifest cannot be read has no ID for a
    // def's fault to name.
    [Test]
    public void ContentValidate_APackWithABrokenManifestAndABrokenDef_ReportsOnlyTheManifestFault()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack("base", """{ "id": "base", """, (Things, DefsSeededWith("a count with a fraction")));

        var run = Run(["content", "validate", pack, "--json"], Catalog());

        using var report = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(report.RootElement.GetProperty("errors").GetProperty("total").GetInt32(), Is.EqualTo(1));
            Assert.That(Shown(report.RootElement.GetProperty("errors"), 0).GetProperty("stage").GetString(),
                Is.EqualTo("reading"));
            Assert.That(report.RootElement.GetProperty("defsChecked").GetBoolean(), Is.False);
        });
    }

    // Pack by pack in load order, not by pack ID: the pack a mod depends on is read first whatever either is
    // called, so a modder reads the faults in the order the engine met them.
    [Test]
    public void ContentValidate_FaultsInTwoPacks_ReportsThemInLoadOrderAndNotByPackId()
    {
        using var folder = PackFolder.Create();
        var late = folder.Pack(
            "aaa", PackFolder.Manifest("aaa.mod", dependencies: "zzz.base"),
            (Things, DefsSeededWith("a count with a fraction")));
        var early = folder.Pack(
            "zzz", PackFolder.Manifest("zzz.base"), (Things, DefsSeededWith("a field of the wrong type")));

        var run = Run(["content", "validate", late, early, "--json"], Catalog());

        Assert.That(PacksReported(run.Output), Is.EqualTo(TheBasePackThenTheMod));
    }

    [Test]
    public void ContentValidate_RunTwice_ReportsTheFaultsInTheSameOrder()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack("base", PackFolder.Manifest("base"), FaultyFiles());

        var first = Run(["content", "validate", pack, "--json"], Catalog());
        var second = Run(["content", "validate", pack, "--json"], Catalog());

        Assert.That(second.Output, Is.EqualTo(first.Output));
    }

    // Ordinal comparisons throughout, so the order holds under a culture whose own letter order differs.
    [Test]
    public void ContentValidate_UnderATurkishCulture_ReportsTheFaultsInTheSameOrder()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack("base", PackFolder.Manifest("base"), FaultyFiles());
        var invariant = Run(["content", "validate", pack, "--json"], Catalog());

        using var turkish = new WhileTheCultureIs(new CultureInfo("tr-TR"));
        var run = Run(["content", "validate", pack, "--json"], Catalog());

        Assert.That(run.Output, Is.EqualTo(invariant.Output));
    }

    [Test]
    public void ContentValidate_MoreDefFaultsThanThePageHolds_SaysHowManyThereAreAndPagesThroughThem()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack("base", PackFolder.Manifest("base"), FaultyFiles());

        var run = Run(["content", "validate", pack, "--json", "--limit", "2", "--skip", "3"], Catalog());

        using var report = JsonDocument.Parse(run.Output);
        var errors = report.RootElement.GetProperty("errors");
        Assert.Multiple(() =>
        {
            Assert.That(errors.GetProperty("total").GetInt32(), Is.EqualTo(EveryDefFault.Length));
            Assert.That(errors.GetProperty("skipped").GetInt32(), Is.EqualTo(3));
            Assert.That(errors.GetProperty("limit").GetInt32(), Is.EqualTo(2));
            Assert.That(errors.GetProperty("shown").GetArrayLength(), Is.EqualTo(2));
        });
    }

    [Test]
    public void ContentValidate_WithoutJson_WritesOneLinePerDefFault()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack("base", PackFolder.Manifest("base"), (Things, DefsSeededWith("a count with a fraction")));

        var run = Run(["content", "validate", pack], Catalog());

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults), run.Error);
            Assert.That(run.Output, Does.Contain("1 fault"));
            Assert.That(run.Output, Does.Contain("binding"));
            Assert.That(run.Output, Does.Contain(Things));
        });
    }

    /// <summary>One file per fault kind, so one run has to report every one of them.</summary>
    private static (string Path, string Text)[] FaultyFiles() =>
    [
        Named("defs/unclosed.json", DefsSeededWith("a def file nobody closed")),
        Named("defs/unknown.json", DefsSeededWith("a field nobody declared")),
        Named("defs/wrong-type.json", DefsSeededWith("a field of the wrong type")),
        Named("defs/missing.json", DefsSeededWith("a required field left out")),
        Named("defs/number.json", DefsSeededWith("a count with a fraction")),
    ];

    /// <summary>The same files with nothing wrong with them, which the same run must accept.</summary>
    private static (string Path, string Text)[] SoundFiles() =>
    [
        Named("defs/unclosed.json", OneThing),
        Named("defs/unknown.json", OneThing),
        Named("defs/wrong-type.json", OneThing),
        Named("defs/missing.json", OneThing),
        Named("defs/number.json", OneThing),
    ];

    /// <summary>
    /// A file's def under an ID of its own, taken from the file's name. A def ID belongs to the pack and not
    /// to the file, so two files of one pack may not both call their def the same thing.
    /// </summary>
    private static (string Path, string Text) Named(string path, string defs) =>
        (path, defs.Replace("sample:thing-001", $"sample:{path[5..^5]}", StringComparison.Ordinal));

    /// <summary>One def file with exactly the one fault named, and nothing else wrong with it.</summary>
    private static string DefsSeededWith(string seed) => seed switch
    {
        // The file ends with the list of defs still open, so there is no def for anything else to be wrong with.
        "a def file nobody closed" => OneThing[..OneThing.LastIndexOf(']')],
        "a field nobody declared" =>
            Instead("\"count\": 1,", "\"count\": 1, \"nope\": 1,"),
        "a field of the wrong type" => Instead("\"enabled\": true", "\"enabled\": \"yes\""),
        "a field written as null" => Instead("\"label\": \"one\"", "\"label\": null"),
        "a reference that is not a name" => Instead("\"needs\": \"sample:thing-001\"", "\"needs\": \"Not A Name\""),
        "a def id that is not a name" => Instead("\"id\": \"sample:thing-001\"", "\"id\": \"Not A Name\""),
        "a required field left out" => Instead("\"enabled\": true,", string.Empty),

        // Reported at the line of the record that lacks it rather than the line the def opens on: the record
        // is what is a field short, and a def may hold more than one of them.
        "a required field left out of a nested record" =>
            Instead("{ \"weight\": 0.25, \"limit\": 4 }", "{ \"weight\": 0.25 }"),
        "a count with a fraction" => Instead("\"count\": 1", "\"count\": 1.5"),
        "a rate past what a number holds" => Instead("\"rate\": 0.5", "\"rate\": 99999999999"),
        "two faults at once" => Instead("\"count\": 1", "\"count\": 1.5")
            .Replace("\"enabled\": true", "\"enabled\": \"yes\"", StringComparison.Ordinal),

        // The boundary faults: outside the stage-(b) kinds, each still with its pack, file and line.
        "a field written twice" => Instead("\"count\": 1,", "\"count\": 1,\n    \"count\": 2,"),
        "a def id the pack already used" => $"[\n{OneDef},\n{OneDef}\n]",
        "a def type nobody registered" => Instead("\"sample:thing\"", "\"sample:nobody\""),
        "a parent no pack declares" =>
            Instead("\"count\": 1,", "\"parent\": \"sample:nobody\",\n    \"count\": 1,"),
        "a file nested deeper than a file may be" =>
            new string('[', ContentReader.MaxDepth + 2) + new string(']', ContentReader.MaxDepth + 2),
        "a list longer than a list may be" =>
            Instead("[1, 2]", $"[{string.Join(", ", Enumerable.Repeat('1', DefSet.MaxListLength + 1))}]"),
        "text longer than text may be" => Instead("\"one\"", $"\"{new string('x', DefSet.MaxTextBytes + 1)}\""),
        "more digits than a number may have" =>
            Instead("\"rate\": 0.5", $"\"rate\": 0.{new string('5', Core.NumberText.MaxDigits + 1)}"),
        _ => throw new ArgumentOutOfRangeException(nameof(seed), seed, "no def file is seeded with that"),
    };

    private static string Instead(string written, string seeded) =>
        OneThing.Replace(written, seeded, StringComparison.Ordinal);

    /// <summary>
    /// The modules whose def types the run has: the only place a verb's def types come from, as a mod's are.
    /// </summary>
    // A catalog whose one module brings no def type: the engine's own catalog no longer is one, because it
    // brings the world-settings def type (work/m3-world-content/progress.md, T4).
    private static ModuleCatalog NoModuleBringsADefType => new(() => new DiagModule());

    private static ModuleCatalog Catalog() => new(() => new SampleModule(), () => new WorldSettingsModule());

    private static JsonElement Shown(JsonElement listing, int index) => listing.GetProperty("shown")[index];

    private static string[] Ids(JsonElement fault) =>
        [.. fault.GetProperty("ids").EnumerateArray().Select(id => id.GetString()!)];

    private static string[] PacksReported(string output)
    {
        using var report = JsonDocument.Parse(output);
        return [.. report.RootElement.GetProperty("errors").GetProperty("shown")
            .EnumerateArray().Select(fault => fault.GetProperty("pack").GetString()!)];
    }

    private static string[] KindsReported(string output)
    {
        using var report = JsonDocument.Parse(output);
        return [.. report.RootElement.GetProperty("errors").GetProperty("shown")
            .EnumerateArray().Select(fault => fault.GetProperty("kind").GetString()!)];
    }

    /// <summary>
    /// Runs the verb and writes what it wrote into the test's own output, so that the JSON of a run on the
    /// sample base pack or on a seeded pack set can be read without a window - the def types reach the verb
    /// in-process until the mod loader exists, so there is no command line that shows this
    /// (.claude/rules/visibility.md; progress.md, T6).
    /// </summary>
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

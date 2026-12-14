// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using System.Text.Json;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Cli.Tests;

/// <summary>
/// <c>econ content validate</c> on stage (d), where the rules a def carries are parsed, checked and compiled:
/// each fault names the pack, the file, the line, the stage and the def it is about. The verb runs no game, so
/// the values a rule may name are none: a rule that reads its own def's fields loads, and one that names a
/// registered value is told that nothing registered it (goal.md, *Risks*).
/// </summary>
public class ContentValidateRulesTests
{
    // Design section 9: 0 no faults, 1 content faults.
    private const int ContentFaults = 1;

    private const string Things = "defs/things.json";

    private static readonly string[] TheSyntaxFaultThenTheTypeFault = ["rule-syntax", "rule-type"];

    private static readonly string[] TheBasePackThenTheMod = ["zzz.base", "aaa.mod"];

    private const string OneThing = """
        [
          {
            "type": "sample:thing",
            "id": "sample:thing-001",
            "count": 1,
            "rate": 0.5,
            "enabled": true,
            "label": "one",
            "needs": "sample:thing-001",
            "steps": [1, 2],
            "measure": { "weight": 0.25, "limit": 4 },
            "output": "self.rate * 2.0"
          }
        ]
        """;

    [TestCase("a rule nobody can read", "rule-syntax", 12, 28)]
    [TestCase("a rule that mixes types", "rule-type", 12, 26)]
    [TestCase("a rule naming a field the def has not", "rule-type", 12, 16)]
    [TestCase("a rule naming a value nobody registered", "rule-type", 12, 16)]
    public void ContentValidate_ADefSeededWithOneRuleFault_ExitsOneAndReportsItOnceAtItsPlace(
        string seed, string kind, int line, int column)
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack("base", PackFolder.Manifest("base"), (Things, DefsSeededWith(seed)));

        var run = Run(["content", "validate", pack, "--json"], Catalog());

        using var report = JsonDocument.Parse(run.Output);
        var errors = report.RootElement.GetProperty("errors");
        var only = errors.GetProperty("shown")[0];
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults), run.Error);
            Assert.That(errors.GetProperty("total").GetInt32(), Is.EqualTo(1), run.Output);
            Assert.That(only.GetProperty("kind").GetString(), Is.EqualTo(kind));
            Assert.That(only.GetProperty("stage").GetString(), Is.EqualTo("rules"));
            Assert.That(only.GetProperty("pack").GetString(), Is.EqualTo("base"));
            Assert.That(only.GetProperty("path").GetString(), Is.EqualTo(Things));
            Assert.That(only.GetProperty("line").GetInt32(), Is.EqualTo(line));
            Assert.That(only.GetProperty("column").GetInt32(), Is.EqualTo(column));
            Assert.That(Ids(only), Is.EqualTo(TheDefTypeTheDefAndTheField));
            Assert.That(only.GetProperty("message").GetString(), Is.Not.Empty);
        });
    }

    private static readonly string[] TheDefTypeTheDefAndTheField =
        ["sample:thing", "sample:thing-001", "output"];

    [Test]
    public void ContentValidate_BothKindsOfRuleFaultOnePerFile_ReportsThemBothInOneRun()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack(
            "base",
            PackFolder.Manifest("base"),
            ("defs/syntax.json", Named("defs/syntax.json", DefsSeededWith("a rule nobody can read"))),
            ("defs/types.json", Named("defs/types.json", DefsSeededWith("a rule that mixes types"))));

        var run = Run(["content", "validate", pack, "--json"], Catalog());

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults), run.Error);
            Assert.That(KindsReported(run.Output), Is.EqualTo(TheSyntaxFaultThenTheTypeFault));
        });
    }

    // Pack by pack in load order, not by pack ID: a modder reads the faults in the order the engine met
    // them, as the binding stage reports them.
    [Test]
    public void ContentValidate_RuleFaultsInTwoPacks_ReportsThemInLoadOrderAndNotByPackId()
    {
        using var folder = PackFolder.Create();
        var late = folder.Pack(
            "aaa", PackFolder.Manifest("aaa.mod", dependencies: "zzz.base"),
            (Things, Named("defs/mod.json", DefsSeededWith("a rule that mixes types"))));
        var early = folder.Pack(
            "zzz", PackFolder.Manifest("zzz.base"), (Things, DefsSeededWith("a rule nobody can read")));

        var run = Run(["content", "validate", late, early, "--json"], Catalog());

        Assert.That(PacksReported(run.Output), Is.EqualTo(TheBasePackThenTheMod));
    }

    [Test]
    public void ContentValidate_TheSameFilesWithNothingWrongWithTheirRules_ExitsZeroWithNoError()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack(
            "base",
            PackFolder.Manifest("base"),
            ("defs/syntax.json", Named("defs/syntax.json", OneThing)),
            ("defs/types.json", Named("defs/types.json", OneThing)));

        var run = Run(["content", "validate", pack, "--json"], Catalog());

        using var report = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(report.RootElement.GetProperty("errors").GetProperty("total").GetInt32(), Is.Zero);
            Assert.That(report.RootElement.GetProperty("defsChecked").GetBoolean(), Is.True);
        });
    }

    // Stage (d) runs only when binding found nothing: a def that did not bind has no fields for its own rule
    // to read.
    [Test]
    public void ContentValidate_ADefWithABindingFaultAndARuleFaultToo_ReportsOnlyTheBindingFault()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack(
            "base", PackFolder.Manifest("base"), (Things, DefsSeededWith("a faulty rule and a faulty field")));

        var run = Run(["content", "validate", pack, "--json"], Catalog());

        using var report = JsonDocument.Parse(run.Output);
        var errors = report.RootElement.GetProperty("errors");
        Assert.Multiple(() =>
        {
            Assert.That(errors.GetProperty("total").GetInt32(), Is.EqualTo(1), run.Output);
            Assert.That(errors.GetProperty("shown")[0].GetProperty("stage").GetString(), Is.EqualTo("binding"));
        });
    }

    /// <summary>One def file with exactly the one fault named, and nothing else wrong with it.</summary>
    private static string DefsSeededWith(string seed) => seed switch
    {
        "a rule nobody can read" => Instead(@"""self.rate * 2.0""", @"""self.rate * % 2.0"""),
        "a rule that mixes types" => Instead(@"""self.rate * 2.0""", @"""self.rate * 2"""),
        "a rule naming a field the def has not" => Instead(@"""self.rate * 2.0""", @"""self.nope * 2.0"""),
        "a rule naming a value nobody registered" => Instead(@"""self.rate * 2.0""", @"""sample.rate * 2.0"""),
        "a faulty rule and a faulty field" =>
            Instead(@"""self.rate * 2.0""", @"""self.rate * 2""").Replace(
                @"""enabled"": true", @"""enabled"": ""yes""", StringComparison.Ordinal),
        _ => throw new ArgumentOutOfRangeException(nameof(seed), seed, "no def file is seeded with that"),
    };

    private static string Instead(string written, string seeded) =>
        OneThing.Replace(written, seeded, StringComparison.Ordinal);

    /// <summary>
    /// A file's def under an ID of its own, taken from the file's name: a def ID belongs to the pack, so two
    /// files of one pack may not both call their def the same thing.
    /// </summary>
    private static string Named(string path, string defs) =>
        defs.Replace("sample:thing-001", $"sample:{path[5..^5]}", StringComparison.Ordinal);

    /// <summary>
    /// The modules whose def types the run has: the only place a verb's def types come from, as a mod's are.
    /// </summary>
    private static ModuleCatalog Catalog() => new(() => new SampleModule(), () => new WorldSettingsModule());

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
    /// Runs the verb and writes what it wrote into the test's own output, so that the JSON of a run on a
    /// seeded pack can be read without a window: the def types reach the verb in-process until the mod loader
    /// exists, so there is no command line that shows this (.claude/rules/visibility.md).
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

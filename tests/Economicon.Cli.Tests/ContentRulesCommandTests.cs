// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using System.Text.Json;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Cli.Tests;

/// <summary>
/// <c>econ content rules</c>: the compiled rules of a loaded pack set, by def and field, each beside the place
/// in a content file it was compiled from. The list is bounded - what it holds in all, what was passed over
/// and a page of it (.claude/rules/visibility.md) - and this is how an agent reads what a pack's rules
/// compiled to without a game.
/// </summary>
public class ContentRulesCommandTests
{
    // Design section 9: 0 no faults, 1 content faults, 2 usage error.
    private const int ContentFaults = 1;

    private const int UsageError = 2;

    private const string ModId = "rulesmod";

    private const string ModDefs = "defs/ruled-things.json";

    private const string TheBasePacksDef = "sample:thing-001";

    private static readonly string[] TheBasePacksDefThenTheMods = [TheBasePacksDef, $"{ModId}:thing-001"];

    private static readonly string[] OnlyTheMods = [$"{ModId}:thing-001"];

    [Test]
    public void ContentRules_APackSetWhoseDefsCarryRules_PrintsEachByDefAndFieldWithItsPlace()
    {
        using var folder = PackFolder.Create();
        var run = Run(TheSetWith(folder, @"""output"": ""self.rate * 3.0 - 1.0"""), Catalog());

        using var report = JsonDocument.Parse(run.Output);
        var rules = report.RootElement.GetProperty("rules");
        var basePacks = rules.GetProperty("shown")[0];
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(rules.GetProperty("total").GetInt32(), Is.EqualTo(2), run.Output);
            Assert.That(Defs(rules), Is.EqualTo(TheBasePacksDefThenTheMods), "the base pack's rule, then the mod's");
            Assert.That(basePacks.GetProperty("field").GetString(), Is.EqualTo("output"));
            Assert.That(basePacks.GetProperty("kind").GetString(), Is.EqualTo("formula"));
            Assert.That(basePacks.GetProperty("pack").GetString(), Is.EqualTo("sample"));
            Assert.That(basePacks.GetProperty("file").GetString(), Is.EqualTo("defs/things.json"));
            Assert.That(basePacks.GetProperty("line").GetInt32(), Is.EqualTo(17));
            Assert.That(basePacks.GetProperty("column").GetInt32(), Is.EqualTo(16));
        });
    }

    // The compiled form itself, through the engine's own printer: every step beside the place it came from,
    // so what a rule was compiled to is readable and not only that it compiled.
    [Test]
    public void ContentRules_ARuleOfTheSet_PrintsItsCompiledStepsEachWithWhereItCameFrom()
    {
        using var folder = PackFolder.Create();
        var run = Run(TheSetWith(folder, @"""output"": ""self.rate * 3.0 - 1.0"""), Catalog());

        using var report = JsonDocument.Parse(run.Output);
        var compiled = report.RootElement.GetProperty("rules").GetProperty("shown")[1].GetProperty("compiled");
        var steps = compiled.GetProperty("steps");
        Assert.Multiple(() =>
        {
            Assert.That(compiled.GetProperty("type").GetString(), Is.EqualTo("Fixed64"));
            Assert.That(steps.GetArrayLength(), Is.EqualTo(3), "a multiply, a subtract and the result");
            Assert.That(steps[0].GetProperty("operation").GetString(), Is.EqualTo("MultiplyFixed"));
            Assert.That(steps[0].GetProperty("pack").GetString(), Is.EqualTo(ModId));
            Assert.That(steps[0].GetProperty("file").GetString(), Is.EqualTo(ModDefs));
            Assert.That(steps[0].GetProperty("line").GetInt32(), Is.EqualTo(8));
        });
    }

    [Test]
    public void ContentRules_ALimitSmallerThanTheSet_ShowsAPageAndHowManyThereAreInAll()
    {
        using var folder = PackFolder.Create();
        var run = Run(
            [.. TheSetWith(folder, @"""output"": ""self.rate * 3.0 - 1.0"""), "--limit", "1"], Catalog());

        using var report = JsonDocument.Parse(run.Output);
        var rules = report.RootElement.GetProperty("rules");
        Assert.Multiple(() =>
        {
            Assert.That(rules.GetProperty("total").GetInt32(), Is.EqualTo(2));
            Assert.That(rules.GetProperty("limit").GetInt32(), Is.EqualTo(1));
            Assert.That(rules.GetProperty("skipped").GetInt32(), Is.Zero);
            Assert.That(Defs(rules), Has.Length.EqualTo(1));
        });
    }

    [Test]
    public void ContentRules_ASkipPastTheFirstRule_ShowsTheRestOfThem()
    {
        using var folder = PackFolder.Create();
        var run = Run(
            [.. TheSetWith(folder, @"""output"": ""self.rate * 3.0 - 1.0"""), "--skip", "1"], Catalog());

        using var report = JsonDocument.Parse(run.Output);
        var rules = report.RootElement.GetProperty("rules");
        Assert.Multiple(() =>
        {
            Assert.That(rules.GetProperty("total").GetInt32(), Is.EqualTo(2));
            Assert.That(rules.GetProperty("skipped").GetInt32(), Is.EqualTo(1));
            Assert.That(Defs(rules), Is.EqualTo(OnlyTheMods));
        });
    }

    // A rule compiles only where the def types say what fields a def has. Without them nothing is compiled
    // and the run says so rather than reporting a pack set with no rules in it.
    [Test]
    public void ContentRules_WithNoModuleBringingDefTypes_SaysTheDefsWereNotCheckedAndListsNoRule()
    {
        using var folder = PackFolder.Create();
        var run = Run(
            TheSetWith(folder, @"""output"": ""self.rate * 3.0 - 1.0"""), NoModuleBringsADefType);

        using var report = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(report.RootElement.GetProperty("defsChecked").GetBoolean(), Is.False);
            Assert.That(report.RootElement.GetProperty("rules").GetProperty("total").GetInt32(), Is.Zero);
        });
    }

    // Content a stage refused loads no rules at all, so the verb reports the fault instead of a list.
    [Test]
    public void ContentRules_ABrokenRuleInTheMod_ExitsOneAndReportsItWithTheModsPackFileAndLine()
    {
        using var folder = PackFolder.Create();
        var run = Run(TheSetWith(folder, @"""output"": ""self.rate * % 3.0"""), Catalog());

        using var report = JsonDocument.Parse(run.Output);
        var only = report.RootElement.GetProperty("errors").GetProperty("shown")[0];
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults), run.Error);
            Assert.That(report.RootElement.GetProperty("rules").GetProperty("total").GetInt32(), Is.Zero);
            Assert.That(only.GetProperty("kind").GetString(), Is.EqualTo("rule-syntax"));
            Assert.That(only.GetProperty("stage").GetString(), Is.EqualTo("rules"));
            Assert.That(only.GetProperty("pack").GetString(), Is.EqualTo(ModId));
            Assert.That(only.GetProperty("path").GetString(), Is.EqualTo(ModDefs), "a fault names it as every content fault does");
            Assert.That(only.GetProperty("line").GetInt32(), Is.EqualTo(8));
        });
    }

    [Test]
    public void ContentRules_WithoutJson_PrintsATotalAndOneLinePerRule()
    {
        using var folder = PackFolder.Create();
        var run = Run(Asking(folder, @"""output"": ""self.rate * 3.0 - 1.0"""), Catalog());

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(run.Output, Does.Contain("2 rules"));
            Assert.That(run.Output, Does.Contain($"{TheBasePacksDef} output formula at sample defs/things.json:17:16"));
            Assert.That(run.Output, Does.Contain($"{ModId}:thing-001 output formula at {ModId} {ModDefs}:8:14"));
        });
    }

    [Test]
    public void ContentRules_WithNoPackToRead_IsAUsageErrorNamingTheVerb()
    {
        var run = Run(["content", "rules", "--json"], Catalog());

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(UsageError));
            Assert.That(run.Error, Does.Contain("econ content rules"));
        });
    }

    /// <summary>
    /// The fixed pack set: the sample base pack, whose thing carries a formula, and a data-only mod that
    /// depends on it and adds a thing with a formula of its own.
    /// </summary>
    private static string[] TheSetWith(PackFolder folder, string rule) =>
        [.. Asking(folder, rule), "--json"];

    /// <summary>The same command line without <c>--json</c>, which prints the list for a person.</summary>
    private static string[] Asking(PackFolder folder, string rule)
    {
        var mod = folder.Pack(
            "mod", PackFolder.Manifest(ModId, dependencies: "sample"), (ModDefs, $"[{AThingWith(rule)}]"));
        return ["content", "rules", BasePack.Folder, mod];
    }

    // A def of the base pack's own def type, under the mod's own name. The rule goes on line 8, after the
    // fields every thing must write, and its first character in column 14.
    private static string AThingWith(string rule) => $$"""
        {
          "type": "sample:thing",
          "id": "{{ModId}}:thing-001",
          "count": 3,
          "rate": 2.25,
          "enabled": true,
          "label": "a thing a mod adds",
          {{rule}},
          "needs": "sample:thing-001",
          "steps": [1],
          "measure": { "weight": 0.5, "limit": 2 }
        }
        """;

    /// <summary>
    /// The modules whose def types the run has: the only place a verb's def types come from, as a mod's are.
    /// </summary>
    // A catalog whose one module brings no def type: the engine's own catalog no longer is one, because it
    // brings the world-settings def type (work/m3-world-content/progress.md, T4).
    private static ModuleCatalog NoModuleBringsADefType => new(() => new DiagModule());

    private static ModuleCatalog Catalog() => new(() => new SampleModule(), () => new WorldSettingsModule());

    private static string[] Defs(JsonElement rules) =>
        [.. rules.GetProperty("shown").EnumerateArray().Select(rule => rule.GetProperty("def").GetString()!)];

    /// <summary>
    /// Runs the verb and writes what it wrote into the test's own output, so the JSON of a run on this pack
    /// set can be read without a window: the def types reach the verb in-process until the mod loader exists,
    /// so there is no command line that shows this (.claude/rules/visibility.md).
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

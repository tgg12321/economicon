// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Sim;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Cli.Tests;

/// <summary>
/// The values a pack's rules may name come from the modules the run has and from nowhere else: a verb that
/// reads content and a run over a scenario both build their load with the catalogue their modules registered,
/// so a pack whose rule names a registered value loads, and one that names a value nothing registered is a
/// fault of that pack, at its pack, file and line.
/// </summary>
public class ContentRuleValuesTests
{
    private const int Ok = 0;

    private const int ContentFaults = 1;

    private const string ModId = "demandmod";

    private const string ModDefs = "defs/ruled-things.json";

    // Where the rule of the def below lies: after the fields every thing must write.
    private const int TheRulesLine = 8;

    private static readonly DateTimeOffset Now = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);

    private static readonly string[] TheScenariosModulesWithTheValues =
        ["sample:base", "demand:values", "engine:defs"];

    private static readonly string[] TheScenariosModulesWithout = ["sample:base", "engine:defs"];

    private RunsFolder _runs = null!;

    private ScenarioFolder _scenarios = null!;

    /// <summary>The program's modules with the one that registers the value.</summary>
    private static ModuleCatalog TheModulesWithTheValues =>
        new(() => new SampleModule(), () => new DemandModule(), () => new EngineDefsModule());

    /// <summary>The same program without it, which is what every run was before this task.</summary>
    private static ModuleCatalog TheModulesWithout =>
        new(() => new SampleModule(), () => new EngineDefsModule());

    [SetUp]
    public void MakeTheFolders()
    {
        _runs = RunsFolder.Create();
        _scenarios = ScenarioFolder.Create();
    }

    [TearDown]
    public void RemoveTheFolders()
    {
        _runs.Dispose();
        _scenarios.Dispose();
    }

    [Test]
    public void ContentValidate_APackWhoseRuleNamesAValueAModuleRegistered_LoadsWithNoFault()
    {
        using var folder = PackFolder.Create();
        var run = Validating(folder, TheModulesWithTheValues);

        using var report = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(report.RootElement.GetProperty("defsChecked").GetBoolean(), Is.True);
            Assert.That(report.RootElement.GetProperty("errors").GetProperty("total").GetInt32(), Is.Zero);
        });
    }

    [Test]
    public void ContentValidate_APackWhoseRuleNamesAValueNoModuleRegistered_IsRefusedNamingPackFileAndLine()
    {
        using var folder = PackFolder.Create();
        var run = Validating(folder, TheModulesWithout);

        using var report = JsonDocument.Parse(run.Output);
        var only = report.RootElement.GetProperty("errors").GetProperty("shown")[0];
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults), run.Error);
            Assert.That(only.GetProperty("kind").GetString(), Is.EqualTo("rule-type"));
            Assert.That(only.GetProperty("pack").GetString(), Is.EqualTo(ModId));
            Assert.That(only.GetProperty("path").GetString(), Is.EqualTo(ModDefs));
            Assert.That(only.GetProperty("line").GetInt32(), Is.EqualTo(TheRulesLine));
            Assert.That(only.GetProperty("message").GetString(), Does.Contain(DemandModule.Rate));
        });
    }

    [Test]
    public void Run_AScenarioWhoseModulesRegisteredTheValueItsPacksRuleNames_RunsThroughItsTicks()
    {
        using var folder = PackFolder.Create();
        var run = Running(folder, TheScenariosModulesWithTheValues, TheModulesWithTheValues);

        Assert.That((run.ExitCode, run.Error), Is.EqualTo((Ok, string.Empty)));
    }

    // The same pack over a scenario whose modules do not bring the value: the catalogue is the scenario's own
    // modules', so leaving the module out is what makes the pack's rule name a value nothing registered.
    [Test]
    public void Run_AScenarioWhoseModulesRegisteredNoSuchValue_IsRefusedNamingPackFileAndLine()
    {
        using var folder = PackFolder.Create();
        var run = Running(folder, TheScenariosModulesWithout, TheModulesWithTheValues);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults));
            Assert.That(run.Error, Does.Contain(DemandModule.Rate));
            Assert.That(run.Error, Does.Contain(ModId + "/" + ModDefs + ":" + TheRulesLine + ":"));
        });
    }

    // A def of the base pack's own def type whose formula names the value a module registers, under the mod's
    // own name. The rule goes on line 8, after the fields every thing must write.
    private static string AThingNamingTheValue() => $$"""
        {
          "type": "sample:thing",
          "id": "{{ModId}}:thing-001",
          "count": 3,
          "rate": 2.25,
          "enabled": true,
          "label": "a thing whose rule names a registered value",
          "output": "self.rate * {{DemandModule.Rate}}",
          "needs": "sample:thing-001",
          "steps": [1],
          "measure": { "weight": 0.5, "limit": 2 }
        }
        """;

    private static string TheModPack(PackFolder folder) =>
        folder.Pack(
            "mod",
            PackFolder.Manifest(ModId, dependencies: "sample"),
            (ModDefs, "[" + AThingNamingTheValue() + "]"));

    private static (int ExitCode, string Output, string Error) Validating(
        PackFolder folder, ModuleCatalog catalog) =>
        TheVerb(["content", "validate", BasePack.Folder, TheModPack(folder), "--json"], catalog);

    private static string Modules(string[] ids) =>
        string.Join(", ", ids.Select(id => $$"""{ "id": "{{id}}", "version": "1.0.0" }"""));

    // A pack named in the JSON of a scenario file, where the separators of this machine are not the escape
    // JSON reads a backslash as.
    private static string Named(string pack) =>
        FormattableString.Invariant($"\"{pack.Replace('\\', '/')}\"");

    private static (int ExitCode, string Output, string Error) TheVerb(
        string[] arguments, ModuleCatalog catalog)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(arguments, output, error, new FakeClock(Now), catalog);
        TestContext.Out.WriteLine($"econ {string.Join(' ', arguments)} -> {exitCode}");
        TestContext.Out.WriteLine(output.ToString());
        TestContext.Out.WriteLine(error.ToString());
        return (exitCode, output.ToString(), error.ToString());
    }

    private static string TheScenarioOver(string mod, string[] modules) => $$"""
        {
          "formatVersion": 3,
          "name": "test:rule-values",
          "packs": [{{Named(BasePack.Folder)}}, {{Named(mod)}}],
          "modules": [{{Modules(modules)}}],
          "seed": 5,
          "ticks": 2
        }
        """;

    private (int ExitCode, string Output, string Error) Running(
        PackFolder folder, string[] scenarioModules, ModuleCatalog catalog)
    {
        var path = _scenarios.Write(TheScenarioOver(TheModPack(folder), scenarioModules));
        return TheVerb(["run", path, "--runs", _runs.Path, "--threads", "1"], catalog);
    }
}

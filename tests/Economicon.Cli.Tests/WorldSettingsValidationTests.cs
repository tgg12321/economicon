// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>World-setting bounds reported through the shared content check, including mod provenance.</summary>
public class WorldSettingsValidationTests
{
    private const string DefId = "base:world";
    private const string DefPath = "defs/world.json";
    private const string PatchPath = "defs/patch.json";
    private const string Patch = """
        [{ "type": "engine:world-settings", "id": "base:world",
           "patch": { "chunkSize": 0 } }]
        """;

    [TestCase("chunkSize", 0L)]
    [TestCase("storeHashInterval", 0L)]
    [TestCase("commandCapacity", -1L)]
    [TestCase("commandPayloadByteCapacity", -1L)]
    [TestCase("commandPayloadByteLimit", -1L)]
    [TestCase("eventCapacity", -1L)]
    [TestCase("chunkSize", 2147483648L)]
    [TestCase("storeHashInterval", 2147483648L)]
    [TestCase("commandCapacity", 2147483648L)]
    [TestCase("commandPayloadByteCapacity", 2147483648L)]
    [TestCase("commandPayloadByteLimit", 2147483648L)]
    [TestCase("eventCapacity", 2147483648L)]
    [TestCase("chunkSize", -2147483649L)]
    public void Validate_AnOutOfBoundsSetting_ReportsItsSourceAndDef(string field, long value)
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack("base", PackFolder.Manifest("base"), (DefPath, Settings(field, value)));

        var run = Validate([pack]);

        AssertFault(run.ExitCode, run.Output, "base", DefPath, field);
    }

    [Test]
    public void Validate_APatchBreakingASetting_ReportsThePatchSourceAndDef()
    {
        using var folder = PackFolder.Create();
        var basePack = folder.Pack("base", PackFolder.Manifest("base"), (DefPath, Settings()));
        var mod = folder.Pack("mod", PackFolder.Manifest("mod", dependencies: "base"), (PatchPath, Patch));

        var run = Validate([basePack, mod]);

        AssertFault(run.ExitCode, run.Output, "mod", PatchPath, "chunkSize");
    }

    [Test]
    public void ScenarioPacks_AnOutOfBoundsSetting_FailsAsAContentErrorBeforeBuildingAWorld()
    {
        using var folder = PackFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var pack = folder.Pack("base", PackFolder.Manifest("base"), (DefPath, Settings("chunkSize", 0)));
        var path = scenarios.Write($$"""
            {
              "formatVersion": 3, "name": "test:settings", "seed": 5, "ticks": 1,
              "modules": [{ "id": "engine:defs", "version": "1.0.0" }],
              "packs": ["{{pack.Replace('\\', '/')}}"]
            }
            """);
        var scenario = ScenarioFile.ReadFrom(path);
        IModule[] modules = [new EngineDefsModule()];

        var refused = Assert.Throws<ScenarioContentException>(() => ScenarioContent.LoadedFor(scenario, modules, [], out _, out _));

        Assert.Multiple(() =>
        {
            Assert.That(refused!.Faults, Has.Length.EqualTo(1));
            Assert.That(refused.Faults[0].Where.Pack, Is.EqualTo("base"));
            Assert.That(refused.Faults[0].Where.Path, Is.EqualTo(DefPath));
            Assert.That(refused.Faults[0].Where.Line, Is.GreaterThan(0));
            Assert.That(refused.Faults[0].Message, Does.Contain(DefId).And.Contain("chunkSize"));
        });
    }

    [Test]
    public void Validate_TheAllowedMinimums_LoadsSuccessfully()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack("base", PackFolder.Manifest("base"), (DefPath, Settings()));

        var run = Validate([pack]);

        Assert.That(run.ExitCode, Is.Zero, run.Output);
    }

    private static void AssertFault(int exitCode, string output, string pack, string path, string field)
    {
        using var report = JsonDocument.Parse(output);
        var errors = report.RootElement.GetProperty("errors");
        var fault = errors.GetProperty("shown")[0];
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(1), output);
            Assert.That(errors.GetProperty("total").GetInt32(), Is.EqualTo(1));
            Assert.That(fault.GetProperty("kind").GetString(), Is.EqualTo("field-out-of-range"));
            Assert.That(fault.GetProperty("stage").GetString(), Is.EqualTo("checks"));
            Assert.That(fault.GetProperty("pack").GetString(), Is.EqualTo(pack));
            Assert.That(fault.GetProperty("path").GetString(), Is.EqualTo(path));
            Assert.That(fault.GetProperty("line").GetInt32(), Is.GreaterThan(0));
            Assert.That(fault.GetProperty("message").GetString(), Does.Contain(DefId).And.Contain(field));
            Assert.That(fault.GetProperty("ids").ToString(), Does.Contain(DefId));
        });
    }

    private static string Settings(string field = "chunkSize", long value = 1) =>
        $$"""
        [{ "type": "engine:world-settings", "id": "{{DefId}}",
           "chunkSize": 1, "storeHashInterval": 1, "commandCapacity": 0,
           "commandPayloadByteCapacity": 0, "commandPayloadByteLimit": 0, "eventCapacity": 0 }]
        """.Replace($"\"{field}\": {(field is "chunkSize" or "storeHashInterval" ? 1 : 0)}",
            $"\"{field}\": {value.ToString(System.Globalization.CultureInfo.InvariantCulture)}", StringComparison.Ordinal);

    private static (int ExitCode, string Output) Validate(string[] packs)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var catalog = new ModuleCatalog(() => new EngineDefsModule());
        var exitCode = Program.Run(
            ["content", "validate", .. packs, "--json"], output, error, TimeProvider.System, catalog);
        return (exitCode, output.ToString());
    }
}

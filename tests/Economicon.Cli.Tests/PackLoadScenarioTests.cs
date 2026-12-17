// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Sim;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Cli.Tests;

/// <summary>
/// The <c>pack-load</c> scenario the engine ships: the one shipped file whose world is built from a content
/// pack. It names the sample base pack beside the binary, and its claims are about state no world could have
/// unless that pack's defs reached it, so a run of it proves the shipped binary reads the content a scenario
/// names and says which packs it read.
/// </summary>
public class PackLoadScenarioTests
{
    private const int Ok = 0;

    // The modules the file names, in the order it names them: the grid, the engine's own def types for the
    // pack's world settings and tunable default, and the sample pack's module for its own def types.
    private static readonly string[] ThePackLoad = ["engine:autosave-load", "engine:defs", "sample:base"];

    private RunsFolder _runs = null!;

    /// <summary>The shipped file, as it is published beside the binary.</summary>
    private static string Path =>
        System.IO.Path.Combine(AppContext.BaseDirectory, "scenarios", "pack-load.json");

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    [Test]
    public void TheShippedPackLoadScenario_NamesTheSamplePackBesideTheBinary_AndClaimsTheFillItsDefGives()
    {
        var scenario = ScenarioFile.ReadFrom(Path);

        var modules = ModuleCatalog.OfTheEngine.Build(scenario);

        Assert.Multiple(() =>
        {
            Assert.That(scenario.Name.ToString(), Is.EqualTo("engine:pack-load"));
            Assert.That(scenario.Packs, Is.EqualTo(new[] { System.IO.Path.GetFullPath(BasePack.Folder) }));
            Assert.That(ModuleIdsOf(modules), Is.EqualTo(ThePackLoad));

            // Claims about the grid the autosave load registers, whose cells carry the fill step: the one
            // number the sample pack's tunable default changes, so a world built without that pack's defs
            // fails every one of them.
            Assert.That(scenario.Assertions, Is.Not.Empty);
            Assert.That(
                scenario.Assertions.Select(claim => claim.Select?.Id.ToString()),
                Is.All.EqualTo(AutosaveLoadModule.GridId.ToString()));
        });
    }

    // Five ticks and not the two hundred of the autosave load's own file: the fill the pack changes is in
    // the grid before the first tick, so a short run shows it and stays in the fast tier (242 ms measured).
    [Test]
    public void Run_OnTheShippedPackLoadScenario_ExitsZero_AndSaysItsWorldWasBuiltFromTheSamplePack()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["run", Path, "--runs", _runs.Path], output, error, TimeProvider.System, ModuleCatalog.OfTheEngine);

        var report = JsonDocument.Parse(
            File.ReadAllBytes(System.IO.Path.Combine(_runs.Runs()[0], "report.json"))).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error.ToString()), Is.EqualTo((Ok, string.Empty)));
            Assert.That(output.ToString(), Does.Contain("World built from 1 pack: sample 1.0.0"));

            // Every claim judged and held: the pack's tunable default reached the world the shipped file
            // builds, because the fill the module declares gives none of these values.
            var claims = report.GetProperty("assertions").EnumerateArray().ToArray();
            Assert.That(claims, Is.Not.Empty);
            Assert.That(claims.Select(claim => claim.GetProperty("pass").GetBoolean()), Is.All.True);
        });
    }

    private static string[] ModuleIdsOf(IModule[] modules) => [.. modules.Select(module => module.Id.ToString())];
}

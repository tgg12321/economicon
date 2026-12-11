// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The <c>autosave-load</c> scenario the engine ships: the file in <c>scenarios/</c> that describes the
/// whole-system world plus the large slow-changing grid a snapshot copies, run by the binary's own catalog.
/// It is the file later children of the epic run as they run any other scenario, so it has to resolve
/// against the catalog the binary hands in, name both of the world's modules, and leave the run folder and
/// the report of a run whose claims about the grid all held.
/// </summary>
public class AutosaveLoadScenarioTests
{
    private const int Ok = 0;

    // The world's shape as the file asks for it: core-load's entity count, and every tick a checkpoint, so
    // the trail carries the grid's hash in every tick's state.
    private const int Entities = 100_000;
    private const int EveryTick = 1;

    // The modules the file names, in the order it names them: the whole-system world, then the grid beside
    // it (EngineSuite.AutosaveLoad.cs).
    private static readonly string[] TheLoad = ["engine:core-load", "engine:autosave-load"];

    private RunsFolder _runs = null!;

    /// <summary>The shipped file, as it is published beside the binary.</summary>
    private static string Path =>
        System.IO.Path.Combine(AppContext.BaseDirectory, "scenarios", "autosave-load.json");

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    [Test]
    public void TheShippedAutosaveLoadScenario_NamesBothModulesOfTheBinarysOwnCatalog()
    {
        var scenario = ScenarioFile.ReadFrom(Path);

        var modules = ModuleCatalog.OfTheEngine.Build(scenario);

        Assert.Multiple(() =>
        {
            Assert.That(scenario.Name.ToString(), Is.EqualTo("engine:autosave-load"));
            Assert.That(ModuleIdsOf(modules), Is.EqualTo(TheLoad));
        });
    }

    private static string[] ModuleIdsOf(IModule[] modules) => [.. modules.Select(module => module.Id.ToString())];

    [Test]
    public void TheShippedAutosaveLoadScenario_AsksForTheLoadsOwnShape_AndClaimsTheGridsOwnCells()
    {
        var scenario = ScenarioFile.ReadFrom(Path);

        Assert.Multiple(() =>
        {
            Assert.That(scenario.Settings.MaximumEntities, Is.EqualTo(Entities));
            Assert.That(scenario.Settings.CheckpointInterval, Is.EqualTo(EveryTick));
            Assert.That(scenario.Ticks, Is.GreaterThan(new CoreLoadModule().FillTicks));

            // Claims about the grid and nothing else: what no other shipped scenario's world holds, so a run
            // that holds them is a run of this world.
            Assert.That(scenario.Assertions, Is.Not.Empty);
            Assert.That(
                scenario.Assertions.Select(claim => claim.Select?.Store.ToString()),
                Is.All.EqualTo(AutosaveLoadModule.GridId.ToString()));
        });
    }

    // The grid is 32 MB of state beside the whole world on eight threads: a second of work and more, not a
    // fast test's millisecond.
    [Test]
    [Category("Slow")]
    public void Run_OnTheShippedAutosaveLoadScenario_ExitsZero_AndReportsTheGridItClaims()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["run", Path, "--runs", _runs.Path], output, error, TimeProvider.System, ModuleCatalog.OfTheEngine);

        var report = JsonDocument.Parse(
            File.ReadAllBytes(System.IO.Path.Combine(_runs.Runs()[0], "report.json"))).RootElement;
        var scenario = report.GetProperty("scenario");
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error.ToString()), Is.EqualTo((Ok, string.Empty)));
            Assert.That(report.GetProperty("pass").GetBoolean(), Is.True);
            Assert.That(
                scenario.GetProperty("modules").EnumerateArray()
                    .Select(module => module.GetProperty("id").GetString()),
                Is.EqualTo(TheLoad));

            // Every claim the file made is in the report, judged and held: the grid the snapshot work added
            // is in the world the shipped file builds, with the values its fill left.
            var claims = report.GetProperty("assertions").EnumerateArray().ToArray();
            Assert.That(claims, Is.Not.Empty);
            Assert.That(claims.Select(claim => claim.GetProperty("pass").GetBoolean()), Is.All.True);
            Assert.That(
                claims.Select(claim => claim.GetProperty("select").GetString()),
                Is.All.StartWith(AutosaveLoadModule.GridId.ToString()));
            Assert.That(
                report.GetProperty("hashTrail").GetArrayLength(),
                Is.EqualTo(scenario.GetProperty("ticks").GetInt32()));
        });
    }
}

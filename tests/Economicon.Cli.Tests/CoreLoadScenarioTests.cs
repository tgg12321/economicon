// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The <c>core-load</c> scenario the engine ships: the file in <c>scenarios/</c> that describes the epic's
/// whole-system world, run by the binary's own catalog. It is the file the owner runs by hand, the one CI
/// runs on both builds to compare their hash trails, and the one the suite's run-report benchmark measures,
/// so it has to resolve against the catalog the binary hands in and nothing else.
/// </summary>
public class CoreLoadScenarioTests
{
    private const int Ok = 0;

    // The world's shape as the file asks for it, which is the module's own scenario size (CoreLoadModule).
    private const int Entities = 100_000;

    // Every tick a checkpoint, which is the load's own shape: every store hashed every tick.
    private const int EveryTick = 1;

    // The module the file names, which the binary's catalog must have at that version.
    private static readonly string[] TheLoad = ["engine:core-load"];

    private RunsFolder _runs = null!;

    /// <summary>The shipped file, as it is published beside the binary.</summary>
    private static string Path => System.IO.Path.Combine(AppContext.BaseDirectory, "scenarios", "core-load.json");

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    [Test]
    public void TheShippedCoreLoadScenario_NamesTheLoadOfTheBinarysOwnCatalog()
    {
        var scenario = ScenarioFile.ReadFrom(Path);

        var modules = ModuleCatalog.OfTheEngine.Build(scenario);

        Assert.Multiple(() =>
        {
            Assert.That(scenario.Name.ToString(), Is.EqualTo("engine:core-load"));
            Assert.That(ModuleIdsOf(modules), Is.EqualTo(TheLoad));
        });
    }

    private static string[] ModuleIdsOf(IModule[] modules) => [.. modules.Select(module => module.Id.ToString())];

    [Test]
    public void TheShippedCoreLoadScenario_AsksForTheLoadsOwnShape()
    {
        var scenario = ScenarioFile.ReadFrom(Path);

        Assert.Multiple(() =>
        {
            Assert.That(scenario.Settings.MaximumEntities, Is.EqualTo(Entities));
            Assert.That(scenario.Settings.CheckpointInterval, Is.EqualTo(EveryTick));
            Assert.That(scenario.Ticks, Is.GreaterThan(new CoreLoadModule().FillTicks));
        });
    }

    // The whole world at its own size on eight threads: a second of work, not a fast test's millisecond.
    [Test]
    [Category("Slow")]
    public void Run_OnTheShippedCoreLoadScenario_ExitsZero_AndTrailsEveryTicksHash()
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
            Assert.That(
                report.GetProperty("hashTrail").GetArrayLength(),
                Is.EqualTo(report.GetProperty("scenario").GetProperty("ticks").GetInt32()));
        });
    }
}

// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The scenario a sample data pack ships of its own, beside its files: the base pack and that pack over it,
/// otherwise the same file as the engine's own base-pack scenario. It is the pair of commands the owner runs
/// by hand to see a pack of files alone change a world, and the hash trail each run writes is where he sees
/// it (goal.md, *Done when*, "The same trail on every operating system").
/// </summary>
public class PackAndModScenarioTests
{
    private const int Ok = 0;

    // Both files ask for the same world of the same modules at the same seed for the same ticks: the packs
    // they name are the only difference, so a difference in what they run is the mod's.
    private static readonly string[] TheSameModules =
        ["engine:autosave-load", "engine:defs", "sample:base"];

    private RunsFolder _runs = null!;

    /// <summary>
    /// The scenario a sample data pack ships of its own, as it is published beside the binary with its
    /// files. Found there and not named, so that no test file names the pack: the engine, its tests and the
    /// base pack know only that sample packs sit side by side (goal.md, *Done when*). One pack ships one, so
    /// a second would fail here rather than be picked silently.
    /// </summary>
    private static string OfBothPacks => Directory
        .EnumerateFiles(
            Path.Combine(AppContext.BaseDirectory, "samples"), "*.json", SearchOption.AllDirectories)
        .Single(path => string.Equals(
            Path.GetFileName(Path.GetDirectoryName(path)), "scenarios", StringComparison.Ordinal));

    /// <summary>The engine's own, which names the base pack alone.</summary>
    private static string OfTheBasePackAlone =>
        Path.Combine(AppContext.BaseDirectory, "scenarios", "pack-load.json");

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    // The bug this catches: a mod scenario that only runs because a test hands in a module the shipped binary
    // does not have, which would leave the owner's own command failing on a file the tests call proven.
    [Test]
    public void TheShippedScenarioOfBothPacks_NamesTheSameModulesAsTheBasePacksOwn_AndBothAreTheBinarysOwn()
    {
        var ofBothPacks = ScenarioFile.ReadFrom(OfBothPacks);

        var modules = ModuleCatalog.OfTheEngine.Build(ofBothPacks);

        Assert.Multiple(() =>
        {
            Assert.That(ModuleIdsOf(modules), Is.EqualTo(TheSameModules));
            Assert.That(
                ModuleIdsOf(ModuleCatalog.OfTheEngine.Build(ScenarioFile.ReadFrom(OfTheBasePackAlone))),
                Is.EqualTo(TheSameModules));
            Assert.That(ofBothPacks.Packs, Has.Count.EqualTo(2));
        });
    }

    private static string[] ModuleIdsOf(IModule[] modules) => [.. modules.Select(module => module.Id.ToString())];

    // The bug this catches: a run that loads a later pack's files without their changes reaching the state
    // the world hashes, which would leave the two commands below printing the same trail and the owner with
    // no way to see a data mod work.
    [Test]
    public void Run_OnBothShippedScenarios_ExitsZeroOnEach_AndTheirHashTrailsDiffer()
    {
        var ofBothPacks = TheRunOf(OfBothPacks);

        var ofTheBasePackAlone = TheRunOf(OfTheBasePackAlone);

        Assert.Multiple(() =>
        {
            Assert.That(ofBothPacks.ExitCode, Is.EqualTo(Ok), ofBothPacks.Error);
            Assert.That(ofTheBasePackAlone.ExitCode, Is.EqualTo(Ok), ofTheBasePackAlone.Error);
            Assert.That(ofBothPacks.HashTrail, Is.Not.EqualTo(ofTheBasePackAlone.HashTrail));
            Assert.That(
                ofBothPacks.HashTrail,
                Has.Length.EqualTo(ofTheBasePackAlone.HashTrail.Length).And.Not.Empty);
        });
    }

    private Run TheRunOf(string scenario)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        // Which folder this run wrote, and not the last by name: a run is named for the second it started
        // and a few random characters, so two runs of one test do not sort in the order they happened.
        var before = _runs.Runs();

        var exitCode = Program.Run(
            ["run", scenario, "--runs", _runs.Path],
            output,
            error,
            TimeProvider.System,
            ModuleCatalog.OfTheEngine);

        return new Run(exitCode, error.ToString(), TheHashTrailOf(_runs.Runs().Except(before, StringComparer.Ordinal).Single()));
    }

    private static string[] TheHashTrailOf(string folder) =>
    [
        .. JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, "report.json")))
            .RootElement.GetProperty("hashTrail")
            .EnumerateArray()
            .Select(tick => tick.GetProperty("hash").GetString()!),
    ];

    private sealed record Run(int ExitCode, string Error, string[] HashTrail);
}

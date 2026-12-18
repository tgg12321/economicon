// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Cli.Tests;

/// <summary>
/// The sample data mod through <c>econ run</c>: a scenario names the sample base pack and the mod after it,
/// and the world the run builds reads the mod's change out of the one database its modules were handed. The
/// same scenario naming the base pack alone claims the number the pack wrote, so the run itself is what says
/// the mod reached the world and not only the load that read its files.
/// </summary>
public class SampleDataModScenarioTests
{
    private const int Ok = 0;

    /// <summary>How many defs the base pack leaves on its own.</summary>
    private const int DefsOfThePackAlone = 10;

    // How many the two packs leave together: those ten, the two the mod brings in, and the one it takes away.
    private const int DefsOfBothPacks = 11;

    // What the def the mod patches counts, as the base pack wrote it and as the mod's patch leaves it.
    private const int AsThePackWroteIt = 1;
    private const int AsTheModPatchesIt = 9;

    private static readonly DateTimeOffset Now = new(2026, 12, 14, 18, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;

    /// <summary>Where the mod's files are: copied beside these tests, since it carries no code.</summary>
    private static string Folder =>
        Path.Combine(AppContext.BaseDirectory, "samplepacks", "SampleDataMod", "pack");

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    // The bug this catches: a run that loads the packs but hands the world only the first pack's defs, or
    // that applies a later pack's patch to the set and not to what a module reads by slot. Both leave the
    // load green and the world wrong.
    [Test]
    public void Run_WithAScenarioNamingThePackAndTheModAfterIt_ExitsZero_AndItsWorldReadsTheModsPatch()
    {
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(
            ShelfScenario(Both(BasePack.Folder, Folder), DefsOfBothPacks, AsTheModPatchesIt));

        var exitCode = RunScenario(path, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(output, Does.Contain("test:shelf"));
        });
    }

    // The other side of the same claim: the base pack alone leaves the number its own file wrote, so the
    // assertion above is about the mod and not about the def.
    [Test]
    public void Run_WithAScenarioNamingThePackAlone_ExitsZero_AndItsWorldReadsThePacksOwnNumber()
    {
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(
            ShelfScenario(Both(BasePack.Folder), DefsOfThePackAlone, AsThePackWroteIt));

        var exitCode = RunScenario(path, out _, out var error);

        Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
    }

    // The packs of a scenario file, where the separators of this machine are not the escape JSON reads a
    // backslash as.
    private static string Both(params string[] packs) =>
        string.Join(", ", packs.Select(pack => FormattableString.Invariant($"\"{pack.Replace('\\', '/')}\"")));

    private static string ShelfScenario(string packs, int defs, int patchedCount) =>
        $$"""
        {
          "formatVersion": 3,
          "name": "test:shelf",
          "packs": [{{packs}}],
          "modules": [
            { "id": "sample:base", "version": "1.0.0" },
            { "id": "shelf:mod", "version": "1.0.0" },
            { "id": "engine:defs", "version": "1.0.0" }
          ],
          "seed": 5,
          "ticks": 2,
          "assertions": [
            { "select": "shelf:stock/0/0", "expected": {{defs}} },
            { "select": "shelf:stock/0/2", "expected": {{patchedCount}} }
          ]
        }
        """;

    private int RunScenario(string path, out string output, out string error, params string[] more)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var catalog = new ModuleCatalog(
            [() => new SampleModule(), () => new ShelfModule(), () => new EngineDefsModule()]);
        var exitCode = Program.Run(
            ["run", path, "--runs", _runs.Path, "--threads", "1", .. more],
            written,
            problems,
            new FakeClock(Now),
            catalog);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }
}

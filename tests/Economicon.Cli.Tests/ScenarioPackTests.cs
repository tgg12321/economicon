// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Cli.Tests;

/// <summary>
/// The packs a scenario names (docs/formats/scenario-file.md, format 3): <c>econ run</c> loads them through
/// the same public call a mod's pack goes through and builds the world from the database that comes out, so a
/// world of a scenario reads the defs of the packs its file named. A scenario that names none runs as it did
/// before, and a pack that is missing or faulty refuses the run with the faults <c>econ content validate</c>
/// reports and the exit code it gives them.
/// </summary>
public class ScenarioPackTests
{
    private const int Ok = 0;

    // How many defs the sample base pack holds, and what the thing the shelf module reads counts.
    private const int DefsOfTheSamplePack = 8;
    private const int CountOfTheThing = 2;

    private static readonly DateTimeOffset Now = new(2026, 12, 14, 18, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    [Test]
    public void Run_WithAScenarioNamingAPack_ExitsZero_AndItsWorldReadsTheDefsOfThatPack()
    {
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(ShelfScenario(
            format: 3,
            packs: $"\"{RelativeToTheScenario(scenarios, BasePack.Folder)}\"",
            defCount: DefsOfTheSamplePack,
            thingCount: CountOfTheThing));

        var exitCode = RunScenario(path, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(output, Does.Contain("test:shelf"));
        });
    }

    // Acceptance of the format bump: a file of the format before this one reads exactly as it did, and its
    // world holds the database a world with no content holds.
    [Test]
    public void Run_WithAScenarioOfTheFormatBefore_ExitsZero_AndItsWorldHoldsNoDefs()
    {
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(ShelfScenario(format: 2, packs: null, defCount: 0, thingCount: 0));

        var exitCode = RunScenario(path, out _, out var error);

        Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
    }

    // A scenario file names a pack where it lies, so a folder of scenarios and packs is moved or checked out
    // anywhere and still loads (progress.md, the decision of this task).
    private static string RelativeToTheScenario(ScenarioFolder scenarios, string pack) =>
        Path.GetRelativePath(scenarios.Path, pack).Replace('\\', '/');

    /// <summary>
    /// A scenario of the sample pack's module and the shelf module, claiming the two numbers the shelf module
    /// reads out of the database the run built.
    /// </summary>
    private static string ShelfScenario(int format, string? packs, int defCount, int thingCount) =>
        $$"""
        {
          "formatVersion": {{format}},
          "name": "test:shelf",
          {{(packs is null ? "" : $"\"packs\": [{packs}],")}}
          "modules": [
            { "id": "sample:base", "version": "1.0.0" },
            { "id": "shelf:mod", "version": "1.0.0" }
          ],
          "seed": 5,
          "ticks": 2,
          "assertions": [
            { "select": "shelf:stock/0/0", "expected": {{defCount}} },
            { "select": "shelf:stock/0/1", "expected": {{thingCount}} }
          ]
        }
        """;

    private int RunScenario(string path, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var catalog = new ModuleCatalog([() => new SampleModule(), () => new ShelfModule()]);
        var exitCode = Program.Run(
            ["run", path, "--runs", _runs.Path, "--threads", "1"], written, problems, new FakeClock(Now), catalog);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }
}

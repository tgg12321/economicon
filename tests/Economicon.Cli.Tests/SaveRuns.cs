// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Cli.Tests;

/// <summary>
/// What the tests of a save written and loaded through <c>econ run</c> share: a scenario over whatever packs
/// a test hands it, and the verb run over that scenario with a run folder of its own. The packs arrive as
/// paths, so this knows none of its own: a pack reaches it the way a modder's pack reaches a game.
/// </summary>
internal sealed class SaveRuns : IDisposable
{
    internal const int Ok = 0;

    /// <summary>The ticks the shared scenario asks for, which a run of it plays whether it loaded a save or not.</summary>
    internal const int TicksOfTheScenario = 2;

    internal static readonly DateTimeOffset Now = new(2026, 12, 19, 9, 0, 0, TimeSpan.Zero);

    private const int DefaultPageSize = 20;

    private readonly RunsFolder _runs = RunsFolder.Create();

    /// <summary>Where the run folders go, for a test that starts a run itself instead of through the verb.</summary>
    internal string RunsPath => _runs.Path;

    internal static ModuleCatalog Catalog() => new([() => new SampleModule(), () => new EngineDefsModule()]);

    /// <summary>A scenario of two ticks over those packs, written so each pack is named relative to it.</summary>
    internal static string ScenarioOverThePacks(
        ScenarioFolder scenarios, IReadOnlyList<string> packs, int pageSize = DefaultPageSize)
    {
        var named = string.Join(
            ", ",
            packs.Select(pack =>
                FormattableString.Invariant(
                    $"\"{Path.GetRelativePath(scenarios.Path, pack).Replace('\\', '/')}\"")));
        return $$"""
            {
              "formatVersion": 3,
              "name": "test:saves",
              "packs": [{{named}}],
              "modules": [
                { "id": "sample:base", "version": "1.0.0" },
                { "id": "engine:defs", "version": "1.0.0" }
              ],
              "seed": 7,
              "ticks": {{TicksOfTheScenario}},
              "settings": { "pageSize": {{pageSize}} }
            }
            """;
    }

    public void Dispose() => _runs.Dispose();

    /// <summary>A save of a world of those packs, written by the same verb that loads one back.</summary>
    internal void SaveOfTheWorldOf(string save, params string[] packs)
    {
        var exitCode = RunOverThePacks(out _, out var error, packs, "--save", save);
        Assert.That(exitCode, Is.EqualTo(Ok), error);
        Assert.That(File.Exists(save), Is.True, "the run wrote the save it was asked for");
    }

    internal int RunOverThePacks(
        out string output, out string error, IReadOnlyList<string> packs, params string[] more) =>
        RunOverThePacks(out output, out error, packs, DefaultPageSize, more);

    internal int RunOverThePacks(
        out string output, out string error, IReadOnlyList<string> packs, int pageSize, params string[] more)
    {
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(ScenarioOverThePacks(scenarios, packs, pageSize));
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["run", path, "--runs", _runs.Path, "--threads", "1", .. more],
            written, problems, new FakeClock(Now), Catalog());
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }
}

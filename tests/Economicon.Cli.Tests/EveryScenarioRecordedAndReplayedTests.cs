// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// Every scenario file the repo ships, at the size it ships at, recorded on one worker thread and played
/// back on eight, and recorded on eight and played back on one: the checkpoint hashes a run takes are the
/// host's thread count's business in neither direction (work/m2-tooling-acceptance/goal.md, "The milestone
/// scenarios work together"). <see cref="ReplayCommandTests"/> holds the verb itself to this over the
/// four-slot scenario; what only this can show is that it holds for every sample at full size, the
/// 100,000-entity worlds among them.
/// </summary>
/// <remarks>
/// Every case is a recording and a playback of a full-size world, so all of them are slow-tier. The bug they
/// catch is a tick whose split work reads a result the chunk count decides - a reduction combined out of
/// chunk order, a per-worker buffer that leaks into state - which a recording made and played on one thread
/// count never shows.
/// </remarks>
public class EveryScenarioRecordedAndReplayedTests
{
    private const int Ok = 0;

    private const string OneThread = "1";

    private const string EightThreads = "8";

    private const string ReplayFile = "replay.erpl";

    private static readonly DateTimeOffset Now = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    /// <summary>Where the engine ships its scenario files, as they are published beside the binary.</summary>
    private static string TheEnginesScenarioFolder => Path.Combine(AppContext.BaseDirectory, "scenarios");

    /// <summary>
    /// The guard of the case source below: both halves of the set are found where they are shipped, so a
    /// sweep that found no file fails here instead of passing as an empty one.
    /// </summary>
    [Test]
    public void TheScenariosTheRepoShips_AreFoundWhereTheyAreShipped()
    {
        Assert.Multiple(() =>
        {
            Assert.That(TheScenariosTheEngineShips(), Is.Not.Empty);
            Assert.That(ModScenarios.Files(), Is.Not.Empty);
        });
    }

    /// <summary>
    /// A sample recorded on one thread count and played back on the other: the playback compares every
    /// checkpoint the recording took, none differs, and it ends on the hash the run ended on.
    /// </summary>
    [Category("Slow")]
    [TestCaseSource(nameof(EveryScenarioBothWaysBetweenOneAndEightThreads))]
    public void Replay_OfAFullSizeSampleRecordedOnAnotherThreadCount_MatchesEveryCheckpointAndTheFinalHash(
        string scenario, string recordedWith, string playedWith)
    {
        var catalog = CatalogFor(scenario);
        var folder = TheRunOf(scenario, catalog, recordedWith);
        var trail = TheHashTrailIn(folder);

        var exitCode = Replay(folder, scenario, catalog, playedWith, out var output, out var error);

        var summary = JsonDocument.Parse(output).RootElement;

        // The hash the trail ends on, written out so the goal's proof matrix can cite one per sample: the
        // mod's two samples name modules only this test's catalog holds, so no run of the binary reaches them.
        TestContext.Out.WriteLine($"{Path.GetFileName(scenario)} ends on {trail[^1]}");

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(summary.GetProperty("pass").GetBoolean(), Is.True);
            Assert.That(trail, Is.Not.Empty, "the recording took no checkpoint to compare");
            Assert.That(summary.GetProperty("checkpoints").GetInt32(), Is.EqualTo(trail.Length));
            Assert.That(summary.GetProperty("checkpointsCompared").GetInt32(), Is.EqualTo(trail.Length));
            Assert.That(summary.GetProperty("finalHash").GetString(), Is.EqualTo(trail[^1]));
            Assert.That(summary.GetProperty("firstDifferingTick").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    // Every scenario file the repo ships, the engine's then the mod's, each recorded on one thread count and
    // played back on the other. Both folders are walked, so a file either side ships later is swept here on
    // its own.
    private static IEnumerable<TestCaseData> EveryScenarioBothWaysBetweenOneAndEightThreads() =>
        from scenario in TheScenariosTheEngineShips().Concat(ModScenarios.Files())
        from threads in new (string Recorded, string Played)[] { (OneThread, EightThreads), (EightThreads, OneThread) }
        select new TestCaseData(scenario, threads.Recorded, threads.Played)
            .SetArgDisplayNames(
                Path.GetFileNameWithoutExtension(scenario),
                "recorded on " + threads.Recorded,
                "played on " + threads.Played);

    private static string[] TheScenariosTheEngineShips() =>
        [.. Directory.GetFiles(TheEnginesScenarioFolder, "*.json").Order(StringComparer.Ordinal)];

    // Whose modules the file names: the mod's own, for a file the mod ships, and the binary's otherwise.
    private static ModuleCatalog CatalogFor(string scenario) =>
        string.Equals(Path.GetDirectoryName(scenario), ModScenarios.Folder, StringComparison.Ordinal)
            ? ModScenarios.Catalog()
            : ModuleCatalog.OfTheEngine;

    // The hash of every checkpoint of the run, as its report wrote them, in the order the run took them.
    private static string[] TheHashTrailIn(string folder)
    {
        var report = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, "report.json"))).RootElement;
        return
        [
            .. report.GetProperty("hashTrail").EnumerateArray()
                .Select(checkpoint => checkpoint.GetProperty("hash").GetString()!),
        ];
    }

    // A playback is handed the packs the scenario names, as a run over content must be.
    private static int Replay(
        string folder, string scenario, ModuleCatalog catalog, string threads, out string output, out string error)
    {
        using var written = new StringWriter(CultureInfo.InvariantCulture);
        using var problems = new StringWriter(CultureInfo.InvariantCulture);
        var exitCode = Program.Run(
            ["replay", Path.Combine(folder, ReplayFile), .. ThePackArgumentsOf(scenario), "--threads", threads, "--json"],
            written,
            problems,
            new FakeClock(Now),
            catalog);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }

    private static string[] ThePackArgumentsOf(string scenario)
    {
        using var file = JsonDocument.Parse(File.ReadAllText(scenario));
        if (!file.RootElement.TryGetProperty("packs", out var packs))
        {
            return [];
        }

        var folder = Path.GetDirectoryName(scenario)!;
        return
        [
            .. packs.EnumerateArray().SelectMany(pack =>
                new[] { "--pack", Path.GetFullPath(Path.Combine(folder, pack.GetString()!)) }),
        ];
    }

    private string TheRunOf(string scenario, ModuleCatalog catalog, string threads)
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        using var error = new StringWriter(CultureInfo.InvariantCulture);
        var exitCode = Program.Run(
            ["run", scenario, "--runs", _runs.Path, "--threads", threads],
            output,
            error,
            new FakeClock(Now),
            catalog);
        Assert.That(
            (exitCode, error.ToString()),
            Is.EqualTo((Ok, string.Empty)),
            "the recording a playback is held to has to be a run that happened");
        return _runs.Runs()[0];
    }
}

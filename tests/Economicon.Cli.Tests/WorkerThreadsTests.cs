// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// How many threads a run's systems may split their work across: the scenario file says it, the verb's
/// option overrides it, and neither may reach a result. A world whose systems split their work reaches the
/// same hash trail and answers its claims the same way on one thread and on eight, which is what the
/// chunked, order-combined reduction the engine gives a system is for (design section 4.5).
/// </summary>
public class WorkerThreadsTests
{
    private const int Ok = 0;
    private const int UsageError = 2;

    // Enough threads that the scheduler deals a world's chunks out to workers, and the count the
    // determinism rule names beside 1 (.claude/rules/determinism.md).
    private const int ManyThreads = 8;

    private static readonly DateTimeOffset Now = new(2026, 12, 10, 21, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;
    private ScenarioFolder _scenarios = null!;
    private string _lastRun = "";
    private readonly HashSet<string> _runsBefore = new(StringComparer.Ordinal);

    [SetUp]
    public void MakeTheFolders()
    {
        _runs = RunsFolder.Create();
        _scenarios = ScenarioFolder.Create();
        _runsBefore.Clear();
    }

    [TearDown]
    public void RemoveTheFolders()
    {
        _runs.Dispose();
        _scenarios.Dispose();
    }

    // The setting is what the run uses, and the report says the number the run actually ran on, so a reader
    // of a report knows what the times beside it were measured on.
    [Test]
    public void Run_WithTheWorkerThreadsTheScenarioSets_RunsOnThatManyAndSaysSoInTheReport()
    {
        var path = _scenarios.Write(TheSumScenario(workerThreads: 3));

        var exitCode = TheRun(path, out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(WorkerThreadsOfTheReport(), Is.EqualTo(3));
        });
    }

    // The command line is the last word: an agent measuring a scenario on a machine of its own says so
    // without editing the file the scenario is described by.
    [Test]
    public void Run_WithBothTheSettingAndTheOption_RunsOnTheOptionsCount()
    {
        var path = _scenarios.Write(TheSumScenario(workerThreads: 3));

        var exitCode = TheRun(path, out _, out var error, "--threads", "2");

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(WorkerThreadsOfTheReport(), Is.EqualTo(2));
        });
    }

    // A file that says nothing about threads leaves the host's own default standing, which is what the verb
    // ran on before the setting existed.
    [Test]
    public void Run_WithNoWorkerThreadSettingAndNoOption_RunsOnTheHostsDefault()
    {
        var path = _scenarios.Write(TheSumScenario(workerThreads: null));

        var exitCode = TheRun(path, out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(WorkerThreadsOfTheReport(), Is.EqualTo(JobThreads.Default));
        });
    }

    // A scheduler has at least the thread that calls it, so a count under one is no count at all, refused
    // with the rest of the file before anything runs.
    [Test]
    public void Run_WithAWorkerThreadSettingUnderOne_ExitsTwo_NamingTheField()
    {
        var path = _scenarios.Write(TheSumScenario(workerThreads: 0));

        var exitCode = TheRun(path, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, output), Is.EqualTo((UsageError, string.Empty)));
            Assert.That(error, Does.Contain(path).And.Contain("settings.workerThreads").And.Contain("0"));
        });
    }

    /// <summary>
    /// The determinism rule a run of many threads stands on (.claude/rules/determinism.md): a world whose
    /// system splits its work into chunks and combines their partial results in chunk order reaches the same
    /// state on one thread as on eight, so its hash trail and its claims are the same. The scenario claims
    /// the number a single-threaded fold of the same chunks gives, so a run whose threads reached another
    /// answer fails its claim as well as parting the trails.
    /// </summary>
    /// <remarks>
    /// A slow test: a pool of eight threads beside the whole fast suite running in parallel is the
    /// contention the other run tests avoid by asking for one thread (progress.md, T2). It runs in the full
    /// check and on CI, where the invariant is what matters.
    /// </remarks>
    [Test]
    [Category("Slow")]
    public void Run_OfOneScenarioOnOneThreadAndOnEight_GivesTheSameHashTrailAndTheSameClaims()
    {
        var path = _scenarios.Write(TheSumScenario(workerThreads: null));

        var onOne = TheRun(path, out _, out var firstError, "--threads", "1");
        var trailOnOne = TheHashTrail();
        var claimsOnOne = TheClaims();
        var onEight = TheRun(path, out _, out var secondError, "--threads", "8");

        Assert.Multiple(() =>
        {
            Assert.That((onOne, firstError), Is.EqualTo((Ok, string.Empty)));
            Assert.That((onEight, secondError), Is.EqualTo((Ok, string.Empty)));
            Assert.That(TheHashTrail(), Is.EqualTo(trailOnOne).And.Not.Empty);
            Assert.That(TheClaims(), Is.EqualTo(claimsOnOne).And.Not.Empty);
        });
    }

    /// <summary>
    /// A zone opened inside a chunk is recorded under the thread that ran that chunk, and nothing else: the
    /// chunks a thread ran and the chunk zones recorded for that thread are the same count, thread by
    /// thread. A capture that put every zone on the calling thread, or that mixed the threads' rings up,
    /// would differ here however the scheduler happened to deal the chunks out.
    /// </summary>
    /// <remarks>Slow for the same reason as the thread-count test above: it runs a pool of eight.</remarks>
    [Test]
    [Category("Slow")]
    public void Report_OfACapturedTickOfAWorldThatSplitsItsWork_NamesTheThreadThatRanEachZone()
    {
        var chunksPerThread = new long[ManyThreads];
        var path = _scenarios.Write(TheZoneScenario());

        var exitCode = TheRunOf(
            path, new ModuleCatalog(() => new ChunkedZoneModule(chunksPerThread)), out _, out var error,
            "--threads", "8");

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(ChunkZonesPerThreadOfTheFirstHitch(), Is.EqualTo(chunksPerThread).And.Not.All.Zero);
        });
    }

    // The chunked zones of one tick, counted per thread. A hitch holds the zones of its own tick and the
    // scenario has one tick, so these are the chunks counted while it ran. The engine's own zones of that
    // tick are left out: they are not the module's chunks, and they all run on the thread that ticks.
    private long[] ChunkZonesPerThreadOfTheFirstHitch()
    {
        var counted = new long[ManyThreads];
        foreach (var zone in TheReport().GetProperty("hitches").EnumerateArray().First()
            .GetProperty("zones").EnumerateArray())
        {
            if (string.Equals(zone.GetProperty("name").GetString(), ChunkedZoneModule.ZoneName, StringComparison.Ordinal))
            {
                counted[zone.GetProperty("thread").GetInt32()]++;
            }
        }

        return counted;
    }

    private int WorkerThreadsOfTheReport() =>
        TheReport().GetProperty("scenario").GetProperty("settings").GetProperty("workerThreads").GetInt32();

    private (long Tick, string Hash)[] TheHashTrail() =>
        [.. TheReport().GetProperty("hashTrail").EnumerateArray()
            .Select(entry => (entry.GetProperty("tick").GetInt64(), entry.GetProperty("hash").GetString()!))];

    private (string Select, long Tick, bool Pass)[] TheClaims() =>
        [.. TheReport().GetProperty("assertions").EnumerateArray()
            .Select(claim => (
                claim.GetProperty("select").GetString()!,
                claim.GetProperty("tick").GetInt64(),
                claim.GetProperty("pass").GetBoolean()))];

    private JsonElement TheReport() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(_lastRun, "report.json"))).RootElement;

    private int TheRun(string path, out string output, out string error, params string[] options) =>
        TheRunOf(path, new ModuleCatalog(() => new ChunkedSumModule()), out output, out error, options);

    private int TheRunOf(
        string path, ModuleCatalog catalog, out string output, out string error, params string[] options)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["run", path, "--runs", _runs.Path, .. options], written, problems, new FakeClock(Now), catalog);
        output = written.ToString();
        error = problems.ToString();
        _lastRun = _runs.Runs().FirstOrDefault(folder => !_runsBefore.Contains(folder)) ?? _lastRun;
        _runsBefore.Add(_lastRun);
        return exitCode;
    }

    // The sum the chunks of the last tick combine to, as a single-threaded fold of the same chunks gives it,
    // claimed by the scenario: a run whose threads combined them in another order fails the claim.
    private static string TheSumScenario(int? workerThreads) => Scenario(
        ChunkedSumModule.Named,
        ticks: 3,
        $$"""
        "checkpointInterval": 1{{Setting("workerThreads", workerThreads)}}
        """,
        $$"""
        { "select": "{{ChunkedSumModule.Total}}/0/0", "expected": {{ChunkedSumModule.CombinedAfter(tick: 2)}} }
        """);

    // One tick, so the capture's one hitch holds the zones of the tick whose chunks the module counted, and
    // a budget no tick can come in under, so that tick is a hitch.
    private static string TheZoneScenario() => Scenario(
        ChunkedZoneModule.Named, ticks: 1, "\"hitchBudgetMicroseconds\": 1", assertions: "");

    private static string Scenario(string module, int ticks, string settings, string assertions) =>
        FormattableString.Invariant($$"""
        {
          "formatVersion": 2,
          "name": "test:worker-threads",
          "modules": [{ "id": "{{module}}", "version": "1.0.0" }],
          "seed": 7,
          "ticks": {{ticks}},
          "settings": { {{settings}} },
          "assertions": [{{assertions}}]
        }
        """);

    private static string Setting(string name, int? value) => value is null
        ? ""
        : FormattableString.Invariant($", \"{name}\": {value.Value}");
}

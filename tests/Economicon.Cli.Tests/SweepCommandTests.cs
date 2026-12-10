// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The verb <c>econ sweep &lt;scenario&gt; --seeds a..b</c>: one world per seed, all in one process on one
/// worker pool, each leaving a run folder of its own and all of them summed into one report (design section
/// 4.5, "a sweep of 32 worlds is a normal workload"). Every world runs even when another fails, and the
/// exit code says which kind of failure was the worst of them.
/// </summary>
public class SweepCommandTests
{
    private const int Ok = 0;
    private const int ScenarioFailed = 1;
    private const int UsageError = 2;
    private const int EngineError = 3;

    private const int Ticks = 3;

    // The seed whose world the scenario's claim holds for: the claim is on the store the module writes the
    // world's own seed into, so exactly one world of a range passes it.
    private const long TheSeedThatPasses = 2;

    private static readonly DateTimeOffset Now = new(2026, 12, 10, 22, 0, 0, TimeSpan.Zero);

    // What the three worlds of seeds 1 to 3 come to when the claim holds for seed 2 alone.
    private static readonly bool[] OnlyTheSecondHeld = [false, true, false];
    private static readonly int[] OneClaimFailedExceptTheSecond = [1, 0, 1];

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

    // One world per seed of the range, each with a run folder and a report of its own under the sweep's.
    [Test]
    public void Sweep_OfASeedRange_RunsOneWorldPerSeed_AndLeavesEachWorldItsOwnReport()
    {
        var path = _scenarios.Write(TheSeedScenario(claims: TheSeedThatPasses));

        var exitCode = TheSweep(path, "1..3", out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((ScenarioFailed, string.Empty)));
            Assert.That(SeedsOfTheWorlds(), Is.EqualTo(new long[] { 1, 2, 3 }));
            Assert.That(SeedsOfTheWorldReports(), Is.EqualTo(new long[] { 1, 2, 3 }));
            Assert.That(output, Does.Contain("3").And.Contain("1..3"));
        });
    }

    // A sweep whose every world holds is a sweep that passed, and says so with nothing left to read.
    [Test]
    public void Sweep_WhereEveryWorldHolds_ExitsZero()
    {
        var path = _scenarios.Write(TheSeedScenario(claims: null));

        var exitCode = TheSweep(path, "1..4", out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(TheReport().GetProperty("pass").GetBoolean(), Is.True);
            Assert.That(TotalsOfTheSweep(), Is.EqualTo((4, 4, 0, 0)));
        });
    }

    /// <summary>
    /// What the aggregated report holds for each world: its seed, whether it held, the hash its state ended
    /// on, how many of its claims did not hold, and its tick times. No two worlds of this scenario share a
    /// final hash, because each wrote its own seed into its store.
    /// </summary>
    [Test]
    public void Sweep_OfASeedRange_HoldsEachWorldsSeedPassFinalHashFailedCountAndTickTimes()
    {
        var path = _scenarios.Write(TheSeedScenario(claims: TheSeedThatPasses));

        TheSweep(path, "1..3", out _, out _);

        var worlds = TheWorlds();
        Assert.Multiple(() =>
        {
            Assert.That(worlds.Select(world => world.Seed), Is.EqualTo(new long[] { 1, 2, 3 }));
            Assert.That(worlds.Select(world => world.Pass), Is.EqualTo(OnlyTheSecondHeld));
            Assert.That(worlds.Select(world => world.FailedAssertions), Is.EqualTo(OneClaimFailedExceptTheSecond));
            Assert.That(worlds.Select(world => world.FinalHash), Is.Unique);
            Assert.That(worlds.Select(world => world.Ticks), Is.All.EqualTo(Ticks));
        });
    }

    // The whole sweep's own tick numbers: every tick of every world, so a reader has one set of numbers for
    // the sweep beside each world's own.
    [Test]
    public void Sweep_OfASeedRange_CountsEveryTickOfEveryWorldInItsOwnTickTimes()
    {
        var path = _scenarios.Write(TheSeedScenario(claims: null));

        TheSweep(path, "1..4", out _, out _);

        Assert.That(TheReport().GetProperty("tickTimes").GetProperty("ticks").GetInt64(), Is.EqualTo(4 * Ticks));
    }

    // A world that fails stops nothing: the worlds after it run, and the report holds them all. A sweep is
    // how a seed that breaks is found, so stopping at the first would hide the rest.
    [Test]
    public void Sweep_WhereOneWorldFailsAClaim_RunsEveryWorldAfterIt_AndExitsOne()
    {
        var path = _scenarios.Write(TheSeedScenario(claims: TheSeedThatPasses));

        var exitCode = TheSweep(path, "1..5", out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((ScenarioFailed, string.Empty)));
            Assert.That(SeedsOfTheWorlds(), Is.EqualTo(new long[] { 1, 2, 3, 4, 5 }));
            Assert.That(TotalsOfTheSweep(), Is.EqualTo((5, 1, 4, 0)));
        });
    }

    /// <summary>
    /// An engine error in one world is the heavier answer: the sweep exits 3 even though other worlds failed
    /// claims, and the report carries both counts, so a reader knows there was a broken world and how many
    /// merely did not hold.
    /// </summary>
    [Test]
    public void Sweep_WhereOneWorldsSystemThrows_ExitsThree_WithBothCountsInTheReport()
    {
        var path = _scenarios.Write(TheSeedScenario(claims: TheSeedThatPasses));

        var exitCode = TheSweep(path, "1..3", out _, out _, breaksOnSeed: 3);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(EngineError));
            Assert.That(TotalsOfTheSweep(), Is.EqualTo((3, 1, 2, 1)));
            Assert.That(SeedsOfTheWorlds(), Is.EqualTo(new long[] { 1, 2, 3 }));
        });
    }

    // The world that broke says where, as econ run does for one world.
    [Test]
    public void Sweep_WhereOneWorldsSystemThrows_NamesTheTickTheSystemAndTheModuleOfThatWorld()
    {
        var path = _scenarios.Write(TheSeedScenario(claims: null));

        TheSweep(path, "1..2", out var output, out _, breaksOnSeed: 2);

        Assert.Multiple(() =>
        {
            Assert.That(output, Does.Contain(SeedWorldModule.Said).And.Contain(SeedWorldModule.SystemId));
            Assert.That(TheWorlds().Single(world => world.Seed == 2).Errors, Is.EqualTo(1));
        });
    }

    // Every reason a seed range is not one, refused before any world runs.
    [TestCase("1", TestName = "Sweep_WithASeedRangeOfNoRange_ExitsTwo")]
    [TestCase("1..", TestName = "Sweep_WithASeedRangeMissingItsEnd_ExitsTwo")]
    [TestCase("..3", TestName = "Sweep_WithASeedRangeMissingItsStart_ExitsTwo")]
    [TestCase("one..three", TestName = "Sweep_WithASeedRangeOfWords_ExitsTwo")]
    [TestCase("-1..3", TestName = "Sweep_WithASeedRangeBelowZero_ExitsTwo")]
    [TestCase("5..1", TestName = "Sweep_WithAnEmptySeedRange_ExitsTwo")]
    [TestCase("1..2..3", TestName = "Sweep_WithASeedRangeOfThreeParts_ExitsTwo")]
    public void Sweep_WithASeedRangeThatIsNotOne_ExitsTwo_PrintingTheUsage(string seeds)
    {
        var path = _scenarios.Write(TheSeedScenario(claims: null));

        var exitCode = TheSweep(path, seeds, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, output), Is.EqualTo((UsageError, string.Empty)));
            Assert.That(error, Does.Contain(seeds).And.Contain("--seeds"));
            Assert.That(_runs.Runs(), Is.Empty);
        });
    }

    [TestCase(TestName = "Sweep_WithNoScenarioAndNoSeeds_ExitsTwo_PrintingTheUsage")]
    [TestCase("one.json", TestName = "Sweep_WithNoSeedRange_ExitsTwo_PrintingTheUsage")]
    [TestCase("one.json", "--seeds", TestName = "Sweep_WithASeedOptionAndNothingAfterIt_ExitsTwo")]
    [TestCase("--seeds", "1..2", TestName = "Sweep_WithNoScenario_ExitsTwo_PrintingTheUsage")]
    [TestCase("one.json", "--seeds", "1..2", "--jsno", TestName = "Sweep_WithAnOptionItDoesNotKnow_ExitsTwo")]
    public void Sweep_WithACommandLineItDoesNotKnow_ExitsTwo_PrintingTheUsage(params string[] options)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(["sweep", .. options], output, error, new FakeClock(Now), TheCatalog());

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(output.ToString(), Is.Empty);
            Assert.That(error.ToString(), Does.StartWith("Usage: econ sweep"));
        });
    }

    // A scenario file that is not one is refused as econ run refuses it, before any world is built.
    [Test]
    public void Sweep_WithAFileThatIsNotAScenario_ExitsTwo_NamingTheFile()
    {
        var path = _scenarios.Write("{}");

        var exitCode = TheSweep(path, "1..3", out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, output), Is.EqualTo((UsageError, string.Empty)));
            Assert.That(error, Does.Contain(path));
            Assert.That(_runs.Runs(), Is.Empty);
        });
    }

    // A module the catalog lacks is refused once, for the whole sweep: no world of it could run.
    [Test]
    public void Sweep_WithAModuleTheCatalogDoesNotHave_ExitsTwo_NamingThatModule()
    {
        var path = _scenarios.Write(TheSeedScenario(claims: null).Replace(
            SeedWorldModule.Named, "nope:mod", StringComparison.Ordinal));

        var exitCode = TheSweep(path, "1..3", out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain("nope:mod"));
            Assert.That(_runs.Runs(), Is.Empty);
        });
    }

    private (int Worlds, int Passed, int Failed, int Errored) TotalsOfTheSweep()
    {
        var totals = TheReport().GetProperty("totals");
        return (
            totals.GetProperty("worlds").GetInt32(),
            totals.GetProperty("passed").GetInt32(),
            totals.GetProperty("failed").GetInt32(),
            totals.GetProperty("errored").GetInt32());
    }

    private long[] SeedsOfTheWorlds() => [.. TheWorlds().Select(world => world.Seed)];

    private (long Seed, bool Pass, string FinalHash, int FailedAssertions, int Errors, long Ticks)[] TheWorlds() =>
        [.. TheReport().GetProperty("worlds").EnumerateArray()
            .Select(world => (
                world.GetProperty("seed").GetInt64(),
                world.GetProperty("pass").GetBoolean(),
                world.GetProperty("finalHash").GetString()!,
                world.GetProperty("failedAssertions").GetInt32(),
                world.GetProperty("errors").GetInt32(),
                world.GetProperty("tickTimes").GetProperty("ticks").GetInt64()))];

    // The seed each world's own report.json says it ran, read from the folders the sweep left, in the order
    // the folders sort: a world's folder and a world's report have to agree about which seed it was.
    private long[] SeedsOfTheWorldReports() =>
        [.. Directory.GetDirectories(_lastRun).Order(StringComparer.Ordinal)
            .Select(folder => JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "report.json")))
                .RootElement.GetProperty("scenario").GetProperty("seed").GetInt64())
            .Order()];

    private JsonElement TheReport() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(_lastRun, "report.json"))).RootElement;

    private int TheSweep(
        string path, string seeds, out string output, out string error, long? breaksOnSeed = null)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["sweep", path, "--seeds", seeds, "--runs", _runs.Path, "--threads", "1"],
            written, problems, new FakeClock(Now), TheCatalog(breaksOnSeed));
        output = written.ToString();
        error = problems.ToString();
        _lastRun = _runs.Runs().FirstOrDefault(folder => !_runsBefore.Contains(folder)) ?? _lastRun;
        _runsBefore.Add(_lastRun);
        return exitCode;
    }

    private static ModuleCatalog TheCatalog(long? breaksOnSeed = null) =>
        new(() => new SeedWorldModule(breaksOnSeed));

    // A claim on the store the module writes the world's seed into, which holds for that one seed alone, or
    // no claim at all where every world of the sweep is to hold.
    private static string TheSeedScenario(long? claims) => FormattableString.Invariant($$"""
        {
          "formatVersion": 1,
          "name": "test:seed-sweep",
          "modules": [{ "id": "{{SeedWorldModule.Named}}", "version": "1.0.0" }],
          "seed": 99,
          "ticks": {{Ticks}},
          "settings": { "checkpointInterval": 1, "pageSize": 20 },
          "assertions": [{{TheClaim(claims)}}]
        }
        """);

    private static string TheClaim(long? seed) => seed is null
        ? ""
        : FormattableString.Invariant($"{{ \"select\": \"{SeedWorldModule.Seed}/0/0\", \"expected\": {seed.Value} }}");
}

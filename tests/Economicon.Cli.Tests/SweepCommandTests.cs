// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Core;
using Economicon.Core.Jobs;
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

    // Three worlds, of which the second broke one of its rules and the other two broke none.
    private static readonly int[] OneRuleBrokenInTheSecondWorld = [0, 1, 0];

    private static readonly DateTimeOffset Now = new(2026, 12, 10, 22, 0, 0, TimeSpan.Zero);

    // What the three worlds of seeds 1 to 3 come to when the claim holds for seed 2 alone.
    private static readonly bool[] OnlyTheSecondHeld = [false, true, false];
    private static readonly int[] OneClaimFailedExceptTheSecond = [1, 0, 1];

    private static readonly string[] AsJson = ["--json"];

    // Seeds 1 to 5 with the claim holding for seed 2 alone: every world but the second failed it, so every
    // world but the second left a bundle.
    private static readonly bool[] TheFirstWorldHeldNot = [true, false, true, true, true];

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

    /// <summary>
    /// A world that broke a rule is a failed check and not a broken world: the sweep exits 1, the world is
    /// counted among the failed and not among the errored, and its row says which rules it broke
    /// (goal.md, Sweeps).
    /// </summary>
    [Test]
    public void Sweep_WhereOneWorldBreaksARule_ExitsOne_CountingItAmongTheFailedAndNotTheErrored()
    {
        var path = _scenarios.Write(TheSeedScenario(claims: null));

        var exitCode = TheSweep(path, "1..3", out var output, out var error, breaksTheRuleOnSeed: 2);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((ScenarioFailed, string.Empty)));
            Assert.That(TotalsOfTheSweep(), Is.EqualTo((3, 2, 1, 0)));
            Assert.That(BrokenRulesOfTheWorlds(), Is.EqualTo(OneRuleBrokenInTheSecondWorld));
            Assert.That(output, Does.Contain(SeedWorldModule.RuleId).And.Contain(SeedWorldModule.RuleBroken));
        });
    }

    // An engine error in any world is still the heavier answer: a sweep holding both a broken rule and a
    // broken world exits 3, as design section 9 orders them.
    [Test]
    public void Sweep_WhereOneWorldBreaksARuleAndAnotherThrows_ExitsThree()
    {
        var path = _scenarios.Write(TheSeedScenario(claims: null));

        var exitCode = TheSweep(path, "1..3", out _, out _, breaksOnSeed: 3, breaksTheRuleOnSeed: 2);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(EngineError));
            Assert.That(TotalsOfTheSweep(), Is.EqualTo((3, 1, 2, 1)));
        });
    }

    // Every world of a sweep is held to the same rules, so each row says how often its world checked them
    // and how many checks ran, and its own report lists them.
    [Test]
    public void Sweep_OfASeedRange_SaysHowManyChecksEachWorldRan()
    {
        var path = _scenarios.Write(TheSeedScenario(claims: null));

        TheSweep(path, "1..2", out _, out _);

        Assert.That(ChecksOfTheWorlds(), Is.EqualTo(new long[] { Ticks, Ticks }));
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

    /// <summary>
    /// A world of a sweep is the world <c>econ run</c> gives that seed alone: the pool the worlds share and
    /// the worlds that ran before it reach nothing of its state. The scenario's own state depends both on
    /// the seed and on a parallel reduction, so a sweep that leaked either would part the trails.
    /// </summary>
    /// <remarks>
    /// The eight-thread case is a slow test: a pool of eight threads beside the whole fast suite running in
    /// parallel is the contention the other run tests avoid by asking for one thread
    /// (progress.md, T2). It runs in the full check and on CI, where the invariant is what matters.
    /// </remarks>
    [TestCase("1", TestName = "Sweep_OnOneThread_GivesEachWorldTheTrailRunGivesThatSeedAlone")]
    [TestCase("8", TestName = "Sweep_OnEightThreads_GivesEachWorldTheTrailRunGivesThatSeedAlone", Category = "Slow")]
    public void Sweep_OfASeedRange_GivesEachWorldTheTrailRunGivesThatSeedAlone(string threads)
    {
        var path = _scenarios.Write(TheSeedAndSumScenario(seed: 3));

        TheSweepOn(path, "1..3", threads, out _);
        var sweptSeedThree = TheTrailOf(Path.Combine(_lastRun, "seed-3"));
        TheRunOn(path, threads);

        Assert.That(sweptSeedThree, Is.EqualTo(TheTrailOf(_lastRun)).And.Not.Empty);
    }

    /// <summary>
    /// A swept world's final hash is the hash <c>econ run</c> leaves that seed alone, where the run's last
    /// tick is no checkpoint: both come from the trail's last-tick entry, so a sweep of such a scenario
    /// reports the state the world really ended on and not the last checkpoint before it.
    /// </summary>
    [Test]
    public void Sweep_OfAScenarioWhoseLastTickIsNoCheckpoint_GivesEachWorldTheFinalHashRunGivesThatSeedAlone()
    {
        var path = _scenarios.Write(TheSeedAndSumScenario(seed: 3, ticks: 5, checkpointInterval: 3));

        TheSweepOn(path, "1..3", "1", out _);
        var sweptSeedThree = TheWorlds().Single(world => world.Seed == 3).FinalHash;
        TheRunOn(path, "1");
        var trailAlone = TheTrailOf(_lastRun);

        Assert.Multiple(() =>
        {
            Assert.That(
                trailAlone.Select(entry => entry.Tick),
                Is.EqualTo(new long[] { 0, 3, 4 }),
                "the interval reaches ticks 0 and 3 of five, so tick 4 is in the trail as the last tick alone");
            Assert.That(sweptSeedThree, Is.EqualTo(trailAlone[^1].Hash).And.Not.Empty);
        });
    }

    // Bounded output (.claude/rules/visibility.md): a page of the worlds, the total beside it, and what to
    // type for the next page. A sweep of a thousand worlds must not fill a shell.
    [Test]
    public void Sweep_WithJson_ListsADefaultPageOfWorldsWithTheTotalAndAWayToAskForTheNext()
    {
        var path = _scenarios.Write(TheSeedScenario(claims: null, pageSize: 2));

        var exitCode = TheSweep(path, "1..5", out var output, out _, answersInJson: true);

        var listed = TheAnswer(output).GetProperty("worlds");
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok));
            Assert.That(listed.GetProperty("total").GetInt32(), Is.EqualTo(5));
            Assert.That(listed.GetProperty("limit").GetInt32(), Is.EqualTo(2));
            Assert.That(listed.GetProperty("skipped").GetInt32(), Is.Zero);
            Assert.That(SeedsListedIn(listed), Is.EqualTo(new long[] { 1, 2 }));
        });
    }

    // A sweep is read to find the seed that breaks, and the bundle is what is opened next: every world
    // that failed leaves one of its own in its own folder, and the page of worlds says which of them did,
    // under the same limit, total and skip as the rest of the listing.
    [Test]
    public void Sweep_WhoseWorldsFailedTheirClaims_BundlesEachOfThem_AndSaysSoInThePage()
    {
        var path = _scenarios.Write(TheSeedScenario(claims: TheSeedThatPasses, pageSize: 2));

        var exitCode = TheSweep(path, "1..5", out var output, out _, answersInJson: true);

        var listed = TheAnswer(output).GetProperty("worlds");
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed), "four of the five worlds failed their claim");
            Assert.That(
                TheAnswer(output).GetProperty("totals").GetProperty("bundled").GetInt32(),
                Is.EqualTo(4),
                "a bundle for each of them");
            Assert.That(
                BundlesListedIn(listed),
                Is.EqualTo(new[] { "failure.ebun", null }),
                "the first world failed and the second held, so only the first has one");
            Assert.That(listed.GetProperty("total").GetInt32(), Is.EqualTo(5), "the worlds in all");
            Assert.That(listed.GetProperty("limit").GetInt32(), Is.EqualTo(2), "the page the listing holds to");
            Assert.That(TheBundleFilesOfTheWorlds(), Is.EqualTo(TheFirstWorldHeldNot), "the files on disk");
            Assert.That(BundlesOfTheWorldRows(), Is.EqualTo(TheFirstWorldHeldNot), "and the report's own rows");
        });
    }

    // The next page: the worlds after the ones already seen, with the same total beside them.
    [Test]
    public void Sweep_WithJsonAndASkip_ListsTheWorldsAfterTheOnesAlreadySeen()
    {
        var path = _scenarios.Write(TheSeedScenario(claims: null, pageSize: 2));

        TheSweep(path, "1..5", out var output, out _, answersInJson: true, skip: 2);

        var listed = TheAnswer(output).GetProperty("worlds");
        Assert.Multiple(() =>
        {
            Assert.That(listed.GetProperty("skipped").GetInt32(), Is.EqualTo(2));
            Assert.That(listed.GetProperty("total").GetInt32(), Is.EqualTo(5));
            Assert.That(SeedsListedIn(listed), Is.EqualTo(new long[] { 3, 4 }));
        });
    }

    // Without --json the same facts, bounded the same way, with the words that say how to see the rest.
    [Test]
    public void Sweep_WithoutJson_PrintsAPageOfWorldsAndHowToAskForTheRest()
    {
        var path = _scenarios.Write(TheSeedScenario(claims: null, pageSize: 2));

        TheSweep(path, "1..5", out var output, out _);

        Assert.Multiple(() =>
        {
            Assert.That(output, Does.Contain("Seed 1").And.Contain("Seed 2").And.Not.Contain("Seed 3"));
            Assert.That(output, Does.Contain("2 of 5 worlds").And.Contain("--skip 2"));
        });
    }

    // What a benchmark over the sweep reads off it (EngineSuite.SweepLoad.cs): a swept world's whole hash
    // trail as one number, which has to be the number the same seed run alone leaves, and the bytes the
    // sweep's worlds' ticks allocated, which has to be none once the process has compiled this path - a
    // tick of a simulation allocates nothing, and a sweep's ticks are a run's ticks (goal.md, *Sweeps*).
    [Test]
    public void SweptWorld_OfASeed_LeavesTheTrailFoldOfThatSeedRunAlone_AndItsTicksAllocateNothing()
    {
        const ulong Seed = 2;
        var scenario = ScenarioFile.ReadFrom(_scenarios.Write(TheSeedScenario(claims: null)));
        var catalog = TheCatalog();
        using var jobs = new JobScheduler(threadCount: 1);
        var options = new RunOptions();
        options.Take(["--runs", _runs.Path]);

        // One sweep first, whose numbers are thrown away: the first world of a process compiles every method
        // of this path, and compilation allocates on the thread that runs it, as every allocation test of
        // the repository warms up before it counts (.claude/rules/performance.md).
        using (var warmUp = SweepRun.OpenedOn(jobs, scenario, new SeedRange(Seed, Seed), options, TimeProvider.System, catalog))
        {
            warmUp.RunTheWorld(Seed);
        }

        using var sweep = SweepRun.OpenedOn(
            jobs, scenario, new SeedRange(Seed, Seed), options, TimeProvider.System, catalog);
        sweep.RunTheWorld(Seed);

        var alone = scenario with { Seed = new WorldSeed(Seed) };
        using var run = ScenarioRun.Start(
            alone, catalog, RunFolder.New(_runs.Path, TimeProvider.System), TimeProvider.System,
            jobs, writesTrace: false, capturesHitches: true);
        for (var tick = 0; tick < alone.Ticks && run.AdvanceTick(); tick++)
        {
            // The same ticks the swept world ran.
        }

        run.Finish();
        Assert.Multiple(() =>
        {
            Assert.That(sweep.TrailFoldOfTheLastWorld, Is.EqualTo(run.TrailFold));
            Assert.That(sweep.BytesAllocatedInTicks, Is.Zero);
        });
    }

    private static string?[] BundlesListedIn(JsonElement worlds) =>
        [.. worlds.GetProperty("listed").EnumerateArray()
            .Select(world => world.GetProperty("bundle").GetString())];

    private static long[] SeedsListedIn(JsonElement worlds) =>
        [.. worlds.GetProperty("listed").EnumerateArray().Select(world => world.GetProperty("seed").GetInt64())];

    private static JsonElement TheAnswer(string output) => JsonDocument.Parse(output).RootElement;

    private static (long Tick, string Hash)[] TheTrailOf(string folder) =>
        [.. JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "report.json"))).RootElement
            .GetProperty("hashTrail").EnumerateArray()
            .Select(entry => (entry.GetProperty("tick").GetInt64(), entry.GetProperty("hash").GetString()!))];

    private int TheSweepOn(string path, string seeds, string threads, out string output)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["sweep", path, "--seeds", seeds, "--runs", _runs.Path, "--threads", threads],
            written, problems, new FakeClock(Now), TheSeedAndSumCatalog);
        output = written.ToString() + problems.ToString();
        RememberTheNewRun();
        return exitCode;
    }

    private int TheRunOn(string path, string threads)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["run", path, "--runs", _runs.Path, "--threads", threads],
            written, problems, new FakeClock(Now), TheSeedAndSumCatalog);
        RememberTheNewRun();
        return exitCode;
    }

    private static ModuleCatalog TheSeedAndSumCatalog { get; } =
        new(() => new SeedWorldModule(), () => new ChunkedSumModule());

    // A scenario whose state depends both on the world's seed and on a parallel reduction, so neither the
    // thread count nor the worlds that ran before it may reach what a world comes to.
    private static string TheSeedAndSumScenario(long seed, int ticks = Ticks, int checkpointInterval = 1) =>
        FormattableString.Invariant($$"""
        {
          "formatVersion": 2,
          "name": "test:seed-and-sum",
          "modules": [
            { "id": "{{SeedWorldModule.Named}}", "version": "1.0.0" },
            { "id": "{{ChunkedSumModule.Named}}", "version": "1.0.0" }
          ],
          "seed": {{seed}},
          "ticks": {{ticks}},
          "settings": { "checkpointInterval": {{checkpointInterval}} },
          "assertions": []
        }
        """);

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

    // Whether each world's row names a bundle, in the order the rows were written.
    private bool[] BundlesOfTheWorldRows() =>
        [.. TheReport().GetProperty("worlds").EnumerateArray()
            .Select(world => world.GetProperty("bundle").GetString() is not null)];

    // Whether each world's own folder holds a bundle, in seed order.
    private bool[] TheBundleFilesOfTheWorlds() =>
        [.. Directory.GetDirectories(_lastRun).Order(StringComparer.Ordinal)
            .Select(folder => File.Exists(Path.Combine(folder, "failure.ebun")))];

    private int[] BrokenRulesOfTheWorlds() =>
        [.. TheReport().GetProperty("worlds").EnumerateArray()
            .Select(world => world.GetProperty("brokenRules").GetInt32())];

    private long[] ChecksOfTheWorlds() =>
        [.. TheReport().GetProperty("worlds").EnumerateArray()
            .Select(world => world.GetProperty("checks").GetInt64())];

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
        string path, string seeds, out string output, out string error, long? breaksOnSeed = null,
        bool answersInJson = false, int? skip = null, long? breaksTheRuleOnSeed = null)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            [
                "sweep", path, "--seeds", seeds, "--runs", _runs.Path, "--threads", "1",
                .. answersInJson ? AsJson : [],
                .. skip is { } over ? new[] { "--skip", over.ToString(CultureInfo.InvariantCulture) } : [],
            ],
            written, problems, new FakeClock(Now), TheCatalog(breaksOnSeed, breaksTheRuleOnSeed));
        output = written.ToString();
        error = problems.ToString();
        RememberTheNewRun();
        return exitCode;
    }

    // The run folder this call made, which is the one the test reads its report from.
    private void RememberTheNewRun()
    {
        _lastRun = _runs.Runs().FirstOrDefault(folder => !_runsBefore.Contains(folder)) ?? _lastRun;
        _runsBefore.Add(_lastRun);
    }

    private static ModuleCatalog TheCatalog(long? breaksOnSeed = null, long? breaksTheRuleOnSeed = null) =>
        new(() => new SeedWorldModule(breaksOnSeed, breaksTheRuleOnSeed));

    // A claim on the store the module writes the world's seed into, which holds for that one seed alone, or
    // no claim at all where every world of the sweep is to hold.
    private static string TheSeedScenario(long? claims, int pageSize = 20) => FormattableString.Invariant($$"""
        {
          "formatVersion": 2,
          "name": "test:seed-sweep",
          "modules": [{ "id": "{{SeedWorldModule.Named}}", "version": "1.0.0" }],
          "seed": 99,
          "ticks": {{Ticks}},
          "settings": { "checkpointInterval": 1, "pageSize": {{pageSize}} },
          "assertions": [{{TheClaim(claims)}}]
        }
        """);

    private static string TheClaim(long? seed) => seed is null
        ? ""
        : FormattableString.Invariant($"{{ \"select\": \"{SeedWorldModule.Seed}/0/0\", \"expected\": {seed.Value} }}");
}

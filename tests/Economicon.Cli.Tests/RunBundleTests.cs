// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Persistence;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The failure bundle <c>econ run</c> leaves beside its report when a tick did not hold (design section 9):
/// that a failing run writes one for its first failure while the report goes on listing the rest, that a run
/// which held writes none, and what the report says about the bundle it wrote. The mod's own module stands
/// in for a game's: its rule is registered through the public API alone.
/// </summary>
public class RunBundleTests
{
    private const int Ticks = 6;

    // The workshop builds one widget more than the tick's number, so a workshop with room for three breaks
    // its rule on the first tick that builds four.
    private const int Capacity = 3;
    private const int TheTickTheRuleBreaks = 3;

    // A workshop with no room at all breaks its rule on the first widget, so its run fails on tick 0.
    private const int NoRoom = 0;

    // Hashed every tick, so the run records a checkpoint of every tick the world it bundles played.
    private const string EveryTick = "\"checkpointInterval\": 1";

    // The run failed in a tick, which is what it leaves the shell whether or not its bundle came out whole.
    private const int ScenarioFailed = 1;

    private const string TheMod = "testmod:mod";
    private const string TheRule = "testmod:within-capacity";
    private const string TheScenario = "test:bundles";

    // The drifting module as a scenario names it, beside the two the workshop scenario already has.
    private const string TheDriftingModule =
        ",\n    { \"id\": \"" + DriftingModule.Named + "\", \"version\": \"1.0.0\" }";

    // A hash no world of this scenario reaches, so the claim about it is a failure of the tick it names.
    private const string NoWorldsHash = "0000000000000000";
    private const int TheTickTheClaimFails = 1;

    // No scenario here splits its work, so each run is given the one thread that calls it.
    private const string OneThread = "1";

    private static readonly DateTimeOffset Now = new(2026, 12, 14, 6, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;
    private ScenarioFolder _scenarios = null!;

    [SetUp]
    public void MakeTheFolders()
    {
        _runs = RunsFolder.Create();
        _scenarios = ScenarioFolder.Create();
    }

    [TearDown]
    public void RemoveTheFolders()
    {
        _runs.Dispose();
        _scenarios.Dispose();
    }

    /// <summary>
    /// A run whose rule broke leaves a bundle of that failure: the rule, the part of the world it came out
    /// of, that part's module, the tick and what was said, beside the run it belongs to.
    /// </summary>
    [Test]
    public void Run_OfAScenarioWhoseRuleBreaks_BundlesTheBrokenRuleWithTheRunItBelongsTo()
    {
        var path = _scenarios.Write(TheWorkshopScenario());

        RunTheVerb(path, TheCatalog(capacity: Capacity), out _, out _);

        var bundle = TheBundle();
        Assert.Multiple(() =>
        {
            Assert.That(bundle.Failure.Kind, Is.EqualTo(BundledFailure.BrokenRule));
            Assert.That(bundle.Failure.Tick, Is.EqualTo(TheTickTheRuleBreaks));
            Assert.That(bundle.Failure.Rule, Is.EqualTo(TheRule));
            Assert.That(bundle.Failure.Source, Is.EqualTo(TheRule));
            Assert.That(bundle.Failure.Module, Is.EqualTo(TheMod));
            Assert.That(bundle.Failure.Message, Does.Contain("room for"));
            Assert.That(bundle.RunId, Is.EqualTo(TheRunId()));
            Assert.That(bundle.Scenario, Is.EqualTo(TheScenario));
        });
    }

    /// <summary>
    /// The first failure is the one at the lowest tick, whichever kind of failure it is: a claim that did
    /// not hold at tick 1 is bundled over a rule that broke at tick 3, and the report goes on listing both.
    /// </summary>
    [Test]
    public void Run_OfAScenarioFailingAClaimBeforeItsRuleBroke_BundlesTheClaim_AndReportsBothFailures()
    {
        var path = _scenarios.Write(TheWorkshopScenario(claims: TheHashClaim(TheTickTheClaimFails)));

        RunTheVerb(path, TheCatalog(capacity: Capacity), out _, out _);

        var bundle = TheBundle();
        Assert.Multiple(() =>
        {
            Assert.That(bundle.Failure.Kind, Is.EqualTo(BundledFailure.FailedClaim));
            Assert.That(bundle.Failure.Tick, Is.EqualTo(TheTickTheClaimFails));
            Assert.That(bundle.Failure.Rule, Is.EqualTo("hash"));
            Assert.That(TheReport().GetProperty("brokenRules").GetArrayLength(), Is.EqualTo(1));
            Assert.That(TheClaimsThatFailed(), Is.EqualTo(1));
        });
    }

    /// <summary>
    /// What the report says about the bundle, so an agent reading the run folder finds it: its name, how
    /// long writing it took, and how many times the run re-simulated its world to make it.
    /// </summary>
    [Test]
    public void Report_OfARunWhoseRuleBroke_NamesTheBundleAndWhatItCost()
    {
        var path = _scenarios.Write(TheWorkshopScenario());

        RunTheVerb(path, TheCatalog(capacity: Capacity), out _, out _);

        var bundle = TheReport().GetProperty("bundle");
        Assert.Multiple(() =>
        {
            Assert.That(bundle.GetProperty("file").GetString(), Is.EqualTo("failure.ebun"));
            Assert.That(bundle.GetProperty("milliseconds").GetInt64(), Is.GreaterThanOrEqualTo(0));
            Assert.That(bundle.GetProperty("reSimulations").GetInt32(), Is.EqualTo(1));
            Assert.That(bundle.GetProperty("difference").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    // A run that held has no failure to bundle, so it writes no bundle and re-simulates nothing: the whole
    // cost of bundling falls on the runs that failed (goal.md, Failure bundles).
    [Test]
    public void Run_OfAScenarioThatHeld_WritesNoBundle_AndReSimulatesNothing()
    {
        var path = _scenarios.Write(TheWorkshopScenario());

        RunTheVerb(path, TheCatalog(), out _, out _);

        Assert.Multiple(() =>
        {
            Assert.That(File.Exists(Path.Combine(_runs.Runs()[0], "failure.ebun")), Is.False);
            var bundle = TheReport().GetProperty("bundle");
            Assert.That(bundle.GetProperty("file").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(bundle.GetProperty("reSimulations").GetInt32(), Is.Zero);
        });
    }

    /// <summary>
    /// The world the bundle carries is the world the failing tick was handed: the run's own replay played
    /// again from its start to the tick before the one that broke, matching the run's hash at every
    /// checkpoint it recorded on the way. Restored into a fresh world, its state is the state the run
    /// hashed into its trail for the tick before the failure.
    /// </summary>
    [Test]
    public void Run_OfAScenarioHashedEveryTick_BundlesTheWorldTheFailingTickWasHanded()
    {
        var path = _scenarios.Write(TheWorkshopScenario(settings: EveryTick));

        RunTheVerb(path, TheCatalog(capacity: Capacity), out _, out _);

        var bundle = TheBundle();
        using var played = new BundledWorld(bundle, TheCatalog(capacity: Capacity));
        bundle.Snapshot!.RestoreInto(played.World);
        Assert.Multiple(() =>
        {
            Assert.That(bundle.Snapshot.Tick, Is.EqualTo(TheTickTheRuleBreaks), "the tick it stands at");
            Assert.That(
                WorldState.HashOf(played.World),
                Is.EqualTo(TheRunsHashAt(bundle, TheTickTheRuleBreaks - 1)),
                "the state the run hashed for the tick before the failure");
            Assert.That(
                TheTicksOfTheTrail(bundle),
                Is.EqualTo(new long[] { 0, 1, 2 }),
                "a checkpoint of every tick the run played before the one that broke");
            Assert.That(
                TheBundleOfTheReport().GetProperty("checkpointsCompared").GetInt32(),
                Is.EqualTo(TheTickTheRuleBreaks),
                "every one of them compared");
            Assert.That(
                TheBundleOfTheReport().GetProperty("difference").ValueKind,
                Is.EqualTo(JsonValueKind.Null),
                "and none of them differing");
        });
    }

    /// <summary>
    /// A run whose very first tick broke has no tick to play again, so its bundle carries the world as it
    /// was built: restoring the snapshot into a fresh world of the same replay leaves that world's state
    /// where building it left it.
    /// </summary>
    [Test]
    public void Run_OfAScenarioWhoseFirstTickBreaksItsRule_BundlesTheWorldAsItWasBuilt()
    {
        var path = _scenarios.Write(TheWorkshopScenario(settings: EveryTick));

        RunTheVerb(path, TheCatalog(capacity: NoRoom), out _, out _);

        var bundle = TheBundle();
        using var asBuilt = new BundledWorld(bundle, TheCatalog(capacity: NoRoom));
        using var restored = new BundledWorld(bundle, TheCatalog(capacity: NoRoom));
        bundle.Snapshot!.RestoreInto(restored.World);
        Assert.Multiple(() =>
        {
            Assert.That(bundle.Failure.Tick, Is.Zero, "the tick that broke");
            Assert.That(bundle.Snapshot.Tick, Is.Zero, "the tick the bundled world stands at");
            Assert.That(
                WorldState.HashOf(restored.World),
                Is.EqualTo(WorldState.HashOf(asBuilt.World)),
                "the state of a world just built");
            Assert.That(
                TheBundleOfTheReport().GetProperty("checkpointsCompared").GetInt32(),
                Is.Zero,
                "no tick played again, so no checkpoint to compare");
        });
    }

    /// <summary>
    /// A run whose world does not come out the same twice: the bundle says which checkpoint the world
    /// played again did not match and both hashes of it, while the run's own exit code stays what the run
    /// itself came to. What an agent must not get is a run reported as an engine error because bundling it
    /// found the drift.
    /// </summary>
    [Test]
    public void Run_OfAModuleThatDriftsOnItsSecondBuild_SaysSoInTheBundle_AndKeepsTheRunsOwnExitCode()
    {
        var path = _scenarios.Write(TheWorkshopScenario(settings: EveryTick, modules: TheDriftingModule));
        var builds = 0;

        var exitCode = RunTheVerb(path, TheDriftingCatalog(() => builds++), out _, out _);

        var bundle = TheBundle();
        var difference = TheBundleOfTheReport().GetProperty("difference");
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed), "the run's own exit code");
            Assert.That(bundle.Failure.Tick, Is.EqualTo(TheTickTheRuleBreaks), "the failure it is a bundle of");
            Assert.That(bundle.Difference?.Tick, Is.Zero, "the first checkpoint that did not match");
            Assert.That(
                bundle.Difference?.Recorded,
                Is.Not.EqualTo(bundle.Difference?.Played),
                "the run's hash of it beside the hash the world played again reached");
            Assert.That(difference.GetProperty("tick").GetInt64(), Is.Zero, "the same tick in the report");
            Assert.That(
                difference.GetProperty("recorded").GetString(),
                Is.Not.EqualTo(difference.GetProperty("played").GetString()).And.Not.Null,
                "and the same two hashes");
        });
    }

    private static ulong TheRunsHashAt(FailureBundle bundle, long tick) =>
        bundle.HashTrail.Single(entry => entry.Tick == tick).Hash;

    private static long[] TheTicksOfTheTrail(FailureBundle bundle) =>
        [.. bundle.HashTrail.Select(entry => entry.Tick)];

    private static ModuleCatalog TheCatalog(long capacity = long.MaxValue) =>
        new(
            () => new DiagModule(),
            () => new TestMod.WorkshopModule { Capacity = capacity });

    // The workshop's catalog with the drifting module beside it, built with whatever offset the test's own
    // count of the builds hands it: the run's world gets one offset and the world bundling plays again gets
    // the next.
    private static ModuleCatalog TheDriftingCatalog(Func<long> offset) =>
        new(
            () => new DiagModule(),
            () => new TestMod.WorkshopModule { Capacity = Capacity },
            () => new DriftingModule(offset()));

    private static string TheHashClaim(int tick) =>
        $$"""{ "hash": "{{NoWorldsHash}}", "tick": {{tick.ToString(null as IFormatProvider)}} }""";

    // The mod's workshop beside the engine module it depends on, with whichever claims and settings the
    // test needs.
    private static string TheWorkshopScenario(string claims = "", string settings = "", string modules = "") =>
        $$"""
        {
          "formatVersion": 2,
          "name": "{{TheScenario}}",
          "modules": [
            { "id": "diag:load", "version": "1.0.0" },
            { "id": "{{TheMod}}", "version": "2.1.0" }{{modules}}
          ],
          "seed": 7,
          "ticks": {{Ticks}},
          "settings": { {{settings}} },
          "assertions": [{{claims}}]
        }
        """;

    private string TheRunId() => Path.GetFileName(_runs.Runs()[0]);

    private JsonElement TheBundleOfTheReport() => TheReport().GetProperty("bundle");

    private FailureBundle TheBundle()
    {
        using var file = File.OpenRead(Path.Combine(_runs.Runs()[0], "failure.ebun"));
        return FailureBundle.ReadFrom(file, new FailureBundleReadLimits());
    }

    private int TheClaimsThatFailed() =>
        TheReport().GetProperty("assertions").EnumerateArray()
            .Count(claim => !claim.GetProperty("pass").GetBoolean());

    private JsonElement TheReport() =>
        JsonDocument.Parse(File.ReadAllBytes(Path.Combine(_runs.Runs()[0], "report.json"))).RootElement;

    private int RunTheVerb(
        string path, ModuleCatalog catalog, out string output, out string error, params string[] options)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["run", path, "--runs", _runs.Path, "--threads", OneThread, .. options],
            written, problems, new FakeClock(Now), catalog);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }
}

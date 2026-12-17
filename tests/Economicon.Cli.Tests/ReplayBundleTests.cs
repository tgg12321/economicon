// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Persistence;
using Economicon.Sim;
using NUnit.Framework;
using static Economicon.Cli.Tests.WorkshopScenario;

namespace Economicon.Cli.Tests;

/// <summary>
/// The bundle form of <c>econ replay</c> (design section 9): handed the bundle a failed run left, it plays
/// that run again and meets the same failure, says so field for field and leaves the shell what the run
/// left. The stand-in mod's own module stands in for a game's.
/// </summary>
public class ReplayBundleTests
{
    // The run failed in a tick, and so does the playback that met its failure again.
    private const int ScenarioFailed = 1;

    // A run a system threw in is the engine's failure, not a check of the run's, and so is its playback.
    private const int EngineError = 3;

    // A workshop with room for everything the run builds keeps its rule on every tick, and one with room for
    // a single widget breaks it on the first tick that builds two.
    private const long RoomToSpare = long.MaxValue;
    private const long NoRoomAtAll = 1;
    private const int TheTickTooLittleRoomBreaks = 1;

    // A workshop with no room at all breaks its rule on the first widget, which is the run's first tick.
    private const long NoRoomForTheFirstWidget = 0;

    // The tick the throwing module throws on, which is before the workshop's rule would break.
    private const int TheTickTheSystemThrows = 1;

    // Hashed every tick, so the run records a checkpoint of every tick it played before the one that broke.
    private const string EveryTick = "\"checkpointInterval\": 1";

    // No scenario here splits its work, so each run and each playback is given the one thread that calls it.
    private const string OneThread = "1";

    private static readonly DateTimeOffset Now = new(2026, 12, 14, 8, 0, 0, TimeSpan.Zero);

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
    /// The bundle of a run whose rule broke, played back: the same rule breaks again, at the same tick, in
    /// the same part of the world, and the playback says it matched the bundle and fails as the run did.
    /// </summary>
    [Test]
    public void Replay_OfABundleOfABrokenRule_MeetsTheSameFailureAndFailsAsTheRunDid()
    {
        TheFailedRunOf(TheWorkshopScenario(), TheCatalog(capacity: Capacity));

        var exitCode = ReplayTheBundle(TheCatalog(capacity: Capacity), out var output, out _);

        var answer = JsonDocument.Parse(output).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed), output);
            Assert.That(answer.GetProperty("matched").GetBoolean(), Is.True);
            Assert.That(answer.GetProperty("kind").GetString(), Is.EqualTo("invariant"));
            Assert.That(answer.GetProperty("tick").GetInt64(), Is.EqualTo(TheTickTheRuleBreaks));
            Assert.That(answer.GetProperty("rule").GetString(), Is.EqualTo(TheRule));
            Assert.That(answer.GetProperty("module").GetString(), Is.EqualTo(TheMod));
            Assert.That(answer.GetProperty("differed").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    /// <summary>
    /// The bundle of a run whose claim about a tick did not hold: the claim is a judgement of the world at
    /// its tick, so the playback meets it again by reaching that tick with the state the run recorded and
    /// nothing else failing on the way, and says the claim the bundle records came back.
    /// </summary>
    [Test]
    public void Replay_OfABundleOfAFailedClaim_MeetsTheSameFailureAndFailsAsTheRunDid()
    {
        TheFailedRunOf(
            TheWorkshopScenario(claims: TheHashClaim(TheTickTheClaimFails)), TheCatalog(capacity: Capacity));

        var exitCode = ReplayTheBundle(TheCatalog(capacity: Capacity), out var output, out _);

        var answer = JsonDocument.Parse(output).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed), output);
            Assert.That(answer.GetProperty("matched").GetBoolean(), Is.True);
            Assert.That(answer.GetProperty("kind").GetString(), Is.EqualTo("claim"));
            Assert.That(answer.GetProperty("tick").GetInt64(), Is.EqualTo(TheTickTheClaimFails));
            Assert.That(answer.GetProperty("rule").GetString(), Is.EqualTo("hash"));
            Assert.That(answer.GetProperty("differed").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    /// <summary>
    /// The bundle of a run a system threw in: the same system throws again on the same tick, the playback
    /// names that system and its module, and it leaves the shell the engine error the run left.
    /// </summary>
    [Test]
    public void Replay_OfABundleOfAnEngineError_MeetsTheSameFailureAndFailsAsTheRunDid()
    {
        TheFailedRunOf(
            TheWorkshopScenario(modules: TheThrowingModule), TheBurningCatalog(), EngineError);

        var exitCode = ReplayTheBundle(TheBurningCatalog(), out var output, out _);

        var answer = JsonDocument.Parse(output).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(EngineError), output);
            Assert.That(answer.GetProperty("matched").GetBoolean(), Is.True);
            Assert.That(answer.GetProperty("kind").GetString(), Is.EqualTo("error"));
            Assert.That(answer.GetProperty("tick").GetInt64(), Is.EqualTo(TheTickTheSystemThrows));
            Assert.That(answer.GetProperty("rule").GetString(), Is.Empty);
            Assert.That(answer.GetProperty("source").GetString(), Is.EqualTo(ThrowingModule.SystemId));
            Assert.That(answer.GetProperty("module").GetString(), Is.EqualTo(ThrowingModule.Named));
            Assert.That(answer.GetProperty("message").GetString(), Does.Contain(ThrowingModule.Said));
            Assert.That(answer.GetProperty("differed").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    /// <summary>
    /// The two ways into the failing tick agree: the verb plays the run again from the start its replay
    /// records, and a reader who instead restores the world the bundle carries and runs the one tick it
    /// stands before meets the same rule breaking, at the same tick, with the same message.
    /// </summary>
    [Test]
    public void Replay_FromTheBundledWorldInsteadOfTheRunsStart_MeetsTheSameFailure()
    {
        TheFailedRunOf(TheWorkshopScenario(settings: EveryTick), TheCatalog(capacity: Capacity));
        var bundle = TheBundle();
        using var carried = new BundledWorld(bundle, TheCatalog(capacity: Capacity), checkInterval: 1);
        bundle.Snapshot!.RestoreInto(carried.World);

        var exitCode = ReplayTheBundle(TheCatalog(capacity: Capacity), out var output, out _);
        var broken = Assert.Throws<InvariantFailedException>(() => carried.Run.PlayTicks(ticks: 1))!;

        var fromTheStart = JsonDocument.Parse(output).RootElement;
        var met = broken.Failures[0];
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed), output);
            Assert.That(fromTheStart.GetProperty("matched").GetBoolean(), Is.True);
            Assert.That(met.Tick, Is.EqualTo(fromTheStart.GetProperty("tick").GetInt64()));
            Assert.That(met.Invariant.ToString(), Is.EqualTo(fromTheStart.GetProperty("rule").GetString()));
            Assert.That(met.Module.ToString(), Is.EqualTo(fromTheStart.GetProperty("module").GetString()));
            Assert.That(met.Message, Is.EqualTo(fromTheStart.GetProperty("message").GetString()));
        });
    }

    /// <summary>
    /// The bundle of a run whose rule broke, played back where that rule holds: no tick of the playback
    /// fails, so the verb says the failure did not come back, says how far it played with nothing failing,
    /// and still leaves the shell a failed check.
    /// </summary>
    [Test]
    public void Replay_OfABundleWhoseFailureDoesNotComeBack_FailsSayingNothingFailedInstead()
    {
        TheFailedRunOf(TheWorkshopScenario(), TheCatalog(capacity: Capacity));

        var exitCode = ReplayTheBundle(TheCatalog(capacity: RoomToSpare), out var output, out _);

        var answer = JsonDocument.Parse(output).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed), output);
            Assert.That(answer.GetProperty("matched").GetBoolean(), Is.False);
            Assert.That(answer.GetProperty("differed").GetString(), Does.Contain("nothing failing"));
            Assert.That(answer.GetProperty("differed").GetString(), Does.Contain(TheRule));
        });
    }

    /// <summary>
    /// The bundle of a run whose rule broke, played back where the same rule breaks on an earlier tick: the
    /// verb says the failure did not come back and names both the failure the bundle records and the one it
    /// met instead, with their ticks.
    /// </summary>
    [Test]
    public void Replay_OfABundleWhoseFailureComesBackDifferently_FailsSayingWhatItMetInstead()
    {
        TheFailedRunOf(TheWorkshopScenario(), TheCatalog(capacity: Capacity));

        var exitCode = ReplayTheBundle(TheCatalog(capacity: NoRoomAtAll), out var output, out _);

        var answer = JsonDocument.Parse(output).RootElement;
        var differed = answer.GetProperty("differed").GetString();
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed), output);
            Assert.That(answer.GetProperty("matched").GetBoolean(), Is.False);
            Assert.That(answer.GetProperty("tick").GetInt64(), Is.EqualTo(TheTickTooLittleRoomBreaks));
            Assert.That(differed, Does.Contain("records invariant"));
            Assert.That(differed, Does.Contain("at tick 3"));
            Assert.That(differed, Does.Contain("met invariant"));
            Assert.That(differed, Does.Contain("at tick 1"));
        });
    }

    /// <summary>
    /// The bundle of a run whose rule broke in its very first tick, played back. Such a run hashed nothing at
    /// all - a checkpoint is written as a tick closes and that tick never closed - so its replay holds the
    /// one unhashed tick the playback has to re-simulate, and the failure still comes back.
    /// </summary>
    [Test]
    public void Replay_OfABundleOfARunThatFailedInItsFirstTick_MeetsTheSameFailure()
    {
        TheFailedRunOf(TheWorkshopScenario(), TheCatalog(capacity: NoRoomForTheFirstWidget));

        var exitCode = ReplayTheBundle(TheCatalog(capacity: NoRoomForTheFirstWidget), out var output, out _);

        var answer = JsonDocument.Parse(output).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed), output);
            Assert.That(answer.GetProperty("matched").GetBoolean(), Is.True);
            Assert.That(answer.GetProperty("tick").GetInt64(), Is.Zero);
            Assert.That(answer.GetProperty("checkpoints").GetInt32(), Is.Zero, "no tick of it ever closed");
            Assert.That(answer.GetProperty("differed").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Replay_WithAnOversizedFailureMessage_ReadsTheBundleAndReproducesTheFailure(bool fromItsRule)
    {
        var message = new string('x', 65536);
        var catalog = new ModuleCatalog(
            () => new DiagModule(),
            () => new TestMod.WorkshopModule { Capacity = long.MaxValue },
            () => new ThrowingModule(TheTickTheSystemThrows, fromItsRule, message));
        TheFailedRunOf(TheWorkshopScenario(modules: TheThrowingModule), catalog, EngineError);

        var bundle = TheBundle();
        var exitCode = ReplayTheBundle(catalog, out var output, out _);
        var expectedMessage = fromItsRule
            ? $"Invariant '{ThrowingModule.RuleId}' of module '{ThrowingModule.Named}' threw on tick 1: {message}"
            : message;

        Assert.Multiple(() =>
        {
            Assert.That(bundle.Failure.Message, Does.StartWith(expectedMessage[..100]).And.EndWith("[truncated]"));
            Assert.That(bundle.Failure.Message.Length, Is.LessThan(message.Length));
            Assert.That(File.Exists(Path.Combine(_runs.Runs()[0], RunFiles.Report)), Is.True);
            Assert.That(exitCode, Is.EqualTo(EngineError), output);
            Assert.That(JsonDocument.Parse(output).RootElement.GetProperty("matched").GetBoolean(), Is.True);
        });
    }

    [Test]
    public void Replay_WithAnEntityCapacityFault_ReproducesTheEngineStepFailure()
    {
        const string scenario = """
            {
              "formatVersion": 2, "name": "test:capacity",
              "modules": [{ "id": "testmod:workbench", "version": "1.0.0" }],
              "seed": 7, "ticks": 4
            }
            """;
        var catalog = new ModuleCatalog(() => new TestMod.OrdersModule());
        TheFailedRunOf(scenario, catalog, EngineError);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["replay", Path.Combine(_runs.Runs()[0], "failure.ebun"), "--threads", OneThread],
            output, error, new FakeClock(Now), catalog);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(EngineError), output.ToString());
            Assert.That(output.ToString(), Does.Contain("Met the bundled failure again"));
            Assert.That(output.ToString(), Does.Contain("engine:apply-structural-changes"));
        });
    }

    // The workshop with room to spare and the throwing module beside it, so the only failure of a run of it
    // is the system that throws.
    private static ModuleCatalog TheBurningCatalog() =>
        new(
            () => new DiagModule(),
            () => new TestMod.WorkshopModule { Capacity = long.MaxValue },
            () => new ThrowingModule(TheTickTheSystemThrows));

    // A run of this scenario that failed, which is a run that left a bundle beside its report.
    private void TheFailedRunOf(string scenario, ModuleCatalog catalog, int exitCode = ScenarioFailed)
    {
        var path = _scenarios.Write(scenario);
        using var output = new StringWriter();
        using var error = new StringWriter();
        Assert.That(
            Program.Run(
                ["run", path, "--runs", _runs.Path, "--threads", OneThread],
                output,
                error,
                new FakeClock(Now),
                catalog),
            Is.EqualTo(exitCode),
            "the run was meant to fail a tick and bundle it");
    }

    private FailureBundle TheBundle()
    {
        using var file = File.OpenRead(Path.Combine(_runs.Runs()[0], "failure.ebun"));
        return FailureBundle.ReadFrom(file, new FailureBundleReadLimits());
    }

    private int ReplayTheBundle(
        ModuleCatalog catalog, out string output, out string error, params string[] options)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["replay", Path.Combine(_runs.Runs()[0], "failure.ebun"), "--threads", OneThread, "--json",
                .. options],
            written,
            problems,
            new FakeClock(Now),
            catalog);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }
}

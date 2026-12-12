// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Persistence;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The replay every run leaves in its folder (design section 6): what its world was built from, the commands
/// its ticks applied and the hash of every checkpoint tick, in one file that reads back on its own. A run
/// that failed leaves the replay it got to, because a failed run is the one somebody wants to play again.
/// </summary>
public class RunReplayTests
{
    private const int Ok = 0;
    private const int ScenarioFailed = 1;
    private const int EngineError = 3;

    // No scenario here splits its work, so each run is given the one thread that calls it (RunCommandTests
    // says why).
    private const string OneThread = "1";

    private const string ReplayFile = "replay.erpl";

    private const string CommandLogFile = "commands.ecmd";

    private const int Ticks = 6;

    // The tick the throwing module breaks on, which is the run's last: every tick before it is in the replay.
    private const int FailsAt = 3;

    // A hash no run of a scenario here reaches, so a claim about it never holds.
    private const string NoRunReachesThisHash = "0000000000000000";

    private static readonly DateTimeOffset Now = new(2026, 12, 12, 9, 0, 0, TimeSpan.Zero);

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
    /// Every scenario the engine ships leaves a replay of the world it built: the modules the catalog gave
    /// it at their versions, the numbers the world was built from, the hash of its last tick, and the run's
    /// own command log, byte for byte, because the replay carries the very bytes of
    /// <c>commands.ecmd</c> rather than a second copy written beside it.
    /// </summary>
    [TestCase("diag-load.json")]
    [TestCase("turn-order.json")]
    [TestCase("autosave-load.json", Category = "Slow")]
    [TestCase("core-load.json", Category = "Slow")]
    public void Run_OnAScenarioTheEngineShips_LeavesAReplayOfTheWorldItBuiltAndTheTicksItPlayed(string file)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "scenarios", file);
        var scenario = ScenarioFile.ReadFrom(path);

        var exitCode = RunTheScenarioAt(path, ModuleCatalog.OfTheEngine, out _, out var error);

        var folder = _runs.Runs()[0];
        var replay = TheReplayIn(folder);
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(ModulesOf(replay), Is.EqualTo(ModulesOf(ModuleCatalog.OfTheEngine.Build(scenario))));
            Assert.That(replay.WorldInputs.Seed.Value, Is.EqualTo(scenario.Seed.Value));
            Assert.That(
                replay.WorldInputs.CheckpointInterval, Is.EqualTo(scenario.Settings.CheckpointInterval));
            Assert.That(replay.Checkpoints[^1].Tick, Is.EqualTo(scenario.Ticks - 1));
            Assert.That(replay.CommandLog.ToArray(), Is.EqualTo(TheCommandLogBytesIn(folder)));
        });
    }

    /// <summary>
    /// The orders a run applied are in its replay as a command log of their own: the replay's bytes read
    /// back through the log's own reader as the records the run's log file holds, in the same order.
    /// </summary>
    [Test]
    public void Run_OnTheShippedTurnOrderScenario_HoldsTheOrdersItAppliedInTheReplaysCommandLog()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "scenarios", "turn-order.json");

        RunTheScenarioAt(path, ModuleCatalog.OfTheEngine, out _, out _);

        var folder = _runs.Runs()[0];
        var recorded = CommandsIn(TheReplayIn(folder).CommandLog.ToArray());
        Assert.Multiple(() =>
        {
            Assert.That(recorded, Is.Not.Empty);
            Assert.That(recorded, Is.EqualTo(CommandsIn(TheCommandLogBytesIn(folder))));
        });
    }

    // The run's own account of what it left names the replay, so nothing has to know the name beforehand.
    [Test]
    public void Run_WithJson_NamesTheReplayItLeft_AsTheReportDoes()
    {
        var exitCode = RunTheScenario(ScenarioOf(claims: ""), out var output, out _, "--json");

        var summary = JsonDocument.Parse(output).RootElement;
        var report = TheReportIn(_runs.Runs()[0]);
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok));
            Assert.That(summary.GetProperty("replay").GetString(), Is.EqualTo(ReplayFile));
            Assert.That(report.GetProperty("run").GetProperty("replay").GetString(), Is.EqualTo(ReplayFile));
            Assert.That(File.Exists(Path.Combine(_runs.Runs()[0], ReplayFile)), Is.True);
        });
    }

    // A claim that does not hold is still a run that happened: its replay holds every tick it played.
    [Test]
    public void Run_OfAScenarioWhoseClaimDoesNotHold_StillLeavesTheReplayOfEveryTickItPlayed()
    {
        var exitCode = RunTheScenario(
            ScenarioOf(HashClaim(NoRunReachesThisHash, tick: 2)), out _, out _);

        var replay = TheReplayIn(_runs.Runs()[0]);
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
            Assert.That(replay.Checkpoints[^1].Tick, Is.EqualTo(Ticks - 1));
        });
    }

    // A tick that threw ends the run; the replay is whole as far as the run got, up to the tick before it.
    [Test]
    public void Run_OfAModuleWhoseSystemThrows_StillLeavesTheReplayUpToTheFailedTick()
    {
        var scenario = ScenarioOf(
            claims: "",
            settings: """{ "checkpointInterval": 1 }""",
            modules: $$"""{ "id": "{{ThrowingModule.Named}}", "version": "1.0.0" }""");

        var exitCode = RunTheScenario(scenario, new ModuleCatalog(() => new ThrowingModule(FailsAt)), out _, out _);

        var replay = TheReplayIn(_runs.Runs()[0]);
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(EngineError));
            Assert.That(replay.Checkpoints[^1].Tick, Is.EqualTo(FailsAt - 1));
        });
    }

    /// <summary>
    /// A sweep plays a world per seed, each in a folder of its own, and each through the same call a single
    /// run plays its world through: every world of a sweep leaves its own replay (progress.md, T5).
    /// </summary>
    [Test]
    public void Sweep_OfAWorldPerSeed_LeavesAReplayInEveryWorldsFolder()
    {
        const int Seeds = 3;
        var path = _scenarios.Write(ScenarioOf(claims: ""));

        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(
            ["sweep", path, "--seeds", $"1..{Seeds}", "--runs", _runs.Path, "--threads", OneThread],
            output,
            error,
            new FakeClock(Now),
            ModuleCatalog.OfTheEngine);

        var worlds = Directory.GetDirectories(_runs.Runs()[0]).Order(StringComparer.Ordinal).ToArray();
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error.ToString()), Is.EqualTo((Ok, string.Empty)));
            Assert.That(worlds, Has.Length.EqualTo(Seeds));
            Assert.That(
                worlds.Select(world => TheReplayIn(world).Checkpoints[^1].Tick),
                Is.EqualTo(Enumerable.Repeat((long)Ticks - 1, Seeds)));
        });
    }

    private static Replay TheReplayIn(string folder)
    {
        using var file = File.OpenRead(Path.Combine(folder, ReplayFile));
        return Replay.ReadFrom(file, new ReplayReadLimits());
    }

    private static byte[] TheCommandLogBytesIn(string folder) =>
        File.ReadAllBytes(Path.Combine(folder, CommandLogFile));

    private static JsonElement TheReportIn(string folder) =>
        JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, "report.json"))).RootElement;

    private static string[] ModulesOf(Replay replay) =>
        [.. replay.Modules.Select(module => $"{module.Id} {module.Version}")];

    private static string[] ModulesOf(IModule[] modules) =>
        [.. modules.Select(module => $"{module.Id} {module.Version}")];

    // Every record of a command log as the facts a reader can hold it to: which tick applied it, whose
    // order it was, and where in that slot's orders it came.
    private static string[] CommandsIn(byte[] log)
    {
        var reader = new CommandLogReader(log);
        var recorded = new List<string>();
        while (reader.TryReadNext(out var command))
        {
            recorded.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"tick {command.TargetTick} slot {command.PlayerSlot} sequence {command.Sequence} "
                + $"{command.Payload.Length} bytes"));
        }

        return [.. recorded];
    }

    private static string HashClaim(string hash, int tick) => $$"""{ "hash": "{{hash}}", "tick": {{tick}} }""";

    private static string ScenarioOf(
        string claims,
        string settings = """{ "checkpointInterval": 2 }""",
        string modules = """{ "id": "diag:load", "version": "1.0.0" }""") =>
        $$"""
        {
          "formatVersion": 2,
          "name": "test:replay",
          "modules": [{{modules}}],
          "seed": 7,
          "ticks": {{Ticks}},
          "settings": {{settings}},
          "assertions": [{{claims}}]
        }
        """;

    private int RunTheScenario(string scenario, out string output, out string error, params string[] options) =>
        RunTheScenario(scenario, ModuleCatalog.OfTheEngine, out output, out error, options);

    private int RunTheScenario(
        string scenario, ModuleCatalog catalog, out string output, out string error, params string[] options) =>
        RunTheScenarioAt(_scenarios.Write(scenario), catalog, out output, out error, options);

    private int RunTheScenarioAt(
        string path, ModuleCatalog catalog, out string output, out string error, params string[] options)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["run", path, "--runs", _runs.Path, "--threads", OneThread, .. options],
            written,
            problems,
            new FakeClock(Now),
            catalog);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }
}

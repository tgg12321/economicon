// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The scenario the engine ships for a world of decimal numbers: a tier A module whose grid store and
/// component hold doubles and floats, played by <c>econ run</c> so the owner can see a decimal world run
/// without building one. It lives apart from the lockstep scenarios because its results hold on the machine
/// and build that computed them alone (design section 5), which is what the peered run here shows.
/// </summary>
public class DecimalLoadTests
{
    private const int Ok = 0;
    private const int EngineError = 3;

    private const string OneThread = "1";
    private const string EightThreads = "8";

    // The stores of the world the scenario builds that hold decimal numbers, in the order the module adds
    // them: the grid of depths and the rate each entity thaws at.
    private static readonly string[] TheDecimalFieldAndTheRate = ["engine:decimal-field", "engine:decimal-rate"];

    // The one system of the world, which is of the authority tier because the assembly it comes from is.
    private const string TheErosionStep = "engine:decimal-step";

    // The hash the shipped scenario ends on, recorded. Its erosion wears the sites down through every float
    // function the engine's decimal maths offers, so a call dropped from that chain, or one that answers
    // differently on a machine or a build, moves this hash and turns the test red there. Only a task that
    // means to change the erosion records it again.
    private const string TheHashTheScenarioEndsOn = "861d5b9218b95a93";

    private static readonly DateTimeOffset Now = new(2026, 12, 16, 9, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    /// <summary>
    /// The run the owner makes: the shipped file plays to its end and its report names every store of the
    /// world that holds decimal numbers, so a reader of the report knows the run is single-machine.
    /// </summary>
    [Test]
    public void Run_OfTheShippedDecimalScenario_PassesAndNamesEveryStoreOfDecimalNumbers()
    {
        var exitCode = RunTheScenario(out _, out var error, "--threads", OneThread);

        var report = ReportIn(_runs.Runs()[0]);
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok), error);
            Assert.That(report.GetProperty("pass").GetBoolean(), Is.True);
            Assert.That(StoresOfDecimalNumbersIn(report), Is.EqualTo(TheDecimalFieldAndTheRate));
        });
    }

    /// <summary>
    /// The one world of the repo that is single-machine twice over: the report says it is and gives the
    /// tier of its system as the reason, which is the cause a session start refuses it for first, with the
    /// stores it holds beside it. Catches a report whose reason and whose refusal disagree.
    /// </summary>
    [Test]
    public void Run_OfTheShippedDecimalScenario_SaysItIsSingleMachine_NamingItsAuthorityTierSystem()
    {
        RunTheScenario(out _, out var error, "--threads", OneThread);

        var single = ReportIn(_runs.Runs()[0]).GetProperty("singleMachine");
        Assert.Multiple(() =>
        {
            Assert.That(single.GetProperty("is").GetBoolean(), Is.True, error);
            Assert.That(
                single.GetProperty("systems").EnumerateArray().Select(system => system.GetString()),
                Is.EqualTo(new[] { TheErosionStep }));
            Assert.That(single.GetProperty("why").GetString(), Does.Contain(TheErosionStep));
        });
    }

    /// <summary>
    /// The repeated-run and thread-count halves of the determinism rule for a tier A world, through the
    /// binary a person runs: the same file from the same seed leaves the same hash at every checkpoint, run
    /// again on the same thread count or split across eight.
    /// </summary>
    [TestCase(OneThread, OneThread)]
    [TestCase(OneThread, EightThreads)]
    public void Run_OfTheShippedDecimalScenarioTwice_ReachesTheSameHashes(string first, string then)
    {
        var onOne = RunTheScenario(out _, out var refusedOne, "--threads", first);
        var onEight = RunTheScenario(out _, out var refusedEight, "--threads", then);

        var folders = _runs.Runs();
        Assert.Multiple(() =>
        {
            Assert.That((onOne, onEight), Is.EqualTo((Ok, Ok)), refusedOne + refusedEight);
            Assert.That(HashTrailOf(ReportIn(folders[1])), Is.EqualTo(HashTrailOf(ReportIn(folders[0]))));
            Assert.That(HashTrailOf(ReportIn(folders[0])), Is.Not.Empty);
        });
    }

    /// <summary>
    /// What the decimal functions leave behind: the heights and the wear rates the engine's own tier A system
    /// wrote, in the hash its run ends on. Equal hashes alone would still hold if the system stopped calling
    /// the functions, so this is the test that notices.
    /// </summary>
    [Test]
    public void Run_OfTheShippedDecimalScenario_EndsOnTheRecordedHashOfItsErosion()
    {
        var exitCode = RunTheScenario(out _, out var error, "--threads", OneThread);

        var trail = HashTrailOf(ReportIn(_runs.Runs()[0]));
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok), error);
            Assert.That(trail[^1], Does.EndWith(TheHashTheScenarioEndsOn), string.Join(", ", trail));
        });
    }

    /// <summary>
    /// The record-then-replay half of the rule: the replay the run left plays back to the hash the run
    /// recorded at every checkpoint of it.
    /// </summary>
    [Test]
    public void Replay_OfTheShippedDecimalScenariosRun_ReachesEveryHashTheRunRecorded()
    {
        RunTheScenario(out _, out _, "--threads", OneThread);

        var playedBack = TheVerb(
            ["replay", Path.Combine(_runs.Runs()[0], "replay.erpl"), "--threads", OneThread, "--json"],
            out var played,
            out var failed);

        var answer = JsonDocument.Parse(played).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(playedBack, Is.EqualTo(Ok), failed);
            Assert.That(answer.GetProperty("pass").GetBoolean(), Is.True, played);
            Assert.That(answer.GetProperty("checkpointsCompared").GetInt32(), Is.Positive);
        });
    }

    /// <summary>
    /// Why the file ships in a folder of its own: the world it builds is single-machine twice over - its
    /// system is of the authority tier and its stores hold decimal numbers - so the engine refuses the group
    /// before its first tick. The tier is what it names, because a world is checked for that first.
    /// </summary>
    [Test]
    public void Run_OfTheShippedDecimalScenario_AsPeers_IsRefusedNamingItsAuthorityTierSystem()
    {
        var exitCode = TheVerb(
            ["run", TheShippedScenario, "--runs", _runs.Path, "--peers", "2", "--json"],
            out var output,
            out var error);

        var refusal = JsonDocument.Parse(output).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(EngineError), output);
            Assert.That(refusal.GetProperty("pass").GetBoolean(), Is.False);
            Assert.That(refusal.GetProperty("what").GetString(), Is.EqualTo("a system of the authority tier"));
            Assert.That(refusal.GetProperty("found").GetString(), Is.EqualTo(TheErosionStep));
            Assert.That(error, Does.Contain(TheErosionStep));
        });
    }

    // The file as it travels with the binary: econ run is handed this path wherever the CLI was published.
    private static string TheShippedScenario =>
        Path.Combine(AppContext.BaseDirectory, "scenarios", "single-machine", "decimal-load.json");

    private static JsonElement ReportIn(string folder) =>
        JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, "report.json"))).RootElement;

    private static string[] StoresOfDecimalNumbersIn(JsonElement report) =>
    [
        .. report.GetProperty("storesOfDecimalNumbers").EnumerateArray().Select(store => store.GetString()!),
    ];

    private static string[] HashTrailOf(JsonElement report) =>
    [
        .. report.GetProperty("hashTrail").EnumerateArray()
            .Select(checkpoint =>
                $"{checkpoint.GetProperty("tick").GetInt64()} {checkpoint.GetProperty("hash").GetString()}"),
    ];

    private static int TheVerb(string[] line, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(line, written, problems, new FakeClock(Now), ModuleCatalog.OfTheEngine);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }

    private int RunTheScenario(out string output, out string error, params string[] options) =>
        TheVerb(["run", TheShippedScenario, "--runs", _runs.Path, .. options], out output, out error);
}

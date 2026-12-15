// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Session;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The verb <c>econ call &lt;method&gt;</c>: the client side of the control API, which finds a world an
/// <c>econ serve</c> is holding through the connection file in its run folder, asks it one thing and prints
/// what it answered.
/// </summary>
public class CallCommandTests
{
    // Design section 9: 0 the host answered, 2 a usage error, 3 an engine error.
    private const int Ok = 0;
    private const int UsageError = 2;
    private const int EngineError = 3;

    // No scenario here splits its work, so the served world is given the one thread that calls it.
    private const string OneThread = "1";

    // The world a step moves: its store holds a fold seeded with the tick, so an answer naming a tick is
    // an answer about a world that really ran it.
    private const string ChunkedSum = """
        {
          "formatVersion": 2,
          "name": "test:chunked-sum",
          "modules": [{ "id": "summod:mod", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 3
        }
        """;

    private static readonly DateTimeOffset Now = new(2026, 12, 15, 18, 0, 0, TimeSpan.Zero);

    // Run folders are named for the second the run started, so a serve an hour later is the newer one
    // whatever order the two were started in.
    private static readonly DateTimeOffset AnHourLater = Now.AddHours(1);

    // The tick a world that nothing has stepped sits at, and the one it reaches after a single step.
    private const int TickZero = 0;
    private const int TickOne = 1;

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    [Test]
    public void Call_OfAMethodTheNewestServedWorldServes_PrintsWhatItAnswered()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(ChunkedSum), Now);

        var exitCode = TheBinary(["call", "world:step", "--runs", _runs.Path], out var output, out var error);

        using var answer = JsonDocument.Parse(output);
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok), error);
            Assert.That(answer.RootElement.GetProperty("jsonrpc").GetString(), Is.EqualTo("2.0"));
            Assert.That(answer.RootElement.GetProperty("result").GetProperty("tick").GetInt32(), Is.EqualTo(TickOne));
            Assert.That(error, Is.Empty);
        });
    }

    // Two worlds served at once is the case the run folder has to settle: without it a call meant for the
    // older world would step the newer one.
    [Test]
    public void Call_WithRun_ReachesTheWorldInThatFolder_AndNotTheNewestOne()
    {
        using var scenarios = ScenarioFolder.Create();
        var scenario = scenarios.Write(ChunkedSum);
        using var older = StartServing(scenario, Now);
        using var newer = StartServing(scenario, AnHourLater);

        var exitCode = TheBinary(
            ["call", "world:step", "--run", older.Folder, "--runs", _runs.Path], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok), error);
            Assert.That(TheTickIn(output), Is.EqualTo(TickOne));
            Assert.That(TheTickOf(newer), Is.EqualTo(TickZero), "the newest world was not the one stepped");
        });
    }

    [Test]
    public void Call_WithNoWorldBeingServed_SaysSoAndExitsWithTheEngineCode()
    {
        var exitCode = TheBinary(["call", "world:tick", "--runs", _runs.Path], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(EngineError));
            Assert.That(error, Does.Contain("No world is being served").And.Contain(_runs.Path));
            Assert.That(output, Is.Empty);
        });
    }

    [Test]
    public void Call_WithRunNamingAFolderThatIsNotThere_SaysSoAndExitsWithTheUsageCode()
    {
        var missing = Path.Combine(_runs.Path, "20261215-180000-nosuch");

        var exitCode = TheBinary(["call", "world:tick", "--run", missing], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain("no run folder").And.Contain(missing));
            Assert.That(output, Is.Empty);
        });
    }

    [Test]
    public void Call_WithRunNamingARunNothingIsServing_SaysSoAndExitsWithTheEngineCode()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_runs.Path, "20261215-180000-abc123")).FullName;

        var exitCode = TheBinary(["call", "world:tick", "--run", folder], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(EngineError));
            Assert.That(error, Does.Contain("No world is being served").And.Contain(folder));
            Assert.That(output, Is.Empty);
        });
    }

    // A serve that died without clearing up leaves its connection file behind, so a file is not a promise
    // that anything is listening.
    [Test]
    public void Call_WhereTheConnectionFileOutlivedItsServe_SaysNobodyAnswered_AndExitsWithTheEngineCode()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_runs.Path, "20261215-180000-abc123")).FullName;
        File.WriteAllText(Path.Combine(folder, ConnectionFile.Name), AConnectionFileNobodyIsServing);

        var exitCode = TheBinary(["call", "world:tick", "--runs", _runs.Path], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(EngineError));
            Assert.That(error, Does.Contain("answered").And.Contain(folder));
            Assert.That(output, Is.Empty);
        });
    }

    // What the host says went wrong is the answer, not a crash of the client: the response carries it and
    // the exit code says the request failed.
    [Test]
    public void Call_OfAMethodThatFailsInTheWorld_PrintsTheErrorTheHostAnswered_AndExitsWithTheEngineCode()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(
            scenarios.Write(ThrowingScenario), Now, new ModuleCatalog(() => new ThrowingModule(FailsOnTheFirstTick)));

        var exitCode = TheBinary(["call", "world:step", "--runs", _runs.Path], out var output, out var error);

        using var answer = JsonDocument.Parse(output);
        var problem = answer.RootElement.GetProperty("error");
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(EngineError));
            Assert.That(problem.GetProperty("code").GetInt32(), Is.EqualTo(ControlRefusal.InternalError));
            Assert.That(problem.GetProperty("message").GetString(), Does.Contain(ThrowingModule.Said));
            Assert.That(error, Does.Contain(ThrowingModule.Said));
        });
    }

    [Test]
    public void Call_WithAnOptionItDoesNotTake_PrintsItsUsageLineAndExitsWithTheUsageCode()
    {
        var exitCode = TheBinary(["call", "world:tick", "--not-an-option"], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain(Verbs.Call.Usage));
            Assert.That(output, Is.Empty);
        });
    }

    private const int FailsOnTheFirstTick = 0;

    private static string ThrowingScenario =>
        $$"""
        {
          "formatVersion": 2,
          "name": "test:failing-step",
          "modules": [{ "id": "{{ThrowingModule.Named}}", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 3
        }
        """;

    // An address of the shape a serve writes, naming a pipe no host of this machine is listening on.
    private static string AConnectionFileNobodyIsServing =>
        $$"""
        {
          "formatVersion": {{ConnectionFile.Format}},
          "runId": "20261215-180000-abc123",
          "endpoint": "pipe://economicon-nothing-is-serving-this",
          "token": "{{ConnectionFile.NewToken()}}"
        }
        """;

    private static int TheTickIn(string response)
    {
        using var answer = JsonDocument.Parse(response);
        return answer.RootElement.GetProperty("result").GetProperty("tick").GetInt32();
    }

    private static int TheTickOf(Serving serving)
    {
        using var client = ControlCaller.ConnectTo(serving.Folder);
        return TheTickIn(client.Call("world:tick"));
    }

    // Every scenario here but the failing one is the chunked sum, so its module is the default catalog.
    private Serving StartServing(string scenario, DateTimeOffset started) =>
        StartServing(scenario, started, new ModuleCatalog(() => new ChunkedSumModule()));

    private Serving StartServing(string scenario, DateTimeOffset started, ModuleCatalog catalog) => Serving.Start(
        ["serve", scenario, "--runs", _runs.Path, "--threads", OneThread], _runs, new FakeClock(started), catalog);

    private static int TheBinary(string[] args, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(args, written, problems);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }
}

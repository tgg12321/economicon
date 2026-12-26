// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Session;
using NUnit.Framework;
using TestMod;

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

    // The refusal a request carrying no token, or not this run's, is answered with (design section 9).
    private const int Unauthorized = -32001;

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

    // A windowed game host holds a run that is going on, so it answers a pause and a resume; a served world
    // runs only when it is asked to and has nothing to hold. Both are in the client's vocabulary all the
    // same, so a call of one reaches for a host instead of being turned back as a name nothing answers.
    [TestCase("world:pause")]
    [TestCase("world:resume")]
    public void Call_OfAMethodOnlyAGameHostAnswers_ReachesForARun_AndIsNoUsageError(string method)
    {
        var exitCode = TheBinary(["call", method, "--runs", _runs.Path], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(EngineError), error);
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

    // A refusal the host raises before it runs anything -- a token that is not this run's -- is written and
    // then the connection ends, so a client reads it only if the host sends what it wrote on its way out. A
    // client told the pipe broke cannot tell a world that would not have it from a world that is gone.
    [Test]
    public void Call_CarryingATokenThatIsNotThisRuns_SaysTheTokenWasWhatWasWrong_AndExitsWithTheEngineCode()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(ChunkedSum), Now);
        var file = Path.Combine(serving.Folder, ConnectionFile.Name);
        var thisRuns = File.ReadAllText(file);
        File.WriteAllText(file, thisRuns.Replace(ControlCaller.TokenOf(serving.Folder), ConnectionFile.NewToken(), StringComparison.Ordinal));

        var exitCode = TheBinary(["call", "world:tick", "--runs", _runs.Path], out var output, out var error);

        // This run's own token goes back before the serve is stopped, which is a request like any other.
        File.WriteAllText(file, thisRuns);
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(EngineError));
            Assert.That(error, Does.Contain("token").And.Contain(Unauthorized.ToString(CultureInfo.InvariantCulture)));
            Assert.That(output, Does.Contain("\"error\""));
        });
    }

    // A serve withdrawing the file at the moment a client opens it leaves the client an open that is denied
    // rather than one that fails to read (on Windows a file being unlinked is open to nobody). A name that
    // cannot be read is a world not being served, which is what the client is told: a stack trace out of the
    // verb would lose the run the client was driving.
    [Test]
    public void Call_WhereTheConnectionFileCannotBeRead_SaysNoWorldIsServed_AndExitsWithTheEngineCode()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_runs.Path, "20261215-180000-abc123")).FullName;

        // A folder of that name stands in for the real denial: reading it as a file is denied on every
        // platform these tests run on, and by the same exception.
        _ = Directory.CreateDirectory(Path.Combine(folder, ConnectionFile.Name));

        var exitCode = TheBinary(["call", "world:tick", "--run", folder], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(EngineError));
            Assert.That(error, Does.Contain("No world is being served").And.Contain(folder));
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

    // The whole point of an argument: one call puts the world where an agent wants to look at it.
    [Test]
    public void Call_OfRunTo_RunsTheServedWorldOnToTheTickItNames()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(ChunkedSum), Now);

        var exitCode = TheBinary(
            ["call", ServedMethods.RunTo.Name, "--tick", "3", "--runs", _runs.Path], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok), error);
            Assert.That(TheTickIn(output), Is.EqualTo(TickRunTo));
            Assert.That(TheTickOf(serving), Is.EqualTo(TickRunTo));
        });
    }

    // A method's arguments are checked here, not by the world: a call that cannot be answered is a mistake in
    // the command line, and the shell is told what the method takes rather than left with a refusal.
    [Test]
    public void Call_OfAMethodWithoutTheArgumentItTakes_PrintsItsUsageLineAndExitsWithTheUsageCode()
    {
        var exitCode = TheBinary(["call", ServedMethods.RunTo.Name], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain("--tick").And.Contain(Verbs.Call.Usage));
            Assert.That(output, Is.Empty);
        });
    }

    [Test]
    public void Call_OfAMethodWithAnArgumentItDoesNotTake_PrintsItsUsageLineAndExitsWithTheUsageCode()
    {
        var exitCode = TheBinary(
            ["call", ServedMethods.Tick.Name, "--tick", "3"], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain("--tick").And.Contain(Verbs.Call.Usage));
            Assert.That(output, Is.Empty);
        });
    }

    // A whole number is read before anything is connected to, so '--tick later' never reaches a world.
    [Test]
    public void Call_OfAMethodWithAnArgumentThatIsNotAWholeNumber_ExitsWithTheUsageCode()
    {
        var exitCode = TheBinary(
            ["call", ServedMethods.RunTo.Name, "--tick", "later"], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain("later"));
            Assert.That(output, Is.Empty);
        });
    }

    [Test]
    public void Call_WithNoMethod_ListsEveryMethodAServedWorldAnswersAndWhatEachTakes()
    {
        var exitCode = TheBinary(["call"], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok));
            Assert.That(error, Is.Empty);
            Assert.That(output, Does.Contain(ServedMethods.Step.Name).And.Contain(ServedMethods.Step.Means));
            Assert.That(output, Does.Contain(ServedMethods.Stop.Name).And.Contain(ServedMethods.Stop.Means));
        });
    }

    [Test]
    public void Call_WithNoMethodAndJson_ListsTheMethodsAsJson()
    {
        var exitCode = TheBinary(["call", "--json"], out var output, out var error);

        using var listed = JsonDocument.Parse(output);
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok));
            Assert.That(error, Is.Empty);
            Assert.That(TheNamesIn(listed), Is.EqualTo(ServedMethods.Names));
        });
    }

    /// <summary>
    /// The UI methods a game host showing a screen answers are in the shipped listing with the arguments
    /// each takes, so an agent reaching a hosted screen needs no list of its own
    /// (work/m5-ui-control/goal.md, <i>Over the control API</i>). Without this they would be methods only a
    /// client that already knew their names could ask for.
    /// </summary>
    [TestCase("ui:tree", "from,limit,fromRow,rowLimit")]
    [TestCase("ui:click", "widget")]
    [TestCase("ui:focus", "widget")]
    [TestCase("ui:navigate", "action")]
    [TestCase("ui:edit", "action")]
    [TestCase("ui:type", "widget,text")]
    [TestCase("ui:scroll", "widget,notches")]
    [TestCase("ui:sort", "widget,column")]
    public void Call_WithNoMethod_ListsTheScreenMethodsAGameHostAnswersAndWhatEachTakes(
        string method, string takes)
    {
        var exitCode = TheBinary(["call", "--json"], out var output, out var error);

        using var listed = JsonDocument.Parse(output);
        var named = listed.RootElement.GetProperty("methods").EnumerateArray()
            .Single(entry => string.Equals(entry.GetProperty("name").GetString(), method, StringComparison.Ordinal));
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok));
            Assert.That(error, Is.Empty);
            Assert.That(
                named.GetProperty("takes").EnumerateArray()
                    .Select(argument => argument.GetProperty("name").GetString()),
                Is.EqualTo(takes.Split(',')).AsCollection);
        });
    }

    // The list is this binary's own, so it is an answer whether or not a world is being served: a method it
    // does not name is a mistake in the command line and is said so before anything is connected to.
    [Test]
    public void Call_OfAMethodNoServedWorldAnswers_NamesTheMethodsThereAre_AndExitsWithTheUsageCode()
    {
        var exitCode = TheBinary(["call", "world:tock", "--runs", _runs.Path], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain("world:tock").And.Contain(ServedMethods.Tick.Name));
            Assert.That(output, Is.Empty);
        });
    }

    // Every name the list holds, asked of a world that is really being served: a listing is a promise, and
    // a method named here that the host does not answer would break it.
    [TestCaseSource(typeof(ServedMethods), nameof(ServedMethods.NamesAServedWorldAnswers))]
    public void Call_OfAMethodItLists_IsAnsweredByAServedWorld(string method)
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(
            scenarios.Write(FloorWorld),
            Now,
            new ModuleCatalog(() => new FloorModule(), () => new DispatchModule()));

        var exitCode = TheBinary([.. TheCallOf(method), "--runs", _runs.Path], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok), error);
            Assert.That(
                TheResultIn(output).TryGetProperty(WhatTheAnswerHolds.GetValueOrDefault(method, "tick"), out _),
                Is.True,
                output);
        });
    }

    // One value per argument any served method takes, so every method in the list can really be asked for
    // one. A method whose argument is not here fails the listing test rather than going untested.
    private static readonly Dictionary<string, string> AValueFor = new(StringComparer.Ordinal)
    {
        [ServedArguments.TickToRunTo.Name] = "1",
        [ServedArguments.StoreToDraw.Name] = FloorModule.Floor.ToString(),
        [ServedArguments.ColumnToDraw.Name] = "0",
        [ServedArguments.TunableToSet.Name] = "testmod:crates-a-tick",
        [ServedArguments.ValueTypeToSet.Name] = "whole",
        [ServedArguments.ValueToSet.Name] = "1",
        [ServedArguments.CommandToSubmit.Name] = "testmod:dispatch",
        [ServedArguments.PayloadToSubmit.Name] = "000000000100000000000000",

        // The one value the desk's store holds, which is a query to read and a value to watch alike; the
        // watch and the read name their argument the same, so one value here answers for both.
        [ServedArguments.StateToQuery.Name] = "testmod:desk/0/0",
        [ServedArguments.RowToStartAt.Name] = "0",
        [ServedArguments.RowsInThePage.Name] = "1",

        // A player setting of the engine's own that a run with no screen declares.
        [ServedArguments.SettingToWorkOn.Name] = "economicon:interface-scale",
    };

    // Where two methods name an argument the same and no one value answers for both, the value for that one
    // method: a tunable of this world holds 0 to 3, and the interface scale holds 50 to 300.
    private static readonly Dictionary<string, string> AValueForTheArgumentOf = new(StringComparer.Ordinal)
    {
        [$"{ServedMethods.SetSetting.Name} {ServedArguments.SettingValueToSet.Name}"] = "150",
    };

    // What the answer to a method must hold for it to count as answered. Most answer where the world now is,
    // so a method not named here answers the tick; the player settings are not the world's, so theirs answer
    // the setting or the listing instead (work/window-settings/progress.md, T7).
    private static readonly Dictionary<string, string> WhatTheAnswerHolds = new(StringComparer.Ordinal)
    {
        [ServedMethods.Settings.Name] = "settings",
        [ServedMethods.ReadSetting.Name] = "setting",
        [ServedMethods.SetSetting.Name] = "setting",
        [ServedMethods.ResetSetting.Name] = "setting",
    };

    // The world every listed method is asked for over: the stand-in mod's floor, the one scenario here with a
    // grid store, which a picture needs; and its dispatch desk, whose tunable and command type a set and a
    // submitted order need. The rest of the methods do not mind either.
    private const string FloorWorld = """
        {
          "formatVersion": 2,
          "name": "test:workshop-floor",
          "modules": [
            { "id": "testmod:workshop-floor", "version": "1.0.0" },
            { "id": "testmod:dispatch-desk", "version": "1.0.0" }
          ],
          "seed": 7,
          "ticks": 3
        }
        """;

    // The command line that asks for this method, with a value for each argument it declares.
    private static string[] TheCallOf(string method) =>
    [
        "call",
        method,
        .. ServedMethods.Named(method)!.Takes
            .SelectMany(argument => new[]
            {
                $"--{argument.Name}",
                AValueForTheArgumentOf.TryGetValue($"{method} {argument.Name}", out var only)
                    ? only
                    : AValueFor[argument.Name],
            }),
    ];

    // Far enough on that a call reaching the wrong tick cannot pass for the right one.
    private const int TickRunTo = 3;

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

    private static string?[] TheNamesIn(JsonDocument listed) =>
        [.. listed.RootElement.GetProperty("methods").EnumerateArray()
            .Select(method => method.GetProperty("name").GetString())];

    private static JsonElement TheResultIn(string response)
    {
        using var answer = JsonDocument.Parse(response);
        return answer.RootElement.GetProperty("result").Clone();
    }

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

// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What <c>econ run --json</c> prints: a short summary of the run, not the report. It says whether the run
/// passed, where its folder is and how many of everything there was, and its two lists - the claims that did
/// not hold and the engine errors - hold a page at most with the total beside them, so a scenario of a
/// thousand claims cannot fill a shell (.claude/rules/visibility.md, *Output is bounded*). The report in the
/// run folder is where every claim and every value in its own type is.
/// </summary>
public class RunSummaryTests
{
    private const int Ok = 0;
    private const int ScenarioFailed = 1;
    private const int EngineError = 3;

    // No scenario here splits its work, so each run is given the one thread that calls it (RunCommandTests
    // says why).
    private const string OneThread = "1";

    private const int Ticks = 6;

    private static readonly DateTimeOffset Now = new(2026, 12, 10, 20, 0, 0, TimeSpan.Zero);

    // A hash no run of this scenario reaches, so a claim about it never holds.
    private const string NoRunReachesThisHash = "0000000000000000";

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

    // The facts of a run that passed: what it ran, that it passed, the folder it left and the counts.
    [Test]
    public void Run_WithJson_SaysWhatRanThatItPassedWhereItsFolderIsAndTheCounts()
    {
        var exitCode = RunTheVerb(ScenarioOf(claims: ""), ModuleCatalog.OfTheEngine, out var output, out var error);

        var summary = JsonDocument.Parse(output).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(summary.GetProperty("scenario").GetString(), Is.EqualTo("test:summary"));
            Assert.That(summary.GetProperty("pass").GetBoolean(), Is.True);
            Assert.That(summary.GetProperty("folder").GetString(), Is.EqualTo(_runs.Runs()[0]));
            Assert.That(summary.GetProperty("runId").GetString(), Is.Not.Empty);
            Assert.That(summary.GetProperty("seed").GetUInt64(), Is.EqualTo(7));
            Assert.That(summary.GetProperty("ticksRun").GetInt64(), Is.EqualTo(Ticks));
            Assert.That(summary.GetProperty("ticks").GetInt32(), Is.EqualTo(Ticks));
            Assert.That(summary.GetProperty("systems").GetInt32(), Is.GreaterThan(0));
            Assert.That(summary.GetProperty("assertions").GetProperty("total").GetInt32(), Is.Zero);
            Assert.That(summary.GetProperty("errors").GetProperty("total").GetInt32(), Is.Zero);
        });
    }

    // A claim that did not hold is in the summary with the tick it was about and both values, as text: the
    // report beside it carries each value in its own type.
    [Test]
    public void Run_WithJson_AndAClaimThatDoesNotHold_ExitsOne_AndNamesTheClaimWithBothValues()
    {
        var exitCode = RunTheVerb(
            ScenarioOf(HashClaim(NoRunReachesThisHash, tick: 1)), ModuleCatalog.OfTheEngine, out var output, out _);

        var claims = JsonDocument.Parse(output).RootElement.GetProperty("assertions");
        var listed = claims.GetProperty("listed").EnumerateArray().Single();
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
            Assert.That((claims.GetProperty("total").GetInt32(), claims.GetProperty("failed").GetInt32()), Is.EqualTo((1, 1)));
            Assert.That(listed.GetProperty("select").GetString(), Is.EqualTo("hash"));
            Assert.That(listed.GetProperty("tick").GetInt64(), Is.EqualTo(1));
            Assert.That(listed.GetProperty("expected").GetString(), Is.EqualTo(NoRunReachesThisHash));
            Assert.That(listed.GetProperty("actual").GetString(), Is.Not.EqualTo(NoRunReachesThisHash));
        });
    }

    // Bounded: a page of the claims that did not hold, and how many there were in all.
    [Test]
    public void Run_WithJson_AndMoreFailedClaimsThanAPage_ListsAPageAndCountsThemAll()
    {
        const int PageSize = 2;
        const int Failures = 5;
        var claims = string.Join(
            ", ", Enumerable.Range(0, Failures).Select(tick => HashClaim(NoRunReachesThisHash, tick)));

        var exitCode = RunTheVerb(
            ScenarioOf(claims, $$"""{ "checkpointInterval": 1, "pageSize": {{PageSize}} }"""),
            ModuleCatalog.OfTheEngine, out var output, out _);

        var listed = JsonDocument.Parse(output).RootElement.GetProperty("assertions");
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
            Assert.That(listed.GetProperty("total").GetInt32(), Is.EqualTo(Failures));
            Assert.That(listed.GetProperty("failed").GetInt32(), Is.EqualTo(Failures));
            Assert.That(listed.GetProperty("listed").GetArrayLength(), Is.EqualTo(PageSize));
        });
    }

    // The page a scenario that says nothing about its size gets: twenty, the number the scenario format
    // documents. Written out rather than read from the engine's constant, so a change to one without the
    // other makes this red.
    [Test]
    public void Run_WithJson_AndAScenarioThatSetNoPageSize_ListsTheTwentyTheFormatDocuments()
    {
        const int Failures = 25;
        var claims = string.Join(", ", Enumerable.Repeat(HashClaim(NoRunReachesThisHash, tick: 1), Failures));

        var exitCode = RunTheVerb(ScenarioOf(claims), ModuleCatalog.OfTheEngine, out var output, out _);

        var listed = JsonDocument.Parse(output).RootElement.GetProperty("assertions");
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
            Assert.That(listed.GetProperty("total").GetInt32(), Is.EqualTo(Failures));
            Assert.That(listed.GetProperty("listed").GetArrayLength(), Is.EqualTo(20));
        });
    }

    // An engine error is in the summary with its tick, its system, that system's module and what it said.
    [Test]
    public void Run_WithJson_AndAnEngineError_ExitsThree_AndNamesTheTickTheSystemItsModuleAndTheMessage()
    {
        const int FailsAt = 3;

        var exitCode = RunTheVerb(
            ScenarioOf(claims: "", modules: $$"""{ "id": "{{ThrowingModule.Named}}", "version": "1.0.0" }"""),
            new ModuleCatalog(() => new ThrowingModule(FailsAt)), out var output, out _);

        var errors = JsonDocument.Parse(output).RootElement.GetProperty("errors");
        var listed = errors.GetProperty("listed").EnumerateArray().Single();
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(EngineError));
            Assert.That(JsonDocument.Parse(output).RootElement.GetProperty("pass").GetBoolean(), Is.False);
            Assert.That(errors.GetProperty("total").GetInt32(), Is.EqualTo(1));
            Assert.That(listed.GetProperty("tick").GetInt64(), Is.EqualTo(FailsAt));
            Assert.That(listed.GetProperty("system").GetString(), Is.EqualTo(ThrowingModule.SystemId));
            Assert.That(listed.GetProperty("module").GetString(), Is.EqualTo(ThrowingModule.Named));
            Assert.That(listed.GetProperty("message").GetString(), Is.EqualTo(ThrowingModule.Said));
        });
    }

    /// <summary>
    /// Without <c>--json</c> the same facts are printed for a person to read: what ran, whether it passed,
    /// the folder it left, how far it got and how many claims did not hold out of how many.
    /// </summary>
    [Test]
    public void Run_WithoutJson_SaysTheSameFactsAsTheJsonSummary()
    {
        var scenario = ScenarioOf(HashClaim(NoRunReachesThisHash, tick: 1));
        RunTheVerb(scenario, ModuleCatalog.OfTheEngine, out var asJson, out _);
        var summary = JsonDocument.Parse(asJson).RootElement;

        var exitCode = RunTheVerbPlainly(scenario, out var asText);

        var folderOfThePlainRun = _runs.Runs()
            .Single(folder => !string.Equals(folder, summary.GetProperty("folder").GetString(), StringComparison.Ordinal));
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
            Assert.That(asText, Does.Contain(summary.GetProperty("scenario").GetString()));
            Assert.That(asText, Does.Contain("Fail"));
            Assert.That(asText, Does.Contain(folderOfThePlainRun));
            Assert.That(asText, Does.Contain($"{Ticks} of {Ticks} ticks"));
            Assert.That(asText, Does.Contain("1 of 1 claims did not hold"));
        });
    }

    // One byte ends the line, as econ info --json ends its own.
    [Test]
    public void Run_WithJson_EndsItsLineWithTheOneByte()
    {
        RunTheVerb(ScenarioOf(claims: ""), ModuleCatalog.OfTheEngine, out var output, out _);

        Assert.That(output, Does.EndWith("}\n").And.Not.Contain("\r"));
    }

    // The bound itself, over as many errors as a run of many worlds will bring (T9): a page of them, and
    // how many there were in all. One econ run meets at most one engine error, because the tick it broke on
    // is the run's last.
    [Test]
    public void RunErrors_OfMoreErrorsThanAPage_ListsAPageAndCountsThemAll()
    {
        const int PageSize = 2;
        var met = Enumerable.Range(0, 5).Select(tick => new RunError(tick, "mod:system", "mod:mod", "broke")).ToArray();

        var summarised = RunErrors.Of(met, PageSize);

        Assert.That((summarised.Total, summarised.Listed.Count), Is.EqualTo((met.Length, PageSize)));
    }

    private static string HashClaim(string hash, int tick) => $$"""{ "hash": "{{hash}}", "tick": {{tick}} }""";

    private static string ScenarioOf(
        string claims,
        string settings = """{ "checkpointInterval": 2 }""",
        string modules = """{ "id": "diag:load", "version": "1.0.0" }""") =>
        $$"""
        {
          "formatVersion": 1,
          "name": "test:summary",
          "modules": [{{modules}}],
          "seed": 7,
          "ticks": {{Ticks}},
          "settings": {{settings}},
          "assertions": [{{claims}}]
        }
        """;

    private int RunTheVerb(string scenario, ModuleCatalog catalog, out string output, out string error) =>
        RunTheVerbWith(["--json"], scenario, catalog, out output, out error);

    // The same run without --json, which is what a person reading a shell gets.
    private int RunTheVerbPlainly(string scenario, out string output) =>
        RunTheVerbWith([], scenario, ModuleCatalog.OfTheEngine, out output, out _);

    private int RunTheVerbWith(
        string[] options, string scenario, ModuleCatalog catalog, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["run", _scenarios.Write(scenario), "--runs", _runs.Path, "--threads", OneThread, .. options],
            written, problems, new FakeClock(Now), catalog);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }
}

// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// The run option that watches state named in the query form: every change a system makes to watched state
/// goes into the run's log with its tick, its system and the values on both sides, the report counts them,
/// and the JSON answer gives a bounded page of them (goal.md, Approach 5). The mod's stockroom delivers
/// crates on one tick in three, so a watch on the first shelf's crates sees four changes over its ten ticks.
/// </summary>
public class RunWatchTests
{
    private const int Ok = 0;
    private const int UsageError = 2;
    private const string OneThread = "1";

    // How a watch change shows up in the run log: the category its lines carry.
    private const string TheCategoryField = "\"category\":\"watch\"";

    // What the scenario's own page size is (the stockroom scenario the mod ships), which is what a run's
    // listings are bounded by.
    private const int ThePageSize = 10;

    private const int TheChanges = 4;

    private static readonly DateTimeOffset Now = new(2026, 12, 12, 19, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    [Test]
    public void Run_WithAWatch_WritesEveryChangeToTheRunsLogWithItsTickAndItsSystem()
    {
        var exitCode = TheRun(["--watch", TheWatchedShelf], out _, out var error);

        var lines = TheWatchLines();
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(lines, Has.Length.EqualTo(TheChanges));
            Assert.That(
                lines.Select(line => line.GetProperty("tick").GetInt64()), Is.EqualTo(new long[] { 0, 3, 6, 9 }));
            Assert.That(
                lines.Select(line => line.GetProperty("system").GetString()),
                Is.All.EqualTo(StockroomModule.System.ToString()));
        });
    }

    [Test]
    public void Run_WithAWatch_WritesTheOldAndTheNewValueOfEachChange()
    {
        TheRun(["--watch", TheWatchedShelf], out _, out _);

        var messages = TheWatchLines().Select(line => line.GetProperty("message").GetString()!).ToArray();
        Assert.Multiple(() =>
        {
            // One crate onto the first shelf a delivery: 0 to 1, then 1 to 2, and so on.
            Assert.That(messages[0], Does.Contain("0").And.Contain("1").And.Contain(TheWatchedShelf));
            Assert.That(messages[^1], Does.Contain("3").And.Contain("4"));
        });
    }

    [Test]
    public void Run_WithAWatch_CountsTheChangesInTheReport()
    {
        TheRun(["--watch", TheWatchedShelf], out _, out _);

        var watches = TheReport().GetProperty("watches");
        Assert.Multiple(() =>
        {
            Assert.That(
                watches.GetProperty("set").EnumerateArray().Select(set => set.GetString()),
                Is.EqualTo(new[] { TheWatchedShelf }));
            Assert.That(watches.GetProperty("changes").GetInt64(), Is.EqualTo(TheChanges));
            Assert.That(watches.GetProperty("logged").GetInt64(), Is.EqualTo(TheChanges));
        });
    }

    [Test]
    public void Run_WithoutAWatch_NamesNoWatchesInTheReportOrTheJsonAnswer()
    {
        TheRun(["--json"], out var output, out _);

        Assert.Multiple(() =>
        {
            Assert.That(TheReport().GetProperty("watches").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(
                TheAnswer(output).GetProperty("watches").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    [Test]
    public void Run_WithAWatchAndJson_BoundsTheChangesWithATotalAndALimit()
    {
        TheRun(["--watch", TheWatchedShelf, "--json"], out var output, out _);

        var logged = TheAnswer(output).GetProperty("watches").GetProperty("logged");
        var first = logged.GetProperty("listed")[0];
        Assert.Multiple(() =>
        {
            Assert.That(logged.GetProperty("total").GetInt64(), Is.EqualTo(TheChanges));
            Assert.That(logged.GetProperty("skipped").GetInt64(), Is.Zero);
            Assert.That(logged.GetProperty("limit").GetInt32(), Is.EqualTo(ThePageSize));
            Assert.That(logged.GetProperty("listed").GetArrayLength(), Is.EqualTo(TheChanges));
            Assert.That(first.GetProperty("tick").GetInt64(), Is.Zero);
            Assert.That(
                first.GetProperty("system").GetString(), Is.EqualTo(StockroomModule.System.ToString()));
            Assert.That(first.GetProperty("watched").GetString(), Is.EqualTo(TheWatchedShelf));
            Assert.That(first.GetProperty("changed").GetString(), Is.EqualTo(TheWatchedShelf));
            Assert.That(first.GetProperty("was").GetString(), Is.EqualTo("0"));
            Assert.That(first.GetProperty("now").GetString(), Is.EqualTo("1"));
        });
    }

    // The way to ask for the next page, the same word the inspect verb takes (questions.md, A17).
    [Test]
    public void Run_WithAWatchAndFrom_GivesThePageThatStartsThere()
    {
        TheRun(["--watch", TheWatchedShelf, "--from", "2", "--json"], out var output, out _);

        var logged = TheAnswer(output).GetProperty("watches").GetProperty("logged");
        Assert.Multiple(() =>
        {
            Assert.That(logged.GetProperty("total").GetInt64(), Is.EqualTo(TheChanges));
            Assert.That(logged.GetProperty("skipped").GetInt64(), Is.EqualTo(2));
            Assert.That(logged.GetProperty("listed").GetArrayLength(), Is.EqualTo(2));
            Assert.That(logged.GetProperty("listed")[0].GetProperty("tick").GetInt64(), Is.EqualTo(6));
        });
    }

    [Test]
    public void Run_WithAWatchTheWorldDoesNotHave_RefusesTheRunAndSaysWhy()
    {
        var shelfTheStoreHasNot = StockroomModule.Stock + "/9/0";

        var exitCode = TheRun(["--watch", shelfTheStoreHasNot], out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain("cannot be watched"));
            Assert.That(error, Does.Contain(shelfTheStoreHasNot));
        });
    }

    [Test]
    public void Run_WithAWatchThatIsNotAQuery_RefusesTheCommandLine()
    {
        var exitCode = TheRun(["--watch", "not a query"], out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.StartWith("Usage: "));
        });
    }

    [Test]
    public void Run_WithTwoWatches_WatchesBothAndSaysSoInTheReport()
    {
        var theSecondShelf = StockroomModule.Stock + "/1/0";

        var exitCode = TheRun(["--watch", TheWatchedShelf, "--watch", theSecondShelf], out _, out var error);

        var watches = TheReport().GetProperty("watches");
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(
                watches.GetProperty("set").EnumerateArray().Select(set => set.GetString()),
                Is.EqualTo(new[] { TheWatchedShelf, theSecondShelf }));

            // Both shelves take crates on each of the four deliveries.
            Assert.That(watches.GetProperty("changes").GetInt64(), Is.EqualTo(TheChanges * 2));
        });
    }

    [Test]
    public void Run_WithAWatch_TellsAPersonEachChangeAndHowManyThereWere()
    {
        TheRun(["--watch", TheWatchedShelf], out var output, out _);

        Assert.Multiple(() =>
        {
            Assert.That(output, Does.Contain(TheWatchedShelf));
            Assert.That(output, Does.Contain("4 watch changes"));
        });
    }

    private static string TheWatchedShelf => StockroomModule.Stock + "/0/0";

    private static ModuleCatalog TheMod => new(() => new StockroomModule());

    private static string TheScenarioTheModShips =>
        Path.Combine(AppContext.BaseDirectory, "testmod", "scenarios", "stockroom.json");

    private static JsonElement TheAnswer(string output) => JsonDocument.Parse(output).RootElement;

    private string ThePathOf(string file) => Path.Combine(_runs.Runs()[0], file);

    private JsonElement TheReport() =>
        JsonDocument.Parse(File.ReadAllBytes(ThePathOf("report.json"))).RootElement;

    private JsonElement[] TheWatchLines() =>
    [
        .. File.ReadAllLines(ThePathOf("log.jsonl"))
            .Where(line => line.Contains(TheCategoryField, StringComparison.Ordinal))
            .Select(line => JsonDocument.Parse(line).RootElement),
    ];

    private int TheRun(string[] asked, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        string[] always = ["run", TheScenarioTheModShips, "--runs", _runs.Path, "--threads", OneThread];
        var exitCode = Program.Run([.. always, .. asked], written, problems, new FakeClock(Now), TheMod);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }
}

// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;
using static Economicon.Cli.Tests.WorkshopScenario;

namespace Economicon.Cli.Tests;

/// <summary>
/// A failed run as a tool reads it, following the JSON alone and never a path it knew beforehand: the folder
/// <c>econ run --json</c> names holds every file the run left, and the bundle that folder's report names
/// plays the failure back in one command (design section 9, visibility).
/// </summary>
public class FailedRunAsAToolReadsItTests
{
    // The run failed in a tick, which is what both the run and the playback of its bundle leave the shell.
    private const int ScenarioFailed = 1;

    // Hashed every tick, so the run records a checkpoint of every tick its bundled world played.
    private const string EveryTick = "\"checkpointInterval\": 1";

    // Neither the run nor the playback splits its work, so each is given the one thread that calls it.
    private const string OneThread = "1";

    // The files a run that failed and was asked for a trace leaves, in ordinal order of their names.
    private static readonly string[] EveryFileOfTheRun =
        ["commands.ecmd", "failure.ebun", "log.jsonl", "replay.erpl", "report.json", "trace.json"];

    private static readonly DateTimeOffset Now = new(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);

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
    /// The folder the run's own JSON names is the folder that holds the run: a tool that reads nothing but
    /// that field finds the report, the log, the commands, the replay, the trace it asked for and the
    /// bundle of the failure, and no file besides.
    /// </summary>
    [Test]
    public void RunJson_OfAFailedRunAskedForATrace_NamesTheFolderHoldingEveryFileTheRunLeft()
    {
        var exitCode = TheFailedRun(out var summary);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
            Assert.That(TheFilesIn(TheFolderOf(summary)), Is.EqualTo(EveryFileOfTheRun));
            Assert.That(summary.GetProperty("report").GetString(), Is.EqualTo("report.json"));
        });
    }

    /// <summary>
    /// One command reproduces the failure, with nothing to go on but the run's own JSON: the summary names
    /// the folder, the folder's report names the bundle, and playing that bundle back meets the very rule,
    /// tick and module the report recorded.
    /// </summary>
    [Test]
    public void Replay_OfTheBundleTheRunsOwnReportNames_MeetsTheFailureTheReportRecorded()
    {
        TheFailedRun(out var summary);
        var folder = TheFolderOf(summary);
        var report = TheReportIn(folder, summary);
        var broken = report.GetProperty("brokenRules")[0];

        var exitCode = TheReplayOf(
            Path.Combine(folder, report.GetProperty("bundle").GetProperty("file").GetString()!),
            out var reproduction);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
            Assert.That(reproduction.GetProperty("matched").GetBoolean(), Is.True);
            Assert.That(
                reproduction.GetProperty("rule").GetString(),
                Is.EqualTo(broken.GetProperty("invariant").GetString()));
            Assert.That(
                reproduction.GetProperty("tick").GetInt64(), Is.EqualTo(broken.GetProperty("tick").GetInt64()));
            Assert.That(
                reproduction.GetProperty("module").GetString(),
                Is.EqualTo(broken.GetProperty("module").GetString()));
            Assert.That(
                reproduction.GetProperty("runId").GetString(), Is.EqualTo(summary.GetProperty("runId").GetString()));
        });
    }

    private static string TheFolderOf(JsonElement summary) => summary.GetProperty("folder").GetString()!;

    private static string[] TheFilesIn(string folder) =>
        [.. Directory.GetFiles(folder).Select(Path.GetFileName).Order(StringComparer.Ordinal)!];

    private static JsonElement TheReportIn(string folder, JsonElement summary) =>
        JsonDocument.Parse(
            File.ReadAllBytes(Path.Combine(folder, summary.GetProperty("report").GetString()!))).RootElement;

    private int TheFailedRun(out JsonElement summary)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            [
                "run",
                _scenarios.Write(TheWorkshopScenario(settings: EveryTick)),
                "--runs",
                _runs.Path,
                "--threads",
                OneThread,
                "--json",
                "--trace",
            ],
            written,
            problems,
            new FakeClock(Now),
            TheCatalog(capacity: Capacity));
        summary = JsonDocument.Parse(written.ToString()).RootElement;
        return exitCode;
    }

    private static int TheReplayOf(string bundle, out JsonElement reproduction)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["replay", bundle, "--threads", OneThread, "--json"],
            written,
            problems,
            new FakeClock(Now),
            TheCatalog(capacity: Capacity));
        reproduction = JsonDocument.Parse(written.ToString()).RootElement;
        return exitCode;
    }
}

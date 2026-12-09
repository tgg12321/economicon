// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

public class DiagCommandTests
{
    // Design section 9: 0 ok, 2 usage error.
    private const int UsageError = 2;

    // The workload: ten ticks of the diag-load scenario (DiagLoadTests has what one tick is).
    private const int Ticks = 10;
    private const int LinesPerTick = 100;
    private const int ZonesPerTick = 1_000;

    // Beside it, the run's parallel part: a loop of 64 chunks a tick on the run's job scheduler, each chunk
    // one zone on whichever thread ran it.
    private const int ChunksPerTick = 64;
    private const string ChunkZone = "diag.parallel";

    // What a test that is not about threads runs on: the run then costs the same on any machine, and a
    // machine whose cores are all busy does not make it wait for a default's worth of threads to wake.
    private const string OneThread = "1";

    private static readonly DateTimeOffset Now = new(2026, 12, 6, 21, 5, 7, TimeSpan.Zero);

    // A workload that logs one line each tick and sets neither the log's tick nor its system.
    private static readonly DiagWorkload QuietMod = static (_, _, log) =>
    {
        var logger = log.CreateLogger("quietmod");
        return tick => logger.Write(LogLevel.Information, "Ran in tick {Tick}", tick);
    };

    private static IEnumerable<string> QuietModLines => Enumerable.Range(0, Ticks).Select(tick =>
        $$"""{"world":1,"tick":{{tick}},"system":"","level":"info","category":"quietmod","message":"Ran in tick {{tick}}"}""");

    [Test]
    public void Diag_WritesEveryLogLineAsOneJsonObjectWithWorldTickSystemLevelAndMessage()
    {
        using var runs = RunsFolder.Create();

        var exitCode = RunDiag(runs, out _);

        var lines = File.ReadAllText(Path.Combine(runs.Runs().Single(), "log.jsonl")).Split('\n');
        var objects = lines[..^1].Select(line => JsonDocument.Parse(line).RootElement).ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.Zero);
            Assert.That(lines[^1], Is.Empty);
            Assert.That(objects, Has.Length.EqualTo(Ticks * LinesPerTick));
            Assert.That(objects.Select(line => line.GetProperty("world").GetInt64()), Is.All.EqualTo(1));
            Assert.That(
                objects.Select(line => line.GetProperty("tick").GetInt64()).Distinct(),
                Is.EqualTo(Enumerable.Range(0, Ticks)));
            Assert.That(
                objects.Select(line => line.GetProperty("system").GetString()).Distinct(StringComparer.Ordinal),
                Is.EqualTo(Enumerable.Range(0, 10).Select(system => $"system{system}")));
            Assert.That(objects.Select(line => line.GetProperty("level").GetString()), Is.All.EqualTo("info"));
            Assert.That(objects[0].GetProperty("message").GetString(), Is.EqualTo("Step reached"));
            Assert.That(objects[^1].GetProperty("message").GetString(), Is.EqualTo("Step 90 of system9 done"));
        });
    }

    [Test]
    public void Diag_WritesTheWorkloadsSeriesWithASampleForEveryTick()
    {
        using var runs = RunsFolder.Create();

        RunDiag(runs, out _);

        using var metrics = JsonDocument.Parse(File.ReadAllText(Path.Combine(runs.Runs().Single(), "metrics.json")));
        var series = metrics.RootElement.GetProperty("series").EnumerateArray().ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(
                metrics.RootElement.GetProperty("ticks").EnumerateArray().Select(tick => tick.GetInt64()),
                Is.EqualTo(Enumerable.Range(0, Ticks)));
            Assert.That(series, Has.Length.EqualTo(100));
            Assert.That(series[0].GetProperty("name").GetString(), Is.EqualTo("diag:system0.series0"));
            Assert.That(
                series[0].GetProperty("values").EnumerateArray().Select(value => value.GetInt64()),
                Is.EqualTo(Enumerable.Repeat(10, Ticks)));
            Assert.That(series[^1].GetProperty("name").GetString(), Is.EqualTo("diag:system9.series9"));
            Assert.That(
                series[^1].GetProperty("values").EnumerateArray().Select(value => value.GetInt64()),
                Is.EqualTo(Enumerable.Repeat(99, Ticks)));
        });
    }

    [Test]
    public void Diag_WritesEveryZoneOfTheWorkloadAsAChromeTraceEvent()
    {
        using var runs = RunsFolder.Create();

        RunDiag(runs, out _);

        using var trace = JsonDocument.Parse(File.ReadAllText(Path.Combine(runs.Runs().Single(), "trace.json")));
        var events = trace.RootElement.GetProperty("traceEvents").EnumerateArray().ToArray();
        var ofTheBuiltInLoad = events.Where(zone => !zone.GetProperty("name").ValueEquals(ChunkZone)).ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(events, Has.Length.EqualTo(Ticks * (ZonesPerTick + ChunksPerTick)));
            Assert.That(events.Select(zone => zone.GetProperty("ph").GetString()), Is.All.EqualTo("X"));
            Assert.That(ofTheBuiltInLoad, Has.Length.EqualTo(Ticks * ZonesPerTick));
            Assert.That(ofTheBuiltInLoad[0].GetProperty("name").GetString(), Is.EqualTo("system0"));
            Assert.That(ofTheBuiltInLoad[^1].GetProperty("name").GetString(), Is.EqualTo("system9"));
            Assert.That(ofTheBuiltInLoad.Select(zone => zone.GetProperty("tid").GetInt32()), Is.All.EqualTo(1));

            // The fake clock is read when a zone opens and when it closes, a microsecond apart.
            Assert.That(events[1].GetProperty("ts").GetDecimal(), Is.EqualTo(2));
            Assert.That(events[1].GetProperty("dur").GetDecimal(), Is.EqualTo(1));
        });
    }

    // Every thread of the run's scheduler runs a chunk in the first tick, so each has zones in the trace
    // however busy the machine is, on a track of its own: the calling thread's is 1, the workers' follow.
    // With more threads than a tick has chunks, as many threads as there are chunks are sure to.
    [TestCase(1)]
    [TestCase(4)]
    [TestCase(70, Category = "Slow")] // 40 ms on free cores, 2 s when other work holds them all.
    public void Diag_OnAGivenNumberOfThreads_WritesAZoneForEveryChunk_EachThreadsUnderATidOfItsOwn(int threads)
    {
        using var runs = RunsFolder.Create();

        RunDiag(runs, out _, threads.ToString(CultureInfo.InvariantCulture));

        var tids = TidsOfTheChunkZones(runs);
        Assert.Multiple(() =>
        {
            Assert.That(tids, Has.Length.EqualTo(Ticks * ChunksPerTick));
            Assert.That(tids, Is.All.InRange(1, threads));
            Assert.That(tids.Distinct().Count(), Is.InRange(int.Min(threads, ChunksPerTick), threads));
        });
    }

    [Test]
    [Category("Slow")] // 25 ms on free cores; 0.8 s on this PC's default of 15 threads when other work holds them.
    public void Diag_ToldNoThreadCount_RunsItsChunksOnTheDefaultNumberOfThreads()
    {
        using var runs = RunsFolder.Create();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(["diag", "--runs", runs.Path], output, error, new FakeClock(Now));

        var tids = TidsOfTheChunkZones(runs);
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error.ToString()), Is.EqualTo((0, string.Empty)));
            Assert.That(tids, Is.All.InRange(1, JobThreads.Default));
            Assert.That(
                tids.Distinct().Count(), Is.InRange(int.Min(JobThreads.Default, ChunksPerTick), JobThreads.Default));
        });
    }

    // The mod's part of a tick comes before the built-in load's, so a tick or a system left over from the
    // built-in load would be the tick before and its last system.
    [Test]
    public void Diag_WithAWorkloadThatSetsNoLogContext_WritesItsLinesWithTheRunningTickAndNoSystem()
    {
        using var runs = RunsFolder.Create();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["diag", "--runs", runs.Path, "--threads", OneThread],
            output,
            error,
            new FakeClock(Now),
            QuietMod);

        var lines = File.ReadAllText(Path.Combine(runs.Runs().Single(), "log.jsonl")).Split('\n');
        Assert.That((exitCode, error.ToString()), Is.EqualTo((0, string.Empty)));
        Assert.That(lines.Where(line => line.Contains("quietmod", StringComparison.Ordinal)), Is.EqualTo(QuietModLines));
    }

    // The system is cleared before each workload's part of a tick: cleared once per tick, the second workload's
    // lines would carry the system the first one named.
    [Test]
    public void Diag_WithAWorkloadAfterOneThatNamedItsSystem_WritesItsLinesWithTheRunningTickAndNoSystem()
    {
        using var runs = RunsFolder.Create();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["diag", "--runs", runs.Path, "--threads", OneThread],
            output,
            error,
            new FakeClock(Now),
            static (_, _, log) =>
            {
                var logger = log.CreateLogger("loudmod");
                return tick =>
                {
                    log.System = "loud";
                    logger.Write(LogLevel.Information, "Ran in tick {Tick}", tick);
                };
            },
            QuietMod);

        var lines = File.ReadAllText(Path.Combine(runs.Runs().Single(), "log.jsonl")).Split('\n');
        Assert.That((exitCode, error.ToString()), Is.EqualTo((0, string.Empty)));
        Assert.That(
            lines.Where(line => line.Contains("loudmod", StringComparison.Ordinal)),
            Has.Exactly(Ticks).Contains("\"system\":\"loud\""));
        Assert.That(lines.Where(line => line.Contains("quietmod", StringComparison.Ordinal)), Is.EqualTo(QuietModLines));
    }

    [TestCase("--json", "--runs", "<folder>", "--threads", OneThread)]
    [TestCase("--threads", OneThread, "--runs", "<folder>", "--json")]
    public void DiagJson_ExitsZero_AndPrintsOneJsonObjectWithTheRunIdAndThePathsOfTheThreeFiles(params string[] options)
    {
        using var runs = RunsFolder.Create();
        using var output = new StringWriter();
        using var error = new StringWriter();
        string[] args = ["diag", .. options.Select(option => option.Replace("<folder>", runs.Path, StringComparison.Ordinal))];

        var exitCode = Program.Run(args, output, error, new FakeClock(Now));

        var run = runs.Runs().Single();
        var lines = output.ToString().Split(output.NewLine);
        using var summary = JsonDocument.Parse(lines[0]);
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.Zero);
            Assert.That(error.ToString(), Is.Empty);
            Assert.That(lines, Has.Length.EqualTo(2));
            Assert.That(lines[1], Is.Empty);
            Assert.That(Path.GetFileName(run), Does.Match("^20261206-210507-[0-9a-f]{6}$"));
            Assert.That(
                summary.RootElement.EnumerateObject().Select(field => (field.Name, field.Value.GetString())),
                Is.EqualTo(new[]
                {
                    ("runId", Path.GetFileName(run)),
                    ("log", Path.Combine(run, "log.jsonl")),
                    ("metrics", Path.Combine(run, "metrics.json")),
                    ("trace", Path.Combine(run, "trace.json")),
                }));
            Assert.That(Directory.GetFiles(run), Has.Length.EqualTo(3));
        });
    }

    [Test]
    public void Diag_WithoutJson_ExitsZero_AndWritesTextForAPersonNamingTheRunFolder()
    {
        using var runs = RunsFolder.Create();

        var exitCode = RunDiag(runs, out var output);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.Zero);
            Assert.That(output, Does.Contain(runs.Runs().Single()).And.Not.Contain("{"));
        });
    }

    [Test]
    public void Diag_TwoRunsInTheSameSecond_AreWrittenSideBySide()
    {
        using var runs = RunsFolder.Create();

        RunDiag(runs, out _);
        RunDiag(runs, out _);

        Assert.That(runs.Runs(), Has.Length.EqualTo(2));
        Assert.That(runs.Runs().SelectMany(Directory.GetFiles).ToArray(), Has.Length.EqualTo(6));
    }

    // The first run's clock stands in an earlier year and counts microseconds from zero; the second run reads
    // the real one. Neither the date nor a timestamp is the same in both, so whatever a run takes from the
    // clock has to stay out of these two files. trace.json holds measured times and is not compared.
    [TestCase("log.jsonl")]
    [TestCase("metrics.json")]
    public void Diag_RunTwiceWithTheSameArguments_WritesTheSameBytes(string file)
    {
        using var runs = RunsFolder.Create();
        using var output = new StringWriter();
        using var error = new StringWriter();
        string[] args = ["diag", "--runs", runs.Path, "--threads", OneThread];

        Program.Run(args, output, error, new FakeClock(Now.AddYears(-1)));
        Program.Run(args, output, error);

        var written = runs.Runs().Select(run => File.ReadAllBytes(Path.Combine(run, file))).ToArray();
        Assert.That(written, Has.Length.EqualTo(2));
        Assert.That(written[1], Is.EqualTo(written[0]));
    }

    // A line end that follows the OS would make the files differ between Windows and the other two.
    [TestCase("log.jsonl")]
    [TestCase("metrics.json")]
    public void Diag_WritesNoCarriageReturn(string file)
    {
        using var runs = RunsFolder.Create();

        RunDiag(runs, out _);

        var written = File.ReadAllBytes(Path.Combine(runs.Runs().Single(), file));
        Assert.That(Array.IndexOf(written, (byte)'\r'), Is.EqualTo(-1), "the index of the first carriage return");
    }

    [TestCase("--jsno")]
    [TestCase("--json", "extra")]
    [TestCase("--runs")]
    [TestCase("--threads")]
    [TestCase("--threads", "0")]
    [TestCase("--threads", "-1")]
    [TestCase("--threads", "many")]
    public void Diag_WithAnArgumentItDoesNotKnow_ExitsTwo_NamesIt_AndRunsNothing(params string[] unknown)
    {
        using var runs = RunsFolder.Create();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(["diag", "--runs", runs.Path, .. unknown], output, error, new FakeClock(Now));

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(
                error.ToString(),
                Does.StartWith("Usage: econ diag [--json] [--runs <folder>] [--threads <count>]. Got: econ diag ").And.Contain(unknown[^1]));
            Assert.That(output.ToString(), Is.Empty);
            Assert.That(runs.Runs(), Is.Empty);
        });
    }

    [Test]
    public void UnknownVerb_ListsTheCommands()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        Program.Run(["frobnicate"], output, error);

        Assert.That(error.ToString(), Is.EqualTo("Unknown command 'frobnicate'. Commands: bench, diag, info" + error.NewLine));
    }

    private static int[] TidsOfTheChunkZones(RunsFolder runs)
    {
        using var trace = JsonDocument.Parse(File.ReadAllText(Path.Combine(runs.Runs().Single(), "trace.json")));
        return
        [
            .. trace.RootElement.GetProperty("traceEvents").EnumerateArray()
                .Where(zone => zone.GetProperty("name").ValueEquals(ChunkZone))
                .Select(zone => zone.GetProperty("tid").GetInt32()),
        ];
    }

    private static int RunDiag(RunsFolder runs, out string output, string threads = OneThread)
    {
        using var written = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(
            ["diag", "--runs", runs.Path, "--threads", threads], written, error, new FakeClock(Now));
        output = written.ToString();
        Assert.That(error.ToString(), Is.Empty);
        return exitCode;
    }
}

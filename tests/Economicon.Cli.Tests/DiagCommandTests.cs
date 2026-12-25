// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Core;
using Economicon.Sim;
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
    private const int ZonesPerTick = DiagWorld.ZonesPerTick;

    // Where the load's first zones come among a tick's: the tick's first zone is the world's around the
    // engine's command step, which every world runs before any module's system.
    private const int FirstStep = 1;
    private const int FirstSystem = FirstStep + DiagWorld.StepsPerSystem;

    // Beside it, the run's parallel part: a loop of 64 chunks a tick on the run's job scheduler, each chunk
    // one zone on whichever thread ran it.
    private const int ChunksPerTick = 64;
    private const string ChunkZone = "diag.parallel";

    // What a test that is not about threads runs on: the run then costs the same on any machine, and a
    // machine whose cores are all busy does not make it wait for a default's worth of threads to wake.
    private const string OneThread = "1";

    private static readonly DateTimeOffset Now = new(2026, 12, 6, 21, 5, 7, TimeSpan.Zero);

    // The lines the quiet mod's system writes: the world names its system, so it carries that ID without the
    // mod setting anything.
    private static IEnumerable<string> QuietModLines => Enumerable.Range(0, Ticks).Select(tick =>
        $$"""{"world":1,"tick":{{tick}},"system":"{{QuietMod.SystemId}}","entity":"","level":"info","category":"{{QuietMod.Category}}","message":"Ran in tick {{tick}}"}""");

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
                Is.EqualTo(Enumerable.Range(0, 10).Select(system => $"diag:system{system}")));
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
            Assert.That(series, Has.Length.EqualTo(100 + DiagWorld.EngineSeries.Length));
            Assert.That(series[0].GetProperty("name").GetString(), Is.EqualTo("diag:system0.series0"));
            Assert.That(
                series[0].GetProperty("values").EnumerateArray().Select(value => value.GetInt64()),
                Is.EqualTo(Enumerable.Repeat(10, Ticks)));
            var last = series[^(DiagWorld.EngineSeries.Length + 1)];
            Assert.That(last.GetProperty("name").GetString(), Is.EqualTo("diag:system9.series9"));
            Assert.That(
                last.GetProperty("values").EnumerateArray().Select(value => value.GetInt64()),
                Is.EqualTo(Enumerable.Repeat(99, Ticks)));

            // The engine's own two, which the load gives nothing: no world of the load takes a command.
            Assert.That(
                series[^DiagWorld.EngineSeries.Length..].Select(each => each.GetProperty("name").GetString()),
                Is.EqualTo(DiagWorld.EngineSeries));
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
            Assert.That(ofTheBuiltInLoad.Select(zone => zone.GetProperty("tid").GetInt32()), Is.All.EqualTo(1));

            // A zone is written when it closes, so the load's hundred steps come before the world's zone
            // around the system they belong to. The run's last zones are its parallel part's, after the
            // world's last tick, so the world's last is read from the built-in load's own.
            Assert.That(events[FirstStep].GetProperty("name").GetString(), Is.EqualTo("system0"));
            Assert.That(events[FirstSystem].GetProperty("name").GetString(), Is.EqualTo("diag:system0"));
            Assert.That(ofTheBuiltInLoad[^1].GetProperty("name").GetString(), Is.EqualTo("diag:system9"));

            // The fake clock is read when a zone opens and when it closes, a microsecond apart. The tick's
            // first readings are the world's own: the boundary its timing starts from, the opening and the
            // closing of its zone around the command step, and the boundary that ends that step.
            Assert.That(events[0].GetProperty("name").GetString(), Is.EqualTo(DiagWorld.CommandStep));
            Assert.That(events[0].GetProperty("ts").GetDecimal(), Is.EqualTo(1));
            Assert.That(events[0].GetProperty("dur").GetDecimal(), Is.EqualTo(1));

            // Then the opening of its zone around the load's first system, and that system's first step.
            Assert.That(events[FirstStep].GetProperty("ts").GetDecimal(), Is.EqualTo(5));
            Assert.That(events[FirstStep].GetProperty("dur").GetDecimal(), Is.EqualTo(1));

            // The world's zone around a system holds every step zone of that system: opened at the tick's
            // fifth reading and closed after the two hundred readings its hundred steps take.
            Assert.That(events[FirstSystem].GetProperty("ts").GetDecimal(), Is.EqualTo(4));
            Assert.That(
                events[FirstSystem].GetProperty("dur").GetDecimal(),
                Is.EqualTo((2 * DiagWorld.StepsPerSystem) + 1));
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

    // The mod's module sets nothing on the log: the world does, so a tick or a system left over from the
    // built-in load would be the tick before and one of its systems.
    [Test]
    public void Diag_WithAModThatSetsNoLogContext_WritesItsLinesWithTheRunningTickAndItsOwnSystem()
    {
        using var runs = RunsFolder.Create();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["diag", "--runs", runs.Path, "--threads", OneThread],
            output,
            error,
            new FakeClock(Now),
            new QuietMod());

        var lines = File.ReadAllText(Path.Combine(runs.Runs().Single(), "log.jsonl")).Split('\n');
        Assert.That((exitCode, error.ToString()), Is.EqualTo((0, string.Empty)));
        Assert.That(lines.Where(line => line.Contains(QuietMod.Category, StringComparison.Ordinal)), Is.EqualTo(QuietModLines));
    }

    // The world sets the system before each one runs: set once a tick, the lines of the system after one that
    // named its own would carry that name.
    [Test]
    public void Diag_WithAModAfterOneThatNamedItsOwnSystem_WritesItsLinesWithItsOwnSystem()
    {
        using var runs = RunsFolder.Create();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["diag", "--runs", runs.Path, "--threads", OneThread],
            output,
            error,
            new FakeClock(Now),
            new LoudMod(),
            new QuietMod());

        var lines = File.ReadAllText(Path.Combine(runs.Runs().Single(), "log.jsonl")).Split('\n');
        Assert.That((exitCode, error.ToString()), Is.EqualTo((0, string.Empty)));
        Assert.That(
            lines.Where(line => line.Contains(LoudMod.Category, StringComparison.Ordinal)),
            Has.Exactly(Ticks).Contains($"\"system\":\"{LoudMod.NameItSetsItself}\""));
        Assert.That(lines.Where(line => line.Contains(QuietMod.Category, StringComparison.Ordinal)), Is.EqualTo(QuietModLines));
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
                Does.StartWith("Usage: econ diag [--json] [--reports <folder>] [--runs <folder>] [--threads <count>]. Got: econ diag ").And.Contain(unknown[^1]));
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

        // The verbs it names are the table's own, which is what help lists: a verb added to one is in both
        // (HelpCommandTests holds that the two are the same list).
        Assert.That(
            error.ToString(),
            Is.EqualTo($"Unknown command 'frobnicate'. Commands: {Verbs.Names}{error.NewLine}"));
    }

    /// <summary>
    /// A mod's module: one system that writes a line a tick through the world's log and touches nothing the
    /// world sets. Its phase puts it before the engine's load, as a mod handed to the verb used to run.
    /// </summary>
    private sealed class QuietMod : IModule
    {
        internal const string SystemId = "quietmod:writer";
        internal const string Category = "quietmod";

        public NamespacedId Id { get; } = new("quietmod:mod");

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void Register(ModuleBuilder builder) =>
            builder.AddSystem(new SystemDeclaration(
                new NamespacedId(SystemId), SystemPhase.PreUpdate, new Writer(builder.Log.CreateLogger(Category))));

        private sealed class Writer(JsonLinesLogger logger) : ISystem
        {
            public void Run(in SystemContext context) =>
                logger.Write(LogLevel.Information, "Ran in tick {Tick}", context.Tick);
        }
    }

    /// <summary>
    /// A mod's module whose system names itself on the log, as a mod that wants its own word in the field may.
    /// Its ID sorts before the quiet mod's, so it runs first in the same phase.
    /// </summary>
    private sealed class LoudMod : IModule
    {
        internal const string NameItSetsItself = "loud";
        internal const string Category = "loudmod";

        public NamespacedId Id { get; } = new("loudmod:mod");

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void Register(ModuleBuilder builder) =>
            builder.AddSystem(new SystemDeclaration(
                new NamespacedId("loudmod:writer"),
                SystemPhase.PreUpdate,
                new Writer(builder.Log, builder.Log.CreateLogger(Category))));

        private sealed class Writer(JsonLinesLog log, JsonLinesLogger logger) : ISystem
        {
            public void Run(in SystemContext context)
            {
                log.System = NameItSetsItself;
                logger.Write(LogLevel.Information, "Ran in tick {Tick}", context.Tick);
            }
        }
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

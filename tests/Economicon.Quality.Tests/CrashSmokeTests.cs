// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// A real process that fails on purpose, one kind of thread per run
/// (<see cref="Economicon.CrashSmoke.Program"/>). Only here does an unhandled error reach the top of a
/// thread in a process of its own, so only here is it seen that the process leaves a report, says where it
/// left it, ends with an engine error's code, and never hands the failure to the runtime - which on Windows
/// would put up a window nobody is there to close.
/// </summary>
public class CrashSmokeTests
{
    /// <summary>The code the guard leaves for the shell: an engine error (design section 9).</summary>
    private const int EngineError = 3;

    private const int Ok = 0;

    private const string Manifest = "crash.json";

    /// <summary>A run does no work at all; half a minute means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromSeconds(30));

    // Beside these tests because the project references Economicon.CrashSmoke, so it is the one the solution
    // build produced in this configuration. Started through dotnet, as EconProcessTests starts econ.
    private static readonly string CrashSmoke =
        Path.Combine(AppContext.BaseDirectory, "Economicon.CrashSmoke.dll");

    /// <summary>The tick the program advances to before it fails, so a report of 0 is not a pass.</summary>
    private const int TickReached = 7;

    /// <summary>What the program raises on the frame thread, which its report and its error output hold.</summary>
    private const string TheFrameThreadsError = "The till would not open on the frame thread.";

    private string _reports = string.Empty;

    [SetUp]
    public void MakeAReportsFolder() =>
        _reports = Directory.CreateTempSubdirectory("economicon-crash-smoke-").FullName;

    [TearDown]
    public void RemoveTheReportsFolder() => Directory.Delete(_reports, recursive: true);

    [TestCase("frame", "frame")]
    [TestCase("simulation", "simulation")]
    [TestCase("job-worker", "job worker")]
    [TestCase("background", "background task")]
    public async Task Run_FailingOnAThread_LeavesOneReportNamingThatThreadAndTheTick(string where, string thread)
    {
        var run = await RunAsync(where);

        var report = TheOneReportLeftBehind();
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(EngineError));
            Assert.That(report.GetProperty("thread").GetString(), Is.EqualTo(thread));
            Assert.That(report.GetProperty("tick").GetInt64(), Is.EqualTo(TickReached));
            Assert.That(report.GetProperty("error").GetProperty("message").GetString(), Does.Contain(thread));
        });
    }

    // The runtime's own report of an unhandled error is a line on standard error and, on Windows, a window:
    // the guard has to have written the report and ended the process before the error ever got that far.
    [TestCase("frame")]
    [TestCase("simulation")]
    [TestCase("job-worker")]
    [TestCase("background")]
    public async Task Run_FailingOnAThread_SaysWhereTheReportIs_AndNeverHandsTheErrorToTheRuntime(string where)
    {
        var run = await RunAsync(where);

        Assert.Multiple(() =>
        {
            Assert.That(run.StandardError, Does.Contain(TheOneReportFolder()));
            Assert.That(run.StandardError, Does.Not.Contain("Unhandled exception"));
            Assert.That(run.StandardOutput, Is.Empty);
        });
    }

    // What a tool reads first: the shape of the file, the engine that wrote it and the version of the game
    // that was running. A real crashed process is the only place the whole way from what a run publishes to
    // what its report holds is seen; the program has loaded no content, so the pack list is there and empty
    // rather than missing.
    [Test]
    public async Task Run_FailingOnAThread_LeavesAReportSayingWhichShapeItIsAndWhichEngineWroteIt()
    {
        await RunAsync("frame");

        var report = TheOneReportLeftBehind();
        var engine = report.GetProperty("engine");
        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("formatVersion").GetInt32(), Is.Positive);
            Assert.That(engine.GetProperty("name").GetString(), Is.EqualTo(Economicon.Core.EngineInfo.Name));
            Assert.That(
                engine.GetProperty("simulationVersion").GetInt32(),
                Is.EqualTo(Economicon.Core.EngineInfo.SimulationVersion));
            Assert.That(report.GetProperty("packs").GetArrayLength(), Is.Zero);
            Assert.That(
                report.GetProperty("game").GetString(),
                Is.EqualTo(Economicon.CrashSmoke.Program.VersionOfThisProgram));
        });
    }

    /// <summary>
    /// The run's own log reaches its report from memory: this program's log writes to nowhere at all, so a
    /// report that holds the ticks it ran took them from the ring and not from a file on disk.
    /// </summary>
    [Test]
    public async Task Run_FailingAfterSomeTicks_LeavesTheRunsOwnRecentLogBesideTheManifest()
    {
        var run = await RunAsync("simulation");

        var folder = TheOneReportFolder();
        var kept = TheOneReportLeftBehind().GetProperty("recentLog");
        var lines = File.ReadAllLines(Path.Combine(folder, kept.GetProperty("file").GetString()!));
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(EngineError));
            Assert.That(lines, Has.Length.EqualTo(TickReached));
            Assert.That(TheTickOf(lines[0]), Is.EqualTo(1));
            Assert.That(TheTickOf(lines[^1]), Is.EqualTo(TickReached));
            Assert.That(kept.GetProperty("firstLine").GetInt64(), Is.EqualTo(1));
            Assert.That(kept.GetProperty("lastLine").GetInt64(), Is.EqualTo(TickReached));
            Assert.That(kept.GetProperty("linesNotKept").GetInt64(), Is.Zero);
        });
    }

    /// <summary>
    /// A report from a real process names the machine it was on. This program draws nothing, so its graphics
    /// device and driver are not known, which is what a run that never made one must leave behind.
    /// </summary>
    [Test]
    public async Task Run_FailingOnAThread_LeavesAReportNamingTheMachineItRanOn()
    {
        var run = await RunAsync("frame");

        var machine = TheOneReportLeftBehind().GetProperty("machine");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(EngineError));
            Assert.That(machine.GetProperty("system").GetString(), Is.Not.Null.And.Not.Empty);
            Assert.That(machine.GetProperty("processor").GetString(), Does.Contain("logical processors"));
            Assert.That(machine.GetProperty("memory").GetString(), Does.Match(@"^[0-9,]+ MiB .+"));
            Assert.That(machine.GetProperty("graphicsDevice").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(machine.GetProperty("graphicsDriver").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    /// <summary>
    /// The way back a report offers is a save of a world that was still well. This run says it wrote one
    /// before its world faulted and another after, and only the first may be the way back (goal.md).
    /// </summary>
    [Test]
    public async Task Run_ThatSavedBeforeAndAfterItsWorldFaulted_NamesOnlyTheSaveFromBeforeAsTheWayBack()
    {
        var run = await RunAsync("frame");

        var reported = TheOneReportLeftBehind().GetProperty("lastGoodSave").GetString();
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(EngineError));
            Assert.That(reported, Is.EqualTo(Economicon.CrashSmoke.Program.GoodSave));
            Assert.That(reported, Is.Not.EqualTo(Economicon.CrashSmoke.Program.SaveOfTheBrokenState));
        });
    }

    // A failure the engine catches where it happens - a refused command, a load that failed - is not a crash.
    // Reporting one would bury the reports that matter and end a run that was never in trouble.
    [Test]
    public async Task Run_HandlingItsOwnFailure_LeavesNoReportAndKeepsTheExitCodeItHad()
    {
        var run = await RunAsync("handled");

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok));
            Assert.That(Directory.GetFileSystemEntries(_reports), Is.Empty);
            Assert.That(run.StandardError, Is.Empty);
        });
    }

    [Test]
    public async Task Run_AskedToFailSomewhereThereIsNoThread_SaysSoAndLeavesNoReport()
    {
        var run = await RunAsync("the-cellar");

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(2));
            Assert.That(
                run.StandardError, Does.Contain("the-cellar").And.Contain(Economicon.CrashSmoke.Program.Usage));
            Assert.That(Directory.GetFileSystemEntries(_reports), Is.Empty);
        });
    }

    /// <summary>
    /// The error itself reaches the error output, and not only the folder the report went in: a run that
    /// could not write a report at all must still say what brought it down (goal.md).
    /// </summary>
    [Test]
    public async Task Run_FailingOnAThread_PutsTheErrorItselfOnTheErrorOutput()
    {
        var run = await RunAsync("frame");

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(EngineError));
            Assert.That(run.StandardError, Does.Contain(TheFrameThreadsError));
        });
    }

    /// <summary>
    /// A folder no report can be written in - here a file where the folder should be, which is a refusal
    /// every system gives the same way. Failing to report must not hide the error or change the code a run
    /// ends with, and must not hand the failure to the runtime (goal.md).
    /// </summary>
    [Test]
    public async Task Run_WithNowhereToWriteAReport_StillLeavesTheErrorAndTheEngineErrorCode()
    {
        var run = await RunAsync("frame", AFileWhereTheReportsFolderShouldBe());

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(EngineError));
            Assert.That(run.StandardError, Does.Contain(TheFrameThreadsError));
            Assert.That(run.StandardError, Does.Not.Contain("Unhandled exception"));
            Assert.That(Directory.GetDirectories(_reports), Is.Empty);
        });
    }

    /// <summary>
    /// The same crash twice, once with a folder it can write its report in and once without: what the run
    /// says about the error and the code it ends with are the same either way, and only the line about the
    /// report differs (goal.md).
    /// </summary>
    [Test]
    public async Task Run_CrashingTheSameWayWithAndWithoutAReport_EndsWithTheSameErrorAndTheSameCode()
    {
        var nowhere = AFileWhereTheReportsFolderShouldBe();

        var reported = await RunAsync("frame");
        var refused = await RunAsync("frame", nowhere);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(reported.ExitCode));
            Assert.That(TheErrorTextOf(refused), Is.EqualTo(TheErrorTextOf(reported)));
            Assert.That(TheErrorTextOf(refused), Does.Contain(TheFrameThreadsError));
        });
    }

    // Everything a run says before it says what became of its report: the error itself, which must not
    // depend on whether there was anywhere to write a report.
    private static string TheErrorTextOf(CommandResult run) =>
        string.Join(
            '\n',
            run.StandardError.ReplaceLineEndings("\n").Split('\n').TakeWhile(line => !line.StartsWith(
                "Its report", StringComparison.Ordinal) && !line.StartsWith("No report", StringComparison.Ordinal)));

    private string AFileWhereTheReportsFolderShouldBe()
    {
        var path = Path.Combine(_reports, "not-a-folder");
        File.WriteAllText(path, "a file stands where the reports folder would go");
        return path;
    }

    private static long TheTickOf(string line)
    {
        using var parsed = JsonDocument.Parse(line);
        return parsed.RootElement.GetProperty("tick").GetInt64();
    }

    private Task<CommandResult> RunAsync(string where) => RunAsync(where, _reports);

    private static Task<CommandResult> RunAsync(string where, string reports) =>
        Command.RunAsync(AppContext.BaseDirectory, RunTimeout, "dotnet", CrashSmoke, where, "--reports", reports);

    private string TheOneReportFolder()
    {
        var folders = Directory.GetDirectories(_reports);
        Assert.That(folders, Has.Length.EqualTo(1), "one crash, one report folder");
        return folders[0];
    }

    // The manifest at the top of the report folder. Named here because a report now holds the run's evidence
    // beside it; that this is the name the engine writes it under is checked in Economicon.Reports.Tests,
    // which can see the engine's own constant.
    private JsonElement TheOneReportLeftBehind() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(TheOneReportFolder(), Manifest))).RootElement;
}

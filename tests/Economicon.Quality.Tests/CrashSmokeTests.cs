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

    /// <summary>A run does no work at all; half a minute means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromSeconds(30));

    // Beside these tests because the project references Economicon.CrashSmoke, so it is the one the solution
    // build produced in this configuration. Started through dotnet, as EconProcessTests starts econ.
    private static readonly string CrashSmoke =
        Path.Combine(AppContext.BaseDirectory, "Economicon.CrashSmoke.dll");

    /// <summary>The tick the program advances to before it fails, so a report of 0 is not a pass.</summary>
    private const int TickReached = 7;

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

    private Task<CommandResult> RunAsync(string where) =>
        Command.RunAsync(AppContext.BaseDirectory, RunTimeout, "dotnet", CrashSmoke, where, "--reports", _reports);

    private string TheOneReportFolder()
    {
        var folders = Directory.GetDirectories(_reports);
        Assert.That(folders, Has.Length.EqualTo(1), "one crash, one report folder");
        return folders[0];
    }

    // Whatever the report's file is called: what a crash leaves is a folder of its own, and the files in it
    // are the engine's business and not this test's.
    private JsonElement TheOneReportLeftBehind()
    {
        var files = Directory.GetFiles(TheOneReportFolder());
        Assert.That(files, Has.Length.EqualTo(1), "the report folder holds the report");
        return JsonDocument.Parse(File.ReadAllText(files[0])).RootElement;
    }
}

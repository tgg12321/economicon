// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Reports;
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

    /// <summary>What a run's marker file is called, which a crashed run leaves naming its report.</summary>
    private const string Marker = ".marker";

    /// <summary>What the engine adds to a marker's name while it writes one, before it is moved into place.</summary>
    private const string BeingWritten = ".writing";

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

        var reported = ReportedPath.OnThisMachine(
            TheOneReportLeftBehind().GetProperty("lastGoodSave").GetString()!);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(EngineError));
            Assert.That(reported, Is.EqualTo(TheSave));
            Assert.That(
                reported,
                Is.Not.EqualTo(TheSave + Economicon.CrashSmoke.Program.BrokenStateSuffix));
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
            Assert.That(Directory.GetDirectories(_reports), Is.Empty);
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
            Assert.That(Directory.GetDirectories(_reports), Is.Empty);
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

    /// <summary>
    /// A report is written in its own folder and nowhere else, and never opens the save it names: the way
    /// back has to be byte for byte what the run left when the player takes it (goal.md).
    /// </summary>
    [Test]
    public async Task Run_WithASaveInReachOfItsReport_LeavesItByteForByteUnchangedAndWritesNowhereElse()
    {
        var run = await RunAsync("frame");

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(EngineError));
            Assert.That(
                File.ReadAllText(TheSave), Is.EqualTo(Economicon.CrashSmoke.Program.SaveContents));
            Assert.That(
                ReportedPath.OnThisMachine(
                    TheOneReportLeftBehind().GetProperty("lastGoodSave").GetString()!),
                Is.EqualTo(TheSave));
            Assert.That(
                Directory.GetFiles(_reports).Where(file => !file.EndsWith(Marker, StringComparison.Ordinal)),
                Is.EqualTo(new[] { TheSave }),
                "the report is in a folder of its own; the marker beside it only names that folder");
        });
    }

    /// <summary>
    /// What the next start offers the player: the very report the crashed run wrote and the save from before
    /// the crash. The run leaves a marker naming its report, so nothing of the crash is lost between the two
    /// starts and the next start writes no second report of its own (goal.md, "The way back").
    /// </summary>
    [Test]
    public async Task Run_ThatCrashed_IsOfferedByTheNextStartWithTheWayBackFromIt()
    {
        var crashed = await RunAsync("frame");
        var itsReport = TheOneReportFolder();

        var next = await RunAsync("handled");

        Assert.Multiple(() =>
        {
            Assert.That(crashed.ExitCode, Is.EqualTo(EngineError));
            Assert.That(next.ExitCode, Is.EqualTo(Ok));
            Assert.That(
                next.StandardOutput,
                Does.Contain("1 not the engine's"),
                "the save is not the engine's; the marker naming the report is its own working file");
            Assert.That(
                next.StandardOutput,
                Does.Contain(Economicon.CrashSmoke.WhatAStartSays.ARunDidNotEnd + itsReport),
                next.StandardOutput);
            Assert.That(
                next.StandardOutput,
                Does.Contain(Economicon.CrashSmoke.WhatAStartSays.TheWayBackIs + TheSave),
                next.StandardOutput);
            Assert.That(
                Directory.GetDirectories(_reports),
                Is.EqualTo(new[] { itsReport }),
                "the report that run wrote, and no second one made from its marker");
        });
    }

    [Test]
    public async Task Run_WithNoMemoryLeft_LeavesAReportSayingThatIsWhatStoppedIt()
    {
        var run = await RunAsync("out-of-memory");

        var error = TheOneReportLeftBehind().GetProperty("error");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(EngineError));
            Assert.That(error.GetProperty("type").GetString(), Is.EqualTo("System.OutOfMemoryException"));
        });
    }

    /// <summary>
    /// An out-of-memory error with nowhere to write a report: the one case where the run has to say what
    /// brought it down and that there is no report without making a single string to say it (goal.md). The
    /// two runs are compared rather than the words checked, because the words are the system's own.
    /// </summary>
    [Test]
    public async Task Run_WithNoMemoryLeftAndNowhereToWriteAReport_StillLeavesTheSameErrorAndTheSameCode()
    {
        var nowhere = AFileWhereTheReportsFolderShouldBe();

        var reported = await RunAsync("out-of-memory");
        var refused = await RunAsync("out-of-memory", nowhere);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(EngineError));
            Assert.That(refused.ExitCode, Is.EqualTo(reported.ExitCode));
            Assert.That(TheErrorTextOf(refused), Is.EqualTo(TheErrorTextOf(reported)));
            Assert.That(TheErrorTextOf(refused), Is.Not.Empty);
            Assert.That(refused.StandardError, Does.Contain("No report was written"));
            Assert.That(refused.StandardError, Does.Not.Contain("Unhandled exception"));
        });
    }

    /// <summary>
    /// A second error raised on another thread while the first report is being written. The first error is
    /// the one worth having: the second leaves no second report, no second attempt and no mark on how the
    /// run ends - and above all it must not let the runtime end the process over the report (goal.md).
    /// </summary>
    [Test]
    public async Task Run_FailingASecondTimeWhileItsReportIsWritten_LeavesOneReportOfTheFirstError()
    {
        var run = await RunAsync("second-error");

        var report = TheOneReportLeftBehind();
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(EngineError));
            Assert.That(report.GetProperty("error").GetProperty("message").GetString(), Is.EqualTo(TheFrameThreadsError));
            Assert.That(run.StandardError, Does.Not.Contain(Economicon.CrashSmoke.Program.TheSecondError));
            Assert.That(run.StandardError, Does.Not.Contain("Unhandled exception"));
        });
    }

    /// <summary>
    /// A step nothing can interrupt, held past the whole limit: the run gives the report up and ends all the
    /// same, with the error and the code every other crash leaves (goal.md). Slow because it waits out the
    /// whole of a real report's limit, which is the point of it.
    /// </summary>
    [Test]
    [Category("Slow")]
    public async Task Run_HeldPastTheWholeLimitByAStepNothingCanInterrupt_GivesTheReportUpAndStillEnds()
    {
        var run = await RunAsync("stuck-tick");

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(EngineError));
            Assert.That(run.StandardError, Does.Contain(TheFrameThreadsError));
            Assert.That(run.StandardError, Does.Contain("No report was written"));
            Assert.That(run.StandardError, Does.Not.Contain("Unhandled exception"));
            Assert.That(
                Directory.GetFiles(_reports, Manifest, SearchOption.AllDirectories),
                Is.Empty,
                "a report given up part way leaves no manifest for a reader to trust");
        });
    }

    /// <summary>
    /// The crash no code can catch: the test kills its own child by its process id, so no handler of the
    /// run's own ever runs. The next start finds the marker that run left and makes its report from what is
    /// on disk - the log the run had written, what it had loaded and the save it can be sent back to - marked
    /// as a run that did not end, with no error at all (goal.md).
    /// </summary>
    [Test]
    public async Task Run_KilledByItsProcessId_IsReportedByTheNextStartFromWhatIsOnDisk()
    {
        using (var killed = ARunWaitingToBeKilled(TheSave))
        {
            WaitUntilThisManyRunsAreReadyToBeKilled(1);
            killed.KillByProcessId();
        }

        var next = await RunAsync("handled");

        var report = TheOneReportLeftBehind();
        var log = report.GetProperty("recentLog").GetProperty("file").GetString()!;
        Assert.Multiple(() =>
        {
            Assert.That(next.ExitCode, Is.EqualTo(Ok));
            Assert.That(report.GetProperty("uncleanExit").GetBoolean(), Is.True);
            Assert.That(report.GetProperty("error").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(report.GetProperty("thread").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(
                report.GetProperty("game").GetString(),
                Is.EqualTo(Economicon.CrashSmoke.Program.VersionOfThisProgram));
            Assert.That(
                ReportedPath.OnThisMachine(report.GetProperty("lastGoodSave").GetString()!),
                Is.EqualTo(TheSave));
            Assert.That(
                File.ReadAllLines(Path.Combine(TheOneReportFolder(), log)),
                Has.Length.EqualTo(TickReached),
                "the log that run had written reached its report");
            Assert.That(next.StandardOutput, Does.Contain(TheOneReportFolder()));
            Assert.That(next.StandardOutput, Does.Contain(TheSave), "the game is told the way back");
        });
    }

    /// <summary>
    /// A way back a run published while its marker was held open, with nothing published after it: the write
    /// could not be moved into the file until the hold went, so the run is reported with that way back only
    /// because a refused write is kept and tried again (goal.md, "The way back").
    /// </summary>
    [Test]
    public async Task Run_KilledAfterPublishingAWayBackWhileItsMarkerWasHeld_IsReportedWithThatWayBack()
    {
        var told = TheSave + Economicon.CrashSmoke.Program.PublishedWhenTold;
        using (var killed = ARunPublishingAWayBackWhenItIsTold(TheSave))
        {
            WaitUntilThisManyRunsAreReadyToBeKilled(1);
            HoldTheMarkerWhileTheRunPublishes();
            WaitUntilAMarkerNames(told);
            killed.KillByProcessId();
        }

        var next = await RunAsync("handled");

        var report = TheOneReportLeftBehind();
        Assert.Multiple(() =>
        {
            Assert.That(next.ExitCode, Is.EqualTo(Ok));
            Assert.That(report.GetProperty("uncleanExit").GetBoolean(), Is.True);
            Assert.That(
                ReportedPath.OnThisMachine(report.GetProperty("lastGoodSave").GetString()!),
                Is.EqualTo(told),
                "the way back published while the marker was held is the one the report names");
            Assert.That(next.StandardOutput, Does.Contain(told), "the game is told that way back");
        });
    }

    /// <summary>
    /// Two runs started together each leave a marker, and a start reports only the run that is gone: the one
    /// still going is not a crash and its marker is not the next start's to claim (goal.md).
    /// </summary>
    [Test]
    public async Task Run_KilledWhileAnotherIsStillGoing_IsTheOnlyRunTheNextStartReports()
    {
        var stillGoing = ASaveNamed("the-run-that-goes-on");
        var wasKilled = ASaveNamed("the-run-that-was-killed");
        using var goesOn = ARunWaitingToBeKilled(stillGoing);
        using (var killed = ARunWaitingToBeKilled(wasKilled))
        {
            WaitUntilThisManyRunsAreReadyToBeKilled(2);
            killed.KillByProcessId();
        }

        var next = await RunAsync("handled");

        Assert.Multiple(() =>
        {
            Assert.That(next.StandardOutput, Does.Contain(wasKilled));
            Assert.That(next.StandardOutput, Does.Not.Contain(stillGoing));
            Assert.That(Directory.GetDirectories(_reports), Has.Length.EqualTo(1), "one run gone, one report");
        });
    }

    [Test]
    public async Task Run_ThatEndedProperly_LeavesNothingForTheNextStartToReport()
    {
        await RunAsync("handled");

        var next = await RunAsync("handled");

        Assert.Multiple(() =>
        {
            Assert.That(next.StandardOutput, Does.Not.Contain(Economicon.CrashSmoke.WhatAStartSays.ARunDidNotEnd));
            Assert.That(Directory.GetDirectories(_reports), Is.Empty);
        });
    }

    // This many runs that wait to be killed have left everything a later start reports them from: a marker
    // naming the log they were writing and the save they can be sent back to, and lines in that log. The
    // marker is written off the thread that publishes to it, so a kill before this reports a run that had
    // published less - which is true of it, and not what these tests are about.
    private void WaitUntilThisManyRunsAreReadyToBeKilled(int howMany)
    {
        if (SpinWait.SpinUntil(() => RunsReadyToBeKilled() == howMany, RunTimeout))
        {
            return;
        }

        // What the markers hold, because what is missing from them is what went wrong: a run that published
        // something its marker never came to hold.
        Assert.Fail(
            $"{howMany} run(s) should have left a marker naming a written log and the way back; the folder "
                + $"holds {string.Join(", ", Directory.GetFiles(_reports).Select(Path.GetFileName))} and the "
                + $"markers hold {string.Join(" | ", Directory.GetFiles(_reports, "run-*" + Marker).Select(File.ReadAllText))}");
    }

    /// <summary>
    /// Holds the run's marker open, shared for reading alone so that nothing may replace the file, tells the
    /// run to publish its other way back, and lets go only once a write has been made and refused. A write
    /// goes under another name and is moved into place, so that name appearing and going again is one write
    /// the hold refused - and the run publishes nothing after it.
    /// </summary>
    private void HoldTheMarkerWhileTheRunPublishes()
    {
        // Windows matches a pattern against a file's short name as well as its long one, so the file a
        // marker is written under can come back from the pattern too; the run's own marker is the one whose
        // name ends there.
        var marker = Directory.GetFiles(_reports, "run-*" + Marker)
            .Single(path => path.EndsWith(Marker, StringComparison.Ordinal));
        using var hold = new FileStream(marker, FileMode.Open, FileAccess.Read, FileShare.Read);
        File.WriteAllText(TheSave + Economicon.CrashSmoke.Program.TellItToPublish, "publish it now");
        var beingWritten = marker + BeingWritten;
        Assert.That(
            SpinWait.SpinUntil(() => File.Exists(beingWritten), RunTimeout),
            Is.True,
            "the run published a way back and the engine set about writing its marker");
        Assert.That(
            SpinWait.SpinUntil(() => !File.Exists(beingWritten), RunTimeout),
            Is.True,
            "and the hold refused that write");
    }

    // A marker holding the way back the run published while the marker was held: before a refused write is
    // tried again there is nothing to wait for, because the run publishes nothing after it.
    private void WaitUntilAMarkerNames(string wayBack)
    {
        if (SpinWait.SpinUntil(() => MarkersNaming(wayBack) == 1, RunTimeout))
        {
            return;
        }

        Assert.Fail(
            $"a marker should hold {wayBack}, the way back published while it was held; the markers hold "
                + string.Join(" | ", Directory.GetFiles(_reports, "run-*" + Marker).Select(File.ReadAllText)));
    }

    private int MarkersNaming(string wayBack) =>
        Directory.GetFiles(_reports, "run-*" + Marker).Count(marker => ItNames(marker, wayBack));

    // False while a marker is being moved into place, which is the one moment a reader cannot open it.
    private static bool ItNames(string marker, string wayBack)
    {
        try
        {
            using var file = new FileStream(
                marker, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var written = JsonDocument.Parse(file);
            return ReportJsonText(written.RootElement, "lastGoodSave") is { } named
                && string.Equals(ReportedPath.OnThisMachine(named), wayBack, StringComparison.Ordinal);
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            // The moment between the marker's name being taken away and the new file being moved into it:
            // Windows refuses to open a name whose file is waiting to go.
            return false;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private int RunsReadyToBeKilled() =>
        Directory.GetFiles(_reports, "run-*" + Marker).Count(ItNamesAWrittenLogAndTheWayBack);

    // False while a marker is being moved into place, which is the one moment a reader cannot open it, and
    // while the run that wrote it has yet to publish all of that or to put a line of its log in the file.
    private static bool ItNamesAWrittenLogAndTheWayBack(string marker)
    {
        try
        {
            // Shared for replacing, as the engine reads a marker: a read that held the file would cost the
            // run that is writing it the marker it was writing.
            using var file = new FileStream(
                marker, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var written = JsonDocument.Parse(file);
            return written.RootElement.TryGetProperty("logFile", out var named)
                && named.GetString() is { } log
                && ReportJsonText(written.RootElement, "lastGoodSave") is not null
                && new FileInfo(log).Length > 0;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            // The moment between the marker's name being taken away and the new file being moved into it:
            // Windows refuses to open a name whose file is waiting to go.
            return false;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string? ReportJsonText(JsonElement written, string name) =>
        written.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.String
            ? value.GetString()
            : null;

    private RunningCommand ARunWaitingToBeKilled(string save) => RunningCommand.Start(
        AppContext.BaseDirectory,
        "dotnet",
        CrashSmoke,
        Economicon.CrashSmoke.Program.WaitToBeKilled,
        "--reports",
        _reports,
        "--save",
        save);

    private RunningCommand ARunPublishingAWayBackWhenItIsTold(string save) => RunningCommand.Start(
        AppContext.BaseDirectory,
        "dotnet",
        CrashSmoke,
        Economicon.CrashSmoke.Program.PublishWhenTold,
        "--reports",
        _reports,
        "--save",
        save);

    private string ASaveNamed(string name) => Path.Combine(_reports, name + ".esav");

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

    /// <summary>
    /// What a real process leaves on a real disk carries nothing of the person at the PC: the folders it was
    /// working in are under the home folder on Windows, and every path the report names has to be under the
    /// name of a folder instead (goal.md, "Private by default").
    /// </summary>
    [Test]
    public async Task Run_ThatCrashes_LeavesNoNameOrFolderOfThePersonAtThePcInItsReport()
    {
        var run = await RunAsync("frame");

        var report = Directory.GetFiles(TheOneReportFolder()).Select(File.ReadAllText).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(EngineError));
            Assert.That(report, Is.Not.Empty, "there is a report to look through");
            Assert.That(report, Has.None.Contains(Environment.UserName));
            Assert.That(
                report,
                Has.None.Contains(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)));
            Assert.That(report, Has.None.Contains(Environment.MachineName));
        });
    }

    /// <summary>
    /// A start removes the oldest reports beyond the number kept, says what it did, and leaves alone whatever
    /// in the folder it did not write.
    /// </summary>
    [Test]
    public async Task Start_WithMoreReportsThanAreKept_RemovesTheOldestAndSaysSo()
    {
        var oldest = ReportsOfEarlierRuns(ReportsInTheFolder.HowManyAreKept + 2);

        var run = await RunAsync("handled");

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero);
            Assert.That(
                run.StandardOutput,
                Does.Contain(Economicon.CrashSmoke.WhatAStartSays.TheReportsInTheFolderAre),
                run.StandardOutput);
            Assert.That(run.StandardOutput, Does.Contain("2 removed"), run.StandardOutput);
            Assert.That(oldest.Take(2).Where(Directory.Exists), Is.Empty);
            Assert.That(
                Directory.GetDirectories(_reports),
                Has.Length.EqualTo(ReportsInTheFolder.HowManyAreKept));
        });
    }

    /// <summary>Report folders of runs before this one, oldest first, as the engine names them.</summary>
    private List<string> ReportsOfEarlierRuns(int howMany)
    {
        var folders = new List<string>(howMany);
        for (var which = 0; which < howMany; which++)
        {
            var named = FormattableString.Invariant($"crash-20261201-{which:000000}-0a1b2c");
            folders.Add(Directory.CreateDirectory(Path.Combine(_reports, named)).FullName);
        }

        return folders;
    }

    private static long TheTickOf(string line)
    {
        using var parsed = JsonDocument.Parse(line);
        return parsed.RootElement.GetProperty("tick").GetInt64();
    }

    private Task<CommandResult> RunAsync(string where) => RunAsync(where, _reports);

    private Task<CommandResult> RunAsync(string where, string reports) =>
        Command.RunAsync(
            AppContext.BaseDirectory,
            RunTimeout,
            "dotnet",
            CrashSmoke,
            where,
            "--reports",
            reports,
            "--save",
            TheSave);

    /// <summary>The save the run writes and names as the way back, in reach of the report it leaves.</summary>
    private string TheSave => Path.Combine(_reports, "before-the-till-jammed.esav");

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

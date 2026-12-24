// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text.Json;
using Economicon.Core;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Reports.Tests;

/// <summary>
/// What a crash report holds: which engine built the run and what it was running, the kind of thread the
/// error was raised on, the tick the simulation had reached, and the error with the errors inside it. Each
/// report gets a folder of its own, so a second crash - of this process or another - never writes over the
/// first one's evidence.
/// </summary>
public class CrashReportTests
{
    /// <summary>A run that has loaded no content: the engine's own tools, before a game is in the way.</summary>
    private static readonly CrashFacts NoContentYet = new();

    /// <summary>
    /// A flush that never returns: a run whose log writer will never run again. Never set and never given
    /// up, so the thread a report abandoned stays parked here until the test run ends and writes nothing.
    /// </summary>
    private static readonly ManualResetEventSlim AFlushThatNeverReturns = new(initialState: false);

    /// <summary>A machine nothing was read from: what a report of a run on one holds for each of its facts.</summary>
    private static readonly string[] TheMachinesFacts =
        ["system", "processor", "memory", "graphicsDevice", "graphicsDriver"];

    private string _reports = string.Empty;

    [SetUp]
    public void MakeAReportsFolder() =>
        _reports = Directory.CreateTempSubdirectory("economicon-crash-report-").FullName;

    [TearDown]
    public void RemoveTheReportsFolder() => Directory.Delete(_reports, recursive: true);

    [Test]
    public void Write_NamesTheThreadTheErrorWasRaisedOn_AndTheTickTheSimulationHadReached()
    {
        var written = AReportWriter(tick: 1309)
            .Write(ARun(), "job worker", new InvalidOperationException("the till jammed"));

        var report = TheReportIn(written);
        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("thread").GetString(), Is.EqualTo("job worker"));
            Assert.That(report.GetProperty("tick").GetInt64(), Is.EqualTo(1309));
        });
    }

    // A report is read by a tool that has to know what it is reading: the version says which shape the file
    // is, and the engine's numbers say which build wrote it, so a report can be matched to the run that left
    // it.
    [Test]
    public void Write_SaysWhichShapeTheReportIs_AndWhichEngineWroteIt()
    {
        var written = AReportWriter().Write(ARun(), "frame", new InvalidOperationException("the till jammed"));

        var report = TheReportIn(written);
        var engine = report.GetProperty("engine");
        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("formatVersion").GetInt32(), Is.EqualTo(CrashManifest.FormatVersion));
            Assert.That(engine.GetProperty("name").GetString(), Is.EqualTo(EngineInfo.Name));
            Assert.That(engine.GetProperty("contractVersion").GetInt32(), Is.EqualTo(EngineInfo.ContractVersion));
            Assert.That(
                engine.GetProperty("simulationVersion").GetInt32(), Is.EqualTo(EngineInfo.SimulationVersion));
            Assert.That(engine.GetProperty("build").GetString(), Is.Not.Empty);
        });
    }

    [Test]
    public void Write_ForARunWithAGameAndMods_HoldsTheirVersions()
    {
        var facts = new CrashFacts
        {
            Game = "1.2.0",
            Mods = [new VersionedId("econ:markets", "1.0.0"), new VersionedId("tilly:tills", "0.3.1")],
        };

        var written = AReportWriter().Write(ARun(facts), "frame", new InvalidOperationException("the till jammed"));

        var report = TheReportIn(written);
        var mods = report.GetProperty("mods");
        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("game").GetString(), Is.EqualTo("1.2.0"));
            Assert.That(mods.GetArrayLength(), Is.EqualTo(2));
            Assert.That(mods[0].GetProperty("id").GetString(), Is.EqualTo("econ:markets"));
            Assert.That(mods[0].GetProperty("version").GetString(), Is.EqualTo("1.0.0"));
            Assert.That(mods[1].GetProperty("id").GetString(), Is.EqualTo("tilly:tills"));
        });
    }

    // Which content a run had loaded, and in which order, is what tells the owner whether a mod is in the
    // story: the fingerprint is the one number that says two runs loaded the same content.
    [Test]
    public void Write_ForARunWithContent_ListsThePacksInLoadOrderWithTheFingerprint()
    {
        var facts = new CrashFacts
        {
            Packs = [new VersionedId("base", "1.0.0"), new VersionedId("tilly", "0.3.1")],
            ContentFingerprint = "0x00000000deadbeef",
        };

        var written = AReportWriter().Write(ARun(facts), "simulation", new InvalidOperationException("the till jammed"));

        var report = TheReportIn(written);
        var packs = report.GetProperty("packs");
        Assert.Multiple(() =>
        {
            Assert.That(packs.GetArrayLength(), Is.EqualTo(2));
            Assert.That(packs[0].GetProperty("id").GetString(), Is.EqualTo("base"));
            Assert.That(packs[1].GetProperty("id").GetString(), Is.EqualTo("tilly"));
            Assert.That(packs[1].GetProperty("version").GetString(), Is.EqualTo("0.3.1"));
            Assert.That(report.GetProperty("contentFingerprint").GetString(), Is.EqualTo("0x00000000deadbeef"));
        });
    }

    // A crash before any content is loaded is the one the engine's own tools leave: every field is still
    // there, so a reader never has to ask whether a key is missing or the run had nothing to say.
    [Test]
    public void Write_ForARunWithNoContent_LeavesTheListsEmptyAndTheGameAndFingerprintNull()
    {
        var written = AReportWriter().Write(ARun(), "frame", new InvalidOperationException("the till jammed"));

        var report = TheReportIn(written);
        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("game").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(report.GetProperty("contentFingerprint").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(report.GetProperty("packs").GetArrayLength(), Is.Zero);
            Assert.That(report.GetProperty("mods").GetArrayLength(), Is.Zero);
        });
    }

    // Nothing in a report but the tick is gathered after the error: a process that is out of memory, or
    // holding a lock the dying thread will never give back, cannot be asked for the pack list or the
    // versions. They are text the run handed over while it was still well, and the one question that is
    // asked - the tick - never costs the report.
    [Test]
    public void Write_WhenTheRunCanNoLongerBeAsked_StillHoldsEveryFactAndLeavesTheTickUnknown()
    {
        var run = new RunThatStopsAnswering();
        var facts = run.FactsForAReport();
        run.Breaks();

        var written = new CrashReport(_reports, TimeProvider.System, run.TickReached, recentLog: null, ReportTimeLimit.Default)
            .Write(ARun(facts), "simulation", new InvalidOperationException("the till jammed"));

        var report = TheReportIn(written);
        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("tick").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(report.GetProperty("game").GetString(), Is.EqualTo(RunThatStopsAnswering.GameVersion));
            Assert.That(report.GetProperty("packs").GetArrayLength(), Is.EqualTo(2));
            Assert.That(report.GetProperty("mods").GetArrayLength(), Is.EqualTo(1));
            Assert.That(
                report.GetProperty("contentFingerprint").GetString(),
                Is.EqualTo(RunThatStopsAnswering.Fingerprint));
            Assert.That(report.GetProperty("error").GetProperty("message").GetString(), Is.EqualTo("the till jammed"));
        });
    }

    [Test]
    public void Write_HoldsTheErrorsTypeMessageAndStack()
    {
        var thrown = ErrorThrownAndCaught(new InvalidOperationException("the till jammed"));

        var written = AReportWriter().Write(ARun(), "frame", thrown);

        var error = TheReportIn(written).GetProperty("error");
        Assert.Multiple(() =>
        {
            Assert.That(error.GetProperty("type").GetString(), Is.EqualTo("System.InvalidOperationException"));
            Assert.That(error.GetProperty("message").GetString(), Is.EqualTo("the till jammed"));
            Assert.That(error.GetProperty("stack").GetString(), Does.Contain(nameof(ErrorThrownAndCaught)));
        });
    }

    [Test]
    public void Write_ForAnErrorWithAnErrorInside_HoldsBoth()
    {
        var inside = new InvalidOperationException("the till jammed");
        var error = new InvalidOperationException("the shop could not open", inside);

        var written = AReportWriter(tick: 4).Write(ARun(), "simulation", error);

        var inner = TheReportIn(written).GetProperty("error").GetProperty("inner");
        Assert.Multiple(() =>
        {
            Assert.That(inner.GetArrayLength(), Is.EqualTo(1));
            Assert.That(inner[0].GetProperty("message").GetString(), Is.EqualTo("the till jammed"));
        });
    }

    // A faulted task hands its failures over as one AggregateException, so a report that followed
    // InnerException alone would hold the first of them and lose the rest.
    [Test]
    public void Write_ForSeveralErrorsInsideOne_HoldsEveryOneOfThem()
    {
        var error = new AggregateException(
            new InvalidOperationException("the till jammed"), new InvalidOperationException("the door stuck"));

        var written = AReportWriter(tick: 4).Write(ARun(), "background task", error);

        var inner = TheReportIn(written).GetProperty("error").GetProperty("inner");
        Assert.Multiple(() =>
        {
            Assert.That(inner.GetArrayLength(), Is.EqualTo(2));
            Assert.That(inner[0].GetProperty("message").GetString(), Is.EqualTo("the till jammed"));
            Assert.That(inner[1].GetProperty("message").GetString(), Is.EqualTo("the door stuck"));
        });
    }

    // Without a limit a chain of errors that refer to each other would be written until the report ran out of
    // disk; what is left out is counted, so a reader is never told the chain ended where it did not.
    [Test]
    public void Write_ForAChainOfErrorsDeeperThanTheLimit_StopsAtTheLimitAndCountsWhatIsLeftOut()
    {
        var error = ErrorsNestedToADepthOf(CrashManifest.InnerErrorDepth + 2);

        var written = AReportWriter().Write(ARun(), "frame", error);

        var deepest = TheReportIn(written).GetProperty("error");
        for (var level = 0; level < CrashManifest.InnerErrorDepth; level++)
        {
            deepest = deepest.GetProperty("inner")[0];
        }

        Assert.Multiple(() =>
        {
            Assert.That(deepest.TryGetProperty("inner", out _), Is.False);
            Assert.That(deepest.GetProperty("innerErrorsNotWritten").GetInt32(), Is.EqualTo(1));
        });
    }

    // Two crashes within the same second - this process's and another's - must not agree on a folder name,
    // and the file is made with CreateNew so that a name they did agree on would fail rather than write over
    // the first report. One writer does both, as a guard's one writer would.
    [Test]
    public void Write_TwiceInTheSameSecond_LeavesTwoReportsAndWritesOverNeither()
    {
        var clock = new StandingClock(new DateTimeOffset(2026, 12, 24, 9, 16, 1, TimeSpan.Zero));
        var tick = 1L;
        using var writer = new CrashReport(
            _reports, clock, () => tick, recentLog: null, ReportTimeLimit.Default);

        var first = writer.Write(ARun(), "frame", new InvalidOperationException("one"));
        tick = 2;
        var second = writer.Write(ARun(), "frame", new InvalidOperationException("two"));

        Assert.Multiple(() =>
        {
            Assert.That(second, Is.Not.EqualTo(first));
            Assert.That(TheReportIn(first).GetProperty("tick").GetInt64(), Is.EqualTo(1));
            Assert.That(TheReportIn(second).GetProperty("tick").GetInt64(), Is.EqualTo(2));
        });
    }

    [Test]
    public void Write_ToAReportsFolderThatIsNotThereYet_MakesIt()
    {
        var folder = Path.Combine(_reports, "reports", "crashes");

        var written = new CrashReport(folder, TimeProvider.System, () => 0, recentLog: null, ReportTimeLimit.Default)
            .Write(ARun(), "frame", new InvalidOperationException("one"));

        Assert.That(written, Does.StartWith(folder));
    }

    // One report is one folder, and everything in it is named relative to that folder: the owner can move it
    // or send it as it is, and the evidence the later tasks add goes in beside the manifest.
    [Test]
    public void Write_LeavesOneFolderHoldingTheManifest()
    {
        var written = AReportWriter().Write(ARun(), "frame", new InvalidOperationException("one"));

        Assert.Multiple(() =>
        {
            Assert.That(Directory.GetDirectories(_reports), Is.EqualTo(new[] { written }).AsCollection);
            Assert.That(
                Directory.GetFiles(written),
                Is.EqualTo(new[] { Path.Combine(written, CrashReport.FileName) }).AsCollection);
        });
    }

    // The owner opens this file and reads it: a version, a path or a mod's name full of the characters JSON
    // need not escape has to read as itself and not as a row of escapes.
    [Test]
    public void Write_LeavesTextTheOwnerCanRead()
    {
        var written = AReportWriter()
            .Write(ARun(), "frame", new InvalidOperationException("the till <jammed> + would not open"));

        Assert.That(
            File.ReadAllText(Path.Combine(written, CrashReport.FileName)),
            Does.Contain("the till <jammed> + would not open"));
    }

    // The log's own file is written by a thread of its own and a line may still be in a buffer when the
    // process dies, so the report takes the lines from memory. They go beside the manifest as the log's own
    // JSON Lines, which every tool that reads a run's log already reads.
    [Test]
    public void Write_ForARunKeepingItsRecentLog_LeavesTheLinesBesideTheManifestWithTheRangeItKept()
    {
        var recent = new RecentLines(byteCapacity: 4096, lineCapacity: 16);
        using var log = ALogKeeping(recent);
        var logger = log.CreateLogger("tilly.tills");
        logger.Write(LogLevel.Information, "the till opened");
        logger.Write(LogLevel.Warning, "the till jammed");

        var written = AReportWriter(recentLog: recent)
            .Write(ARun(), "simulation", new InvalidOperationException("the till jammed"));

        var lines = File.ReadAllLines(Path.Combine(written, CrashReport.LogFileName));
        var kept = TheReportIn(written).GetProperty("recentLog");
        Assert.Multiple(() =>
        {
            Assert.That(lines, Has.Length.EqualTo(2));
            Assert.That(TheMessageOf(lines[0]), Is.EqualTo("the till opened"));
            Assert.That(TheMessageOf(lines[1]), Is.EqualTo("the till jammed"));
            Assert.That(kept.GetProperty("file").GetString(), Is.EqualTo(CrashReport.LogFileName));
            Assert.That(kept.GetProperty("firstLine").GetInt64(), Is.EqualTo(1));
            Assert.That(kept.GetProperty("lastLine").GetInt64(), Is.EqualTo(2));
            Assert.That(kept.GetProperty("linesNotKept").GetInt64(), Is.Zero);
        });
    }

    [Test]
    public void Write_ForARunWhoseRingDroppedLines_SaysHowManyItNoLongerHeld()
    {
        var recent = new RecentLines(byteCapacity: 256, lineCapacity: 2);
        using var log = ALogKeeping(recent);
        var logger = log.CreateLogger("tilly.tills");
        logger.Write(LogLevel.Information, "one");
        logger.Write(LogLevel.Information, "two");
        logger.Write(LogLevel.Information, "three");

        var written = AReportWriter(recentLog: recent)
            .Write(ARun(), "simulation", new InvalidOperationException("the till jammed"));

        var lines = File.ReadAllLines(Path.Combine(written, CrashReport.LogFileName));
        var kept = TheReportIn(written).GetProperty("recentLog");
        Assert.Multiple(() =>
        {
            Assert.That(lines, Has.Length.EqualTo(2));
            Assert.That(TheMessageOf(lines[0]), Is.EqualTo("two"));
            Assert.That(kept.GetProperty("firstLine").GetInt64(), Is.EqualTo(2));
            Assert.That(kept.GetProperty("lastLine").GetInt64(), Is.EqualTo(3));
            Assert.That(kept.GetProperty("linesNotKept").GetInt64(), Is.EqualTo(1));
        });
    }

    // A run whose log keeps no recent lines - the engine's own tools, a game that logs nowhere - still gets a
    // whole report: the manifest says there is no log rather than naming a file that is not there.
    [Test]
    public void Write_ForARunKeepingNoRecentLog_SaysSoAndLeavesNoLogFile()
    {
        var written = AReportWriter().Write(ARun(), "frame", new InvalidOperationException("the till jammed"));

        Assert.Multiple(() =>
        {
            Assert.That(TheReportIn(written).GetProperty("recentLog").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(File.Exists(Path.Combine(written, CrashReport.LogFileName)), Is.False);
        });
    }

    [Test]
    public void Write_ForARunOnAMachineThatAnsweredEveryFact_HoldsTheSystemProcessorMemoryAndGraphics()
    {
        var machine = new MachineFacts
        {
            System = "Microsoft Windows 10.0.26300",
            Processor = "A Processor, x64, 32 logical processors",
            Memory = "65,536 MiB available to this process",
            GraphicsDevice = "A Graphics Card",
            GraphicsDriver = "vulkan",
        };

        var written = AReportWriter()
            .Write(ARun(machine: machine), "frame", new InvalidOperationException("the till jammed"));

        var reported = TheReportIn(written).GetProperty("machine");
        Assert.Multiple(() =>
        {
            Assert.That(reported.GetProperty("system").GetString(), Is.EqualTo(machine.System));
            Assert.That(reported.GetProperty("processor").GetString(), Is.EqualTo(machine.Processor));
            Assert.That(reported.GetProperty("memory").GetString(), Is.EqualTo(machine.Memory));
            Assert.That(reported.GetProperty("graphicsDevice").GetString(), Is.EqualTo(machine.GraphicsDevice));
            Assert.That(reported.GetProperty("graphicsDriver").GetString(), Is.EqualTo(machine.GraphicsDriver));
        });
    }

    // A machine that could answer nothing - a system without the counters, a run that never drew anything -
    // still gets a whole report: every fact is there as not known, so a reader never has to tell a missing
    // key from one the machine could not answer.
    [Test]
    public void Write_ForARunOnAMachineThatAnsweredNothing_HoldsEveryFactAsNotKnown()
    {
        var written = AReportWriter()
            .Write(ARun(machine: new MachineFacts()), "frame", new InvalidOperationException("the till jammed"));

        var reported = TheReportIn(written).GetProperty("machine");
        Assert.Multiple(() =>
        {
            foreach (var fact in TheMachinesFacts)
            {
                Assert.That(reported.GetProperty(fact).ValueKind, Is.EqualTo(JsonValueKind.Null), fact);
            }
        });
    }

    [Test]
    public void Write_ForARunThatHadSavedWhileItWasWell_NamesThatSaveAsTheWayBack()
    {
        var written = AReportWriter().Write(
            ARun(lastGoodSave: "saves/harvest.esav"), "frame", new InvalidOperationException("jammed"));

        Assert.That(TheReportIn(written).GetProperty("lastGoodSave").GetString(), Is.EqualTo("saves/harvest.esav"));
    }

    [Test]
    public void Write_ForARunThatHadSavedNothing_SaysThereIsNoWayBack()
    {
        var written = AReportWriter().Write(
            ARun(), "frame", new InvalidOperationException("jammed"));

        Assert.That(TheReportIn(written).GetProperty("lastGoodSave").ValueKind, Is.EqualTo(JsonValueKind.Null));
    }

    // The commands that brought a run down are the last it recorded, and they sit in the writer's buffer
    // until something flushes it. A report that copied the file without flushing would hold a log that stops
    // before the failure.
    [Test]
    public void Write_ForARunThatWasRecording_FlushesItsCommandLogAndCopiesItIntoTheReport()
    {
        var recorded = Path.Combine(_reports, "commands-being-written.ecmd");
        File.WriteAllText(recorded, "the commands up to the crash");
        var buffered = "and the one that caused it";
        var flushed = false;

        var written = AReportWriter()
            .Write(
                ARun(commandLog: new CommandLogBeingWritten(recorded, () =>
                {
                    File.AppendAllText(recorded, buffered);
                    flushed = true;
                })),
                "simulation",
                new InvalidOperationException("the till jammed"));

        var copied = Path.Combine(written, CrashReport.CommandLogFileName);
        var reported = TheReportIn(written).GetProperty("commandLog");
        Assert.Multiple(() =>
        {
            Assert.That(flushed, Is.True);
            Assert.That(File.ReadAllText(copied), Does.EndWith(buffered));
            Assert.That(reported.GetProperty("file").GetString(), Is.EqualTo(CrashReport.CommandLogFileName));
            Assert.That(reported.GetProperty("bytes").GetInt64(), Is.EqualTo(new FileInfo(copied).Length));
        });
    }

    [Test]
    public void Write_ForARunThatWasNotRecording_SaysThereIsNoCommandLogAndLeavesNoCopy()
    {
        var written = AReportWriter().Write(ARun(), "frame", new InvalidOperationException("the till jammed"));

        Assert.Multiple(() =>
        {
            Assert.That(TheReportIn(written).GetProperty("commandLog").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(File.Exists(Path.Combine(written, CrashReport.CommandLogFileName)), Is.False);
        });
    }

    /// <summary>
    /// A command log that cannot be copied - the file already gone, a full disk, a flush that fails in a
    /// process out of memory - costs the replay and not the report, and the manifest says why rather than
    /// leaving a reader to wonder where the commands went.
    /// </summary>
    [Test]
    public void Write_ForARunWhoseCommandLogCannotBeCopied_SaysWhyAndStillHoldsEverythingElse()
    {
        var gone = Path.Combine(_reports, "a-log-that-is-not-there.ecmd");

        var written = AReportWriter(tick: 1309)
            .Write(
                ARun(commandLog: new CommandLogBeingWritten(gone, () => { })),
                "simulation",
                new InvalidOperationException("the till jammed"));

        var report = TheReportIn(written);
        var reported = report.GetProperty("commandLog");
        Assert.Multiple(() =>
        {
            Assert.That(reported.GetProperty("file").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(
                PrivateText.Resolved(reported.GetProperty("notCopied").GetString()!),
                Does.Contain(gone),
                "the reason names the file, under the root a report names folders by");
            Assert.That(File.Exists(Path.Combine(written, CrashReport.CommandLogFileName)), Is.False);
            Assert.That(report.GetProperty("tick").GetInt64(), Is.EqualTo(1309));
        });
    }

    [Test]
    public void Write_ForARunWhoseCommandLogFlushFails_SaysWhyAndStillWritesTheReport()
    {
        var recorded = Path.Combine(_reports, "commands-being-written.ecmd");
        File.WriteAllText(recorded, "the commands up to the crash");

        var written = AReportWriter()
            .Write(
                ARun(commandLog: new CommandLogBeingWritten(
                    recorded, () => throw new InvalidOperationException("the writer is past a lock of its own"))),
                "simulation",
                new InvalidOperationException("the till jammed"));

        var reported = TheReportIn(written).GetProperty("commandLog");
        Assert.Multiple(() =>
        {
            Assert.That(reported.GetProperty("file").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(reported.GetProperty("notCopied").GetString(), Does.Contain("past a lock of its own"));
            Assert.That(File.Exists(Path.Combine(written, CrashReport.CommandLogFileName)), Is.False);
        });
    }

    /// <summary>
    /// A step that holds the report past its own share costs its evidence and not the report: the flush of a
    /// recording run's commands is the run's own code, and a run whose log writer will never run again must
    /// still get a manifest, inside the whole limit (goal.md).
    /// </summary>
    [Test]
    public void Write_ForARunWhoseFlushOfItsCommandsNeverReturns_StillLeavesTheManifestInsideTheWholeLimit()
    {
        var limit = AShortLimit();
        var recording = new CommandLogBeingWritten(
            Path.Combine(_reports, "never-flushed.ecmd"), () => AFlushThatNeverReturns.Wait());

        var took = Stopwatch.StartNew();
        var written = AReportWriter(limit: limit)
            .Write(ARun(commandLog: recording), "frame", new InvalidOperationException("the till jammed"));
        took.Stop();

        var reported = TheReportIn(written).GetProperty("commandLog");
        Assert.Multiple(() =>
        {
            Assert.That(took.Elapsed, Is.LessThan(limit.Whole));
            Assert.That(took.Elapsed, Is.GreaterThanOrEqualTo(limit.CommandLog));
            Assert.That(reported.GetProperty("file").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(reported.GetProperty("notCopied").GetString(), Is.EqualTo(CrashReport.TookTooLong));
            Assert.That(File.Exists(Path.Combine(written, CrashReport.CommandLogFileName)), Is.False);
        });
    }

    /// <summary>
    /// One piece of evidence that cannot be written costs its own line and not the report: a reader is told
    /// why there is no log rather than left to wonder whether the run kept one (goal.md).
    /// </summary>
    [Test]
    public void Write_WhereTheRunsRecentLogCannotBeWritten_StillLeavesTheManifestSayingWhyThereIsNone()
    {
        var recent = new RecentLines(byteCapacity: 4096, lineCapacity: 16);
        using var log = ALogKeeping(recent);
        log.CreateLogger("tilly.tills").Write(LogLevel.Warning, "the till jammed");

        var written = AReportWriter(recentLog: recent, newFile: ADiskWithNoRoomFor(CrashReport.LogFileName))
            .Write(ARun(), "simulation", new InvalidOperationException("the till jammed"));

        var reported = TheReportIn(written).GetProperty("recentLog");
        Assert.Multiple(() =>
        {
            Assert.That(reported.GetProperty("file").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(reported.GetProperty("notWritten").GetString(), Is.EqualTo(AFullDisk.NoSpaceLeft));
            Assert.That(File.Exists(Path.Combine(written, CrashReport.LogFileName)), Is.False);
        });
    }

    /// <summary>
    /// A disk with nothing left on it: the report cannot be written at all, and says so to the run that
    /// asked for it rather than leaving half a manifest for a reader to trip over. What the run then does
    /// with the error is the guard's business (<c>Economicon.Quality.Tests.CrashSmokeTests</c>).
    /// </summary>
    [Test]
    public void Write_ToADiskWithNothingLeftOnIt_SaysSoAndLeavesNoHalfWrittenManifest()
    {
        var writer = AReportWriter(newFile: ADiskWithNoRoomFor());

        var stopped = Assert.Throws<IOException>(
            () => writer.Write(ARun(), "frame", new InvalidOperationException("the till jammed")));

        Assert.Multiple(() =>
        {
            Assert.That(stopped?.Message, Is.EqualTo(AFullDisk.NoSpaceLeft));
            Assert.That(
                Directory.GetFiles(_reports, CrashReport.FileName, SearchOption.AllDirectories), Is.Empty);
        });
    }

    /// <summary>
    /// A report writes in its own folder and nowhere else, and never opens the save it names as the way
    /// back or the command log it copies from: both have to be exactly as the run left them (goal.md).
    /// </summary>
    [Test]
    public void Write_WithASaveAndACommandLogInReach_LeavesThemUnchangedAndWritesOnlyInItsOwnFolder()
    {
        var save = Path.Combine(_reports, "harvest.esav");
        var commands = Path.Combine(_reports, "harvest.ecmd");
        File.WriteAllBytes(save, [0x45, 0x53, 0x41, 0x56, 0x01, 0x00]);
        File.WriteAllBytes(commands, [0x45, 0x43, 0x4D, 0x44, 0x07]);
        var recent = new RecentLines(byteCapacity: 4096, lineCapacity: 16);
        using var log = ALogKeeping(recent);
        log.CreateLogger("tilly.tills").Write(LogLevel.Warning, "the till jammed");

        var written = AReportWriter(recentLog: recent).Write(
            ARun(lastGoodSave: save, commandLog: new CommandLogBeingWritten(commands, () => { })),
            "simulation",
            new InvalidOperationException("the till jammed"));

        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllBytes(save), Is.EqualTo(new byte[] { 0x45, 0x53, 0x41, 0x56, 0x01, 0x00 }));
            Assert.That(File.ReadAllBytes(commands), Is.EqualTo(new byte[] { 0x45, 0x43, 0x4D, 0x44, 0x07 }));
            Assert.That(
                Directory.GetFileSystemEntries(_reports), Is.EquivalentTo(new[] { save, commands, written }));
        });
    }

    // A disk with room for nothing, or for everything but one of the report's files so that a failure of one
    // piece of evidence is seen on its own. The file is still made and then refuses every write, as a real
    // disk with nothing left on it does.
    private static Func<string, Stream> ADiskWithNoRoomFor(string? file = null) =>
        path => file is null || string.Equals(Path.GetFileName(path), file, StringComparison.Ordinal)
            ? new AFullDisk(new FileStream(path, FileMode.CreateNew, FileAccess.Write))
            : new FileStream(path, FileMode.CreateNew, FileAccess.Write);

    // Long enough that the steps of a report are told apart, short enough that a test holding one past its
    // share is still a fast test. The split itself is ReportTimeLimit.Default.
    private static ReportTimeLimit AShortLimit() => new(
        Whole: TimeSpan.FromSeconds(2),
        RecentLog: TimeSpan.FromMilliseconds(100),
        CommandLog: TimeSpan.FromMilliseconds(100),
        ModLines: TimeSpan.FromMilliseconds(100));

    private static JsonLinesLog ALogKeeping(RecentLines recent) =>
        new(Stream.Null, world: 1, LogLevel.Information, linesPerTick: 1_000, recent);

    private static string? TheMessageOf(string line)
    {
        using var parsed = JsonDocument.Parse(line);
        return parsed.RootElement.GetProperty("message").GetString();
    }

    /// <summary>
    /// A run that published nothing but what the test is about: the rest is what a run with no game, no
    /// content, nothing saved and nothing recorded leaves behind.
    /// </summary>
    private static CrashedRun ARun(
        CrashFacts? facts = null,
        MachineFacts? machine = null,
        string? lastGoodSave = null,
        CommandLogBeingWritten? commandLog = null) =>
        new(facts ?? NoContentYet)
        {
            Machine = machine ?? new MachineFacts(),
            LastGoodSave = lastGoodSave,
            CommandLog = commandLog,
        };

    private CrashReport AReportWriter(
        long tick = 0,
        RecentLines? recentLog = null,
        ReportTimeLimit? limit = null,
        Func<string, Stream>? newFile = null) =>
        new(_reports, TimeProvider.System, () => tick, recentLog, limit ?? ReportTimeLimit.Default, newFile);

    private static JsonElement TheReportIn(string folder) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, CrashReport.FileName))).RootElement;

    // A real stack trace: an exception that was never thrown has none at all.
    private static InvalidOperationException ErrorThrownAndCaught(InvalidOperationException error)
    {
        try
        {
            throw error;
        }
        catch (InvalidOperationException caught)
        {
            return caught;
        }
    }

    private static InvalidOperationException ErrorsNestedToADepthOf(int depth)
    {
        var error = new InvalidOperationException("the deepest");
        for (var level = 0; level < depth; level++)
        {
            error = new InvalidOperationException(FormattableString.Invariant($"level {level}"), error);
        }

        return error;
    }

    /// <summary>
    /// A run that answers while it is well and, once it is not, fails the way a process out of memory does.
    /// It stands for everything a report would like to ask the game for after the error and must not.
    /// </summary>
    private sealed class RunThatStopsAnswering
    {
        internal const string GameVersion = "1.2.0";
        internal const string Fingerprint = "0x00000000deadbeef";

        private bool _broken;

        internal void Breaks() => _broken = true;

        internal CrashFacts FactsForAReport() => new()
        {
            Game = Answer(GameVersion),
            Mods = [new VersionedId(Answer("econ:markets"), Answer("1.0.0"))],
            Packs = [new VersionedId(Answer("base"), Answer("1.0.0")), new VersionedId(Answer("tilly"), Answer("0.3.1"))],
            ContentFingerprint = Answer(Fingerprint),
        };

        internal long TickReached() => _broken ? throw TheRunIsGone() : 1309;

        private static InvalidOperationException TheRunIsGone() =>
            new("The run cannot answer: this stands for a process out of memory or past a lock of its own.");

        private string Answer(string text) => _broken ? throw TheRunIsGone() : text;
    }
}

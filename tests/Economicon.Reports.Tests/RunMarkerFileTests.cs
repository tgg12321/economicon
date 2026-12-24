// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Reports.Tests;

/// <summary>
/// The marker file of the run this process is: written as the run starts, written again as what a report of
/// it would hold changes, and gone once the run has ended properly.
/// </summary>
public class RunMarkerFileTests
{
    /// <summary>A write goes to a thread from the pool; a second of waiting means it never happened.</summary>
    private static readonly TimeSpan UntilItIsWritten = TimeSpan.FromSeconds(5);

    /// <summary>
    /// How long a write that must not happen is given: far longer than the marker's own thread takes to wake
    /// and write one, and short enough to leave this a fast test.
    /// </summary>
    private static readonly TimeSpan LongEnoughForAWriteThatMustNotHappen = TimeSpan.FromMilliseconds(250);

    private string _reports = string.Empty;
    private int _wroteOn;
    private int _writesTried;

    [SetUp]
    public void MakeAReportsFolder() =>
        _reports = Directory.CreateTempSubdirectory("economicon-run-marker-").FullName;

    [TearDown]
    public void RemoveTheReportsFolder() => Directory.Delete(_reports, recursive: true);

    [Test]
    public void Write_AsARunStarts_LeavesOneMarkerHoldingWhatThatRunsReportIsMadeOf()
    {
        using var marker = new RunMarkerFile(_reports);

        marker.Write(ARunThatHasSavedOnce(), logFile: "runs/today/log.jsonl");

        var written = TheOneMarker();
        Assert.Multiple(() =>
        {
            Assert.That(written.ProcessId, Is.EqualTo(Environment.ProcessId));
            Assert.That(written.Facts.Game, Is.EqualTo("1.4.0"));
            Assert.That(written.LogFile, Is.EqualTo("runs/today/log.jsonl"));
            Assert.That(written.LastGoodSave, Is.EqualTo("saves/harvest.esav"));
            Assert.That(written.MachineFingerprint, Is.EqualTo(RunMarker.FingerprintOfThisMachine()));
        });
    }

    /// <summary>
    /// The frame thread never waits on a disk (goal.md's budget), and a game publishes its save from wherever
    /// it writes one - which may be the frame. So every write after the first goes to a thread of its own.
    /// </summary>
    [Test]
    public void Publish_FromTheThreadTheRunIsOn_WritesTheMarkerOnAnotherThread()
    {
        using var marker = new RunMarkerFile(_reports, NoteTheWriteAndOpen);

        marker.Publish(ARunThatHasSavedOnce(), logFile: null);

        Assert.That(SpinWait.SpinUntil(() => Volatile.Read(ref _wroteOn) != 0, UntilItIsWritten), Is.True);
        Assert.That(Volatile.Read(ref _wroteOn), Is.Not.EqualTo(Environment.CurrentManagedThreadId));
    }

    // What a report of the run would hold changes as the run goes on - content loaded, a mod added, a save
    // written - and what a later start reports is the run as it last was.
    [Test]
    public void Publish_AfterTheRunSavedAgain_LeavesTheLastPictureOfIt()
    {
        using var marker = new RunMarkerFile(_reports);
        marker.Write(ARunThatHasSavedOnce(), logFile: null);

        marker.Publish(ARunThatHasSavedOnce() with { LastGoodSave = "saves/midwinter.esav" }, logFile: null);

        Assert.That(
            SpinWait.SpinUntil(
                () => string.Equals(
                    TheMarkerIfItReads()?.LastGoodSave, "saves/midwinter.esav", StringComparison.Ordinal),
                UntilItIsWritten),
            Is.True);
    }

    /// <summary>
    /// Something reading the marker must not cost the run the next thing it publishes: a start looking for
    /// runs that did not end reads every marker it finds, and so does any tool, while the run it belongs to
    /// goes on publishing. The last thing a run publishes is the one nothing comes after to put right.
    /// </summary>
    [Test]
    public void Publish_WhileSomethingIsReadingTheMarker_StillReachesTheFile()
    {
        using var marker = new RunMarkerFile(_reports);
        marker.Write(ARunThatHasSavedOnce(), logFile: null);
        using var read = new FileStream(
            RunMarkerFile.In(_reports)[0],
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);

        marker.Publish(ARunThatHasSavedOnce() with { LastGoodSave = "saves/midwinter.esav" }, logFile: null);

        Assert.That(
            SpinWait.SpinUntil(
                () => string.Equals(
                    TheMarkerIfItReads()?.LastGoodSave, "saves/midwinter.esav", StringComparison.Ordinal),
                UntilItIsWritten),
            Is.True);
    }

    /// <summary>
    /// A hold nothing may replace the marker through - a tool that opens it without sharing it, a backup -
    /// must not cost the run what it published while that was going on: the picture waits for the file
    /// rather than being thrown away, and reaches it once the hold goes. The last thing a run publishes is
    /// the one nothing comes after to put right.
    /// </summary>
    [TestCase(FileShare.Read)]
    [TestCase(FileShare.None)]
    public void Publish_WhileTheMarkerIsHeldSoNothingMayReplaceIt_ReachesTheFileOnceTheHoldGoes(FileShare how)
    {
        using var marker = new RunMarkerFile(_reports, NoteTheWriteAndOpen);
        marker.Write(ARunThatHasSavedOnce(), logFile: null);

        // Let go of again below, and here as well: a hold this test leaves open would keep the folder from
        // going when an assertion between the two fails.
        using var hold = new FileStream(RunMarkerFile.In(_reports)[0], FileMode.Open, FileAccess.Read, how);
        var triedBeforeTheHold = Volatile.Read(ref _writesTried);

        marker.Publish(ARunThatHasSavedOnce() with { LastGoodSave = "saves/midwinter.esav" }, logFile: null);

        Assert.That(
            SpinWait.SpinUntil(() => Volatile.Read(ref _writesTried) > triedBeforeTheHold + 1, UntilItIsWritten),
            Is.True,
            "a write the hold refused is kept and tried again rather than thrown away");
        hold.Dispose();
        Assert.That(
            SpinWait.SpinUntil(
                () => string.Equals(
                    TheMarkerIfItReads()?.LastGoodSave, "saves/midwinter.esav", StringComparison.Ordinal),
                UntilItIsWritten),
            Is.True,
            "what the run published while the marker was held is in the file once the hold goes");
    }

    [Test]
    public void Remove_OnARunThatEndedProperly_LeavesNothingForALaterStartToFind()
    {
        var marker = new RunMarkerFile(_reports);
        marker.Write(ARunThatHasSavedOnce(), logFile: null);

        marker.Dispose();

        Assert.That(RunMarkerFile.In(_reports), Is.Empty);
    }

    /// <summary>
    /// A run has to start where nothing can be written - its own report says so when it crashes (goal.md) -
    /// so a marker that cannot be written costs the notice and never the run.
    /// </summary>
    [Test]
    public void Write_WhereTheReportsFolderCannotBeMade_LeavesTheRunToGoOn()
    {
        var nowhere = Path.Combine(_reports, "not-a-folder");
        File.WriteAllText(nowhere, "a file stands where the reports folder would go");
        using var marker = new RunMarkerFile(nowhere);

        Assert.DoesNotThrow(() => marker.Write(ARunThatHasSavedOnce(), logFile: null));
        Assert.That(RunMarkerFile.In(nowhere), Is.Empty);
    }

    /// <summary>
    /// Two starts at once - a game and the engine's own tools - must not both report the one run that died:
    /// the marker is taken on by whichever moves it first, and the other finds nothing to move.
    /// </summary>
    [Test]
    public void Claim_OfOneMarkerByTwoStarts_IsWonOnceAndLeavesTheOtherNothing()
    {
        using var marker = new RunMarkerFile(_reports);
        marker.Write(ARunThatHasSavedOnce(), logFile: null);
        var path = RunMarkerFile.In(_reports)[0];

        var first = RunMarkerFile.Claim(path);
        var second = RunMarkerFile.Claim(path);

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.Not.Null);
            Assert.That(second, Is.Null);
            Assert.That(File.Exists(first!), "the start that won it has the marker to report from");
        });
    }

    /// <summary>
    /// A run that crashed wrote its own report before it ended, and the marker it leaves names that folder:
    /// the next start has a report to offer the player and nothing to write (goal.md, "The way back").
    /// </summary>
    [Test]
    public void ItReportedItselfIn_AfterTheRunWroteItsOwnReport_LeavesAMarkerNamingThatFolder()
    {
        using var marker = new RunMarkerFile(_reports);
        marker.Write(ARunThatHasSavedOnce(), logFile: null);

        marker.ItReportedItselfIn(ARunThatHasSavedOnce(), logFile: null, report: "crash-20261224-180407-d0a799");

        var written = TheOneMarker();
        Assert.Multiple(() =>
        {
            Assert.That(written.Report, Is.EqualTo("crash-20261224-180407-d0a799"));
            Assert.That(written.LastGoodSave, Is.EqualTo("saves/harvest.esav"));
        });
    }

    /// <summary>
    /// What the run published before it crashed must never reach the file afterwards: the marker's own thread
    /// has a picture of the run in hand, and a marker without the report would send the next start to write a
    /// second one.
    /// </summary>
    [Test]
    public void Publish_AfterTheRunReportedItself_LeavesTheMarkerNamingTheReport()
    {
        using var marker = new RunMarkerFile(_reports);
        marker.ItReportedItselfIn(ARunThatHasSavedOnce(), logFile: null, report: "crash-20261224-180407-d0a799");

        marker.Publish(ARunThatHasSavedOnce() with { LastGoodSave = "saves/the-broken-state.esav" }, logFile: null);

        Assert.That(
            SpinWait.SpinUntil(
                () => TheMarkerIfItReads() is { LastGoodSave: "saves/the-broken-state.esav" },
                LongEnoughForAWriteThatMustNotHappen),
            Is.False,
            "nothing is written over the marker that names the report");
        Assert.That(TheOneMarker().Report, Is.EqualTo("crash-20261224-180407-d0a799"));
    }

    [Test]
    public void In_AFolderNoRunHasWrittenIn_IsEmptyRatherThanAFailure()
    {
        Assert.That(RunMarkerFile.In(Path.Combine(_reports, "no-such-folder")), Is.Empty);
    }

    private static CrashedRun ARunThatHasSavedOnce() =>
        new(new CrashFacts { Game = "1.4.0" }) { LastGoodSave = "saves/harvest.esav" };

    // Every write the marker makes, and the thread it was made on: a write that was refused and one that
    // was not look the same in the file, so the count is how a test sees that a refused one is tried again.
    private FileStream NoteTheWriteAndOpen(string path)
    {
        Volatile.Write(ref _wroteOn, Environment.CurrentManagedThreadId);
        Interlocked.Increment(ref _writesTried);
        return new FileStream(path, FileMode.Create, FileAccess.Write);
    }

    private RunMarker TheOneMarker()
    {
        Assert.That(
            SpinWait.SpinUntil(() => TheMarkerIfItReads() is not null, UntilItIsWritten),
            Is.True,
            "a marker this build wrote is one it can read");
        return TheMarkerIfItReads()!;
    }

    // None while the marker is being moved into place, which is the one moment a reader cannot open it.
    private RunMarker? TheMarkerIfItReads()
    {
        var markers = RunMarkerFile.In(_reports);
        Assert.That(markers, Has.Length.LessThan(2), "one run, one marker");
        if (markers.Length != 1)
        {
            return null;
        }

        try
        {
            // Shared for replacing, as the engine reads a marker: a read that held the file would cost the
            // run that is writing it the marker it was writing.
            using var file = new FileStream(
                markers[0], FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var bytes = new byte[file.Length];
            file.ReadExactly(bytes);
            return RunMarker.Parse(bytes);
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            // The moment between the marker's name being taken away and the new file being moved into it:
            // Windows refuses to open a name whose file is waiting to go. There is no marker to read then,
            // which is what none means here, as it does for every other read that cannot be made.
            return null;
        }
    }
}

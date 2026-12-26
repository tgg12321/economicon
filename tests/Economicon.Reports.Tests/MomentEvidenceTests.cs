// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Reports.Tests;

/// <summary>
/// Writing the two pieces of evidence a moment report gathers itself: the save of the state the simulation
/// copied at a boundary of its own, and the run's recent log. Both run on a thread the host hands in, never
/// on the frame's and never on the simulation's, because the compressing, the filtering and the files are
/// the whole cost of them (goal.md, "Capture stays off the frame's critical path").
/// </summary>
public class MomentEvidenceTests
{
    private string _reports = string.Empty;

    [SetUp]
    public void MakeAReportsFolder() =>
        _reports = Directory.CreateTempSubdirectory("economicon-moment-evidence-").FullName;

    [TearDown]
    public void RemoveTheReportsFolder() => Directory.Delete(_reports, recursive: true);

    /// <summary>
    /// The copy the simulation handed over writes itself into the report's own save file, on this thread,
    /// and the answer names the tick the copy stands at - which is the simulation's and not the picture's.
    /// </summary>
    [Test]
    public void TheSaveWritten_WritesTheCopiedStateBesideTheManifest_AndNamesTheTickItStandsAt()
    {
        var report = MomentReport.Begun(_reports, AClock());
        var copied = new StateOfTheMoment(Tick: 9, to => to.Write("the world at tick 9"u8), NotCopied: null);

        var save = report.TheSaveWritten(copied);

        Assert.Multiple(() =>
        {
            Assert.That(save, Is.EqualTo(new SaveOfTheMoment(Tick: 9, NotWritten: null)));
            Assert.That(File.ReadAllText(report.Save), Is.EqualTo("the world at tick 9"));
        });
    }

    /// <summary>
    /// A simulation that could not copy its state - a world that faulted, a copy refused because every
    /// pooled one is still being written - costs the save and never the report: the tick is still named, so
    /// a reader knows where the run stood, and no file is named for one to go looking for.
    /// </summary>
    [Test]
    public void TheSaveWritten_WithAStateTheSimulationCouldNotCopy_WritesNoSaveAndSaysWhy()
    {
        var report = MomentReport.Begun(_reports, AClock());
        var refused = new StateOfTheMoment(Tick: 9, Write: null, "every pooled copy was still being written");

        var save = report.TheSaveWritten(refused);

        Assert.Multiple(() =>
        {
            Assert.That(save.NotWritten, Is.EqualTo("every pooled copy was still being written"));
            Assert.That(save.Tick, Is.EqualTo(9));
            Assert.That(File.Exists(report.Save), Is.False);
            Assert.That(
                report.TheSaveWritten(default).NotWritten,
                Is.Not.Null.And.Not.Empty,
                "a copy that says nothing of itself still leaves a reason rather than a silent gap");
        });
    }

    /// <summary>
    /// Half a save is not a save: a disk that fills while one is being written leaves the folder without it
    /// and the manifest saying why, so a reader never loads a file that stops in the middle of a world.
    /// </summary>
    [Test]
    public void TheSaveWritten_WithASaveThatCannotBeWritten_LeavesNoHalfSaveBehindAndSaysWhy()
    {
        var report = MomentReport.Begun(_reports, AClock(), ADiskWithNoRoom);
        var copied = new StateOfTheMoment(Tick: 9, to => to.Write("the world at tick 9"u8), NotCopied: null);

        var save = report.TheSaveWritten(copied);

        Assert.Multiple(() =>
        {
            Assert.That(save.NotWritten, Is.EqualTo(AFullDisk.NoSpaceLeft));
            Assert.That(File.Exists(report.Save), Is.False);
        });
    }

    /// <summary>
    /// The lines the run kept in memory go into the report straight from the ring, so a report never waits
    /// on the log's own writer thread or asks it to flush: the lines in the file are the ones the ring held.
    /// </summary>
    [Test]
    public void TheRecentLogWritten_CopiesTheRingsLines_AndNamesTheRangeItKept()
    {
        var report = MomentReport.Begun(_reports, AClock());
        var ring = new RecentLines(byteCapacity: 4096, lineCapacity: 16);
        using var log = ALogKeeping(ring);
        var logger = log.CreateLogger("tilly.tills");
        logger.Write(LogLevel.Information, "the till opened");
        logger.Write(LogLevel.Warning, "the till jammed");

        var copied = report.TheRecentLogWritten(ring, TimeSpan.FromSeconds(1));

        var lines = File.ReadAllLines(report.Log);
        Assert.Multiple(() =>
        {
            Assert.That(copied, Is.EqualTo(new RecentLogCopy(new RecentLinesKept(1, 2, 0), NotWritten: null)));
            Assert.That(lines, Has.Length.EqualTo(2));
            Assert.That(TheMessageOf(lines[0]), Is.EqualTo("the till opened"));
            Assert.That(TheMessageOf(lines[1]), Is.EqualTo("the till jammed"));
        });
    }

    /// <summary>
    /// What fell off the front of the ring to make room is part of what a reader has to know: the manifest
    /// says how many lines of the run's log never reached the report.
    /// </summary>
    [Test]
    public void TheRecentLogWritten_NamesTheLinesThatFellOffTheFrontOfTheRing()
    {
        var report = MomentReport.Begun(_reports, AClock());
        var ring = new RecentLines(byteCapacity: 4096, lineCapacity: 2);
        using var log = ALogKeeping(ring);
        var logger = log.CreateLogger("tilly.tills");
        logger.Write(LogLevel.Information, "the till opened");
        logger.Write(LogLevel.Information, "a customer paid");
        logger.Write(LogLevel.Warning, "the till jammed");

        var copied = report.TheRecentLogWritten(ring, TimeSpan.FromSeconds(1));

        Assert.That(copied.Kept, Is.EqualTo(new RecentLinesKept(FirstLine: 2, LastLine: 3, LinesNotKept: 1)));
    }

    /// <summary>
    /// A log holds whatever the run logged, which is sometimes a path under the player's home folder. The
    /// copy passes through the same filter as the manifest's own text.
    /// </summary>
    [Test]
    public void TheRecentLogWritten_PutsNoPrivateTextInTheLinesItCopies()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var report = MomentReport.Begun(_reports, AClock());
        var ring = new RecentLines(byteCapacity: 4096, lineCapacity: 16);
        using var log = ALogKeeping(ring);
        log.CreateLogger("tilly.saves").Write(LogLevel.Information, "loaded {Save}", $"{home}/harvest.esav");

        report.TheRecentLogWritten(ring, TimeSpan.FromSeconds(1));

        Assert.That(
            File.ReadAllText(report.Log),
            Does.Contain($"{PrivateText.HomeFolder}/harvest.esav").And.Not.Contain(home));
    }

    /// <summary>
    /// The lines are evidence, never a reason for the report itself to be late or missing: a disk that will
    /// not take them costs the log its line of the manifest and leaves no part of a file behind.
    /// </summary>
    [Test]
    public void TheRecentLogWritten_WithALogThatCannotBeWritten_WritesNoLogAndSaysWhy()
    {
        var report = MomentReport.Begun(_reports, AClock(), ADiskWithNoRoom);
        var ring = new RecentLines(byteCapacity: 4096, lineCapacity: 16);
        using var log = ALogKeeping(ring);
        log.CreateLogger("tilly.tills").Write(LogLevel.Warning, "the till jammed");

        var copied = report.TheRecentLogWritten(ring, TimeSpan.FromSeconds(1));

        Assert.Multiple(() =>
        {
            Assert.That(copied.Kept, Is.Null);
            Assert.That(copied.NotWritten, Is.EqualTo(AFullDisk.NoSpaceLeft));
            Assert.That(File.Exists(report.Log), Is.False);
        });
    }

    private static StandingClock AClock() =>
        new(new DateTimeOffset(2026, 12, 25, 10, 15, 30, TimeSpan.Zero));

    private static Stream ADiskWithNoRoom(string path) => new AFullDisk(File.Create(path));

    private static JsonLinesLog ALogKeeping(RecentLines recent) =>
        new(Stream.Null, world: 1, LogLevel.Information, linesPerTick: 1_000, recent);

    private static string? TheMessageOf(string line)
    {
        using var parsed = JsonDocument.Parse(line);
        return parsed.RootElement.GetProperty("message").GetString();
    }
}

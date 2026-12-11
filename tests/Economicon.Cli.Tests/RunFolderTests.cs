// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The folder one run writes into: named by an ID no run reuses, and holding files no run writes over. Both
/// verbs that leave a run folder go through this.
/// </summary>
public class RunFolderTests
{
    [Test]
    public void New_TwiceUnderOneClockThatStandsStill_MakesAFolderForEachRun()
    {
        using var runs = RunsFolder.Create();
        var clock = new StandingClock();

        var first = RunFolder.New(runs.Path, clock);
        var second = RunFolder.New(runs.Path, clock);

        Assert.Multiple(() =>
        {
            Assert.That(first.RunId, Is.Not.EqualTo(second.RunId));
            Assert.That(runs.Runs(), Is.EqualTo(new[] { first.Path, second.Path }.Order(StringComparer.Ordinal)));
        });
    }

    // The ID carries the second the run started, so the folders of a day's runs sort by time.
    [Test]
    public void New_NamesTheFolderAfterTheSecondTheRunStarted()
    {
        using var runs = RunsFolder.Create();

        var folder = RunFolder.New(runs.Path, new FakeClock(new DateTimeOffset(2026, 12, 10, 18, 4, 5, TimeSpan.Zero)));

        Assert.That(folder.RunId, Does.StartWith("20261210-180405-"));
    }

    // A run adds to what the runs folder holds and never replaces any of it, whatever the ID it was given.
    [Test]
    public void CreateFile_OfANameTheFolderAlreadyHolds_Throws()
    {
        using var runs = RunsFolder.Create();
        var folder = RunFolder.New(runs.Path, new StandingClock());
        using (folder.CreateFile("report.json"))
        {
        }

        Assert.That(() => folder.CreateFile("report.json"), Throws.TypeOf<IOException>());
    }
}

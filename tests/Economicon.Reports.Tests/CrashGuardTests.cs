// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Reports.Tests;

/// <summary>
/// What a guard holds about the run while nothing is wrong. What it does when something is - write the report
/// and end the process - is seen in a process of its own (<c>Economicon.Quality.Tests.CrashSmokeTests</c>),
/// because a guard that reported here would take the test run down with it.
/// </summary>
public class CrashGuardTests
{
    private string _reports = string.Empty;

    [SetUp]
    public void MakeAReportsFolder() =>
        _reports = Directory.CreateTempSubdirectory("economicon-crash-guard-").FullName;

    [TearDown]
    public void RemoveTheReportsFolder() => Directory.Delete(_reports, recursive: true);

    private CrashGuard AGuard() => CrashGuard.Install(_reports, TimeProvider.System, () => 0);

    // The run publishes what it has loaded as it loads it, and a crash names whatever came last: content
    // arrives long after the guard is installed, and a mod may arrive later still.
    [Test]
    public void Facts_AfterTheRunPublishesWhatItLoaded_AreWhatItPublished()
    {
        using var guard = AGuard();
        var loaded = new CrashFacts { Game = "1.2.0", Packs = [new VersionedId("base", "1.0.0")] };

        guard.Facts = loaded;

        Assert.That(guard.Facts, Is.SameAs(loaded));
    }

    // A program that crashes before it loads anything - the engine's own tools - still has facts to write, so
    // no report has to deal with there being none.
    [Test]
    public void Facts_BeforeARunHasPublishedAnything_AreEmptyRatherThanMissing()
    {
        using var guard = AGuard();

        Assert.Multiple(() =>
        {
            Assert.That(guard.Facts.Game, Is.Null);
            Assert.That(guard.Facts.ContentFingerprint, Is.Null);
            Assert.That(guard.Facts.Packs, Is.Empty);
            Assert.That(guard.Facts.Mods, Is.Empty);
        });
    }

    // The way back after a crash is a save of a world that was still well. The run tells the guard about
    // each one it writes, and the report names the last of them.
    [Test]
    public void SaveWritten_FromARunThatIsWell_BecomesTheLastGoodSave()
    {
        using var guard = AGuard();

        guard.SaveWritten("saves/midsummer.esav");
        guard.SaveWritten("saves/harvest.esav");

        Assert.That(guard.LastGoodSave, Is.EqualTo("saves/harvest.esav"));
    }

    /// <summary>
    /// A faulted world is not trusted (goal.md): a save written from one would send the player back into the
    /// state that broke. The last save of a world that was well stays the way back.
    /// </summary>
    [Test]
    public void SaveWritten_AfterTheWorldFaulted_IsNotRecordedAndTheSaveBeforeItStays()
    {
        using var guard = AGuard();
        guard.SaveWritten("saves/harvest.esav");

        guard.WorldFaulted();
        guard.SaveWritten("saves/the-broken-state.esav");

        Assert.That(guard.LastGoodSave, Is.EqualTo("saves/harvest.esav"));
    }

    [Test]
    public void LastGoodSave_OfARunThatHasSavedNothing_IsNotKnown()
    {
        using var guard = AGuard();

        Assert.That(guard.LastGoodSave, Is.Null);
    }

    [Test]
    public void SaveWritten_WithNoPathAtAll_IsRefusedWhereTheMistakeIs()
    {
        using var guard = AGuard();

        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentNullException>(() => guard.SaveWritten(null!));
            Assert.Throws<ArgumentException>(() => guard.SaveWritten(string.Empty));
        });
    }

    // Refused where the mistake is, not in the dying process that would have written the report.
    [Test]
    public void Facts_PublishedAsNothingAtAll_AreRefused()
    {
        using var guard = AGuard();

        Assert.Throws<ArgumentNullException>(() => guard.Facts = null!);
    }
}

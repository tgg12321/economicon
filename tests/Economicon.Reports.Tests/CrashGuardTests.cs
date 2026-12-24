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

    // Refused where the mistake is, not in the dying process that would have written the report.
    [Test]
    public void Facts_PublishedAsNothingAtAll_AreRefused()
    {
        using var guard = AGuard();

        Assert.Throws<ArgumentNullException>(() => guard.Facts = null!);
    }
}

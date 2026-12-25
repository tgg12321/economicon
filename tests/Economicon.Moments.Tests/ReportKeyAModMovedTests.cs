// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Platform;
using NUnit.Framework;

namespace Economicon.Moments.Tests;

/// <summary>
/// The key a report is collected on is a binding def like any other, so a pack loaded after the engine's own
/// moves it: the key the mod names starts a report and the key the engine's pack bound starts nothing
/// (goal.md, "The feature works through mods and across games").
/// </summary>
/// <remarks>
/// Not run beside another fixture: this opens a game host and injects input into it, and one process holds
/// one SDL app, whose event queue every host in it reads.
/// </remarks>
[NonParallelizable]
public class ReportKeyAModMovedTests
{
    private string _reports = string.Empty;

    [SetUp]
    public void MakeAReportsFolder() =>
        _reports = Directory.CreateTempSubdirectory("economicon-moment-rebound-").FullName;

    [TearDown]
    public void RemoveTheReportsFolder() => Directory.Delete(_reports, recursive: true);

    /// <summary>
    /// A mod whose only def patches the report's binding moves the report onto its own key: that key starts
    /// one report, and the key the engine's pack bound starts none. Without the second half a mod that
    /// patched nothing at all would pass, because the engine's own key would go on working.
    /// </summary>
    [Test]
    public void WhatTheReportTook_WithAModsPackPatchingTheBinding_IsOnTheModsKeyAndNoLongerOnThePacksOwn()
    {
        var thePacksOwnKey = TheKeyTheReportPackBindsOnItsOwn();
        using var game = new GameThatReportsAMoment(_reports, mods: TestPackFolder.MomentKeyMod);

        game.Press(thePacksOwnKey);
        var thePacksOwnKeyStartedOne = game.Reporting.Collecting is not null;
        game.Press(game.TheReportKey);

        Assert.Multiple(() =>
        {
            Assert.That(game.TheReportKey, Is.Not.EqualTo(Key.Unknown), "the mod's binding was read");
            Assert.That(game.TheReportKey, Is.Not.EqualTo(thePacksOwnKey), "and it moved the key");
            Assert.That(thePacksOwnKeyStartedOne, Is.False, "the key the engine's pack bound starts nothing");
            Assert.That(game.Reporting.Collecting, Is.Not.Null, "and the mod's own key starts a report");
            Assert.That(
                Directory.GetDirectories(_reports),
                Has.Length.EqualTo(1),
                "one folder, for the one press that was the report's");
        });
    }

    // The key the engine's own pack binds with no mod over it, read through the same loading path and no
    // host at all: what the mod's patch has to have changed.
    private static Key TheKeyTheReportPackBindsOnItsOwn()
    {
        var load = LoadedReportPack.Read();
        Assert.That(load.Load.Errors, Is.Empty, load.Faults());
        Assert.That(
            load.Bindings.TryKey(MomentReporting.ReportAction, out var key),
            Is.True,
            "the engine's own pack binds the report to a key");
        return key;
    }
}

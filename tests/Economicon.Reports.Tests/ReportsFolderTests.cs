// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Reports.Tests;

/// <summary>
/// Where a game's crash reports go when it does not say. Each system has its own place for the kind of file
/// that outlives a crash, and each game gets a folder of its own there.
/// </summary>
public class ReportsFolderTests
{
    [Test]
    public void Default_PutsEachGamesReportsInAFolderOfItsOwn()
    {
        var folder = ReportsFolder.Default("Tilly");

        Assert.Multiple(() =>
        {
            Assert.That(Path.IsPathFullyQualified(folder), Is.True, folder);
            Assert.That(folder, Does.EndWith(Path.Combine("Tilly", ReportsFolder.Name)));
            Assert.That(folder, Is.Not.EqualTo(ReportsFolder.Default("Economicon")));
        });
    }

    [Test]
    public void Default_ForAGameWithNoName_SaysWhatWasWrong()
    {
        var refused = Assert.Throws<ArgumentException>(() => ReportsFolder.Default(" "));

        Assert.That(refused.Message, Does.Contain("game"));
    }

    // The XDG base directory specification: "If $XDG_STATE_HOME is either not set or empty, a default equal
    // to $HOME/.local/state should be used."
    [Test]
    public void StateHomeOf_WithNoStateFolderNamed_IsTheSpecsDefaultUnderTheHomeFolder()
    {
        Assert.Multiple(() =>
        {
            Assert.That(
                ReportsFolder.StateHomeOf(null, "/home/tilly"),
                Is.EqualTo(Path.Combine("/home/tilly", ".local", "state")));
            Assert.That(
                ReportsFolder.StateHomeOf(string.Empty, "/home/tilly"),
                Is.EqualTo(Path.Combine("/home/tilly", ".local", "state")));
        });
    }

    [Test]
    public void StateHomeOf_WithAStateFolderNamed_UsesIt() =>
        Assert.That(ReportsFolder.StateHomeOf("/var/lib/tilly", "/home/tilly"), Is.EqualTo("/var/lib/tilly"));

    // The same specification: "All paths set in these environment variables must be absolute. If an
    // implementation encounters a relative path in any of these variables it should consider the path invalid
    // and ignore it."
    [Test]
    public void StateHomeOf_WithAStateFolderThatIsNotAFullPath_IgnoresIt() =>
        Assert.That(
            ReportsFolder.StateHomeOf("state", "/home/tilly"),
            Is.EqualTo(Path.Combine("/home/tilly", ".local", "state")));
}

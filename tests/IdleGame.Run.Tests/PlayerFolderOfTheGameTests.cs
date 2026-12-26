// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace IdleGame.Run.Tests;

/// <summary>
/// Where a run keeps the player's own settings. A run handed a folder reaches the place this system keeps a
/// game's files on no path at all, which is what lets every test of this game run without touching the
/// folder of whoever is playing on the machine (work/m7-idle-game/plan.json, T8).
/// </summary>
public class PlayerFolderOfTheGameTests
{
    [Test]
    public void ThePlayerFolder_WithAFolderOnTheLine_IsThatFolderAndNotWhereTheSystemKeepsTheGames()
    {
        var handed = Path.Combine(Path.GetTempPath(), "economicon-idle-player-folder-test");

        var folder = IdleGameRun.ThePlayerFolder(
            new IdleGameArguments(1, 1, PlayerFolder: handed));

        Assert.Multiple(() =>
        {
            Assert.That(folder.Path, Is.EqualTo(handed));
            Assert.That(
                folder.Path,
                Is.Not.EqualTo(IdleGameRun.ThePlayerFolder(new IdleGameArguments(1, 1)).Path),
                "a handed folder is never the real one");
        });
    }

    // Under whatever the system calls its per-user place, and never the folder the program runs from, which
    // an installed game may not write to.
    [Test]
    public void ThePlayerFolder_WithNoneOnTheLine_IsUnderThePerUserPlaceAndNotBesideTheProgram()
    {
        var folder = IdleGameRun.ThePlayerFolder(new IdleGameArguments(1, 1));

        Assert.Multiple(() =>
        {
            Assert.That(
                folder.Path,
                Does.StartWith(Environment.GetFolderPath(
                    Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify)));
            Assert.That(folder.Path, Does.Not.StartWith(AppContext.BaseDirectory));
        });
    }
}

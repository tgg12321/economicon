// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Platform.Tests;

/// <summary>
/// Where a game's player settings are written: the system's own per-user place under the game's name, and
/// never the folder the program was installed into, which a player may not even be able to write to
/// (work/window-settings/plan.json, T1).
/// </summary>
internal sealed class PlayerFolderTests
{
    private const string Game = "tradegame";

    [Test]
    public void ForGame_AGameName_IsUnderTheUsersOwnPlaceAndNotTheProgramsFolder()
    {
        var folder = PlayerFolder.ForGame(Game);

        Assert.Multiple(() =>
        {
            Assert.That(Path.IsPathFullyQualified(folder.Path), Is.True, folder.Path);
            Assert.That(Path.GetFileName(folder.Path), Is.EqualTo(Game));
            Assert.That(
                folder.Path,
                Does.StartWith(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)),
                "the player's settings belong to the user, not to the machine");
            Assert.That(
                folder.Path,
                Does.Not.StartWith(AppContext.BaseDirectory),
                "the program's own folder is read-only for a player who installed the game");
        });
    }

    [Test]
    public void ForGame_TheRealFolder_IsNotTouchedUntilSomethingIsWritten()
    {
        var folder = PlayerFolder.ForGame("economicon-a-game-nobody-installed");

        Assert.That(Directory.Exists(folder.Path), Is.False, "asking where the folder is may not create it");
    }

    [TestCase("", TestName = "ForGame_NoName_Refuses")]
    [TestCase("  ", TestName = "ForGame_Blank_Refuses")]
    [TestCase("../elsewhere", TestName = "ForGame_APathAndNotAName_Refuses")]
    [TestCase("trade/game", TestName = "ForGame_ANameWithASeparator_Refuses")]
    public void ForGame_SomethingThatIsNotAGamesName_Refuses(string game)
    {
        var refusal = Assert.Throws<ArgumentException>(() => PlayerFolder.ForGame(game));

        Assert.That(refusal!.Message, Does.Contain("game"));
    }

    [Test]
    public void At_AFolderOfItsOwn_IsThatFolderAndNotTheRealOne()
    {
        var path = Path.Combine(Path.GetTempPath(), $"economicon-player-folder-{Guid.NewGuid():N}");

        var folder = PlayerFolder.At(path);

        Assert.Multiple(() =>
        {
            Assert.That(folder.Path, Is.EqualTo(path));
            Assert.That(folder.Path, Is.Not.EqualTo(PlayerFolder.ForGame(Game).Path));
        });
    }

    [Test]
    public void File_AFileName_IsInTheFolder()
    {
        var folder = PlayerFolder.At(Path.Combine(Path.GetTempPath(), "economicon-player-folder-file"));

        Assert.That(folder.File("settings.json"), Is.EqualTo(Path.Combine(folder.Path, "settings.json")));
    }
}

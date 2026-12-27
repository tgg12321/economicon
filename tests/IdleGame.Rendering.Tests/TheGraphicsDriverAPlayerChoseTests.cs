// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Host;
using Economicon.Platform;
using IdleGame.Run;
using NUnit.Framework;

namespace IdleGame.Rendering.Tests;

/// <summary>
/// The whole path a player's choice of graphics driver takes in a real game: their own settings file, the
/// game's settings registry, and the device the run comes up on
/// (work/gpu-driver-choice/goal.md, <i>Done when</i>).
/// </summary>
/// <remarks>
/// The driver is named in the player's file and on no command line, which is how a player names one: the run
/// is given a folder and a seed and nothing about graphics at all. Each run opens a GPU device, so these run
/// where a device exists, over a player folder of the test's own.
/// </remarks>
[NonParallelizable]
public class TheGraphicsDriverAPlayerChoseTests
{
    // A name SDL has no backend for, which is how a choice this system does not offer reaches a start: a
    // settings file written on another machine, or on this one before a driver was removed.
    private const string NoSuchDriver = "no-such-driver";

    // A folder of its own for each case, so no file one run left can answer for another.
    private SavesOfItsOwn _saves = null!;

    [SetUp]
    public void GiveTheRunFoldersOfItsOwn() => _saves = new SavesOfItsOwn();

    [TearDown]
    public void RemoveWhatTheRunWrote() => _saves.Dispose();

    // The driver SDL itself tries first is the one a machine that can draw at all comes up on, so this is
    // where the chain is followed all the way to the device. It catches a run that reads the saved choice
    // and then opens its device without it, and a chosen driver that keeps the game from starting.
    [Test]
    public void AStartOverASettingsFileNamingADriverThisSystemOffers_ComesUpOnThatDriver()
    {
        var chosen = GameHost.GpuDrivers[0];
        WriteASettingsFileNaming(chosen);

        using var game = IdleGameRun.Open(ALine(), IdleGameRun.BesideTheProgram);

        Assert.Multiple(() =>
        {
            Assert.That(game.Choices.GpuDriver, Is.EqualTo(chosen), "the choice the file holds");
            Assert.That(game.Host.GpuStart.AskedFor, Is.EqualTo(chosen), "and the driver the run asked for");
            Assert.That(game.Host.GpuStart.Used, Is.EqualTo(chosen), "and the one the device runs on");
            Assert.That(game.Host.GpuStart.FellBack, Is.False);
            Assert.That(game.Host.GpuBackend, Is.EqualTo(chosen));
        });
    }

    // The last driver the system offers is the one the platform's own order does not put first, so asking
    // SDL for it proves the player's choice came before that order and not merely beside it. What the device
    // ends up on is left to the machine: a system may name a driver it cannot create a device on, which is
    // the fallback the goal asks for and not this test's business.
    [Test]
    public void AStartOverASettingsFileNamingADriver_AsksSdlForItBeforeThePlatformsOwnOrder()
    {
        var chosen = GameHost.GpuDrivers[^1];
        WriteASettingsFileNaming(chosen);

        using var game = IdleGameRun.Open(ALine(), IdleGameRun.BesideTheProgram);

        Assert.Multiple(() =>
        {
            Assert.That(game.Choices.GpuDriver, Is.EqualTo(chosen), "the choice the file holds");
            Assert.That(game.Host.GpuStart.AskedFor, Is.EqualTo(chosen), "is the first driver asked for");
            Assert.That(game.Host.GpuBackend, Is.EqualTo(game.Host.GpuStart.Used), "and the run came up");
            Assert.That(GameHost.GpuDrivers, Does.Contain(game.Host.GpuStart.Used));
        });
    }

    // A choice this system does not offer must never keep the game from starting (goal.md, *Done when*). The
    // registry refuses a driver that is no option, so the run comes down the platform's own order instead and
    // its report says which driver it got; the file is kept beside the live one, so the player's own choice
    // is not quietly written over by the next save on the machine that cannot honour it.
    [Test]
    public void AStartOverASettingsFileNamingADriverThisSystemDoesNotOffer_StillComesUpAndSaysOnWhat()
    {
        WriteASettingsFileNaming(NoSuchDriver);

        using var game = IdleGameRun.Open(ALine(), IdleGameRun.BesideTheProgram);

        Assert.Multiple(() =>
        {
            Assert.That(game.Choices.GpuDriver, Is.Null, "no driver this system does not offer is in force");
            Assert.That(GameHost.GpuDrivers, Does.Contain(game.Host.GpuStart.Used));
            Assert.That(game.Host.GpuBackend, Is.EqualTo(game.Host.GpuStart.Used), "and the run came up");
            Assert.That(game.Host.GpuStart.FellBack, Is.False, "down the platform's own order, nothing tried twice");
            Assert.That(
                File.Exists(Path.Combine(_saves.Player, SettingsFile.NameWhenItIsKeptAside)),
                Is.True,
                "the file the run could not read whole is kept beside the live one");
        });
    }

    // The player's own file, holding one setting: the graphics driver, under the ID the engine declares it
    // with and at the format version this build writes. Written by hand because a file a machine cannot
    // honour is one no run on that machine could have saved.
    private void WriteASettingsFileNaming(string driver)
    {
        Directory.CreateDirectory(_saves.Player);
        File.WriteAllText(
            Path.Combine(_saves.Player, SettingsFile.Name),
            $$$"""
                {"formatVersion": {{{SettingsFile.Format}}}, "settings": {"{{{GpuDriverSetting.Id}}}": "{{{driver}}}"}}
                """);
    }

    // A line that names no driver and no size: what the run opens on comes from the player's file alone.
    private IdleGameArguments ALine() =>
        new(IdleGameArguments.FewestTicks,
            IdleGameArguments.DefaultSeed,
            Report: null,
            Saves: _saves.Folder,
            AutosaveSeconds: 0,
            PlayerFolder: _saves.Player);
}

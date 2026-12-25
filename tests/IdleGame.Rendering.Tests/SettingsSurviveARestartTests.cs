// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Platform;
using IdleGame.Run;
using NUnit.Framework;

namespace IdleGame.Rendering.Tests;

/// <summary>
/// What a second start of the program over the same player folder opens with: the interface size, the
/// window size and the keys the previous run's player moved the game's actions onto
/// (work/m7-idle-game/goal.md, <i>Settings survive a restart</i>).
/// </summary>
/// <remarks>
/// Each run opens a GPU device, so these run where a device exists. Both runs are handed a player folder of
/// the test's own: nothing here reads or writes the folder of whoever is logged in on the machine.
/// </remarks>
[NonParallelizable]
public class SettingsSurviveARestartTests
{
    // The key nothing in the game's own pack binds, so a key read back as this one was read from the file
    // rather than from the pack.
    private const Key ThePlayersKey = Key.Z;

    // How large the player asked for the interface, which is no percentage the engine opens at.
    private const int TheirScale = 175;

    private readonly SavesOfItsOwn _saves = new();

    [OneTimeTearDown]
    public void RemoveWhatTheRunsWrote() => _saves.Dispose();

    [Test]
    public void SecondStart_OverThePlayerFolderTheFirstRunLeft_OpensWithWhatThePlayerChose()
    {
        var chosenSize = WhatTheFirstRunChose();

        using var game = IdleGameRun.Open(ALine(), IdleGameRun.BesideTheProgram);

        Assert.Multiple(() =>
        {
            Assert.That(
                game.Choices.WindowSizeInForce, Is.EqualTo(chosenSize), "the window size the first run chose");
            Assert.That(game.Host.Size, Is.EqualTo(game.Choices.WindowSize), "and the window opened at it");
            Assert.That(game.Choices.Engine.InterfaceScalePercent, Is.EqualTo(TheirScale));
            Assert.That(game.Host.Bindings.TryKey(IdleModule.BuyWorkshop, out var key), Is.True);
            Assert.That(key, Is.EqualTo(ThePlayersKey), "the key the first run's player moved it onto");
        });
    }

    // A player's own key acts over every key the packs bound the action to, and putting it back gives the
    // pack's key back - which must still be true at the next start, or a reset would not survive one.
    [Test]
    public void SecondStart_AfterTheKeyWasPutBack_OpensWithTheKeyThePackBinds()
    {
        _ = WhatTheFirstRunChose();
        using (var undoing = IdleGameRun.Open(ALine(), IdleGameRun.BesideTheProgram))
        {
            Assert.That(undoing.Host.Bindings.ResetBinding(IdleModule.BuyWorkshop), Is.True);
            undoing.Frame();
        }

        using var game = IdleGameRun.Open(ALine(), IdleGameRun.BesideTheProgram);

        Assert.Multiple(() =>
        {
            Assert.That(game.Host.Bindings.TryKey(IdleModule.BuyWorkshop, out var key), Is.True);
            Assert.That(key, Is.EqualTo(Key.B), "the key samples/IdleGameKeys binds it to");
        });
    }

    // The run that chooses: it changes each setting, moves an action onto a key of its own, and draws one
    // frame, which is where the host hands the changes to the file. Giving the run up waits for that write.
    private string WhatTheFirstRunChose()
    {
        using var game = IdleGameRun.Open(ALine(), IdleGameRun.BesideTheProgram);
        _ = game.Choices.ChooseTheNextWindowSize();
        _ = game.Choices.ScaleTheInterface(TheirScale);
        game.Host.Bindings.Rebind(IdleModule.BuyWorkshop, ThePlayersKey);
        game.Frame();
        return game.Choices.WindowSizeInForce;
    }

    // A line that names no size at all, so what the window opens at is the player's own setting and nothing
    // else. The save slots and the player folder are this test's own.
    private IdleGameArguments ALine() =>
        new(IdleGameArguments.FewestTicks,
            IdleGameArguments.DefaultSeed,
            Report: null,
            Saves: _saves.Folder,
            AutosaveSeconds: 0,
            PlayerFolder: _saves.Player);
}

// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Platform;
using IdleGame.Run;
using NUnit.Framework;

namespace IdleGame.Rendering.Tests;

/// <summary>
/// The player's own settings are no part of the world: two runs of one world whose interface size, window
/// size and keys all differ stand in the same state at the same tick (work/m7-idle-game/plan.json, T8).
/// That no simulation assembly can reach the registry at all is held apart from this, by the reference rule
/// in Economicon.Quality.Tests (PresentationArchitectureTests).
/// </summary>
/// <remarks>
/// Each run opens a GPU device, so these run where a device exists, and each is handed a player folder of
/// its own: nothing here reads or writes the folder of whoever is logged in on the machine.
/// </remarks>
[NonParallelizable]
public class SettingsNeverReachTheWorldTests
{
    /// <summary>The tick both runs are compared at, which the game reaches in a fraction of a second.</summary>
    private const long TheTickCompared = 6;

    /// <summary>How large one of the players asked for the interface, which is no size the engine opens at.</summary>
    private const int TheirScale = 175;

    /// <summary>The key nothing in the game's own pack binds, so the two runs really answer to different keys.</summary>
    private const Key TheirKey = Key.Z;

    /// <summary>
    /// How long a run may draw before a test gives up on the hash it asked for. Far past the fraction of a
    /// second these ticks take, and there only so that a run that never answers fails rather than hangs.
    /// </summary>
    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(20);

    private readonly SavesOfItsOwn _saves = new();

    [OneTimeTearDown]
    public void RemoveWhatTheRunsWrote() => _saves.Dispose();

    [Test]
    public void StateHash_OfTwoRunsOfOneWorldWhosePlayerSettingsDiffer_IsTheSame()
    {
        var theirs = this.APlayerFolder("their-own");
        ChooseEverySetting(theirs);

        var opened = this.WhatARunStandsIn(this.APlayerFolder("as-it-opens"));
        var chosen = this.WhatARunStandsIn(theirs);

        Assert.Multiple(() =>
        {
            Assert.That(chosen.Scale, Is.Not.EqualTo(opened.Scale), "the two runs' interface sizes are the same");
            Assert.That(chosen.WindowSize, Is.Not.EqualTo(opened.WindowSize), "their window sizes are the same");
            Assert.That(chosen.Key, Is.Not.EqualTo(opened.Key), "they answer to the same key");
            Assert.That(chosen.Hash, Is.EqualTo(opened.Hash), "the player's settings reached the world");
        });
    }

    // One run of the world: what it opened with, and the hash of the state it stands in at the compared tick.
    private (long Scale, string WindowSize, Key Key, ulong Hash) WhatARunStandsIn(string playerFolder)
    {
        using var game = IdleGameRun.Open(this.ALine(playerFolder), IdleGameRun.BesideTheProgram);
        _ = game.Host.Bindings.TryKey(IdleModule.BuyWorkshop, out var key);
        return (
            game.Choices.Engine.InterfaceScalePercent,
            game.Choices.WindowSizeInForce,
            key,
            TheStateHashAt(game));
    }

    // A run that changes every setting of its own and draws one frame, which is where the host hands the
    // changes to the file. Giving the run up waits for that write, so the next start reads them all.
    private void ChooseEverySetting(string playerFolder)
    {
        using var game = IdleGameRun.Open(this.ALine(playerFolder), IdleGameRun.BesideTheProgram);
        _ = game.Choices.ChooseTheNextWindowSize();
        _ = game.Choices.ScaleTheInterface(TheirScale);
        game.Host.Bindings.Rebind(IdleModule.BuyWorkshop, TheirKey);
        game.Frame();
    }

    private string APlayerFolder(string whose) => Path.Combine(_saves.Player, whose);

    // The same world to both runs: one seed, one number of ticks, no save carried in and no autosave. Only
    // the player folder differs, which is the whole of what is being held apart from the world.
    private IdleGameArguments ALine(string playerFolder) =>
        new(Ticks: TheTickCompared,
            IdleGameArguments.DefaultSeed,
            Report: null,
            Saves: _saves.Folder,
            AutosaveSeconds: 0,
            PlayerFolder: playerFolder);

    // The hash of the state the run stands in at the compared tick. The simulation answers it between ticks,
    // asked for again after every answer so that no tick the game passes through goes by unasked.
    private static ulong TheStateHashAt(IdleGameRun game)
    {
        var waited = System.Diagnostics.Stopwatch.StartNew();
        game.AskForTheStateHash();
        while (waited.Elapsed < LongestWait)
        {
            game.Frame();
            if (!game.TryReadTheStateHash(out var tick, out var hash))
            {
                continue;
            }

            if (tick == TheTickCompared)
            {
                return hash;
            }

            Assert.That(tick, Is.LessThan(TheTickCompared), "the game ran past the tick it was compared at");
            game.AskForTheStateHash();
        }

        throw new InvalidOperationException("the game never reached the tick it was compared at");
    }
}

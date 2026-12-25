// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Quality.Tests;

namespace IdleGame.Rendering.Tests;

/// <content>
/// What the game's data mod is called, held apart from the rest of the fixture because no file but a sample
/// data pack's own may name one (the rule Economicon.Quality.Tests holds every sample pack to), and this
/// file is named after it.
/// </content>
public sealed partial class BothModsOnTheGamesScreensTests
{
    /// <summary>The screen the data mod restyles, and the order a player gives on it.</summary>
    private const string TheRestyledScreen = "idle.screens:market";
    private const string TheOrderOnIt = "idle.screens:sell";

    /// <summary>
    /// Both mods as a player would install them, each in two packs: the data mod's two folders out of the
    /// checkout, and the C# mod's built pack with the screens pack committed beside it.
    /// </summary>
    private ImmutableArray<string> BothMods() =>
    [
        Path.Combine(Worktree.Root, "samples", "IdleGameMod", "pack"),
        Path.Combine(Worktree.Root, "samples", "IdleGameMod", "screens"),
        _codeMod,
        _codeModScreens,
    ];
}

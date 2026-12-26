// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Quality.Tests;

namespace IdleGame.Rendering.Tests;

/// <content>
/// What the game's data mod is called, held apart from the rest of the fixture because no file but a sample
/// data pack's own may name one (the rule Economicon.Quality.Tests holds every sample pack to), and this
/// file is named after it.
/// </content>
public sealed partial class ButtonsHoldTheirLabelsTests
{
    /// <summary>
    /// The data mod's two packs as they are committed, which restyle the market screen: a look that moved a
    /// button's padding or its font would be a look whose labels no longer fit.
    /// </summary>
    private static ImmutableArray<string> TheDataMod =>
    [
        Path.Combine(Worktree.Root, "samples", "IdleGameMod", "pack"),
        Path.Combine(Worktree.Root, "samples", "IdleGameMod", "screens"),
    ];
}

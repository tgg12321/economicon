// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Quality.Tests;

namespace IdleGame.Soak.Tests;

/// <content>
/// What the game's data mod is called, held apart from the rest of the fixture because no file but a sample
/// data pack's own may name one (the rule Economicon.Quality.Tests holds every sample pack to), and this
/// file is named after it.
/// </content>
internal sealed partial class SoakWithAModsPackTests
{
    /// <summary>
    /// The data mod shipped beside the game, whose pack changes what the game's upgrades cost and earn. It
    /// carries no code, which is all a pack folder on a command line can be.
    /// </summary>
    private static string TheDataModsPack => Path.Combine(TheDataMod, "pack");

    /// <summary>The same mod's second pack, which is here only as a second folder for a line to name.</summary>
    private static string TheDataModsScreens => Path.Combine(TheDataMod, "screens");

    /// <summary>The mod's folder, which the folder a soak is refused for is named under too.</summary>
    private static string TheDataMod => Path.Combine(Worktree.Root, "samples", "IdleGameMod");
}

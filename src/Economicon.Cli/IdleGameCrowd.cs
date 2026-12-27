// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// How many workshops of each kind a bench load of the idle game opens the game with, under the pack it
/// writes to open it there. The two sizes the game's budgets are promises about
/// (work/m7-sample-game/goal.md, *Performance*): a normal game and the large save.
/// </summary>
/// <param name="PackId">
/// The generated pack's id, which is also the folder the load keeps it in: two sizes are two packs, so
/// neither overwrites the other's files between passes.
/// </param>
/// <param name="Digsites">How many digsites stand when the game opens.</param>
/// <param name="Pressworks">How many pressworks stand when the game opens.</param>
/// <param name="Toolworks">How many toolworks stand when the game opens.</param>
internal readonly record struct IdleGameCrowd(string PackId, int Digsites, int Pressworks, int Toolworks)
{
    /// <summary>
    /// The large save: a hundred thousand workshops, the size a tick of the game is budgeted at and the
    /// crowd the slow allocation test measures a tick over (tests/IdleGame.Tests/packs/crowd).
    /// </summary>
    public static IdleGameCrowd TheLargeSave => new("idlegamebench", 50_000, 30_000, 20_000);

    /// <summary>
    /// A normal game: the thousand workshops the epic calls a normal game, in the same shares and the same
    /// numbers the game's own tests measure a normal game at (tests/IdleGame.Tests/packs/many).
    /// </summary>
    public static IdleGameCrowd ANormalGame => new("idlegamenormal", 500, 300, 200);

    /// <summary>How many workshops stand in all, over every kind the game's chain holds.</summary>
    public int Workshops => Digsites + Pressworks + Toolworks;
}

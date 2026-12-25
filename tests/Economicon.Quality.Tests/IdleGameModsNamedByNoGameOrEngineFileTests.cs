// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// Neither of the idle game's two mods is named by a file of the engine or of the game itself
/// (work/m7-idle-mods/goal.md, "No game or engine file names either mod"): the game knows them as packs like
/// any other, and the engine knows them not at all, so nothing can treat them apart from a mod a player
/// writes. Each sweep is paired with one that points the same search at a folder that does name them, so a
/// search that found nothing anywhere cannot pass as a clean one. This file is named after the mods it
/// sweeps for, as the rule that only a pack's own tests may name it asks (<see cref="SamplePackNamesTests"/>).
/// </summary>
public class IdleGameModsNamedByNoGameOrEngineFileTests
{
    /// <summary>
    /// How the two mods are named anywhere: by their pack IDs, which carry their modules, stores, commands
    /// and defs, and by their folders, which name the data mod's pack and the code mod's assembly.
    /// </summary>
    private static readonly string[] TheModsNames =
        ["idle.mod", "idle.code", "IdleGameMod", "IdleGameCodeMod"];

    private static readonly string TheEngine = Path.Combine(Worktree.Root, "src");
    private static readonly string TheCodeMod = Path.Combine(Worktree.Root, "samples", "IdleGameCodeMod");

    /// <summary>
    /// Every folder the game itself is, each with a piece of text of its own that the same search has to find
    /// there: the pack and the code the simulation ticks, the host that runs it, the half that draws, and the
    /// three packs its interface is declared in. Paired folder by folder, so a sweep of a folder that moved,
    /// emptied or was never there cannot pass by finding nothing - and so a folder added to the game cannot
    /// be swept without saying what proves the sweep reached it.
    /// </summary>
    private static readonly (string Folder, string TextOfItsOwn)[] TheGamesOwnFolders =
    [
        ("IdleGame", "class IdleModule"),
        ("IdleGame.Run", "class IdleGameRun"),
        ("IdleGame.Presentation", "class GameScreens"),
        ("IdleGameScreens", "\"id\": \"idle.screens\""),
        ("IdleGameLook", "\"id\": \"idle.look\""),
        ("IdleGameKeys", "\"id\": \"idle.keys\""),
    ];

    private static IEnumerable<TestCaseData> EveryGamesFolderAndModName() =>
        from game in TheGamesOwnFolders
        from name in TheModsNames
        select new TestCaseData(game.Folder, name);

    private static IEnumerable<TestCaseData> EveryGamesFolderAndItsOwnText() =>
        TheGamesOwnFolders.Select(game => new TestCaseData(game.Folder, game.TextOfItsOwn));

    // Where a shortcut would hide: the loader reads a pack's code, the content database reads its files, and
    // the CLI runs the game's own scenarios - any of them naming a mod would give that mod a path no other
    // pack has.
    [TestCaseSource(nameof(TheModsNames))]
    public void TheEnginesSources_NameNeitherMod(string name)
    {
        Assert.That(LinesNaming(TheEngine, name), Is.Empty);
    }

    // The game is the pack both mods load over. It must know them no better than the engine does: a def, a
    // rule or a line of its code naming one would make that mod part of the game rather than a mod of it.
    // Every folder of the game and not only the one its simulation is in: a hard-coded path to the code mod
    // would sit in the host that loads packs, and the mod's own button written into the game's screens rather
    // than patched in from the mod would sit in a pack of defs - neither of them in the folder swept here
    // before (progress.md, adversary round 1, finding 2).
    [TestCaseSource(nameof(EveryGamesFolderAndModName))]
    public void TheGamesOwnFolders_NameNeitherMod(string folder, string name)
    {
        Assert.That(LinesNaming(TheGamesFolder(folder), name), Is.Empty);
    }

    // Without these, the two sweeps above would pass on a search that found no file at all: the code mod's
    // own folder names both the mod IDs and both the folders, because its manifest depends on the game's
    // pack and its project is the one the other names.
    [TestCase("idle.code")]
    [TestCase("IdleGameCodeMod")]
    public void TheCodeModsOwnFolder_IsAmongTheLinesSearched(string name)
    {
        Assert.That(LinesNaming(TheCodeMod, name), Is.Not.Empty);
    }

    [Test]
    public void TheEnginesSources_OfTheWorldItself_AreAmongTheLinesSearched()
    {
        Assert.That(LinesNaming(TheEngine, "partial class World"), Is.Not.Empty);
    }

    [TestCaseSource(nameof(EveryGamesFolderAndItsOwnText))]
    public void TheGamesOwnFolders_OfWhatEachOfThemHolds_AreAmongTheLinesSearched(string folder, string text)
    {
        Assert.That(LinesNaming(TheGamesFolder(folder), text), Is.Not.Empty);
    }

    private static string TheGamesFolder(string folder) => Path.Combine(Worktree.Root, "samples", folder);

    // The lines of every file under the folder that hold the text in any casing, each with its file in front
    // so a failure says where. Build output is not source: it is whatever the last build left, and a build
    // of the engine lays the samples' packs beside it.
    private static string[] LinesNaming(string folder, string text) =>
        [.. Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(folder, file))
            .Where(file => !file.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .SelectMany(file => File.ReadLines(Path.Combine(folder, file))
                .Where(line => line.Contains(text, StringComparison.OrdinalIgnoreCase))
                .Select(line => $"{file}: {line}"))];
}

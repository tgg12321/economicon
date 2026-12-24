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
    private static readonly string TheGame = Path.Combine(Worktree.Root, "samples", "IdleGame");
    private static readonly string TheCodeMod = Path.Combine(Worktree.Root, "samples", "IdleGameCodeMod");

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
    [TestCaseSource(nameof(TheModsNames))]
    public void TheGamesOwnProjectAndPack_NameNeitherMod(string name)
    {
        Assert.That(LinesNaming(TheGame, name), Is.Empty);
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

    [Test]
    public void TheGamesOwnProjectAndPack_OfItsOwnModule_AreAmongTheLinesSearched()
    {
        Assert.That(LinesNaming(TheGame, "class IdleModule"), Is.Not.Empty);
    }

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

// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The engine knows no mod: the stand-in mod (testmods/TestMod) reaches the engine through its public API,
/// and no file under src/ names it, so nothing there can treat it apart from any other pack
/// (work/m1-table-stores-hashing/goal.md, item 7).
/// </summary>
public class EngineSourcesNameNoModTests
{
    [Test]
    public void EngineSources_NameTheStandInModNowhere()
    {
        Assert.That(EngineSourceLinesNaming("testmod"), Is.Empty);
    }

    // Without this, the test above would pass on a search that found no file at all.
    [Test]
    public void EngineSources_OfTheTableStore_AreAmongTheLinesSearched()
    {
        Assert.That(EngineSourceLinesNaming("class TableStore"), Is.Not.Empty);
    }

    // The lines of every file under src/ that hold the text in any casing, each with its file in front so a
    // failure says where. Build output is not source: it is whatever the last build left.
    private static string[] EngineSourceLinesNaming(string text)
    {
        var sources = Path.Combine(Worktree.Root, "src");
        return [.. Directory.EnumerateFiles(sources, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(sources, file))
            .Where(file => !file.Split(Path.DirectorySeparatorChar).Any(folder => folder is "bin" or "obj"))
            .SelectMany(file => File.ReadLines(Path.Combine(sources, file))
                .Where(line => line.Contains(text, StringComparison.OrdinalIgnoreCase))
                .Select(line => $"{file}: {line}"))];
    }
}

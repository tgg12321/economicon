// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// Nothing the stand-in mod (testmods/TestMod) loads beside names it: it reaches the engine through its
/// public API, and neither a file under src/ nor a file of the sample base pack names it, so nothing there
/// can treat it apart from any other pack (work/m1-table-stores-hashing/goal.md, item 7;
/// work/m3-acceptance/goal.md, Moddability). The sample data mod's half is SamplePackNamesTests.
/// </summary>
public class EngineSourcesNameNoModTests
{
    [Test]
    public void EngineSources_NameTheStandInModNowhere()
    {
        Assert.That(LinesNaming("src", "testmod"), Is.Empty);
    }

    // Without this, the test above would pass on a search that found no file at all.
    [Test]
    public void EngineSources_OfTheTableStore_AreAmongTheLinesSearched()
    {
        Assert.That(LinesNaming("src", "class TableStore"), Is.Not.Empty);
    }

    // The base pack is the one every mod loads under, so it must know the stand-in mod no better than the
    // engine does: a def or rule of its own naming the mod would give that mod a place no other pack has.
    [Test]
    public void TheSampleBasePack_NamesTheStandInModNowhere()
    {
        Assert.That(LinesNaming(Path.Combine("samples", "SampleBasePack"), "testmod"), Is.Empty);
    }

    [Test]
    public void TheSampleBasePack_OfItsOwnDefType_IsAmongTheLinesSearched()
    {
        Assert.That(LinesNaming(Path.Combine("samples", "SampleBasePack"), "record MeasureDef"), Is.Not.Empty);
    }

    // The lines of every file under the folder that hold the text in any casing, each with its file in front
    // so a failure says where. Build output is not source: it is whatever the last build left.
    private static string[] LinesNaming(string folder, string text)
    {
        var sources = Path.Combine(Worktree.Root, folder);
        return [.. Directory.EnumerateFiles(sources, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(sources, file))
            .Where(file => !file.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .SelectMany(file => File.ReadLines(Path.Combine(sources, file))
                .Where(line => line.Contains(text, StringComparison.OrdinalIgnoreCase))
                .Select(line => $"{file}: {line}"))];
    }
}

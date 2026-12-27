// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// Nothing a mod loads beside names it: a mod reaches the engine through its public API, and neither a file
/// under src/ nor a file of the sample base pack names one, so nothing there can treat it apart from any
/// other pack (work/m1-table-stores-hashing/goal.md, item 7; work/m3-acceptance/goal.md, Moddability), the
/// loader that reads a pack's code least of all. Here that is the stand-in mod (testmods/TestMod) and the
/// sample mod a modder copies, which is built from the SDK package alone
/// (work/m6-sample-mod/goal.md, *Done when*). The sample data mods' half is SamplePackNamesTests.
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

    // Nor would it say that the one text it searches for catches both halves of the mod: the simulation side
    // and the presentation side, whose folder, assembly and namespace are all named after it. This is where
    // that very search really finds both, so a file under src/ naming either would fail the test above
    // (work/m5-acceptance/goal.md, *A mod end to end*: "with no engine file naming it").
    [Test]
    public void TheModsOwnSources_AreWhereThatSameSearchFindsBothHalvesOfIt()
    {
        var found = LinesNaming("testmods", "testmod");

        Assert.Multiple(() =>
        {
            Assert.That(found, Has.Some.Contains("namespace TestMod;"));
            Assert.That(found, Has.Some.Contains("namespace TestMod.Presentation;"));
        });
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

    // The loader is the one place that reads a pack's code, so it is the place a shortcut for the stand-in mod
    // would hide: a name, an assembly file or a module ID of its own would make that mod load differently from
    // any other pack's code (work/m6-mod-loader/goal.md, Done when, item 1).
    [Test]
    public void TheLoadersOwnSources_NameTheStandInModNowhere()
    {
        Assert.That(LinesNaming(Path.Combine("src", "Economicon.Mods"), "testmod"), Is.Empty);
    }

    [Test]
    public void TheLoadersOwnSources_OfThePackCode_AreAmongTheLinesSearched()
    {
        Assert.That(LinesNaming(Path.Combine("src", "Economicon.Mods"), "class PackCode"), Is.Not.Empty);
    }

    // The sample mod a modder copies is a mod like any other: the engine ships its packages and knows
    // nothing else of it, so a file of the engine's naming it would be a shortcut no mod of a modder's has.
    [Test]
    public void EngineSources_NameASampleModBuiltFromThePackage_Nowhere()
    {
        Assert.That(LinesNamingASampleModBuiltFromThePackage("src"), Is.Empty);
    }

    // Without this, the two tests around it would pass on a search that found no file at all - and on a
    // search for a mod that has been renamed or moved out from under the names they look for.
    [Test]
    public void TheSamplesFolder_IsWhereThatSameSearchFindsThem()
    {
        Assert.Multiple(() =>
        {
            Assert.That(NamesOfTheSampleModsBuiltFromThePackage(), Is.Not.Empty);
            Assert.That(LinesNamingASampleModBuiltFromThePackage("samples"), Is.Not.Empty);
        });
    }

    [Test]
    public void TheSampleBasePack_NamesASampleModBuiltFromThePackage_Nowhere()
    {
        Assert.That(
            LinesNamingASampleModBuiltFromThePackage(Path.Combine("samples", "SampleBasePack")), Is.Empty);
    }

    /// <summary>
    /// Every name a sample mod built from the SDK package is known by: the folder a modder copies and the ID
    /// its manifest declares. Found by the package its project names - which is what makes it a modder's mod
    /// and not a project of this repository - rather than listed here, so a sample mod added or renamed later
    /// is searched for the day it is written, and so this file names none of them either.
    /// </summary>
    private static string[] NamesOfTheSampleModsBuiltFromThePackage()
    {
        var names = new List<string>();
        foreach (var folder in Directory.EnumerateDirectories(Path.Combine(Worktree.Root, "samples")))
        {
            var manifest = Path.Combine(folder, "pack", PackManifest.FileName);
            if (!File.Exists(manifest) || !BuiltFromTheSdkPackage(folder))
            {
                continue;
            }

            names.Add(Path.GetFileName(folder));
            names.Add(PackManifest.Read(folder, File.ReadAllBytes(manifest)).Manifest!.Id);
        }

        return [.. names.Order(StringComparer.Ordinal)];
    }

    private static bool BuiltFromTheSdkPackage(string folder) =>
        Directory
            .EnumerateFiles(folder, "*.csproj")
            .Any(project => File.ReadAllText(project).Contains("Economicon.ModSdk", StringComparison.Ordinal));

    // One pass over the files for every name at once: the scan of src/ reads some hundreds of them, and a
    // pass per name would cost the fast-test limit on a PC the owner is gaming on.
    private static string[] LinesNamingASampleModBuiltFromThePackage(string folder) =>
        LinesNamingAny(folder, NamesOfTheSampleModsBuiltFromThePackage());

    private static string[] LinesNaming(string folder, string text) => LinesNamingAny(folder, [text]);

    // The lines of every file under the folder that hold any of the texts in any casing, each with its file
    // in front so a failure says where. Build output is not source: it is whatever the last build left.
    private static string[] LinesNamingAny(string folder, string[] texts)
    {
        var sources = Path.Combine(Worktree.Root, folder);
        return [.. Directory.EnumerateFiles(sources, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(sources, file))
            .Where(file => !file.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .SelectMany(file => File.ReadLines(Path.Combine(sources, file))
                .Where(line => texts.Any(text => line.Contains(text, StringComparison.OrdinalIgnoreCase)))
                .Select(line => $"{file}: {line}"))];
    }
}

// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The state hash comes from a package (System.IO.Hashing), and no public engine API names one of its types,
/// so the hash can be replaced without a public change (work/m1-table-stores-hashing/goal.md).
/// </summary>
public class HashingPackageOutOfThePublicApiTests
{
    [Test]
    public void DeclaredPublicApi_OfEveryEngineProject_NamesNoTypeOfTheHashingPackage()
    {
        Assert.That(DeclaredPublicApiLinesNaming("System.IO.Hashing"), Is.Empty);
    }

    // Without this, the test above would pass on a search that found no file at all.
    [Test]
    public void DeclaredPublicApi_OfTheProjectThatHashes_IsAmongTheLinesSearched()
    {
        Assert.That(DeclaredPublicApiLinesNaming("Economicon.Sim.StateHash"), Is.Not.Empty);
    }

    // The lines of every src/<project>/PublicAPI.*.txt that hold the text, each with its project in front
    // so a failure says where.
    private static string[] DeclaredPublicApiLinesNaming(string text) =>
        [.. Directory.EnumerateDirectories(Path.Combine(Worktree.Root, "src"))
            .SelectMany(project => Directory.EnumerateFiles(project, "PublicAPI.*.txt"))
            .SelectMany(file => File.ReadLines(file)
                .Where(line => line.Contains(text, StringComparison.Ordinal))
                .Select(line => $"{Path.GetFileName(Path.GetDirectoryName(file))}: {line}"))];
}

// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The engine knows nothing of the packs its own tests load (design principle 3): the packs committed under
/// <c>testmods/packs</c> are a modder's packs as far as the engine is concerned, so no file the engine ships
/// may name one. Both the IDs they declare and the folders they sit in are read off disk rather than listed
/// here, so a test pack added later is scanned for the day it is written.
/// </summary>
public class TestPackNamesTests
{
    private static readonly string[] WhatTheTestPacksAreCalled =
    [
        "testpack-base-game",
        "testpack-base-game-fonts",
        "testpack-bindings-base",
        "testpack-layout-base",
        "testpack-layout-broken-mod",
        "testpack-layout-clashing-mod",
        "testpack-layout-later-mod",
        "testpack-layout-mod",
        "testpack-mod-fonts",
        "testpack-mod-sorting-first",
        "testpack-mod-sorting-last",
        "testpack-mod-with-a-range-that-fits",
        "testpack-mod-with-a-range-that-misses",
        "testpack-mod-with-no-range",
        "testpack-rebinding-mod",
        "testpack-rebuilt-code",
        "testpack-ui-rebinding-mod",
        "testpack.a-mod",
        "testpack.asks-for-a-later-base",
        "testpack.asks-for-any-version",
        "testpack.asks-for-versions",
        "testpack.base",
        "testpack.bindings",
        "testpack.floor",
        "testpack.floor-broken",
        "testpack.floor-clash",
        "testpack.floor-later",
        "testpack.floor-mod",
        "testpack.fonts-base",
        "testpack.fonts-mod",
        "testpack.rebind",
        "testpack.ui-rebind",
        "testpack.z-mod",
        "testrebuilt",
    ];

    [Test]
    public void TestPacks_AreOnDiskUnderTheNamesTheScanBelowLooksFor()
    {
        // Without this the scan could pass by finding nothing to look for: a moved or renamed packs folder
        // would leave it scanning src/ for an empty list of names.
        Assert.That(TestPackNames(), Is.EqualTo(WhatTheTestPacksAreCalled));
    }

    [Test]
    public void NoFileTheEngineShips_NamesATestPack()
    {
        var names = TestPackNames();

        var found = new List<string>();
        foreach (var file in EngineFiles())
        {
            var text = File.ReadAllText(file);
            found.AddRange(names
                .Where(name => text.Contains(name, StringComparison.OrdinalIgnoreCase))
                .Select(name => $"{RepoPathOf(file)} names '{name}'"));
        }

        Assert.That(found, Is.Empty);
    }

    /// <summary>
    /// Every name a test pack is known by: the ID its manifest declares and the folder it was committed in.
    /// </summary>
    private static string[] TestPackNames()
    {
        var names = new List<string>();
        foreach (var folder in Directory.EnumerateDirectories(Path.Combine(Worktree.Root, "testmods", "packs")))
        {
            names.Add(Path.GetFileName(folder));
            names.Add(IdDeclaredIn(Path.Combine(folder, "pack.json")));
        }

        return [.. names.Order(StringComparer.Ordinal)];
    }

    private static string IdDeclaredIn(string manifest)
    {
        // The same JSON the engine's own reader takes: a pack manifest may hold comments, and these do.
        using var read = JsonDocument.Parse(
            File.ReadAllText(manifest),
            new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
        return read.RootElement.GetProperty("id").GetString()!;
    }

    /// <summary>Every file of the engine itself, which is everything under <c>src/</c> but its build output.</summary>
    private static IEnumerable<string> EngineFiles() =>
        Directory
            .EnumerateFiles(Path.Combine(Worktree.Root, "src"), "*", SearchOption.AllDirectories)
            .Where(static path => !IsBuildOutput(path));

    private static bool IsBuildOutput(string path) =>
        RepoPathOf(path).Contains("/bin/", StringComparison.Ordinal)
        || RepoPathOf(path).Contains("/obj/", StringComparison.Ordinal);

    private static string RepoPathOf(string path) =>
        Path.GetRelativePath(Worktree.Root, path).Replace(Path.DirectorySeparatorChar, '/');
}

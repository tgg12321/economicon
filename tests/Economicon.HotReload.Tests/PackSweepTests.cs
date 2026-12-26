// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;

using NUnit.Framework;

namespace Economicon.HotReload.Tests;

/// <summary>
/// The baseline a sweep measures a pack's files against. <see cref="PackWatch"/> moves that baseline on for
/// an edit that went out where no sweep runs, which is what these cover; everything else about the sweep is
/// covered through the watch.
/// </summary>
public class PackSweepTests
{
    private static readonly string[] TheRecipesFile = ["defs/recipes.json"];
    private static readonly string[] BothDefFiles = ["defs/goods.json", "defs/recipes.json"];

    [Test]
    public void Besides_ForAFileRememberedOnItsOwn_NoLongerNamesIt()
    {
        using var folder = WatchFolder.Create();
        folder.Write("defs/goods.json", "{}");
        folder.Write("defs/recipes.json", "[]");
        var sweep = new PackSweep(folder.Path);

        folder.Write("defs/goods.json", "{\"price\": 2}");
        sweep.Take();
        sweep.Remember(["defs/goods.json"]);
        folder.Write("defs/recipes.json", "[1, 2]");
        sweep.Take();

        Assert.That(sweep.Besides([]), Is.EqualTo(TheRecipesFile));
    }

    /// <summary>
    /// A file an edit named because it was gone must leave the baseline too, or every sweep after it names it
    /// as gone again.
    /// </summary>
    [Test]
    public void Besides_ForADeletedFileRememberedOnItsOwn_NoLongerNamesIt()
    {
        using var folder = WatchFolder.Create();
        folder.Write("defs/goods.json", "{}");
        folder.Write("defs/recipes.json", "[]");
        var sweep = new PackSweep(folder.Path);

        File.Delete(folder.PathOf("defs/goods.json"));
        sweep.Take();
        sweep.Remember(["defs/goods.json"]);
        folder.Write("defs/recipes.json", "[1, 2]");
        sweep.Take();

        Assert.That(sweep.Besides([]), Is.EqualTo(TheRecipesFile));
    }

    /// <summary>The files nothing remembered on their own are still measured against the last whole sweep.</summary>
    [Test]
    public void Besides_ForFilesChangedSinceTheLastWholeSweep_NamesThemAll()
    {
        using var folder = WatchFolder.Create();
        folder.Write("defs/goods.json", "{}");
        folder.Write("defs/recipes.json", "[]");
        var sweep = new PackSweep(folder.Path);

        folder.Write("defs/goods.json", "{\"price\": 2}");
        folder.Write("defs/recipes.json", "[1, 2]");
        sweep.Take();

        Assert.That(sweep.Besides([]), Is.EqualTo(BothDefFiles));
    }
}

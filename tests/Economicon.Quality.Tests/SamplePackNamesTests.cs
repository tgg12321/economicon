// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The engine knows nothing of the mods that change its sample content (design principle 3): a sample pack
/// that brings no def types of its own is a modder's pack as far as everything else is concerned, so no file
/// the engine ships, no file of the pack it changes, and no test but its own may name it
/// (work/m3-inheritance-patching/goal.md, "Sample data mod"). The names are read off disk rather than listed
/// here, so a sample data pack added later is scanned for the day it is written - and so this file names none
/// of them either.
/// </summary>
public class SamplePackNamesTests
{
    [Test]
    public void TheSamplePacksThatBringNoCode_AreOnDiskUnderTheNamesTheScansBelowLookFor()
    {
        // Without this the scans could pass by finding nothing to look for: a moved or renamed sample folder
        // would leave them searching for an empty list of names.
        Assert.That(SampleDataPackNames(), Is.Not.Empty);
    }

    [Test]
    public void NoFileTheEngineShips_NamesASampleDataPack()
    {
        Assert.That(FilesNamingASampleDataPack("src"), Is.Empty);
    }

    // The pack a mod changes is written without knowing that anything changes it: a modder's pack is not
    // something the content it builds on has heard of.
    [Test]
    public void NoFileOfTheSamplePackThatBringsTheDefTypes_NamesASampleDataPack()
    {
        Assert.That(FilesNamingASampleDataPack(Path.Combine("samples", "SampleBasePack")), Is.Empty);
    }

    // A pack reaches a test the way it reaches a game: opened as one source among the others. A shared
    // helper that knew one of these packs would be a path into loading that a modder has not got.
    [Test]
    public void NoTestFileButTheSampleDataPacksOwn_NamesOne()
    {
        var found = FilesNamingASampleDataPack("tests")
            .Where(line => !SampleDataPackNames().Any(
                name => line[..line.IndexOf(':', StringComparison.Ordinal)]
                    .Contains(name, StringComparison.Ordinal)));

        Assert.That(found, Is.Empty);
    }

    /// <summary>
    /// Every name a sample data pack is known by: the folder it was committed in and the ID its manifest
    /// declares. A sample pack that brings def types is a project with code; one that brings none is files
    /// alone, which is what a data mod is.
    /// </summary>
    private static string[] SampleDataPackNames()
    {
        var names = new List<string>();
        foreach (var folder in Directory.EnumerateDirectories(Path.Combine(Worktree.Root, "samples")))
        {
            var manifest = Path.Combine(folder, "pack", "pack.json");
            if (Directory.EnumerateFiles(folder, "*.csproj").Any() || !File.Exists(manifest))
            {
                continue;
            }

            names.Add(Path.GetFileName(folder));
            names.Add(IdDeclaredIn(manifest));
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

    /// <summary>
    /// Every line under <paramref name="folder"/> that names a sample data pack, each with its file in front
    /// so a failure says where.
    /// </summary>
    private static string[] FilesNamingASampleDataPack(string folder)
    {
        var names = SampleDataPackNames();
        var root = Path.Combine(Worktree.Root, folder);

        // Opening the files is all this costs: over a thousand of them under tests/, at several milliseconds
        // each while a virus scanner watches, which took the scan to 6.3 s on a loaded PC and over the
        // 3 s fast-test limit (2026-12-17). Read in parallel it is well inside it again. Sorted afterwards,
        // because the order threads finish in is not the order a failure should read in.
        var found = FilesUnder(root)
            .AsParallel()
            .SelectMany(file => NamesNamedIn(file, names))
            .ToArray();

        Array.Sort(found, StringComparer.Ordinal);
        return found;
    }

    /// <summary>
    /// Every name of <paramref name="names"/> that <paramref name="file"/> holds, with its file in front so
    /// a failure says where.
    /// </summary>
    private static IEnumerable<string> NamesNamedIn(string file, string[] names)
    {
        var text = File.ReadAllText(file);
        return names
            .Where(name => text.Contains(name, StringComparison.OrdinalIgnoreCase))
            .Select(name => $"{RepoPathOf(file)}: names '{name}'");
    }

    /// <summary>
    /// Every file under a folder but its build output, which is whatever the last build left. Walked folder
    /// by folder rather than filtered afterwards, because a scan of tests/ right after a build would
    /// otherwise read the thousands of files under bin/ and obj/ before dropping them.
    /// </summary>
    private static IEnumerable<string> FilesUnder(string root)
    {
        var folders = new Stack<string>();
        folders.Push(root);
        while (folders.Count > 0)
        {
            var folder = folders.Pop();
            foreach (var child in Directory.EnumerateDirectories(folder))
            {
                if (Path.GetFileName(child) is not ("bin" or "obj"))
                {
                    folders.Push(child);
                }
            }

            foreach (var file in Directory.EnumerateFiles(folder))
            {
                yield return file;
            }
        }
    }

    private static string RepoPathOf(string path) =>
        Path.GetRelativePath(Worktree.Root, path).Replace(Path.DirectorySeparatorChar, '/');
}

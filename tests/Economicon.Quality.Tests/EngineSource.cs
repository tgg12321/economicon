// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// The files the engine itself ships, for the scans that hold it to knowing nothing of a mod's packs
/// (<see cref="TestPackNamesTests"/>) or of a mod's widget kinds
/// (<see cref="ModWidgetKindNamesTests"/>).
/// </summary>
internal static class EngineSource
{
    /// <summary>Every file of the engine itself, which is everything under <c>src/</c> but its build output.</summary>
    internal static IEnumerable<string> Files() =>
        Directory
            .EnumerateFiles(Path.Combine(Worktree.Root, "src"), "*", SearchOption.AllDirectories)
            .Where(static path => !IsBuildOutput(path));

    /// <summary>Where a file sits in the repo, which is how a scan names the file it found something in.</summary>
    internal static string RepoPathOf(string path) =>
        Path.GetRelativePath(Worktree.Root, path).Replace(Path.DirectorySeparatorChar, '/');

    private static bool IsBuildOutput(string path) =>
        RepoPathOf(path).Contains("/bin/", StringComparison.Ordinal)
        || RepoPathOf(path).Contains("/obj/", StringComparison.Ordinal);
}

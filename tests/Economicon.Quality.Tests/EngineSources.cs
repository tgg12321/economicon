// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// The files of an engine project that declare one of a set of types, found by the declaration rather than
/// listed, so a new part of a type is scanned the day it is written. A path comes back repo-relative with
/// forward slashes, which is the form a message naming a file should use on every machine.
/// </summary>
internal static class EngineSources
{
    /// <summary>Every C# file of <paramref name="project"/>, in path order.</summary>
    public static IReadOnlyList<string> Of(string project) =>
        [.. Directory
            .EnumerateFiles(Path.Combine(Worktree.Root, "src", project), "*.cs", SearchOption.AllDirectories)
            .Select(RepoPathOf)
            .Order(StringComparer.Ordinal)];

    public static IReadOnlyList<string> Declaring(string project, string[] declarations) =>
        [.. Of(project).Where(path => Declares(Text(path), declarations))];

    public static string Text(string repoPath) => File.ReadAllText(Path.Combine(Worktree.Root, repoPath));

    private static bool Declares(string source, string[] declarations) =>
        declarations.Any(declaration => source.Contains(declaration, StringComparison.Ordinal));

    private static string RepoPathOf(string path) =>
        Path.GetRelativePath(Worktree.Root, path).Replace(Path.DirectorySeparatorChar, '/');
}

// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// The files of Economicon.Core that declare one of a set of types, found by the declaration rather than
/// listed, so a new part of a type is scanned the day it is written. A path comes back repo-relative with
/// forward slashes, which is the form a message naming a file should use on every machine.
/// </summary>
internal static class CoreSources
{
    public static IReadOnlyList<string> Declaring(params string[] declarations) =>
        [.. Directory
            .EnumerateFiles(Project, "*.cs", SearchOption.AllDirectories)
            .Where(path => Declares(File.ReadAllText(path), declarations))
            .Select(RepoPathOf)
            .Order(StringComparer.Ordinal)];

    public static string Text(string repoPath) => File.ReadAllText(Path.Combine(Worktree.Root, repoPath));

    private static string Project => Path.Combine(Worktree.Root, "src", "Economicon.Core");

    private static bool Declares(string source, string[] declarations) =>
        declarations.Any(declaration => source.Contains(declaration, StringComparison.Ordinal));

    private static string RepoPathOf(string path) =>
        Path.GetRelativePath(Worktree.Root, path).Replace(Path.DirectorySeparatorChar, '/');
}

// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// The files of an engine project that declare one of a set of types, found by the declaration rather than
/// listed, so a new part of a type is scanned the day it is written. A path comes back repo-relative with
/// forward slashes, which is the form a message naming a file should use on every machine.
/// </summary>
internal static class EngineSources
{
    private static readonly string[] TheBuildsOwnFolders = ["bin", "obj"];

    /// <summary>Every C# file of <paramref name="project"/>, in path order.</summary>
    public static IReadOnlyList<string> Of(string project)
    {
        var root = Path.Combine(Worktree.Root, "src", project);
        return [.. Directory
            .EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(path => IsSource(Path.GetRelativePath(root, path)))
            .Select(RepoPathOf)
            .Order(StringComparer.Ordinal)];
    }

    public static IReadOnlyList<string> Declaring(string project, string[] declarations) =>
        [.. Of(project).Where(path => Declares(Text(path), declarations))];

    public static string Text(string repoPath) => File.ReadAllText(Path.Combine(Worktree.Root, repoPath));

    /// <summary>
    /// Whether a path relative to a project lies outside the two folders at its top that the build writes
    /// generated code into. A bin or obj folder deeper down is compiled like any other, so it is scanned.
    /// </summary>
    internal static bool IsSource(string relativePath)
    {
        var parts = relativePath.Split(['/', '\\']);
        return parts.Length == 1 || !TheBuildsOwnFolders.Contains(parts[0], StringComparer.OrdinalIgnoreCase);
    }

    private static bool Declares(string source, string[] declarations) =>
        declarations.Any(declaration => source.Contains(declaration, StringComparison.Ordinal));

    private static string RepoPathOf(string path) =>
        Path.GetRelativePath(Worktree.Root, path).Replace(Path.DirectorySeparatorChar, '/');
}

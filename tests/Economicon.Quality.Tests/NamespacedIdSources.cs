// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// The sources of <c>NamespacedId</c>: every file in Economicon.Core that declares it, found by its
/// declaration rather than listed, so a new part of it is scanned the day it is written.
/// </summary>
internal static class NamespacedIdSources
{
    private const string Declaration = "struct NamespacedId";

    public static IReadOnlyList<string> Paths { get; } = Find();

    public static IReadOnlyList<CultureSensitiveTextUse> CultureSensitiveTextUses() =>
        [.. Paths.SelectMany(path => CultureSensitiveTextUse.In(RepoPathOf(path), File.ReadAllText(path)))];

    private static string[] Find() =>
        [.. Directory
            .EnumerateFiles(Path.Combine(Worktree.Root, "src", "Economicon.Core"), "*.cs", SearchOption.AllDirectories)
            .Where(path => File.ReadAllText(path).Contains(Declaration, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)];

    private static string RepoPathOf(string path) =>
        Path.GetRelativePath(Worktree.Root, path).Replace(Path.DirectorySeparatorChar, '/');
}

// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// The sources of <c>Fixed64</c>, <c>DMath</c> and the money helpers: every file in Economicon.Core that
/// declares one of the two types, found by its declaration rather than listed, so a new part of either is
/// scanned the day it is written.
/// </summary>
internal static class FixedMathSources
{
    private static readonly string[] Declarations = ["partial struct Fixed64", "partial class DMath"];

    public static IReadOnlyList<string> Paths { get; } = Find();

    public static IReadOnlyList<FloatingPointUse> FloatingPointUses() =>
        [.. Paths.SelectMany(path => FloatingPointUse.In(RepoPathOf(path), File.ReadAllText(path)))];

    private static string[] Find() =>
        [.. Directory
            .EnumerateFiles(Path.Combine(Worktree.Root, "src", "Economicon.Core"), "*.cs", SearchOption.AllDirectories)
            .Where(path => DeclaresOne(File.ReadAllText(path)))
            .Order(StringComparer.Ordinal)];

    private static bool DeclaresOne(string source) =>
        Declarations.Any(declaration => source.Contains(declaration, StringComparison.Ordinal));

    private static string RepoPathOf(string path) =>
        Path.GetRelativePath(Worktree.Root, path).Replace(Path.DirectorySeparatorChar, '/');
}

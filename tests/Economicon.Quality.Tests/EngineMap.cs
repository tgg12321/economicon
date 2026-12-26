// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Quality.Tests;

/// <summary>
/// The map of the engine as a test reads it: the one page that lists every part of the engine a game
/// compiles against, and what the engine's own projects say belongs on it.
/// </summary>
internal static class EngineMap
{
    /// <summary>The page, as a path from the root of the checkout.</summary>
    public const string Page = "docs/guide/parts-of-the-engine.md";

    /// <summary>The file a project declares its public surface in, which is what makes it a part of the map.</summary>
    public const string DeclaredApi = "PublicAPI.Shipped.txt";

    /// <summary>One row of the map: the part it is about and the three things the page says about it.</summary>
    public readonly record struct Part(
        string Assembly,
        string WhatItIsFor,
        string WhereTheIdleGameUsesIt,
        string WhatShowsIt);

    /// <summary>
    /// Every assembly a game or a mod compiles against: a project of <c>src</c> that declares a public API.
    /// A project with no such file has no public surface to document - the tool, the smoke programs, the
    /// analyzers and the mod SDK's build files.
    /// </summary>
    public static ImmutableArray<string> PublicAssemblies() =>
        [.. Directory.GetDirectories(Path.Combine(Worktree.Root, "src"))
            .Where(static project => File.Exists(Path.Combine(project, DeclaredApi)))
            .Select(static project => Path.GetFileName(project))
            .Order(StringComparer.Ordinal)];

    /// <summary>The rows of the page's table, in the order they stand.</summary>
    public static ImmutableArray<Part> Parts() =>
        [.. File.ReadLines(Path.Combine(Worktree.Root, Page))
            .Select(Cells)
            .Where(static cells => cells.Length == 4 && cells[0].StartsWith("Economicon.", StringComparison.Ordinal))
            .Select(static cells => new Part(cells[0], cells[1], cells[2], cells[3]))];

    // A table row's cells, without the bars that hold them or the backticks around code, and no cells at all
    // for a line that is not a row.
    private static string[] Cells(string line) =>
        line.StartsWith('|')
            ? [.. line.Split('|', StringSplitOptions.RemoveEmptyEntries)
                .Select(static cell => cell.Trim().Trim('`').Trim())]
            : [];
}

// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Quality.Tests;

/// <summary>
/// The game's own account of which parts of the engine it exercises: the table in the idle game's readme,
/// and what the game's project files say it really compiles against. The engine's map
/// (<see cref="EngineMap"/>) is the reader's page about the engine; this is the game's page about itself, and
/// the two are held to the projects by tests of their own (work/m7-acceptance/questions.md, A2).
/// </summary>
internal static class IdleGameParts
{
    /// <summary>The readme the table lives in, as a path from the root of the checkout.</summary>
    public const string Readme = "samples/IdleGame/README.md";

    /// <summary>
    /// The subsystems the engine is laid out in (design section 3), top to bottom. Every part of the engine
    /// belongs to one of them, so the table says which for each.
    /// </summary>
    public static readonly ImmutableArray<string> Subsystems =
    [
        "Presentation",
        "Session",
        "Network",
        "Persistence",
        "Simulation runtime",
        "Content",
        "Foundation",
        "Tooling",
    ];

    // The folders under samples the game itself is: its own, and the halves named after it.
    private static readonly string[] TheGamesFolders = ["IdleGame", "IdleGame.*"];

    /// <summary>One row of the table: a part, the subsystem it belongs to, and where the game uses it.</summary>
    public readonly record struct Row(string Assembly, string Subsystem, string Use);

    /// <summary>The rows of the table, in the order the readme holds them.</summary>
    public static ImmutableArray<Row> Rows() =>
        [.. File.ReadLines(Path.Combine(Worktree.Root, Readme))
            .Where(static line => line.StartsWith("| `Economicon.", StringComparison.Ordinal))
            .Select(static line => line.Split('|'))
            .Where(static cells => cells.Length == 5)
            .Select(static cells => new Row(
                AcceptanceProofs.Backticked(cells[1]).First(),
                cells[2].Trim(),
                cells[3].Trim()))];

    /// <summary>The files a cell names: every backticked path in it.</summary>
    public static ImmutableArray<string> FilesNamedIn(string cell) =>
        [.. AcceptanceProofs.Backticked(cell).Where(static named => named.Contains('/', StringComparison.Ordinal))];

    /// <summary>
    /// The game's own projects, each as a path from the root of the checkout: what it simulates, what it
    /// draws and the program that composes the two. A mod of the game is a pack rather than one of these,
    /// and no file of the game may name a mod of it, so the table accounts for the game alone.
    /// </summary>
    public static ImmutableArray<string> Projects() =>
        [.. TheGamesFolders
            .SelectMany(static named => Directory.GetDirectories(Path.Combine(Worktree.Root, "samples"), named))
            .SelectMany(static folder => Directory.GetFiles(folder, "*.csproj"))
            .Select(static project => Path.GetRelativePath(Worktree.Root, project).Replace('\\', '/'))
            .Order(StringComparer.Ordinal)];

    /// <summary>
    /// The parts of the engine a project of the game compiles against: the projects it reaches through
    /// project references, a reference it never uses counting as much as one it does.
    /// </summary>
    public static ImmutableArray<string> PartsReachedFrom(string project) =>
        [.. ProjectReferences.ReachedFrom(Path.Combine(Worktree.Root, project))
            .Where(static name => name.StartsWith("Economicon.", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)];

    /// <summary>Every part the game reaches from any of its projects.</summary>
    public static ImmutableArray<string> PartsTheGameReaches() =>
        [.. Projects()
            .SelectMany(static project => PartsReachedFrom(project).AsEnumerable())
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];

    /// <summary>The game's project a file belongs to, or nothing when the file is outside them all.</summary>
    public static string? ProjectHolding(string file) => Projects()
        .FirstOrDefault(project => file.StartsWith(
            string.Concat(project.AsSpan(0, project.LastIndexOf('/')), "/"),
            StringComparison.Ordinal));

    /// <summary>Whether a file of the game names a part, which is what compiling against it reads as.</summary>
    public static bool Names(string file, string part) =>
        File.ReadAllText(Path.Combine(Worktree.Root, file))
            .Contains("using " + part, StringComparison.Ordinal);
}

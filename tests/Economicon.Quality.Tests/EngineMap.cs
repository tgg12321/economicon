// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Economicon.Quality.Tests;

/// <summary>
/// The map of the engine as a test reads it: the one page that lists every part of the engine a game
/// compiles against, and what the engine's own projects say belongs on it.
/// </summary>
internal static partial class EngineMap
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

    /// <summary>The heading of the section that says which parts a created game references.</summary>
    public const string TheStartersSection = "## What the starter references";

    /// <summary>
    /// The parts the starter's own project templates reference, which is what a created game is built
    /// against - the one list the section above may not drift from.
    /// </summary>
    public static ImmutableArray<string> PartsTheStarterReferences() =>
        [.. Directory.GetFiles(Path.Combine(Worktree.Root, "src", "Economicon.Cli", "starter"), "*.csproj.template")
            .SelectMany(static template => XDocument.Load(template).Descendants("ProjectReference"))
            .Select(static reference => Path.GetFileNameWithoutExtension(reference.Attribute("Include")!.Value))
            .Where(static part => part.StartsWith("Economicon.", StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];

    /// <summary>Every part named in backticks under <paramref name="heading"/>, up to the next heading.</summary>
    public static ImmutableArray<string> PartsNamedUnder(string heading)
    {
        var page = File.ReadAllText(Path.Combine(Worktree.Root, Page));
        var section = page[(page.IndexOf(heading, StringComparison.Ordinal) + heading.Length)..];
        var next = section.IndexOf("\n## ", StringComparison.Ordinal);
        return
        [
            .. PartInBackticks().Matches(next >= 0 ? section[..next] : section)
                .Select(static named => named.Groups["part"].Value)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal),
        ];
    }

    /// <summary>The rows of the page's table, in the order they stand.</summary>
    public static ImmutableArray<Part> Parts() =>
        [.. File.ReadLines(Path.Combine(Worktree.Root, Page))
            .Select(Cells)
            .Where(static cells => cells.Length == 4 && cells[0].StartsWith("Economicon.", StringComparison.Ordinal))
            .Select(static cells => new Part(cells[0], cells[1], cells[2], cells[3]))];

    // A part of the engine as the page writes one: its assembly name in backticks.
    [GeneratedRegex(@"`(?<part>Economicon\.[A-Za-z]+)`", RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex PartInBackticks();

    // A table row's cells, without the bars that hold them or the backticks around code, and no cells at all
    // for a line that is not a row.
    private static string[] Cells(string line) =>
        line.StartsWith('|')
            ? [.. line.Split('|', StringSplitOptions.RemoveEmptyEntries)
                .Select(static cell => cell.Trim().Trim('`').Trim())]
            : [];
}

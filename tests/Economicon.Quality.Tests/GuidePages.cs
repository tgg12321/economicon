// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;

namespace Economicon.Quality.Tests;

/// <summary>
/// The guide a reader follows, as the guide test reads it: the numbered pages of <c>docs/guide</c> in the
/// order their numbers put them, and every fenced block of every page in the order they stand. A page with
/// no number in front of it (the guide's own index) is read by nobody here: it tells a reader where to
/// start and holds no step.
/// </summary>
internal static class GuidePages
{
    /// <summary>Where the guide lives, from the root of the engine's checkout.</summary>
    public const string Folder = "docs/guide";

    /// <summary>The guide's pages, in the order a reader follows them.</summary>
    public static ImmutableArray<string> InOrder()
    {
        var pages = Directory.GetFiles(Path.Combine(Worktree.Root, "docs", "guide"), "*.md")
            .Select(Path.GetFileName)
            .Where(static page => Numbered(page!) >= 0)
            .OrderBy(static page => Numbered(page!))
            .Select(static page => page!)
            .ToImmutableArray();

        return !pages.IsEmpty
            ? pages
            : throw new GuideFault($"No numbered page of the guide is in {Folder}.");
    }

    /// <summary>Every block of every page, in the order a reader comes to them.</summary>
    public static ImmutableArray<GuideBlock> Blocks() =>
        [.. InOrder().SelectMany(static page =>
            GuideBlock.AllIn(page, File.ReadAllText(Path.Combine(Worktree.Root, "docs", "guide", page))))];

    // The number a page's name opens with, or -1 where it opens with none.
    private static int Numbered(string page)
    {
        var digits = page.AsSpan(0, page.AsSpan().IndexOfAnyExceptInRange('0', '9') is var at and >= 0
            ? at
            : page.Length);
        return int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            ? number
            : -1;
    }
}

// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;

namespace Economicon.Quality.Tests;

/// <summary>
/// One fenced code block of the guide, with what the guide test is to do with it. The guide is the one source
/// of its own code: a block carries the code and says where it goes, and the guide test applies it to a game
/// it created and builds the result, so nothing in the guide can drift from code that compiles.
/// </summary>
/// <param name="Page">The guide page the block is on, by file name.</param>
/// <param name="Line">The line its opening fence is on, counted from one.</param>
/// <param name="Directive">What is to be done with it.</param>
/// <param name="Path">The file it is about, relative to the folder the guide has reached, or null.</param>
/// <param name="Text">The block's own lines, with no fences and no trailing newline.</param>
internal sealed record GuideBlock(string Page, int Line, GuideDirective Directive, string? Path, string Text)
{
    /// <summary>A fence at the start of a line, which is the only kind the guide writes.</summary>
    private const string Fence = "```";

    /// <summary>The page and line a message about this block names.</summary>
    public string Where => string.Create(CultureInfo.InvariantCulture, $"{Page}:{Line}");

    /// <summary>
    /// Every fenced block of <paramref name="markdown"/>, in the order they stand. Each must carry exactly
    /// one directive after its language: a fence with none is refused rather than quietly left out, because
    /// a block nothing is done with is a block nothing holds to the code.
    /// </summary>
    /// <exception cref="GuideFault">A fence is unclosed, or an info string is not a language and a directive.</exception>
    public static ImmutableArray<GuideBlock> AllIn(string page, string markdown)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        var lines = markdown.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var blocks = ImmutableArray.CreateBuilder<GuideBlock>();
        for (var at = 0; at < lines.Length; at++)
        {
            if (!lines[at].StartsWith(Fence, StringComparison.Ordinal))
            {
                continue;
            }

            var opened = at;
            var closing = opened + 1;
            while (closing < lines.Length && !lines[closing].StartsWith(Fence, StringComparison.Ordinal))
            {
                closing++;
            }

            if (closing == lines.Length)
            {
                throw new GuideFault(
                    $"{page}:{opened + 1}: a code block was opened and never closed.");
            }

            blocks.Add(
                Parsed(page, opened + 1, lines[opened][Fence.Length..], string.Join('\n', lines[(opened + 1)..closing])));
            at = closing;
        }

        return blocks.DrainToImmutable();
    }

    // The info string of a fence: the language, then the one directive. Both are required, so a misspelt
    // directive fails the guide test instead of turning a checked block into an unchecked one.
    private static GuideBlock Parsed(string page, int line, string info, string text)
    {
        var words = info.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words.Length != 2)
        {
            throw new GuideFault(
                $"{page}:{line}: this block carries no directive. Every fenced block of the guide opens with "
                + "its language and one of file=<path>, change=<path>, matches=<path>, run, prints or aside, "
                + $"and this one opens with '{info.Trim()}'.");
        }

        var word = words[1];
        var split = word.IndexOf('=', StringComparison.Ordinal);
        var name = split < 0 ? word : word[..split];
        var path = split < 0 ? null : word[(split + 1)..];
        // Named one by one rather than parsed as the enum: Enum.TryParse takes a number for a member, so a
        // block marked '1=...' would pass for a directive nobody wrote.
        var directive = name switch
        {
            "file" => GuideDirective.File,
            "change" => GuideDirective.Change,
            "matches" => GuideDirective.Matches,
            "run" => GuideDirective.Run,
            "prints" => GuideDirective.Prints,
            "aside" => GuideDirective.Aside,
            _ => throw new GuideFault(
                $"{page}:{line}: '{name}' is not a directive the guide test knows. It knows file=<path>, "
                + "change=<path>, matches=<path>, run, prints and aside."),
        };

        var needsAPath = directive is GuideDirective.File or GuideDirective.Change or GuideDirective.Matches;
        if (needsAPath && string.IsNullOrEmpty(path))
        {
            throw new GuideFault(
                $"{page}:{line}: '{name}' names no file, and it is about one: write it as "
                + $"{name}=<path>, the path relative to the game's own folder.");
        }

        if (!needsAPath && path is not null)
        {
            throw new GuideFault($"{page}:{line}: '{name}' names a file, and it is about none.");
        }

        return new GuideBlock(page, line, directive, path, text);
    }
}

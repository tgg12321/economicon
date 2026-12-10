// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;

namespace Economicon.Content;

/// <summary>
/// Reads a rule's text (a formula or a condition, as a pack writes it in a content file) into a syntax tree,
/// or says where the first fault in it is.
/// </summary>
public static class RuleParser
{
    /// <summary>The most characters a rule's text may hold.</summary>
    public const int MaxLength = 1024;

    /// <summary>
    /// The most levels a rule may nest: each pair of parentheses, each <c>-</c> or <c>not</c> before a value
    /// and each function call's arguments is one level.
    /// </summary>
    public const int MaxDepth = 32;

    /// <summary>Parses <paramref name="text"/>, which starts at <paramref name="start"/> in its content file.</summary>
    /// <returns>True with the tree, or false with the first fault in the text and never one it caused.</returns>
    public static bool TryParse(
        string text,
        RulePosition start,
        [NotNullWhen(true)] out RuleSyntax? tree,
        [NotNullWhen(false)] out RuleSyntaxError? error) =>
        TryParse(text, start, default, out tree, out error);

    /// <summary>
    /// The same parse of a rule a def file wrote with JSON escapes in it: <paramref name="columns"/> says how
    /// many columns of the file each character of the text took, so a position still points at the character
    /// itself (progress.md, T8).
    /// </summary>
    internal static bool TryParse(
        string text,
        RulePosition start,
        RuleColumns columns,
        [NotNullWhen(true)] out RuleSyntax? tree,
        [NotNullWhen(false)] out RuleSyntaxError? error)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentOutOfRangeException.ThrowIfLessThan(start.Line, 1, nameof(start));
        ArgumentOutOfRangeException.ThrowIfLessThan(start.Column, 1, nameof(start));

        // So a fault's column, the start plus at most the text's length, always fits.
        ArgumentOutOfRangeException.ThrowIfGreaterThan(start.Column, int.MaxValue - MaxLength, nameof(start));

        var grammar = new RuleGrammar(text, start, columns);
        tree = grammar.ParseRule();
        error = grammar.Error;
        return tree is not null;
    }
}

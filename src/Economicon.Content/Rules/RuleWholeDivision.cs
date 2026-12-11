// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.Content;

/// <summary>
/// Finds the <c>/</c> between two longs behind a type error. <c>/</c> always gives a <c>Fixed64</c>
/// (work/m3-rules-compile/questions.md, A5, reversed by the owner 2026-12-10), and nothing converts a
/// <c>Fixed64</c> to a long by itself, so a modder who meant whole-number division meets the fraction later,
/// where a long is wanted. The error there names the <c>/</c> and the ways to get a long instead
/// (progress.md, the division addendum).
/// </summary>
internal static class RuleWholeDivision
{
    /// <summary>
    /// What to add to an error's message when a <c>/</c> between two longs made one of
    /// <paramref name="parts"/> a <c>Fixed64</c>, the first such <c>/</c> in the rule's order; nothing otherwise.
    /// </summary>
    // Walked with a list of its own, as the checker walks: a rule's tree can be as tall as its text is long.
    // Only Fixed64 nodes are entered, because a fraction reaches the error only through them.
    public static string HintFor(IEnumerable<RuleSyntax> parts, Func<RuleSyntax, RuleValueType?> typeOf)
    {
        var pending = new Stack<RuleSyntax>(parts.Reverse());
        while (pending.TryPop(out var node))
        {
            if (typeOf(node) != RuleValueType.Fixed64)
            {
                continue;
            }

            // The checker refuses a '/' with operands of two types, so a long on the left is a long on both sides.
            if (node is RuleBinary { Operator: RuleBinaryOperator.Divide } division
                && typeOf(division.Left) == RuleValueType.Whole)
            {
                return string.Create(
                    CultureInfo.InvariantCulture,
                    $"; the '/' at column {division.Position.Column} gives a Fixed64 even between two longs: write "
                    + $"'//' to divide whole numbers rounding down, or put the division in round(), floor() or ceiling()");
            }

            var operands = RuleSyntax.OperandsOf(node);
            for (var index = operands.Length - 1; index >= 0; index--)
            {
                pending.Push(operands[index]);
            }
        }

        return string.Empty;
    }
}

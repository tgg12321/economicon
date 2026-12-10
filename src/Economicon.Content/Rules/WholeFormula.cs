// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>A def field holding a formula that gives a whole number: a count, a limit, money.</summary>
public sealed class WholeFormula : WrittenRule
{
    internal WholeFormula(string text, RuleColumns columns)
        : base(text, columns)
    {
    }
}

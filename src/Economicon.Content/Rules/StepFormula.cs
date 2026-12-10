// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>A def field holding a formula that gives a <c>Fixed64</c>: a price, a rate, a ratio.</summary>
public sealed class StepFormula : WrittenRule
{
    internal StepFormula(string text, RuleColumns columns)
        : base(text, columns)
    {
    }
}

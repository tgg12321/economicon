// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>Reads a WholeFormula off the binder's hand-off, which carries the text the def file wrote.</summary>
internal sealed class WholeFormulaJsonConverter : WrittenRuleJsonConverter<WholeFormula>
{
    protected override WholeFormula Of(string text, RuleColumns columns) => new(text, columns);
}

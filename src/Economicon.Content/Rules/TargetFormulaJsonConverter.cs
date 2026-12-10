// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>Reads a TargetFormula off the binder's hand-off, which carries the text the def file wrote.</summary>
internal sealed class TargetFormulaJsonConverter : WrittenRuleJsonConverter<TargetFormula>
{
    protected override TargetFormula Of(string text, RuleColumns columns) => new(text, columns);
}

// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>Reads a RuleCondition off the binder's hand-off, which carries the text the def file wrote.</summary>
internal sealed class RuleConditionJsonConverter : WrittenRuleJsonConverter<RuleCondition>
{
    protected override RuleCondition Of(string text, RuleColumns columns) => new(text, columns);
}

// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// A def field holding a condition: a rule that gives <c>true</c> or <c>false</c>. A modifier's and an
/// effect's <c>when</c> are one of these as well.
/// </summary>
public sealed class RuleCondition : WrittenRule
{
    internal RuleCondition(string text, RuleColumns columns)
        : base(text, columns)
    {
    }
}

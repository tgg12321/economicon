// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// The value of a modifier or an effect: a formula whose result must be the type of the value it changes. It
/// is no kind of def field on its own, because outside a modifier or an effect there is no target to take a
/// type from.
/// </summary>
public sealed class TargetFormula : WrittenRule
{
    internal TargetFormula(string text, RuleColumns columns)
        : base(text, columns)
    {
    }
}

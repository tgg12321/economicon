// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.Content;

/// <summary>A whole number written in a rule, such as <c>42</c> or <c>-7</c>: a <see cref="long"/>.</summary>
public sealed class RuleLongLiteral : RuleSyntax
{
    internal RuleLongLiteral(RulePosition position, long value)
        : base(position) => Value = value;

    public long Value { get; }

    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}

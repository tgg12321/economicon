// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>The three types a value in a rule can have. Nothing converts between them.</summary>
public enum RuleValueType
{
    /// <summary>A fixed-point number: a price, a rate, a ratio. Written with a point, as in <c>2.0</c>.</summary>
    Fixed64,

    /// <summary>A whole number, a <see cref="long"/>: a count, an amount of money. Written without a point, as in <c>2</c>.</summary>
    Whole,

    /// <summary><c>true</c> or <c>false</c>.</summary>
    Bool,
}

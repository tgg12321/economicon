// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>The operators a rule writes before one operand.</summary>
public enum RuleUnaryOperator
{
    /// <summary><c>-</c> before a value.</summary>
    Negate,

    /// <summary><c>not</c>.</summary>
    Not,
}

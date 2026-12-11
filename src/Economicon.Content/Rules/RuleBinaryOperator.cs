// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>The operators a rule writes between two operands.</summary>
public enum RuleBinaryOperator
{
    /// <summary><c>+</c>.</summary>
    Add,

    /// <summary><c>-</c> between two values.</summary>
    Subtract,

    /// <summary><c>*</c>.</summary>
    Multiply,

    /// <summary><c>/</c>: always a <c>Fixed64</c>, so <c>7 / 2</c> is 3.5.</summary>
    Divide,

    /// <summary><c>//</c>: the quotient rounded down, so <c>-7 // 2</c> is -4.</summary>
    FloorDivide,

    /// <summary><c>&lt;</c>.</summary>
    Less,

    /// <summary><c>&lt;=</c>.</summary>
    LessOrEqual,

    /// <summary><c>&gt;</c>.</summary>
    Greater,

    /// <summary><c>&gt;=</c>.</summary>
    GreaterOrEqual,

    /// <summary><c>==</c>.</summary>
    Equal,

    /// <summary><c>!=</c>.</summary>
    NotEqual,

    /// <summary><c>and</c>.</summary>
    And,

    /// <summary><c>or</c>.</summary>
    Or,
}

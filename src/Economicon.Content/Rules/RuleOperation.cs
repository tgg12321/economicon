// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// What one step of a compiled rule does. A <c>Fixed64</c> is held as its raw steps, so every operation that
/// is the same arithmetic on those as on a <c>long</c> is one operation for both types; only multiplying and
/// dividing differ.
/// </summary>
internal enum RuleOperation
{
    Negate,
    Abs,
    Sign,
    Not,
    Floor,
    Ceiling,
    Round,
    Truncate,
    Sqrt,
    Exp,
    Log,

    Add,
    Subtract,
    MultiplyLong,
    MultiplyFixed,
    DivideLong,
    DivideFixed,
    Min,
    Max,
    Pow,
    And,
    Or,

    Less,
    LessOrEqual,
    Greater,
    GreaterOrEqual,
    Equal,
    NotEqual,

    Clamp,

    /// <summary>From here to the matching <see cref="EndOnly"/>, only rows where the operand is true are reached.</summary>
    OnlyWhereTrue,

    /// <summary>From here to the matching <see cref="EndOnly"/>, only rows where the operand is false are reached.</summary>
    OnlyWhereFalse,

    EndOnly,

    /// <summary>The last step: its operand is the rule's result.</summary>
    Return,
}

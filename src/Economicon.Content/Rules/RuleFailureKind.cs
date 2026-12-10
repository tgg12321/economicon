// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// Why an operation of a rule could not give a result for a row: one for each exception the same operation
/// throws when it is called from code.
/// </summary>
public enum RuleFailureKind
{
    /// <summary>The row's result stands.</summary>
    None,

    /// <summary>The result is outside the range its type holds (<see cref="OverflowException"/>).</summary>
    Overflow,

    /// <summary>A division by zero, or zero raised to a negative power (<see cref="DivideByZeroException"/>).</summary>
    DivideByZero,

    /// <summary>
    /// A function given a value it does not accept, such as the square root of a negative number
    /// (<see cref="ArgumentOutOfRangeException"/>).
    /// </summary>
    OutOfDomain,
}

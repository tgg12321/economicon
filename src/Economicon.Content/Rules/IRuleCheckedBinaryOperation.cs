// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// An operation on two 64-bit values that has no result for some of them, such as a sum past the range. It
/// says so instead of throwing, because a rule may fail on every row of every tick. The evaluator's loop is
/// generic over it, so each operation is compiled into its own loop with no call per row.
/// </summary>
internal interface IRuleCheckedBinaryOperation
{
    /// <summary>The result and <see cref="RuleFailureKind.None"/>, or why there is no result.</summary>
    public static abstract RuleFailureKind Apply(long left, long right, out long result);
}

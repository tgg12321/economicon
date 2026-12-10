// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// An operation on one 64-bit value that has no result for some values, such as the logarithm of zero. It
/// says so instead of throwing, as <see cref="IRuleCheckedBinaryOperation"/> does.
/// </summary>
internal interface IRuleCheckedUnaryOperation
{
    /// <summary>The result and <see cref="RuleFailureKind.None"/>, or why there is no result.</summary>
    public static abstract RuleFailureKind Apply(long value, out long result);
}

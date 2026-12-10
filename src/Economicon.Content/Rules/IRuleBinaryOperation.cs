// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// An operation on two 64-bit values. The evaluator's loop is generic over it, so each operation is compiled
/// into its own loop with no call per row.
/// </summary>
internal interface IRuleBinaryOperation
{
    public static abstract long Apply(long left, long right);
}

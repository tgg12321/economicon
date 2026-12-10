// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// An operation on one 64-bit value. The evaluator's loop is generic over it, so each operation is compiled
/// into its own loop with no call per row.
/// </summary>
internal interface IRuleUnaryOperation
{
    public static abstract long Apply(long value);
}

// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Content;

/// <summary>
/// One step of a compiled rule: an operation, the slots it reads and the slot it writes, beside the place in
/// the content file it came from. Slots number the rule's constants, then the values it names, then its
/// intermediate results.
/// </summary>
/// <param name="Operation">What the step does.</param>
/// <param name="CanFail">Whether the operation can fail for some operands, such as an overflow.</param>
/// <param name="Target">The slot the step writes, or <see cref="NoTarget"/>.</param>
/// <param name="Operands">The slots the step reads, in the operation's order.</param>
/// <param name="Position">The operator, function name, literal or reference the step was compiled from.</param>
internal readonly record struct RuleStep(
    RuleOperation Operation, bool CanFail, int Target, ImmutableArray<int> Operands, RulePosition Position)
{
    public const int NoTarget = -1;
}

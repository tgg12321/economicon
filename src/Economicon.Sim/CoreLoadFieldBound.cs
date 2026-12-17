// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The rule <c>core-load</c>'s field store keeps: every row of its one column holds a level that is not
/// negative and stays under two. One check reads every row of the column, so a world that registers ten of
/// these reads the whole store ten times in a check - the load the goal's speed scenario measures a check at
/// (work/m2-invariants-bundles/goal.md, *Performance*).
/// </summary>
internal sealed class CoreLoadFieldBound(TableStore field) : IInvariant
{
    // The field pass leaves half of what a row held plus a draw under one, so a row stays at or over zero
    // and under two however many ticks have written it (CoreLoadFold).
    private static Fixed64 Bound => Fixed64.FromRaw(2 * Fixed64.One.Raw);

    public void Check(in InvariantContext context)
    {
        // The column once and the bound once, outside the loop: the check is a read of every row and nothing
        // else, which is what the scenario measures.
        var rows = field.Read<Fixed64>(CoreLoadFold.Column);
        var bound = Bound;

        // Both ends of the bound in one unsigned comparison: read unsigned, a raw value under zero is above
        // every positive one, so one comparison catches a negative row and a row at or over two alike. The
        // two signed comparisons that say the same thing cost the scenario's tick 257 us where this costs it
        // about 150 us (progress.md, T6).
        var rawBound = (ulong)bound.Raw;
        for (var row = 0; row < rows.Length; row++)
        {
            var level = rows[row];
            if ((ulong)level.Raw >= rawBound)
            {
                context.Fail(
                    FormattableString.Invariant(
                        $"Row {row} of store '{field.Id}' holds {level}, which is not at or over zero and under {bound}."));
            }
        }
    }
}

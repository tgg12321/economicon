// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim.Tests;

/// <summary>
/// The test publication both sides of a <see cref="PublicationHandover{T}"/> agree on: every row carries the
/// tick it was copied on and a value derived from that tick and the row, so a reader can tell a whole
/// publication from a half-written one, and a row left over from another tick is caught even where the ticks
/// happen to match.
/// </summary>
internal static class TickedPublication
{
    /// <summary>Fills and hands over the publication of <paramref name="tick"/>, as the sim does each tick.</summary>
    internal static void Fill(PublicationHandover<TickedRow> handover, long tick, int rows)
    {
        var buffer = handover.RowsToFill();
        for (var row = 0; row < rows; row++)
        {
            buffer[row] = RowAt(tick, row);
        }

        handover.Publish(tick, rows);
    }

    /// <summary>Whether every row of what a reader took belongs to the publication's own tick.</summary>
    internal static bool IsWhole(in PublishedRows<TickedRow> publication)
    {
        for (var row = 0; row < publication.Rows.Length; row++)
        {
            if (publication.Rows[row] != RowAt(publication.Tick, row))
            {
                return false;
            }
        }

        return true;
    }

    internal static TickedRow[] Rows(long tick, int rows)
    {
        var expected = new TickedRow[rows];
        for (var row = 0; row < rows; row++)
        {
            expected[row] = RowAt(tick, row);
        }

        return expected;
    }

    private static TickedRow RowAt(long tick, int row) => new(tick, (tick * 10) + row);
}

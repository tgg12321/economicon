// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// The rows the <c>table-load</c> scenario shows: eight columns of the three kinds a table can format, whose
/// numbers are made from the row and from how often that row's values have moved, so scrolling gives the table
/// different numbers to format every frame and a moved row formats numbers it did not hold before.
/// </summary>
/// <remarks>
/// A live source would read a world's stores here. This one reads nothing, because the scenario measures the
/// table and not whatever feeds it: the numbers come from the row, so no two rows share a number and no frame
/// can be fast for having formatted the same number twice. The three text columns are the exception: they
/// hold one of two goods' names by the row's parity and never move, so a reported change rebuilds no text
/// cell and a text sort is nearly all ties. That understates a real screen's text work; see the follow-up in
/// progress.md.
/// </remarks>
internal sealed class TableLoadRows : RowSource
{
    private readonly int _rowCount;

    /// <summary>How often each row's values have been moved, which is what the numbers are made from.</summary>
    private readonly int[] _moves;

    internal TableLoadRows(int rowCount, int columnCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rowCount);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(columnCount);
        _rowCount = rowCount;
        _moves = new int[rowCount];
        ColumnCount = columnCount;
    }

    public override int RowCount => _rowCount;

    public override int ColumnCount { get; }

    /// <summary>Moves the values of a run of rows and reports the run, as a live source would each tick.</summary>
    internal void Change(int firstRow, int rows)
    {
        for (var row = firstRow; row < firstRow + rows; row++)
        {
            _moves[row]++;
        }

        ReportChanged(firstRow, rows);
    }

    // The three kinds in turn, so eight columns hold three of text, three of whole numbers and two of
    // fixed-point: every column kind is both sorted by and formatted every frame.
    protected override ColumnKind KindOfColumn(int column) => (column % 3) switch
    {
        0 => ColumnKind.Text,
        1 => ColumnKind.Whole,
        _ => ColumnKind.FixedPoint,
    };

    // Two names by the row's parity: enough that a column of text is laid out and sorted every frame, but a
    // value that never moves, so the text columns measure laying out and sorting text rather than rebuilding it.
    protected override ReadOnlySpan<char> TextOf(int row, int column) =>
        (row % 2) == 0 ? "Grain" : "Iron ore";

    // Falling as the row rises, so an ascending sort of a whole-number column cannot keep the source's own
    // order, and moved rows fall further still.
    protected override long WholeOf(int row, int column) => -((long)row * column) - 1 - _moves[row];

    protected override Fixed64 FixedPointOf(int row, int column) =>
        Fixed64.FromRaw(((long)row * column) + _moves[row]);
}

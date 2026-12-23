// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.UI;

namespace TestMod.Presentation;

/// <summary>
/// The rows the mod's ledger shows: one per cell of the workshop floor, the cell's number beside how warm it
/// is. A mod's own row source, written against the engine's public <see cref="RowSource"/> alone, so a table
/// the engine can fill but a mod cannot does not exist.
/// </summary>
internal sealed class FloorRows : RowSource
{
    /// <summary>The cell's own number, which is the row's place on the floor.</summary>
    private const int CellColumn = 0;

    private readonly long[] _warmth;

    internal FloorRows(int cells)
    {
        _warmth = new long[cells];
    }

    public override int RowCount => _warmth.Length;

    public override int ColumnCount => 2;

    /// <summary>
    /// Reads the floor the mod was handed into the rows, reporting only the cells whose warmth really moved,
    /// so a frame where the floor sat still reads no cell's text again. Nothing is allocated here: the rows
    /// were sized once, at the floor's size.
    /// </summary>
    internal void Take(ReadOnlySpan<FloorCell> cells)
    {
        if (cells.Length != _warmth.Length)
        {
            throw new ArgumentException(
                FormattableString.Invariant(
                    $"The ledger holds {_warmth.Length} cells and was handed a floor of {cells.Length}."),
                nameof(cells));
        }

        for (var row = 0; row < cells.Length; row++)
        {
            // Whole degrees: the ledger is a table of counts, and the fraction of a degree a cell holds is
            // not what a reader of it is after.
            var warmth = (long)cells[row].Warmth;
            if (_warmth[row] == warmth)
            {
                continue;
            }

            _warmth[row] = warmth;
            ReportChanged(row, rows: 1);
        }
    }

    protected override ColumnKind KindOfColumn(int column) => ColumnKind.Whole;

    protected override long WholeOf(int row, int column) =>
        column == CellColumn ? row : _warmth[row];

    protected override ReadOnlySpan<char> TextOf(int row, int column) =>
        throw new NotSupportedException("Every column of the floor ledger is a whole number.");

    protected override Fixed64 FixedPointOf(int row, int column) =>
        throw new NotSupportedException("Every column of the floor ledger is a whole number.");
}

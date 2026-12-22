// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// A <see cref="RowSource"/> over a copy of plain rows, which a view model's list property holds and a table
/// reads cell by cell. Presentation hands over the rows it read from a publication; the columns come from the
/// row type, so the view model generator writes them.
/// </summary>
/// <typeparam name="TRow">The row, a plain struct whose fields are the columns, in column order.</typeparam>
public abstract class RowsOf<TRow> : RowSource
    where TRow : unmanaged
{
    private TRow[] _rows = [];
    private int _rowCount;

    /// <inheritdoc/>
    public sealed override int RowCount => _rowCount;

    /// <summary>The rows held, for the derived source that reads a cell out of one.</summary>
    protected ReadOnlySpan<TRow> Rows => _rows.AsSpan(0, _rowCount);

    /// <summary>
    /// Takes a copy of the rows a screen is to show. The buffer only ever grows, so a screen whose list
    /// settles at a size stops allocating.
    /// </summary>
    public void Take(ReadOnlySpan<TRow> rows)
    {
        if (rows.Length > _rows.Length)
        {
            Array.Resize(ref _rows, int.Max(rows.Length, _rows.Length * 2));
        }

        rows.CopyTo(_rows);
        _rowCount = rows.Length;

        if (_rowCount > 0)
        {
            ReportChanged(0, _rowCount);
        }
    }
}

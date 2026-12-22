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
    private bool[] _moved = [];
    private int _rowCount;

    /// <inheritdoc/>
    public sealed override int RowCount => _rowCount;

    /// <summary>
    /// How many positions the last <see cref="Take"/> compared, which is the rows both copies had. An agent
    /// reads it beside <see cref="ChangesApplied"/> to see what a frame's binding cost.
    /// </summary>
    public int RowsCompared { get; private set; }

    /// <summary>
    /// How many rows the last <see cref="Take"/> reported changed: the compared positions whose values moved,
    /// and every row past the old count, which is new and so changed.
    /// </summary>
    public int ChangesApplied { get; private set; }

    /// <summary>The rows held, for the derived source that reads a cell out of one.</summary>
    protected ReadOnlySpan<TRow> Rows => _rows.AsSpan(0, _rowCount);

    /// <summary>
    /// Takes a copy of the rows a screen is to show and reports the ones whose values moved. The buffer only
    /// ever grows, so a screen whose list settles at a size stops allocating.
    /// </summary>
    public void Take(ReadOnlySpan<TRow> rows)
    {
        if (rows.Length > _rows.Length)
        {
            var room = int.Max(rows.Length, _rows.Length * 2);
            Array.Resize(ref _rows, room);
            Array.Resize(ref _moved, room);
        }

        // Rows are reported by position, so only the positions both copies have can be compared; anything
        // past the old count is new and changed by definition.
        var held = int.Min(rows.Length, _rowCount);
        MarkRowsThatMoved(_rows.AsSpan(0, held), rows[..held], _moved.AsSpan(0, held));

        rows.CopyTo(_rows);
        _rowCount = rows.Length;
        RowsCompared = held;
        ChangesApplied = 0;

        ReportMarkedRows(held);

        if (_rowCount > held)
        {
            ReportChanged(held, _rowCount - held);
            ChangesApplied += _rowCount - held;
        }
    }

    /// <summary>
    /// Marks every position whose row holds a different value in <paramref name="now"/> than in
    /// <paramref name="was"/>. The generator writes it as a field-by-field comparison, so padding bytes
    /// between a row's members are never read and the loop costs no call per row.
    /// </summary>
    protected abstract void MarkRowsThatMoved(ReadOnlySpan<TRow> was, ReadOnlySpan<TRow> now, Span<bool> moved);

    /// <summary>Reports the marked positions as runs, so a run of changed rows costs one report.</summary>
    private void ReportMarkedRows(int marked)
    {
        var run = 0;
        for (var row = 0; row < marked; row++)
        {
            if (_moved[row])
            {
                run++;
                continue;
            }

            if (run > 0)
            {
                ReportChanged(row - run, run);
                ChangesApplied += run;
                run = 0;
            }
        }

        if (run > 0)
        {
            ReportChanged(marked - run, run);
            ChangesApplied += run;
        }
    }
}

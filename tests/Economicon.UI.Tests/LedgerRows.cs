// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI.Tests;

/// <summary>
/// The state one <see cref="LedgerType"/> widget holds: the rows it shows, the order it shows them in, and
/// which of them its last layout reached. A mod's kind keeps all three itself, as the engine's table does.
/// </summary>
internal sealed class LedgerRows
{
    /// <summary>How many rows the kind lays out at a time, however long its source is.</summary>
    internal const int RowsShown = 2;

    private readonly int[] _order;

    internal LedgerRows(RowSource rows)
    {
        Rows = rows;
        _order = new int[rows.RowCount];

        // Shown last row first, so a test can tell the order the kind reports from the source's own.
        for (var row = 0; row < _order.Length; row++)
        {
            _order[row] = _order.Length - 1 - row;
        }
    }

    internal RowSource Rows { get; }

    internal ReadOnlySpan<int> Order => _order;

    internal int FirstRowShown { get; private set; }

    internal void ScrollByRows(int rows) =>
        FirstRowShown = Math.Clamp(FirstRowShown + rows, 0, Math.Max(0, _order.Length - RowsShown));
}

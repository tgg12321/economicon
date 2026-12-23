// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;

namespace Economicon.UI.Tests;

/// <summary>
/// A row source whose values a test writes out: one array per column, and the array's element type is the
/// column's kind. Nothing is generated, so a test can assert the cell a table read.
/// </summary>
/// <param name="columns">
/// One <c>string[]</c>, <c>long[]</c> or <c>Fixed64[]</c> per column, all of the same length. Not a
/// <c>params</c> list: a lone <c>string[]</c> would become the list itself rather than one column.
/// </param>
internal sealed class WrittenRows(object[] columns) : RowSource
{
    public override int RowCount => columns.Length == 0 ? 0 : ((Array)columns[0]).Length;

    public override int ColumnCount => columns.Length;

    protected override ColumnKind KindOfColumn(int column) => columns[column] switch
    {
        string[] => ColumnKind.Text,
        long[] => ColumnKind.Whole,
        Fixed64[] => ColumnKind.FixedPoint,
        _ => throw new ArgumentException(
            string.Format(
                CultureInfo.InvariantCulture,
                "Column {0} holds {1}, which is no column kind.",
                column,
                columns[column].GetType()),
            nameof(column)),
    };

    /// <summary>Reports that the values of these rows moved, the way a source over live data would.</summary>
    internal void Changed(int firstRow, int rows) => ReportChanged(firstRow, rows);

    protected override ReadOnlySpan<char> TextOf(int row, int column) => ((string[])columns[column])[row];

    protected override long WholeOf(int row, int column) => ((long[])columns[column])[row];

    protected override Fixed64 FixedPointOf(int row, int column) => ((Fixed64[])columns[column])[row];
}

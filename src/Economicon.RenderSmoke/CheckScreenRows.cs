// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.UI;

namespace Economicon.RenderSmoke;

/// <summary>
/// The rows the host check's table shows: two goods columns written out once, a name and a price, so a client
/// can scroll the table, sort it by either column and read the order back. A real game's rows come out of a
/// publication through a generated source; these stand still, because what this screen is for is being read
/// and driven rather than showing anything.
/// </summary>
internal sealed class CheckScreenRows : RowSource
{
    private static readonly string[] Names = ["cloth", "ale", "iron"];
    private static readonly long[] Prices = [30, 50, 10];

    public override int RowCount => Names.Length;

    public override int ColumnCount => 2;

    protected override ColumnKind KindOfColumn(int column) =>
        column == 0 ? ColumnKind.Text : ColumnKind.Whole;

    protected override ReadOnlySpan<char> TextOf(int row, int column) => Names[row];

    protected override long WholeOf(int row, int column) => Prices[row];

    protected override Fixed64 FixedPointOf(int row, int column) => throw new NotSupportedException(
        "The host check's rows hold a name and a price, neither of which is a fixed-point value.");
}

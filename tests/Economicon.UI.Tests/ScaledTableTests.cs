// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// A table on a display of a scale its row height does not divide: 25 logical units a row at four pixels for
/// every three, so a row is 33 pixels high one time and 34 the next. The rows must still tile the table,
/// which they only do if each row's edges are rounded from where the row sits rather than from its height.
/// </summary>
[TestFixture]
internal sealed class ScaledTableTests
{
    private const int RowHeight = 25;
    private const int LogicalWidth = 600;
    private const int PixelWidth = 800;
    private const int PixelHeight = 400;
    private const int SourceRows = 40;

    /// <summary>A scroll offset that stops five units into the row at position one.</summary>
    private const int OffsetInsideARow = 30;

    private static readonly int[] ColumnWidths = [100, 200, 300];

    private TableWidget _table = null!;
    private WidgetTree _tree = null!;

    [SetUp]
    public void SetUp()
    {
        var texts = new string[SourceRows];
        Array.Fill(texts, "cell");
        _table = new TableWidget(
            new WrittenRows([texts, new long[SourceRows], texts]),
            ColumnWidths,
            RowHeight,
            new FixedAdvanceFontFace(),
            8);
        _tree = new WidgetTree();
        Trees.WithTable(_tree, _table);
    }

    [Test]
    public void LayOut_AtFourPixelsForThree_RoundsEachCellsEdgesSoTheRowsNeitherGapNorOverlap()
    {
        _table.ScrollOffset = OffsetInsideARow;

        LayOut();

        Assert.That(SeamsThatDoNotMeet(), Is.Empty);
    }

    [Test]
    public void LayOut_AtFourPixelsForThreeWithTheOffsetInsideARow_StartsAtThatRowPartlyAboveTheTable()
    {
        _table.ScrollOffset = OffsetInsideARow;

        LayOut();

        Assert.Multiple(() =>
        {
            Assert.That(_table.Cells[0].Row, Is.EqualTo(1));

            // Row one is five logical units above the table, which is seven pixels, and 34 pixels high here.
            Assert.That(_tree.PixelsOf(_table.Cells[0].Rectangle), Is.EqualTo(new LaidOutRect(0, -7, 133, 34)));

            // Row two starts where row one ended, and is a pixel shorter.
            Assert.That(_tree.PixelsOf(_table.Cells[3].Rectangle), Is.EqualTo(new LaidOutRect(0, 27, 133, 33)));
        });
    }

    [Test]
    public void LayOut_AtFourPixelsForThree_FillsTheTablesPixelsWithTheColumns()
    {
        LayOut();

        var firstColumn = _tree.PixelsOf(_table.Cells[0].Rectangle);
        var lastColumn = _tree.PixelsOf(_table.Cells[2].Rectangle);
        var wholeRow = _tree.PixelsOf(new LaidOutRect(0, 0, LogicalWidth, RowHeight));
        Assert.Multiple(() =>
        {
            Assert.That(firstColumn.X, Is.Zero);
            Assert.That(RightOf(lastColumn), Is.EqualTo(RightOf(wholeRow)));
        });
    }

    private static int RightOf(LaidOutRect rect) => rect.X + rect.Width;

    private static int BottomOf(LaidOutRect rect) => rect.Y + rect.Height;

    private void LayOut() => _tree.LayOut(PixelWidth, PixelHeight, UiScale.OfRatio(4, 3));

    /// <summary>
    /// Every place two neighbouring cells do not share a pixel edge: a cell whose left is not the right of
    /// the cell beside it, or whose top is not the bottom of the cell above it.
    /// </summary>
    private string[] SeamsThatDoNotMeet()
    {
        var found = new List<string>();
        var cells = _table.Cells;
        var columns = ColumnWidths.Length;
        for (var cell = 0; cell < cells.Length; cell++)
        {
            var box = _tree.PixelsOf(cells[cell].Rectangle);
            if (cells[cell].Column > 0)
            {
                var beside = _tree.PixelsOf(cells[cell - 1].Rectangle);
                if (box.X != RightOf(beside))
                {
                    found.Add($"cell {cell} starts at {box.X}, the cell beside it ends at {RightOf(beside)}");
                }
            }

            if (cell >= columns)
            {
                var above = _tree.PixelsOf(cells[cell - columns].Rectangle);
                if (box.Y != BottomOf(above))
                {
                    found.Add($"cell {cell} starts at {box.Y}, the cell above it ends at {BottomOf(above)}");
                }
            }
        }

        return [.. found];
    }
}

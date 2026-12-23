// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Which cell texts a table builds again. A laid-out cell keeps the text it has until the source reports its
/// row changed and the value really did change, or until another row takes its place in the buffers, so a
/// frame in which nothing moved costs no formatting at all.
/// </summary>
public class TableRebuildTests
{
    private const int RowHeight = 20;
    private const int PixelSize = 6;
    private const int AreaWidth = 180;

    // Three rows of the six fit in the area; the buffers hold two rows more (one part way in at each end).
    private const int AreaHeight = 3 * RowHeight;

    private static readonly int[] ColumnWidths = [80, 40, 60];

    private string[] _names = null!;
    private long[] _stock = null!;
    private Fixed64[] _prices = null!;
    private WrittenRows _rows = null!;
    private TableWidget _table = null!;
    private WidgetTree _tree = null!;

    [SetUp]
    public void SetUp()
    {
        _names = ["Grain", "Iron", "Cloth", "Wine", "Salt", "Wool"];
        _stock = [120L, 4L, 0L, 77L, -12L, 9L];
        _prices =
        [
            Fixed64.FromRaw(1L << 32),
            Fixed64.FromRaw(3L << 31),
            Fixed64.FromRaw(0L),
            Fixed64.FromRaw(5L << 32),
            Fixed64.FromRaw(-(1L << 31)),
            Fixed64.FromRaw(7L << 32),
        ];
        _rows = new WrittenRows([_names, _stock, _prices]);
        _table = new TableWidget(_rows, ColumnWidths, RowHeight, new FixedAdvanceFontFace(), PixelSize);
        _tree = new WidgetTree();
        Trees.WithTable(_tree, _table);
    }

    [Test]
    public void LayOut_TheFirstLayout_BuildsTheTextOfEveryVisibleCell()
    {
        LayOut();

        Assert.That(_table.CellTextsRebuilt, Is.EqualTo(3 * ColumnWidths.Length));
    }

    [Test]
    public void LayOut_AFrameInWhichNothingChangedAndNothingScrolled_BuildsNoCellTextAgain()
    {
        LayOut();

        LayOut();

        Assert.Multiple(() =>
        {
            Assert.That(_table.CellTextsRebuilt, Is.Zero);
            Assert.That(_table.TextOf(_table.Cells[0]).ToString(), Is.EqualTo("Grain"));
        });
    }

    [Test]
    public void LayOut_AReportedRangeReachingPastTheViewAndOverUnchangedRows_BuildsOnlyTheChangedVisibleCells()
    {
        LayOut();
        _stock[1] = 5L;
        _names[4] = "Pepper";

        // Rows 1 to 4: row 1's stock moved, rows 2 and 3 did not, and row 4 is below the view.
        _rows.Changed(1, 4);
        LayOut();

        Assert.Multiple(() =>
        {
            Assert.That(_table.CellTextsRebuilt, Is.EqualTo(1));
            Assert.That(RebuiltCells(), Is.EqualTo(new[] { (1, 1) }));
            Assert.That(_table.TextOf(_table.Cells[4]).ToString(), Is.EqualTo("5"));
        });
    }

    [Test]
    public void LayOut_ScrolledByOneRow_BuildsOnlyTheCellsOfTheRowThatCameIntoView()
    {
        LayOut();
        var textOfTheSecondRow = _table.TextOf(_table.Cells[3]).ToString();

        _table.ScrollOffset = RowHeight;
        LayOut();

        Assert.Multiple(() =>
        {
            Assert.That(_table.CellTextsRebuilt, Is.EqualTo(ColumnWidths.Length));
            Assert.That(RebuiltCells(), Is.EqualTo(new[] { (3, 0), (3, 1), (3, 2) }));
            Assert.That(_table.TextOf(_table.Cells[0]).ToString(), Is.EqualTo(textOfTheSecondRow));
            Assert.That(_table.TextOf(_table.Cells[6]).ToString(), Is.EqualTo("Wine"));
        });
    }

    [Test]
    public void LayOut_ARowWhoseValueChangedWhileItWasOutOfView_BuildsItsTextWhenItComesBack()
    {
        LayOut();
        _table.ScrollOffset = 2 * RowHeight;
        LayOut();
        _stock[0] = 121L;
        _rows.Changed(0, 1);

        _table.ScrollOffset = 0;
        LayOut();

        Assert.Multiple(() =>
        {
            Assert.That(_table.TextOf(_table.Cells[1]).ToString(), Is.EqualTo("121"));
            Assert.That(RebuiltCells(), Does.Contain((0, 1)));
        });
    }

    [Test]
    public void LayOut_InATallerAreaThanBefore_BuildsTheTextOfEveryCellItLaysOut()
    {
        _tree.LayOut(AreaWidth, 2 * RowHeight);

        LayOut();

        Assert.Multiple(() =>
        {
            Assert.That(_table.CellTextsRebuilt, Is.EqualTo(3 * ColumnWidths.Length));
            Assert.That(_table.TextOf(_table.Cells[0]).ToString(), Is.EqualTo("Grain"));
        });
    }

    [Test]
    public void LayOut_ASourceOfNoColumns_LaysOutNoCells()
    {
        var table = new TableWidget(
            new WrittenRows([]), [], RowHeight, new FixedAdvanceFontFace(), PixelSize);
        var tree = new WidgetTree();
        Trees.WithTable(tree, table);

        tree.LayOut(AreaWidth, AreaHeight);

        Assert.That(table.Cells.Length, Is.Zero);
    }

    [Test]
    public void WasRebuilt_ACellTheLastLayoutDidNotLayOut_ThrowsNamingThePosition()
    {
        LayOut();

        var thrown = Assert.Throws<ArgumentOutOfRangeException>(
            () => _table.WasRebuilt(new LaidOutCell(5, 5, 0, new LaidOutRect(0, 0, 80, 20), 0, 0)));

        Assert.That(thrown.Message, Does.Contain("position 5"));
    }

    [Test]
    public void ReportChanged_ARangeWhoseLastRowIsPastTheSource_ThrowsNamingTheRangeAndTheRowCount()
    {
        var thrown = Assert.Throws<ArgumentOutOfRangeException>(() => _rows.Changed(4, 3));

        Assert.That(thrown.Message, Does.Contain("Rows 4 to 6").And.Contain("6 rows"));
    }

    [Test]
    public void ReportChanged_ARangeOnASourceOfNoRows_ThrowsNamingTheRangeAndTheRowCount()
    {
        var empty = new WrittenRows([Array.Empty<string>()]);

        var thrown = Assert.Throws<ArgumentOutOfRangeException>(() => empty.Changed(0, 1));

        Assert.That(thrown.Message, Does.Contain("Rows 0 to 0").And.Contain("0 rows"));
    }

    [Test]
    public void LayOut_TheFirstLayout_CountsEveryVisibleRowReLaidOut()
    {
        LayOut();

        Assert.That(_table.RowsRebuilt, Is.EqualTo(3));
    }

    [Test]
    public void LayOut_AFrameInWhichNothingChanged_CountsNoRowReLaidOut()
    {
        LayOut();

        LayOut();

        Assert.That(_table.RowsRebuilt, Is.Zero);
    }

    [Test]
    public void LayOut_AFrameInWhichOneVisibleRowChanged_CountsThatRowAloneReLaidOut()
    {
        LayOut();
        _stock[1] = 5L;
        _rows.Changed(1, 1);

        LayOut();

        Assert.That(_table.RowsRebuilt, Is.EqualTo(1));
    }

    [Test]
    public void LayOut_AnotherRowTakingTheSlotOfOneThatChangedWhileItLeft_BuildsTheTextOfTheRowThatArrived()
    {
        LayOut();
        _names[0] = "Barley";

        // Row 0 is out of view once the table is scrolled to the end, and the last row takes over its slot.
        _rows.Changed(0, 1);
        _table.ScrollOffset = 3 * RowHeight;
        LayOut();

        Assert.Multiple(() =>
        {
            Assert.That(TextOfCell(5, 0), Is.EqualTo("Wool"));
            Assert.That(RebuiltCells(), Does.Contain((5, 0)));
        });
    }

    private void LayOut() => _tree.LayOut(AreaWidth, AreaHeight);

    /// <summary>The text the last layout laid out for a row and column, or what it did not lay the cell out.</summary>
    private string TextOfCell(int row, int column)
    {
        foreach (var cell in _table.Cells)
        {
            if (cell.Row == row && cell.Column == column)
            {
                return _table.TextOf(cell).ToString();
            }
        }

        return "that cell was not laid out";
    }

    /// <summary>The cells of the last layout whose text it built, as row and column, in layout order.</summary>
    private (int Row, int Column)[] RebuiltCells()
    {
        var rebuilt = new List<(int, int)>();
        foreach (var cell in _table.Cells)
        {
            if (_table.WasRebuilt(cell))
            {
                rebuilt.Add((cell.Row, cell.Column));
            }
        }

        return [.. rebuilt];
    }
}

// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Where a table puts its cells and what they say: the column x positions come from the column widths, the
/// row y positions from the row height and the scroll offset, only the rows the area shows are laid out, and
/// every visible cell's value is formatted and laid out in the table's own buffers.
/// </summary>
public class TableWidgetTests
{
    private const int RowHeight = 20;

    // The face's line height is three pixel sizes, so 6 is the largest size a 20-high row holds whole.
    private const int PixelSize = 6;

    // The face's ascent is two pixel sizes, and a cell's text hangs from the top of its row.
    private const int FirstBaseline = 2 * PixelSize;

    private static readonly int[] ColumnWidths = [80, 40, 60];
    private static readonly string[] Names = ["Grain", "Iron", "Cloth", "Wine", "", "Salt"];
    private static readonly long[] Stock = [120L, 4L, 0L, 77L, -12L, long.MinValue];

    private static readonly Fixed64[] Prices =
    [
        Fixed64.FromRaw(1L << 32),
        Fixed64.FromRaw(3L << 31),
        Fixed64.FromRaw(0L),
        Fixed64.FromRaw(5L << 32),
        Fixed64.FromRaw(-(1L << 31)),

        // Three steps comes to 6.98 of the tenth decimal place, so that place is right only if it rounds.
        Fixed64.FromRaw(3L),
    ];

    private WrittenRows _rows = null!;
    private TableWidget _table = null!;
    private WidgetTree _tree = null!;

    [SetUp]
    public void SetUp()
    {
        _rows = new WrittenRows([Names, Stock, Prices]);
        _table = new TableWidget(_rows, ColumnWidths, RowHeight, new FixedAdvanceFontFace(), PixelSize);
        _tree = new WidgetTree();
        _tree.AddTable(WidgetTree.Root, _table);
    }

    [Test]
    public void LayOut_ATableAtTheTopOfItsRows_LaysOutEveryCellOfEveryVisibleRow()
    {
        _tree.LayOut(180, 60);

        Assert.That(_table.Cells.ToArray(), Is.EqualTo(new LaidOutCell[]
        {
            new(0, 0, 0, new LaidOutRect(0, 0, 80, 20), 30, 12),
            new(0, 0, 1, new LaidOutRect(80, 0, 40, 20), 18, 12),
            new(0, 0, 2, new LaidOutRect(120, 0, 60, 20), 72, 12),
            new(1, 1, 0, new LaidOutRect(0, 20, 80, 20), 24, 32),
            new(1, 1, 1, new LaidOutRect(80, 20, 40, 20), 6, 32),
            new(1, 1, 2, new LaidOutRect(120, 20, 60, 20), 72, 32),
            new(2, 2, 0, new LaidOutRect(0, 40, 80, 20), 30, 52),
            new(2, 2, 1, new LaidOutRect(80, 40, 40, 20), 6, 52),
            new(2, 2, 2, new LaidOutRect(120, 40, 60, 20), 72, 52),
        }));
    }

    [Test]
    public void LayOut_ScrolledByAWholeRow_StartsAtThatRowAtTheTopOfTheArea()
    {
        _table.ScrollOffset = 2 * RowHeight;

        _tree.LayOut(180, 40);

        Assert.That(_table.Cells.ToArray(), Is.EqualTo(new LaidOutCell[]
        {
            new(2, 2, 0, new LaidOutRect(0, 0, 80, 20), 30, 12),
            new(2, 2, 1, new LaidOutRect(80, 0, 40, 20), 6, 12),
            new(2, 2, 2, new LaidOutRect(120, 0, 60, 20), 72, 12),
            new(3, 3, 0, new LaidOutRect(0, 20, 80, 20), 24, 32),
            new(3, 3, 1, new LaidOutRect(80, 20, 40, 20), 12, 32),
            new(3, 3, 2, new LaidOutRect(120, 20, 60, 20), 72, 32),
        }));
    }

    [Test]
    public void LayOut_ScrolledPartOfARow_PutsTheFirstRowAboveTheArea()
    {
        _table.ScrollOffset = 5;

        _tree.LayOut(80, 20);

        Assert.That(_table.Cells.ToArray(), Is.EqualTo(new LaidOutCell[]
        {
            new(0, 0, 0, new LaidOutRect(0, -5, 80, 20), 30, 7),
            new(0, 0, 1, new LaidOutRect(80, -5, 40, 20), 18, 7),
            new(0, 0, 2, new LaidOutRect(120, -5, 60, 20), 72, 7),
            new(1, 1, 0, new LaidOutRect(0, 15, 80, 20), 24, 27),
            new(1, 1, 1, new LaidOutRect(80, 15, 40, 20), 6, 27),
            new(1, 1, 2, new LaidOutRect(120, 15, 60, 20), 72, 27),
        }));
    }

    [Test]
    public void LayOut_AnAreaTallerThanTheRows_StopsAtTheLastRow()
    {
        _tree.LayOut(180, 1000);

        Assert.That(_table.Cells.Length, Is.EqualTo(6 * 3));
        Assert.That(
            _table.Cells[^1], Is.EqualTo(new LaidOutCell(5, 5, 2, new LaidOutRect(120, 100, 60, 20), 72, 112)));
    }

    [Test]
    public void LayOut_AnAreaOfManyRows_LaysOutAtMostTwoRowsMoreThanItShows()
    {
        var many = new WrittenRows([new string[1000], new long[1000], new Fixed64[1000]]);
        var table = new TableWidget(many, ColumnWidths, RowHeight, new FixedAdvanceFontFace(), PixelSize);
        var tree = new WidgetTree();
        tree.AddTable(WidgetTree.Root, table);
        table.ScrollOffset = 7;

        tree.LayOut(180, 20 * 30);

        Assert.That(table.Cells.Length, Is.LessThanOrEqualTo((30 + 2) * 3));
    }

    [Test]
    public void RowsLaidOut_ATableOfColumnsLaidOut_CountsTheRowsAndNotTheCells()
    {
        _tree.LayOut(180, 60);

        Assert.That(_table.RowsLaidOut, Is.EqualTo(3));
    }

    [Test]
    public void TextOf_EveryVisibleCellOfTheTable_IsTheValueInInvariantText()
    {
        _tree.LayOut(180, 6 * RowHeight);

        Assert.Multiple(() =>
        {
            AssertCellText(0, "Grain", 5 * PixelSize);
            AssertCellText(1, "120", 3 * PixelSize);
            AssertCellText(2, "1.0000000000", 12 * PixelSize);
            AssertCellText(3, "Iron", 4 * PixelSize);
            AssertCellText(4, "4", PixelSize);
            AssertCellText(5, "1.5000000000", 12 * PixelSize);
            AssertCellText(6, "Cloth", 5 * PixelSize);
            AssertCellText(7, "0", PixelSize);
            AssertCellText(8, "0.0000000000", 12 * PixelSize);
            AssertCellText(9, "Wine", 4 * PixelSize);
            AssertCellText(10, "77", 2 * PixelSize);
            AssertCellText(11, "5.0000000000", 12 * PixelSize);
            AssertCellText(12, string.Empty, 0);
            AssertCellText(13, "-12", 3 * PixelSize);
            AssertCellText(14, "-0.5000000000", 13 * PixelSize);
            AssertCellText(15, "Salt", 4 * PixelSize);
            AssertCellText(16, "-9223372036854775808", 20 * PixelSize);
            AssertCellText(17, "0.0000000007", 12 * PixelSize);
        });
    }

    [Test]
    public void TextOf_EveryVisibleCellOfTheTable_HangsItsTextFromTheTopOfItsRow()
    {
        _tree.LayOut(180, 6 * RowHeight);

        Assert.Multiple(() =>
        {
            Assert.That(_table.Cells[0].Baseline, Is.EqualTo(FirstBaseline));
            Assert.That(_table.Cells[17].Baseline, Is.EqualTo((5 * RowHeight) + FirstBaseline));
        });
    }

    [Test]
    public void GlyphsOf_ACellOfText_PutsEveryGlyphWhereItSitsInTheCell()
    {
        _tree.LayOut(180, 60);

        var glyphs = _table.GlyphsOf(_table.Cells[3]).ToArray();

        var face = new FixedAdvanceFontFace();
        Assert.That(glyphs, Is.EqualTo(new LaidOutGlyph[]
        {
            new(face.GlyphFor('I'), 0, FirstBaseline),
            new(face.GlyphFor('r'), PixelSize, FirstBaseline),
            new(face.GlyphFor('o'), 2 * PixelSize, FirstBaseline),
            new(face.GlyphFor('n'), 3 * PixelSize, FirstBaseline),
        }));
    }

    [Test]
    public void GlyphsOf_ACellWhoseValueIsAnEmptyString_LaysOutNoGlyph()
    {
        _tree.LayOut(180, 6 * RowHeight);

        var empty = _table.Cells[12];

        Assert.Multiple(() =>
        {
            Assert.That(_table.TextOf(empty).Length, Is.Zero);
            Assert.That(_table.GlyphsOf(empty).Length, Is.Zero);
            Assert.That(empty.TextWidth, Is.Zero);
        });
    }

    [Test]
    public void TextOf_AValueWiderThanItsColumn_KeepsTheWholeTextAndItsFullWidth()
    {
        _tree.LayOut(180, 6 * RowHeight);

        var lowest = _table.Cells[16];

        Assert.Multiple(() =>
        {
            Assert.That(_table.TextOf(lowest).ToString(), Is.EqualTo("-9223372036854775808"));
            Assert.That(lowest.TextWidth, Is.EqualTo(20 * PixelSize));
            Assert.That(lowest.Rectangle.Width, Is.EqualTo(40));
        });
    }

    [Test]
    public void TextOf_TextLongerThanACellHolds_KeepsOnlyTheCharactersACellHolds()
    {
        var tooLong = new string('x', TableWidget.CharactersPerCell + 8);
        var wholes = new[] { 0L };
        var prices = new[] { Fixed64.Zero };
        var rows = new WrittenRows([new[] { tooLong }, wholes, prices]);
        var table = new TableWidget(rows, ColumnWidths, RowHeight, new FixedAdvanceFontFace(), PixelSize);
        var tree = new WidgetTree();
        tree.AddTable(WidgetTree.Root, table);

        tree.LayOut(180, RowHeight);

        Assert.Multiple(() =>
        {
            Assert.That(
                table.TextOf(table.Cells[0]).ToString(),
                Is.EqualTo(new string('x', TableWidget.CharactersPerCell)));
            Assert.That(table.Cells[0].TextWidth, Is.EqualTo(TableWidget.CharactersPerCell * PixelSize));
        });
    }

    [Test]
    public void TextOf_ACellTheLastLayoutDidNotLayOut_ThrowsNamingThePosition()
    {
        _tree.LayOut(180, 40);

        Assert.That(
            () => _table.TextOf(new LaidOutCell(5, 5, 0, new LaidOutRect(0, 0, 80, 20), 0, 0)),
            Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message.Contains("5"));
    }

    [Test]
    public void LayOut_ARepeatedLayOutOfTheSameArea_AllocatesNothing()
    {
        _tree.LayOut(180, 60);
        _tree.LayOut(180, 60);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
        {
            _table.ScrollOffset = i;
            _tree.LayOut(180, 60);
        }

        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }

    [Test]
    public void TableWidget_AColumnWidthForEveryColumnIsMissing_ThrowsNamingBothCounts()
    {
        Assert.That(
            () => new TableWidget(_rows, [80, 40], RowHeight, new FixedAdvanceFontFace(), PixelSize),
            Throws.InstanceOf<ArgumentException>()
                .With.Message.Contains("2").And.Message.Contains("3"));
    }

    [TestCase(0)]
    [TestCase(-20)]
    public void TableWidget_ARowHeightThatIsNotPositive_Throws(int rowHeight)
    {
        Assert.That(
            () => new TableWidget(_rows, ColumnWidths, rowHeight, new FixedAdvanceFontFace(), PixelSize),
            Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [TestCase(0)]
    [TestCase(TextLayout.LargestPixelSize + 1)]
    public void TableWidget_APixelSizeTheTextLayoutRefuses_Throws(int pixelSize)
    {
        Assert.That(
            () => new TableWidget(_rows, ColumnWidths, RowHeight, new FixedAdvanceFontFace(), pixelSize),
            Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    private void AssertCellText(int index, string text, int width)
    {
        var cell = _table.Cells[index];
        Assert.That(_table.TextOf(cell).ToString(), Is.EqualTo(text), $"the text of cell {index}");
        Assert.That(cell.TextWidth, Is.EqualTo(width), $"the width of cell {index}");
    }
}

// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a frame of a screen holding a long table costs in rows: a layout works on the rows the table's area
/// shows and no more, and so does the draw list written from it. An agent reads these two numbers to see
/// without a window that ten thousand rows cost a frame the few dozen it can see (work/m5-sample-screen
/// goal.md, <i>a 10,000-row table over published sim data</i>).
/// </summary>
public class UiFrameRowsTests
{
    private const int Rows = 10_000;
    private const int RowHeight = 24;
    private const int AreaWidth = 2560;
    private const int AreaHeight = 1440;

    /// <summary>The rows a table of this row height fills the area with, which is what a frame may work on.</summary>
    private const int VisibleRows = AreaHeight / RowHeight;

    // Three pixel sizes is the face's line height, so 8 is the largest a 24-high row holds whole.
    private const int PixelSize = 8;
    private static readonly int[] ColumnWidths = [640, 640, 640, 640];

    private TableWidget _table = null!;
    private WidgetTree _tree = null!;

    [SetUp]
    public void BuildAScreenOfOneLongTable()
    {
        _table = new TableWidget(
            new GeneratedRows(Rows), ColumnWidths, RowHeight, new FixedAdvanceFontFace(), PixelSize);
        _tree = new WidgetTree();
        Trees.WithTable(_tree, _table);
        _tree.LayOut(AreaWidth, AreaHeight);
    }

    [Test]
    public void RowsLaidOut_AScreenOfTenThousandRowsLaidOutForTheFirstTime_CountsTheRowsTheAreaShows()
    {
        Assert.That(_tree.RowsLaidOut, Is.EqualTo(VisibleRows));
    }

    [Test]
    public void RowsLaidOut_AScreenLaidOutAgainWithNothingChanged_CountsNone()
    {
        _tree.LayOut(AreaWidth, AreaHeight);

        Assert.That(_tree.RowsLaidOut, Is.Zero);
    }

    [Test]
    public void RowsDrawn_AFrameOfTheScreen_CountsTheRowsTheLastLayoutLaidOut()
    {
        _tree.WriteDrawList(ADrawList());

        Assert.That(_tree.RowsDrawn, Is.EqualTo(VisibleRows));
    }

    /// <summary>
    /// A screen nothing changed in lays no row out again and still draws every row on show, so the two
    /// numbers say different things: what the frame worked out afresh, and what it put on the GPU.
    /// </summary>
    [Test]
    public void RowsDrawn_AFrameOfAScreenThatStoodStill_StillCountsTheRowsOnShow()
    {
        _tree.LayOut(AreaWidth, AreaHeight);

        _tree.WriteDrawList(ADrawList());

        Assert.Multiple(() =>
        {
            Assert.That(_tree.RowsLaidOut, Is.Zero);
            Assert.That(_tree.RowsDrawn, Is.EqualTo(VisibleRows));
        });
    }

    [Test]
    public void RowsDrawn_ASecondFrameOfTheScreen_CountsThatFrameAlone()
    {
        _tree.WriteDrawList(ADrawList());

        _tree.WriteDrawList(ADrawList());

        Assert.That(_tree.RowsDrawn, Is.EqualTo(VisibleRows));
    }

    // Room for every quad, run and glyph a table of this many visible rows and columns writes.
    private static UiDrawList ADrawList()
    {
        var cells = (VisibleRows + 2) * ColumnWidths.Length;
        return new UiDrawList(
            new DrawQuad[cells + VisibleRows + 2],
            new DrawGlyphRun[cells],
            new LaidOutGlyph[cells * TableWidget.CharactersPerCell]);
    }

    /// <summary>A source of as many rows as a test asks for, whose values come from the row and column.</summary>
    private sealed class GeneratedRows(int rowCount) : RowSource
    {
        public override int RowCount => rowCount;

        public override int ColumnCount => ColumnWidths.Length;

        protected override ColumnKind KindOfColumn(int column) =>
            column == 0 ? ColumnKind.Whole : ColumnKind.FixedPoint;

        protected override ReadOnlySpan<char> TextOf(int row, int column) => default;

        protected override long WholeOf(int row, int column) => row + column;

        protected override Fixed64 FixedPointOf(int row, int column) => Fixed64.FromRaw(row + column);
    }
}

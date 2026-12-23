// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a frame of a screen holding a table with headers costs while it is clicked: a click on a header sorts
/// the rows again and a click on a row picks another one, then the screen is laid out and drawn. Nothing on
/// that path may allocate, because a collection in the middle of a frame is a hitch.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class TableClickAllocationTests
{
    private const int Screen = 200;
    private const int RowHeight = 20;
    private const int Rows = 500;
    private const int PixelSize = 2;
    private const int WarmUpFrames = 20;
    private const int MeasuredFrames = 2_000;

    /// <summary>A point down the header strip, which is the top row of the table.</summary>
    private const int DownTheHeader = RowHeight / 2;

    /// <summary>A point down a row under the strip.</summary>
    private const int DownARow = (3 * RowHeight) + (RowHeight / 2);

    private static readonly int[] ColumnWidths = [120, 80];
    private static readonly string[] Headers = ["good", "stock"];

    private WidgetTree _tree = null!;
    private UiDrawList _drawList = null!;
    private TableWidget _table = null!;
    private int _frames;

    [SetUp]
    public void SetUp()
    {
        _tree = new WidgetTree();
        _table = new TableWidget(
            new WrittenRows([Named(Rows), Counted(Rows)]),
            ColumnWidths,
            RowHeight,
            new FixedAdvanceFontFace(),
            PixelSize,
            Headers);
        Trees.WithTable(_tree, _table);
        _drawList = new UiDrawList(new DrawQuad[256], new DrawGlyphRun[256], new LaidOutGlyph[4096]);
        _tree.LayOut(Screen, Screen);
    }

    [Test]
    public void RunFrame_SortingByAHeaderAndPickingRowsOverAndOver_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => RunFrame());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(_table.SortedColumn, Is.Not.EqualTo(TableWidget.SourceOrder), "the headers were hit");
            Assert.That(_table.SelectedRow, Is.Not.EqualTo(TableWidget.NoRow), "and a row was picked");
        });
    }

    private static string[] Named(int rows)
    {
        var names = new string[rows];
        for (var row = 0; row < rows; row++)
        {
            names[row] = $"good {row}";
        }

        return names;
    }

    private static long[] Counted(int rows)
    {
        var counts = new long[rows];
        for (var row = 0; row < rows; row++)
        {
            // Every other row holds the same count as the row two before it, so each sort meets ties.
            counts[row] = row % 2 == 0 ? row : rows - row;
        }

        return counts;
    }

    private void RunFrame()
    {
        var down = _frames++ % 2 == 0 ? DownTheHeader : DownARow;
        _tree.ReportPointer(new PointerFrame(Screen / 2, down), WidgetLooks.Neutral);
        _tree.ReportPointer(
            new PointerFrame(Screen / 2, down) { WentDown = true, IsDown = true }, WidgetLooks.Neutral);
        _tree.ReportPointer(new PointerFrame(Screen / 2, down) { WentUp = true }, WidgetLooks.Neutral);
        _tree.LayOut(Screen, Screen);
        _drawList.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_drawList, WidgetLooks.Neutral);
    }
}

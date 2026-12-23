// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// A screen holding a table lays out again only what moved, and a change of display scale makes everything
/// stale at once: the rectangles are the same logical units at every scale, but the pixels they come out as
/// are not, and neither are the glyphs, so what a layout can keep cannot be told from the rows alone.
/// </summary>
public class TableLayoutCacheTests
{
    private const int RowHeight = 20;
    private const int PixelSize = 6;
    private const int AreaWidth = 180;
    private const int AreaHeight = 80;

    private static readonly int[] ColumnWidths = [80, 40, 60];

    private string[] _names = null!;
    private long[] _stock = null!;
    private Fixed64[] _prices = null!;
    private WrittenRows _rows = null!;
    private TableWidget _table = null!;
    private WidgetTree _tree = null!;
    private int _tableWidget;
    private int _footer;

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

        // The footer is a sibling of the table's container, so it is added before the table goes inside it:
        // all of a widget's children are added together.
        var body = Trees.BodyUnderTheRoot(_tree);
        _footer = _tree.Add(
            WidgetTree.Root, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = RowHeight });
        _tableWidget = Trees.TableIn(_tree, body, _table);
    }

    [Test]
    public void LayOut_ATreeHoldingATableNothingChangedIn_LaysNothingOutAgain()
    {
        LayOut();

        LayOut();

        Assert.Multiple(() =>
        {
            Assert.That(_tree.WidgetsLaidOutAgain, Is.Zero);
            Assert.That(_table.CellTextsRebuilt, Is.Zero);
        });
    }

    [Test]
    public void LayOut_AfterARowWasReportedChanged_LaysOutTheTableAndNothingElse()
    {
        LayOut();
        _stock[0] = 121L;
        _rows.Changed(0, 1);

        LayOut();

        Assert.Multiple(() =>
        {
            Assert.That(_tree.WidgetsLaidOutAgain, Is.EqualTo(1));
            Assert.That(_tree.WasLaidOutAgain(_tableWidget), Is.True);
            Assert.That(_tree.WasLaidOutAgain(_footer), Is.False);
            Assert.That(_tree.WasLaidOutAgain(WidgetTree.Root), Is.False);
            Assert.That(_table.CellTextsRebuilt, Is.EqualTo(1));
        });
    }

    [Test]
    public void LayOut_AfterTheTableScrolled_LaysOutTheTableAndNothingElse()
    {
        LayOut();

        _table.ScrollOffset = RowHeight;
        LayOut();

        Assert.Multiple(() =>
        {
            Assert.That(_tree.WidgetsLaidOutAgain, Is.EqualTo(1));
            Assert.That(_tree.WasLaidOutAgain(_tableWidget), Is.True);
            Assert.That(_tree.WasLaidOutAgain(_footer), Is.False);
        });
    }

    [Test]
    public void LayOut_TheFirstLayoutAtAScale_MakesNothingStale()
    {
        LayOut();

        Assert.That(_tree.StaleSweeps, Is.Zero);
    }

    [Test]
    public void LayOut_AtAnotherScaleOverTheSameScreen_MakesEveryRectangleAndEveryCellTextStaleOnce()
    {
        LayOut();
        var area = _tree.RectangleOf(_tableWidget);

        LayOutAtTwice();

        Assert.Multiple(() =>
        {
            Assert.That(_tree.StaleSweeps, Is.EqualTo(1));
            Assert.That(_tree.WidgetsLaidOutAgain, Is.EqualTo(_tree.Count));

            // The screen is the same size in logical units, so nothing but the scale asked for this work.
            Assert.That(_tree.RectangleOf(_tableWidget), Is.EqualTo(area));
            Assert.That(_table.CellTextsRebuilt, Is.EqualTo(_table.Cells.Length));
            Assert.That(CellsKept(), Is.Empty);
        });
    }

    [Test]
    public void LayOut_TwiceAtTheSameOtherScale_MakesNothingStaleAgain()
    {
        LayOut();
        LayOutAtTwice();

        LayOutAtTwice();

        Assert.Multiple(() =>
        {
            Assert.That(_tree.StaleSweeps, Is.EqualTo(1));
            Assert.That(_tree.WidgetsLaidOutAgain, Is.Zero);
            Assert.That(_table.CellTextsRebuilt, Is.Zero);
        });
    }

    private void LayOut() => _tree.LayOut(AreaWidth, AreaHeight);

    // The same screen on a display of twice the pixels: as many logical units, each of two pixels.
    private void LayOutAtTwice() =>
        _tree.LayOut(2 * AreaWidth, 2 * AreaHeight, UiScale.OfRatio(2, 1));

    /// <summary>The cells of the last layout that kept the text they had, as row and column.</summary>
    private (int Row, int Column)[] CellsKept()
    {
        var kept = new List<(int, int)>();
        foreach (var cell in _table.Cells)
        {
            if (!_table.WasRebuilt(cell))
            {
                kept.Add((cell.Row, cell.Column));
            }
        }

        return [.. kept];
    }
}

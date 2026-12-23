// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// A table nested the way a screen nests one: a header row above a body row, and inside the body a sidebar
/// beside the table. The table must lay its rows out in the box the body left it, not in the whole screen.
/// </summary>
[TestFixture]
internal sealed class NestedTableTests
{
    private const int ScreenWidth = 800;
    private const int ScreenHeight = 600;
    private const int HeaderHeight = 30;
    private const int SidebarWidth = 200;
    private const int RowHeight = 24;
    private const int SourceRows = 40;

    private static readonly int[] ColumnWidths = [100, 200, 300];

    private TableWidget _table = null!;
    private WidgetTree _tree = null!;
    private int _header;
    private int _sidebar;
    private int _tableWidget;

    [SetUp]
    public void SetUp()
    {
        _table = new TableWidget(
            new WrittenRows([Texts(), Wholes(), Texts()]), ColumnWidths, RowHeight, new FixedAdvanceFontFace(), 8);
        _tree = new WidgetTree();
        _header = _tree.Add(WidgetTree.Root, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = HeaderHeight });
        var body = _tree.Add(WidgetTree.Root, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Grow = 1 });
        _sidebar = _tree.Add(body, _tree.KindFor(WidgetTree.Column), new WidgetLayout { Width = SidebarWidth });
        _tableWidget = _tree.Add(
            body, _tree.KindFor(WidgetTree.Table), new WidgetLayout { Grow = 1 }, _tree.PayloadForTable(_table));
    }

    [Test]
    public void LayOut_ATableBesideASidebarUnderAHeader_GivesEachTheBoxItsContainerLeaves()
    {
        _tree.LayOut(ScreenWidth, ScreenHeight);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.RectangleOf(_header), Is.EqualTo(new LaidOutRect(0, 0, ScreenWidth, HeaderHeight)));
            Assert.That(
                _tree.RectangleOf(_sidebar),
                Is.EqualTo(new LaidOutRect(0, HeaderHeight, SidebarWidth, ScreenHeight - HeaderHeight)));
            Assert.That(
                _tree.RectangleOf(_tableWidget),
                Is.EqualTo(new LaidOutRect(
                    SidebarWidth, HeaderHeight, ScreenWidth - SidebarWidth, ScreenHeight - HeaderHeight)));
        });
    }

    [Test]
    public void LayOut_ATableBesideASidebarUnderAHeader_LaysTheCellsOutInsideTheTablesBox()
    {
        _tree.LayOut(ScreenWidth, ScreenHeight);

        Assert.Multiple(() =>
        {
            // The body is 570 high, which holds 23 whole rows and part of a 24th.
            Assert.That(_table.RowsLaidOut, Is.EqualTo(24));
            Assert.That(
                _table.Cells[0].Rectangle,
                Is.EqualTo(new LaidOutRect(SidebarWidth, HeaderHeight, ColumnWidths[0], RowHeight)));
            Assert.That(
                _table.Cells[1].Rectangle,
                Is.EqualTo(new LaidOutRect(
                    SidebarWidth + ColumnWidths[0], HeaderHeight, ColumnWidths[1], RowHeight)));
            Assert.That(
                _table.Cells[^1].Rectangle,
                Is.EqualTo(new LaidOutRect(
                    SidebarWidth + ColumnWidths[0] + ColumnWidths[1],
                    HeaderHeight + (23 * RowHeight),
                    ColumnWidths[2],
                    RowHeight)));
        });
    }

    private static string[] Texts()
    {
        var texts = new string[SourceRows];
        Array.Fill(texts, "cell");
        return texts;
    }

    private static long[] Wholes() => new long[SourceRows];
}

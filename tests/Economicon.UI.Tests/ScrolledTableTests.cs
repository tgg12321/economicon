// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// A table inside a scroll container narrower and shorter than itself: fifty rows of twenty units in a
/// container a hundred high, so the container shows five of them whatever the table's own box says. The
/// table must work on and draw only those rows, and everything it draws is under the container's clip.
/// </summary>
[TestFixture]
internal sealed class ScrolledTableTests
{
    private const int ScreenWidth = 600;
    private const int ScreenHeight = 400;
    private const int ContainerWidth = 200;
    private const int ContainerHeight = 100;
    private const int TableWidth = 300;
    private const int TableHeight = 1000;
    private const int RowHeight = 20;
    private const int SourceRows = 50;
    private const int Columns = 2;
    private const int VisibleRows = ContainerHeight / RowHeight;
    private const int MostRowsShown = VisibleRows + 2;

    private static readonly int[] ColumnWidths = [150, 150];
    private static readonly LaidOutRect ContainerClip = new(0, 0, ContainerWidth, ContainerHeight);

    private TableWidget _table = null!;
    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;
    private int _scroll;

    [SetUp]
    public void SetUp()
    {
        var texts = new string[SourceRows];
        Array.Fill(texts, "cell");
        _table = new TableWidget(
            new WrittenRows([texts, texts]), ColumnWidths, RowHeight, new FixedAdvanceFontFace(), 6);
        _tree = new WidgetTree();
        _scroll = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Scroll),
            new WidgetLayout { Width = ContainerWidth, Height = ContainerHeight });
        _tree.Add(
            _scroll,
            _tree.KindFor(WidgetTree.Table),
            new WidgetLayout { Width = TableWidth, Height = TableHeight },
            _table);
        _list = new UiDrawList(new DrawQuad[64], new DrawGlyphRun[64], new LaidOutGlyph[1024]);
    }

    [Test]
    public void LayOut_ATableTallerThanItsScrollContainer_LaysOutOnlyTheRowsTheClipShows()
    {
        _tree.LayOut(ScreenWidth, ScreenHeight);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.ClipOf(_tree.ChildOf(_scroll, 0)), Is.EqualTo(ContainerClip));
            Assert.That(_table.RowsLaidOut, Is.EqualTo(VisibleRows));
            Assert.That(_table.RowsLaidOut, Is.LessThanOrEqualTo(MostRowsShown));
        });
    }

    [Test]
    public void LayOut_AContainerScrolledPartWayIntoARow_StartsAtThatRow()
    {
        _tree.ScrollTo(_scroll, 30);

        _tree.LayOut(ScreenWidth, ScreenHeight);

        Assert.Multiple(() =>
        {
            Assert.That(_table.Cells[0].Row, Is.EqualTo(1));
            Assert.That(_table.RowsLaidOut, Is.EqualTo(VisibleRows + 1));
            Assert.That(_table.RowsLaidOut, Is.LessThanOrEqualTo(MostRowsShown));
        });
    }

    [Test]
    public void WriteDrawList_ATableInAScrollContainer_WritesEveryEntryUnderTheContainersClip()
    {
        _tree.LayOut(ScreenWidth, ScreenHeight);
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));

        _tree.WriteDrawList(_list);

        Assert.Multiple(() =>
        {
            // The quads under the container's own clip, then each column's cells under that clip cut down to
            // the column: the second column reaches past the container, so its clip stops where the container does.
            Assert.That(ClipsTheEntriesCarry(), Is.EqualTo(new[]
            {
                ContainerClip,
                new LaidOutRect(0, 0, ColumnWidths[0], ContainerHeight),
                new LaidOutRect(ColumnWidths[0], 0, ContainerWidth - ColumnWidths[0], ContainerHeight),
            }));
            Assert.That(_list.Quads.Length, Is.EqualTo(VisibleRows * (1 + Columns)));
            Assert.That(_list.Quads.Length, Is.LessThanOrEqualTo(MostRowsShown * (1 + Columns)));
            Assert.That(_list.GlyphRuns.Length, Is.EqualTo(VisibleRows * Columns));
        });
    }

    /// <summary>The clips the frame's entries were written under, each once, in the order they appear.</summary>
    private LaidOutRect[] ClipsTheEntriesCarry()
    {
        var carried = new List<LaidOutRect>();
        foreach (var quad in _list.Quads)
        {
            if (!carried.Contains(_list.Clips[quad.Clip]))
            {
                carried.Add(_list.Clips[quad.Clip]);
            }
        }

        foreach (var run in _list.GlyphRuns)
        {
            if (!carried.Contains(_list.Clips[run.Clip]))
            {
                carried.Add(_list.Clips[run.Clip]);
            }
        }

        return [.. carried];
    }
}

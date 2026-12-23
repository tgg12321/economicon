// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The <c>engine:list</c> kind, read by its own state and by what it writes to a draw list, with no window
/// anywhere: how many rows a list of twenty in a box of five lays out, what an empty one does, where
/// scrolling leaves it, and which row a click picks.
/// </summary>
[TestFixture]
internal sealed class ListWidgetTests
{
    /// <summary>
    /// The screen is twice the list, so what the list lays out comes from the box the tree gave it and not
    /// from the clip over it: a list that worked on whatever its clip shows would lay out twice these rows.
    /// </summary>
    private const int ScreenHeight = 2 * ListHeight;

    private const int Screen = 100;
    private const int ListHeight = Screen;
    private const int RowHeight = 20;
    private const int VisibleRows = ListHeight / RowHeight;
    private const int MostRowsLaidOut = VisibleRows + 2;
    private const int Rows = 20;
    private const int PixelSize = 2;
    private const int Step = 20;
    private const int Furthest = (Rows * RowHeight) - ListHeight;

    /// <summary>A point inside the row drawn third from the top of the list.</summary>
    private const int DownTheThirdRow = (2 * RowHeight) + (RowHeight / 2);

    /// <summary>
    /// A style for the list kind setting every colour it draws by and how far a notch of the wheel moves it,
    /// each colour of its own, so a row drawn in the wrong state shows up as the wrong colour.
    /// </summary>
    private static readonly string Styled = Themes.Style(
        WidgetTree.List,
        $$"""
        "background": "#010101",
        "surface": "#020202",
        "accent": "#030303",
        "foreground": "#040404",
        "wheelStep": { "pixels": {{Step}} }
        """);

    private static readonly Rgba Background = new(1, 1, 1, 255);
    private static readonly Rgba RowBackground = new(2, 2, 2, 255);
    private static readonly Rgba SelectedRow = new(3, 3, 3, 255);
    private static readonly Rgba Ink = new(4, 4, 4, 255);

    private string[] _names = null!;
    private WrittenRows _rows = null!;
    private ListWidget _list = null!;
    private WidgetTree _tree = null!;
    private UiDrawList _drawList = null!;
    private int _widget;

    [SetUp]
    public void SetUp()
    {
        _names = Named(Rows);
        _rows = new WrittenRows([_names]);
        _list = new ListWidget(_rows, RowHeight, new FixedAdvanceFontFace(), PixelSize);
        _tree = new WidgetTree();
        _tree.Restyle(Themes.Resolved(Styled));
        _widget = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.List),
            new WidgetLayout { Height = ListHeight },
            _list);
        _drawList = new UiDrawList(new DrawQuad[64], new DrawGlyphRun[64], new LaidOutGlyph[1024]);
        _tree.LayOut(Screen, ScreenHeight);
    }

    [Test]
    public void LayOut_AListLongerThanItsBox_LaysOutOnlyTheRowsItsBoxReaches()
    {
        Assert.Multiple(() =>
        {
            Assert.That(_list.RowsLaidOut, Is.EqualTo(VisibleRows));
            Assert.That(_list.RowsLaidOut, Is.LessThanOrEqualTo(MostRowsLaidOut));
            Assert.That(_list.RowsShown[0].Row, Is.Zero);
            Assert.That(_list.RowsShown[^1].Row, Is.EqualTo(VisibleRows - 1));
        });
    }

    [Test]
    public void LayOut_ScrolledPartWayIntoARow_LaysOutOneRowMoreThanTheBoxShows()
    {
        _list.ScrollOffset = RowHeight + 1;

        _tree.LayOut(Screen, ScreenHeight);

        Assert.Multiple(() =>
        {
            Assert.That(_list.RowsLaidOut, Is.EqualTo(VisibleRows + 1));
            Assert.That(_list.RowsLaidOut, Is.LessThanOrEqualTo(MostRowsLaidOut));
            Assert.That(_list.RowsShown[0].Row, Is.EqualTo(1));
        });
    }

    [Test]
    public void LayOut_AFrameNothingMovedIn_ReadsNoRowsText()
    {
        _tree.LayOut(Screen, ScreenHeight);

        Assert.That(_list.RowTextsRebuilt, Is.Zero);
    }

    [Test]
    public void LayOut_AfterTheSourceReportedARowChanged_ReadsThatRowsTextAgain()
    {
        _names[0] = "another name";
        _rows.Changed(0, 1);

        _tree.LayOut(Screen, ScreenHeight);

        Assert.That(_list.RowTextsRebuilt, Is.EqualTo(1));
    }

    [Test]
    public void ScrollOffset_SetPastTheLastRow_StopsWithTheLastRowAtTheBottom()
    {
        _list.ScrollOffset = Rows * RowHeight * 2;

        _tree.LayOut(Screen, ScreenHeight);

        Assert.Multiple(() =>
        {
            Assert.That(_list.ScrollOffset, Is.EqualTo(Furthest));
            Assert.That(_list.RowsShown[^1].Row, Is.EqualTo(Rows - 1));
        });
    }

    [Test]
    public void ReportPointer_TheWheelOverAList_ScrollsItByOneStepANotch()
    {
        Turn(-1);

        _tree.LayOut(Screen, ScreenHeight);

        Assert.Multiple(() =>
        {
            Assert.That(_list.ScrollOffset, Is.EqualTo(Step));
            Assert.That(_list.RowsShown[0].Row, Is.EqualTo(Step / RowHeight));
        });
    }

    [Test]
    public void ReportPointer_TheWheelOverAListAlreadyAtItsBottom_LeavesItThere()
    {
        _list.ScrollOffset = Furthest;
        _tree.LayOut(Screen, ScreenHeight);

        Turn(-1);

        Assert.That(_list.ScrollOffset, Is.EqualTo(Furthest));
    }

    [Test]
    public void ReportPointer_AClickOnARow_PicksThatRow()
    {
        Click(DownTheThirdRow);

        Assert.That(_list.SelectedRow, Is.EqualTo(2));
    }

    [Test]
    public void ReportPointer_AClickOnARowAfterScrolling_PicksTheRowUnderThePointer()
    {
        _list.ScrollOffset = 3 * RowHeight;
        _tree.LayOut(Screen, ScreenHeight);

        Click(DownTheThirdRow);

        Assert.That(_list.SelectedRow, Is.EqualTo(5));
    }

    [Test]
    public void ReportPointer_AClickBelowTheLastRowOfAShortList_PicksNoRow()
    {
        var shortList = AListOf(2);

        Click(DownTheThirdRow);

        Assert.That(shortList.SelectedRow, Is.EqualTo(ListWidget.NoRow));
    }

    [Test]
    public void WriteDrawList_AList_PaintsItsOwnBackgroundThenOneRowBackgroundAndOneRunPerRow()
    {
        Draw();

        Assert.Multiple(() =>
        {
            Assert.That(_drawList.Quads.Length, Is.EqualTo(1 + VisibleRows));
            Assert.That(_drawList.Quads[0].Tint, Is.EqualTo(Background));
            Assert.That(_drawList.Quads[0].Rectangle, Is.EqualTo(_tree.RectangleOf(_widget)));
            Assert.That(_drawList.Quads[1].Tint, Is.EqualTo(RowBackground));
            Assert.That(_drawList.GlyphRuns.Length, Is.EqualTo(VisibleRows));
            Assert.That(_drawList.GlyphRuns[0].Tint, Is.EqualTo(Ink));
        });
    }

    [Test]
    public void WriteDrawList_ARowThePointerPicked_PaintsThatRowInTheSelectedTint()
    {
        Click(DownTheThirdRow);

        Draw();

        Assert.Multiple(() =>
        {
            Assert.That(_drawList.Quads[3].Tint, Is.EqualTo(SelectedRow), "the third row");
            Assert.That(_drawList.Quads[2].Tint, Is.EqualTo(RowBackground), "the second");
        });
    }

    [Test]
    public void WriteDrawList_AnEmptyList_PaintsNothingButItsOwnBackground()
    {
        var empty = AListOf(0);

        Draw();

        Assert.Multiple(() =>
        {
            Assert.That(empty.RowsLaidOut, Is.Zero);
            Assert.That(_drawList.Quads.Length, Is.EqualTo(1));
            Assert.That(_drawList.Quads[0].Tint, Is.EqualTo(Background));
            Assert.That(_drawList.GlyphRuns.Length, Is.Zero);
        });
    }

    [Test]
    public void ReportPointer_AHoverAndAClickOnAnEmptyList_PicksNoRow()
    {
        var empty = AListOf(0);

        _tree.ReportPointer(new PointerFrame(Screen / 2, DownTheThirdRow));
        Click(DownTheThirdRow);

        Assert.That(empty.SelectedRow, Is.EqualTo(ListWidget.NoRow));
    }

    [Test]
    public void LayOut_AfterTheRowItPickedWentAway_PicksNoRow()
    {
        var shrinking = new ShrinkingRows(Rows);
        var list = new ListWidget(shrinking, RowHeight, new FixedAdvanceFontFace(), PixelSize);
        PutInItsOwnTree(list);
        list.Select(Rows - 1);

        shrinking.ShrinkTo(2);
        _tree.LayOut(Screen, ScreenHeight);

        Assert.That(list.SelectedRow, Is.EqualTo(ListWidget.NoRow));
    }

    [Test]
    public void Constructor_ASourceOfMoreThanOneColumn_IsRefusedNamingTheColumns()
    {
        var wide = new WrittenRows([Named(2), Named(2)]);

        var refused = Assert.Throws<ArgumentException>(
            () => new ListWidget(wide, RowHeight, new FixedAdvanceFontFace(), PixelSize));

        Assert.That(refused!.Message, Does.Contain("2 columns"));
    }

    private static string[] Named(int rows)
    {
        var names = new string[rows];
        for (var row = 0; row < rows; row++)
        {
            names[row] = $"row {row}";
        }

        return names;
    }

    private ListWidget AListOf(int rows)
    {
        var list = new ListWidget(
            new WrittenRows([Named(rows)]), RowHeight, new FixedAdvanceFontFace(), PixelSize);
        PutInItsOwnTree(list);
        return list;
    }

    private void PutInItsOwnTree(ListWidget list)
    {
        _tree = new WidgetTree();
        _tree.Restyle(Themes.Resolved(Styled));
        _widget = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.List),
            new WidgetLayout { Height = ListHeight },
            list);
        _tree.LayOut(Screen, ScreenHeight);
    }

    private void Turn(int notches) =>
        _tree.ReportPointer(new PointerFrame(Screen / 2, Screen / 2) { WheelNotches = notches });

    private void Click(int yInPixels)
    {
        _tree.ReportPointer(
            new PointerFrame(Screen / 2, yInPixels) { WentDown = true, IsDown = true });
        _tree.ReportPointer(new PointerFrame(Screen / 2, yInPixels) { WentUp = true });
    }

    private void Draw()
    {
        _drawList.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_drawList, WidgetLooks.Neutral);
    }

    /// <summary>A source whose rows a test takes away, the way one over live data loses rows.</summary>
    private sealed class ShrinkingRows(int rowCount) : RowSource
    {
        private int _rowCount = rowCount;

        public override int RowCount => _rowCount;

        public override int ColumnCount => 1;

        internal void ShrinkTo(int rows) => _rowCount = rows;

        protected override ColumnKind KindOfColumn(int column) => ColumnKind.Whole;

        protected override long WholeOf(int row, int column) => row;

        protected override ReadOnlySpan<char> TextOf(int row, int column) =>
            throw new NotSupportedException("every column of this source is whole numbers.");

        protected override Economicon.Core.Fixed64 FixedPointOf(int row, int column) =>
            throw new NotSupportedException("every column of this source is whole numbers.");
    }
}
